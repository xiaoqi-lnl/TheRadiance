using System;
namespace TheRadiance;

internal readonly struct DarknessProfile
{
    internal readonly int Tier;
    internal readonly double CostMultiplier, DamageMultiplier, AddedWindup, FlightSeconds;
    internal DarknessProfile(int tier,double cost,double damage,double windup,double flight)
    { Tier=tier;CostMultiplier=cost;DamageMultiplier=damage;AddedWindup=windup;FlightSeconds=flight; }
    internal static DarknessProfile Normal => new(0,1,1,0,0);
    internal static DarknessProfile Trial(int tier) => tier switch {
        1=>new(1,1.15,.9,.08,6),2=>new(2,1.4,.75,.16,3),3=>new(3,1.75,.55,.24,1.2),_=>Normal };
    internal double Cost(double value)=>value*CostMultiplier;
    internal float Damage(float value)=>(float)(value*DamageMultiplier);
    internal double Windup(double value)=>value+AddedWindup;
}

internal sealed class DarknessTierState
{
    internal int Tier {get;private set;}
    private int pending;
    private double elapsed;
    internal void Advance(double darkness,double dt,bool active,double[] thresholds=null,double hysteresis=.04,double dwell=.25)
    {
        if(!active)return;
        thresholds=thresholds??new[]{.25,.55,.8};
        int candidate=Tier;
        while(candidate<3&&darkness>=thresholds[candidate]+hysteresis)candidate++;
        while(candidate>0&&darkness<thresholds[candidate-1]-hysteresis)candidate--;
        if(candidate==Tier){pending=Tier;elapsed=0;return;}
        if(candidate!=pending){pending=candidate;elapsed=0;}
        elapsed+=Math.Max(0,dt);
        if(elapsed+1e-9>=dwell){Tier=pending;elapsed=0;}
    }
}

internal sealed class DarknessFlightBudget
{
    internal double Fraction {get;private set;}=1;
    private double supported;
    internal bool CanFly(double limit)=>limit<=0||Fraction>1e-8;
    internal double Remaining(double limit)=>limit<=0?double.PositiveInfinity:Fraction*limit;
    internal double Overtime(double dt,bool support,bool flying,double limit) =>
        support||!flying||limit<=0?0:Math.Max(0,Math.Max(0,dt)-Fraction*limit);
    internal double TickPaid(double dt,bool active,bool support,bool flying,double limit,double rest=.4)
    {
        double extra=active?Overtime(dt,support,flying,limit):0;
        Tick(dt,active,support,flying,limit,rest);
        return extra;
    }
    internal void Tick(double dt,bool active,bool support,bool flying,double limit,double rest=.4)
    {
        if(!active)return;
        dt=Math.Max(0,dt);
        if(support){supported+=dt;if(supported+1e-9>=rest)Fraction=1;return;}
        supported=0;
        if(flying&&limit>0)Fraction=Math.Max(0,Fraction-dt/limit);
    }
}

internal sealed class DarknessPreparation
{
    internal bool Active {get;private set;}
    internal DarknessProfile Profile {get;private set;}=DarknessProfile.Normal;
    private double remaining;
    internal void Begin(DarknessProfile profile){Profile=profile;remaining=profile.AddedWindup;Active=true;}
    internal bool Advance(double dt,bool active)
    { if(!Active||!active)return false;remaining-=Math.Max(0,dt);return remaining<=1e-9; }
    internal void Reset(){Active=false;remaining=0;}
}

internal sealed class DarknessInputLatch
{
    internal bool JumpBlocked {get;private set;}
    internal bool ThrowBlocked {get;private set;}
    internal void ObserveJump(bool interrupted,bool down,bool released)
    {if(released)JumpBlocked=false;else if(interrupted&&down)JumpBlocked=true;}
    internal void ObserveThrow(bool interrupted,bool down,bool released)
    {if(released)ThrowBlocked=false;else if(interrupted&&down)ThrowBlocked=true;}
    internal void Reset(){JumpBlocked=ThrowBlocked=false;}
}

internal sealed class DarknessTremor
{
    private double elapsed,shakeLeft,interruptLeft,age;
    private int tier;
    internal bool Shaking => shakeLeft>1e-9;
    internal bool Interrupted => interruptLeft>1e-9;
    internal double Offset => Shaking?Math.Sin(age*105)*tier*.65:0;
    internal void Advance(double dt,bool active,int currentTier,double interval=4.5,double shake=.125,double interrupt=.15)
    {
        if(!active)return;
        if(currentTier<=0){elapsed=shakeLeft=interruptLeft=age=0;tier=0;return;}
        if((tier>=3)!=(currentTier>=3))elapsed=shakeLeft=interruptLeft=age=0;
        dt=Math.Max(0,dt);tier=currentTier;age+=dt;
        shakeLeft=Math.Max(0,shakeLeft-dt);interruptLeft=currentTier>=3?Math.Max(0,interruptLeft-dt):0;
        elapsed+=dt;
        if(elapsed+1e-9<interval)return;
        elapsed=Math.Max(0,elapsed-interval*Math.Floor((elapsed+1e-9)/Math.Max(.001,interval)));age=0;shakeLeft=shake;interruptLeft=currentTier>=3?interrupt:0;
    }
}

internal static class DarknessRules
{
    internal static double Movement(int tier)=>tier>=3?.65:tier==2?.85:1;
    internal static double Effective(double ambient,double exposure)=>Clamp(ambient)*(1-Clamp(exposure));
    internal static double Exposure(double distance,double radius,double lightness,bool excluded)
    {
        if(excluded||radius<=0)return 0;
        double x=Clamp(1-distance/radius);
        return x*x*(3-2*x)*Math.Max(0,lightness);
    }
    internal static double Gradient(double y,double bottom,double top,double darkBottom,double darkTop)
    { if(top<=bottom)return Clamp(darkBottom);double t=Clamp((y-bottom)/(top-bottom));return Clamp(darkBottom+(darkTop-darkBottom)*t); }
    private static double Clamp(double v)=>Math.Max(0,Math.Min(1,v));
}
