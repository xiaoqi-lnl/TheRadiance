using System;
using BepInEx.Configuration;
using UnityEngine;
internal static partial class Program
{
    private static object FreshGaspSystem(Fixture f,out ConfigFile cfg,out object fly)
    {
        f.Owner.room.game.GetStorySession.saveState.deathPersistentSaveData.karma=0;
        object system=DarkSystem(f,out cfg,1,0);cfg.Bind("DarknessWeakness","StableSeconds",.25d).Value=0;
        fly=Activator.CreateInstance(Plugin.GetType("TheRadiance.FlightState",true),true);
        system.GetType().GetMethod("Tick",Hidden).Invoke(system,new[]{(object)f.Owner,0d,true,false,fly});return system;
    }
    private static void DarknessEightSecondGaspNative()
    {
        var f=new Fixture();object system=FreshGaspSystem(f,out var cfg,out var fly);var type=system.GetType();
        True(cfg.TryGetEntry<double>(new ConfigDefinition("DarknessWeakness","Tier3InterruptInterval"),out var interval),"missing independent tier3 interval");Near(8,interval.Value);
        True(cfg.TryGetEntry<double>(new ConfigDefinition("DarknessWeakness","Tier3InterruptSeconds"),out var duration));Near(.5,duration.Value);
        Action<double,bool> tick=(dt,active)=>type.GetMethod("Tick",Hidden).Invoke(system,new[]{(object)f.Owner,dt,active,false,fly});
        Func<bool> locked=()=> (bool)type.GetMethod("ControlsInterrupted",Hidden).Invoke(system,new object[]{f.Owner});
        for(int i=0;i<319;i++)tick(.025,true);False(locked());tick(100,false);False(locked());tick(.025,true);True(locked());
        for(int i=0;i<19;i++)tick(.025,true);True(locked());tick(.025,true);False(locked());
        for(int i=0;i<299;i++)tick(.025,true);False(locked());tick(.025,true);True(locked());
    }
    private static PlayerGraphics GaspGraphics(Player owner)
    {
        var g=Bare<PlayerGraphics>();Set(g,"owner",owner);g.drawPositions=new Vector2[2,2];g.head=Bare<GenericBodyPart>();ResetGaspGraphics(g);return g;
    }
    private static void ResetGaspGraphics(PlayerGraphics g)
    {
        g.drawPositions[0,0]=new Vector2(10,20);g.drawPositions[1,0]=new Vector2(10,0);
        g.head.pos=g.head.lastPos=new Vector2(10,25);g.head.vel=new Vector2(0,.2f);g.blink=0;g.lookDirection=Vector2.right;
    }
    private static void DarknessGaspKinematicsNative()
    {
        var f=new Fixture();var g=GaspGraphics(f.Owner);f.Owner.airInLungs=.6f;f.Owner.drown=.2f;
        var type=Plugin.GetType("TheRadiance.DarknessGasp",false);True(type!=null,"native-style gasp kinematics missing");
        type.GetMethod("Apply",Hidden).Invoke(null,new object[]{g,.25d});
        Near(22.5,g.drawPositions[0,0].y);Near(0,g.drawPositions[1,0].y);Near(1.2,g.head.vel.y);Equal(1,g.blink);Near(0,g.lookDirection.sqrMagnitude);
        Near(25,g.head.pos.y);Near(25,g.head.lastPos.y);Near(.6,f.Owner.airInLungs);Near(.2,f.Owner.drown);False(f.Owner.lungsExhausted);Near(0,f.Owner.stun);
    }
    private static void DarknessRunningGaspUpdateNative()
    {
        var f=new Fixture();f.Owner.SlugCatClass=new SlugcatStats.Name("Radiance");f.Owner.mainBodyChunk.vel=new Vector2(4,0);
        object system=FreshGaspSystem(f,out var cfg,out var fly);var type=system.GetType();type.GetMethod("Tick",Hidden).Invoke(system,new[]{(object)f.Owner,.0625d,true,false,fly});
        var g=GaspGraphics(f.Owner);var plugin=Bare<TheRadiance.Plugin>();Set(plugin,"darkness",system);
        Set(plugin,"selfGlows",Activator.CreateInstance(typeof(TheRadiance.Plugin).GetField("selfGlows",Hidden).FieldType));
        Set(plugin,"activeSelfGlows",Activator.CreateInstance(typeof(TheRadiance.Plugin).GetField("activeSelfGlows",Hidden).FieldType));
        var hook=typeof(TheRadiance.Plugin).GetMethod("PlayerGraphicsUpdate",Hidden);True(hook!=null,"post-native graphics update hook missing");
        Action drawTick=()=>hook.Invoke(plugin,new object[]{(On.PlayerGraphics.orig_Update)(_=>ResetGaspGraphics(g)),g});
        f.Owner.airInLungs=.6f;drawTick();Near(22.5,g.drawPositions[0,0].y);Near(1.2,g.head.vel.y);Near(.6,f.Owner.airInLungs);Near(4,f.Owner.mainBodyChunk.vel.x);
        Near(0,(double)type.GetMethod("TremorOffset",Hidden).Invoke(system,new object[]{f.Owner}));
        Set(f.Room.game,"pauseUpdate",true);drawTick();Near(20,g.drawPositions[0,0].y);Near(.2,g.head.vel.y);Set(f.Room.game,"pauseUpdate",false);
        f.Owner.lungsExhausted=true;drawTick();Near(20,g.drawPositions[0,0].y);True(f.Owner.lungsExhausted);f.Owner.lungsExhausted=false;
        f.Owner.exhausted=true;drawTick();Near(20,g.drawPositions[0,0].y);f.Owner.exhausted=false;
        cfg.Bind("DarknessWeakness","TestDarkness",-1d).Value=0;type.GetMethod("Tick",Hidden).Invoke(system,new[]{(object)f.Owner,.025d,true,false,fly});drawTick();Near(20,g.drawPositions[0,0].y);Near(.2,g.head.vel.y);
    }
}
