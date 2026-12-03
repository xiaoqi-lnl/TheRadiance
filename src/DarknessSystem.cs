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
        internal double Sample;
        internal int Ticks;
        internal Room SwordRoom;
    }
    private readonly ConditionalWeakTable<AbstractCreature,State> states=new();
    private readonly Func<Player,bool> isRadiance;
    private readonly ConfigEntry<bool> enabled,showStatus;
    private readonly ConfigEntry<double> diagnostic,hysteresis,dwell,rest;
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
    internal DarknessProfile Profile(Player player)
    {
        if(!enabled.Value||player?.abstractCreature==null)return DarknessProfile.Normal;
        int tier=For(player).Band.Tier;
        return new DarknessProfile(tier,costs[tier].Value,damage[tier].Value,windup[tier].Value,flight[tier].Value);
    }
    internal void Tick(Player player,double dt,bool active,bool supported,FlightState flying)
    {
        if(player?.abstractCreature==null||!active)return;
        var s=For(player);
        if(enabled.Value)
        {
            s.Sample=Sample(player,s.Sample);
            var bounds=new[]{thresholds[0].Value,thresholds[1].Value,thresholds[2].Value};
            Array.Sort(bounds);
            s.Band.Advance(s.Sample,dt,true,bounds,hysteresis.Value,dwell.Value);
        }
        s.Ticks++;
        var p=Profile(player);
        s.Flight.Tick(dt,true,supported,flying.IsFlying,p.FlightSeconds,rest.Value);
        if(!s.Flight.CanFly(p.FlightSeconds))flying.Cancel();
    }
    internal bool CanFly(Player player)=>player?.abstractCreature==null||For(player).Flight.CanFly(Profile(player).FlightSeconds);
    internal DarknessProfile SwordProfile(Player player) { var s=For(player);return s.Sword.Active&&s.SwordRoom==player.room?s.Sword.Profile:Profile(player); }
    internal bool PrepareSword(Player player,double dt,bool eligible,out DarknessProfile profile)
    {
        var s=For(player);profile=Profile(player);
        if(s.SwordRoom!=player.room){s.Sword.Reset();s.SwordRoom=player.room;}
        if(!eligible){s.Sword.Reset();return false;}
        if(!s.Sword.Active)s.Sword.Begin(profile);
        profile=s.Sword.Profile;
        return s.Sword.Advance(dt,true);
    }
    internal void SwordFinished(Player player)=>For(player).Sword.Reset();
    internal string Status(Player player)
    {
        if(!enabled.Value||!showStatus.Value||player?.abstractCreature==null)return "";
        var p=Profile(player);double remaining=For(player).Flight.Remaining(p.FlightSeconds);
        return "  DARK "+p.Tier+"  FLIGHT "+(double.IsPositiveInfinity(remaining)?"INF":remaining.ToString("F1",System.Globalization.CultureInfo.InvariantCulture)+"s");
    }
    internal int VisualTick(Player player)=>player?.abstractCreature==null?0:For(player).Ticks;
    private double Sample(Player player,double previous)
    {
        if(diagnostic.Value>=0)return diagnostic.Value;
        Room room=player.room;if(room==null)return previous;
        double ambient=previous;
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
            if(chosen==null)return previous;
            ambient=chosen.PaletteDarkness();
        }
        double exposure=0;
        foreach(var light in room.lightSources)
        {
            if(light==null||light.slatedForDeletetion)continue;
            bool own=light.noGameplayImpact||(light.tiedToObject is Player p&&isRadiance(p));
            exposure+=DarknessRules.Exposure(Vector2.Distance(player.mainBodyChunk.pos,light.Pos),light.Rad,light.Lightness,own);
        }
        return DarknessRules.Effective(ambient,exposure);
    }
}
