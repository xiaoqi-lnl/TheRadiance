using System;
using System.IO;
using System.Linq;
using BepInEx.Configuration;
using UnityEngine;
internal static partial class Program
{
    private static object DarkSystem(Fixture f,out ConfigFile config,double value=.95,int warmup=12)
    {
        string dir=Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"..","..","..","..","..","artifacts","darkness"));
        Directory.CreateDirectory(dir);config=new ConfigFile(Path.Combine(dir,Guid.NewGuid()+".cfg"),false);config.SaveOnConfigSet=false;
        object system=Activator.CreateInstance(Plugin.GetType("TheRadiance.DarknessSystem",true),Hidden,null,new object[]{config,(Func<Player,bool>)(p=>p==f.Owner)},null);
        config.Bind("DarknessWeakness","TestDarkness",-1d).Value=value;
        object flying=Activator.CreateInstance(Plugin.GetType("TheRadiance.FlightState",true),true);
        for(int i=0;i<warmup;i++)system.GetType().GetMethod("Tick",Hidden).Invoke(system,new[]{(object)f.Owner,.025d,true,false,flying});
        return system;
    }
    private static void DarknessSwordNative()
    {
        var f=new Fixture();ClearTiles(f.Room);f.Owner.SlugCatClass=new SlugcatStats.Name("Radiance");f.Owner.room.game.GetStorySession.saveState.deathPersistentSaveData.karma=0;f.InstallSwordCallbacks();
        var target=Creature(f.Room,180,100);f.Room.abstractRoom.creatures.Add(target.abstractCreature);
        var plugin=Bare<TheRadiance.Plugin>();InitSkillDispatchPlugin(plugin,f);var system=DarkSystem(f,out var cfg);Set(plugin,"darkness",system);
        SetConfig(plugin,"swordCost",2d);SetConfig(plugin,"swordDamage",10f);SetConfig(plugin,"swordCooldown",.4d);
        var attack=Activator.CreateInstance(Plugin.GetType("TheRadiance.SwordAttackState",true),true);var faith=NewFaith(20);int launches=0;float hitDamage=0;
        Action<PhysicalObject,float,float,float> launch=(_,d,_,_)=>{launches++;hitDamage=d;};
        var method=typeof(TheRadiance.Plugin).GetMethod("TryFireDarkVolley",Hidden);True(method!=null,"actual dark volley entry missing");
        for(int i=0;i<9;i++)method.Invoke(plugin,new object[]{f.Owner,f.Room,target,true,true,attack,faith,launch});
        Equal(0,launches);Near(20,FaithLeft(faith));
        method.Invoke(plugin,new object[]{f.Owner,f.Room,target,true,true,attack,faith,launch});
        Equal(1,launches);Near(16.5,FaithLeft(faith));Near(5.5,hitDamage);

        var live=new Fixture();ClearTiles(live.Room);live.Owner.room.game.GetStorySession.saveState.deathPersistentSaveData.karma=0;live.InstallSwordCallbacks();
        var liveTarget=Creature(live.Room,180,100);live.Room.abstractRoom.creatures.Add(liveTarget.abstractCreature);
        var livePlugin=Bare<TheRadiance.Plugin>();InitSkillDispatchPlugin(livePlugin,live);var liveSystem=DarkSystem(live,out var liveCfg);Set(livePlugin,"darkness",liveSystem);
        SetConfig(livePlugin,"swordCost",2d);SetConfig(livePlugin,"swordDamage",10f);SetConfig(livePlugin,"swordCooldown",.4d);
        var liveAttack=Activator.CreateInstance(Plugin.GetType("TheRadiance.SwordAttackState",true),true);var liveFaith=NewFaith(20);int liveLaunches=0;float liveDamage=0;
        Action<PhysicalObject,float,float,float> liveLaunch=(_,d,_,_)=>{liveLaunches++;liveDamage=d;};
        for(int i=0;i<4;i++)method.Invoke(livePlugin,new object[]{live.Owner,live.Room,liveTarget,true,true,liveAttack,liveFaith,liveLaunch});
        Equal(0,liveLaunches);Near(20,FaithLeft(liveFaith));
        liveCfg.Bind("DarknessWeakness","TestDarkness",-1d).Value=0;liveCfg.Bind("DarknessWeakness","StableSeconds",.25d).Value=0;
        var liveFlight=Activator.CreateInstance(Plugin.GetType("TheRadiance.FlightState",true),true);
        liveSystem.GetType().GetMethod("Tick",Hidden).Invoke(liveSystem,new[]{(object)live.Owner,.025d,true,false,liveFlight});
        method.Invoke(livePlugin,new object[]{live.Owner,live.Room,liveTarget,true,true,liveAttack,liveFaith,liveLaunch});
        Equal(1,liveLaunches);Near(18,FaithLeft(liveFaith));Near(10,liveDamage);
    }
    private static void DarknessSensorNative()
    {
        var f=new Fixture();f.Owner.SlugCatClass=new SlugcatStats.Name("Radiance");f.Owner.room.game.GetStorySession.saveState.deathPersistentSaveData.karma=0;
        object system=DarkSystem(f,out var cfg);var type=system.GetType();
        var profile=type.GetMethod("Profile",Hidden).Invoke(system,new object[]{f.Owner});Near(3,(int)profile.GetType().GetField("Tier",Hidden).GetValue(profile));
        var faith=Activator.CreateInstance(Plugin.GetType("TheRadiance.FaithState",true),Hidden,null,new object[]{90d,.8d},null);
        faith.GetType().GetMethod("Tick",Hidden).Invoke(faith,new object[]{1d,true,false,0d});Near(89.2,FaithLeft(faith));
        cfg.Bind("DarknessWeakness","TestDarkness",-1d).Value=-1;
        Set(f.Room.abstractRoom,"name","DARK_TEST");
        cfg.Bind("DarknessWeakness","GradientRoom","").Value="DARK_TEST";
        cfg.Bind("DarknessWeakness","GradientBottomDarkness",1d).Value=1;
        cfg.Bind("DarknessWeakness","GradientTopDarkness",.2d).Value=1;
        var light=new LightSource(f.Owner.mainBodyChunk.pos,false,Color.white,f.Owner);Set(light,"rad",200f);Set(light,"alpha",1f);Set(light,"colorAlpha",1f);
        f.Room.lightSources=new System.Collections.Generic.List<LightSource>{light};
        object flying=Activator.CreateInstance(Plugin.GetType("TheRadiance.FlightState",true),true);
        for(int i=0;i<20;i++)type.GetMethod("Tick",Hidden).Invoke(system,new[]{(object)f.Owner,.025d,true,false,flying});
        profile=type.GetMethod("Profile",Hidden).Invoke(system,new object[]{f.Owner});Near(3,(int)profile.GetType().GetField("Tier",Hidden).GetValue(profile));
        light.tiedToObject=null;light.noGameplayImpact=false;
        for(int i=0;i<20;i++)type.GetMethod("Tick",Hidden).Invoke(system,new[]{(object)f.Owner,.025d,true,false,flying});
        profile=type.GetMethod("Profile",Hidden).Invoke(system,new object[]{f.Owner});Near(0,(int)profile.GetType().GetField("Tier",Hidden).GetValue(profile));
    }
    private static void DarknessShiverNative()
    {
        var method=Plugin.GetType("TheRadiance.DarknessShiver",true).GetMethod("Draw",Hidden);
        var graphics=Bare<PlayerGraphics>();graphics.drawPositions=new Vector2[2,2];graphics.drawPositions[0,0]=graphics.drawPositions[0,1]=new Vector2(20,30);
        int draws=0;
        Action draw=()=>{draws++;Near(21,graphics.drawPositions[0,0].x);};
        for(int i=0;i<4;i++){method.Invoke(null,new object[]{graphics,1d,draw});Near(20,graphics.drawPositions[0,0].x);}
        Equal(4,draws);method.Invoke(null,new object[]{null,1d,(Action)(()=>draws++)});Equal(5,draws);
    }
}
