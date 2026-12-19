using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using HUD;
using MonoMod.Cil;

namespace TheRadiance;

public sealed partial class Plugin
{
    // Optional integration point. No provider = no infected dialogue.
    public static Func<Oracle, bool> OracleInfectionQuery { get; set; }

    private static List<string> DialogueHistory(OracleBehavior speaker) =>
        speaker.oracle.room.game.GetStorySession.saveState.miscWorldSaveData.unrecognizedSaveStrings;

    private void Queued(OracleBehavior speaker, OracleScript script)
    {
        script.MarkQueued(DialogueHistory(speaker));
        Logger.LogInfo("[Dialogue] " + script.Key);
    }

    private string dialogueRoot;
    private readonly ConditionalWeakTable<DialogBox.Message, Delay> delays = new();
    private sealed class Delay { internal int Frames; }
    private DialogBox capturing;
    private List<DialogBox.Message> greeting;

    private void AttachDialogues()
    {
        dialogueRoot = Path.Combine(SkillAudio.ModRootFromPluginLocation(Info.Location), "dialogues");
        IL.Oracle.ctor += MoonUnderstands;
        On.SSOracleBehavior.SeePlayer += PebblesSee;
        On.SSOracleBehavior.NewAction += PebblesAction;
        On.SSOracleBehavior.PebblesConversation.AddEvents += PebblesLines;
        On.SLOracleBehaviorHasMark.MoonConversation.AddEvents += MoonLines;
        On.SLOracleBehaviorHasMark.ThirdAndUpGreeting += MoonReturn;
        On.SSOracleBehavior.ThrowOutBehavior.Update += PebblesReturn;
        On.HUD.DialogBox.NewMessage_string_float_float_int += CaptureGreeting;
        On.HUD.DialogBox.Update += GreetingWait;
    }

    private void DetachDialogues()
    {
        IL.Oracle.ctor -= MoonUnderstands;
        On.SSOracleBehavior.SeePlayer -= PebblesSee;
        On.SSOracleBehavior.NewAction -= PebblesAction;
        On.SSOracleBehavior.PebblesConversation.AddEvents -= PebblesLines;
        On.SLOracleBehaviorHasMark.MoonConversation.AddEvents -= MoonLines;
        On.SLOracleBehaviorHasMark.ThirdAndUpGreeting -= MoonReturn;
        On.SSOracleBehavior.ThrowOutBehavior.Update -= PebblesReturn;
        On.HUD.DialogBox.NewMessage_string_float_float_int -= CaptureGreeting;
        On.HUD.DialogBox.Update -= GreetingWait;
    }

    private OracleScript ReadDialogue(OracleBehavior speaker, string key)
    {
        try
        {
            var game = speaker?.oracle?.room?.game;
            if (game == null || !game.IsStorySession || game.StoryCharacter?.value != CharacterId) return null;
            var player = speaker.player;
            if (!IsRadiance(player))
                foreach (var entity in game.Players)
                    if (entity.realizedCreature is Player p && IsRadiance(p) && p.room == speaker.oracle.room)
                    { player = p; break; }
            int Tier() => DivineProgression.TryGetTier(player, out int t) ? t :
                throw new InvalidOperationException("未取得神格");
            double Faith() => IsRadiance(player) ? StateFor(player).Remaining :
                throw new InvalidOperationException("未取得信仰");
            OracleScript Load(string file)
            {
                try { return OracleScript.Read(Path.Combine(dialogueRoot, file + ".txt"), Tier, Faith); }
                catch (Exception error)
                {
                    Logger.LogWarning($"[Dialogue] {file}.txt：{error.Message}；跳过该文件。");
                    return new OracleScript();
                }
            }
            bool infected = false;
            try { infected = OracleInfectionQuery?.Invoke(speaker.oracle) == true; }
            catch (Exception error) { Logger.LogWarning("[Dialogue] Infection query: " + error.Message); }
            DivineProgression.TryGetTier(player, out int current);
            var script = OracleScript.Select(key, current, infected, DialogueHistory(speaker), Load);
            return script.Lines.Count == 0 ? null : script;
        }
        catch (Exception e) { DialogueError(key, e); return null; }
    }

    private void DialogueError(string key, Exception e) =>
        Logger.LogWarning($"[Dialogue] {key}.txt：{e.Message}；保留原文。");

    private void Rewrite(Conversation conversation, OracleBehavior speaker, string key)
    {
        var script = ReadDialogue(speaker, key);
        if (script == null) return;
        try
        {
            conversation.events = script.Merge(conversation.events,
                e => e.GetType() == typeof(Conversation.TextEvent),
                (text, wait) => new Conversation.TextEvent(conversation, wait, text, 20));
            Queued(speaker, script);
        }
        catch (Exception e) { DialogueError(script.Key, e); }
    }

    private void PebblesLines(On.SSOracleBehavior.PebblesConversation.orig_AddEvents orig,
        SSOracleBehavior.PebblesConversation self)
    {
        orig(self);
        if (self.id == Conversation.ID.Pebbles_White)
            Rewrite(self, self.interfaceOwner as SSOracleBehavior, "pebbles/first_meeting");
    }

    private void MoonLines(On.SLOracleBehaviorHasMark.MoonConversation.orig_AddEvents orig,
        SLOracleBehaviorHasMark.MoonConversation self)
    {
        orig(self);
        if (self.id == Conversation.ID.MoonFirstPostMarkConversation)
            Rewrite(self, self.myBehavior, "moon/first_meeting");
        else if (self.id == Conversation.ID.MoonSecondPostMarkConversation)
            Rewrite(self, self.myBehavior, "moon/second_meeting");
    }

    // Return greetings bypass Conversation. Only capture the target box during
    // the exact native greeting call; keep native interrupts and encounter logic.
    private void MoonReturn(On.SLOracleBehaviorHasMark.orig_ThirdAndUpGreeting orig, SLOracleBehaviorHasMark self) =>
        Direct(self, "moon/revisit", () => orig(self));

    // Only the SL constructor's speech choice sees this boolean; no save data is written.
    private void MoonUnderstands(MonoMod.Cil.ILContext il)
    {
        var cursor = new MonoMod.Cil.ILCursor(il);
        if (!cursor.TryGotoNext(MonoMod.Cil.MoveType.After,
            i => i.OpCode == Mono.Cecil.Cil.OpCodes.Ldfld &&
                i.Operand is Mono.Cecil.FieldReference field &&
                field.DeclaringType.FullName == "DeathPersistentSaveData" && field.Name == "theMark"))
        {
            Logger.LogWarning("[Dialogue] Missing Moon speech check");
            return;
        }
        cursor.Emit(Mono.Cecil.Cil.OpCodes.Ldarg_2);
        cursor.EmitDelegate<Func<bool, Room, bool>>((marked, room) => marked || MothStory(room));
    }

    private static bool MothStory(Room room) =>
        room?.game?.IsStorySession == true && room.game.StoryCharacter?.value == CharacterId;
    private static bool MothAtPebbles(SSOracleBehavior o) =>
        o.oracle?.ID == Oracle.OracleID.SS && MothStory(o.oracle.room);
    private static bool IsOracleInfectedSafe(Oracle oracle)
    {
        if (oracle == null || OracleInfectionQuery == null) return false;
        try { return OracleInfectionQuery(oracle); }
        catch { return false; }
    }

    // Distinguish a hostile greeting from a reaction to e.g. a weapon hit.
    private SSOracleBehavior seeingMoth;
    private void PebblesSee(On.SSOracleBehavior.orig_SeePlayer orig, SSOracleBehavior self)
    {
        var previous = seeingMoth;
        seeingMoth = MothAtPebbles(self) ? self : null;
        try
        {
            orig(self);
            if (MothAtPebbles(self) && IsOracleInfectedSafe(self.oracle) &&
                self.action == SSOracleBehavior.Action.ThrowOut_SecondThrowOut)
                self.getToWorking = 1f;
        }
        finally { seeingMoth = previous; }
    }

    private void PebblesAction(On.SSOracleBehavior.orig_NewAction orig,
        SSOracleBehavior self, SSOracleBehavior.Action next)
    {
        if (MothAtPebbles(self))
        {
            if (self.action == SSOracleBehavior.Action.MeetWhite_Shocked &&
                (next == SSOracleBehavior.Action.MeetWhite_Curious || next == SSOracleBehavior.Action.General_GiveMark))
                next = SSOracleBehavior.Action.General_MarkTalk;
            if (IsOracleInfectedSafe(self.oracle))
            {
                if (next == SSOracleBehavior.Action.ThrowOut_KillOnSight)
                    next = seeingMoth == self
                        ? SSOracleBehavior.Action.ThrowOut_SecondThrowOut
                        : SSOracleBehavior.Action.General_Idle;
                else if (next == SSOracleBehavior.Action.ThrowOut_ThrowOut)
                    next = SSOracleBehavior.Action.General_Idle;
            }
            else if (seeingMoth == self && next == SSOracleBehavior.Action.ThrowOut_KillOnSight)
                next = SSOracleBehavior.Action.ThrowOut_SecondThrowOut;
        }
        orig(self, next);
    }

    private void PebblesReturn(On.SSOracleBehavior.ThrowOutBehavior.orig_Update orig,
        SSOracleBehavior.ThrowOutBehavior self)
    {
        var o = self.owner;
        if (MothAtPebbles(o) && IsOracleInfectedSafe(o.oracle))
        {
            o.killFac = 0f;
            self.telekinThrowOut = false;
            o.getToWorking = 1f;
            o.oracle.room?.lockedShortcuts.Clear();
            if (o.action == SSOracleBehavior.Action.ThrowOut_SecondThrowOut)
            {
                bool inRoom = o.player != null && o.player.room == o.oracle.room;
                if (inRoom) o.throwOutCounter = Math.Min(o.throwOutCounter + 1, 600);
                if (inRoom && o.throwOutCounter == 50)
                {
                    int encounters = o.oracle.room.game.GetStorySession.saveState.miscWorldSaveData.SSaiConversationsHad;
                    SpeakInfectedDirect(o, OracleScript.ReturnFile(encounters));
                }
                if (o.playerOutOfRoomCounter > 100 && o.throwOutCounter > 400)
                    o.NewAction(SSOracleBehavior.Action.General_Idle);
            }
            else if (o.action == SSOracleBehavior.Action.ThrowOut_ThrowOut ||
                     o.action == SSOracleBehavior.Action.ThrowOut_KillOnSight)
            {
                o.NewAction(SSOracleBehavior.Action.General_Idle);
            }
            return;
        }

        bool returning = o.action == SSOracleBehavior.Action.ThrowOut_SecondThrowOut;
        if (!MothAtPebbles(o) || (!returning && o.action != SSOracleBehavior.Action.ThrowOut_ThrowOut))
        { orig(self); return; }

        // Native push uses inActionCounter, not throwOutCounter. Keep the native
        // >400 room-exit reset but skip repeated warnings and escalation at 770/1780.
        bool here = o.player != null && o.player.room == o.oracle.room;
        o.throwOutCounter = OracleScript.EvictionClock(o.throwOutCounter, returning, here);
        if (returning && here && o.throwOutCounter == 49)
        {
            int encounters = o.oracle.room.game.GetStorySession.saveState.miscWorldSaveData.SSaiConversationsHad;
            Direct(o, OracleScript.ReturnFile(encounters), () => orig(self));
        }
        else orig(self);
    }

    private void SpeakInfectedDirect(OracleBehavior speaker, string key)
    {
        var script = ReadDialogue(speaker, key);
        if (script == null || script.Lines.Count == 0) return;
        var box = speaker.dialogBox;
        if (box == null) return;
        try
        {
            if (box.ShowingAMessage) box.Interrupt("", 0);
            box.messages.Clear();
            foreach (var line in script.Lines)
            {
                var message = new DialogBox.Message(line.Text, box.defaultXOrientation, box.defaultYPos, 20);
                if (line.Wait > 0) delays.Add(message, new Delay { Frames = line.Wait });
                box.NewMessage(message);
            }
            Queued(speaker, script);
        }
        catch (Exception e) { DialogueError(script.Key, e); }
    }

    private void CaptureGreeting(On.HUD.DialogBox.orig_NewMessage_string_float_float_int orig,
        DialogBox self, string text, float x, float y, int extra)
    {
        if (capturing == self && greeting != null) greeting.Add(new DialogBox.Message(text, x, y, extra));
        else orig(self, text, x, y, extra);
    }

    private void Direct(OracleBehavior speaker, string key, Action native)
    {
        var script = ReadDialogue(speaker, key);
        if (script == null || greeting != null) { native(); return; }
        var box = speaker.dialogBox;
        var messages = new List<DialogBox.Message>();
        capturing = box;
        greeting = messages;
        try { native(); }
        finally { capturing = null; greeting = null; }
        if (messages.Count == 0) return;
        try
        {
            var first = messages[0];
            messages = script.Merge(messages, _ => true, (text, wait) => {
                var message = new DialogBox.Message(text, first.xOrientation, first.yPos, 20);
                if (wait > 0) delays.Add(message, new Delay { Frames = wait });
                return message;
            });
        }
        catch (Exception e) { DialogueError(script.Key, e); script = null; }
        foreach (var message in messages) box.NewMessage(message);
        if (script != null) Queued(speaker, script);
    }

    private void GreetingWait(On.HUD.DialogBox.orig_Update orig, DialogBox self)
    {
        if (self.messages.Count > 0 && delays.TryGetValue(self.messages[0], out var wait) && wait.Frames-- > 0) return;
        orig(self);
    }
}

