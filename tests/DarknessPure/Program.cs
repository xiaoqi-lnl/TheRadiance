using TheRadiance;
int passed=0;
void Check(string name, Action action){action();Console.WriteLine("PASS "+name);passed++;}
void Near(double a,double b){if(Math.Abs(a-b)>1e-7)throw new Exception($"expected {a}, got {b}");}
void True(bool v){if(!v)throw new Exception("expected true");}
Check("darkness dwell and hysteresis",()=>{var s=new DarknessTierState(); s.Advance(1,.2,true);Near(0,s.Tier);s.Advance(1,.05,true);Near(3,s.Tier);s.Advance(.79,1,true);Near(3,s.Tier);s.Advance(.7,.25,true);Near(2,s.Tier);});
Check("pause freezes pending tier",()=>{var s=new DarknessTierState();s.Advance(1,.2,true);s.Advance(0,100,false);Near(0,s.Tier);s.Advance(1,.05,true);Near(3,s.Tier);});
Check("all trial profiles are monotonic",()=>{for(int i=1;i<4;i++){var a=DarknessProfile.Trial(i-1);var b=DarknessProfile.Trial(i);True(b.CostMultiplier>=a.CostMultiplier&&b.DamageMultiplier<=a.DamageMultiplier&&b.AddedWindup>=a.AddedWindup);}});
Check("bright contract is unchanged",()=>{var p=DarknessProfile.Trial(0);Near(6,p.Cost(6));Near(10,p.Damage(10));Near(.2,p.Windup(.2));Near(0,p.FlightSeconds);});
Check("extreme spell snapshot has one cost and damage",()=>{var p=DarknessProfile.Trial(3);Near(10.5,p.Cost(6));Near(5.5,p.Damage(10));Near(.44,p.Windup(.2));});
Check("preparation freezes and cancels",()=>{var p=new DarknessPreparation();p.Begin(DarknessProfile.Trial(3));True(!p.Advance(.1,true));True(!p.Advance(1,false));True(p.Advance(.14,true));p.Reset();True(!p.Active);});
Check("air toggle cannot restore flight",()=>{var f=new DarknessFlightBudget();f.Tick(.6,true,false,true,1.2);Near(.5,f.Fraction);f.Tick(10,true,false,false,1.2);Near(.5,f.Fraction);f.Tick(.6,true,false,true,1.2);True(!f.CanFly(1.2));});
Check("pause and short support do not refill",()=>{var f=new DarknessFlightBudget();f.Tick(1.2,true,false,true,1.2);f.Tick(2,false,true,false,1.2);Near(0,f.Fraction);f.Tick(.2,true,true,false,1.2);Near(0,f.Fraction);f.Tick(.2,true,true,false,1.2);Near(1,f.Fraction);});
Check("changing tiers preserves spent fraction",()=>{var f=new DarknessFlightBudget();f.Tick(1.5,true,false,true,3);Near(.6,f.Remaining(1.2));f.Tick(10,true,false,true,0);Near(.5,f.Fraction);});
Check("environment lights reduce darkness and cosmetic lights do not",()=>{Near(.4,DarknessRules.Effective(.8,.5));Near(0,DarknessRules.Exposure(10,100,1,true));True(DarknessRules.Exposure(10,100,1,false)>0);});
Check("vertical gradient clamps and brightens upward",()=>{Near(1,DarknessRules.Gradient(-10,0,100,1,.2));Near(.6,DarknessRules.Gradient(50,0,100,1,.2));Near(.2,DarknessRules.Gradient(110,0,100,1,.2));});
Console.WriteLine($"DarknessPure: {passed} passed");
