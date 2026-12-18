using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx.Configuration;
using UnityEngine;

namespace TheRadiance;

public sealed partial class Plugin
{
    private ConfigEntry<KeyCode> dreamKey;
    private readonly DreamInput dreamInput = new();
    private Player dreamPlayer;
    private Room dreamRoom;
    private PhysicalObject dreamTarget;
    private string dreamFile;
    private string[] words;
    private int page, remaining, noticeTime;
    private string notice;
    private DreamPoint point;
    private bool dreamFailed;

    public bool DreamBusy() => (dreamKey != null && Input.GetKey(dreamKey.Value)) || words != null || journey != null;
    private void DreamNotice(string text)
    {
        notice = text; noticeTime = 95;
        Logger.LogInfo("[Dream] " + text);
    }
    private void EndDream()
    {
        StopDreamVoice();
        words = null; dreamInput.Cancel(true); dreamTarget = null; dreamFile = null;
        dreamRoom = null; dreamPlayer = null; noticeTime = 0; point = null;
        ClearVeil();
    }
    private static bool Keeper(Room r) => string.Equals(r.abstractRoom.name, "ABY_LANTERN", StringComparison.OrdinalIgnoreCase);
    private static readonly Vector2 KeeperPos = new(926, 170);
    private string DreamPath(string f) => Path.Combine(dialogueRoot, "dreams", f + ".txt");

    private void FindDream(Player p)
    {
        dreamFile = null; dreamTarget = null;
        var pos = p.mainBodyChunk.pos;
        if (Keeper(p.room) && (pos - KeeperPos).sqrMagnitude <= 14400) { dreamFile = "keeper"; return; }
        float best = float.MaxValue;
        var files = new Dictionary<string, bool>();
        foreach (var layer in p.room.physicalObjects)
            foreach (var obj in layer)
            {
                if (obj is Player || obj.slatedForDeletetion || obj.firstChunk == null) continue;
                Vector2 delta = obj.firstChunk.pos - pos;
                if (delta.sqrMagnitude > 14400) continue;
                string file;
                if (obj is Oracle o)
                {
                    string name = o.ID == Oracle.OracleID.SL ? "moon" : o.ID == Oracle.OracleID.SS ? "pebbles" : null;
                    if (name == null) continue;
                    DivineProgression.TryGetTier(p, out int tier);
                    file = name + (OracleInfectionQuery?.Invoke(o) == true ? "_infected" : tier >= 7 ? "_7" : "");
                    if (!File.Exists(DreamPath(file))) file = name;
                }
                else if (obj is Creature c) file = "creatures/" + c.Template.type.value;
                else if (obj.abstractPhysicalObject != null) file = "objects/" + obj.abstractPhysicalObject.type.value;
                else continue;
                if (file.Contains("..") || file.Contains("\\") || file.IndexOf('/') != file.LastIndexOf('/')) continue;
                if (!files.TryGetValue(file, out bool exists)) files[file] = exists = File.Exists(DreamPath(file));
                float score = delta.sqrMagnitude + (delta.x * p.flipDirection < 0 ? 15000 : 0);
                if (!exists || score >= best) continue;
                best = score; dreamFile = file; dreamTarget = obj;
            }
    }
    private Vector2 DreamOrigin => dreamTarget?.firstChunk?.pos ?? KeeperPos;
    private void ReadDream(Player p)
    {
        if (dreamFile == null) { DreamNotice("附近没有可读取的梦语"); return; }
        DivineProgression.TryGetTier(p, out int tier);
        try
        {
            var lines = OracleScript.Read(DreamPath(dreamFile), () => tier, () => StateFor(p).Remaining).Lines;
            if (lines.Count == 0) { DreamNotice("这段梦语还没有文字"); return; }
            words = lines.Select(l => l.Text.Replace("<LINE>", "\n")).ToArray();
            age = 0; page = 0; remaining = Duration(words[0]); noticeTime = 0;
            if (File.Exists(Path.Combine(dialogueRoot, "..", "soundeffects", "theradiance-dreamnail.wav")))
                SkillAudio.Play(SkillSoundEvent.DreamNail, p.room, p.mainBodyChunk.pos);
            PlayDreamVoice(true);
            Logger.LogInfo("[Dream] " + dreamFile);
        }
        catch (Exception ex) when (ex is System.Text.DecoderFallbackException || ex is IOException || ex is FormatException || ex is UnauthorizedAccessException)
        {
            Logger.LogWarning(ex); DreamNotice("无法读取梦语文件");
        }
    }
    private static int Duration(string text) => Math.Max(92, Math.Min(360, 44 + text.Length * 5));
    private void TickDream(Player p, FaithState faith, bool disabled)
    {
        if (dreamFailed || dreamKey == null) return;
        bool down = Input.GetKey(dreamKey.Value);
        Room r = p.room;
        if (r == null || p.dead || p.inShortcut || p.enteringShortCut.HasValue || !p.Consious || p.grabbedBy.Count > 0 ||
            (!Keeper(r) && !r.game.IsStorySession) || r.game.Players.Count != 1)
        {
            if (dreamPlayer == p) EndDream();
            dreamInput.Cancel(down); return;
        }
        if (dreamRoom != r || dreamPlayer != p)
        {
            EndDream(); dreamInput.Cancel(down); dreamRoom = r; dreamPlayer = p;
            if (r.game.IsStorySession) point = DreamPoint.Read(Entries(p));
        }
        if (noticeTime > 0) noticeTime--;
        if(words!=null && dreamTarget!=null && (dreamTarget.slatedForDeletetion || dreamTarget.room!=r || dreamTarget.firstChunk==null))
        { EndDream(); return; }
        if (words != null)
        {
            dreamInput.Cancel(down);
            if (--remaining <= 0)
            {
                if (++page >= words.Length) { StopDreamVoice(); words = null; dreamFile = null; dreamTarget = null; ClearVeil(); }
                else remaining = Duration(words[page]);
            }
            return;
        }
        if (journey != null) return;
        int y = p.input[0].y;
        bool valid = !disabled && !p.input[0].thrw && !p.input[0].jmp;
        if (down && !dreamInput.Locked && dreamInput.Mode == DreamAction.None && y == 0 && valid) FindDream(p);
        if (dreamInput.Mode == DreamAction.Read && dreamFile != null && y == 0)
        {
            if (dreamTarget != null && (dreamTarget.slatedForDeletetion || dreamTarget.room != r || dreamTarget.firstChunk == null)) valid = false;
            else if (((dreamTarget?.firstChunk.pos ?? KeeperPos) - p.mainBodyChunk.pos).sqrMagnitude > 14400) valid = false;
        }
        var old=dreamInput.Mode;
        var action = dreamInput.Step(down, y, valid, dreamVoice && dreamVoice.isPlaying);
        if(old!=dreamInput.Mode)
        {
            if(old==DreamAction.Read) StopDreamVoice();
            if(dreamInput.Mode==DreamAction.Read && dreamFile!=null)
            {
                chargeClip ??= LoadDreamClip("dreamcharge");
                dialogueClip ??= LoadDreamClip("dreamloop");
                PlayDreamVoice(false);
            }
        }
        if (action == DreamAction.Read) ReadDream(p);
        else if (action != DreamAction.None) Gate(p, faith, action);
    }
    private void DreamUpdate(RainWorldGame game)
    {
        if (dreamPlayer == null) return;
        if (dreamPlayer.slatedForDeletetion || dreamPlayer.enteringShortCut.HasValue ||
           !dreamPlayer.Consious || dreamPlayer.grabbedBy.Count != 0) { EndDream(); return; }
        if (dreamPlayer.dead || dreamPlayer.room != dreamRoom || dreamPlayer.inShortcut) { EndDream(); return; }
        if (SwordMath.IsSimulationPaused(game.pauseMenu != null, game.pauseUpdate, game.GamePaused))
        {
            dreamInput.Cancel(Input.GetKey(dreamKey.Value));
            if(words==null) StopDreamVoice();
            else if(dreamVoice && !voicePaused) { dreamVoice.Pause(); voicePaused=true; }
            ReleaseAudio(); return;
        }
        if(voicePaused && dreamVoice){dreamVoice.UnPause();voicePaused=false;}
        DrawVeil(game.cameras[0]);
    }
    private void DreamError(Exception e)
    {
        EndDream(); dreamFailed = true; Logger.LogError("[Dream] " + e);
    }
}

