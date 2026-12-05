using System;
using UnityEngine;
internal static partial class Program
{
    private static void DarknessTeleportNextPressNative()
    {
        var f=new Fixture();OpenRoom(f.Room);Pair(f.Owner);
        object system=NewTeleportSystem(),faith=NewFaith(40);Set(system,"WeaknessProfile",ProfileProvider(3));Set(system,"cooldown",0d);
        TeleportTick(system,f.Owner,faith,true,true,true,Vector2.right);DrawMarker(TeleportMarker(f.Room),f.Room);
        TeleportTick(system,f.Owner,faith,true,true,false,Vector2.right);
        for(int i=0;i<10;i++)TeleportTick(system,f.Owner,faith,true,true,false,Vector2.right);
        Near(220,f.Owner.mainBodyChunk.pos.x);
        TeleportTick(system,f.Owner,faith,true,true,true,Vector2.right);
        var marker=TeleportMarker(f.Room);True(marker!=null,"next physical press was swallowed after dark preparation");DrawMarker(marker,f.Room);
        TeleportTick(system,f.Owner,faith,true,true,false,Vector2.right);
        for(int i=0;i<10;i++)TeleportTick(system,f.Owner,faith,true,true,false,Vector2.right);
        Near(340,f.Owner.mainBodyChunk.pos.x);Near(22.5,FaithLeft(faith));
    }
    private static void DarknessTeleportInactiveControlsNative()
    {
        var f=new Fixture();OpenRoom(f.Room);Pair(f.Owner);object system=NewTeleportSystem(),faith=NewFaith(40);
        Set(system,"WeaknessProfile",ProfileProvider(3));
        TeleportTick(system,f.Owner,faith,true,true,true,Vector2.right);DrawMarker(TeleportMarker(f.Room),f.Room);
        TeleportTick(system,f.Owner,faith,true,true,false,Vector2.right);
        for(int i=0;i<12;i++)TeleportTick(system,f.Owner,faith,true,false,false,Vector2.right);
        Near(100,f.Owner.mainBodyChunk.pos.x);Near(40,FaithLeft(faith));
    }
    private static void DarknessTeleportHeldDuringPreparationNative()
    {
        var f=new Fixture();OpenRoom(f.Room);Pair(f.Owner);object system=NewTeleportSystem(),faith=NewFaith(40);
        Set(system,"WeaknessProfile",ProfileProvider(3));Set(system,"cooldown",0d);
        TeleportTick(system,f.Owner,faith,true,true,true,Vector2.right);DrawMarker(TeleportMarker(f.Room),f.Room);
        TeleportTick(system,f.Owner,faith,true,true,false,Vector2.right);
        for(int i=0;i<10;i++)TeleportTick(system,f.Owner,faith,true,true,true,Vector2.right);
        Near(220,f.Owner.mainBodyChunk.pos.x);
        TeleportTick(system,f.Owner,faith,true,true,true,Vector2.right);
        True(TeleportMarker(f.Room)!=null,"held second press during preparation was lost");
    }    private static void DarknessFlightRuntimeNative()
    {
        var f=new Fixture();f.Owner.room.game.GetStorySession.saveState.deathPersistentSaveData.karma=0;object system=DarkSystem(f,out var cfg);var type=system.GetType();
        var flying=Activator.CreateInstance(Plugin.GetType("TheRadiance.FlightState",true),true);var ft=flying.GetType();
        Action<bool,bool> tick=(active,support)=>type.GetMethod("Tick",Hidden).Invoke(system,new[]{(object)f.Owner,.025d,active,support,flying});
        Action start=()=>ft.GetMethod("UpdateToggle",Hidden).Invoke(flying,new object[]{true,true,true,true,true});
        Func<bool> isFlying=()=> (bool)ft.GetProperty("IsFlying",Hidden).GetValue(flying);
        start();for(int i=0;i<100;i++)tick(false,false);True(isFlying(),"paused runtime consumed flight");
        for(int i=0;i<24;i++)tick(true,false);
        ft.GetMethod("Cancel",Hidden).Invoke(flying,null);start();for(int i=0;i<24;i++)tick(true,false);
        False(isFlying());False((bool)type.GetMethod("CanFly",Hidden).Invoke(system,new object[]{f.Owner}));
        for(int i=0;i<15;i++)tick(true,true);False((bool)type.GetMethod("CanFly",Hidden).Invoke(system,new object[]{f.Owner}));
        tick(true,true);True((bool)type.GetMethod("CanFly",Hidden).Invoke(system,new object[]{f.Owner}));
    }
}
