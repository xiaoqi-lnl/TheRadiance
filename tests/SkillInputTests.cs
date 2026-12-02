namespace TheRadiance;

internal static class SkillInputTests
{
    internal static (string, Action)[] Cases => new (string, Action)[]
    {
        ("Directional L locks laser and direction", () => { var s=new SkillInputState(); var r=s.Step(true,false,false,1,1,0,0,.025,true,true,true,true,true,.35); Eq(SkillIntent.FaceLaser,r.Intent); Near(.7071068,r.DirectionX); Near(.7071068,r.DirectionY); }),
        ("Direction added during orb hold cannot switch to laser", () => { var s=new SkillInputState(); Eq(SkillIntent.None,s.Step(true,false,false,0,0,0,0,.1,true,true,true,true,true,.35).Intent); Eq(SkillIntent.None,s.Step(true,false,false,1,0,0,0,.1,true,true,true,true,true,.35).Intent); Eq(SkillIntent.Orb,s.Step(true,false,false,0,1,0,0,.15,true,true,true,true,true,.35).Intent); }),
        ("Early orb release cancels without alternate cast", () => { var s=new SkillInputState(); s.Step(true,false,false,0,0,0,0,.1,true,true,true,true,true,.35); Eq(SkillIntent.None,s.Step(false,false,false,0,0,0,0,.025,true,true,true,true,true,.35).Intent); }),
        ("Orb exact hold threshold fires once", () => { var s=new SkillInputState(); s.Step(true,false,false,0,0,0,0,.2,true,true,true,true,true,.35); Eq(SkillIntent.Orb,s.Step(true,false,false,0,0,0,0,.15,true,true,true,true,true,.35).Intent); Eq(SkillIntent.None,s.Step(true,false,false,0,0,0,0,1,true,true,true,true,true,.35).Intent); }),
        ("Vertical I picks the corresponding skill once", () => { var up=new SkillInputState(); Eq(SkillIntent.GroundSpikes,up.Step(false,true,false,0,1,0,0,.025,true,true,true,true,true,.35).Intent); var down=new SkillInputState(); Eq(SkillIntent.SwordRain,down.Step(false,true,false,0,-1,0,0,.025,true,true,true,true,true,.35).Intent); }),
        ("Invalid I does not steal L and adding vertical while held does not trigger", () => { var s=new SkillInputState(); Eq(SkillIntent.None,s.Step(false,true,false,1,0,0,0,.025,true,true,true,true,true,.35).Intent); Eq(SkillIntent.None,s.Step(false,true,false,0,1,0,0,.025,true,true,true,true,true,.35).Intent); }),
        ("I wins same-frame arbitration", () => { var s=new SkillInputState(); Eq(SkillIntent.GroundSpikes,s.Step(true,true,true,0,1,0,0,.025,true,true,true,true,true,.35).Intent); }),
        ("Throw held at skill initiation is suppressed until actual release", () => { var s=new SkillInputState(); True(s.Step(false,false,true,0,0,0,0,.025,true,true,true,true,true,.35).AllowSword); False(s.Step(true,false,true,1,0,0,0,.025,true,true,true,true,true,.35).AllowSword); s.Step(false,false,false,0,0,0,0,.025,true,true,true,true,true,.35); True(s.Step(false,false,true,0,0,0,0,.025,true,true,true,true,true,.35).AllowSword); }),
        ("Frozen interval observes physical orb release and cancels", () => { var s=new SkillInputState(); s.Step(true,false,false,0,0,0,0,.2,true,true,true,true,true,.35); s.Step(false,false,false,0,0,0,0,0,false,true,true,false,false,.35); Eq(SkillIntent.None,s.Step(true,false,false,1,0,0,0,.025,true,true,true,true,true,.35).Intent); }),
        ("Locked laser does not cancel when its key releases", () => { var s=new SkillInputState(); Eq(SkillIntent.FaceLaser,s.Step(true,false,false,1,0,0,0,.025,true,true,true,true,true,.35).Intent); Eq(SkillIntent.None,s.Step(false,false,false,0,0,0,0,.025,true,true,true,true,true,.35).Intent); True(s.Gesture==SkillGesture.None); }),
        ("Per-player gesture state is independent", () => { var a=new SkillInputState(); var b=new SkillInputState(); a.Step(true,false,false,0,0,0,0,.2,true,true,true,true,true,.35); Eq(SkillIntent.None,b.Step(false,false,false,0,0,0,0,.025,true,true,true,true,true,.35).Intent); }),
        ("Actual release is required after invalid control press", () => { var s=new SkillInputState(); s.Step(true,false,false,1,0,0,0,.025,true,true,true,false,false,.35); Eq(SkillIntent.None,s.Step(true,false,false,1,0,0,0,.5,true,true,true,true,true,.35).Intent); }),
        ("Orb release one tick before threshold cancels", () => { var s=new SkillInputState(); s.Step(true,false,false,0,0,0,0,.025,true,true,true,true,true,.35); s.Step(true,false,false,0,0,0,0,.275,true,true,true,true,true,.35); Eq(SkillIntent.None,s.Step(false,false,false,0,0,0,0,.025,true,true,true,true,true,.35).Intent); }),
        ("Orb release exactly at threshold accepts only one shot", () => { var s=new SkillInputState(); s.Step(true,false,false,0,0,0,0,.025,true,true,true,true,true,.35); s.Step(true,false,false,0,0,0,0,.3,true,true,true,true,true,.35); Eq(SkillIntent.Orb,s.Step(false,false,false,0,0,0,0,.025,true,true,true,true,true,.35).Intent); }),
        ("Orb crossing threshold by one tick accepts once", () => { var s=new SkillInputState(); s.Step(true,false,false,0,0,0,0,.025,true,true,true,true,true,.35); Eq(SkillIntent.Orb,s.Step(true,false,false,0,0,0,0,.35,true,true,true,true,true,.35).Intent); Eq(SkillIntent.None,s.Step(true,false,false,0,0,0,0,.025,true,true,true,true,true,.35).Intent); }),
        ("Frozen release and repress cannot queue an orb; fresh release then press is required", () => { var s=new SkillInputState(); s.Step(true,false,false,0,0,0,0,.1,true,true,true,true,true,.35); s.ObserveFrozen(false,false,false); s.ObserveFrozen(true,false,false); Eq(SkillIntent.None,s.Step(true,false,false,1,0,0,0,.025,true,true,true,true,true,.35).Intent); s.Step(false,false,false,0,0,0,0,.025,true,true,true,true,true,.35); Eq(SkillIntent.None,s.Step(true,false,false,0,0,0,0,.025,true,true,true,true,true,.35).Intent); }),
        ("Rejected laser gesture does not retry without release", () => { var s=new SkillInputState(); Eq(SkillIntent.FaceLaser,s.Step(true,false,false,1,0,0,0,.025,true,true,true,true,true,.35).Intent); Eq(SkillIntent.None,s.Step(true,false,false,1,0,0,0,.5,true,true,true,true,true,.35).Intent); }),
        ("Key conflict removed while held does not create delayed intent", () => { var s=new SkillInputState(); Eq(SkillIntent.None,s.Step(true,false,false,1,0,0,0,.025,true,false,true,true,true,.35).Intent); Eq(SkillIntent.None,s.Step(true,false,false,1,0,0,0,.5,true,true,true,true,true,.35).Intent); s.Step(false,false,false,0,0,0,0,.025,true,true,true,true,true,.35); Eq(SkillIntent.FaceLaser,s.Step(true,false,false,1,0,0,0,.025,true,true,true,true,true,.35).Intent); }),
        ("Masked release during stun is not synthesized from processed input", () => { var s=new SkillInputState(); s.Step(true,false,false,1,0,0,0,.025,true,true,true,false,false,.35); Eq(SkillIntent.None,s.Step(true,false,false,1,0,0,0,.5,true,true,true,true,true,.35).Intent); }),
    };
    private static void Eq(SkillIntent e,SkillIntent a) { if(e!=a) throw new Exception($"expected {e}, got {a}"); }
    private static void True(bool v) { if(!v) throw new Exception("expected true"); }
    private static void False(bool v) { if(v) throw new Exception("expected false"); }
    private static void Near(double e,double a) { if(Math.Abs(e-a)>1e-5) throw new Exception($"expected {e}, got {a}"); }
}




