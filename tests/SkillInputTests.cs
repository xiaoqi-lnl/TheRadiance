namespace TheRadiance;

internal static class SkillInputTests
{
    internal static (string, Action)[] Cases => new (string, Action)[]
    {
        ("Directional L locks laser and direction", () => { var s=new SkillInputState(); var r=s.Step(true,false,false,1,1,0,0,.025,true,true,true,true,true,.35); Eq(SkillIntent.FaceLaser,r.Intent); Near(.7071068,r.DirectionX); Near(.7071068,r.DirectionY); }),
        ("Direction added after grace during orb hold cannot switch to laser", () => { var s=new SkillInputState(); Eq(SkillIntent.None,s.Step(true,false,false,0,0,0,0,.125,true,true,true,true,true,.35).Intent); Eq(SkillIntent.None,s.Step(true,false,false,1,0,0,0,.075,true,true,true,true,true,.35).Intent); Eq(SkillIntent.Orb,s.Step(true,false,false,0,1,0,0,.15,true,true,true,true,true,.35).Intent); }),
        ("Early orb release cancels without alternate cast", () => { var s=new SkillInputState(); s.Step(true,false,false,0,0,0,0,.1,true,true,true,true,true,.35); Eq(SkillIntent.None,s.Step(false,false,false,0,0,0,0,.025,true,true,true,true,true,.35).Intent); }),
        ("Orb exact hold threshold fires once", () => { var s=new SkillInputState(); s.Step(true,false,false,0,0,0,0,.2,true,true,true,true,true,.35); Eq(SkillIntent.Orb,s.Step(true,false,false,0,0,0,0,.15,true,true,true,true,true,.35).Intent); Eq(SkillIntent.None,s.Step(true,false,false,0,0,0,0,1,true,true,true,true,true,.35).Intent); }),
        ("Failed Orb repeat opportunity consumes stream until a fresh L press", () => { var s=new SkillInputState(); Eq(SkillIntent.Orb,s.Step(true,false,false,0,0,0,0,.35,true,true,true,true,true,.35).Intent); Eq(SkillIntent.None,s.Step(true,false,false,0,0,0,0,1.5,true,true,true,true,true,.35,orbRepeatReady:true,orbRepeatAvailable:false).Intent); Eq(SkillIntent.None,s.Step(true,false,false,0,0,0,0,1,true,true,true,true,true,.35,orbRepeatReady:true,orbRepeatAvailable:true).Intent); s.Step(false,false,false,0,0,0,0,.025,true,true,true,true,true,.35); Eq(SkillIntent.None,s.Step(true,false,false,0,0,0,0,.025,true,true,true,true,true,.35).Intent); }),
        ("Fresh I interrupts Orb repeat and held L cannot auto-resume", () => { var s=new SkillInputState(); Eq(SkillIntent.Orb,s.Step(true,false,false,0,0,0,0,.35,true,true,true,true,true,.35).Intent); Eq(SkillIntent.GroundSpikes,s.Step(true,true,false,0,1,0,0,.025,true,true,true,true,true,.35).Intent); Eq(SkillIntent.None,s.Step(true,true,false,0,1,0,0,1.5,true,true,true,true,true,.35,orbRepeatReady:true,orbRepeatAvailable:true).Intent); }),
        ("I pressed during initial Orb charge is consumed until I release and press after Orb launch", () => { var s=new SkillInputState(); Eq(SkillIntent.None,s.Step(true,false,false,0,0,0,0,.125,true,true,true,true,true,.35).Intent); Eq(SkillIntent.None,s.Step(true,true,false,0,1,0,0,.025,true,true,true,true,true,.35).Intent); Eq(SkillIntent.Orb,s.Step(true,true,false,0,1,0,0,.2,true,true,true,true,true,.35).Intent); Eq(SkillIntent.None,s.Step(true,true,false,0,1,0,0,.025,true,true,true,true,true,.35).Intent); s.Step(true,false,false,0,0,0,0,.025,true,true,true,true,true,.35); Eq(SkillIntent.GroundSpikes,s.Step(true,true,false,0,1,0,0,.025,true,true,true,true,true,.35).Intent); }),
        ("Laser stays a one-shot even when Orb repeat is ready", () => { var s=new SkillInputState(); Eq(SkillIntent.FaceLaser,s.Step(true,false,false,1,0,0,0,.025,true,true,true,true,true,.35).Intent); Eq(SkillIntent.None,s.Step(true,false,false,1,0,0,0,2,true,true,true,true,true,.35,orbRepeatReady:true,orbRepeatAvailable:true).Intent); }),
        ("Frozen release and repress after Orb launch does not queue repeat", () => { var s=new SkillInputState(); Eq(SkillIntent.Orb,s.Step(true,false,false,0,0,0,0,.35,true,true,true,true,true,.35).Intent); s.ObserveFrozen(false,false,false); s.ObserveFrozen(true,false,false); Eq(SkillIntent.None,s.Step(true,false,false,0,0,0,0,2,true,true,true,true,true,.35,orbRepeatReady:true,orbRepeatAvailable:true).Intent); }),        ("Vertical I picks the corresponding skill once", () => { var up=new SkillInputState(); Eq(SkillIntent.GroundSpikes,up.Step(false,true,false,0,1,0,0,.025,true,true,true,true,true,.35).Intent); var down=new SkillInputState(); Eq(SkillIntent.SwordRain,down.Step(false,true,false,0,-1,0,0,.025,true,true,true,true,true,.35).Intent); }),
        ("I stream repeats only at an explicit ready opportunity and remains owned through casts", () => { var s=new SkillInputState(); Eq(SkillIntent.GroundSpikes,s.Step(false,true,false,0,1,0,0,.025,true,true,true,true,true,.35).Intent); True(s.IStreamActive); s.SetCasting(true); s.PrepareIRepeat(true,true); var during=s.Step(false,true,false,0,1,0,0,.025,true,true,true,true,true,.35); Eq(SkillIntent.None,during.Intent); False(during.AllowSword); True(s.IStreamActive); s.SetCasting(false); s.PrepareIRepeat(false,true); Eq(SkillIntent.None,s.Step(false,true,false,0,1,0,0,.025,true,true,true,true,true,.35).Intent); s.PrepareIRepeat(true,true); Eq(SkillIntent.GroundSpikes,s.Step(false,true,false,0,1,0,0,.025,true,true,true,true,true,.35).Intent); }),
        ("Changing or releasing I direction consumes the stream until a fresh I press", () => { var up=new SkillInputState(); Eq(SkillIntent.GroundSpikes,up.Step(false,true,false,0,1,0,0,.025,true,true,true,true,true,.35).Intent); up.PrepareIRepeat(true,true); Eq(SkillIntent.None,up.Step(false,true,false,0,0,0,0,.025,true,true,true,true,true,.35).Intent); False(up.IStreamActive); up.PrepareIRepeat(true,true); Eq(SkillIntent.None,up.Step(false,true,false,0,1,0,0,.025,true,true,true,true,true,.35).Intent); up.Step(false,false,false,0,0,0,0,.025,true,true,true,true,true,.35); Eq(SkillIntent.GroundSpikes,up.Step(false,true,false,0,1,0,0,.025,true,true,true,true,true,.35).Intent); var down=new SkillInputState(); Eq(SkillIntent.SwordRain,down.Step(false,true,false,0,-1,0,0,.025,true,true,true,true,true,.35).Intent); down.PrepareIRepeat(true,true); Eq(SkillIntent.None,down.Step(false,true,false,0,1,0,0,.025,true,true,true,true,true,.35).Intent); False(down.IStreamActive); }),
        ("I repeat denial and lost key availability consume the stream until a fresh press", () => { var s=new SkillInputState(); Eq(SkillIntent.SwordRain,s.Step(false,true,false,0,-1,0,0,.025,true,true,true,true,true,.35).Intent); s.PrepareIRepeat(true,false); Eq(SkillIntent.None,s.Step(false,true,false,0,-1,0,0,.025,true,true,true,true,true,.35).Intent); False(s.IStreamActive); s.PrepareIRepeat(true,true); Eq(SkillIntent.None,s.Step(false,true,false,0,-1,0,0,.025,true,true,true,true,true,.35).Intent); s.Step(false,false,false,0,0,0,0,.025,true,true,true,true,true,.35); Eq(SkillIntent.SwordRain,s.Step(false,true,false,0,-1,0,0,.025,true,true,true,true,true,.35).Intent); s.Step(false,true,false,0,-1,0,0,.025,true,true,false,true,true,.35); False(s.IStreamActive); }),
        ("Throw pressed on a later frozen I-stream tick stays locked until a real release", () => { var s=new SkillInputState(); Eq(SkillIntent.GroundSpikes,s.Step(false,true,false,0,1,0,0,.025,true,true,true,true,true,.35).Intent); s.SetCasting(true); s.Step(false,true,false,0,1,0,0,.025,true,true,true,true,true,.35); s.SetCasting(false); s.ObserveFrozen(false,true,false,false); False(s.ThrowSuppressed); False(s.IStreamActive); s.ObserveFrozen(false,true,true,false); True(s.ThrowSuppressed); False(s.Step(false,true,true,0,1,0,0,.025,true,true,true,true,true,.35).AllowSword); s.ObserveFrozen(false,true,false,true); False(s.ThrowSuppressed); s.ObserveFrozen(false,true,true,false); True(s.ThrowSuppressed); False(s.Step(false,true,true,0,1,0,0,.025,true,true,true,true,true,.35).AllowSword); s.ObserveFrozen(false,false,true,false); True(s.ThrowSuppressed); s.ObserveFrozen(false,false,false,true); False(s.ThrowSuppressed); True(s.Step(false,false,true,0,0,0,0,.025,true,true,true,true,true,.35).AllowSword); }),
        ("Releasing I context does not contaminate an ordinary Throw", () => { var s=new SkillInputState(); Eq(SkillIntent.GroundSpikes,s.Step(false,true,false,0,1,0,0,.025,true,true,true,true,true,.35).Intent); s.SetCasting(true); s.Step(false,true,false,0,1,0,0,.025,true,true,true,true,true,.35); s.SetCasting(false); s.ObserveFrozen(false,true,false,false); s.ObserveFrozen(false,false,false,true); False(s.ThrowSuppressed); s.ObserveFrozen(false,false,true,false); False(s.ThrowSuppressed); True(s.Step(false,false,true,0,0,0,0,.025,true,true,true,true,true,.35).AllowSword); }),
        ("Paused I release cancels the stream and an immediately fresh active press restarts", () => { var s=new SkillInputState(); Eq(SkillIntent.GroundSpikes,s.Step(false,true,false,0,1,0,0,.025,true,true,true,true,true,.35).Intent); s.ObserveFrozen(false,false,false); False(s.IStreamActive); Eq(SkillIntent.GroundSpikes,s.Step(false,true,false,0,1,0,0,.025,true,true,true,true,true,.35).Intent); var p=new SkillInputState(); Eq(SkillIntent.GroundSpikes,p.Step(false,true,false,0,1,0,0,.025,true,true,true,true,true,.35).Intent); p.ObserveFrozen(false,true,false); p.PrepareIRepeat(true,true); Eq(SkillIntent.None,p.Step(false,true,false,0,1,0,0,.025,true,true,true,true,true,.35).Intent); False(p.IStreamActive); var fresh=new SkillInputState(); fresh.ObserveFrozen(false,true,false); fresh.ObserveFrozen(false,false,false); Eq(SkillIntent.GroundSpikes,fresh.Step(false,true,false,0,1,0,0,.025,true,true,true,true,true,.35).Intent); }),
        ("Invalid I does not steal L and adding vertical while held does not trigger", () => { var s=new SkillInputState(); Eq(SkillIntent.None,s.Step(false,true,false,1,0,0,0,.025,true,true,true,true,true,.35).Intent); Eq(SkillIntent.None,s.Step(false,true,false,0,1,0,0,.025,true,true,true,true,true,.35).Intent); }),
        ("I wins same-frame arbitration", () => { var s=new SkillInputState(); Eq(SkillIntent.GroundSpikes,s.Step(true,true,true,0,1,0,0,.025,true,true,true,true,true,.35).Intent); }),
        ("Throw held at skill initiation is suppressed until actual release", () => { var s=new SkillInputState(); True(s.Step(false,false,true,0,0,0,0,.025,true,true,true,true,true,.35).AllowSword); False(s.Step(true,false,true,1,0,0,0,.025,true,true,true,true,true,.35).AllowSword); s.Step(false,false,false,0,0,0,0,.025,true,true,true,true,true,.35); True(s.Step(false,false,true,0,0,0,0,.025,true,true,true,true,true,.35).AllowSword); }),
        ("Frozen physical release cancels Orb and permits a fresh directional press after resume", () => { var s=new SkillInputState(); s.Step(true,false,false,0,0,0,0,.2,true,true,true,true,true,.35); s.Step(false,false,false,0,0,0,0,0,false,true,true,false,false,.35); Eq(SkillIntent.FaceLaser,s.Step(true,false,false,1,0,0,0,.025,true,true,true,true,true,.35).Intent); }),
        ("Locked laser does not cancel when its key releases", () => { var s=new SkillInputState(); Eq(SkillIntent.FaceLaser,s.Step(true,false,false,1,0,0,0,.025,true,true,true,true,true,.35).Intent); Eq(SkillIntent.None,s.Step(false,false,false,0,0,0,0,.025,true,true,true,true,true,.35).Intent); True(s.Gesture==SkillGesture.None); }),
        ("Per-player gesture state is independent", () => { var a=new SkillInputState(); var b=new SkillInputState(); a.Step(true,false,false,0,0,0,0,.2,true,true,true,true,true,.35); Eq(SkillIntent.None,b.Step(false,false,false,0,0,0,0,.025,true,true,true,true,true,.35).Intent); }),
        ("Actual release is required after invalid control press", () => { var s=new SkillInputState(); s.Step(true,false,false,1,0,0,0,.025,true,true,true,false,false,.35); Eq(SkillIntent.None,s.Step(true,false,false,1,0,0,0,.5,true,true,true,true,true,.35).Intent); }),
        ("Orb release one tick before threshold cancels", () => { var s=new SkillInputState(); s.Step(true,false,false,0,0,0,0,.025,true,true,true,true,true,.35); s.Step(true,false,false,0,0,0,0,.275,true,true,true,true,true,.35); Eq(SkillIntent.None,s.Step(false,false,false,0,0,0,0,.025,true,true,true,true,true,.35).Intent); }),
        ("Orb release exactly at threshold accepts only one shot", () => { var s=new SkillInputState(); s.Step(true,false,false,0,0,0,0,.025,true,true,true,true,true,.35); s.Step(true,false,false,0,0,0,0,.3,true,true,true,true,true,.35); Eq(SkillIntent.Orb,s.Step(false,false,false,0,0,0,0,.025,true,true,true,true,true,.35).Intent); }),
        ("Held directionless L repeats Orb after its cooldown", () => { var s=new SkillInputState(); Eq(SkillIntent.Orb,s.Step(true,false,false,0,0,0,0,.35,true,true,true,true,true,.35).Intent); Eq(SkillIntent.None,s.Step(true,false,false,0,0,0,0,1.475,true,true,true,true,true,.35).Intent); Eq(SkillIntent.Orb,s.Step(true,false,false,0,0,0,0,.025,true,true,true,true,true,.35,orbRepeatReady:true,orbRepeatAvailable:true).Intent); }),
        ("Orb crossing threshold by one tick accepts once", () => { var s=new SkillInputState(); s.Step(true,false,false,0,0,0,0,.025,true,true,true,true,true,.35); Eq(SkillIntent.Orb,s.Step(true,false,false,0,0,0,0,.35,true,true,true,true,true,.35).Intent); Eq(SkillIntent.None,s.Step(true,false,false,0,0,0,0,.025,true,true,true,true,true,.35).Intent); }),
        ("Throw pressed during orb charge stays suppressed after cancel until physical release", () => { var s=new SkillInputState(); s.Step(true,false,false,0,0,0,0,.1,true,true,true,true,true,.35); False(s.Step(true,false,true,0,0,0,0,.1,true,true,true,true,true,.35).AllowSword); Eq(SkillIntent.None,s.Step(false,false,true,0,0,0,0,.025,true,true,true,true,true,.35).Intent); False(s.Step(false,false,true,0,0,0,0,.025,true,true,true,true,true,.35).AllowSword); s.Step(false,false,false,0,0,0,0,.025,true,true,true,true,true,.35); True(s.Step(false,false,true,0,0,0,0,.025,true,true,true,true,true,.35).AllowSword); }),
        ("Throw pressed during orb charge stays suppressed after launch until physical release", () => { var s=new SkillInputState(); s.Step(true,false,false,0,0,0,0,.1,true,true,true,true,true,.35); s.Step(true,false,true,0,0,0,0,.1,true,true,true,true,true,.35); Eq(SkillIntent.Orb,s.Step(true,false,true,0,0,0,0,.15,true,true,true,true,true,.35).Intent); False(s.Step(false,false,true,0,0,0,0,.025,true,true,true,true,true,.35).AllowSword); s.Step(false,false,false,0,0,0,0,.025,true,true,true,true,true,.35); True(s.Step(false,false,true,0,0,0,0,.025,true,true,true,true,true,.35).AllowSword); }),
        ("Finished laser allows a fresh I gesture while L remains held", () => { var s=new SkillInputState(); Eq(SkillIntent.FaceLaser,s.Step(true,false,false,1,0,0,0,.025,true,true,true,true,true,.35).Intent); s.SetCasting(true); s.Step(true,false,false,1,0,0,0,.1,true,true,true,true,true,.35); s.SetCasting(false); Eq(SkillIntent.GroundSpikes,s.Step(true,true,false,1,1,0,0,.025,true,true,true,true,true,.35).Intent); }),
        ("Finished I gesture allows a fresh L gesture while I remains held", () => { var s=new SkillInputState(); Eq(SkillIntent.GroundSpikes,s.Step(false,true,false,0,1,0,0,.025,true,true,true,true,true,.35).Intent); s.SetCasting(true); s.Step(false,true,false,0,1,0,0,.1,true,true,true,true,true,.35); s.SetCasting(false); Eq(SkillIntent.FaceLaser,s.Step(true,true,false,1,1,0,0,.025,true,true,true,true,true,.35).Intent); }),
        ("Unavailable intent consumes initial press and cannot auto-start when funds recover", () => { var s=new SkillInputState(); Eq(SkillIntent.None,s.Step(true,false,false,1,0,0,0,.025,true,true,true,true,true,.35,true,false,true,true,true).Intent); Eq(SkillIntent.None,s.Step(true,false,false,1,0,0,0,.5,true,true,true,true,true,.35,true,true,true,true,true).Intent); s.Step(false,false,false,0,0,0,0,.025,true,true,true,true,true,.35); Eq(SkillIntent.FaceLaser,s.Step(true,false,false,1,0,0,0,.025,true,true,true,true,true,.35).Intent); }),
        ("Fresh I press works after instant Orb launch while L remains held", () => { var s=new SkillInputState(); Eq(SkillIntent.Orb,s.Step(true,false,false,0,0,0,0,.35,true,true,true,true,true,.35).Intent); Eq(SkillIntent.GroundSpikes,s.Step(true,true,false,0,1,0,0,.025,true,true,true,true,true,.35).Intent); }),
        ("Fresh I press works on the tick L releases after instant Orb launch", () => { var s=new SkillInputState(); Eq(SkillIntent.Orb,s.Step(true,false,false,0,0,0,0,.35,true,true,true,true,true,.35).Intent); Eq(SkillIntent.GroundSpikes,s.Step(false,true,false,0,1,0,0,.025,true,true,true,true,true,.35).Intent); }),
        ("Fresh I press works after rejected L while L remains held", () => { var s=new SkillInputState(); Eq(SkillIntent.None,s.Step(true,false,false,1,0,0,0,.025,true,true,true,true,true,.35,true,false).Intent); Eq(SkillIntent.GroundSpikes,s.Step(true,true,false,1,1,0,0,.025,true,true,true,true,true,.35,true,true,true,true,true).Intent); }),
        ("Fresh I press works on the tick rejected L releases", () => { var s=new SkillInputState(); Eq(SkillIntent.None,s.Step(true,false,false,1,0,0,0,.025,true,true,true,true,true,.35,true,false).Intent); Eq(SkillIntent.GroundSpikes,s.Step(false,true,false,0,1,0,0,.025,true,true,true,true,true,.35,true,true,true,true,true).Intent); }),
        ("Fresh L press works on the tick rejected I releases", () => { var s=new SkillInputState(); Eq(SkillIntent.None,s.Step(false,true,false,0,1,0,0,.025,true,true,true,true,true,.35,true,true,true,false).Intent); Eq(SkillIntent.FaceLaser,s.Step(true,false,false,1,0,0,0,.025,true,true,true,true,true,.35,true,true,true,true,true).Intent); }),
        ("Fresh L press works while rejected I remains held", () => { var s=new SkillInputState(); Eq(SkillIntent.None,s.Step(false,true,false,0,1,0,0,.025,true,true,true,true,true,.35,true,true,true,false).Intent); Eq(SkillIntent.FaceLaser,s.Step(true,true,false,1,1,0,0,.025,true,true,true,true,true,.35,true,true,true,true,true).Intent); }),
        ("Fresh I starts when the old L releases after a completed telegraph", () => { var s=new SkillInputState(); Eq(SkillIntent.FaceLaser,s.Step(true,false,false,1,0,0,0,.025,true,true,true,true,true,.35).Intent); s.SetCasting(true); s.Step(true,false,false,1,0,0,0,.025,true,true,true,true,true,.35); s.SetCasting(false); Eq(SkillIntent.GroundSpikes,s.Step(false,true,false,0,1,0,0,.025,true,true,true,true,true,.35).Intent); }),
        ("Fresh L starts when the old I releases after a completed telegraph", () => { var s=new SkillInputState(); Eq(SkillIntent.GroundSpikes,s.Step(false,true,false,0,1,0,0,.025,true,true,true,true,true,.35).Intent); s.SetCasting(true); s.Step(false,true,false,0,1,0,0,.025,true,true,true,true,true,.35); s.SetCasting(false); Eq(SkillIntent.FaceLaser,s.Step(true,false,false,1,0,0,0,.025,true,true,true,true,true,.35).Intent); }),
        ("Fresh L starts after an immediate I effect while I remains held", () => { var s=new SkillInputState(); Eq(SkillIntent.GroundSpikes,s.Step(false,true,false,0,1,0,0,.025,true,true,true,true,true,.35).Intent); Eq(SkillIntent.FaceLaser,s.Step(true,true,false,1,1,0,0,.025,true,true,true,true,true,.35).Intent); }),
        ("Throw pressed while paused during Orb charge remains suppressed after L cancellation", () => { var s=new SkillInputState(); s.Step(true,false,false,0,0,0,0,.1,true,true,true,true,true,.35); s.ObserveFrozen(true,false,true,false); True(s.ThrowSuppressed); s.ObserveFrozen(false,false,true,false); False(s.Step(false,false,true,0,0,0,0,.025,true,true,true,true,true,.35,false).AllowSword); s.ObserveFrozen(false,false,false,true); True(s.Step(false,false,true,0,0,0,0,.025,true,true,true,true,true,.35).AllowSword); }),
        ("Frozen release and repress cannot queue an orb; fresh release then press is required", () => { var s=new SkillInputState(); s.Step(true,false,false,0,0,0,0,.1,true,true,true,true,true,.35); s.ObserveFrozen(false,false,false); s.ObserveFrozen(true,false,false); Eq(SkillIntent.None,s.Step(true,false,false,1,0,0,0,.025,true,true,true,true,true,.35).Intent); s.Step(false,false,false,0,0,0,0,.025,true,true,true,true,true,.35); Eq(SkillIntent.None,s.Step(true,false,false,0,0,0,0,.025,true,true,true,true,true,.35).Intent); }),
        ("Rejected laser gesture does not retry without release", () => { var s=new SkillInputState(); Eq(SkillIntent.FaceLaser,s.Step(true,false,false,1,0,0,0,.025,true,true,true,true,true,.35).Intent); Eq(SkillIntent.None,s.Step(true,false,false,1,0,0,0,.5,true,true,true,true,true,.35).Intent); }),
        ("Key conflict removed while held does not create delayed intent", () => { var s=new SkillInputState(); Eq(SkillIntent.None,s.Step(true,false,false,1,0,0,0,.025,true,false,true,true,true,.35).Intent); Eq(SkillIntent.None,s.Step(true,false,false,1,0,0,0,.5,true,true,true,true,true,.35).Intent); s.Step(false,false,false,0,0,0,0,.025,true,true,true,true,true,.35); Eq(SkillIntent.FaceLaser,s.Step(true,false,false,1,0,0,0,.025,true,true,true,true,true,.35).Intent); }),
        ("Masked release during stun is not synthesized from processed input", () => { var s=new SkillInputState(); s.Step(true,false,false,1,0,0,0,.025,true,true,true,false,false,.35); Eq(SkillIntent.None,s.Step(true,false,false,1,0,0,0,.5,true,true,true,true,true,.35).Intent); }),
        ("Inactive remapped controls cannot synthesize the throw release needed after a spell", () => { var s=new SkillInputState(); s.Step(false,false,true,0,0,0,0,.025,true,true,true,true,true,.35); s.Step(true,false,true,1,0,0,0,.025,true,true,true,true,true,.35); False(s.Step(false,false,false,0,0,0,0,.025,false,true,true,false,false,.35,false).AllowSword); False(s.Step(false,false,true,0,0,0,0,.025,true,true,true,true,true,.35,false).AllowSword); s.Step(false,false,false,0,0,0,0,.025,true,true,true,true,true,.35,true); True(s.Step(false,false,true,0,0,0,0,.025,true,true,true,true,true,.35,true).AllowSword); }),
    };
    internal static (string, Action)[] GraceCases => new (string, Action)[]
    {
        ("L grace: direction-first starts immediately and locks eight-way direction", () => {
            var s=new SkillInputState(); var r=GraceStep(s,x:1,y:1);
            Eq(SkillIntent.FaceLaser,r.Intent); Near(.7071068,r.DirectionX); Near(.7071068,r.DirectionY);
            r=GraceStep(s,x:-1); Eq(SkillIntent.None,r.Intent); Near(.7071068,r.DirectionX); Near(.7071068,r.DirectionY);
        }),
        ("L grace: L-first direction inside window starts one Laser", () => {
            var s=new SkillInputState(); Eq(SkillIntent.None,GraceStep(s).Intent);
            Eq(SkillIntent.FaceLaser,GraceStep(s,x:1).Intent); Eq(SkillIntent.None,GraceStep(s,x:-1,dt:.4).Intent);
        }),
        ("L grace: direction at exactly point one seconds is inclusive at 40Hz", () => {
            var s=new SkillInputState(); for(int i=0;i<4;i++) Eq(SkillIntent.None,GraceStep(s).Intent);
            Eq(SkillIntent.FaceLaser,GraceStep(s,y:-1).Intent);
        }),
        ("L grace: direction one tick after window stays Orb with original point 35 total", () => {
            var s=new SkillInputState(); for(int i=0;i<5;i++) Eq(SkillIntent.None,GraceStep(s).Intent);
            for(int i=0;i<8;i++) Eq(SkillIntent.None,GraceStep(s,x:1).Intent);
            Eq(SkillIntent.Orb,GraceStep(s,x:1).Intent);
            Eq(SkillIntent.None,GraceStep(s,x:1).Intent);
            Eq(SkillIntent.Orb,GraceStep(s,x:1,repeat:true).Intent);
        }),
        ("L grace: short release cancels and direction cannot cast later", () => {
            var s=new SkillInputState(); GraceStep(s); Eq(SkillIntent.None,GraceStep(s,l:false,x:1).Intent);
            Eq(SkillIntent.None,GraceStep(s,l:false,x:1,dt:1).Intent);
            Eq(SkillIntent.FaceLaser,GraceStep(s,x:1).Intent);
        }),
        ("L grace: selected Laser denial cannot fall back or queue after recovery", () => {
            var s=new SkillInputState(); GraceStep(s);
            Eq(SkillIntent.None,GraceStep(s,x:1,laser:false).Intent);
            Eq(SkillIntent.None,GraceStep(s,x:1,dt:2).Intent); Eq(SkillIntent.None,GraceStep(s,dt:2).Intent);
            GraceStep(s,l:false); Eq(SkillIntent.FaceLaser,GraceStep(s,x:1).Intent);
        }),
        ("L grace: Orb-specific cooldown does not reject an available late Laser", () => {
            var s=new SkillInputState(); GraceStep(s,orb:false);
            Eq(SkillIntent.FaceLaser,GraceStep(s,x:1,orb:false).Intent);
        }),
        ("L grace: Laser-specific rejection still permits an original Orb", () => {
            var s=new SkillInputState(); for(int i=0;i<13;i++) Eq(SkillIntent.None,GraceStep(s,laser:false).Intent);
            Eq(SkillIntent.Orb,GraceStep(s,laser:false).Intent);
        }),
        ("L grace: rejected initial variants do not buffer cooldown or learning recovery", () => {
            var s=new SkillInputState(); GraceStep(s,laser:false,orb:false);
            Eq(SkillIntent.None,GraceStep(s,x:1,dt:1).Intent);
            var orb=new SkillInputState(); GraceStep(orb,orb:false);
            for(int i=0;i<15;i++) Eq(SkillIntent.None,GraceStep(orb).Intent);
        }),
        ("L grace: I priority and initial L exclusivity remain", () => {
            var simultaneous=new SkillInputState(); Eq(SkillIntent.GroundSpikes,GraceStep(simultaneous,i:true,y:1).Intent);
            var pending=new SkillInputState(); GraceStep(pending); Eq(SkillIntent.None,GraceStep(pending,i:true).Intent);
            Eq(SkillIntent.FaceLaser,GraceStep(pending,i:true,x:1).Intent);
            var orb=new SkillInputState(); for(int n=0;n<5;n++)GraceStep(orb);
            Eq(SkillIntent.None,GraceStep(orb,i:true,y:1).Intent);
        }),
        ("L grace: pending gesture suppresses Throw until physical release", () => {
            var s=new SkillInputState(); False(GraceStep(s,thrw:true).AllowSword);
            False(GraceStep(s,l:false,thrw:true).AllowSword); False(GraceStep(s,l:false,thrw:true).AllowSword);
            GraceStep(s,l:false); True(GraceStep(s,l:false,thrw:true).AllowSword);
        }),
        ("L grace: frozen time does not expire window and actual frozen release cancels", () => {
            var s=new SkillInputState(); GraceStep(s); s.ObserveFrozen(true,false,false);
            Eq(SkillIntent.FaceLaser,GraceStep(s,x:1).Intent);
            var released=new SkillInputState(); GraceStep(released); released.ObserveFrozen(false,false,false); released.ObserveFrozen(true,false,false);
            Eq(SkillIntent.None,GraceStep(released,x:1).Intent);
        }),
        ("L grace: lost action eligibility or key conflict consumes pending selection", () => {
            var s=new SkillInputState(); GraceStep(s); Eq(SkillIntent.None,GraceStep(s,x:1,canAct:false).Intent);
            Eq(SkillIntent.None,GraceStep(s,x:1).Intent);
            var conflict=new SkillInputState(); GraceStep(conflict); Eq(SkillIntent.None,GraceStep(conflict,x:1,lAvailable:false).Intent);
            Eq(SkillIntent.None,GraceStep(conflict,x:1).Intent);
        }),
        ("L grace: busy cast consumes pending choice rather than queuing Laser", () => {
            var s=new SkillInputState(); GraceStep(s); s.SetCasting(true);
            Eq(SkillIntent.None,GraceStep(s,x:1).Intent); s.SetCasting(false);
            Eq(SkillIntent.None,GraceStep(s,x:1).Intent);
        }),
        ("L grace: cancellation cannot leave pending direction queued", () => {
            var s=new SkillInputState(); GraceStep(s); s.Cancel(); Eq(SkillIntent.None,GraceStep(s,x:1).Intent);
        }),
    };
    private static SkillInputResult GraceStep(SkillInputState s,bool l=true,bool i=false,bool thrw=false,float x=0,float y=0,
        double dt=.025,bool laser=true,bool orb=true,bool canAct=true,bool lAvailable=true,bool repeat=false)
        => s.Step(l,i,thrw,x,y,0,0,dt,true,lAvailable,true,canAct,true,.35,
            laserAvailable:laser,orbAvailable:orb,orbRepeatReady:repeat);
    private static void Eq(SkillIntent e,SkillIntent a) { if(e!=a) throw new Exception($"expected {e}, got {a}"); }
    private static void True(bool v) { if(!v) throw new Exception("expected true"); }
    private static void False(bool v) { if(v) throw new Exception("expected false"); }
    private static void Near(double e,double a) { if(Math.Abs(e-a)>1e-5) throw new Exception($"expected {e}, got {a}"); }
}
