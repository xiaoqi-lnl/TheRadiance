using System;
using System.Collections.Generic;
using UnityEngine;

namespace TheRadiance;

internal sealed class TeleportSystem
{
    private const float SearchRadius = 40f;
    private const int Step = 5;

    private sealed class Session
    {
        internal readonly TeleportState State = new();
        internal Room Room;
        internal RainWorldGame Game;
        internal TeleportPreview Preview;
        internal Vector2 Shown, Drawn;
        internal bool ShownValid, DrawnValid, HasDrawn;
        internal bool WindupSoundPlayed, HasWeakness, Preparing;
        internal readonly TeleportGravityRamp GravityRamp = new();
        internal DarknessProfile Weakness=DarknessProfile.Normal;
        internal double PrepareRemaining,PrepareElapsed;
        internal Vector2 Destination;
    }
    private readonly Dictionary<Player, Session> sessions = new();
    private readonly float range;
    private readonly Func<Player, float> rangeFor;
    private readonly Action<Player> onLockedAttempt;
    private readonly double cost, cooldown;
    private readonly Action<PlayerGraphics> resetFeathers;
    private readonly Action<Player> recordTeleportAppearance;
    internal Func<Player,DarknessProfile> WeaknessProfile;

    internal TeleportSystem(float range, double cost, double cooldown, Action<PlayerGraphics> resetFeathers)
        : this(range, cost, cooldown, resetFeathers, null)
    {
    }

    internal TeleportSystem(float range, double cost, double cooldown, Action<PlayerGraphics> resetFeathers,
        Action<Player> recordTeleportAppearance)
        : this(range, cost, cooldown, resetFeathers, recordTeleportAppearance, null, null)
    {
    }

    internal TeleportSystem(float range, double cost, double cooldown, Action<PlayerGraphics> resetFeathers,
        Action<Player> recordTeleportAppearance, Func<Player, float> rangeFor, Action<Player> onLockedAttempt)
    {
        this.range=range; this.rangeFor=rangeFor ?? (_ => range); this.onLockedAttempt=onLockedAttempt;
        this.cost=cost; this.cooldown=cooldown; this.resetFeathers=resetFeathers;
        this.recordTeleportAppearance=recordTeleportAppearance;
    }

    internal bool Tick(Player player, FaithState faith, bool active, bool eligible,
        bool controlsActive, bool grabDown, Vector2 direction)
    {
        if (!sessions.TryGetValue(player, out Session session)) sessions.Add(player, session = new Session());
        Room room = player.room;
        float effectiveRange = rangeFor(player);
        if (room != null) session.Game = room.game;
        session.State.Advance(1d / 40d, active);
        if (!SkillLearning.IsLearned(player, RadianceSkill.Teleport))
        {
            session.State.Step(false, controlsActive, grabDown, direction.sqrMagnitude > 0.01f, session.Room == null || session.Room == room);
            if (session.State.PressedThisStep && direction.sqrMagnitude > 0.01f) onLockedAttempt?.Invoke(player);
            Hide(session);
            return false;
        }
        if(session.Preparing)
        {
            if(!eligible || !controlsActive || room!=session.Room || !ValidDestination(room,player,session.Destination,effectiveRange))
            {session.State.Cancel();Hide(session);return false;}
            // Keep observing the real edge while this cast prepares; a held new press can aim the next cast.
            session.State.Step(true,controlsActive,grabDown,direction.sqrMagnitude>0.01f,true);
            if(!active)return false;
            session.Weakness=WeaknessProfile?.Invoke(player)??DarknessProfile.Normal;session.HasWeakness=true;
            session.PrepareElapsed+=1d/40d;
            session.PrepareRemaining=Math.Max(0,session.Weakness.AddedWindup-session.PrepareElapsed);
            if(session.PrepareRemaining>1e-9)return false;
            bool completed=TryCast(player,faith,session.State,session.Destination,effectiveRange,session.Weakness.Cost(cost),cooldown,resetFeathers);
            if(completed){session.GravityRamp.Begin(player);SkillAudio.Play(SkillSoundEvent.PlayerAppear,room,player.mainBodyChunk.pos);recordTeleportAppearance?.Invoke(player);}
            Hide(session);return completed;
        }
        bool sameRoom = session.Room == null || session.Room == room;
        bool hasDirection = direction.sqrMagnitude > 0.01f;
        TeleportInput input = session.State.Step(eligible && room != null, controlsActive, grabDown, hasDirection, sameRoom);
        if (input == TeleportInput.Preview)
        {
            direction.Normalize();
            Vector2? found = Resolve(room, player, direction, effectiveRange);
            if (session.Preview == null || session.Preview.slatedForDeletetion || session.Room != room)
            {
                Hide(session);
                session.Room=room;
                session.Preview=new TeleportPreview(player, (marker, position, valid) => {
                    if (session.Preview != marker || session.Room != player.room) return;
                    session.Drawn = position; session.DrawnValid = valid; session.HasDrawn = true;
                });
                room.AddObject(session.Preview);
            }
            session.Shown = found ?? player.mainBodyChunk.pos + direction * effectiveRange;
            var weakness=WeaknessProfile?.Invoke(player)??DarknessProfile.Normal;
            session.Weakness=weakness;session.HasWeakness=true;
            session.ShownValid = found.HasValue && session.State.Ready && faith.Remaining > 0 && faith.Remaining >= weakness.Cost(cost);
            session.Preview.SetTarget(session.Shown, direction, session.ShownValid);
            if (session.ShownValid && !session.WindupSoundPlayed)
            {
                session.WindupSoundPlayed = true;
                SkillAudio.Play(SkillSoundEvent.TeleportWindup, room, player.mainBodyChunk.pos);
            }
            return false;
        }
        bool requested = input == TeleportInput.Cast && session.Room == room && session.HasDrawn;
        if(requested)
        {
            session.Weakness=WeaknessProfile?.Invoke(player)??DarknessProfile.Normal;session.HasWeakness=true;
            session.DrawnValid=session.DrawnValid&&ValidDestination(room,player,session.Drawn,effectiveRange)&&session.State.Ready
                &&faith.Remaining>0&&faith.Remaining>=session.Weakness.Cost(cost);
            requested=session.DrawnValid;
        }
        if(requested && session.Weakness.AddedWindup>0)
        {
            session.Preparing=true;session.PrepareElapsed=0;session.PrepareRemaining=session.Weakness.AddedWindup;session.Destination=session.Drawn;
            session.Preview?.Destroy();session.Preview=null;return false;
        }
        bool cast=requested&&TryCast(player,faith,session.State,session.Drawn,effectiveRange,session.Weakness.Cost(cost),cooldown,resetFeathers);
        if (cast)
        {
            session.GravityRamp.Begin(player);
            SkillAudio.Play(SkillSoundEvent.PlayerAppear, room, player.mainBodyChunk.pos);
            recordTeleportAppearance?.Invoke(player);
        }
        Hide(session);
        return cast;
    }

    internal bool IsOccupied(Player player) => sessions.TryGetValue(player, out Session session)
        && (session.Preparing || session.State.Aiming || (session.Preview != null && !session.Preview.slatedForDeletetion));

    internal bool HasValidPreview(Player player) => sessions.TryGetValue(player, out Session session)
        && session.Preview != null && !session.Preview.slatedForDeletetion && session.ShownValid;

    internal double PreparationRemaining(Player player) =>
        sessions.TryGetValue(player, out Session session) && session.Preparing ? session.PrepareRemaining : 0d;

    internal float GravityScaleFor(Player player) => sessions.TryGetValue(player, out Session session)
        ? session.GravityRamp.ScaleFor(player) : 1f;

    internal void AdvanceGravityRamp(Player player)
    {
        if (sessions.TryGetValue(player, out Session session)) session.GravityRamp.Advance(player);
    }

    internal void ClearGravityRamp(Player player)
    {
        if (sessions.TryGetValue(player, out Session session)) session.GravityRamp.Clear();
    }

    internal void CancelPlayerGesture(Player player)
    {
        if (!sessions.TryGetValue(player, out Session session)) return;
        session.State.Cancel();
        Hide(session);
    }

    private static void Hide(Session session)
    {
        session.Preview?.Destroy();
        session.Preview=null; session.Room=null; session.ShownValid=false;
        session.HasDrawn=false; session.DrawnValid=false; session.WindupSoundPlayed=false;
        session.HasWeakness=false;session.Weakness=DarknessProfile.Normal;session.Preparing=false;session.PrepareRemaining=session.PrepareElapsed=0;
    }

    internal void CancelGame(RainWorldGame game)
    {
        foreach (Session session in sessions.Values)
            if (session.Game == game) { session.State.Cancel(); Hide(session); }
    }

    internal void Clear(RainWorldGame game)
    {
        TeleportGoldParticles.Clear(game);
        foreach (Player player in new List<Player>(sessions.Keys))
            if (game == null || sessions[player].Game == game)
            {
                sessions[player].GravityRamp.Clear();
                Hide(sessions[player]);
                sessions.Remove(player);
            }
    }

    internal static Vector2? Resolve(Room room, Player player, Vector2 direction, float range)
    {
        if (direction.sqrMagnitude < 0.0001f || range <= 0f) return null;
        direction.Normalize();
        Vector2 origin = player.bodyChunks[0].pos;
        Vector2 desired = origin + direction * range;
        if (ValidDestination(room, player, desired, range)) return desired;
        Vector2? best = null;
        float bestDistance = float.MaxValue, bestForward = float.MinValue;
        for (int y = -40; y <= 40; y += Step)
        for (int x = -40; x <= 40; x += Step)
        {
            if (x*x + y*y > SearchRadius*SearchRadius) continue;
            Vector2 candidate = desired + new Vector2(x, y);
            if (!ValidDestination(room, player, candidate, range)) continue;
            float deviation = x*x + y*y;
            float forward = Vector2.Dot(candidate - origin, direction);
            if (deviation < bestDistance || (deviation == bestDistance && forward > bestForward))
            {
                best = candidate;
                bestDistance = deviation;
                bestForward = forward;
            }
        }
        return best;
    }

    internal static bool ValidDestination(Room room, Player player, Vector2 destination, float range)
    {
        if (room == null || player == null || player.room != room || player.bodyChunks == null || player.bodyChunks.Length < 2) return false;
        Vector2 delta = destination - player.bodyChunks[0].pos;
        float length2 = delta.sqrMagnitude;
        if (length2 > range * range + 0.001f || length2 < range * range * 0.25f) return false;
        return ClearCircle(room, player.bodyChunks[0].pos + delta, player.bodyChunks[0].rad) &&
            ClearCircle(room, player.bodyChunks[1].pos + delta, player.bodyChunks[1].rad);
    }

    internal static bool TryCast(Player player, FaithState faith, TeleportState state, Vector2 destination,
        float range, double cost, double cooldown, Action<PlayerGraphics> resetFeathers)
    {
        if (!state.Ready || !ValidDestination(player.room, player, destination, range) || !faith.TrySpend(cost)) return false;
        Room room = player.room;
        TeleportRestraints.ReleasePlayerRestraints(room, player);
        Vector2 delta = destination - player.bodyChunks[0].pos;
        if (player.playerInAntlers != null)
        {
            player.playerInAntlers.playerDisconnected = true;
            player.playerInAntlers = null;
            player.animation = Player.AnimationIndex.None;
            player.wantToGrab = 0;
        }
        for (int i = 0; i < 2; i++)
        {
            BodyChunk chunk = player.bodyChunks[i];
            chunk.HardSetPosition(chunk.pos + delta);
            chunk.vel = Vector2.zero;
        }
        if (player.graphicsModule is PlayerGraphics graphics)
        {
            if (graphics.drawPositions != null)
                for (int i = 0; i < graphics.drawPositions.GetLength(0); i++)
                {
                    graphics.drawPositions[i, 0] += delta;
                    graphics.drawPositions[i, 1] = graphics.drawPositions[i, 0];
                }
            if (graphics.bodyParts != null)
                foreach (BodyPart part in graphics.bodyParts)
                {
                    part.pos += delta;
                    part.lastPos = part.pos;
                }
            resetFeathers?.Invoke(graphics);
        }
        state.Commit(cooldown);
        room.AddObject(new TeleportGoldParticles(player, player.mainBodyChunk.pos));
        return true;
    }

    private static bool ClearCircle(Room room, Vector2 center, float radius)
    {
        if (center.x-radius < 0 || center.y-radius < 0 || center.x+radius >= room.PixelWidth || center.y+radius >= room.PixelHeight) return false;
        int minX = Mathf.FloorToInt((center.x-radius)/20f), maxX = Mathf.FloorToInt((center.x+radius)/20f);
        int minY = Mathf.FloorToInt((center.y-radius)/20f), maxY = Mathf.FloorToInt((center.y+radius)/20f);
        for (int x=minX; x<=maxX; x++)
        for (int y=minY; y<=maxY; y++)
        {
            Room.Tile tile = room.GetTile(x,y);
            bool blocked = room.HasAnySolid(x,y) || tile.Terrain == Room.Tile.TerrainType.Slope ||
                tile.Terrain == Room.Tile.TerrainType.Floor || tile.Terrain == Room.Tile.TerrainType.ShortcutEntrance || tile.shortCut != 0;
            if (!blocked) continue;
            float nearestX = Mathf.Clamp(center.x, x*20f, (x+1)*20f);
            float nearestY = Mathf.Clamp(center.y, y*20f, (y+1)*20f);
            float dx = center.x-nearestX, dy = center.y-nearestY;
            if (dx*dx + dy*dy <= radius*radius) return false;
        }
        return true;
    }
}
