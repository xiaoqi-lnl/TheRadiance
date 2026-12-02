using TheRadiance;

var cases = new (string, Action)[] {
    ("One simulated second drains 0.4 faith", () => { var s = new FaithState(100, 0.4); for (int i=0;i<40;i++) s.Tick(0.025, true); Near(99.6, s.Remaining); }),
    ("Inactive time does not drain", () => { var s = new FaithState(100, 0.2); False(s.Tick(300, false)); Near(100, s.Remaining); }),
    ("Zero faith requests death immediately", () => { var s = new FaithState(0, 0.2); True(s.Tick(0.025, true)); }),
    ("Crossing zero clamps and requests death", () => { var s = new FaithState(0.1, 0.2); True(s.Tick(1, true)); Near(0, s.Remaining); }),
    ("Death is requested only once", () => { var s = new FaithState(0.1, 0.2); True(s.Tick(1, true)); False(s.Tick(1, true)); }),
    ("Paused zero faith does not request death yet", () => { var s = new FaithState(0, 0.2); False(s.Tick(1, false)); True(s.Tick(0.025, true)); }),
    ("100 faith at 0.4 per second depletes at 250 seconds", () => { var s = new FaithState(100, 0.4); False(s.Tick(249, true)); Near(0.4, s.Remaining); True(s.Tick(1, true)); }),
    ("Food mirrors whole and quarter pips", () => { var s = new FaithState(67.5, 0.2); Equal(6, s.WholeFood); Equal(3, s.QuarterFood); }),
    ("Exactly 60 faith qualifies for sleep", () => True(new FaithState(60, 0.2).CanHibernate)),
    ("Below 60 faith does not qualify for sleep", () => { var s = new FaithState(59.99, 0.2); False(s.CanHibernate); Equal(5, s.WholeFood); Equal(3, s.QuarterFood); }),
    ("Players have separate resource state", () => { var a = new FaithState(100, 0.2); var b = new FaithState(100, 0.2); a.Tick(10, true); Near(98, a.Remaining); Near(100, b.Remaining); }),
    ("Refusing low-faith sleep restores player controls", () => { var s = new FaithState(50, 0.2); int sleep=-24, force=261; float curl=1; True(s.RefuseSleep(ref sleep, ref force, ref curl)); Equal(0, sleep); Equal(0, force); Near(0, curl); }),
    ("Sufficient-faith sleep leaves vanilla state intact", () => { var s = new FaithState(60, 0.2); int sleep=-24, force=261; float curl=1; False(s.RefuseSleep(ref sleep, ref force, ref curl)); Equal(-24, sleep); Equal(261, force); Near(1, curl); }),
    ("Meditation adds recovery while natural decay continues", () => { var s = new FaithState(50, 0.4); False(s.Tick(1, true, true, 4)); Near(53.6, s.Remaining); True(s.IsMeditating); }),
    ("Meditation caps faith at 100", () => { var s = new FaithState(99, 0.4); False(s.Tick(10, true, true, 4)); Near(100, s.Remaining); }),
    ("Releasing meditation resumes passive loss immediately", () => { var s = new FaithState(50, 0.4); s.Tick(1, true, true, 4); s.Tick(1, true, false, 4); Near(53.2, s.Remaining); False(s.IsMeditating); }),
    ("Inactive meditation neither drains nor recovers", () => { var s = new FaithState(50, 0.4); s.Tick(10, false, true, 4); Near(50, s.Remaining); False(s.IsMeditating); }),
    ("Zero faith cannot be saved by starting meditation", () => { var s = new FaithState(0, 0.4); True(s.Tick(1, true, true, 4)); Near(0, s.Remaining); False(s.IsMeditating); }),
    ("Meditation cannot revive a depleted state", () => { var s = new FaithState(0.1, 0.4); True(s.Tick(1, true)); False(s.Tick(10, true, true, 4)); Near(0, s.Remaining); False(s.IsMeditating); }),
    ("Meditation can restore the hibernation threshold", () => { var s = new FaithState(58, 0.4); False(s.CanHibernate); s.Tick(1, true, true, 4); True(s.CanHibernate); Equal(6, s.WholeFood); }),
    ("Forty simulation ticks recover exactly 3.6 net faith", () => { var s = new FaithState(50, 0.4); for(int i=0;i<40;i++) s.Tick(0.025, true, true, 4); Near(53.6, s.Remaining); }),
    ("Default meditation restores exactly 2 net faith per second", () => { var s = new FaithState(50, 0.4); s.Tick(1, true, true, FaithState.DefaultMeditationRecovery); Near(52, s.Remaining); }),
    ("Default meditation takes 25 seconds to restore 50 faith", () => { var s = new FaithState(50, 0.4); s.Tick(24, true, true, FaithState.DefaultMeditationRecovery); Near(98, s.Remaining); s.Tick(1, true, true, FaithState.DefaultMeditationRecovery); Near(100, s.Remaining); }),
    ("Normal jump scales vertical launch and held boost", () => { float a=4,b=3,c=8; JumpTuning.Apply(true,1.2f,ref a,ref b,ref c); NearFloat(4.8,a); NearFloat(3.6,b); NearFloat(9.6,c); }),
    ("Jump multiplier one preserves vanilla values", () => { float a=4,b=3,c=8; JumpTuning.Apply(true,1,ref a,ref b,ref c); NearFloat(4,a); NearFloat(3,b); NearFloat(8,c); }),
    ("Special jump does not get normal jump enhancement", () => { float a=9,b=7,c=5; JumpTuning.Apply(false,1.2f,ref a,ref b,ref c); NearFloat(9,a); NearFloat(7,b); NearFloat(5,c); }),
    ("Failed or downward jump is not amplified", () => { float a=0,b=-3,c=0; JumpTuning.Apply(true,1.2f,ref a,ref b,ref c); NearFloat(0,a); NearFloat(-3,b); NearFloat(0,c); }),
    ("Zero configured decay preserves faith", () => { var s = new FaithState(100, 0); False(s.Tick(10000, true)); Near(100, s.Remaining); }),
    ("Sword spends exact faith cost", () => { var s=new FaithState(10,0.8); True(s.TrySpend(2)); Near(8,s.Remaining); }),
    ("Insufficient faith rejects sword without changing resource", () => { var s=new FaithState(1,0.8); False(s.TrySpend(2)); Near(1,s.Remaining); }),
    ("Exact-cost sword depletes and requests death once", () => { var s=new FaithState(2,0.8); True(s.TrySpend(2)); Near(0,s.Remaining); True(s.Tick(0.025,true)); False(s.Tick(0.025,true)); }),
    ("Free swords require a living positive-faith state", () => { var alive=new FaithState(1,0); True(alive.TrySpend(0)); Near(1,alive.Remaining); var dead=new FaithState(0,0); False(dead.TrySpend(0)); }),
    ("Spending stops active meditation", () => { var s=new FaithState(50,0.8); s.Tick(1,true,true,2.8); True(s.IsMeditating); True(s.TrySpend(2)); False(s.IsMeditating); Near(50,s.Remaining); }),
    ("Dead resource state cannot spend", () => { var s=new FaithState(0,0); s.Tick(1,true); False(s.TrySpend(0)); }),
    ("No target costs nothing and does not start cooldown", () => { var a=new SwordAttackState(); var f=new FaithState(50,0.8); False(a.TryFire(true,true,false,f,2,0.4)); Near(50,f.Remaining); True(a.Ready); True(a.Feedback==SwordFeedback.NoTarget); }),
    ("Unable to act cannot fire or spend", () => { var a=new SwordAttackState(); var f=new FaithState(50,0.8); False(a.TryFire(true,false,true,f,2,0.4)); Near(50,f.Remaining); True(a.Ready); }),
    ("Released input cannot fire", () => { var a=new SwordAttackState(); var f=new FaithState(50,0.8); False(a.TryFire(false,true,true,f,2,0.4)); Near(50,f.Remaining); }),
    ("Held attack obeys cooldown then fires again", () => { var a=new SwordAttackState(); var f=new FaithState(50,0.8); True(a.TryFire(true,true,true,f,2,0.4)); False(a.TryFire(true,true,true,f,2,0.4)); a.Advance(0.375,true); False(a.Ready); a.Advance(0.025,true); True(a.Ready); True(a.TryFire(true,true,true,f,2,0.4)); Near(46,f.Remaining); }),
    ("Paused cooldown does not advance", () => { var a=new SwordAttackState(); var f=new FaithState(50,0.8); True(a.TryFire(true,true,true,f,2,0.4)); a.Advance(100,false); False(a.Ready); Near(48,f.Remaining); }),
    ("Low-faith attack reports failure without cooldown", () => { var a=new SwordAttackState(); var f=new FaithState(1,0.8); False(a.TryFire(true,true,true,f,2,0.4)); True(a.Ready); True(a.Feedback==SwordFeedback.LowFaith); Near(1,f.Remaining); }),
    ("One active attack tick drains cost plus passive decay", () => { var a=new SwordAttackState(); var f=new FaithState(100,0.8); True(a.TryFire(true,true,true,f,2,0.4)); f.Tick(0.025,true,false,2.8); Near(97.98,f.Remaining); }),
    ("Homing turns by no more than its angular limit", () => Near(0.25,SwordMath.TurnTowards(0,Math.PI/2,0.25))),
    ("Homing takes shortest route across angle wrap", () => Near(179*Math.PI/180+0.02,SwordMath.TurnTowards(179*Math.PI/180,-179*Math.PI/180,0.02))),
    ("Homing does not overshoot desired heading", () => Near(0.1,SwordMath.TurnTowards(0,0.1,0.25))),
    ("Players are never eligible even when hostile", () => False(SwordMath.CanTarget(true,false,true))),
    ("Dead and friendly creatures are not targets", () => { False(SwordMath.CanTarget(false,true,true)); False(SwordMath.CanTarget(false,false,false)); True(SwordMath.CanTarget(false,false,true)); }),
    ("Known social-memory companion is protected before tracker recognition", () => True(SwordMath.IsCompanion(false,0.8,0.8))),
    ("Friendship requires both vanilla affinity thresholds", () => { False(SwordMath.IsCompanion(false,0.8,0.5)); False(SwordMath.IsCompanion(false,0.5,0.8)); True(SwordMath.IsCompanion(true,0,0)); }),
    ("Dialog freeze and game pause freeze sword simulation", () => { True(SwordMath.IsSimulationPaused(false,true,false)); True(SwordMath.IsSimulationPaused(false,false,true)); False(SwordMath.IsSimulationPaused(false,false,false)); }),
    ("Map lock sleeping and scripted controller block real attack input", () => { False(SwordMath.CanUseInput(false,true,false)); False(SwordMath.CanUseInput(true,false,false)); False(SwordMath.CanUseInput(false,false,true)); True(SwordMath.CanUseInput(false,false,false)); }),
    ("Precise terrain block rejects approximate visibility", () => { False(SwordMath.CanSee(true,true)); False(SwordMath.CanSee(false,false)); True(SwordMath.CanSee(true,false)); }),
    ("Default flying sword damage is ten", () => NearFloat(10,SwordAttackState.DefaultDamage)),
};
int failed = 0;
foreach (var (name, test) in cases) { try { test(); Console.WriteLine("PASS " + name); } catch (Exception e) { failed++; Console.WriteLine("FAIL " + name + ": " + e.Message); } }
Console.WriteLine($"{cases.Length-failed}/{cases.Length} passed");
return failed == 0 ? 0 : 1;
static void Near(double expected, double actual) { if (Math.Abs(expected-actual)>1e-8) throw new Exception($"expected {expected}, got {actual}"); }
static void Equal(int expected, int actual) { if (expected!=actual) throw new Exception($"expected {expected}, got {actual}"); }
static void True(bool value) { if (!value) throw new Exception("expected true"); }
static void False(bool value) { if (value) throw new Exception("expected false"); }
static void NearFloat(double expected,float actual) { if(Math.Abs(expected-actual)>0.00001) throw new Exception($"expected {expected}, got {actual}"); }
