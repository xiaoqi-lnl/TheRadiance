using System;
using System.Runtime.CompilerServices;
using BepInEx.Configuration;
using UnityEngine;

namespace TheRadiance;

// Per-player environment state. Sampling does not create lights, spend faith, or mutate game cameras.
internal sealed class DarknessSystem
{
    private sealed class State
    {
        internal readonly DarknessTierState Band=new();
        internal readonly DarknessFlightBudget Flight=new();
        internal readonly DarknessPreparation Sword=new();
        internal readonly DarknessTremor Tremor=new();
        internal readonly DarknessInputLatch Controls=new();
        internal double Sample,GaspCycle;
        internal int Ticks;
        internal Room SwordRoom;
        internal int EffectiveTier;
        internal bool HasEffectiveTier;
    }
    private readonly ConditionalWeakTable<AbstractCreature,State> states=new();
    private readonly Func<Player,bool> isRadiance;
    private readonly ConfigEntry<bool> enabled,showStatus;
    private readonly ConfigEntry<double> diagnostic,hysteresis,dwell,rest,overtimeRate,tremorInterval,tremorSeconds,interruptSeconds,tier3Interval;
    private readonly ConfigEntry<double>[] movement=new ConfigEntry<double>[4];
    private readonly ConfigEntry<double>[] thresholds=new ConfigEntry<double>[3];
    private readonly ConfigEntry<double>[] costs=new ConfigEntry<double>[4],damage=new ConfigEntry<double>[4],windup=new ConfigEntry<double>[4],flight=new ConfigEntry<double>[4];
    private readonly ConfigEntry<string> gradientRoom;
    private readonly ConfigEntry<double> bottomY,topY,bottomDark,topDark;
    internal DarknessSystem(ConfigFile config,Func<Player,bool> isRadiance)
    {
        this.isRadiance=isRadiance;
        enabled=config.Bind("DarknessWeakness","Enabled",true,"Enable trial darkness weakness. Does not alter Faith.DecayPerSecond or meditation.");
        showStatus=config.Bind("DarknessWeakness","ShowStatus",true,"Show darkness tier and remaining flight time beside faith.");
        diagnostic=Bind(config,"TestDarkness",-1,-1,1,"-1 reads the environment; 0..1 forces darkness for Story-room testing. Restart after editing the file.");
        hysteresis=Bind(config,"Hysteresis",.04,0,.1,"Margin around each darkness boundary.");
        dwell=Bind(config,"StableSeconds",.25,0,3,"Active simulation seconds before a different darkness tier takes effect.");
        rest=Bind(config,"FlightRestSeconds",.4,.1,5,"Stable ground or pole support required to restore flight budget.");
        overtimeRate=Bind(config,"OvertimeFaithPerSecond",2,0,20,"Additional faith per second of flight after the free budget; independent of skill cost multiplier.");
        tremorInterval=Bind(config,"TremorInterval",4.5,.5,30,"Active simulation seconds between body tremors.");
        tremorSeconds=Bind(config,"TremorSeconds",.125,0,1,"Body-local animation duration; never translates the entire sprite set.");
        tier3Interval=Bind(config,"Tier3InterruptInterval",8,.5,60,"Active tier 3 simulation seconds between voluntary control interruptions. Starts fresh on tier 3 entry.");
        interruptSeconds=Bind(config,"Tier3InterruptSeconds",.5,0,1,"Tier 3 voluntary control interruption, without stun or releasing flight/poles.");
        for(int i=0;i<4;i++)movement[i]=Bind(config,"Tier"+i+"Movement",DarknessRules.Movement(i),.1,1,"Voluntary movement speed multiplier, including flight. Does not scale gravity/knockback.");
        for(int i=0;i<3;i++)thresholds[i]=Bind(config,"Threshold"+(i+1),new[]{.25,.55,.8}[i],0,1,"Ordered darkness tier boundaries.");
        for(int i=0;i<4;i++)
        {
            var p=DarknessProfile.Trial(i);
            costs[i]=Bind(config,"Tier"+i+"Cost",p.CostMultiplier,1,5,"Faith cost multiplier, applied after existing configuration.");
            damage[i]=Bind(config,"Tier"+i+"Damage",p.DamageMultiplier,0,1,"Damage multiplier, applied after existing growth/configuration.");
            windup[i]=Bind(config,"Tier"+i+"Windup",p.AddedWindup,0,2,"Additional preparation seconds; does not change input gesture recognition or projectile speed.");
            flight[i]=Bind(config,"Tier"+i+"FlightSeconds",p.FlightSeconds,0,60,"Full flight budget in this tier; 0 retains unlimited flight. Spent fraction carries across tiers and toggles.");
        }
        gradientRoom=config.Bind("DarknessWeakness","GradientRoom","","Optional authored room name. Empty disables the vertical gradient.");
        bottomY=Bind(config,"GradientBottomY",0,-10000,100000,"World-pixel Y at gradient bottom.");
        topY=Bind(config,"GradientTopY",1000,-10000,100000,"World-pixel Y at gradient top; must exceed bottom.");
        bottomDark=Bind(config,"GradientBottomDarkness",1,0,1,"Authored darkness at bottom.");
        topDark=Bind(config,"GradientTopDarkness",.2,0,1,"Authored darkness at top.");
    }
    private static ConfigEntry<double> Bind(ConfigFile c,string key,double value,double min,double max,string help)=>
        c.Bind("DarknessWeakness",key,value,new ConfigDescription(help,new AcceptableValueRange<double>(min,max)));
    private State For(Player player)=>states.GetValue(player.abstractCreature,_=>new State());
    // Read the existing stable environment band without resampling or applying divine resistance.
    internal int EnvironmentTier(Player player)
        => enabled.Value && player?.abstractCreature!=null && isRadiance(player)
            && states.TryGetValue(player.abstractCreature,out State state) ? state.Band.Tier : 0;

    internal DarknessProfile Profile(Player player)
    {
        if(!enabled.Value||player?.abstractCreature==null||!isRadiance(player))return DarknessProfile.Normal;
        int environmentTier=For(player).Band.Tier;
        int tier=DivineProgression.TryGetTier(player,out int divineTier)
            ? DarknessRules.EffectiveTier(environmentTier,divineTier) : environmentTier;
        if(tier<=0)return DarknessProfile.Normal;
        return new DarknessProfile(tier,costs[tier].Value,damage[tier].Value,windup[tier].Value,flight[tier].Value);
    }
    internal void Tick(Player player,double dt,bool active,bool supported,FlightState flying)
        => TickCore(player,dt,active,supported,flying,null);
    internal void TickPaid(Player player,double dt,bool active,bool supported,FlightState flying,FaithState faith)
        => TickCore(player,dt,active,supported,flying,faith);
    private void TickCore(Player player,double dt,bool active,bool supported,FlightState flying,FaithState faith)
    {
        if(player?.abstractCreature==null||!active||!isRadiance(player))return;
        var s=For(player);
        if(enabled.Value)
        {
            if(TrySampleEnvironment(player,out double currentSample))s.Sample=currentSample;
            var bounds=new[]{thresholds[0].Value,thresholds[1].Value,thresholds[2].Value};
            Array.Sort(bounds);
            s.Band.Advance(s.Sample,dt,true,bounds,hysteresis.Value,dwell.Value);
        }
        s.Ticks++;
        var p=Profile(player);
        if(s.HasEffectiveTier&&s.EffectiveTier>=3&&p.Tier<3)s.Controls.ClearExpiredInterruption();
        s.EffectiveTier=p.Tier;s.HasEffectiveTier=true;
        s.Tremor.Advance(dt,true,p.Tier,p.Tier>=3?tier3Interval.Value:tremorInterval.Value,tremorSeconds.Value,interruptSeconds.Value);
        s.GaspCycle=p.Tier>=3?(s.GaspCycle+Math.Max(0,dt)*4)%1:0;
        if(faith==null)
        {
            s.Flight.Tick(dt,true,supported,flying.IsFlying,p.FlightSeconds,rest.Value);
            if(!s.Flight.CanFly(p.FlightSeconds))flying.Cancel();
        }
        else
        {
            double extra=s.Flight.TickPaid(dt,true,supported,flying.IsFlying,p.FlightSeconds,rest.Value);
            if(extra>1e-9&&!faith.TrySpend(extra*overtimeRate.Value))flying.Cancel();
        }
    }
    internal bool CanFly(Player player)=>player?.abstractCreature==null||For(player).Flight.CanFly(Profile(player).FlightSeconds);
    internal bool CanFlyPaid(Player player,FaithState faith,double dt)
    {
        if(player?.abstractCreature==null)return true;
        double fee=For(player).Flight.Overtime(dt,false,true,Profile(player).FlightSeconds)*overtimeRate.Value;
        return fee<=1e-9 || (faith!=null&&faith.Remaining>0&&faith.Remaining+1e-9>=fee);
    }
    internal double MovementMultiplier(Player player)
    {
        if(!enabled.Value)return 1;
        int tier=Profile(player).Tier;
        return tier<=0?1:movement[tier].Value;
    }
    internal bool ControlsInterrupted(Player player)=>Profile(player).Tier>=3&&For(player).Tremor.Interrupted;
    internal bool JumpBlocked(Player player)=>enabled.Value&&For(player).Controls.ShouldBlockJump;
    internal void ObserveThrow(Player player,bool held,bool released)
    {
        var controls=For(player).Controls;
        if(!enabled.Value){controls.Reset();return;}
        controls.ObserveThrow(ControlsInterrupted(player),held,released);
    }
    internal void FilterInput(Player player,bool jumpHeld,bool jumpReleased)
    {
        var controls=For(player).Controls;
        if(!enabled.Value){controls.Reset();return;}
        bool interrupted=ControlsInterrupted(player);controls.ObserveJump(interrupted,jumpHeld,jumpReleased);
        if(interrupted)DarknessMovement.StopInput(player);
        if(controls.ShouldBlockJump)DarknessMovement.StopJump(player);
        if(controls.ShouldBlockThrow){var input=player.input[0];input.thrw=false;player.input[0]=input;}
    }
    internal double TremorOffset(Player player)=>Profile(player).Tier is 1 or 2?For(player).Tremor.Offset:0;
    internal bool ApplyGasp(PlayerGraphics graphics)
    {
        if(graphics?.owner is not Player player||!isRadiance(player)||player.dead||Profile(player).Tier!=3)return false;
        Room room=player.room;
        if(room?.game==null||!room.game.IsStorySession||SwordMath.IsSimulationPaused(room.game.pauseMenu!=null,room.game.pauseUpdate,room.game.GamePaused))return false;
        if(room.shelterDoor!=null&&(room.shelterDoor.IsOpening||room.shelterDoor.IsClosing))return false;
        // Native graphics already animates real lung/physical exhaustion. Do not double it.
        if(player.lungsExhausted||player.exhausted)return false;
        DarknessGasp.Apply(graphics,For(player).GaspCycle);return true;
    }
    internal DarknessProfile SwordProfile(Player player)=>Profile(player);
    internal bool PrepareSword(Player player,double dt,bool eligible,out DarknessProfile profile)
    {
        var s=For(player);profile=Profile(player);
        if(s.SwordRoom!=player.room){s.Sword.Reset();s.SwordRoom=player.room;}
        if(!eligible){s.Sword.Reset();return false;}
        if(!s.Sword.Active)s.Sword.Begin(profile);else s.Sword.Update(profile);
        profile=s.Sword.Profile;
        return s.Sword.Advance(dt,true);
    }
    internal void SwordFinished(Player player)=>For(player).Sword.Reset();
    internal string Status(Player player)
    {
        if(!enabled.Value||!showStatus.Value||player?.abstractCreature==null)return "";
        var state=For(player);var p=Profile(player);int environmentTier=state.Band.Tier;
        string level=environmentTier==p.Tier?"DARK "+environmentTier:p.Tier==0?"DARK "+environmentTier+" IMMUNE":"DARK "+environmentTier+"→"+p.Tier;
        double remaining=state.Flight.Remaining(p.FlightSeconds);
        return "  "+level+"  FLIGHT "+(double.IsPositiveInfinity(remaining)?"INF":remaining<=1e-8?"FAITH "+overtimeRate.Value.ToString("F1",System.Globalization.CultureInfo.InvariantCulture)+"/s":remaining.ToString("F1",System.Globalization.CultureInfo.InvariantCulture)+"s");
    }
    internal int VisualTick(Player player)=>player?.abstractCreature==null?0:For(player).Ticks;
    internal bool TrySampleEnvironment(Player player,out double value)
    {
        value=0;
        if(player?.abstractCreature==null)return false;
        return TrySample(player,out value);
    }
    private bool TrySample(Player player,out double value)
    {
        value=0;
        if(diagnostic.Value>=0){value=diagnostic.Value;return true;}
        Room room=player.room;if(room==null)return false;
        double ambient;
        if(!string.IsNullOrWhiteSpace(gradientRoom.Value)&&string.Equals(room.abstractRoom.name,gradientRoom.Value,StringComparison.OrdinalIgnoreCase))
            ambient=DarknessRules.Gradient(player.mainBodyChunk.pos.y,bottomY.Value,topY.Value,bottomDark.Value,topDark.Value);
        else
        {
            RoomCamera chosen=null;
            if(room.game?.cameras!=null)foreach(var camera in room.game.cameras)
                if(camera!=null&&camera.room==room)
                {
                    if(camera.followAbstractCreature==player.abstractCreature){chosen=camera;break;}
                    Vector2 q=player.mainBodyChunk.pos-camera.pos;
                    if(chosen==null&&q.x>=0&&q.y>=0&&q.x<=camera.sSize.x&&q.y<=camera.sSize.y)chosen=camera;
                }
            if(chosen==null)return false;
            ambient=chosen.PaletteDarkness();
        }
        double exposure=0;
        foreach(var light in room.lightSources)
        {
            if(light==null||light.slatedForDeletetion)continue;
            bool own=light.noGameplayImpact||(light.tiedToObject is Player p&&isRadiance(p));
            exposure+=DarknessRules.Exposure(Vector2.Distance(player.mainBodyChunk.pos,light.Pos),light.Rad,light.Lightness,own);
        }
        value=DarknessRules.Effective(ambient,exposure);
        return true;
    }
}
