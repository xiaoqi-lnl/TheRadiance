using System;
using BepInEx.Configuration;
using UnityEngine;
internal static partial class Program
{
    private static void DarknessPaidFlightNative()
    {
        var f=new Fixture();f.Owner.room.game.GetStorySession.saveState.deathPersistentSaveData.karma=0;object system=DarkSystem(f,out var cfg),faith=NewFaith(20);
        var method=system.GetType().GetMethod("TickPaid",Hidden);True(method!=null,"paid production flight route missing");
        object fly=Activator.CreateInstance(Plugin.GetType("TheRadiance.FlightState",true),true);
        fly.GetType().GetMethod("UpdateToggle",Hidden).Invoke(fly,new object[]{true,true,true,true,true});
        Action<bool,bool> tick=(active,support)=>method.Invoke(system,new[]{(object)f.Owner,.025d,active,support,fly,faith});
        for(int i=0;i<48;i++)tick(true,false);Near(20,FaithLeft(faith));
        for(int i=0;i<4;i++)tick(true,false);Near(19.8,FaithLeft(faith));
        True((bool)fly.GetType().GetProperty("IsFlying",Hidden).GetValue(fly),"overtime dropped affordable flight");
        tick(false,false);Near(19.8,FaithLeft(faith));
        True((string)system.GetType().GetMethod("Status",Hidden).Invoke(system,new object[]{f.Owner}) is string status&&status.Contains("FAITH"),"paid flight status missing");
        var poor=NewFaith(.01);method.Invoke(system,new[]{(object)f.Owner,.025d,true,false,fly,poor});Near(.01,FaithLeft(poor));
        False((bool)fly.GetType().GetProperty("IsFlying",Hidden).GetValue(fly));
        for(int i=0;i<16;i++)tick(true,true);Near(19.8,FaithLeft(faith));
        Near(1.2,ReadFlightSeconds(system,f.Owner));
    }
    private static double ReadFlightSeconds(object system,Player player)
    {
        string text=(string)system.GetType().GetMethod("Status",Hidden).Invoke(system,new object[]{player});
        return double.Parse(text.Substring(text.LastIndexOf(' ')+1).TrimEnd('s'),System.Globalization.CultureInfo.InvariantCulture);
    }
    private static void DarknessTierControlNative()
    {
        foreach(double darkness in new[]{.4,.7,1d})
        {
            var f=new Fixture();f.Owner.room.game.GetStorySession.saveState.deathPersistentSaveData.karma=0;var system=DarkSystem(f,out var cfg,darkness);var type=system.GetType();
            var movement=type.GetMethod("MovementMultiplier",Hidden);True(movement!=null,"native movement tier multiplier missing");
            Near(darkness<.5?1:darkness<.8?.85:.65,(double)movement.Invoke(system,new object[]{f.Owner}));
            var gate=type.GetMethod("ControlsInterrupted",Hidden);True(gate!=null,"no independent non-stun control gate");
            object fly=Activator.CreateInstance(Plugin.GetType("TheRadiance.FlightState",true),true);bool interrupted=false;
            for(int i=0;i<330;i++){type.GetMethod("Tick",Hidden).Invoke(system,new[]{(object)f.Owner,.025d,true,false,fly});interrupted|=(bool)gate.Invoke(system,new object[]{f.Owner});}
            True(interrupted==(darkness>.8),"wrong tier interrupted controls");Near(0,f.Owner.stun);
        }
    }
    private static void DarknessMovementScopeNative()
    {
        var f=new Fixture();var stats=Bare<SlugcatStats>();stats.runspeedFac=1.8f;stats.poleClimbSpeedFac=2;stats.corridorClimbSpeedFac=3;
        Set(f.Owner,"dynamicRunSpeed",new[]{10f,20f});
        var type=Plugin.GetType("TheRadiance.DarknessMovement",false);True(type!=null,"native locomotion adapter missing");
        Action action=()=>{
            var current=(SlugcatStats)type.GetMethod("Stats",Hidden).Invoke(null,new object[]{f.Owner,stats});
            True(!ReferenceEquals(stats,current),"shared stats mutated instead of a movement-local copy");
            Near(1.3,current.poleClimbSpeedFac);Near(1.95,current.corridorClimbSpeedFac);
            type.GetMethod("ScaleBodyMode",Hidden).Invoke(null,new object[]{f.Owner});
            var speeds=(float[])typeof(Player).GetField("dynamicRunSpeed",Hidden).GetValue(f.Owner);Near(6.5,speeds[0]);Near(13,speeds[1]);speeds[0]*=1.5f;
            throw new InvalidOperationException("fixture failure after native movement");
        };
        try{type.GetMethod("Run",Hidden).Invoke(null,new object[]{f.Owner,.65f,action});}catch(System.Reflection.TargetInvocationException e) when(e.InnerException is InvalidOperationException){}
        True(ReferenceEquals(stats,type.GetMethod("Stats",Hidden).Invoke(null,new object[]{f.Owner,stats})),"stats scope not removed on exception");Near(2,stats.poleClimbSpeedFac);
        var final=(float[])typeof(Player).GetField("dynamicRunSpeed",Hidden).GetValue(f.Owner);Near(15,final[0]);Near(20,final[1]);
    }
    private static void DarknessDisabledMovementNative()
    {
        var f=new Fixture();var system=DarkSystem(f,out var cfg);cfg.Bind("DarknessWeakness","Tier0Movement",1d).Value=.2;
        cfg.Bind("DarknessWeakness","Enabled",true).Value=false;
        Near(1,(double)system.GetType().GetMethod("MovementMultiplier",Hidden).Invoke(system,new object[]{f.Owner}));
    }
    private static void DarknessInputNoDropNative()
    {
        var f=new Fixture();f.Owner.animation=Player.AnimationIndex.HangFromBeam;
        var input=new Player.InputPackage();input.x=1;input.y=-1;input.jmp=true;input.pckp=true;input.thrw=true;input.analogueDir=Vector2.one;
        Set(f.Owner,"input",new[]{input,input});
        var type=Plugin.GetType("TheRadiance.DarknessMovement",true);type.GetMethod("StopInput",Hidden).Invoke(null,new object[]{f.Owner});
        Equal(0,f.Owner.input[0].x);Equal(0,f.Owner.input[0].y);False(f.Owner.input[0].jmp);True(f.Owner.input[0].pckp);True(f.Owner.animation==Player.AnimationIndex.HangFromBeam);Near(0,f.Owner.stun);
        object fly=Activator.CreateInstance(Plugin.GetType("TheRadiance.FlightState",true),true);var ft=fly.GetType();ft.GetMethod("UpdateToggle",Hidden).Invoke(fly,new object[]{true,true,true,true,true});
        ft.GetMethod("SuppressUntilJumpRelease",Hidden).Invoke(fly,null);True((bool)ft.GetProperty("IsFlying",Hidden).GetValue(fly));
        ft.GetMethod("UpdateToggle",Hidden).Invoke(fly,new object[]{true,false,true,true,true});True((bool)ft.GetProperty("IsFlying",Hidden).GetValue(fly));
    }
    private static void DarknessNativeStatsHook()
    {
        var f=new Fixture();var world=Bare<World>();Set(world,"game",f.Room.game);f.Owner.abstractCreature.world=world;
        var stats=Bare<SlugcatStats>();stats.poleClimbSpeedFac=2;stats.corridorClimbSpeedFac=3;
        Set(f.Room.game.session,"characterStats",stats);
        var type=Plugin.GetType("TheRadiance.DarknessMovement",true);bool reached=false;
        type.GetMethod("Attach",Hidden).Invoke(null,null);
        try
        {
            type.GetMethod("Run",Hidden).Invoke(null,new object[]{f.Owner,.85f,(Action)(()=>{
                Near(1.7,f.Owner.slugcatStats.poleClimbSpeedFac);Near(2.55,f.Owner.slugcatStats.corridorClimbSpeedFac);reached=true;
            })});
            True(reached);True(ReferenceEquals(stats,f.Owner.slugcatStats));
        }
        finally{type.GetMethod("Detach",Hidden).Invoke(null,null);}
        True(ReferenceEquals(stats,f.Owner.slugcatStats));
    }
    private static void DarknessActualFlightControlNative()
    {
        var f=new Fixture();f.Owner.SlugCatClass=new SlugcatStats.Name("Radiance");f.Owner.room.game.GetStorySession.saveState.deathPersistentSaveData.karma=0;var system=DarkSystem(f,out var cfg);var type=system.GetType();
        var plugin=Bare<TheRadiance.Plugin>();Set(plugin,"darkness",system);
        var pack=new Player.InputPackage();pack.x=1;pack.analogueDir=Vector2.right;Set(f.Owner,"input",new[]{pack,pack});Set(f.Owner,"gravity",.8f);Set(f.Room,"gravity",1f);
        SetConfig(plugin,"flightMaxSpeed",6f);SetConfig(plugin,"flightSteering",1f);SetConfig(plugin,"flightIdleDrag",.9f);SetConfig(plugin,"flightGravityScale",.22f);
        object flight=Activator.CreateInstance(Plugin.GetType("TheRadiance.FlightState",true),true);flight.GetType().GetMethod("UpdateToggle",Hidden).Invoke(flight,new object[]{true,true,true,true,true});
        foreach(string name in new[]{"states","flightStates"})
        {
            var field=typeof(TheRadiance.Plugin).GetField(name,Hidden);var table=Activator.CreateInstance(field.FieldType);Set(plugin,name,table);
            table.GetType().GetMethod("Add").Invoke(table,new object[]{f.Owner.abstractCreature,name=="states"?NewFaith(20):flight});
        }
        var hook=typeof(TheRadiance.Plugin).GetMethod("BodyChunkUpdate",Hidden);int calls=0;
        hook.Invoke(plugin,new object[]{(On.BodyChunk.orig_Update)(_=>{calls++;Near(3.9,f.Owner.mainBodyChunk.vel.x);Near(.624,f.Owner.mainBodyChunk.vel.y);}),f.Owner.mainBodyChunk});Equal(1,calls);
        cfg.Bind("DarknessWeakness","Tier3InterruptInterval",8d).Value=.5;
        for(int i=0;i<25&&!(bool)type.GetMethod("ControlsInterrupted",Hidden).Invoke(system,new object[]{f.Owner});i++)
            type.GetMethod("Tick",Hidden).Invoke(system,new[]{(object)f.Owner,.025d,true,false,flight});
        True((bool)type.GetMethod("ControlsInterrupted",Hidden).Invoke(system,new object[]{f.Owner}));f.Owner.mainBodyChunk.vel=Vector2.zero;
        hook.Invoke(plugin,new object[]{(On.BodyChunk.orig_Update)(_=>{calls++;Near(0,f.Owner.mainBodyChunk.vel.x);Near(.624,f.Owner.mainBodyChunk.vel.y);}),f.Owner.mainBodyChunk});
        Equal(2,calls);True((bool)flight.GetType().GetProperty("IsFlying",Hidden).GetValue(flight));
    }
    private static void DarknessJumpAndThrowLatchNative()
    {
        var f=new Fixture();f.Owner.room.game.GetStorySession.saveState.deathPersistentSaveData.karma=0;var system=DarkSystem(f,out var cfg);var type=system.GetType();cfg.Bind("DarknessWeakness","Tier3InterruptInterval",8d).Value=.5;
        var fly=Activator.CreateInstance(Plugin.GetType("TheRadiance.FlightState",true),true);
        while(!(bool)type.GetMethod("ControlsInterrupted",Hidden).Invoke(system,new object[]{f.Owner}))type.GetMethod("Tick",Hidden).Invoke(system,new[]{(object)f.Owner,.025d,true,false,fly});
        cfg.Bind("DarknessWeakness","Tier3InterruptInterval",8d).Value=30;
        var filter=type.GetMethod("FilterInput",Hidden);True(filter!=null,"native input release latch missing");
        var pack=new Player.InputPackage();pack.jmp=pack.thrw=true;Set(f.Owner,"input",new[]{pack,pack});f.Owner.wantToJump=5;
        type.GetMethod("ObserveThrow",Hidden).Invoke(system,new object[]{f.Owner,true,false});filter.Invoke(system,new object[]{f.Owner,true,false});False(f.Owner.input[0].jmp);Equal(0,f.Owner.wantToJump);
        for(int i=0;i<22;i++)type.GetMethod("Tick",Hidden).Invoke(system,new[]{(object)f.Owner,.025d,true,false,fly});False((bool)type.GetMethod("ControlsInterrupted",Hidden).Invoke(system,new object[]{f.Owner}));
        Set(f.Owner,"input",new[]{pack,pack});f.Owner.wantToJump=5;filter.Invoke(system,new object[]{f.Owner,true,false});False(f.Owner.input[0].jmp);False(f.Owner.input[0].thrw);Equal(0,f.Owner.wantToJump);
        pack.jmp=pack.thrw=false;Set(f.Owner,"input",new[]{pack,pack});type.GetMethod("ObserveThrow",Hidden).Invoke(system,new object[]{f.Owner,false,true});filter.Invoke(system,new object[]{f.Owner,false,true});
        pack.jmp=pack.thrw=true;Set(f.Owner,"input",new[]{pack,pack});filter.Invoke(system,new object[]{f.Owner,true,false});True(f.Owner.input[0].jmp);True(f.Owner.input[0].thrw);
    }
    private static void DarknessBodyPoseNative()
    {
        var graphics=Bare<PlayerGraphics>();graphics.drawPositions=new Vector2[2,2];for(int i=0;i<2;i++)for(int j=0;j<2;j++)graphics.drawPositions[i,j]=new Vector2(10,20-i*20);
        graphics.head=Bare<GenericBodyPart>();graphics.head.pos=graphics.head.lastPos=new Vector2(12,25);
        var method=Plugin.GetType("TheRadiance.DarknessShiver",true).GetMethod("Draw",Hidden);True(method!=null,"whole sprite shiver has not been replaced by local body pose");
        Action draw=()=>{Near(11,graphics.drawPositions[0,0].x);Near(9.65,graphics.drawPositions[1,0].x);Near(11.3,graphics.head.pos.x);throw new InvalidOperationException("draw failure");};
        try{method.Invoke(null,new object[]{graphics,1d,draw});}catch(System.Reflection.TargetInvocationException e) when(e.InnerException is InvalidOperationException){}
        Near(10,graphics.drawPositions[0,0].x);Near(10,graphics.drawPositions[1,0].x);Near(12,graphics.head.pos.x);Near(12,graphics.head.lastPos.x);
    }
}
