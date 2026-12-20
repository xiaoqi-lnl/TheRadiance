using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using RWCustom;
using UnityEngine;

namespace TheRadiance;

internal sealed class MothFamiliarSystem
{
    private const string CharacterId = "Radiance";
    private const string FamiliarEntityTag = "THERADIANCE_MOTH_FAMILIAR";

    private static readonly MethodInfo TemplateCloneMethod =
        typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic);

    private sealed class FamiliarRuntime
    {
        internal int AttackCooldownTicks;
        internal float AnimationPhase;
        internal int DustTick;
        internal int StuckAwayTicks;
        internal int AgeCycles;
        internal int PipeFollowTicks;
        internal int LastFollowedShortcutTick;
        internal Vector2 WanderOffset;
        internal int WanderRetargetTicks;
        internal bool ReturningToOwner;
        internal Creature ForageTarget;
        internal int ForageDrainTicks;
        internal LightSource Light;
    }

    private sealed class DreamEggRuntime
    {
        internal readonly AbstractCreature AbstractGrub;
        internal readonly Room SpawnRoom;
        internal readonly AbstractRoom SpawnAbstractRoom;
        internal readonly string SourceRoomName;
        internal readonly bool IsNaturalRoomEgg;
        internal MothEggEffect Effect;

        internal DreamEggRuntime(
            AbstractCreature abstractGrub,
            Room spawnRoom,
            string sourceRoomName,
            bool isNaturalRoomEgg)
        {
            AbstractGrub = abstractGrub;
            SpawnRoom = spawnRoom;
            SpawnAbstractRoom = spawnRoom?.abstractRoom;
            SourceRoomName = sourceRoomName;
            IsNaturalRoomEgg = isNaturalRoomEgg;
        }
    }

    private sealed class FamiliarSession
    {
        internal readonly RainWorldGame Game;
        internal readonly SaveState Save;
        internal readonly MothFamiliarData Data;
        internal readonly HashSet<string> CollectedRooms = new(StringComparer.OrdinalIgnoreCase);
        internal readonly List<AbstractCreature> Familiars = new();
        internal readonly HashSet<AbstractCreature> FamiliarSet = new();
        internal readonly Dictionary<AbstractCreature, FamiliarRuntime> Runtimes = new();
        internal readonly Dictionary<AbstractCreature, DreamEggRuntime> dreamEggs = new();
        internal bool InitialSpawnDone;
        internal Room LastEggCheckedRoom;
        internal int Tick;
        internal Room LastOwnerNormalShortcutRoom;
        internal IntVector2? LastOwnerNormalShortcutStart;
        internal int LastOwnerNormalShortcutTick;
        internal readonly FamiliarButton Button = new();

        internal FamiliarSession(RainWorldGame game, SaveState save, MothFamiliarData data)
        {
            Game = game;
            Save = save;
            Data = data;
        }
    }

    private static MothFamiliarSystem activeSystem;

    private readonly Func<Player, bool> isRadiance;
    private readonly Func<Player, FaithState> stateFor;
    private readonly PlagueSystem plague;
    private readonly Action<string> showNotice;
    private readonly Action<string> logInfo;
    private readonly Action<string> logWarning;
    private readonly Func<int> eggFaithSegment;
    private readonly Func<float> eggRoomSpawnChance;
    private readonly Func<float> eggMeditationSeconds;
    private readonly Func<float> alertRadius;
    private readonly Func<float> attackCooldownSeconds;
    private readonly Func<bool> debugEnabled;
    private readonly Func<KeyCode> debugSpawnEggKey, commandKey;

    private ConditionalWeakTable<RainWorldGame, FamiliarSession> sessions = new();
    private readonly Dictionary<AbstractCreature, FamiliarSession> familiarToSession = new();
    private readonly Dictionary<AbstractCreature, FamiliarSession> eggToSession = new();
    private bool attached;
    private bool watcherHooksAttached;
    private bool watcherUnavailableLogged;
    private bool allowIntentionalPipeFollow;
    private int lastDebugSpawnFrame = -1;

    internal MothFamiliarSystem(
        Func<Player, bool> isRadiance,
        Func<Player, FaithState> stateFor,
        PlagueSystem plague,
        Action<string> showNotice,
        Action<string> logInfo,
        Action<string> logWarning,
        Func<int> eggFaithSegment,
        Func<float> eggRoomSpawnChance,
        Func<float> eggMeditationSeconds,
        Func<float> alertRadius,
        Func<float> attackCooldownSeconds,
        Func<bool> debugEnabled,
        Func<KeyCode> debugSpawnEggKey, Func<KeyCode> commandKey = null)
    {
        this.isRadiance = isRadiance ?? throw new ArgumentNullException(nameof(isRadiance));
        this.stateFor = stateFor ?? throw new ArgumentNullException(nameof(stateFor));
        this.plague = plague ?? throw new ArgumentNullException(nameof(plague));
        this.showNotice = showNotice;
        this.logInfo = logInfo;
        this.logWarning = logWarning;
        this.eggFaithSegment = eggFaithSegment;
        this.eggRoomSpawnChance = eggRoomSpawnChance;
        this.eggMeditationSeconds = eggMeditationSeconds;
        this.alertRadius = alertRadius;
        this.attackCooldownSeconds = attackCooldownSeconds;
        this.debugEnabled = debugEnabled;
        this.debugSpawnEggKey = debugSpawnEggKey;
        this.commandKey = commandKey;
    }

    internal decimal EggFaithSegmentDecimal =>
        Math.Max(5m, Math.Min(50m, eggFaithSegment?.Invoke() ?? (int)MothFamiliarRules.DefaultEggFaithSegment));

    internal void Attach()
    {
        if (attached) return;
        attached = true;
        activeSystem = this;
        PlagueSystem.IsProtectedFamiliar = IsFamiliarOrEggCreature;
        PlagueSystem.IsProtectedFamiliarAbstract = IsFamiliarOrEggAbstract;

        On.RainWorldGame.Update += GameUpdate;
        On.RainWorldGame.ShutDownProcess += GameShutdown;
        On.Creature.Die += CreatureDie;
        On.Creature.Grab += CreatureGrab;
        On.ShortcutHandler.SuckInCreature += ShortcutSuckInCreature;
        On.AbstractCreatureAI.Update += AbstractAIUpdate;
        IL.Room.Update += RoomUpdateSkipFriendlyCollision;

        try
        {
            On.BigMothAbstractAI.AbstractBehavior += MothAbstractBehavior;
            On.Watcher.BigMoth.Update += MothUpdate;
            On.Watcher.BigMoth.AccessSkyGate += MothAccessSkyGate;
            On.Watcher.BigMothAI.Update += MothAIUpdate;
            On.Watcher.BigMothAI.IUseARelationshipTracker_UpdateDynamicRelationship += MothUpdateDynamicRelationship;
            On.Watcher.BigMothGraphics.ApplyPalette += MothApplyPalette;
            On.Watcher.BigMothGraphics.DrawSprites += MothDrawSprites;
            On.Watcher.MothGrubGraphics.ApplyPalette += MothGrubApplyPalette;
            On.Watcher.MothGrubGraphics.DrawSprites += MothGrubDrawSprites;
            watcherHooksAttached = true;
        }
        catch (Exception ex)
        {
            watcherHooksAttached = false;
            LogWatcherUnavailableOnce("Watcher moth hooks unavailable: " + ex.Message);
        }
    }

    internal void Detach()
    {
        if (!attached) return;
        attached = false;
        if (ReferenceEquals(activeSystem, this)) activeSystem = null;
        if (PlagueSystem.IsProtectedFamiliar == (Func<Creature, bool>)IsFamiliarOrEggCreature)
            PlagueSystem.IsProtectedFamiliar = null;
        if (PlagueSystem.IsProtectedFamiliarAbstract == (Func<AbstractCreature, bool>)IsFamiliarOrEggAbstract)
            PlagueSystem.IsProtectedFamiliarAbstract = null;

        On.RainWorldGame.Update -= GameUpdate;
        On.RainWorldGame.ShutDownProcess -= GameShutdown;
        On.Creature.Die -= CreatureDie;
        On.Creature.Grab -= CreatureGrab;
        On.ShortcutHandler.SuckInCreature -= ShortcutSuckInCreature;
        On.AbstractCreatureAI.Update -= AbstractAIUpdate;
        IL.Room.Update -= RoomUpdateSkipFriendlyCollision;

        if (watcherHooksAttached)
        {
            try
            {
                On.BigMothAbstractAI.AbstractBehavior -= MothAbstractBehavior;
                On.Watcher.BigMoth.Update -= MothUpdate;
                On.Watcher.BigMoth.AccessSkyGate -= MothAccessSkyGate;
                On.Watcher.BigMothAI.Update -= MothAIUpdate;
                On.Watcher.BigMothAI.IUseARelationshipTracker_UpdateDynamicRelationship -= MothUpdateDynamicRelationship;
                On.Watcher.BigMothGraphics.ApplyPalette -= MothApplyPalette;
                On.Watcher.BigMothGraphics.DrawSprites -= MothDrawSprites;
                On.Watcher.MothGrubGraphics.ApplyPalette -= MothGrubApplyPalette;
                On.Watcher.MothGrubGraphics.DrawSprites -= MothGrubDrawSprites;
            }
            catch (Exception ex)
            {
                logWarning?.Invoke("[MothFamiliar] Error detaching Watcher hooks: " + ex.Message);
            }
            watcherHooksAttached = false;
        }

        ClearAllRuntimeState();
    }

    private static bool HasFamiliarTag(AbstractCreature abs) =>
        abs?.state is Watcher.BigMoth.BigMothState ms
        && ms.unrecognizedSaveStrings != null
        && ms.unrecognizedSaveStrings.ContainsKey(FamiliarEntityTag);

    internal bool IsFamiliarCreature(Creature creature) =>
        creature != null && IsFamiliarAbstract(creature.abstractCreature);

    internal bool IsFamiliarAbstract(AbstractCreature abs) =>
        abs != null && (familiarToSession.ContainsKey(abs) || HasFamiliarTag(abs));

    internal bool IsDreamEggCreature(Creature creature) =>
        creature?.abstractCreature != null && eggToSession.ContainsKey(creature.abstractCreature);

    internal bool IsDreamEggAbstract(AbstractCreature abs) =>
        abs != null && eggToSession.ContainsKey(abs);

    internal bool IsFamiliarOrEggCreature(Creature creature) =>
        IsFamiliarCreature(creature) || IsDreamEggCreature(creature);

    internal bool IsFamiliarOrEggAbstract(AbstractCreature abs) =>
        IsFamiliarAbstract(abs) || IsDreamEggAbstract(abs);

    internal (int EggCount, int ReadyCount, decimal Segment, decimal InvestedFaith) GetHudStatus(Player player)
    {
        RainWorldGame game = player?.room?.game ?? FaithCarryover.GameFromWorld(player?.abstractCreature?.world);
        return GetHudStatus(game);
    }

    internal (int EggCount, int ReadyCount, decimal Segment, decimal InvestedFaith) GetHudStatus(RainWorldGame game)
    {
        decimal seg = EggFaithSegmentDecimal;
        if (game != null && sessions.TryGetValue(game, out FamiliarSession session))
            return (session.Data.EggCycles.Count, session.Data.ReadyEggCount, seg, session.Data.InvestedFaith);
        return (0, 0, seg, 0m);
    }

    internal void SyncPlayerBonus(Player player, FaithState faith)
    {
        if (player == null || faith == null || !isRadiance(player)) return;
        RainWorldGame game = player.room?.game ?? FaithCarryover.GameFromWorld(player.abstractCreature?.world);
        if (!IsRadianceStory(game)) return;
        SaveState save = game.GetStorySession?.saveState;
        if (save == null) return;
        FamiliarSession session = GetOrCreateSession(game, save);
        if (session == null) return;
        SyncSessionFaithWithEggs(session, faith);
    }

    private decimal DepositSessionEggOverflow(FamiliarSession session, FaithState faith, bool allowDeposit)
    {
        decimal seg = EggFaithSegmentDecimal;
        decimal totalRequired = session.Data.EggCycles.Count * seg;
        if (session.Data.InvestedFaith < 0m) session.Data.InvestedFaith = 0m;
        if (session.Data.InvestedFaith > totalRequired) session.Data.InvestedFaith = totalRequired;

        decimal remainingNeeded = Math.Max(0m, totalRequired - session.Data.InvestedFaith);
        if (allowDeposit && remainingNeeded > 0m && faith != null && faith.ExactRemaining > FaithState.Maximum)
        {
            decimal deposited = faith.DepositOverflow(remainingNeeded);
            if (deposited > 0m)
            {
                session.Data.InvestedFaith += deposited;
                remainingNeeded = Math.Max(0m, totalRequired - session.Data.InvestedFaith);
            }
        }
        return remainingNeeded;
    }

    private void SyncSessionFaithWithEggs(FamiliarSession session, FaithState faith)
    {
        decimal remainingNeeded = DepositSessionEggOverflow(session, faith, allowDeposit: true);
        if (faith.BonusMaximum != remainingNeeded)
            faith.SetBonusMaximum(remainingNeeded);
    }

    internal static void CommitHibernation(RainWorldGame game, SaveState save)
    {
        if (game == null || save == null || !game.IsStorySession
            || game.StoryCharacter == null || game.StoryCharacter.value != CharacterId
            || save.saveStateNumber == null || save.saveStateNumber.value != CharacterId)
            return;

        if (!FaithCarryover.TryGetNormalSaveEntries(save, out IList<string> entries))
            return;

        MothFamiliarSystem sys = activeSystem;
        FamiliarSession session = null;
        if (sys != null && sys.sessions.TryGetValue(game, out FamiliarSession activeSession)
            && ReferenceEquals(activeSession.Save, save))
        {
            session = activeSession;
        }

        MothFamiliarData data = session != null ? session.Data : MothFamiliarSave.Read(entries);
        bool hadEntry = MothFamiliarSave.HasEntry(entries);

        int primarySlot = -1;
        FaithState primaryState = null;
        if (game.Players != null)
        {
            foreach (AbstractCreature absPlayer in game.Players)
            {
                if (absPlayer?.realizedCreature is not Player player
                    || player.dead
                    || player.SlugCatClass == null
                    || player.SlugCatClass.value != CharacterId
                    || player.playerState == null)
                    continue;
                int slot = player.playerState.playerNumber;
                if (slot < 0) continue;
                if (!FaithCarryover.TryGetState(game, save, slot, out FaithState candidate) || !candidate.CanHibernate)
                    continue;
                if (primarySlot < 0 || slot < primarySlot)
                {
                    primarySlot = slot;
                    primaryState = candidate;
                }
            }
        }

        if (primaryState == null) return;

        decimal eggCost = sys?.EggFaithSegmentDecimal ?? MothFamiliarRules.DefaultEggFaithSegment;
        MothHibernationResult result = MothFamiliarRules.SettleHibernation(data, primaryState.ExactRemaining, eggCost);

        if (hadEntry || data.LivingCount > 0 || data.EggCycles.Count > 0)
            MothFamiliarSave.Write(entries, data);

        decimal nextBonus = Math.Max(0m, data.EggCycles.Count * eggCost - data.InvestedFaith);
        primaryState.ApplyHibernationSettlement(result.PostHatchFaithForCarryover, nextBonus);

        if (game.Players != null)
        {
            foreach (AbstractCreature absPlayer in game.Players)
            {
                if (absPlayer?.realizedCreature is not Player player
                    || player.dead
                    || player.SlugCatClass == null
                    || player.SlugCatClass.value != CharacterId
                    || player.playerState == null)
                    continue;
                int slot = player.playerState.playerNumber;
                if (slot < 0 || slot == primarySlot) continue;
                if (FaithCarryover.TryGetState(game, save, slot, out FaithState otherState))
                    otherState.ApplyHibernationSettlement(Math.Min(FaithState.Maximum, otherState.ExactRemaining), nextBonus);
            }
        }

        sys?.logInfo?.Invoke(
            $"[MothFamiliar] Hibernation settled: hatched={result.HatchedCount}, living={result.LivingCount}, eggs={result.RemainingEggCount}, invested={data.InvestedFaith:F2}, carryover={result.PostHatchFaithForCarryover:F2}.");
    }

    private FamiliarSession GetOrCreateSession(RainWorldGame game, SaveState save)
    {
        if (game == null || save == null) return null;
        if (sessions.TryGetValue(game, out FamiliarSession existing) && ReferenceEquals(existing.Save, save))
            return existing;

        if (existing != null)
        {
            CleanupSessionFamiliars(existing);
            sessions.Remove(game);
        }

        MothFamiliarData data = FaithCarryover.TryGetNormalSaveEntries(save, out IList<string> entries)
            ? MothFamiliarSave.Read(entries)
            : new MothFamiliarData();
        var created = new FamiliarSession(game, save, data);
        sessions.Add(game, created);
        return created;
    }

    private void GameUpdate(On.RainWorldGame.orig_Update orig, RainWorldGame self)
    {
        orig(self);
        if (!IsRadianceStory(self)) return;

        SaveState save = self.GetStorySession?.saveState;
        if (save == null) return;

        FamiliarSession session = GetOrCreateSession(self, save);
        if (session == null) return;

        SyncAllPlayerBonuses(self, session);

        bool paused = SwordMath.IsSimulationPaused(self.pauseMenu != null, self.pauseUpdate, self.GamePaused);
        KeyCode key = commandKey?.Invoke() ?? KeyCode.R;
        bool down = key != KeyCode.None && Input.GetKey(key);
        if (paused) { session.Button.Step(down, false); return; }

        session.Tick++;

        foreach (KeyValuePair<AbstractCreature, FamiliarRuntime> pair in session.Runtimes)
        {
            FamiliarRuntime rt = pair.Value;
            if (rt == null || rt.PipeFollowTicks <= 0) continue;
            Creature realized = pair.Key?.realizedCreature;
            if (realized != null && !realized.inShortcut && realized.room != null)
                rt.PipeFollowTicks = 0;
            else
                rt.PipeFollowTicks--;
        }

        Player owner = FindPrimaryRadiance(self);
        if (owner == null || owner.room == null)
        {
            session.Button.Step(down, false);
            return;
        }

        EnsureInitialSpawn(session, owner);
        PruneDeadFamiliars(session, owner);
        PruneDreamEggs(session);
        HandleDebugSpawnHotkey(session, owner);

        if (!owner.dead) session.Data.HealResting();
        bool ready = !owner.inShortcut && !owner.enteringShortCut.HasValue && owner.room.shortCutsReady;
        if (ready) TrySpawnRoomEgg(session, owner);
        bool canMove = ready && owner.room.readyForAI;
        var action = session.Button.Step(down, canMove && !owner.dead && owner.Consious && owner.grabbedBy.Count == 0);
        if (!canMove) return;
        if (action != FamiliarCommand.None) CommandFamiliars(session, owner, action);
        TransferFamiliarsToRoom(session, owner);
    }

    private static bool Held(AbstractCreature abs) => abs?.realizedCreature?.grabbedBy?.Count > 0;

    private void CommandFamiliars(FamiliarSession session, Player owner, FamiliarCommand action)
    {
        var data = session.Data;
        if (data.LivingCount == 0) { showNotice?.Invoke("尚无蛾子眷属"); return; }
        if (session.Familiars.Count != data.ActiveCount) return;
        if (action == FamiliarCommand.Rest)
        {
            int stored = 0;
            List<MothDreamSnapshot> recalledVisible = null;
            for (int i = session.Familiars.Count - 1; i >= 0; i--)
            {
                var abs = session.Familiars[i];
                if (Held(abs) || abs?.state is not HealthState health || !health.alive || abs.slatedForDeletion) continue;
                bool hasVisible = TryCaptureVisibleFamiliarSnapshot(abs, owner.room, out MothDreamSnapshot snap);
                data.Rest(i, health.health);
                RemoveFamiliarTrackingOnly(session, abs);
                RemoveCreatureFromShortcutsIfPresent(session, abs);
                DisposeAbstractFamiliar(abs);
                stored++;
                if (hasVisible)
                {
                    recalledVisible ??= new List<MothDreamSnapshot>();
                    recalledVisible.Add(snap);
                }
            }
            showNotice?.Invoke(data.ActiveCount > 0
                ? $"已收回 {stored} 只，另有 {data.ActiveCount} 只暂时无法收回"
                : stored == 0 ? "眷属已在梦境中" : $"已将 {stored} 只眷属收回梦境");
            if (stored == 0) return;
            if (FaithCarryover.TryGetNormalSaveEntries(session.Save, out IList<string> recallEntries))
                MothFamiliarSave.Write(recallEntries, data);
            TryPlayDreamRecallVisuals(owner, recalledVisible);
            return;
        }
        else if (data.ActiveCount > 0)
        {
            SummonAllFamiliarsToOwner(session, owner);
            return;
        }
        else
        {
            if (!TryGetBigMothTemplate(out CreatureTemplate template)) return;
            List<MothDreamSnapshot> awakened = null;
            while (data.RestHealth.Count > 0)
            {
                int i = data.ActiveCount;
                Vector2 pos = FindFollowSpawnPosition(owner.room, owner.mainBodyChunk.pos, i);
                SpawnFamiliar(session, owner.room, template, pos, i, data.LivingAges[i]);
                if (session.Familiars[i].state is HealthState health) health.health = data.RestHealth[0];
                data.RestHealth.RemoveAt(0);
                if (TryCaptureVisibleFamiliarSnapshot(session.Familiars[i], owner.room, out MothDreamSnapshot snap))
                {
                    awakened ??= new List<MothDreamSnapshot>();
                    awakened.Add(snap);
                }
            }
            showNotice?.Invoke($"已唤回 {data.ActiveCount} 只眷属");
            if (FaithCarryover.TryGetNormalSaveEntries(session.Save, out IList<string> wakeEntries))
                MothFamiliarSave.Write(wakeEntries, data);
            if (awakened != null && awakened.Count > 0)
                TryPlayDreamWakeVisuals(owner, awakened);
            return;
        }
    }

    private static bool TryCaptureVisibleFamiliarSnapshot(AbstractCreature abs, Room ownerRoom, out MothDreamSnapshot snapshot)
    {
        snapshot = default;
        if (abs?.realizedCreature is Creature c
            && ownerRoom != null
            && c.room == ownerRoom
            && !c.inShortcut
            && !c.enteringShortCut.HasValue
            && !c.slatedForDeletetion
            && c.bodyChunks != null
            && c.bodyChunks.Length > 0)
        {
            Vector2 pos = c is Watcher.BigMoth m && m.bodyChunks.Length > 1 ? m.bodyChunks[1].pos : c.firstChunk.pos;
            float scale = c is Watcher.BigMoth m2 ? m2.scale : 0.7f;
            snapshot = new MothDreamSnapshot(pos, scale);
            return true;
        }
        return false;
    }

    private void TryPlayDreamRecallVisuals(Player owner, IReadOnlyList<MothDreamSnapshot> recalledVisible)
    {
        try
        {
            MothDreamVisuals.PlayRecall(owner, recalledVisible);
        }
        catch { }
    }

    private void TryPlayDreamWakeVisuals(Player owner, IReadOnlyList<MothDreamSnapshot> awakened)
    {
        try
        {
            MothDreamVisuals.PlayWake(owner, awakened);
        }
        catch { }
    }

    private static void RemoveCreatureFromShortcutsIfPresent(FamiliarSession session, AbstractCreature abs)
    {
        if (abs.realizedCreature is Creature creature)
            RemoveCreatureFromShortcuts(session.Game?.shortcuts, creature);
    }

    private void GameShutdown(On.RainWorldGame.orig_ShutDownProcess orig, RainWorldGame self)
    {
        MothDreamVisuals.Clear(self);
        if (self != null && sessions.TryGetValue(self, out FamiliarSession session))
        {
            CleanupSessionFamiliars(session);
            sessions.Remove(self);
        }
        orig(self);
    }

    private void CreatureDie(On.Creature.orig_Die orig, Creature self)
    {
        orig(self);
        if (self != null && self.dead && self.abstractCreature != null)
        {
            if (familiarToSession.TryGetValue(self.abstractCreature, out FamiliarSession famSession))
                HandleFamiliarDeath(famSession, self.abstractCreature);
            if (eggToSession.TryGetValue(self.abstractCreature, out FamiliarSession eggSession))
                RemoveDreamEgg(eggSession, self.abstractCreature, disposeAbstract: false);
        }
    }

    private bool CreatureGrab(On.Creature.orig_Grab orig, Creature self, PhysicalObject obj, int grasp, int chunk,
        Creature.Grasp.Shareability shareability, float dominance, bool overrideEqual, bool pacifying)
    {
        if (IsFamiliarCreature(self) && obj is Creature target && (IsRadianceCreature(target) || IsFamiliarOrEggCreature(target)))
            return false;
        return orig(self, obj, grasp, chunk, shareability, dominance, overrideEqual, pacifying);
    }

    private void RoomUpdateSkipFriendlyCollision(ILContext il)
    {
        var probe = new ILCursor(il);
        if (!probe.TryGotoNext(MoveType.Before, i => i.MatchLdfld<BodyChunk>(nameof(BodyChunk.collideWithObjects))))
        {
            logWarning?.Invoke("[MothFamiliar] Room.Update IL hook skipped: first BodyChunk.collideWithObjects not found.");
            return;
        }
        Instruction firstInstr = probe.Next;
        probe.Goto(firstInstr, MoveType.After);
        if (!probe.TryGotoNext(MoveType.Before, i => i.MatchLdfld<BodyChunk>(nameof(BodyChunk.collideWithObjects))))
        {
            logWarning?.Invoke("[MothFamiliar] Room.Update IL hook skipped: second BodyChunk.collideWithObjects not found.");
            return;
        }
        Instruction secondInstr = probe.Next;

        var chunkAVar = new VariableDefinition(il.Import(typeof(BodyChunk)));
        var chunkBVar = new VariableDefinition(il.Import(typeof(BodyChunk)));
        il.Body.Variables.Add(chunkAVar);
        il.Body.Variables.Add(chunkBVar);

        var cursor = new ILCursor(il);
        cursor.Goto(firstInstr, MoveType.Before);
        cursor.Emit(OpCodes.Dup);
        cursor.Emit(OpCodes.Stloc, chunkAVar);

        cursor.Goto(secondInstr, MoveType.Before);
        cursor.Emit(OpCodes.Dup);
        cursor.Emit(OpCodes.Stloc, chunkBVar);

        cursor.Goto(secondInstr, MoveType.After);
        cursor.Emit(OpCodes.Ldloc, chunkAVar);
        cursor.Emit(OpCodes.Ldloc, chunkBVar);
        cursor.EmitDelegate<Func<bool, BodyChunk, BodyChunk, bool>>((origCollide, a, b) =>
            origCollide && !ShouldSkipCollisionBetween(a?.owner, b?.owner));
    }

    private bool ShouldSkipCollisionBetween(PhysicalObject a, PhysicalObject b)
    {
        if (a is not Creature ca || b is not Creature cb || ReferenceEquals(ca, cb))
            return false;
        return MothFamiliarRules.ShouldSkipFriendlyCollision(
            IsRadianceCreature(ca),
            IsFamiliarCreature(ca),
            IsRadianceCreature(cb),
            IsFamiliarCreature(cb));
    }

    private void ShortcutSuckInCreature(On.ShortcutHandler.orig_SuckInCreature orig,
        ShortcutHandler self, Creature creature, Room room, ShortcutData shortCut)
    {
        if (creature is Player player && isRadiance(player) && room != null && shortCut.shortCutType == ShortcutData.Type.Normal)
        {
            RainWorldGame game = room.game ?? FaithCarryover.GameFromWorld(player.abstractCreature?.world);
            if (game != null && sessions.TryGetValue(game, out FamiliarSession session))
            {
                session.LastOwnerNormalShortcutRoom = room;
                session.LastOwnerNormalShortcutStart = shortCut.StartTile;
                session.LastOwnerNormalShortcutTick = session.Tick;
            }
        }

        if (IsFamiliarCreature(creature))
        {
            if (allowIntentionalPipeFollow)
            {
                orig(self, creature, room, shortCut);
                return;
            }
            creature.enteringShortCut = null;
            creature.inShortcut = false;
            creature.shortcutDelay = Math.Max(creature.shortcutDelay, 40);
            return;
        }
        orig(self, creature, room, shortCut);
    }

    private void AbstractAIUpdate(On.AbstractCreatureAI.orig_Update orig, AbstractCreatureAI self, int time)
    {
        if (IsFamiliarAbstract(self?.parent)) return;
        orig(self, time);
    }

    private void MothAccessSkyGate(On.Watcher.BigMoth.orig_AccessSkyGate orig,
        Watcher.BigMoth self, WorldCoordinate start, WorldCoordinate dest)
    {
        if (IsFamiliarCreature(self)) return;
        orig(self, start, dest);
    }

    private void MothAbstractBehavior(On.BigMothAbstractAI.orig_AbstractBehavior orig, BigMothAbstractAI self, int time)
    {
        if (IsFamiliarAbstract(self?.parent)) return;
        orig(self, time);
    }

    private CreatureTemplate.Relationship MothUpdateDynamicRelationship(
        On.Watcher.BigMothAI.orig_IUseARelationshipTracker_UpdateDynamicRelationship orig,
        Watcher.BigMothAI self, RelationshipTracker.DynamicRelationship dRelation)
    {
        if (IsFamiliarAbstract(self?.creature) && dRelation?.trackerRep?.representedCreature != null)
        {
            AbstractCreature other = dRelation.trackerRep.representedCreature;
            if (IsRadianceAbstract(other) || IsFamiliarOrEggAbstract(other))
                return new CreatureTemplate.Relationship(CreatureTemplate.Relationship.Type.Ignores, 0f);
        }
        return orig(self, dRelation);
    }

    private void MothAIUpdate(On.Watcher.BigMothAI.orig_Update orig, Watcher.BigMothAI self)
    {
        if (!IsFamiliarAbstract(self?.creature) || !familiarToSession.TryGetValue(self.creature, out FamiliarSession session))
        {
            orig(self);
            return;
        }

        self.timeInRoom = 0;
        orig(self);
        self.timeInRoom = 0;

        Watcher.BigMoth bug = self.bug;
        if (bug == null || bug.dead || bug.room == null) return;

        SuppressFriendlyThreats(self);

        if (bug.grasps[0]?.grabbed is Creature grabbed && (IsRadianceCreature(grabbed) || IsFamiliarOrEggCreature(grabbed)))
            bug.ReleaseGrasp(0);

        Player owner = FindNearestLivingRadiance(bug.room, bug.firstChunk.pos) ?? FindPrimaryRadiance(session.Game);
        if (!session.Runtimes.TryGetValue(bug.abstractCreature, out FamiliarRuntime runtime))
        {
            runtime = new FamiliarRuntime();
            session.Runtimes[bug.abstractCreature] = runtime;
        }
        if (owner == null || owner.room != bug.room)
        {
            CancelForaging(bug, runtime);
            self.behavior = Watcher.BigMothAI.Behavior.Idle;
            self.focusCreature = null;
            self.lastFocusCreature = null;
            self.fear = 0f;
            self.creature.abstractAI?.path?.Clear();
            return;
        }

        Creature target = FindGuardTarget(bug, owner);
        Vector2 mothPos = bug.bodyChunks != null && bug.bodyChunks.Length > 1 ? bug.bodyChunks[1].pos : bug.firstChunk.pos;
        if (target != null)
        {
            runtime.ReturningToOwner = false;
            CancelForaging(bug, runtime);
            self.behavior = Watcher.BigMothAI.Behavior.Attack;
            Tracker.CreatureRepresentation rep = self.tracker?.RepresentationForCreature(target.abstractCreature, addIfMissing: true);
            if (rep != null)
            {
                self.focusCreature = rep;
                if (self.creatureLooker != null) self.creatureLooker.lookCreature = rep;
            }
            BodyChunk hitChunk = FindClosestChunk(bug.firstChunk.pos, target);
            Vector2 targetPos = hitChunk != null ? hitChunk.pos : target.mainBodyChunk.pos;
            self.creature.abstractAI?.SetDestination(bug.room.GetWorldCoordinate(targetPos));
            bug.runSpeed = 0.75f;
            if (targetPos.y - mothPos.y < -12f)
            {
                bug.wantToFlyCounter = 0;
                bug.flyUpness = 0f;
            }
            else
            {
                bug.wantToFlyCounter = 6;
            }
            bug.lookPos = targetPos;
        }
        else
        {
            Creature forageTarget = ResolveForageTarget(bug, owner, runtime);
            if (forageTarget != null)
            {
                runtime.ReturningToOwner = false;
                self.behavior = Watcher.BigMothAI.Behavior.Eat;
                self.fear = 0f;

                Tracker.CreatureRepresentation rep = self.tracker?.RepresentationForCreature(forageTarget.abstractCreature, addIfMissing: true);
                if (rep != null)
                {
                    self.focusCreature = rep;
                    if (self.creatureLooker != null) self.creatureLooker.lookCreature = rep;
                }

                if (bug.grasps[0] != null && bug.grasps[0].grabbed != forageTarget)
                    bug.ReleaseGrasp(0);
                if (bug.drinkChunk != null && bug.drinkChunk.owner != forageTarget)
                    bug.ReleaseTongue();

                BodyChunk targetChunk = FindClosestChunk(bug.firstChunk.pos, forageTarget) ?? forageTarget.mainBodyChunk;
                if (!forageTarget.dead && (bug.grasps[0] == null || bug.grasps[0].grabbed != forageTarget))
                    self.TryGrab(forageTarget, frontLegsOnly: false);

                if (bug.drinkChunk == null && targetChunk != null)
                {
                    float distToChunk = Vector2.Distance(bug.firstChunk.pos, targetChunk.pos);
                    float tongueReach = Mathf.Max(140f, 340f * bug.scale) + targetChunk.rad;
                    if (distToChunk <= tongueReach && bug.room.VisualContact(bug.firstChunk.pos, targetChunk.pos))
                    {
                        self.drinkSpot = bug.bodyChunks[2].pos;
                        bug.drinkChunk = targetChunk;
                    }
                }

                Vector2 hoverGoal = targetChunk != null
                    ? targetChunk.pos + Vector2.up * (bug.drinkingChunk ? (36f * bug.scale + 10f) : (18f * bug.scale + 8f))
                    : forageTarget.mainBodyChunk.pos;
                self.creature.abstractAI?.SetDestination(bug.room.GetWorldCoordinate(hoverGoal));
                bug.runSpeed = bug.drinkingChunk
                    ? Custom.LerpAndTick(bug.runSpeed, 0.35f, 0.02f, 0.06f)
                    : Custom.LerpAndTick(bug.runSpeed, 0.72f, 0.02f, 0.08f);
                if (hoverGoal.y - mothPos.y < -12f)
                {
                    bug.wantToFlyCounter = 0;
                    bug.flyUpness = 0f;
                }
                else
                {
                    bug.wantToFlyCounter = Math.Max(bug.wantToFlyCounter, 5);
                }
                bug.lookPos = targetChunk != null ? targetChunk.pos : forageTarget.mainBodyChunk.pos;
            }
            else
            {
                if (bug.drinkChunk != null || bug.drinkingChunk) bug.ReleaseTongue();
                if (bug.grasps[0] != null) bug.ReleaseGrasp(0);

                self.behavior = Watcher.BigMothAI.Behavior.Idle;
                self.focusCreature = null;
                self.lastFocusCreature = null;
                self.fear = 0f;

                float distToOwner = Vector2.Distance(mothPos, owner.mainBodyChunk.pos);
                runtime.ReturningToOwner = MothFamiliarRules.ShouldReturnToOwner(runtime.ReturningToOwner, distToOwner);

                if (runtime.ReturningToOwner)
                {
                    Vector2 returnPos = ComputeReturnAnchor(session, bug.abstractCreature, runtime, owner);
                    WorldCoordinate targetCoord = bug.room.GetWorldCoordinate(returnPos);
                    self.tempIdlePos = targetCoord;
                    self.creature.abstractAI?.SetDestination(targetCoord);

                    float dist = Vector2.Distance(mothPos, returnPos);
                    float dy = returnPos.y - mothPos.y;
                    float targetRunSpeed = Mathf.Lerp(0.65f, 0.85f, Mathf.InverseLerp(120f, 360f, dist));
                    bug.runSpeed = Custom.LerpAndTick(bug.runSpeed, targetRunSpeed, 0.05f, 0.1f);
                    if (dy < -14f)
                    {
                        bug.wantToFlyCounter = 0;
                        bug.flyUpness = 0f;
                    }
                    else
                    {
                        bug.wantToFlyCounter = Math.Max(bug.wantToFlyCounter, 6);
                    }
                    bug.lookPos = owner.mainBodyChunk.pos;
                }
                else
                {
                    Vector2 wanderPos = GetOrUpdateWanderAnchor(session, bug.abstractCreature, runtime, owner);
                    WorldCoordinate wanderCoord = bug.room.GetWorldCoordinate(wanderPos);
                    self.tempIdlePos = wanderCoord;
                    self.creature.abstractAI?.SetDestination(wanderCoord);

                    if (bug.runSpeed > 0.65f)
                        bug.runSpeed = Custom.LerpAndTick(bug.runSpeed, 0.55f, 0.05f, 0.08f);

                    if (mothPos.y > owner.mainBodyChunk.pos.y + 190f)
                    {
                        bug.flyUpness = Mathf.Min(bug.flyUpness, 0.15f);
                        bug.wantToFlyCounter = 0;
                    }
                }
            }
        }
        self.creature.abstractAI?.path?.Clear();
    }

    private void MothUpdate(On.Watcher.BigMoth.orig_Update orig, Watcher.BigMoth self, bool eu)
    {
        if (IsFamiliarCreature(self) && !self.inShortcut)
        {
            self.enteringShortCut = null;
            self.NPCTransportationDestination = default;
            self.shortcutDelay = Math.Max(self.shortcutDelay, 20);
        }

        orig(self, eu);
        if (!IsFamiliarCreature(self))
            return;

        if (!self.inShortcut)
        {
            self.enteringShortCut = null;
            self.NPCTransportationDestination = default;
            self.shortcutDelay = Math.Max(self.shortcutDelay, 20);
        }

        if (!familiarToSession.TryGetValue(self.abstractCreature, out FamiliarSession session))
            return;

        if (self.dead || self.slatedForDeletetion)
        {
            if (self.dead) HandleFamiliarDeath(session, self.abstractCreature);
            return;
        }

        if (!session.Runtimes.TryGetValue(self.abstractCreature, out FamiliarRuntime runtime))
        {
            runtime = new FamiliarRuntime();
            session.Runtimes[self.abstractCreature] = runtime;
        }

        if (self.room?.game == null) return;
        if (SwordMath.IsSimulationPaused(self.room.game.pauseMenu != null, self.room.game.pauseUpdate, self.room.game.GamePaused))
            return;

        const float dt = 1f / 40f;
        runtime.AnimationPhase += dt * 5.2f;
        if (runtime.AttackCooldownTicks > 0) runtime.AttackCooldownTicks--;

        UpdateFamiliarLight(self, runtime);
        if (++runtime.DustTick % 14 == 0 && self.room.BeingViewed)
        {
            Vector2 origin = self.bodyChunks[1].pos + Custom.RNV() * 8f;
            self.room.AddObject(new MothDustParticle(origin, Custom.RNV() * 0.6f + Vector2.down * 0.25f));
        }

        if (!self.Consious) return;

        Player owner = FindNearestLivingRadiance(self.room, self.firstChunk.pos) ?? FindPrimaryRadiance(session.Game);
        if (owner == null || owner.room != self.room) return;

        Creature target = FindGuardTarget(self, owner);
        if (target != null)
        {
            CancelForaging(self, runtime);
            runtime.ReturningToOwner = false;
            runtime.StuckAwayTicks = 0;
            BodyChunk hitChunk = FindClosestChunk(self.firstChunk.pos, target);
            if (hitChunk == null) return;

            SteerFlightToward(self, hitChunk.pos, maxSpeed: 9.2f, accel: 1.15f, hoverDistance: 0f);

            float dist = Vector2.Distance(self.firstChunk.pos, hitChunk.pos);
            float reach = 34f + 16f * self.scale + Mathf.Min(hitChunk.rad, 16f);
            if (dist <= reach && runtime.AttackCooldownTicks <= 0)
            {
                Vector2 dir = Custom.DirVec(self.firstChunk.pos, hitChunk.pos);
                if (dir.sqrMagnitude < 0.01f) dir = Vector2.right;

                float cdSeconds = Mathf.Clamp(attackCooldownSeconds?.Invoke() ?? 0.65f, 0.2f, 3f);
                runtime.AttackCooldownTicks = Math.Max(8, Mathf.RoundToInt(cdSeconds * 40f));

                MothFamiliarVisuals.SpawnHitVisuals(self.room, hitChunk.pos);
                self.room.PlaySound(Watcher.WatcherEnums.WatcherSoundID.Moth_Chatter_Loud, self.firstChunk.pos, 0.45f, 1.35f);

                bool isAdult = MothFamiliarRules.IsAdultFamiliar(runtime.AgeCycles);
                plague.ScopeSkillHit(target, owner, () =>
                {
                    if (isAdult) plague.ExplicitHeavySkillHit(target, owner);
                    else plague.ExplicitSkillHit(target, owner);
                    target.SetKillTag(owner.abstractCreature);
                    target.Violence(self.firstChunk, dir * 3f, hitChunk, null, Creature.DamageType.Blunt, 0.25f, 10f);
                });

                self.bodyChunks[0].vel -= dir * 2.5f;
                self.bodyChunks[1].vel += Vector2.up * 2.0f;
            }
        }
        else
        {
            Creature forageTarget = ResolveForageTarget(self, owner, runtime);
            if (forageTarget != null)
            {
                runtime.ReturningToOwner = false;
                runtime.StuckAwayTicks = 0;
                BodyChunk targetChunk = FindClosestChunk(self.firstChunk.pos, forageTarget) ?? forageTarget.mainBodyChunk;
                if (targetChunk != null)
                {
                    if (self.drinkingChunk && self.drinkChunk?.owner == forageTarget)
                    {
                        SteerFlightToward(self, targetChunk.pos + Vector2.up * (32f * self.scale + 10f),
                            maxSpeed: 4.2f, accel: 0.32f, hoverDistance: 24f);

                        if (!forageTarget.dead && forageTarget.State is HealthState hs && hs.health <= 0f)
                        {
                            forageTarget.SetKillTag(self.abstractCreature);
                            forageTarget.Die();
                        }
                        else if (!forageTarget.dead && forageTarget.State is not HealthState
                            && (forageTarget.State == null || forageTarget.State.meatLeft <= 0))
                        {
                            runtime.ForageDrainTicks++;
                            if (runtime.ForageDrainTicks >= 60)
                            {
                                if (self.State is Watcher.BigMoth.BigMothState mothState)
                                    mothState.foodStored++;
                                forageTarget.SetKillTag(self.abstractCreature);
                                forageTarget.Die();
                                CancelForaging(self, runtime);
                            }
                        }
                    }
                    else
                    {
                        runtime.ForageDrainTicks = 0;
                        SteerFlightToward(self, targetChunk.pos + Vector2.up * (16f * self.scale + 8f),
                            maxSpeed: 7.6f, accel: 0.62f, hoverDistance: 14f);
                        if (!forageTarget.dead && self.AI != null
                            && (self.grasps[0] == null || self.grasps[0].grabbed != forageTarget))
                        {
                            float distToChunk = Vector2.Distance(self.firstChunk.pos, targetChunk.pos);
                            float grabReach = 36f + 18f * self.scale + targetChunk.rad;
                            if (distToChunk <= grabReach)
                                self.AI.TryGrab(forageTarget, frontLegsOnly: false);
                        }
                    }
                }
                return;
            }

            if (self.drinkChunk != null || self.drinkingChunk) self.ReleaseTongue();
            if (self.grasps[0] != null) self.ReleaseGrasp(0);

            float distToOwner = Vector2.Distance(self.bodyChunks[1].pos, owner.mainBodyChunk.pos);
            if (!owner.inShortcut && !owner.enteringShortCut.HasValue
                && !self.inShortcut && !self.enteringShortCut.HasValue)
            {
                if (distToOwner > 650f)
                {
                    runtime.StuckAwayTicks++;
                    if (runtime.StuckAwayTicks > 180)
                    {
                        int index = Math.Max(0, session.Familiars.IndexOf(self.abstractCreature));
                        Vector2 oldPos = self.bodyChunks[1].pos;
                        Vector2 destPos = FindFollowSpawnPosition(self.room, owner.mainBodyChunk.pos, index);
                        MothFamiliarVisuals.SpawnTeleportDepartureVisuals(self.room, oldPos, self.scale);
                        PlaceMothAt(self, destPos);
                        MothFamiliarVisuals.SpawnTeleportArrivalVisuals(self.room, destPos, self.scale, playSound: true);
                        self.shortcutDelay = 20;
                        self.enteringShortCut = null;
                        self.inShortcut = false;
                        self.flyUpness = 0f;
                        self.wantToFlyCounter = 0;
                        self.wantToFly = false;
                        runtime.StuckAwayTicks = 0;
                        runtime.ReturningToOwner = false;
                        runtime.ForageTarget = null;
                        runtime.ForageDrainTicks = 0;
                        return;
                    }
                }
                else
                {
                    runtime.StuckAwayTicks = 0;
                }
            }
            else
            {
                runtime.StuckAwayTicks = 0;
            }

            if (!owner.inShortcut && !owner.enteringShortCut.HasValue
                && !self.inShortcut && !self.enteringShortCut.HasValue
                && runtime.PipeFollowTicks == 0
                && session.LastOwnerNormalShortcutRoom == self.room
                && session.LastOwnerNormalShortcutStart.HasValue
                && session.LastOwnerNormalShortcutTick != runtime.LastFollowedShortcutTick
                && session.Tick - session.LastOwnerNormalShortcutTick <= 160
                && distToOwner > 220f
                && !self.room.VisualContact(self.bodyChunks[1].pos, owner.mainBodyChunk.pos))
            {
                ShortcutData scData = self.room.shortcutData(session.LastOwnerNormalShortcutStart.Value);
                ShortcutHandler shortcuts = self.room.game?.shortcuts;
                if (scData.shortCutType == ShortcutData.Type.Normal && shortcuts != null)
                {
                    Room currentRoom = self.room;
                    PlaceMothAt(self, currentRoom.MiddleOfTile(scData.StartTile));
                    self.enteringShortCut = null;
                    self.NPCTransportationDestination = default;
                    self.inShortcut = true;
                    self.RemoveFromRoom();
                    allowIntentionalPipeFollow = true;
                    try
                    {
                        shortcuts.SuckInCreature(self, currentRoom, scData);
                    }
                    finally
                    {
                        allowIntentionalPipeFollow = false;
                    }
                    runtime.PipeFollowTicks = 140;
                    runtime.LastFollowedShortcutTick = session.LastOwnerNormalShortcutTick;
                    runtime.StuckAwayTicks = 0;
                    runtime.ReturningToOwner = false;
                    runtime.ForageTarget = null;
                    runtime.ForageDrainTicks = 0;
                    return;
                }
            }

            runtime.ReturningToOwner = MothFamiliarRules.ShouldReturnToOwner(runtime.ReturningToOwner, distToOwner);
            if (runtime.ReturningToOwner)
            {
                Vector2 returnPos = ComputeReturnAnchor(session, self.abstractCreature, runtime, owner);
                SteerFlightToward(self, returnPos, maxSpeed: 7.2f, accel: 0.42f, hoverDistance: 0f);
            }
            else
            {
                self.flyUpness = Mathf.Min(self.flyUpness, self.Small ? 0.52f : 0.78f);
                bool tooHigh = self.bodyChunks[1].pos.y > owner.mainBodyChunk.pos.y + 190f;
                bool nearCeilingRising = self.bodyChunks[1].vel.y > 0.6f
                    && self.room.GetTile(self.bodyChunks[1].pos + Vector2.up * 32f).Solid;
                if (tooHigh || nearCeilingRising)
                {
                    self.flyUpness = Mathf.Min(self.flyUpness, 0.12f);
                    for (int i = 0; i < self.bodyChunks.Length; i++)
                    {
                        BodyChunk chunk = self.bodyChunks[i];
                        if (chunk != null && chunk.vel.y > 1.4f)
                            chunk.vel.y *= 0.85f;
                    }
                }
            }
        }
    }

    private void MothApplyPalette(On.Watcher.BigMothGraphics.orig_ApplyPalette orig,
        Watcher.BigMothGraphics self, RoomCamera.SpriteLeaser sLeaser, RoomCamera rCam, RoomPalette palette)
    {
        orig(self, sLeaser, rCam, palette);
        if (!IsFamiliarCreature(self?.bug)) return;
        float eyePulse = 0.5f + 0.5f * Mathf.Sin(GetAnimationPhase(self.bug.abstractCreature));
        MothFamiliarVisuals.ApplyFamiliarPalette(self, sLeaser, palette, eyePulse);
    }

    private void MothDrawSprites(On.Watcher.BigMothGraphics.orig_DrawSprites orig,
        Watcher.BigMothGraphics self, RoomCamera.SpriteLeaser sLeaser, RoomCamera rCam, float timeStacker, Vector2 camPos)
    {
        if (!IsFamiliarCreature(self?.bug))
        {
            orig(self, sLeaser, rCam, timeStacker, camPos);
            return;
        }
        float eyePulse = 0.5f + 0.5f * Mathf.Sin(GetAnimationPhase(self.bug.abstractCreature));
        MothFamiliarVisuals.BeforeFamiliarDrawSprites(self);
        orig(self, sLeaser, rCam, timeStacker, camPos);
        MothFamiliarVisuals.AfterFamiliarDrawSprites(self, sLeaser, eyePulse);
    }

    private void MothGrubApplyPalette(On.Watcher.MothGrubGraphics.orig_ApplyPalette orig,
        Watcher.MothGrubGraphics self, RoomCamera.SpriteLeaser sLeaser, RoomCamera rCam, RoomPalette palette)
    {
        orig(self, sLeaser, rCam, palette);
        if (!IsDreamEggCreature(self?.bug)) return;
        MothFamiliarVisuals.ApplyDreamEggPalette(self, sLeaser, palette);
    }

    private void MothGrubDrawSprites(On.Watcher.MothGrubGraphics.orig_DrawSprites orig,
        Watcher.MothGrubGraphics self, RoomCamera.SpriteLeaser sLeaser, RoomCamera rCam, float timeStacker, Vector2 camPos)
    {
        orig(self, sLeaser, rCam, timeStacker, camPos);
        if (!IsDreamEggCreature(self?.bug) || sLeaser?.deleteMeNextFrame == true) return;
        RoomPalette? palette = rCam != null ? rCam.currentPalette : null;
        MothFamiliarVisuals.ApplyDreamEggPalette(self, sLeaser, palette);
    }

    private float GetAnimationPhase(AbstractCreature abs)
    {
        if (abs != null && familiarToSession.TryGetValue(abs, out FamiliarSession session)
            && session.Runtimes.TryGetValue(abs, out FamiliarRuntime runtime))
            return runtime.AnimationPhase;
        return 0f;
    }

    private static void UpdateFamiliarLight(Watcher.BigMoth moth, FamiliarRuntime runtime)
    {
        if (moth.room == null) return;
        if (runtime.Light == null || runtime.Light.slatedForDeletetion || runtime.Light.room != moth.room)
        {
            runtime.Light?.Destroy();
            runtime.Light = new LightSource(moth.bodyChunks[1].pos, false, MothFamiliarVisuals.WarmGold, moth)
            {
                requireUpKeep = true,
                affectedByPaletteDarkness = 0f,
                noGameplayImpact = true
            };
            moth.room.AddObject(runtime.Light);
        }
        runtime.Light.stayAlive = true;
        runtime.Light.setPos = moth.bodyChunks[1].pos;
        runtime.Light.setRad = 90f;
        runtime.Light.setAlpha = 0.32f;
    }

    private static void SteerFlightToward(Watcher.BigMoth moth, Vector2 targetPos, float maxSpeed, float accel, float hoverDistance)
    {
        if (moth?.room == null || moth.bodyChunks == null || moth.bodyChunks.Length < 2) return;

        Vector2 pos = moth.bodyChunks[1].pos;
        Vector2 delta = targetPos - pos;
        float dist = delta.magnitude;
        Vector2 dir = dist > 0.001f ? delta / dist : Vector2.zero;

        if (hoverDistance > 0f && dist <= hoverDistance)
        {
            if (pos.y > targetPos.y + 6f)
            {
                moth.flyUpness = 0f;
                moth.wantToFlyCounter = 0;
                moth.wantToFly = false;
            }
            else if (pos.y < targetPos.y - 6f)
            {
                moth.flyUpness = 0.22f;
                moth.wantToFlyCounter = 4;
            }
            else
            {
                moth.flyUpness = 0.10f;
                moth.wantToFlyCounter = 3;
            }

            Vector2 spring = delta * 0.08f;
            for (int i = 0; i < moth.bodyChunks.Length; i++)
            {
                BodyChunk chunk = moth.bodyChunks[i];
                if (chunk == null) continue;
                chunk.vel = chunk.vel * 0.86f + spring;
                if (pos.y > targetPos.y + 6f)
                    chunk.vel.y = Mathf.Min(chunk.vel.y, 0.2f);
            }
            return;
        }

        if (dist < 1f) return;

        bool hasLineOfSight = dist < 140f || moth.room.VisualContact(pos, targetPos);
        if (!hasLineOfSight)
        {
            if (delta.y < -12f)
            {
                moth.flyUpness = 0f;
                moth.wantToFlyCounter = 0;
                moth.wantToFly = false;
            }
            else
            {
                moth.flyUpness = Mathf.Clamp(moth.flyUpness, 0f, 0.42f);
            }
            return;
        }

        float factor;
        if (delta.y < -12f)
        {
            moth.flyUpness = 0f;
            moth.wantToFlyCounter = 0;
            moth.wantToFly = false;
            moth.moveDirection = Vector2.MoveTowards(moth.moveDirection, dir, 0.22f);
            factor = hoverDistance > 0f ? Mathf.Clamp01((dist - hoverDistance * 0.5f) / 140f) : 1f;
        }
        else
        {
            moth.moveDirection = dir;
            if (delta.y > 8f)
            {
                moth.flyUpness = Mathf.Clamp(dir.y * 0.45f, 0.08f, 0.42f);
                moth.wantToFlyCounter = 6;
            }
            else
            {
                moth.flyUpness = 0.06f;
                moth.wantToFlyCounter = 4;
            }
            factor = hoverDistance > 0f ? Mathf.Clamp01((dist - hoverDistance) / 140f) : 1f;
        }

        Vector2 desiredVel = dir * (maxSpeed * (0.35f + 0.65f * factor));
        Vector2 dv = Vector2.ClampMagnitude(desiredVel - moth.bodyChunks[1].vel, accel);
        for (int i = 0; i < moth.bodyChunks.Length; i++)
        {
            BodyChunk chunk = moth.bodyChunks[i];
            if (chunk == null) continue;
            float weight = i == 1 ? 1.0f : 0.55f;
            chunk.vel += dv * weight;
            if (delta.y < -12f && chunk.vel.y > 0.5f)
                chunk.vel.y = Mathf.Lerp(chunk.vel.y, 0.2f, 0.5f);
            else if (delta.y <= 10f && chunk.vel.y > 1.8f)
                chunk.vel.y = Mathf.Lerp(chunk.vel.y, 1.4f, 0.65f);
        }
    }

    private static void CancelForaging(Watcher.BigMoth moth, FamiliarRuntime runtime)
    {
        if (runtime != null)
        {
            runtime.ForageTarget = null;
            runtime.ForageDrainTicks = 0;
        }
        if (moth != null)
        {
            if (moth.drinkChunk != null || moth.drinkingChunk)
                moth.ReleaseTongue();
            if (moth.grasps != null && moth.grasps.Length > 0 && moth.grasps[0] != null)
                moth.ReleaseGrasp(0);
        }
    }

    private static bool IsGrabbedByAnyPlayer(Creature candidate)
    {
        if (candidate?.grabbedBy == null) return false;
        for (int i = 0; i < candidate.grabbedBy.Count; i++)
        {
            if (candidate.grabbedBy[i]?.grabber is Player)
                return true;
        }
        return false;
    }

    private bool IsValidForageCandidate(Watcher.BigMoth moth, Player owner, Creature candidate, float maxDistFromOwner)
    {
        if (candidate == null || candidate.room != owner.room || candidate.slatedForDeletetion
            || candidate.inShortcut || candidate.bodyChunks == null || candidate.bodyChunks.Length == 0)
            return false;
        if (candidate == moth || candidate is Player || IsFamiliarOrEggCreature(candidate))
            return false;
        if (!SameLayer(candidate, owner))
            return false;

        float distFromOwner = Vector2.Distance(candidate.mainBodyChunk.pos, owner.mainBodyChunk.pos);
        if (distFromOwner > maxDistFromOwner)
            return false;

        string typeName = candidate.Template?.type?.value;
        int meatLeft = candidate.State != null ? candidate.State.meatLeft : 0;
        bool isHeavy = !candidate.dead && plague.IsHeavyInfected(candidate);
        return MothFamiliarRules.CanForageCandidate(
            typeName,
            candidate.dead,
            meatLeft,
            isHeavy,
            IsGrabbedByAnyPlayer(candidate),
            isFriendlyOrExcluded: false);
    }

    private Creature ResolveForageTarget(Watcher.BigMoth moth, Player owner, FamiliarRuntime runtime)
    {
        if (owner?.room == null || moth?.room != owner.room)
        {
            if (runtime != null)
            {
                runtime.ForageTarget = null;
                runtime.ForageDrainTicks = 0;
            }
            return null;
        }

        if (runtime.ForageTarget != null)
        {
            if (IsValidForageCandidate(moth, owner, runtime.ForageTarget, MothFamiliarRules.DefaultForageAbandonRadius))
                return runtime.ForageTarget;
            runtime.ForageTarget = null;
            runtime.ForageDrainTicks = 0;
        }

        Creature best = null;
        float bestDistSq = float.MaxValue;
        Vector2 origin = moth.firstChunk.pos;
        foreach (AbstractCreature abs in owner.room.abstractRoom.creatures)
        {
            Creature candidate = abs?.realizedCreature;
            if (!IsValidForageCandidate(moth, owner, candidate, MothFamiliarRules.DefaultForageSearchRadius))
                continue;
            float dSq = (candidate.mainBodyChunk.pos - origin).sqrMagnitude;
            if (dSq < bestDistSq)
            {
                bestDistSq = dSq;
                best = candidate;
            }
        }

        runtime.ForageTarget = best;
        if (best == null) runtime.ForageDrainTicks = 0;
        return best;
    }

    private Creature FindGuardTarget(Watcher.BigMoth moth, Player owner)
    {
        Room room = owner?.room;
        if (room == null || moth.room != room) return null;

        float radius = Mathf.Clamp(alertRadius?.Invoke() ?? MothFamiliarRules.DefaultAlertRadius, 120f, 800f);
        float maxDistSq = radius * radius;
        Vector2 origin = owner.mainBodyChunk.pos;
        Creature best = null;
        float bestDistSq = maxDistSq;

        foreach (AbstractCreature abs in room.abstractRoom.creatures)
        {
            Creature candidate = abs?.realizedCreature;
            if (candidate == null || candidate.room != room || candidate.dead || candidate.slatedForDeletetion)
                continue;
            if (candidate is Player || IsFamiliarOrEggCreature(candidate)) continue;
            if (candidate.bodyChunks == null || candidate.bodyChunks.Length == 0) continue;
            if (!SameLayer(candidate, owner)) continue;
            if (plague.IsHeavyInfected(candidate)) continue;
            if (!IsHostileToOwner(candidate, owner)) continue;

            float dSq = (candidate.mainBodyChunk.pos - origin).sqrMagnitude;
            if (dSq <= bestDistSq)
            {
                bestDistSq = dSq;
                best = candidate;
            }
        }
        return best;
    }

    private static bool IsHostileToOwner(Creature candidate, Player owner)
    {
        if (!FlyingSword.IsAttackable(candidate, owner.abstractCreature)) return false;
        if (candidate.Template?.type != null)
        {
            string typeName = candidate.Template.type.value;
            if (typeName == "SlugNPC" || typeName == "MothGrub") return false;
        }
        if (owner.grabbedBy != null)
        {
            for (int i = 0; i < owner.grabbedBy.Count; i++)
                if (owner.grabbedBy[i]?.grabber == candidate) return true;
        }

        CreatureTemplate.Relationship rel = default;
        ArtificialIntelligence ai = candidate.abstractCreature?.abstractAI?.RealAI;
        if (ai != null)
        {
            try { rel = ai.DynamicRelationship(owner.abstractCreature); }
            catch { rel = ai.StaticRelationship(owner.abstractCreature); }
        }
        else if (candidate.Template != null && owner.Template != null)
        {
            rel = candidate.Template.CreatureRelationship(owner.Template);
        }

        return rel.type == CreatureTemplate.Relationship.Type.Eats
            || rel.type == CreatureTemplate.Relationship.Type.Attacks
            || rel.type == CreatureTemplate.Relationship.Type.AgressiveRival
            || rel.type == CreatureTemplate.Relationship.Type.Antagonizes;
    }

    private static BodyChunk FindClosestChunk(Vector2 origin, Creature target)
    {
        if (target?.bodyChunks == null || target.bodyChunks.Length == 0) return null;
        BodyChunk best = target.bodyChunks[0];
        float bestSq = (best.pos - origin).sqrMagnitude;
        for (int i = 1; i < target.bodyChunks.Length; i++)
        {
            BodyChunk chunk = target.bodyChunks[i];
            if (chunk == null) continue;
            float sq = (chunk.pos - origin).sqrMagnitude;
            if (sq < bestSq)
            {
                bestSq = sq;
                best = chunk;
            }
        }
        return best;
    }

    private void SuppressFriendlyThreats(Watcher.BigMothAI ai)
    {
        if (ai.threatTracker != null)
        {
            foreach (AbstractCreature playerAbs in ai.bug.room.game.Players)
                if (playerAbs != null) ai.threatTracker.RemoveThreatCreature(playerAbs);
            foreach (AbstractCreature fam in new List<AbstractCreature>(familiarToSession.Keys))
                if (fam != ai.creature) ai.threatTracker.RemoveThreatCreature(fam);
            foreach (AbstractCreature egg in new List<AbstractCreature>(eggToSession.Keys))
                ai.threatTracker.RemoveThreatCreature(egg);
        }
        if (ai.focusCreature?.representedCreature != null
            && (IsRadianceAbstract(ai.focusCreature.representedCreature) || IsFamiliarOrEggAbstract(ai.focusCreature.representedCreature)))
        {
            ai.focusCreature = null;
        }
        if (ai.lastFocusCreature?.representedCreature != null
            && (IsRadianceAbstract(ai.lastFocusCreature.representedCreature) || IsFamiliarOrEggAbstract(ai.lastFocusCreature.representedCreature)))
        {
            ai.lastFocusCreature = null;
        }
    }

    private static Vector2 ClampToRoom(Room room, Vector2 pos)
    {
        float maxX = Mathf.Max(30f, room.PixelWidth - 30f);
        float maxY = Mathf.Max(30f, room.PixelHeight - 30f);
        return new Vector2(Mathf.Clamp(pos.x, 30f, maxX), Mathf.Clamp(pos.y, 30f, maxY));
    }

    private static Vector2 ComputeReturnAnchor(FamiliarSession session, AbstractCreature abs, FamiliarRuntime runtime, Player owner)
    {
        Vector2 baseAnchor = ComputeFollowAnchor(session, abs, owner);
        Vector2 candidate = ClampToRoom(owner.room, baseAnchor + runtime.WanderOffset * 0.35f);
        if (!owner.room.GetTile(candidate).Solid && !owner.room.GetTile(candidate + Vector2.up * 20f).Solid)
            return candidate;
        return baseAnchor;
    }

    private static Vector2 GetOrUpdateWanderAnchor(FamiliarSession session, AbstractCreature abs, FamiliarRuntime runtime, Player owner)
    {
        if (runtime.WanderRetargetTicks > 0)
            runtime.WanderRetargetTicks--;

        if (runtime.WanderRetargetTicks <= 0 || runtime.WanderOffset == Vector2.zero)
        {
            runtime.WanderRetargetTicks = UnityEngine.Random.Range(80, 181);
            bool found = false;
            for (int attempt = 0; attempt < 4; attempt++)
            {
                float dx = UnityEngine.Random.Range(-270f, 270f);
                float dy = UnityEngine.Random.Range(-90f, 155f);
                Vector2 offset = Vector2.ClampMagnitude(new Vector2(dx, dy), 285f);
                Vector2 cand = ClampToRoom(owner.room, owner.mainBodyChunk.pos + offset);
                if (!owner.room.GetTile(cand).Solid && !owner.room.GetTile(cand + Vector2.up * 20f).Solid)
                {
                    runtime.WanderOffset = offset;
                    found = true;
                    break;
                }
            }
            if (!found)
            {
                Vector2 fallback = ComputeFollowAnchor(session, abs, owner);
                runtime.WanderOffset = Vector2.ClampMagnitude(fallback - owner.mainBodyChunk.pos, 285f);
            }
        }

        Vector2 target = ClampToRoom(owner.room, owner.mainBodyChunk.pos + runtime.WanderOffset);
        if (owner.room.GetTile(target).Solid)
            return ComputeFollowAnchor(session, abs, owner);
        return target;
    }

    private static Vector2 ComputeFollowAnchor(FamiliarSession session, AbstractCreature abs, Player owner)
    {
        int index = Math.Max(0, session.Familiars.IndexOf(abs));
        int count = Math.Max(1, session.Familiars.Count);
        float spread = count == 1 ? 0f : (index / (float)(count - 1) - 0.5f) * 2f;
        float sideOffset = spread * 42f - owner.flipDirection * 28f;
        float heightOffset = 30f + (index % 2) * 14f;
        Vector2 candidate = ClampToRoom(owner.room, owner.mainBodyChunk.pos + new Vector2(sideOffset, heightOffset));
        if (owner.room.GetTile(candidate).Solid || owner.room.GetTile(candidate + Vector2.up * 20f).Solid)
        {
            Vector2 sideAnchor = ClampToRoom(owner.room, owner.mainBodyChunk.pos + new Vector2(sideOffset, 0f));
            if (!owner.room.GetTile(sideAnchor).Solid)
                return sideAnchor;
            return owner.mainBodyChunk.pos;
        }
        return candidate;
    }

    private void EnsureInitialSpawn(FamiliarSession session, Player owner)
    {
        if (session.InitialSpawnDone) return;
        if (owner.room == null || !owner.room.readyForAI || owner.inShortcut || owner.enteringShortCut.HasValue)
            return;

        session.InitialSpawnDone = true;

        if (!TryGetBigMothTemplate(out CreatureTemplate template))
            return;

        CleanupDuplicateShelterMoths(owner.room, session, owner);

        int count = Math.Max(0, Math.Min(MothFamiliarRules.MaxTotalFamiliars, session.Data.ActiveCount));
        for (int i = 0; i < count; i++)
        {
            Vector2 spawnPos = FindFollowSpawnPosition(owner.room, owner.mainBodyChunk.pos, i);
            SpawnFamiliar(session, owner.room, template, spawnPos, i, session.Data.LivingAges[i]);
        }
        if (count > 0)
            logInfo?.Invoke($"[MothFamiliar] Spawned {count} familiar(s) in {owner.room.abstractRoom.name}.");
    }

    private void CleanupDuplicateShelterMoths(Room room, FamiliarSession session, Player owner)
    {
        if (room?.abstractRoom?.creatures == null) return;
        CreatureTemplate.Type bigMothType = Watcher.WatcherEnums.CreatureTemplateType.BigMoth;
        CreatureTemplate.Type smallMothType = Watcher.WatcherEnums.CreatureTemplateType.SmallMoth;
        if (bigMothType == null && smallMothType == null) return;

        foreach (AbstractCreature abs in new List<AbstractCreature>(room.abstractRoom.creatures))
        {
            if (abs == null || session.FamiliarSet.Contains(abs)) continue;
            CreatureTemplate.Type type = abs.creatureTemplate?.type;
            if (type != bigMothType && type != smallMothType) continue;

            bool taggedFamiliar = HasFamiliarTag(abs);
            bool shelterFriendly = room.abstractRoom.shelter
                && abs.state?.socialMemory != null
                && owner?.abstractCreature != null
                && abs.state.socialMemory.GetLike(owner.abstractCreature.ID) >= 0.5f;

            if (!taggedFamiliar && !shelterFriendly) continue;

            DetachAndDestroyRealizedCreature(abs, room, room.game?.shortcuts);
            room.abstractRoom.RemoveEntity(abs);
            abs.Destroy();
            logInfo?.Invoke("[MothFamiliar] Removed duplicate shelter-persisted Moth.");
        }
    }

    private static CreatureTemplate CreateFamiliarTemplate(CreatureTemplate baseTemplate, int ageCycles)
    {
        if (baseTemplate == null) return null;
        var copy = (CreatureTemplate)TemplateCloneMethod.Invoke(baseTemplate, null);
        if (baseTemplate.relationships != null)
            copy.relationships = (CreatureTemplate.Relationship[])baseTemplate.relationships.Clone();
        float progress = ageCycles <= 0
            ? 0f
            : Mathf.Clamp01(ageCycles / (float)MothFamiliarRules.RequiredGrowthCycles);
        copy.baseDamageResistance = MothFamiliarRules.ComputeFamiliarHealth(ageCycles);
        copy.instantDeathDamageLimit = 1.0f;
        copy.baseStunResistance = Mathf.Lerp(0.5f, 1.0f, progress);
        copy.forbidStandardShortcutEntry = false;
        copy.bodySize = Mathf.Lerp(0.8f, 3.0f, progress);
        copy.dangerousToPlayer = 0f;
        copy.ghostSedationImmune = true;
        return copy;
    }

    private static void ConfigureFamiliarMothState(AbstractCreature abs, FamiliarSession session, int ageCycles)
    {
        if (abs?.state is Watcher.BigMoth.BigMothState mothState)
        {
            mothState.babyness = MothFamiliarRules.ComputeBabyness(ageCycles);
            mothState.hatchedCycle = session?.Save != null ? Math.Max(0, session.Save.cycleNumber - ageCycles) : -1;
            if (mothState.unrecognizedSaveStrings != null)
                mothState.unrecognizedSaveStrings[FamiliarEntityTag] = "1";
        }
    }

    private void SpawnFamiliar(FamiliarSession session, Room room, CreatureTemplate baseTemplate, Vector2 spawnPos, int index, int ageCycles, int insertIndex = -1)
    {
        CreatureTemplate familiarTemplate = CreateFamiliarTemplate(baseTemplate, ageCycles) ?? baseTemplate;
        WorldCoordinate coord = room.GetWorldCoordinate(spawnPos);
        var abs = new AbstractCreature(room.world, familiarTemplate, null, coord, room.game.GetNewID())
        {
            saveCreature = false,
            destroyOnAbstraction = false
        };
        ConfigureFamiliarMothState(abs, session, ageCycles);

        InitializeFriendlyMemory(abs, session.Game);

        room.abstractRoom.AddEntity(abs);
        abs.RealizeInRoom();

        if (abs.realizedCreature is Watcher.BigMoth moth)
        {
            PlaceMothAt(moth, spawnPos);
            moth.shortcutDelay = 20;
            moth.enteringShortCut = null;
            moth.inShortcut = false;
            MothFamiliarVisuals.ApplyFamiliarIVars(moth);
        }

        if (insertIndex >= 0 && insertIndex <= session.Familiars.Count)
            session.Familiars.Insert(insertIndex, abs);
        else
            session.Familiars.Add(abs);
        session.FamiliarSet.Add(abs);
        session.Runtimes[abs] = new FamiliarRuntime
        {
            AnimationPhase = index * 1.3f,
            AgeCycles = ageCycles
        };
        familiarToSession[abs] = session;
    }

    private static void InitializeFriendlyMemory(AbstractCreature abs, RainWorldGame game)
    {
        if (abs?.state?.socialMemory == null || game?.Players == null) return;
        foreach (AbstractCreature player in game.Players)
        {
            if (player == null) continue;
            SocialMemory.Relationship rel = abs.state.socialMemory.GetOrInitiateRelationship(player.ID);
            rel.like = 1f;
            rel.tempLike = 1f;
        }
    }

    private static void PlaceMothAt(Watcher.BigMoth moth, Vector2 pos)
    {
        if (moth?.bodyChunks == null) return;
        if (moth.drinkChunk != null || moth.drinkingChunk) moth.ReleaseTongue();
        if (moth.grasps != null && moth.grasps.Length > 0 && moth.grasps[0] != null) moth.ReleaseGrasp(0);
        for (int i = 0; i < moth.bodyChunks.Length; i++)
        {
            moth.bodyChunks[i].HardSetPosition(pos + new Vector2(0f, -i * 2f));
            moth.bodyChunks[i].vel = Vector2.zero;
        }
        moth.graphicsModule?.Reset();
    }

    private void TransferFamiliarsToRoom(FamiliarSession session, Player owner)
    {
        Room targetRoom = owner.room;
        if (targetRoom == null) return;

        bool playedArrivalSound = false;
        for (int i = session.Familiars.Count - 1; i >= 0; i--)
        {
            AbstractCreature abs = session.Familiars[i];
            if (abs == null || abs.slatedForDeletion || Held(abs)) continue;

            if (abs.world != targetRoom.world)
            {
                TransferCrossWorldFamiliar(session, abs, targetRoom, owner, i, ref playedArrivalSound);
                continue;
            }

            bool inNormalPipeFollow = abs.realizedCreature != null
                && abs.realizedCreature.inShortcut
                && session.Runtimes.TryGetValue(abs, out FamiliarRuntime pipeRt)
                && pipeRt.PipeFollowTicks > 0;
            if (abs.Room == targetRoom.abstractRoom
                && abs.realizedCreature != null
                && ((abs.realizedCreature.room == targetRoom && !abs.realizedCreature.inShortcut && !abs.realizedCreature.slatedForDeletetion)
                    || inNormalPipeFollow))
                continue;

            bool wasDifferentRoom = abs.Room != targetRoom.abstractRoom;
            if (abs.Room != null && wasDifferentRoom)
            {
                int roomDist = MothFamiliarRules.ComputeRoomDistance(
                    abs.Room.index,
                    targetRoom.abstractRoom.index,
                    idx => targetRoom.world.GetAbstractRoom(idx)?.connections,
                    MothFamiliarRules.TeleportRoomDistanceThreshold);
                if (!MothFamiliarRules.ShouldTeleportAcrossRooms(sameWorld: true, roomDist))
                    continue;
            }

            MoveFamiliarIntoRoom(session, abs, targetRoom, owner, i, playArrivalVisuals: wasDifferentRoom, ref playedArrivalSound);
        }
    }

    private void SummonAllFamiliarsToOwner(FamiliarSession session, Player owner)
    {
        Room targetRoom = owner?.room;
        if (targetRoom == null) return;

        bool playedSound = false;
        int summonedCount = 0;
        for (int i = session.Familiars.Count - 1; i >= 0; i--)
        {
            AbstractCreature abs = session.Familiars[i];
            if (abs == null || abs.slatedForDeletion || Held(abs)) continue;

            if (abs.world != targetRoom.world)
            {
                if (TransferCrossWorldFamiliar(session, abs, targetRoom, owner, i, ref playedSound))
                    summonedCount++;
                continue;
            }

            if (abs.Room == targetRoom.abstractRoom
                && abs.realizedCreature is Watcher.BigMoth moth
                && moth.room == targetRoom
                && !moth.inShortcut
                && !moth.slatedForDeletetion)
            {
                Vector2 oldPos = moth.bodyChunks != null && moth.bodyChunks.Length > 1
                    ? moth.bodyChunks[1].pos
                    : moth.firstChunk.pos;
                if (Vector2.Distance(oldPos, owner.mainBodyChunk.pos) <= MothFamiliarRules.SummonSkipDistance)
                    continue;

                Vector2 destPos = FindFollowSpawnPosition(targetRoom, owner.mainBodyChunk.pos, i);
                MothFamiliarVisuals.SpawnTeleportDepartureVisuals(targetRoom, oldPos, moth.scale);
                RemoveCreatureFromShortcuts(targetRoom.game?.shortcuts, moth);
                PlaceMothAt(moth, destPos);
                moth.shortcutDelay = 20;
                moth.enteringShortCut = null;
                moth.inShortcut = false;
                moth.flyUpness = 0f;
                moth.wantToFlyCounter = 0;
                moth.wantToFly = false;
                if (session.Runtimes.TryGetValue(abs, out FamiliarRuntime rt))
                {
                    rt.StuckAwayTicks = 0;
                    rt.PipeFollowTicks = 0;
                    rt.ReturningToOwner = false;
                    rt.ForageTarget = null;
                    rt.ForageDrainTicks = 0;
                }
                MothFamiliarVisuals.SpawnTeleportArrivalVisuals(targetRoom, destPos, moth.scale, playSound: !playedSound);
                playedSound = true;
                summonedCount++;
                continue;
            }

            MoveFamiliarIntoRoom(session, abs, targetRoom, owner, i, playArrivalVisuals: true, ref playedSound);
            summonedCount++;
        }

        if (summonedCount > 0)
        {
            showNotice?.Invoke($"已召集 {summonedCount} 只眷属");
            logInfo?.Invoke($"[MothFamiliar] Summoned {summonedCount} familiar(s) via command.");
        }
    }

    private bool TransferCrossWorldFamiliar(FamiliarSession session, AbstractCreature abs, Room targetRoom, Player owner,
        int index, ref bool playedArrivalSound)
    {
        if (!TryGetBigMothTemplate(out CreatureTemplate template)) return false;

        int ageCycles = session.Runtimes.TryGetValue(abs, out FamiliarRuntime oldRuntime) ? oldRuntime.AgeCycles : 0;
        float preservedHealth = abs.state is HealthState hs ? hs.health : 1f;
        RemoveFamiliarTrackingOnly(session, abs);
        DisposeAbstractFamiliar(abs);

        Vector2 spawnPos = FindFollowSpawnPosition(targetRoom, owner.mainBodyChunk.pos, index);
        SpawnFamiliar(session, targetRoom, template, spawnPos, index, ageCycles, insertIndex: index);
        AbstractCreature replacement = session.Familiars[index];
        if (replacement.state is HealthState newHs)
            newHs.health = preservedHealth;
        float arrivalScale = replacement.realizedCreature is Watcher.BigMoth repMoth
            ? repMoth.scale
            : MothFamiliarRules.ComputeGrowthScale(ageCycles);
        MothFamiliarVisuals.SpawnTeleportArrivalVisuals(targetRoom, spawnPos, arrivalScale, playSound: !playedArrivalSound);
        playedArrivalSound = true;
        return true;
    }

    private void MoveFamiliarIntoRoom(FamiliarSession session, AbstractCreature abs, Room targetRoom, Player owner,
        int index, bool playArrivalVisuals, ref bool playedArrivalSound)
    {
        Vector2 destPos = FindFollowSpawnPosition(targetRoom, owner.mainBodyChunk.pos, index);
        WorldCoordinate destCoord = targetRoom.GetWorldCoordinate(destPos);

        DetachAndDestroyRealizedCreature(abs, shortcuts: targetRoom.game?.shortcuts);

        int transferAge = 0;
        if (session.Runtimes.TryGetValue(abs, out FamiliarRuntime runtime))
        {
            runtime.Light?.Destroy();
            runtime.Light = null;
            runtime.StuckAwayTicks = 0;
            runtime.PipeFollowTicks = 0;
            runtime.ReturningToOwner = false;
            runtime.ForageTarget = null;
            runtime.ForageDrainTicks = 0;
            transferAge = runtime.AgeCycles;
        }

        if (TryGetBigMothTemplate(out CreatureTemplate baseTemplate))
            abs.creatureTemplate = CreateFamiliarTemplate(baseTemplate, transferAge) ?? abs.creatureTemplate;
        ConfigureFamiliarMothState(abs, session, transferAge);

        if (abs.InDen && abs.Room != null)
            abs.Room.MoveEntityOutOfDen(abs);

        abs.Room?.RemoveEntity(abs);
        abs.pos = destCoord;
        targetRoom.abstractRoom.AddEntity(abs);
        abs.RealizeInRoom();

        if (abs.realizedCreature is Watcher.BigMoth newMoth)
        {
            PlaceMothAt(newMoth, destPos);
            newMoth.shortcutDelay = 20;
            newMoth.enteringShortCut = null;
            newMoth.inShortcut = false;
            MothFamiliarVisuals.ApplyFamiliarIVars(newMoth);
            InitializeFriendlyMemory(abs, session.Game);
            if (playArrivalVisuals)
            {
                MothFamiliarVisuals.SpawnTeleportArrivalVisuals(targetRoom, destPos, newMoth.scale, playSound: !playedArrivalSound);
                playedArrivalSound = true;
            }
        }
    }

    private static void RemoveCreatureFromShortcuts(ShortcutHandler shortcuts, Creature creature)
    {
        if (shortcuts == null || creature == null) return;
        RemoveFromVesselList(shortcuts.transportVessels, creature);
        RemoveFromVesselList(shortcuts.betweenRoomsWaitingLobby, creature);
        RemoveFromVesselList(shortcuts.borderTravelVessels, creature);
        creature.inShortcutVessel = null;
        creature.inShortcut = false;
        creature.enteringShortCut = null;
    }

    private static void RemoveFromVesselList<T>(List<T> vessels, Creature creature) where T : ShortcutHandler.Vessel
    {
        if (vessels == null) return;
        for (int i = vessels.Count - 1; i >= 0; i--)
        {
            if (vessels[i]?.creature == creature)
                vessels.RemoveAt(i);
        }
    }

    private static void DetachAndDestroyRealizedCreature(AbstractCreature abs, Room fallbackRoom = null, ShortcutHandler shortcuts = null)
    {
        if (abs?.realizedCreature is not Creature realized) return;
        RemoveCreatureFromShortcuts(shortcuts ?? realized.room?.game?.shortcuts ?? fallbackRoom?.game?.shortcuts, realized);
        realized.LoseAllGrasps();
        if (realized is Watcher.BigMoth moth) moth.ReleaseTongue();
        if (realized.graphicsModule != null)
            realized.graphicsModule.dispose = true;
        Room prevRoom = realized.room ?? fallbackRoom;
        if (realized.room != null)
            realized.RemoveFromRoom();
        realized.slatedForDeletetion = false;
        prevRoom?.RemoveObject(realized);
        abs.realizedCreature = null;
        if (abs.abstractAI != null)
        {
            abs.abstractAI.RealAI = null;
            abs.abstractAI.path?.Clear();
        }
    }

    private static Vector2 FindFollowSpawnPosition(Room room, Vector2 ownerPos, int index)
    {
        float side = ((index & 1) == 0 ? 1f : -1f) * (32f + (index / 2) * 18f);
        Vector2 preferred = ownerPos + new Vector2(side, 30f + (index % 2) * 14f);
        preferred.x = Mathf.Clamp(preferred.x, 30f, Mathf.Max(30f, room.PixelWidth - 30f));
        preferred.y = Mathf.Clamp(preferred.y, 30f, Mathf.Max(30f, room.PixelHeight - 30f));
        if (!room.GetTile(preferred).Solid && !room.GetTile(preferred + Vector2.up * 20f).Solid) return preferred;

        for (int dy = 0; dy <= 2; dy++)
        {
            for (int dx = -2; dx <= 2; dx++)
            {
                if (dx == 0 && dy == 0) continue;
                Vector2 probe = ownerPos + new Vector2(dx * 20f, dy * 20f);
                if (probe.x < 20f || probe.y < 20f || probe.x >= room.PixelWidth - 20f || probe.y >= room.PixelHeight - 20f)
                    continue;
                if (!room.GetTile(probe).Solid) return probe;
            }
        }
        return ownerPos;
    }

    private void PruneDeadFamiliars(FamiliarSession session, Player owner)
    {
        for (int i = session.Familiars.Count - 1; i >= 0; i--)
        {
            AbstractCreature abs = session.Familiars[i];
            FamiliarLifecycleState lifecycle = MothFamiliarRules.ClassifyFamiliarLifecycle(
                abs == null,
                abs?.state != null,
                abs?.state?.alive == true,
                abs?.realizedCreature != null && abs.realizedCreature.dead,
                abs?.slatedForDeletion == true);
            if (lifecycle == FamiliarLifecycleState.Dead)
            {
                HandleFamiliarDeath(session, abs);
            }
            else if (lifecycle == FamiliarLifecycleState.NeedsRecovery
                && owner?.room != null
                && owner.room.readyForAI
                && !owner.inShortcut
                && !owner.enteringShortCut.HasValue)
            {
                int ageCycles = session.Runtimes.TryGetValue(abs, out FamiliarRuntime oldRuntime) ? oldRuntime.AgeCycles : 0;
                float preservedHealth = abs.state is HealthState hs ? hs.health : 1f;
                if (TryGetBigMothTemplate(out CreatureTemplate template))
                {
                    RemoveFamiliarTrackingOnly(session, abs);
                    DisposeAbstractFamiliar(abs);
                    Vector2 spawnPos = FindFollowSpawnPosition(owner.room, owner.mainBodyChunk.pos, i);
                    SpawnFamiliar(session, owner.room, template, spawnPos, i, ageCycles, insertIndex: i);
                    if (session.Familiars[i].state is HealthState newHs)
                        newHs.health = preservedHealth;
                    logWarning?.Invoke("[MothFamiliar] Recovered living familiar whose abstract entity was externally slated for deletion.");
                }
            }
        }
    }

    private void HandleFamiliarDeath(FamiliarSession session, AbstractCreature abs)
    {
        if (abs == null || !session.FamiliarSet.Contains(abs)) return;

        int listIndex = session.Familiars.IndexOf(abs);
        int ageCycles = session.Runtimes.TryGetValue(abs, out FamiliarRuntime runtime) ? runtime.AgeCycles : -1;

        RemoveFamiliarTrackingOnly(session, abs);

        if (listIndex >= 0 && listIndex < session.Data.LivingAges.Count)
        {
            session.Data.LivingAges.RemoveAt(listIndex);
        }
        else if (ageCycles >= 0)
        {
            int matched = session.Data.LivingAges.IndexOf(ageCycles);
            if (matched >= 0) session.Data.LivingAges.RemoveAt(matched);
            else if (session.Data.LivingAges.Count > 0) session.Data.LivingAges.RemoveAt(session.Data.LivingAges.Count - 1);
        }
        else if (session.Data.LivingAges.Count > 0)
        {
            session.Data.LivingAges.RemoveAt(session.Data.LivingAges.Count - 1);
        }

        if (FaithCarryover.TryGetNormalSaveEntries(session.Save, out IList<string> entries))
            MothFamiliarSave.Write(entries, session.Data);

        logInfo?.Invoke($"[MothFamiliar] Familiar perished permanently this cycle; remaining living={session.Data.LivingCount}.");
    }

    private void RemoveFamiliarTrackingOnly(FamiliarSession session, AbstractCreature abs)
    {
        session.Familiars.Remove(abs);
        session.FamiliarSet.Remove(abs);
        if (session.Runtimes.TryGetValue(abs, out FamiliarRuntime runtime))
        {
            runtime.Light?.Destroy();
            runtime.Light = null;
            session.Runtimes.Remove(abs);
        }
        familiarToSession.Remove(abs);
    }

    private static void DisposeAbstractFamiliar(AbstractCreature abs)
    {
        if (abs == null) return;
        DetachAndDestroyRealizedCreature(abs);
        if (abs.InDen && abs.Room != null)
            abs.Room.MoveEntityOutOfDen(abs);
        abs.Room?.RemoveEntity(abs);
        abs.Destroy();
    }

    private void CleanupSessionFamiliars(FamiliarSession session)
    {
        foreach (AbstractCreature abs in new List<AbstractCreature>(session.Familiars))
            RemoveFamiliarTrackingOnly(session, abs);
        foreach (AbstractCreature eggAbs in new List<AbstractCreature>(session.dreamEggs.Keys))
            RemoveDreamEgg(session, eggAbs, disposeAbstract: false);
    }

    private void ClearAllRuntimeState()
    {
        MothDreamVisuals.Clear(null);
        foreach (FamiliarRuntime runtime in GetAllRuntimes())
        {
            runtime.Light?.Destroy();
            runtime.Light = null;
        }
        foreach (DreamEggRuntime eggRuntime in GetAllDreamEggRuntimes())
        {
            if (eggRuntime.Effect != null && !eggRuntime.Effect.slatedForDeletetion)
                eggRuntime.Effect.Destroy();
            eggRuntime.Effect = null;
        }
        familiarToSession.Clear();
        eggToSession.Clear();
        sessions = new ConditionalWeakTable<RainWorldGame, FamiliarSession>();
    }

    private IEnumerable<FamiliarRuntime> GetAllRuntimes()
    {
        var seen = new HashSet<FamiliarSession>();
        foreach (FamiliarSession session in familiarToSession.Values)
        {
            if (!seen.Add(session)) continue;
            foreach (FamiliarRuntime runtime in session.Runtimes.Values)
                yield return runtime;
        }
    }

    private IEnumerable<DreamEggRuntime> GetAllDreamEggRuntimes()
    {
        var seen = new HashSet<FamiliarSession>();
        foreach (FamiliarSession session in eggToSession.Values)
        {
            if (!seen.Add(session)) continue;
            foreach (DreamEggRuntime runtime in session.dreamEggs.Values)
                yield return runtime;
        }
    }

    private void PruneDreamEggs(FamiliarSession session)
    {
        if (session == null || session.dreamEggs.Count == 0) return;
        foreach (KeyValuePair<AbstractCreature, DreamEggRuntime> pair in new List<KeyValuePair<AbstractCreature, DreamEggRuntime>>(session.dreamEggs))
        {
            AbstractCreature abs = pair.Key;
            DreamEggRuntime runtime = pair.Value;
            if (abs == null || abs.slatedForDeletion || abs.state == null || !abs.state.alive)
            {
                RemoveDreamEgg(session, abs, disposeAbstract: false);
                continue;
            }
            if (abs.Room != runtime.SpawnAbstractRoom)
            {
                RemoveDreamEgg(session, abs, disposeAbstract: false);
                continue;
            }
            if (abs.realizedCreature is not Watcher.MothGrub grub || grub.dead || grub.slatedForDeletetion)
            {
                bool unloaded = abs.realizedCreature == null && runtime.SpawnRoom?.abstractRoom?.realizedRoom == null;
                RemoveDreamEgg(session, abs, disposeAbstract: unloaded);
                continue;
            }
            if (grub.room != null && grub.room != runtime.SpawnRoom)
            {
                RemoveDreamEgg(session, abs, disposeAbstract: false);
                continue;
            }
            if (runtime.Effect == null || runtime.Effect.slatedForDeletetion)
            {
                RemoveDreamEgg(session, abs, disposeAbstract: false);
            }
        }
    }

    private void RemoveDreamEgg(FamiliarSession session, AbstractCreature abs, bool disposeAbstract)
    {
        if (abs == null) return;
        if (session != null && session.dreamEggs.TryGetValue(abs, out DreamEggRuntime runtime))
        {
            session.dreamEggs.Remove(abs);
            if (runtime.Effect != null && !runtime.Effect.slatedForDeletetion)
                runtime.Effect.Destroy();
            runtime.Effect = null;
        }
        eggToSession.Remove(abs);
        if (disposeAbstract)
            DisposeAbstractFamiliar(abs);
    }

    private void TrySpawnRoomEgg(FamiliarSession session, Player owner)
    {
        Room room = owner.room;
        if (room == null || room == session.LastEggCheckedRoom) return;
        session.LastEggCheckedRoom = room;

        if (!HasMothGrubSupport()) return;
        if (RoomHasEgg(session, room)) return;

        string regionName = room.world?.region?.name ?? room.world?.name;
        string roomName = room.abstractRoom.name;
        int tierCap = ResolveFamiliarCap(session);
        bool shouldSpawn = MothFamiliarRules.ShouldSpawnEggInRoom(
            regionName,
            roomName,
            room.abstractRoom.shelter,
            room.abstractRoom.gate,
            room.abstractRoom.offScreenDen,
            session.Save.cycleNumber,
            eggRoomSpawnChance?.Invoke() ?? MothFamiliarRules.DefaultSpawnChance,
            session.Data.LivingCount,
            session.Data.EggCycles.Count,
            session.CollectedRooms.Contains(roomName),
            tierCap);

        if (!shouldSpawn) return;

        if (!TryFindSafeEggPosition(room, session.Save.cycleNumber, roomName, out Vector2 eggPos))
            return;

        if (SpawnEggObject(session, room, eggPos, roomName, isNaturalRoomEgg: true))
            logInfo?.Invoke($"[MothFamiliar] Spawned dream moth egg in {roomName} ({eggPos.x:F0}, {eggPos.y:F0}).");
    }

    private void HandleDebugSpawnHotkey(FamiliarSession session, Player owner)
    {
        if (debugEnabled?.Invoke() != true) return;
        KeyCode key = debugSpawnEggKey?.Invoke() ?? KeyCode.None;
        if (key == KeyCode.None || !Input.GetKeyDown(key)) return;

        int frame = Time.frameCount;
        if (lastDebugSpawnFrame == frame) return;
        lastDebugSpawnFrame = frame;

        if (owner.room == null || owner.inShortcut || owner.enteringShortCut.HasValue) return;
        if (!HasMothGrubSupport())
        {
            showNotice?.Invoke("未启用 Watcher DLC，无法生成蛾子卵");
            return;
        }

        Vector2 spawnPos = FindDebugEggPosition(owner);
        if (SpawnEggObject(session, owner.room, spawnPos, owner.room.abstractRoom.name, isNaturalRoomEgg: false))
        {
            showNotice?.Invoke("已在前方生成测试蛾子卵（靠近冥想收入梦境）");
            logInfo?.Invoke($"[MothFamiliar] Debug spawned moth egg at {owner.room.abstractRoom.name} ({spawnPos.x:F0}, {spawnPos.y:F0}).");
        }
    }

    private bool SpawnEggObject(FamiliarSession session, Room room, Vector2 pos, string sourceRoomName, bool isNaturalRoomEgg)
    {
        if (session == null || room == null) return false;
        if (!TryGetMothGrubTemplate(out CreatureTemplate grubTemplate)) return false;

        WorldCoordinate coord = room.GetWorldCoordinate(pos);
        var abs = new AbstractCreature(room.world, grubTemplate, null, coord, room.game.GetNewID())
        {
            saveCreature = false,
            destroyOnAbstraction = false
        };
        if (abs.state is Watcher.MothGrub.MothGrubState grubState)
            grubState.growthStage = 0;

        var eggRuntime = new DreamEggRuntime(abs, room, sourceRoomName, isNaturalRoomEgg);
        session.dreamEggs[abs] = eggRuntime;
        eggToSession[abs] = session;

        room.abstractRoom.AddEntity(abs);
        abs.RealizeInRoom();

        if (abs.realizedCreature is not Watcher.MothGrub grub)
        {
            RemoveDreamEgg(session, abs, disposeAbstract: true);
            return false;
        }

        PlaceMothGrubAt(grub, pos);

        float holdSeconds = Mathf.Clamp(eggMeditationSeconds?.Invoke() ?? 1.5f, 0.3f, 10f);
        var eggEffect = new MothEggEffect(
            grub,
            holdSeconds,
            isRadiance,
            player => stateFor(player)?.IsMeditating == true,
            () => MothFamiliarSave.CanAddEgg(session.Data, ResolveFamiliarCap(session)),
            (collectedEgg, collector) =>
            {
                int tierCap = ResolveFamiliarCap(session);
                if (!MothFamiliarSave.CanAddEgg(session.Data, tierCap)) return;
                Vector2 collectPos = collectedEgg.pos;
                Room collectRoom = collectedEgg.room ?? grub.room ?? room;

                session.Data.EggCycles.Add(0);
                if (isNaturalRoomEgg && !string.IsNullOrEmpty(sourceRoomName))
                    session.CollectedRooms.Add(sourceRoomName);
                if (FaithCarryover.TryGetNormalSaveEntries(session.Save, out IList<string> entries))
                    MothFamiliarSave.Write(entries, session.Data);

                RemoveDreamEgg(session, abs, disposeAbstract: true);
                collectedEgg.Destroy();

                SyncAllPlayerBonuses(session.Game, session);
                MothFamiliarVisuals.SpawnCollectVisuals(collectRoom, collectPos);
                collectRoom?.PlaySound(SoundID.SS_Mycelia_Spark, collectPos, 0.7f, 1.35f);
                showNotice?.Invoke($"已将蛾子卵收入梦境（{session.Data.TotalCount}/{tierCap}）");
                logInfo?.Invoke($"[MothFamiliar] Collected moth egg in {sourceRoomName}; total={session.Data.TotalCount}/{tierCap} (tier={ResolveCurrentTier(session)}).");
            },
            () =>
            {
                int tierCap = ResolveFamiliarCap(session);
                if (tierCap <= 0)
                    showNotice?.Invoke($"需达到 {MothFamiliarRules.MinTierForFamiliars} 级神力才能收容蛾子卵");
                else
                    showNotice?.Invoke($"当前神力等级眷属已达上限（{session.Data.TotalCount}/{tierCap}）");
            },
            _ => RemoveDreamEgg(session, abs, disposeAbstract: false));

        eggRuntime.Effect = eggEffect;
        room.AddObject(eggEffect);
        return true;
    }

    private static void PlaceMothGrubAt(Watcher.MothGrub grub, Vector2 pos)
    {
        if (grub?.bodyChunks == null) return;
        for (int i = 0; i < grub.bodyChunks.Length; i++)
        {
            if (grub.bodyChunks[i] == null) continue;
            grub.bodyChunks[i].HardSetPosition(pos + new Vector2((i - 2) * 2f, i == 0 ? 4f : 0f));
            grub.bodyChunks[i].vel = Vector2.zero;
        }
        grub.graphicsModule?.Reset();
    }

    private static bool RoomHasEgg(FamiliarSession session, Room room)
    {
        if (room == null) return false;
        if (session != null)
        {
            foreach (DreamEggRuntime egg in session.dreamEggs.Values)
            {
                if (egg != null && (egg.SpawnRoom == room || egg.SpawnAbstractRoom == room.abstractRoom))
                    return true;
            }
        }
        if (room.updateList != null)
        {
            for (int i = 0; i < room.updateList.Count; i++)
                if (room.updateList[i] is MothEggEffect && !room.updateList[i].slatedForDeletetion)
                    return true;
        }
        return false;
    }

    private static bool TryFindSafeEggPosition(Room room, int cycleNumber, string roomName, out Vector2 pos)
    {
        pos = Vector2.zero;
        if (room == null || room.TileWidth < 5 || room.TileHeight < 5) return false;

        var candidates = new List<Vector2>();
        for (int x = 2; x < room.TileWidth - 2; x++)
        {
            for (int y = 2; y < room.TileHeight - 2; y++)
            {
                Room.Tile below = room.GetTile(x, y - 1);
                Room.Tile current = room.GetTile(x, y);
                Room.Tile above = room.GetTile(x, y + 1);
                bool ground = below.Terrain == Room.Tile.TerrainType.Solid || below.Terrain == Room.Tile.TerrainType.Floor;
                if (!ground) continue;
                if (current.Solid || current.Terrain == Room.Tile.TerrainType.Slope || current.shortCut != 0) continue;
                if (above.Solid) continue;

                Vector2 candidate = new(x * 20f + 10f, y * 20f + 7f);
                if (room.PointSubmerged(candidate)) continue;
                if (room.CameraViewingPoint(candidate) < 0) continue;
                candidates.Add(candidate);
            }
        }

        if (candidates.Count == 0) return false;
        float roll = MothFamiliarRules.DeterministicRoll(cycleNumber ^ 0x51F3, roomName + "#POS");
        int idx = Mathf.Clamp((int)(roll * candidates.Count), 0, candidates.Count - 1);
        pos = candidates[idx];
        return true;
    }

    private static Vector2 FindDebugEggPosition(Player owner)
    {
        Room room = owner.room;
        Vector2 forward = owner.mainBodyChunk.pos + new Vector2(owner.flipDirection * 38f, 6f);
        forward.x = Mathf.Clamp(forward.x, 30f, Mathf.Max(30f, room.PixelWidth - 30f));
        forward.y = Mathf.Clamp(forward.y, 30f, Mathf.Max(30f, room.PixelHeight - 30f));

        Vector2? ground = SharedPhysics.ExactTerrainRayTracePos(room, forward, forward + Vector2.down * 240f);
        if (ground.HasValue)
        {
            Vector2 landed = ground.Value + new Vector2(0f, 8f);
            if (!room.GetTile(landed).Solid) return landed;
        }
        return !room.GetTile(forward).Solid ? forward : owner.bodyChunks[1].pos;
    }

    private void SyncAllPlayerBonuses(RainWorldGame game, FamiliarSession session)
    {
        if (game?.Players == null || session == null) return;
        decimal remainingNeeded = DepositSessionEggOverflow(session, null, allowDeposit: false);
        foreach (AbstractCreature absPlayer in game.Players)
        {
            if (absPlayer?.realizedCreature is not Player player || player.dead || !isRadiance(player)) continue;
            FaithState state = stateFor(player);
            if (state != null)
                remainingNeeded = DepositSessionEggOverflow(session, state, allowDeposit: true);
        }
        foreach (AbstractCreature absPlayer in game.Players)
        {
            if (absPlayer?.realizedCreature is not Player player || !isRadiance(player)) continue;
            FaithState state = stateFor(player);
            if (state != null && state.BonusMaximum != remainingNeeded)
                state.SetBonusMaximum(remainingNeeded);
        }
    }

    private bool HasBigMothSupport() => TryGetBigMothTemplate(out _);

    private bool HasSmallMothSupport() => TryGetSmallMothTemplate(out _);

    private bool HasMothGrubSupport() => TryGetMothGrubTemplate(out _);

    private bool TryGetBigMothTemplate(out CreatureTemplate template)
    {
        template = null;
        try
        {
            if (!ModManager.Watcher)
            {
                LogWatcherUnavailableOnce("ModManager.Watcher is disabled; skipping moth familiar spawn/AI.");
                return false;
            }
            CreatureTemplate.Type bigMothType = Watcher.WatcherEnums.CreatureTemplateType.BigMoth;
            if (bigMothType != null)
            {
                template = StaticWorld.GetCreatureTemplate(bigMothType);
                if (template != null) return true;
            }
            return TryGetSmallMothTemplate(out template);
        }
        catch (Exception ex)
        {
            LogWatcherUnavailableOnce("Watcher BigMoth template check failed: " + ex.Message);
            return TryGetSmallMothTemplate(out template);
        }
    }

    private bool TryGetSmallMothTemplate(out CreatureTemplate template)
    {
        template = null;
        try
        {
            if (!ModManager.Watcher)
            {
                LogWatcherUnavailableOnce("ModManager.Watcher is disabled; skipping moth familiar spawn/AI.");
                return false;
            }
            CreatureTemplate.Type smallMothType = Watcher.WatcherEnums.CreatureTemplateType.SmallMoth;
            if (smallMothType == null)
            {
                LogWatcherUnavailableOnce("WatcherEnums.CreatureTemplateType.SmallMoth is null; skipping moth familiar spawn/AI.");
                return false;
            }
            template = StaticWorld.GetCreatureTemplate(smallMothType);
            if (template == null)
            {
                LogWatcherUnavailableOnce("StaticWorld.GetCreatureTemplate(SmallMoth) returned null; skipping moth familiar spawn/AI.");
                return false;
            }
            return true;
        }
        catch (Exception ex)
        {
            LogWatcherUnavailableOnce("Watcher SmallMoth template check failed: " + ex.Message);
            return false;
        }
    }

    private bool TryGetMothGrubTemplate(out CreatureTemplate template)
    {
        template = null;
        try
        {
            if (!ModManager.Watcher)
            {
                LogWatcherUnavailableOnce("ModManager.Watcher is disabled; skipping dream moth egg spawn.");
                return false;
            }
            CreatureTemplate.Type mothGrubType = Watcher.WatcherEnums.CreatureTemplateType.MothGrub;
            if (mothGrubType == null)
            {
                LogWatcherUnavailableOnce("WatcherEnums.CreatureTemplateType.MothGrub is null; skipping dream moth egg spawn.");
                return false;
            }
            template = StaticWorld.GetCreatureTemplate(mothGrubType);
            if (template == null)
            {
                LogWatcherUnavailableOnce("StaticWorld.GetCreatureTemplate(MothGrub) returned null; skipping dream moth egg spawn.");
                return false;
            }
            return true;
        }
        catch (Exception ex)
        {
            LogWatcherUnavailableOnce("Watcher MothGrub template check failed: " + ex.Message);
            return false;
        }
    }

    private void LogWatcherUnavailableOnce(string reason)
    {
        if (watcherUnavailableLogged) return;
        watcherUnavailableLogged = true;
        logInfo?.Invoke("[MothFamiliar] " + reason);
    }

    private Player FindPrimaryRadiance(RainWorldGame game)
    {
        if (game?.Players == null) return null;
        Player fallback = null;
        foreach (AbstractCreature abs in game.Players)
        {
            if (abs?.realizedCreature is not Player player || !isRadiance(player)) continue;
            if (!player.dead && abs.state?.dead != true) return player;
            fallback ??= player;
        }
        return fallback;
    }

    private Player FindNearestLivingRadiance(Room room, Vector2 pos)
    {
        if (room?.game?.Players == null) return null;
        Player best = null;
        float bestSq = float.MaxValue;
        foreach (AbstractCreature abs in room.game.Players)
        {
            if (abs?.realizedCreature is not Player player || player.room != room || player.dead || !isRadiance(player))
                continue;
            float sq = (player.mainBodyChunk.pos - pos).sqrMagnitude;
            if (sq < bestSq)
            {
                bestSq = sq;
                best = player;
            }
        }
        return best;
    }

    private bool IsRadianceCreature(Creature creature) =>
        creature is Player player && isRadiance(player);

    private static bool IsRadianceAbstract(AbstractCreature abs) =>
        abs?.realizedCreature is Player p
            ? p.SlugCatClass?.value == CharacterId
            : abs?.state is PlayerState ps && ps.slugcatCharacter?.value == CharacterId;

    private static int ResolveCurrentTier(FamiliarSession session)
    {
        SaveState save = session?.Save ?? session?.Game?.GetStorySession?.saveState;
        DeathPersistentSaveData data = save?.deathPersistentSaveData;
        if (data == null) return 1;
        return DivineProgressionRules.TierFromKarma(data.karma);
    }

    private static int ResolveFamiliarCap(FamiliarSession session) =>
        MothFamiliarRules.MaxFamiliarsForTier(ResolveCurrentTier(session));

    private static bool IsRadianceStory(RainWorldGame game) =>
        game != null && game.IsStorySession && game.StoryCharacter != null && game.StoryCharacter.value == CharacterId;

    private static bool SameLayer(PhysicalObject a, PhysicalObject b) =>
        a?.abstractPhysicalObject != null && b?.abstractPhysicalObject != null
        && (a.abstractPhysicalObject.rippleLayer == b.abstractPhysicalObject.rippleLayer
            || a.abstractPhysicalObject.rippleBothSides
            || b.abstractPhysicalObject.rippleBothSides);
}
