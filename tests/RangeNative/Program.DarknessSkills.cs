using System;
using System.Linq;
using System.Linq.Expressions;
using UnityEngine;
internal static partial class Program
{
    private static object TrialProfile(int tier)=>Plugin.GetType("TheRadiance.DarknessProfile",true).GetMethod("Trial",Hidden).Invoke(null,new object[]{tier});
    private static object WeakState(Fixture f,string intent)
    {
        var s=Activator.CreateInstance(Plugin.GetType("TheRadiance.SkillPlayerState",true),true);
        Set(s,"Cast",Enum.Parse(Plugin.GetType("TheRadiance.SkillIntent",true),intent));Set(s,"CastRoom",f.Room);Set(s,"Weakness",TrialProfile(3));return s;
    }
    private static void ConfigureDarkSkills(TheRadiance.Plugin p)
    {
        SetConfig(p,"orbCost",6d);SetConfig(p,"orbCooldown",1.5d);SetConfig(p,"orbDamage",10f);SetConfig(p,"orbRadius",100f);SetConfig(p,"orbSpeed",12f);SetConfig(p,"orbLifetime",4d);
        SetConfig(p,"spikesCost",8d);SetConfig(p,"spikesCooldown",2d);SetConfig(p,"spikesDamage",10f);SetConfig(p,"maxSpikeAnchors",24);SetConfig(p,"spikeSpacing",40f);SetConfig(p,"spikeHeight",100f);SetConfig(p,"spikeActiveTicks",8);SetConfig(p,"spikesTelegraph",.3d);
        SetConfig(p,"rainCost",10d);SetConfig(p,"rainCooldown",3d);SetConfig(p,"rainDamage",10f);SetConfig(p,"rainLanes",256);SetConfig(p,"rainLaneSpacing",0f);SetConfig(p,"maxRainLanes",256);SetConfig(p,"rainWidth",8f);SetConfig(p,"rainTravel",1.5d);SetConfig(p,"rainSwordRotate180",false);SetConfig(p,"rainTelegraph",.4d);
    }
    private static void DarknessQueuedOrbNative()
    {
        var f=new Fixture();f.Owner.room.game.GetStorySession.saveState.deathPersistentSaveData.karma=0;ClearTiles(f.Room);f.Owner.SlugCatClass=new SlugcatStats.Name("Radiance");f.InstallSwordCallbacks();
        var target=Creature(f.Room,180,100);f.Room.abstractRoom.creatures.Add(target.abstractCreature);
        var plugin=Bare<TheRadiance.Plugin>();InitSkillDispatchPlugin(plugin,f);ConfigureDarkSkills(plugin);var env=DarkSystem(f,out var cfg);Set(plugin,"darkness",env);
        var state=Activator.CreateInstance(Plugin.GetType("TheRadiance.SkillPlayerState",true),true);var faith=NewFaith(20);
        var input=Activator.CreateInstance(Plugin.GetType("TheRadiance.SkillInputResult",true));Set(input,"Intent",Enum.Parse(Plugin.GetType("TheRadiance.SkillIntent",true),"Orb"));
        typeof(TheRadiance.Plugin).GetMethod("BeginSkill",Hidden).Invoke(plugin,new[]{(object)f.Owner,faith,state,input});
        Near(.24,(double)state.GetType().GetField("CastRemaining",Hidden).GetValue(state));Near(20,FaithLeft(faith));
        cfg.Bind("DarknessWeakness","TestDarkness",-1d).Value=0;
        var flying=Activator.CreateInstance(Plugin.GetType("TheRadiance.FlightState",true),true);
        for(int i=0;i<12;i++)env.GetType().GetMethod("Tick",Hidden).Invoke(env,new[]{(object)f.Owner,.025d,true,false,flying});
        bool ready=(bool)state.GetType().GetMethod("AdvanceCast",Hidden).Invoke(state,new[]{(object)0d,TrialProfile(0)});
        True(ready,"immunity did not remove only the remaining darkness windup");Near(0,(double)state.GetType().GetField("CastRemaining",Hidden).GetValue(state));
        typeof(TheRadiance.Plugin).GetMethod("ResolveSkill",Hidden).Invoke(plugin,new[]{(object)f.Owner,faith,state});
        Near(14,FaithLeft(faith));var orb=f.Room.updateList.First(o=>o.GetType().Name=="HomingOrb");Near(10,(float)orb.GetType().GetField("damage",Hidden).GetValue(orb));
    }
    private static void DarknessAreaSkillsNative()
    {
        foreach(string intent in new[]{"GroundSpikes","SwordRain"})
        {
            var f=new Fixture();ClearTiles(f.Room);f.Owner.SlugCatClass=new SlugcatStats.Name("Radiance");for(int x=0;x<f.Room.TileWidth;x++)f.Room.Tiles[x,0].Terrain=Room.Tile.TerrainType.Solid;
            var p=Bare<TheRadiance.Plugin>();InitSkillDispatchPlugin(p,f);ConfigureDarkSkills(p);var faith=NewFaith(100);var state=WeakState(f,intent);
            typeof(TheRadiance.Plugin).GetMethod("ResolveSkill",Hidden).Invoke(p,new[]{(object)f.Owner,faith,state});
            Near(intent=="GroundSpikes"?86:82.5,FaithLeft(faith));
            var effect=f.Room.updateList.First(o=>o.GetType().Name==(intent=="GroundSpikes"?"GroundSpikesEffect":"SwordRainEffect"));Near(5.5,(float)effect.GetType().GetField("damage",Hidden).GetValue(effect));
        }
    }
    private static Delegate ProfileProvider(int tier)
    {
        var type=Plugin.GetType("TheRadiance.DarknessProfile",true);var arg=Expression.Parameter(typeof(Player));
        return Expression.Lambda(typeof(Func<,>).MakeGenericType(typeof(Player),type),Expression.Call(type.GetMethod("Trial",Hidden),Expression.Constant(tier)),arg).Compile();
    }
    private static void DarknessTeleportNative()
    {
        SkillAudioCallProbe.Reset(true);var f=new Fixture();OpenRoom(f.Room);Pair(f.Owner);object system=NewTeleportSystem(),faith=NewFaith(20);Set(system,"WeaknessProfile",ProfileProvider(3));
        TeleportTick(system,f.Owner,faith,true,true,true,new Vector2(1,0));DrawMarker(TeleportMarker(f.Room),f.Room);
        TeleportTick(system,f.Owner,faith,true,true,false,new Vector2(1,0));Near(100,f.Owner.mainBodyChunk.pos.x);Near(20,FaithLeft(faith));
        Set(system,"WeaknessProfile",ProfileProvider(0));
        TeleportTick(system,f.Owner,faith,true,true,false,Vector2.zero);
        Near(220,f.Owner.mainBodyChunk.pos.x);Near(15,FaithLeft(faith));
        for(int i=0;i<9;i++)TeleportTick(system,f.Owner,faith,true,true,false,Vector2.zero);
        Near(220,f.Owner.mainBodyChunk.pos.x);Near(15,FaithLeft(faith));Equal(1,CountSkillAudioName("PlayerAppear"));

        var releaseFixture=new Fixture();OpenRoom(releaseFixture.Room);Pair(releaseFixture.Owner);
        object releaseSystem=NewTeleportSystem(),releaseFaith=NewFaith(20);Set(releaseSystem,"WeaknessProfile",ProfileProvider(3));
        TeleportTick(releaseSystem,releaseFixture.Owner,releaseFaith,true,true,true,Vector2.right);DrawMarker(TeleportMarker(releaseFixture.Room),releaseFixture.Room);
        Set(releaseSystem,"WeaknessProfile",ProfileProvider(0));
        TeleportTick(releaseSystem,releaseFixture.Owner,releaseFaith,true,true,false,Vector2.right);
        Near(220,releaseFixture.Owner.mainBodyChunk.pos.x);Near(15,FaithLeft(releaseFaith));
        var darknessFixture=new Fixture();OpenRoom(darknessFixture.Room);Pair(darknessFixture.Owner);
        var boundLizard=Make<Lizard>(darknessFixture.Room,280,100);
        boundLizard.tongue=Bare<LizardTongue>();boundLizard.tongue.lizard=boundLizard;
        boundLizard.tongue.attached=darknessFixture.Owner.mainBodyChunk;boundLizard.tongue.state=LizardTongue.State.Attatched;
        darknessFixture.Room.updateList.Add(boundLizard);
        var darknessSystem=NewTeleportSystem();Set(darknessSystem,"WeaknessProfile",ProfileProvider(3));
        object darknessFaith=NewFaith(20);
        TeleportTick(darknessSystem,darknessFixture.Owner,darknessFaith,true,true,true,Vector2.right);
        DrawMarker(TeleportMarker(darknessFixture.Room),darknessFixture.Room);
        TeleportTick(darknessSystem,darknessFixture.Owner,darknessFaith,true,true,false,Vector2.right);
        for(int i=0;i<10;i++)TeleportTick(darknessSystem,darknessFixture.Owner,darknessFaith,true,true,false,Vector2.zero);
        True(boundLizard.tongue.state==LizardTongue.State.Retracting&&boundLizard.tongue.attached==null);
        Equal(1,darknessFixture.Room.updateList.FindAll(item=>item.GetType().Name=="TeleportGoldParticles").Count);
        Near(11.25,FaithLeft(darknessFaith));
    }
    private static void DarknessPlagueNative()
    {
        var f=new Fixture();var target=(RangeCreature)Creature(f.Room,180,100);f.SkillHit(target);
        var host=f.Hosts[target.abstractCreature];var state=host.GetType().GetField("State",Hidden).GetValue(host);
        double multiplier=(double)Convert.ChangeType(state.GetType().GetProperty("DamageMultiplier",Hidden).GetValue(state),typeof(double));
        Set(f.Plague,"OwnerDamageMultiplier",(Func<Player,float>)(_=>.5f));
        f.Plague.GetType().GetMethod("DamagePulse",Hidden).Invoke(f.Plague,new[]{host,(object)target});Near(.25*multiplier*.5,target.LastDamage);
        int before=target.AcceptedHits;Set(f.Plague,"OwnerDamageMultiplier",(Func<Player,float>)(_=>0f));
        f.Plague.GetType().GetMethod("DamagePulse",Hidden).Invoke(f.Plague,new[]{host,(object)target});Equal(before,target.AcceptedHits);
    }
}
