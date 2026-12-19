using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using BepInEx.Configuration;
using HUD;
using RWCustom;
using UnityEngine;

namespace TheRadiance;

internal sealed class OracleInfectionSystem
{
    private const string CharacterId = "Radiance";
    private const float SimulationStep = 1f / 40f;

    private sealed class OracleRuntimeState
    {
        internal readonly OracleInfectionProgress Progress = new();
        internal RainWorldGame Game;
        internal OracleInfectionOrbsEffect Orbs;
        internal OracleInfectedAuraEffect Aura;
        internal OracleOvergrowthEffect Overgrowth;
        internal float SimTime;
        internal long SimulationTick;
        internal float OrbitAngle;
        internal float HomeX;
        internal bool HasHomeX;
        internal long UpdateSerial;

        internal void ClearOrbs()
        {
            Orbs?.Destroy();
            Orbs = null;
        }

        internal void ClearAll()
        {
            ClearOrbs();
            Aura?.Destroy();
            Aura = null;
            Overgrowth?.Destroy();
            Overgrowth = null;
        }
    }

    private sealed class RoomInfectionCache
    {
        internal bool Initialized;
        internal bool HasInfectedOracle;
    }

    private sealed class PlayerInfectionState
    {
        internal long LastPushedTick = -100;
        internal int DustCooldown;
    }

    private readonly ConfigEntry<float> stageMeditationSeconds;
    private readonly ConfigEntry<float> healPointSeconds;
    private readonly ConfigEntry<float> passiveFaithPerSecond;
    private readonly ConfigEntry<float> interactionRadius;

    private readonly Func<Player, bool> isRadiance;
    private readonly Func<Player, bool> isMeditating;
    private readonly Func<Player, double> getFaith;
    private readonly Func<string> getDialogueRoot;
    private readonly Action<string> logWarning;
    private readonly Action<string> logInfo;

    private ConditionalWeakTable<Oracle, OracleRuntimeState> oracleStates = new();
    private readonly HashSet<OracleRuntimeState> activeStates = new();
    private ConditionalWeakTable<Room, RoomInfectionCache> roomCaches = new();
    private ConditionalWeakTable<Player, PlayerInfectionState> playerStates = new();
    private long globalTickSerial;

    internal OracleInfectionSystem(
        ConfigFile config,
        Func<Player, bool> isRadiance,
        Func<Player, bool> isMeditating,
        Func<Player, double> getFaith,
        Func<string> getDialogueRoot,
        Action<string> logWarning,
        Action<string> logInfo)
    {
        this.isRadiance = isRadiance;
        this.isMeditating = isMeditating;
        this.getFaith = getFaith;
        this.getDialogueRoot = getDialogueRoot;
        this.logWarning = logWarning;
        this.logInfo = logInfo;

        stageMeditationSeconds = config.Bind("OracleInfection", "StageMeditationSeconds", 3.0f,
            new ConfigDescription("Meditation seconds required per infection stage (3 stages total).",
                new AcceptableValueRange<float>(0.5f, 30f)));
        healPointSeconds = config.Bind("OracleInfection", "HealPointSeconds", 8.0f,
            new ConfigDescription("Seconds required for an incomplete infection stage to heal back 1 point when interrupted.",
                new AcceptableValueRange<float>(1f, 60f)));
        passiveFaithPerSecond = config.Bind("OracleInfection", "PassiveFaithPerSecond", 3.0f,
            new ConfigDescription("Passive faith recovered per simulation second while inside an infected Oracle chamber.",
                new AcceptableValueRange<float>(0f, 20f)));
        interactionRadius = config.Bind("OracleInfection", "InteractionRadius", 260f,
            new ConfigDescription("Effective distance in pixels to advance Oracle infection while meditating.",
                new AcceptableValueRange<float>(80f, 600f)));
    }

    internal void Attach()
    {
        Plugin.OracleInfectionQuery = IsOracleInfected;
        On.Oracle.Update += OracleUpdate;
        On.OracleGraphics.DrawSprites += OracleGraphicsDrawSprites;
        On.SLOracleSwarmer.Update += SLSwarmerUpdate;
        On.SLOracleSwarmer.DrawSprites += SLSwarmerDrawSprites;
        On.SSOracleSwarmer.Update += SSSwarmerUpdate;
        On.SSOracleSwarmer.DrawSprites += SSSwarmerDrawSprites;
    }

    internal void Detach()
    {
        if (Plugin.OracleInfectionQuery == (Func<Oracle, bool>)IsOracleInfected)
            Plugin.OracleInfectionQuery = null;

        On.Oracle.Update -= OracleUpdate;
        On.OracleGraphics.DrawSprites -= OracleGraphicsDrawSprites;
        On.SLOracleSwarmer.Update -= SLSwarmerUpdate;
        On.SLOracleSwarmer.DrawSprites -= SLSwarmerDrawSprites;
        On.SSOracleSwarmer.Update -= SSSwarmerUpdate;
        On.SSOracleSwarmer.DrawSprites -= SSSwarmerDrawSprites;

        foreach (OracleRuntimeState state in activeStates) state.ClearAll();
        activeStates.Clear();
        oracleStates = new ConditionalWeakTable<Oracle, OracleRuntimeState>();
        roomCaches = new ConditionalWeakTable<Room, RoomInfectionCache>();
        playerStates = new ConditionalWeakTable<Player, PlayerInfectionState>();
        OracleInfectedTint.ClearSnapshots();
    }

    internal void ClearSession(RainWorldGame game)
    {
        if (game == null) return;
        activeStates.RemoveWhere(state =>
        {
            Room room = state.Aura?.room ?? state.Orbs?.room ?? state.Overgrowth?.room;
            if (state.Game == null || state.Game == game || room == null || room.game == game)
            {
                state.ClearAll();
                return true;
            }
            return false;
        });
        roomCaches = new ConditionalWeakTable<Room, RoomInfectionCache>();
        playerStates = new ConditionalWeakTable<Player, PlayerInfectionState>();
        OracleInfectedTint.ClearSnapshots();
    }

    internal static bool IsRadianceStory(RainWorldGame game) =>
        game != null && game.IsStorySession && game.StoryCharacter?.value == CharacterId;

    internal static string SpeakerFor(Oracle oracle)
    {
        if (oracle == null) return null;
        if (oracle.ID == Oracle.OracleID.SL && oracle.oracleBehavior is SLOracleBehavior) return "moon";
        if (oracle.ID == Oracle.OracleID.SS && oracle.oracleBehavior is SSOracleBehavior) return "pebbles";
        return null;
    }

    internal bool IsOracleInfected(Oracle oracle)
    {
        Room room = oracle?.room;
        RainWorldGame game = room?.game;
        if (!IsRadianceStory(game)) return false;
        string speaker = SpeakerFor(oracle);
        if (speaker == null) return false;
        List<string> entries = game.GetStorySession?.saveState?.miscWorldSaveData?.unrecognizedSaveStrings;
        return OracleInfectionSave.IsInfected(entries, speaker);
    }

    internal bool IsPushingPlayer(Player player)
    {
        if (player == null || !playerStates.TryGetValue(player, out PlayerInfectionState state)) return false;
        return globalTickSerial - state.LastPushedTick <= 8;
    }

    internal void TickPlayerInRoom(Player player, FaithState faith, double dt, bool active)
    {
        if (player == null || faith == null || player.room?.game == null || !IsRadianceStory(player.room.game)) return;
        bool infectedRoom = IsRoomInfectedFast(player.room);
        double delta = OracleInfectionRules.PassiveFaithDelta((float)dt, active, infectedRoom, passiveFaithPerSecond.Value);
        if (delta <= 0d) return;
        faith.Recover(delta);

        PlayerInfectionState pState = playerStates.GetValue(player, _ => new PlayerInfectionState());
        if (pState.DustCooldown > 0)
        {
            pState.DustCooldown--;
            return;
        }
        pState.DustCooldown = 14;
        Vector2 offset = new(UnityEngine.Random.Range(-18f, 18f), UnityEngine.Random.Range(-14f, 16f));
        Vector2 vel = new(UnityEngine.Random.Range(-0.18f, 0.18f), UnityEngine.Random.Range(0.25f, 0.55f));
        player.room.AddObject(new OracleWarmDustParticle(player.mainBodyChunk.pos + offset, vel, UnityEngine.Random.Range(2.2f, 3.6f)));
    }

    private bool IsRoomInfectedFast(Room room)
    {
        if (room?.game == null || !IsRadianceStory(room.game)) return false;
        RoomInfectionCache cache = roomCaches.GetValue(room, _ => new RoomInfectionCache());
        if (!cache.Initialized)
        {
            cache.Initialized = true;
            cache.HasInfectedOracle = false;
            for (int i = 0; i < room.updateList.Count; i++)
            {
                if (room.updateList[i] is Oracle oracle && oracle.Alive && !oracle.slatedForDeletetion && IsOracleInfected(oracle))
                {
                    cache.HasInfectedOracle = true;
                    break;
                }
            }
        }
        return cache.HasInfectedOracle;
    }

    private void OracleUpdate(On.Oracle.orig_Update orig, Oracle self, bool eu)
    {
        orig(self, eu);
        if (self?.room?.game == null) return;

        Room room = self.room;
        RainWorldGame game = room.game;
        if (!IsRadianceStory(game)) return;

        string speaker = SpeakerFor(self);
        if (speaker == null) return;

        SaveState saveState = game.GetStorySession?.saveState;
        List<string> entries = saveState?.miscWorldSaveData?.unrecognizedSaveStrings;
        bool infected = OracleInfectionSave.IsInfected(entries, speaker);
        bool alive = self.Alive && !self.slatedForDeletetion;

        RoomInfectionCache cache = roomCaches.GetValue(room, _ => new RoomInfectionCache());
        cache.Initialized = true;
        cache.HasInfectedOracle = infected && alive;

        OracleRuntimeState state = oracleStates.GetValue(self, _ => new OracleRuntimeState());
        state.Game = game;
        if (!state.HasHomeX)
        {
            state.HomeX = self.firstChunk.pos.x;
            state.HasHomeX = true;
        }
        activeStates.Add(state);

        if (!alive)
        {
            state.ClearAll();
            return;
        }

        bool frozen = OracleInfectionPalette.IsPaused(room);
        if (!frozen)
        {
            globalTickSerial++;
            state.UpdateSerial = globalTickSerial;
            state.SimulationTick++;
            state.SimTime += 1f;
        }

        if (infected)
        {
            if (state.Orbs == null || !state.Orbs.IsFinishing || state.Orbs.slatedForDeletetion || state.Orbs.room != room)
                state.ClearOrbs();
            EnsureAura(state, self, room);
            if (saveState != null && OracleInfectionSave.HasRoomOvergrowth(entries, speaker, saveState.cycleNumber))
                EnsureOvergrowth(state, self, room, speaker);
            ApplyInfectedDailyBehavior(self, room, state, frozen);
            return;
        }

        FindTier10RadiancePlayers(room, self, out bool anyEligible, out Player activeMedPlayer, out List<Player> activeMedPlayers);

        bool meditatingInRange = activeMedPlayer != null;
        if (meditatingInRange || state.Progress.StageCount > 0 || state.Progress.StageProgress > 0f)
            EnsureOrbs(state, self, room);
        else
            state.ClearOrbs();

        OracleInfectionStepResult result = state.Progress.Step(
            SimulationStep,
            frozen,
            anyEligible,
            meditatingInRange,
            stageMeditationSeconds.Value,
            healPointSeconds.Value);

        state.Orbs?.SyncProgress(state.Progress.StageCount, state.Progress.StageProgress);

        if (result.EnteredStage > 0)
        {
            if (!result.CompletedNow)
                state.Orbs?.TriggerAbsorb(result.EnteredStage - 1);
            SpeakResistanceLine(self, speaker, result.EnteredStage, game);
        }

        if (result.HealedNow)
            state.Orbs?.RestoreOrb(result.HealedStage);

        if (result.CompletedNow)
        {
            int cycle = saveState?.cycleNumber ?? 0;
            OracleInfectionSave.MarkInfected(entries, speaker, cycle);
            if (saveState?.miscWorldSaveData != null)
            {
                if (speaker == "pebbles" && saveState.miscWorldSaveData.SSaiConversationsHad < 1)
                    saveState.miscWorldSaveData.SSaiConversationsHad = 1;
                if (speaker == "moon" && saveState.miscWorldSaveData.SLOracleState != null &&
                    saveState.miscWorldSaveData.SLOracleState.playerEncountersWithMark < 1)
                    saveState.miscWorldSaveData.SLOracleState.playerEncountersWithMark = 1;
            }
            cache.HasInfectedOracle = true;
            EnsureAura(state, self, room);
            ClearEvictionState(self, room);
            ApplyInfectedDailyBehavior(self, room, state, frozen);

            if (state.Orbs != null && !state.Orbs.slatedForDeletetion && state.Orbs.room == room)
            {
                int finalIndex = result.EnteredStage > 0 ? result.EnteredStage - 1 : OracleInfectionOrbsEffect.OrbCount - 1;
                state.Orbs.TriggerFinalAbsorb(finalIndex, () => TriggerCompletionBurst(self, room));
            }
            else
            {
                TriggerCompletionBurst(self, room);
            }

            logInfo?.Invoke($"Oracle infected permanently: {speaker} at cycle {cycle}.");
            return;
        }

        if (!frozen && meditatingInRange)
            ApplyResistanceBehavior(self, room, state, activeMedPlayer, activeMedPlayers);
    }

    private void FindTier10RadiancePlayers(Room room, Oracle oracle, out bool anyEligible,
        out Player primaryMeditating, out List<Player> allMeditating)
    {
        anyEligible = false;
        primaryMeditating = null;
        allMeditating = null;
        float bestDist = float.MaxValue;
        float maxRadius = interactionRadius.Value;

        List<AbstractCreature> players = room.game?.Players;
        if (players == null) return;

        for (int i = 0; i < players.Count; i++)
        {
            if (players[i]?.realizedCreature is not Player player || player.room != room || player.dead) continue;
            if (!isRadiance(player)) continue;
            if (!DivineProgression.TryGetTier(player, out int tier) || tier < 10) continue;

            anyEligible = true;
            if (!isMeditating(player)) continue;
            float dist = Vector2.Distance(player.mainBodyChunk.pos, oracle.firstChunk.pos);
            if (dist > maxRadius) continue;

            allMeditating ??= new List<Player>(2);
            allMeditating.Add(player);
            if (dist < bestDist)
            {
                bestDist = dist;
                primaryMeditating = player;
            }
        }
    }

    private static void EnsureOrbs(OracleRuntimeState state, Oracle oracle, Room room)
    {
        if (state.Orbs != null && !state.Orbs.slatedForDeletetion && state.Orbs.room == room) return;
        state.Orbs?.Destroy();
        state.Orbs = new OracleInfectionOrbsEffect(oracle);
        room.AddObject(state.Orbs);
    }

    private static void EnsureAura(OracleRuntimeState state, Oracle oracle, Room room)
    {
        if (state.Aura != null && !state.Aura.slatedForDeletetion && state.Aura.room == room) return;
        state.Aura?.Destroy();
        state.Aura = new OracleInfectedAuraEffect(oracle);
        room.AddObject(state.Aura);
    }

    private static void EnsureOvergrowth(OracleRuntimeState state, Oracle oracle, Room room, string speaker)
    {
        if (state.Overgrowth != null && !state.Overgrowth.slatedForDeletetion && state.Overgrowth.room == room) return;
        state.Overgrowth?.Destroy();
        state.Overgrowth = new OracleOvergrowthEffect(oracle, room, speaker);
        room.AddObject(state.Overgrowth);
    }

    private static void ClearEvictionState(Oracle oracle, Room room)
    {
        room.lockedShortcuts.Clear();
        if (oracle.oracleBehavior is SLOracleBehavior sl)
        {
            sl.protest = false;
            sl.armsProtest = false;
            return;
        }
        if (oracle.oracleBehavior is SSOracleBehavior ss)
        {
            ss.killFac = 0f;
            ss.getToWorking = 1f;
            if (ss.currSubBehavior is SSOracleBehavior.ThrowOutBehavior tob)
                tob.telekinThrowOut = false;
            if (ss.action == SSOracleBehavior.Action.ThrowOut_ThrowOut ||
                ss.action == SSOracleBehavior.Action.ThrowOut_SecondThrowOut ||
                ss.action == SSOracleBehavior.Action.ThrowOut_KillOnSight ||
                ss.action == SSOracleBehavior.Action.ThrowOut_Polite_ThrowOut)
            {
                ss.NewAction(SSOracleBehavior.Action.General_Idle);
            }
        }
    }

    private static void TriggerCompletionBurst(Oracle oracle, Room room)
    {
        if (oracle == null || room == null || oracle.slatedForDeletetion || oracle.room != room) return;
        room.AddObject(new OracleInfectionBurstEffect(oracle.firstChunk.pos));
        room.ScreenMovement(oracle.firstChunk.pos, Vector2.zero, 0.45f);
        room.PlaySound(SoundID.SS_AI_Give_The_Mark_Boom, oracle.firstChunk, false, 0.8f, 0.8f);
    }

    private void ApplyResistanceBehavior(Oracle oracle, Room room, OracleRuntimeState state,
        Player primaryPlayer, List<Player> activePlayers)
    {
        if (oracle.oracleBehavior is SLOracleBehavior sl)
        {
            sl.holdKnees = false;
            sl.protest = true;
            sl.armsProtest = true;
            sl.protestCounter += 1f / 22f;
            sl.lookPoint = primaryPlayer.mainBodyChunk.pos;

            float awaySign = oracle.firstChunk.pos.x >= primaryPlayer.mainBodyChunk.pos.x ? 1f : -1f;
            float nextX = oracle.firstChunk.pos.x + awaySign * 26f;
            float minX = Math.Max(20f, state.HomeX - 110f);
            float maxX = Math.Min(room.PixelWidth - 20f, state.HomeX + 110f);
            if (nextX >= minX && nextX <= maxX &&
                !room.GetTile(new Vector2(nextX, oracle.firstChunk.pos.y)).Solid &&
                !room.GetTile(new Vector2(nextX, oracle.bodyChunks[1].pos.y)).Solid)
            {
                oracle.firstChunk.vel.x += awaySign * 0.52f;
                oracle.bodyChunks[1].vel.x += awaySign * 0.40f;
            }
            return;
        }

        if (oracle.oracleBehavior is SSOracleBehavior ss)
        {
            ss.movementBehavior = SSOracleBehavior.MovementBehavior.KeepDistance;
            ss.lookPoint = primaryPlayer.mainBodyChunk.pos;

            GetSafeAirBounds(oracle, room, out float minX, out float maxX, out float minY, out float maxY);
            Vector2 center = new((minX + maxX) * 0.5f, Mathf.Lerp(minY, maxY, 0.56f));
            Vector2 away = oracle.firstChunk.pos - primaryPlayer.mainBodyChunk.pos;
            Vector2 awayDir = away.sqrMagnitude > 1f ? away.normalized : Vector2.up;
            Vector2 perp = new(-awayDir.y, awayDir.x);

            state.OrbitAngle += 0.038f;
            Vector2 desired = center + awayDir * 165f + perp * (Mathf.Sin(state.OrbitAngle) * 85f);
            desired.x = Mathf.Clamp(desired.x, minX, maxX);
            desired.y = Mathf.Clamp(desired.y, minY, maxY);
            if (room.GetTile(desired).Solid) desired = center;

            Vector2 vel = Vector2.ClampMagnitude(desired - oracle.bodyChunks[0].pos, 80f) / 80f * 4.5f;
            oracle.bodyChunks[0].vel = Vector2.Lerp(oracle.bodyChunks[0].vel, vel, 0.35f);
            if (oracle.bodyChunks.Length > 1)
            {
                Vector2 lowerTarget = oracle.bodyChunks[0].pos + new Vector2(0f, -10f);
                Vector2 lowerVel = Vector2.ClampMagnitude(lowerTarget - oracle.bodyChunks[1].pos, 40f) / 40f * 3.5f;
                oracle.bodyChunks[1].vel = Vector2.Lerp(oracle.bodyChunks[1].vel, lowerVel, 0.35f);
            }

            if (activePlayers != null && (state.SimulationTick % 70) < 14)
            {
                for (int i = 0; i < activePlayers.Count; i++)
                {
                    Player p = activePlayers[i];
                    Vector2 pushDir = p.mainBodyChunk.pos - oracle.firstChunk.pos;
                    pushDir = pushDir.sqrMagnitude > 1f ? pushDir.normalized : Vector2.up;
                    if (Vector2.Dot(p.mainBodyChunk.vel, pushDir) < 1.6f)
                    {
                        p.mainBodyChunk.vel += pushDir * 0.10f;
                        if (p.bodyChunks.Length > 1) p.bodyChunks[1].vel += pushDir * 0.08f;
                    }
                    playerStates.GetValue(p, _ => new PlayerInfectionState()).LastPushedTick = state.UpdateSerial;
                }
            }
        }
    }

    private void ApplyInfectedDailyBehavior(Oracle oracle, Room room, OracleRuntimeState state, bool frozen)
    {
        FindNearestRadiance(room, oracle, out Player nearest, out float dist);

        if (oracle.oracleBehavior is SLOracleBehavior sl)
        {
            sl.protest = false;
            sl.armsProtest = false;
            if (sl.InSitPosition && sl.holdingObject == null) sl.holdKnees = true;
            sl.lookPoint = (nearest != null && dist <= 240f)
                ? nearest.mainBodyChunk.pos
                : oracle.firstChunk.pos + new Vector2(0f, -60f);
            return;
        }

        if (oracle.oracleBehavior is SSOracleBehavior ss)
        {
            ss.killFac = 0f;
            ss.getToWorking = 1f;
            oracle.suppressConnectionFires = true;
            if (ss.currSubBehavior is SSOracleBehavior.ThrowOutBehavior tob)
                tob.telekinThrowOut = false;

            if (ss.action == SSOracleBehavior.Action.ThrowOut_KillOnSight ||
                ss.action == SSOracleBehavior.Action.ThrowOut_ThrowOut ||
                ss.action == SSOracleBehavior.Action.ThrowOut_Polite_ThrowOut)
                ss.NewAction(SSOracleBehavior.Action.General_Idle);

            ss.movementBehavior = SSOracleBehavior.MovementBehavior.Idle;
            ss.lookPoint = (nearest != null && dist <= 280f)
                ? nearest.mainBodyChunk.pos
                : oracle.firstChunk.pos + new Vector2(0f, -70f);

            if (!frozen)
            {
                GetSafeAirBounds(oracle, room, out float minX, out float maxX, out float minY, out float maxY);
                Vector2 hover = new(
                    (minX + maxX) * 0.5f,
                    Mathf.Lerp(minY, maxY, 0.62f) + Mathf.Sin(state.SimTime * 0.035f) * 6f);
                Vector2 desiredVel = Vector2.ClampMagnitude((hover - oracle.bodyChunks[0].pos) * 0.06f, 1.8f);
                oracle.bodyChunks[0].vel = Vector2.Lerp(oracle.bodyChunks[0].vel, desiredVel, 0.25f);
                if (oracle.bodyChunks.Length > 1)
                {
                    Vector2 lowerTarget = oracle.bodyChunks[0].pos + new Vector2(0f, -12f);
                    Vector2 lowerVel = Vector2.ClampMagnitude((lowerTarget - oracle.bodyChunks[1].pos) * 0.12f, 1.8f);
                    oracle.bodyChunks[1].vel = Vector2.Lerp(oracle.bodyChunks[1].vel, lowerVel, 0.25f);
                }
            }
        }
    }

    private void FindNearestRadiance(Room room, Oracle oracle, out Player nearest, out float bestDist)
    {
        nearest = null;
        bestDist = float.MaxValue;
        List<AbstractCreature> players = room.game?.Players;
        if (players == null) return;
        for (int i = 0; i < players.Count; i++)
        {
            if (players[i]?.realizedCreature is not Player player || player.room != room || player.dead) continue;
            if (!isRadiance(player)) continue;
            float dist = Vector2.Distance(player.mainBodyChunk.pos, oracle.firstChunk.pos);
            if (dist < bestDist)
            {
                bestDist = dist;
                nearest = player;
            }
        }
    }

    private static void GetSafeAirBounds(Oracle oracle, Room room, out float minX, out float maxX, out float minY, out float maxY)
    {
        if (oracle.arm?.cornerPositions != null && oracle.arm.cornerPositions.Length >= 4)
        {
            minX = oracle.arm.cornerPositions[0].x + 40f;
            maxX = oracle.arm.cornerPositions[1].x - 40f;
            minY = oracle.arm.cornerPositions[2].y + 50f;
            maxY = oracle.arm.cornerPositions[0].y - 40f;
            return;
        }
        minX = 120f;
        maxX = Math.Max(160f, room.PixelWidth - 120f);
        minY = 120f;
        maxY = Math.Max(160f, room.PixelHeight - 120f);
    }

    private void SpeakResistanceLine(Oracle oracle, string speaker, int stage, RainWorldGame game)
    {
        string root = getDialogueRoot?.Invoke();
        if (string.IsNullOrEmpty(root)) return;

        string relative = speaker + "/infect_stage_" + stage;
        string path = Path.Combine(root, speaker, "infect_stage_" + stage + ".txt");

        OracleScript script;
        try
        {
            FindNearestRadiance(oracle.room, oracle, out Player player, out _);
            int Tier() => player != null && DivineProgression.TryGetTier(player, out int t) ? t : 10;
            double Faith() => player != null && getFaith != null ? getFaith(player) : 100d;
            script = OracleScript.Read(path, Tier, Faith);
        }
        catch (Exception error)
        {
            logWarning?.Invoke($"[Dialogue] {relative}.txt：{error.Message}；跳过该文件。");
            return;
        }

        if (script.Lines.Count == 0) return;

        if (oracle.oracleBehavior is SLOracleBehaviorHasMark slMark && slMark.currentConversation != null)
        {
            slMark.currentConversation.Destroy();
            slMark.currentConversation = null;
        }
        else if (oracle.oracleBehavior is SSOracleBehavior ss && ss.conversation != null)
        {
            ss.conversation.Destroy();
            ss.conversation = null;
        }

        DialogBox box = oracle.oracleBehavior?.dialogBox;
        if (box == null && game?.cameras != null && game.cameras.Length > 0 && game.cameras[0]?.hud != null)
        {
            if (game.cameras[0].hud.dialogBox == null) game.cameras[0].hud.InitDialogBox();
            box = game.cameras[0].hud.dialogBox;
        }
        if (box == null) return;

        box.Interrupt(script.Lines[0].Text, 10);
        for (int i = 1; i < script.Lines.Count; i++)
            box.NewMessage(script.Lines[i].Text, 10);
    }

    private void OracleGraphicsDrawSprites(On.OracleGraphics.orig_DrawSprites orig, OracleGraphics self,
        RoomCamera.SpriteLeaser sLeaser, RoomCamera rCam, float timeStacker, Vector2 camPos)
    {
        orig(self, sLeaser, rCam, timeStacker, camPos);
        if (self?.oracle == null || !IsOracleInfected(self.oracle)) return;
        float simTime = oracleStates.TryGetValue(self.oracle, out OracleRuntimeState state) ? state.SimTime : 0f;
        float t = OracleInfectionPalette.IsPaused(self.oracle.room) ? 0f : timeStacker;
        OracleInfectedTint.Apply(self, sLeaser, simTime + t);
    }

    private void SLSwarmerUpdate(On.SLOracleSwarmer.orig_Update orig, SLOracleSwarmer self, bool eu)
    {
        orig(self, eu);
        ApplySwarmerStagnation(self, isSS: false);
    }

    private void SSSwarmerUpdate(On.SSOracleSwarmer.orig_Update orig, SSOracleSwarmer self, bool eu)
    {
        orig(self, eu);
        ApplySwarmerStagnation(self, isSS: true);
    }

    private void ApplySwarmerStagnation(OracleSwarmer swarmer, bool isSS)
    {
        if (swarmer?.room == null || (swarmer.grabbedBy != null && swarmer.grabbedBy.Count > 0)) return;
        if (!IsRoomInfectedFast(swarmer.room)) return;

        swarmer.firstChunk.vel.y += swarmer.room.gravity * swarmer.affectedByGravity;
        if (isSS && swarmer is SSOracleSwarmer ss && ss.mode == SSOracleSwarmer.MovementMode.Swarm)
            ss.firstChunk.vel -= ss.travelDirection * (0.64f * (1f - ss.room.gravity * ss.affectedByGravity));

        swarmer.firstChunk.vel *= 0.80f;
        swarmer.revolveSpeed *= 0.7f;
    }

    private void SLSwarmerDrawSprites(On.SLOracleSwarmer.orig_DrawSprites orig, SLOracleSwarmer self,
        RoomCamera.SpriteLeaser sLeaser, RoomCamera rCam, float timeStacker, Vector2 camPos)
    {
        orig(self, sLeaser, rCam, timeStacker, camPos);
        ApplySwarmerTint(self, sLeaser);
    }

    private void SSSwarmerDrawSprites(On.SSOracleSwarmer.orig_DrawSprites orig, SSOracleSwarmer self,
        RoomCamera.SpriteLeaser sLeaser, RoomCamera rCam, float timeStacker, Vector2 camPos)
    {
        orig(self, sLeaser, rCam, timeStacker, camPos);
        ApplySwarmerTint(self, sLeaser);
    }

    private void ApplySwarmerTint(OracleSwarmer swarmer, RoomCamera.SpriteLeaser leaser)
    {
        if (swarmer?.room == null || leaser?.sprites == null || leaser.sprites.Length < 5) return;
        if (!IsRoomInfectedFast(swarmer.room)) return;

        leaser.sprites[0].isVisible = swarmer.lastVisible;
        leaser.sprites[0].color = OracleInfectionPalette.SwarmerBodyOrange;
        for (int i = 1; i <= 3; i++)
            leaser.sprites[i].color = OracleInfectionPalette.SwarmerBodyOrange;
        leaser.sprites[4].color = OracleInfectionPalette.SwarmerCoreGold;
    }
}
