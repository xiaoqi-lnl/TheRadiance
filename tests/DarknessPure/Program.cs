using TheRadiance;
int passed=0;
void Check(string name, Action action){action();Console.WriteLine("PASS "+name);passed++;}
void Near(double a,double b){if(Math.Abs(a-b)>1e-7)throw new Exception($"expected {a}, got {b}");}
void True(bool v){if(!v)throw new Exception("expected true");}
Check("effective tier table covers four representative divine ranks and all environments",()=>{
    int[] ranks={1,4,7,10};int[][] expected={new[]{0,1,2,3},new[]{0,0,2,3},new[]{0,0,0,2},new[]{0,0,0,0}};
    for(int r=0;r<ranks.Length;r++)for(int environment=0;environment<4;environment++)Near(expected[r][environment],DarknessRules.EffectiveTier(environment,ranks[r]));
});
Check("effective tier transitions 7 to 6 and 10 to 9 without using learned stage",()=>{
    Near(2,DarknessRules.EffectiveTier(3,7));Near(3,DarknessRules.EffectiveTier(3,6));
    Near(0,DarknessRules.EffectiveTier(3,10));Near(2,DarknessRules.EffectiveTier(3,9));
});
Check("darkness dwell and hysteresis",()=>{var s=new DarknessTierState(); s.Advance(1,.2,true);Near(0,s.Tier);s.Advance(1,.05,true);Near(3,s.Tier);s.Advance(.79,1,true);Near(3,s.Tier);s.Advance(.7,.25,true);Near(2,s.Tier);});
Check("pause freezes pending tier",()=>{var s=new DarknessTierState();s.Advance(1,.2,true);s.Advance(0,100,false);Near(0,s.Tier);s.Advance(1,.05,true);Near(3,s.Tier);});
Check("all trial profiles are monotonic",()=>{for(int i=1;i<4;i++){var a=DarknessProfile.Trial(i-1);var b=DarknessProfile.Trial(i);True(b.CostMultiplier>=a.CostMultiplier&&b.DamageMultiplier<=a.DamageMultiplier&&b.AddedWindup>=a.AddedWindup);}});
Check("bright contract is unchanged",()=>{var p=DarknessProfile.Trial(0);Near(6,p.Cost(6));Near(10,p.Damage(10));Near(.2,p.Windup(.2));Near(0,p.FlightSeconds);});
Check("extreme spell snapshot has one cost and damage",()=>{var p=DarknessProfile.Trial(3);Near(10.5,p.Cost(6));Near(5.5,p.Damage(10));Near(.44,p.Windup(.2));});
Check("preparation freezes and cancels",()=>{var p=new DarknessPreparation();p.Begin(DarknessProfile.Trial(3));True(!p.Advance(.1,true));True(!p.Advance(1,false));True(p.Advance(.14,true));p.Reset();True(!p.Active);});
Check("preparation changes only remaining darkness windup",()=>{var p=new DarknessPreparation();p.Begin(DarknessProfile.Trial(3));True(!p.Advance(.1,true));p.Update(DarknessProfile.Trial(2));True(!p.Advance(.059,true));True(p.Advance(.001,true));});
Check("immunity removes remaining darkness windup without restarting elapsed time",()=>{var p=new DarknessPreparation();p.Begin(DarknessProfile.Trial(3));True(!p.Advance(.1,true));p.Update(DarknessProfile.Normal);True(p.Advance(0,true));});
Check("air toggle cannot restore flight",()=>{var f=new DarknessFlightBudget();f.Tick(.6,true,false,true,1.2);Near(.5,f.Fraction);f.Tick(10,true,false,false,1.2);Near(.5,f.Fraction);f.Tick(.6,true,false,true,1.2);True(!f.CanFly(1.2));});
Check("pause and short support do not refill",()=>{var f=new DarknessFlightBudget();f.Tick(1.2,true,false,true,1.2);f.Tick(2,false,true,false,1.2);Near(0,f.Fraction);f.Tick(.2,true,true,false,1.2);Near(0,f.Fraction);f.Tick(.2,true,true,false,1.2);Near(1,f.Fraction);});
Check("changing tiers preserves spent fraction",()=>{var f=new DarknessFlightBudget();f.Tick(1.5,true,false,true,3);Near(.6,f.Remaining(1.2));f.Tick(10,true,false,true,0);Near(.5,f.Fraction);});
Check("environment lights reduce darkness and cosmetic lights do not",()=>{Near(.4,DarknessRules.Effective(.8,.5));Near(0,DarknessRules.Exposure(10,100,1,true));True(DarknessRules.Exposure(10,100,1,false)>0);});
Check("vertical gradient clamps and brightens upward",()=>{Near(1,DarknessRules.Gradient(-10,0,100,1,.2));Near(.6,DarknessRules.Gradient(50,0,100,1,.2));Near(.2,DarknessRules.Gradient(110,0,100,1,.2));});
Check("paid budget charges only fractional overtime",()=>{var f=new DarknessFlightBudget();Near(0,f.TickPaid(1.19,true,false,true,1.2));Near(.015,f.TickPaid(.025,true,false,true,1.2));Near(.025,f.TickPaid(.025,true,false,true,1.2));Near(0,f.Fraction);});
Check("paid budget excludes pause support idle and unlimited",()=>{var f=new DarknessFlightBudget();f.Tick(1.2,true,false,true,1.2);Near(0,f.TickPaid(10,false,false,true,1.2));Near(0,f.TickPaid(10,true,false,false,1.2));Near(0,f.TickPaid(10,true,false,true,0));Near(0,f.TickPaid(.4,true,true,false,1.2));Near(1,f.Fraction);});
Check("movement only slows tiers two and three",()=>{Near(1,DarknessRules.Movement(0));Near(1,DarknessRules.Movement(1));Near(.85,DarknessRules.Movement(2));Near(.65,DarknessRules.Movement(3));});
Check("tremor is body-local timing and only tier three interrupts",()=>{for(int tier=1;tier<=3;tier++){var t=new DarknessTremor();t.Advance(4.475,true,tier);True(!t.Shaking&&!t.Interrupted);t.Advance(.025,true,tier);True(t.Shaking);True(t.Interrupted==(tier==3));t.Advance(1,false,tier);True(t.Shaking);t.Advance(.15,true,tier);True(!t.Shaking&&!t.Interrupted);}});
Check("bright tier clears tremor without a stale control lock",()=>{var t=new DarknessTremor();t.Advance(4.5,true,3);True(t.Interrupted);t.Advance(.025,true,0);True(!t.Interrupted&&!t.Shaking);});
Check("rounded tremor interval does not trigger twice",()=>{var t=new DarknessTremor();for(int i=0;i<180;i++)t.Advance(.025,true,3);True(t.Interrupted);for(int i=0;i<6;i++)t.Advance(.025,true,3);True(!t.Interrupted);});
Check("physical release inside interruption does not leave stale jump and throw latches",()=>{var t=new DarknessInputLatch();t.ObserveJump(true,true,false);t.ObserveThrow(true,true,false);True(t.JumpBlocked&&t.ThrowBlocked);t.ObserveJump(false,true,false);t.ObserveThrow(false,true,false);True(t.JumpBlocked&&t.ThrowBlocked);t.ObserveJump(true,false,true);t.ObserveThrow(true,false,true);True(!t.JumpBlocked&&!t.ThrowBlocked);t.ObserveJump(false,true,false);t.ObserveThrow(false,true,false);True(!t.JumpBlocked&&!t.ThrowBlocked);});
Check("leaving tier three clears interruption locks but requires physical release",()=>{var t=new DarknessInputLatch();t.ObserveJump(true,true,false);t.ObserveThrow(true,true,false);t.ClearExpiredInterruption();True(!t.JumpBlocked&&!t.ThrowBlocked);True(t.JumpReleaseRequired&&t.ThrowReleaseRequired);True(t.ShouldBlockJump&&t.ShouldBlockThrow);t.ObserveJump(false,true,false);t.ObserveThrow(false,true,false);True(t.ShouldBlockJump&&t.ShouldBlockThrow);t.ObserveJump(false,false,true);t.ObserveThrow(false,false,true);True(!t.ShouldBlockJump&&!t.ShouldBlockThrow);});
Check("tier3 starts a fresh eight-second clock and half-second interruption",()=>{var t=new DarknessTremor();t.Advance(4,true,2);t.Advance(7.975,true,3,8,.125,.5);True(!t.Interrupted);t.Advance(100,false,3,8,.125,.5);True(!t.Interrupted);t.Advance(.025,true,3,8,.125,.5);True(t.Interrupted);t.Advance(.499,true,3,8,.125,.5);True(t.Interrupted);t.Advance(.001,true,3,8,.125,.5);True(!t.Interrupted);t.Advance(7.5,true,3,8,.125,.5);True(t.Interrupted);t.Advance(.025,true,2);True(!t.Interrupted);});
Console.WriteLine($"DarknessPure: {passed} passed");
