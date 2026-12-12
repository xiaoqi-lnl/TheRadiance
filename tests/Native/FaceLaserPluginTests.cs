using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Serialization;
using System.Security;
using BepInEx.Configuration;
using BepInEx.Logging;
using HUD;
using UnityEngine;

// Calls the actual Plugin.PlayerUpdate chain. Only the physical keyboard boundary
// and vanilla's orig_Update callback are controlled by this native fixture.
internal static class FaceLaserPluginTests
{
    private const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly Type Plugin = typeof(TheRadiance.Plugin);
    private static readonly Type LaserState = Plugin.Assembly.GetType("TheRadiance.FaceLaserState", true);
    private static readonly Type SwordState = Plugin.Assembly.GetType("TheRadiance.SwordAttackState", true);

    internal static void HeldIGroundSkillsRepeatThroughPlayerUpdate()
    {
        var boundary=Plugin.Assembly.GetType("TheRadiance.FaceLaserInput",true);
        var reader=boundary.GetField("Reader",All);var old=(Func<KeyCode,bool>)reader.GetValue(null);
        var throwReleaseReader=boundary.GetField("ThrowReleaseReader",All);object oldThrowRelease=throwReleaseReader.GetValue(null);bool frozenThrowReleaseObserved=false;bool held=true,lHeld=false;
        var physical=Plugin.GetProperty("PhysicalThrowOverride",All);object oldPhysical=physical.GetValue(null);bool physicalThrow=false;
        physical.SetValue(null,new Func<Player,bool>(_=>physicalThrow));
        reader.SetValue(null,new Func<KeyCode,bool>(key=>(key==KeyCode.I&&held)||(key==KeyCode.L&&lHeld)));
        try
        {
            var spikes=new Fixture(60);
            spikes.Update(false,0,directionY:1);
            Check(spikes.SkillCast=="GroundSpikes"&&spikes.WarningCount==1,"up+I did not enter the real GroundSpikes warning");
            Near(60,spikes.Faith);
            for(int tick=0;tick<12;tick++)spikes.Update(false,0,directionY:1);
            Check(spikes.SkillEffectCount("GroundSpikesEffect")==1&&spikes.WarningCount==0&&!spikes.SkillWarningActive&&spikes.DestroyedWarningCount==1,$"first spike did not resolve and clear its warning: cast={spikes.SkillCast} effects={spikes.SkillEffectCount("GroundSpikesEffect")} warnings={spikes.WarningCount} faith={spikes.Faith} cooldown={spikes.SpikesCooldown}");
            Near(52,spikes.Faith);Near(2,spikes.SpikesCooldown);
            for(int tick=0;tick<79;tick++)spikes.Update(false,0,directionY:1);
            Check(spikes.WarningCount==0&&spikes.SkillEffectCount("GroundSpikesEffect")==1,"spike repeat warning began before cooldown boundary");
            Near(52,spikes.Faith);
            spikes.Update(false,0,directionY:1);
            Check(spikes.WarningCount==0&&spikes.SkillEffectCount("GroundSpikesEffect")==1,"spike repeat began before the existing cooldown reached zero");
            spikes.Update(false,0,directionY:1);
            Check(spikes.SkillCast=="GroundSpikes"&&spikes.WarningCount==1,"held up+I did not begin the second warning at the first ready tick");
            Near(52,spikes.Faith);
            for(int tick=0;tick<12;tick++)spikes.Update(false,0,directionY:1);
            Check(spikes.SkillEffectCount("GroundSpikesEffect")==2&&spikes.WarningCount==0,"second spike did not use the real resolve path");Near(44,spikes.Faith);

            var rain=new Fixture(60);
            rain.Update(false,0,directionY:-1);
            Check(rain.SkillCast=="SwordRain"&&rain.WarningCount==1,"down+I did not enter the real SwordRain warning");Near(60,rain.Faith);
            for(int tick=0;tick<16;tick++)rain.Update(false,0,directionY:-1);
            Check(rain.SkillEffectCount("SwordRainEffect")==1&&rain.WarningCount==0&&!rain.SkillWarningActive&&rain.DestroyedWarningCount==1,"first rain did not resolve and destroy warning");Near(50,rain.Faith);Near(3,rain.RainCooldown);
            for(int tick=0;tick<119;tick++)rain.Update(false,0,directionY:-1);
            Check(rain.WarningCount==0&&rain.SkillEffectCount("SwordRainEffect")==1,"rain repeat warning began before cooldown boundary");Near(50,rain.Faith);
            rain.Update(false,0,directionY:-1);
            Check(rain.WarningCount==0&&rain.SkillEffectCount("SwordRainEffect")==1,"rain repeat began before the existing cooldown reached zero");
            rain.Update(false,0,directionY:-1);
            Check(rain.SkillCast=="SwordRain"&&rain.WarningCount==1,"held down+I did not begin the second warning at the first ready tick");Near(50,rain.Faith);
            for(int tick=0;tick<16;tick++)rain.Update(false,0,directionY:-1);
            Check(rain.SkillEffectCount("SwordRainEffect")==2&&rain.WarningCount==0,"second rain did not use the real resolve path");Near(40,rain.Faith);

            var interrupted=new Fixture(60);interrupted.Update(false,0,directionY:1);for(int tick=0;tick<12;tick++)interrupted.Update(false,0,directionY:1);
            interrupted.Update(false,0,directionY:0);interrupted.Update(false,0,directionY:-1);interrupted.Update(false,0,directionY:1);
            for(int tick=0;tick<100;tick++)interrupted.Update(false,0,directionY:1);
            Check(interrupted.SkillEffectCount("GroundSpikesEffect")==1&&interrupted.SkillEffectCount("SwordRainEffect")==0&&interrupted.WarningCount==0,"releasing/changing I direction resumed or switched the old stream");Near(52,interrupted.Faith);

            var lTakeover=new Fixture(60);lTakeover.Update(false,0,directionY:1);for(int tick=0;tick<12;tick++)lTakeover.Update(false,0,directionY:1);
            lHeld=true;lTakeover.Update(false,1,directionY:1);Check(lTakeover.LaserPhase=="Telegraph","fresh L press did not retain its real laser selection while I stream was held");
            for(int tick=0;tick<100;tick++)lTakeover.Update(false,1,directionY:1);
            Check(lTakeover.SkillEffectCount("GroundSpikesEffect")==1,"L takeover allowed the old held-I stream to resume");lHeld=false;

            void PauseThrowRequiresRelease(Fixture paused,int directionY,int windupTicks,string effectName,double expectedAfterSkill,string skillName)
            {
                held=true;physicalThrow=false;paused.AddSwordTarget();paused.Update(false,0,directionY:directionY);
                for(int tick=0;tick<windupTicks;tick++)paused.Update(false,0,directionY:directionY);
                Check(paused.SkillEffectCount(effectName)==1,$"{skillName} precondition failed to resolve exactly once");Near(expectedAfterSkill,paused.Faith);
                paused.SetPaused(true);throwReleaseReader.SetValue(null,new Func<Player,bool>(_=>frozenThrowReleaseObserved));
                paused.RunPausedGameUpdate(keyDown:true,observedKey:KeyCode.I);
                physicalThrow=true;paused.RunPausedGameUpdate(keyDown:true,observedKey:KeyCode.I);
                physicalThrow=false;frozenThrowReleaseObserved=true;paused.RunPausedGameUpdate(keyDown:true,observedKey:KeyCode.I);
                physicalThrow=true;frozenThrowReleaseObserved=false;paused.RunPausedGameUpdate(keyDown:true,observedKey:KeyCode.I);paused.SetPaused(false);
                for(int tick=0;tick<100;tick++)paused.Update(true,0,directionY:directionY);
                Check(paused.SkillEffectCount(effectName)==1&&paused.WarningCount==0,$"{skillName} resumed from frozen I context into another cast");
                Check(paused.SwordCount==0&&paused.ThrowLocked,$"late frozen Throw escaped release lock after {skillName} (swords={paused.SwordCount}, locked={paused.ThrowLocked})");Near(expectedAfterSkill,paused.Faith);
                physicalThrow=false;paused.Update(false,0,physicalThrowReleased:true,directionY:directionY);
                physicalThrow=true;paused.Update(true,0,directionY:directionY);
                Check(paused.SwordCount==3&&!paused.ThrowLocked,$"actual Throw release/repress after {skillName} expected one tier-10 three-sword volley (swords={paused.SwordCount}, locked={paused.ThrowLocked}, faith={paused.Faith})");Near(expectedAfterSkill-2,paused.Faith);
                held=false;physicalThrow=false;paused.Update(false,0,physicalThrowReleased:true,directionY:0);
                for(int tick=0;tick<12;tick++)paused.Update(false,0,directionY:0);
                paused.SetPaused(true);paused.RunPausedGameUpdate(keyDown:false,observedKey:KeyCode.I);
                physicalThrow=true;paused.RunPausedGameUpdate(keyDown:false,observedKey:KeyCode.I);paused.SetPaused(false);
                paused.Update(true,0,directionY:0);
                Check(paused.SwordCount==6&&!paused.ThrowLocked,$"released I context contaminated the next pause/ordinary Throw after {skillName} (swords={paused.SwordCount}, locked={paused.ThrowLocked})");Near(expectedAfterSkill-4,paused.Faith);
            }
            PauseThrowRequiresRelease(new Fixture(60),1,12,"GroundSpikesEffect",52,"GroundSpikes");
            PauseThrowRequiresRelease(new Fixture(60),-1,16,"SwordRainEffect",50,"SwordRain");
            void PauseWithoutThrowThenActivePress(Fixture paused)
            {
                held=true;physicalThrow=false;paused.AddSwordTarget();paused.Update(false,0,directionY:1);
                for(int tick=0;tick<12;tick++)paused.Update(false,0,directionY:1);
                paused.SetPaused(true);throwReleaseReader.SetValue(null,new Func<Player,bool>(_=>frozenThrowReleaseObserved));
                paused.RunPausedGameUpdate(keyDown:true,observedKey:KeyCode.I);paused.RunPausedGameUpdate(keyDown:true,observedKey:KeyCode.I);paused.SetPaused(false);
                for(int tick=0;tick<100;tick++)paused.Update(false,0,directionY:1);
                Check(paused.SkillEffectCount("GroundSpikesEffect")==1&&paused.SwordCount==0&&!paused.ThrowLocked,"a pause with no Throw queued or blocked an unrelated attack");Near(52,paused.Faith);
                physicalThrow=true;paused.Update(true,0,directionY:1);
                Check(paused.SwordCount==3&&!paused.ThrowLocked,$"new active Throw after a no-Throw pause failed (swords={paused.SwordCount}, locked={paused.ThrowLocked})");Near(50,paused.Faith);
                held=false;physicalThrow=false;paused.Update(false,0,physicalThrowReleased:true,directionY:0);
            }
            PauseWithoutThrowThenActivePress(new Fixture(60));
            held=true;physicalThrow=false;

            var stunned=new Fixture(60);stunned.Update(false,0,directionY:1);stunned.SetStunned(true);stunned.Update(false,0,directionY:1);
            stunned.SetStunned(false);for(int tick=0;tick<100;tick++)stunned.Update(false,0,directionY:1);
            Check(stunned.SkillEffectCount("GroundSpikesEffect")==0&&stunned.WarningCount==0&&stunned.SkillCast=="None","lost control let an I warning resolve or queue");Near(60,stunned.Faith);

            var low=new Fixture(60);low.Update(false,0,directionY:1);for(int tick=0;tick<12;tick++)low.Update(false,0,directionY:1);
            Check(low.SpendFaith(49),"could not lower balance below spike repeat cost");for(int tick=0;tick<100;tick++)low.Update(false,0,directionY:1);
            Check(low.SkillEffectCount("GroundSpikesEffect")==1&&low.WarningCount==0,"low-faith I repeat started a warning");Near(3,low.Faith);
            low.RecoverFaith(20);for(int tick=0;tick<20;tick++)low.Update(false,0,directionY:1);
            Check(low.SkillEffectCount("GroundSpikesEffect")==1&&low.WarningCount==0,"faith recovery restarted a held rejected I stream");Near(23,low.Faith);
            held=false;low.Update(false,0,directionY:0);held=true;low.Update(false,0,directionY:1);
            Check(low.SkillCast=="GroundSpikes"&&low.WarningCount==1,"real I release/repress did not allow a new paid warning");Near(23,low.Faith);

            held=false;spikes.Update(false,0,directionY:1);rain.Update(false,0,directionY:-1);
            for(int tick=0;tick<130;tick++){spikes.Update(false,0,directionY:1);rain.Update(false,0,directionY:-1);}
            Check(spikes.SkillEffectCount("GroundSpikesEffect")==2&&rain.SkillEffectCount("SwordRainEffect")==2,"release failed to stop subsequent I streams");
        }
        finally { reader.SetValue(null,old);physical.SetValue(null,oldPhysical);throwReleaseReader.SetValue(null,oldThrowRelease); }
    }

    internal static void CombatFeedbackHitsAndParticles()
    {
        var audio=typeof(TheRadiance.SkillAudio);
        var custom=audio.GetField("CustomHitRequest",All);
        var native=audio.GetField("NativeHitRequest",All);
        object oldCustom=custom.GetValue(null),oldNative=native.GetValue(null);
        var customCalls=new List<(TheRadiance.SkillSoundEvent Event,Room Room,Vector2 Position)>();
        var nativeCalls=new List<(SoundID Id,Room Room,Vector2 Position,float Volume,float Pitch)>();
        custom.SetValue(null,new Action<TheRadiance.SkillSoundEvent,Room,Vector2>((evt,room,pos)=>customCalls.Add((evt,room,pos))));
        native.SetValue(null,new Action<SoundID,Room,Vector2,float,float>((id,room,pos,volume,pitch)=>nativeCalls.Add((id,room,pos,volume,pitch))));
        try
        {
            object Plague(Fixture f)=>Plugin.GetField("plague",All).GetValue(f.PluginInstance);
            object Effect(string name,params object[] args)=>Activator.CreateInstance(Plugin.Assembly.GetType("TheRadiance."+name,true),All,null,args,null);
            FeedbackProbeCreature Target(Fixture f)
            {
                var c=f.AddTarget(210);
                Set(c,"bodyChunks",new[]{new BodyChunk(c,0,new Vector2(210,100),5f,1f),new BodyChunk(c,1,new Vector2(211,101),5f,1f)});
                return c;
            }
            UpdatableAndDeletable Fire(Fixture f, out UpdatableAndDeletable cloud, bool twice=false, float damage=.01f)
            {
                var laser=(UpdatableAndDeletable)Effect("FaceLaser",f.Player,1,0);
                f.Player.room.AddObject(laser);
                UpdatableAndDeletable captured=null;
                int spawned=0;
                laser.GetType().GetField("TrackParticles",All).SetValue(laser,new Action<UpdatableAndDeletable>(item=>{captured=item;spawned++;}));
                var fire=laser.GetType().GetMethod("Fire",All);
                object[] args={new Vector2(100,100),damage,8f,Plague(f)};
                fire.Invoke(laser,args);
                if(twice)fire.Invoke(laser,args);
                Check(spawned==1,"one fired laser must create one particle cloud");
                cloud=captured;
                return laser;
            }

            var lf=new Fixture(20);var target=Target(lf);
            Fire(lf,out var cloud,true);
            Check(target.AcceptedHits==1&&customCalls.Count==1&&nativeCalls.Count==0,"laser hit feedback duplicated or missing");
            Check(customCalls[0].Event==TheRadiance.SkillSoundEvent.LaserHit&&customCalls[0].Room==lf.Player.room,"incorrect laser event/room");
            Near(210,customCalls[0].Position.x);Near(100,customCalls[0].Position.y);
            var cloudType=cloud.GetType();
            var particles=(Array)cloudType.GetField("particles",All).GetValue(cloud);
            Check(particles.Length==64,"laser particle count must be exactly 64");
            float min=float.MaxValue,max=float.MinValue;
            foreach(object particle in particles)
            {
                Vector2 start=(Vector2)particle.GetType().GetField("Start",All).GetValue(particle);
                float transverse=Math.Abs(start.y-100);
                Check(transverse>=3&&transverse<=12&&start.x>=100&&start.x<=600,"particle off visible ray");
                min=Math.Min(min,start.x);max=Math.Max(max,start.x);
                int life=(int)particle.GetType().GetField("Life",All).GetValue(particle);
                Check(life>=10&&life<=22,"particle lifetime outside budget");
            }
            Check(min<125&&max>575,"particles did not cover near and far ends");
            var age=cloudType.GetField("age",All);
            Set(lf.Player.room.game,"paused",true);cloud.Update(false);
            Check((int)age.GetValue(cloud)==0,"paused particles advanced");
            Set(lf.Player.room.game,"paused",false);cloud.Update(false);
            Check((int)age.GetValue(cloud)==1,"active particles did not advance");
            for(int i=1;i<22;i++)cloud.Update(false);
            Check(cloud.slatedForDeletetion,"particle cloud outlived its maximum lifetime");

            var empty=new Fixture(20);var protectedTarget=Target(empty);
            Set(protectedTarget,"canBeHitByWeapons",false);
            var warning=(UpdatableAndDeletable)Effect("FaceLaser",empty.Player,1,0);
            empty.Player.room.AddObject(warning);
            warning.GetType().GetField("TrackParticles",All).SetValue(warning,new Action<UpdatableAndDeletable>(_=>{throw new Exception("warning/cancel spawned particles");}));
            warning.GetType().GetMethod("Cancel",All).Invoke(warning,null);
            Check(customCalls.Count==1&&nativeCalls.Count==0,"warning/cancel emitted hit audio");
            Fire(empty,out var emptyCloud);
            Check(emptyCloud!=null&&protectedTarget.AcceptedHits==0&&customCalls.Count==1&&nativeCalls.Count==0,"empty/protected laser emitted hit audio or lacked particles");

            var sf=new Fixture(20);var spikeTarget=Target(sf);
            var spikes=(UpdatableAndDeletable)Effect("GroundSpikesEffect",sf.Player,.01f,30,20f,130f,2,Plague(sf));
            sf.Player.room.AddObject(spikes);
            spikes.Update(false);spikes.Update(false);
            Check(spikeTarget.AcceptedHits==1&&nativeCalls.Count==1,"spike hit feedback duplicated or missing");

            var rf=new Fixture(20);var rainTarget=Target(rf);
            var rain=(UpdatableAndDeletable)Effect("SwordRainEffect",rf.Player,.01f,10,20f,.1d,Plague(rf));
            rf.Player.room.AddObject(rain);
            for(int i=0;i<4;i++)rain.Update(false);
            Check(rainTarget.AcceptedHits==1&&nativeCalls.Count==2&&customCalls.Count==1,"rain hit feedback duplicated or missing");
            for(int i=0;i<nativeCalls.Count;i++)
            {
                var call=nativeCalls[i];
                Check(call.Id==SoundID.Spear_Stick_In_Creature&&call.Room==(i==0?sf.Player.room:rf.Player.room),"incorrect native hit sound/room");
                Near(210,call.Position.x);Near(100,call.Position.y);
                Near(.6,call.Volume);Near(1,call.Pitch);
            }

            // Capture the pre-damage position even when lethal Violence moves the body;
            // a failed audio request must not prevent a later target on the same beam.
            var fatal=new Fixture(20);var first=Target(fatal);var second=fatal.AddTarget(350);
            first.MoveChunkOnDeath=true;
            custom.SetValue(null,new Action<TheRadiance.SkillSoundEvent,Room,Vector2>((evt,room,pos)=>{
                customCalls.Add((evt,room,pos));throw new InvalidOperationException("test-only audio dispatch failure");
            }));
            Fire(fatal,out var fatalCloud,damage:1f);
            Check(first.dead&&second.dead&&first.AcceptedHits==1&&second.AcceptedHits==1,"audio failure prevented lethal damage or another target hit");
            Check(customCalls.Count==3&&fatalCloud!=null,"lethal hits did not request one sound each");
            Near(210,customCalls[1].Position.x);Near(100,customCalls[1].Position.y);
            Near(350,customCalls[2].Position.x);Near(100,customCalls[2].Position.y);
        }
        finally { custom.SetValue(null,oldCustom);native.SetValue(null,oldNative); }
    }

    internal static void DamageDiagnosticSnapshotsAreBounded()
    {
        var input=Plugin.Assembly.GetType("TheRadiance.FaceLaserInput",true);
        var reader=input.GetField("Reader",All);var oldReader=reader.GetValue(null);
        var conflict=input.GetField("ThrowConflictReader",All);var oldConflict=conflict.GetValue(null);
        var physical=Plugin.GetProperty("PhysicalThrowOverride",All);var oldPhysical=physical.GetValue(null);
        bool laserHeld=false,throwHeld=false;
        var messages=new List<string>();var log=new ManualLogSource("DamageDiagTests");
        log.LogEvent+=(_,e)=>{string message=e.Data.ToString();if(message.StartsWith("[DamageDiag]"))messages.Add(message);};
        reader.SetValue(null,new Func<KeyCode,bool>(key=>key==KeyCode.L&&laserHeld));
        physical.SetValue(null,new Func<Player,bool>(_=>throwHeld));
        try
        {
            string directory=System.IO.Path.GetFullPath("artifacts/damage-downrank/fixture");
            var f=new Fixture(100,configDirectory:directory);Set(f.PluginInstance,"Logger",log);
            var save=f.Player.room.game.GetStorySession.saveState;
            var hooks=Plugin.Assembly.GetType("TheRadiance.DivineProgression",true);
            On.SaveState.orig_SessionEnded nativeDeath=(_,__,___,____)=>{};
            hooks.GetMethod("SessionEnded",All).Invoke(null,new object[]{nativeDeath,save,f.Player.room.game,false,false});
            f.Update(false,0);f.Update(false,0);
            Check(messages.Count==1,"expected exactly one initial diagnostic");
            Check(messages[0].Contains("event=spawn")&&messages[0].Contains("rawKarma=9")&&messages[0].Contains("deathTerminal=8")&&messages[0].Contains("tier=9")&&messages[0].Contains("learnedStage=10")&&messages[0].Contains("hudRaw=unknown"),"initial snapshot omitted or confused rank authorities: "+messages[0]);
            laserHeld=true;f.Update(false,1);laserHeld=false;
            for(int i=0;i<55;i++)f.Update(false,1);
            laserHeld=true;f.Update(false,1);laserHeld=false;
            for(int i=0;i<10;i++)f.Update(false,1);
            Check(f.LaserPhase=="Flash","second laser did not fire in bounded diagnostic fixture");
            f.AddSwordTarget();for(int i=0;i<10;i++)f.Update(false,0);
            throwHeld=true;for(int i=0;i<35;i++)f.Update(true,0);
            Check(f.SwordCount>=4,"repeated successful volleys were not exercised");
            Check(messages.Count==3,"diagnostic repeated per frame, cast, or volley shot: "+messages.Count);
            string laser=messages.Find(m=>m.Contains("event=laser"));
            string sword=messages.Find(m=>m.Contains("event=sword"));
            Check(laser!=null&&laser.Contains("configured=10")&&laser.Contains("selectedBase=10")&&laser.Contains("darknessMultiplier=1")&&laser.Contains("inputDamage=10")&&laser.Contains("finalDamage=10"),"laser values were not actual current-tier fire values");
            Check(sword!=null&&sword.Contains("selectedBase=10")&&sword.Contains("darknessMultiplier=1")&&sword.Contains("inputDamage=10")&&sword.Contains("finalDamage=18.888"),"sword diagnostic did not capture actual post-growth launch damage");
        }
        finally{reader.SetValue(null,oldReader);conflict.SetValue(null,oldConflict);physical.SetValue(null,oldPhysical);log.Dispose();}
    }
    internal static void LaserInputGraceThroughPlayerUpdate()
    {
        var boundary=Plugin.Assembly.GetType("TheRadiance.FaceLaserInput",true);
        var reader=boundary.GetField("Reader",All); var oldReader=reader.GetValue(null);
        var conflict=boundary.GetField("ThrowConflictReader",All); var oldConflict=conflict.GetValue(null);
        var release=boundary.GetField("ThrowReleaseReader",All); var oldRelease=release.GetValue(null);
        var physical=Plugin.GetProperty("PhysicalThrowOverride",All); var oldPhysical=physical.GetValue(null);
        Fixture NewFixture(double faith) => new Fixture(faith,configDirectory:"artifacts/laser-input-grace");
        bool down=true;
        reader.SetValue(null,new Func<KeyCode,bool>(key=>key==KeyCode.L&&down));
        physical.SetValue(null,new Func<Player,bool>(_=>false));
        try
        {
            var valid=NewFixture(20);
            valid.Update(false,0); Near(20,valid.Faith); Check(valid.LaserPhase=="Ready","L-first started a warning before direction");
            valid.Update(false,1); Check(valid.LaserPhase=="Telegraph","late direction did not start actual laser warning");
            for(int i=0;i<8;i++)valid.Update(false,-1);
            Check(valid.LaserPhase=="Flash","late laser never reached its fire event"); Near(14,valid.Faith);
            Check(valid.LaserDirectionX==1,"late Laser changed its locked direction");
            for(int i=0;i<50;i++)valid.Update(false,1);
            Near(14,valid.Faith); Check(valid.OrbCount==0,"late Laser became Orb or repeated while held");

            down=false;
            var alternative=NewFixture(20); alternative.Update(false,0);
            Set(alternative.SkillState,"OrbCooldown",1d);
            down=true; alternative.Update(false,0);
            Check(alternative.SkillFeedback==null,"Orb-only cooldown prematurely refused a possible late Laser");
            alternative.Update(false,1);
            Check(alternative.LaserPhase=="Telegraph","Orb cooldown killed an otherwise available late Laser");

            var expensiveOrb=NewFixture(20);
            ((ConfigEntry<double>)Plugin.GetField("orbCost",All).GetValue(expensiveOrb.PluginInstance)).Value=30d;
            expensiveOrb.Update(false,0); expensiveOrb.Update(false,0);
            Check(expensiveOrb.SkillFeedback==null,"unprimed pending choice showed an Orb-only LOW FAITH refusal");
            expensiveOrb.Update(false,1);
            Check(expensiveOrb.LaserPhase=="Telegraph"&&expensiveOrb.SkillFeedback==null,"available late Laser inherited Orb-only refusal");

            var locked=NewFixture(20); locked.Update(false,0);
            var save=locked.Player.room.game.GetStorySession.saveState.deathPersistentSaveData;
            save.karma=2; save.unrecognizedSaveStrings.Clear(); save.unrecognizedSaveStrings.Add("THERADIANCE_SKILL_LEARNING_V1<dpB>0");
            locked.Update(false,1);
            Check(locked.LaserPhase=="Ready","delayed Laser bypassed actual learned status");
            Check(locked.SkillFeedback=="SKILL: 神力4级领悟","delayed learned-status refusal lost its feedback");
            save.karma=9; save.unrecognizedSaveStrings.Clear(); save.unrecognizedSaveStrings.Add("THERADIANCE_SKILL_LEARNING_V1<dpB>10");
            for(int i=0;i<20;i++)locked.Update(false,1);
            Near(20,locked.Faith); Check(locked.LaserPhase=="Ready"&&locked.OrbCount==0,"rejected held press queued a cast after learning recovered");

            var funds=NewFixture(20); funds.Update(false,0); Check(funds.SpendFaith(17),"could not lower pending balance");
            funds.Update(false,1); Check(funds.LaserPhase=="Ready","delayed Laser bypassed actual funds");
            Check(funds.SkillFeedback=="SKILL: LOW FAITH","delayed funds refusal lost its feedback"); Near(3,funds.Faith);

            down=false;
            var cooldown=NewFixture(20); cooldown.Update(false,1); down=true; cooldown.Update(false,1);
            down=false; for(int i=0;i<16;i++)cooldown.Update(false,1);
            Check(cooldown.LaserPhase=="Cooldown","test precondition: Laser cooldown absent");
            down=true; cooldown.Update(false,0); cooldown.Update(false,1);
            Check(cooldown.LaserPhase=="Cooldown","late direction bypassed Laser cooldown while Orb was available");
            Check(cooldown.SkillFeedback=="SKILL: COOLDOWN","late Laser cooldown refusal lost feedback");
            for(int i=0;i<50;i++)cooldown.Update(false,1);
            Near(14,cooldown.Faith); Check(cooldown.OrbCount==0&&cooldown.LaserPhase=="Ready","cooldown refusal queued or fell back to Orb");

            down=false;
            var recovering=NewFixture(20); recovering.Update(false,0); Set(recovering.SkillState,"OrbCooldown",.05d);
            down=true; for(int i=0;i<14;i++)recovering.Update(false,0);
            Check(recovering.OrbCount==0&&recovering.SkillFeedback=="SKILL: RELEASE L","pending Orb buffered cooldown recovery or showed a false refusal reason");

            var conflicting=NewFixture(20); conflicting.Update(false,0);
            conflict.SetValue(null,new Func<Player,KeyCode,bool>((_,key)=>key==KeyCode.L)); conflicting.Update(false,1);
            Check(conflicting.LaserPhase=="Ready"&&conflicting.SkillFeedback=="SKILL: CONFLICT","pending choice bypassed runtime key conflict or hid its refusal");
            conflict.SetValue(null,new Func<Player,KeyCode,bool>((_,__)=>false)); conflicting.Update(false,1);
            Check(conflicting.LaserPhase=="Ready","removing runtime conflict queued the held Laser");

            var room=NewFixture(20); room.Update(false,0); room.ChangeRoom(); room.Update(false,1);
            Near(20,room.Faith); Check(room.LaserPhase=="Ready","pending direction survived a room change");
        }
        finally { reader.SetValue(null,oldReader); conflict.SetValue(null,oldConflict); release.SetValue(null,oldRelease); physical.SetValue(null,oldPhysical); }
    }

    internal static void DarknessLaserRecalculatesOnlyDarknessWindup()
    {
        var boundary=Plugin.Assembly.GetType("TheRadiance.FaceLaserInput",true);var reader=boundary.GetField("Reader",All);var old=reader.GetValue(null);bool down=true;
        reader.SetValue(null,new Func<KeyCode,bool>(key=>key==KeyCode.L&&down));
        try
        {
            var f=new Fixture(20);f.Player.room.game.GetStorySession.saveState.deathPersistentSaveData.karma=0;
            var cfg=f.ConfigureDarkness();cfg.Bind("DarknessWeakness","StableSeconds",.25d).Value=0;
            f.Update(false,1);Near(20,f.Faith);Check(f.LaserPhase=="Telegraph","dark laser failed to prepare");
            down=false;cfg.Bind("DarknessWeakness","TestDarkness",-1d).Value=0;
            for(int i=0;i<6;i++)f.Update(false,1);
            Near(20,f.Faith);Check(f.LaserPhase=="Telegraph","base telegraph was shortened or elapsed time restarted");
            f.Update(false,1);Near(14,f.Faith);Check(f.LaserPhase=="Flash","laser did not commit once with the final immune profile");
            object profile=f.SkillState.GetType().GetField("LaserWeakness",All).GetValue(f.SkillState);
            Near(1,(double)profile.GetType().GetField("DamageMultiplier",All).GetValue(profile));
        }
        finally{reader.SetValue(null,old);}
    }

    internal static void DarknessEffectiveTierConsumersAndReleaseGuards()
    {
        var f=new Fixture(20);var save=f.Player.room.game.GetStorySession.saveState.deathPersistentSaveData;save.karma=6;
        var cfg=f.ConfigureDarkness();var system=Plugin.GetField("darkness",All).GetValue(f.PluginInstance);var type=system.GetType();
        var profileMethod=type.GetMethod("Profile",All);var movement=type.GetMethod("MovementMultiplier",All);var status=type.GetMethod("Status",All);var tick=type.GetMethod("TickPaid",All);
        var flightType=Plugin.Assembly.GetType("TheRadiance.FlightState",true);var flight=Activator.CreateInstance(flightType,true);
        flightType.GetMethod("UpdateToggle",All).Invoke(flight,new object[]{true,true,true,true,true});
        Action<double> paidTick=dt=>tick.Invoke(system,new object[]{f.Player,dt,true,false,flight,f.FaithState});
        Func<int> effective=()=>{object p=profileMethod.Invoke(system,new object[]{f.Player});return (int)p.GetType().GetField("Tier",All).GetValue(p);};
        Func<string> statusText=()=>(string)status.Invoke(system,new object[]{f.Player});
        paidTick(1.5);Near(2,effective());Near(.85,(double)movement.Invoke(system,new object[]{f.Player}));
        object tierTwo=profileMethod.Invoke(system,new object[]{f.Player});Type profileType=tierTwo.GetType();
        Near(1.4,(double)profileType.GetField("CostMultiplier",All).GetValue(tierTwo));Near(.75,(double)profileType.GetField("DamageMultiplier",All).GetValue(tierTwo));
        Near(.16,(double)profileType.GetField("AddedWindup",All).GetValue(tierTwo));Near(3,(double)profileType.GetField("FlightSeconds",All).GetValue(tierTwo));
        Check(!(bool)type.GetMethod("ControlsInterrupted",All).Invoke(system,new object[]{f.Player}),"mapped tier two retained tier-three interruption");
        Check(statusText().Contains("DARK 3→2"),"HUD omitted environment-to-effective mapping");Near(20,f.Faith);

        save.karma=5;flightType.GetMethod("Cancel",All).Invoke(flight,null);paidTick(.025);
        Near(3,effective());Near(.65,(double)movement.Invoke(system,new object[]{f.Player}));
        Check(statusText().Contains("DARK 3")&&statusText().Contains("FLIGHT 0.6s"),"7→6 did not restore tier-three profile while preserving spent flight budget");
        cfg.Bind("DarknessWeakness","Tier3InterruptInterval",8d).Value=.5;
        paidTick(.475);Check((bool)type.GetMethod("ControlsInterrupted",All).Invoke(system,new object[]{f.Player}),"tier three did not enter its control interruption");

        var held=new Player.InputPackage();held.jmp=true;held.thrw=true;Set(f.Player,"input",new[]{held,held});
        type.GetMethod("ObserveThrow",All).Invoke(system,new object[]{f.Player,true,false});
        type.GetMethod("FilterInput",All).Invoke(system,new object[]{f.Player,true,false});
        var stateTable=type.GetField("states",All).GetValue(system);
        var playerState=stateTable.GetType().GetMethod("GetOrCreateValue").Invoke(stateTable,new object[]{f.Player.abstractCreature});
        var controls=playerState.GetType().GetField("Controls",All).GetValue(playerState);
        Check((bool)controls.GetType().GetProperty("JumpBlocked",All).GetValue(controls)&&(bool)controls.GetType().GetProperty("ThrowBlocked",All).GetValue(controls),"interruption did not latch held keys");

        save.karma=6;paidTick(.025);Near(2,effective());
        Check(!(bool)type.GetMethod("ControlsInterrupted",All).Invoke(system,new object[]{f.Player}),"7级仍继承三级输入打断");
        Check(!(bool)controls.GetType().GetProperty("JumpBlocked",All).GetValue(controls)&&!(bool)controls.GetType().GetProperty("ThrowBlocked",All).GetValue(controls),"tier-three interruption locks were not cleared");
        Check((bool)controls.GetType().GetProperty("JumpReleaseRequired",All).GetValue(controls)&&(bool)controls.GetType().GetProperty("ThrowReleaseRequired",All).GetValue(controls),"clearing interruption lost real-release protection");
        Set(f.Player,"input",new[]{held,held});type.GetMethod("ObserveThrow",All).Invoke(system,new object[]{f.Player,true,false});type.GetMethod("FilterInput",All).Invoke(system,new object[]{f.Player,true,false});
        Check(!f.Player.input[0].jmp&&!f.Player.input[0].thrw,"held keys generated a synthetic press when immunity returned");
        var released=new Player.InputPackage();Set(f.Player,"input",new[]{released,released});
        type.GetMethod("ObserveThrow",All).Invoke(system,new object[]{f.Player,false,true});type.GetMethod("FilterInput",All).Invoke(system,new object[]{f.Player,false,true});
        var pressed=new Player.InputPackage();pressed.jmp=true;pressed.thrw=true;Set(f.Player,"input",new[]{pressed,pressed});
        type.GetMethod("ObserveThrow",All).Invoke(system,new object[]{f.Player,true,false});type.GetMethod("FilterInput",All).Invoke(system,new object[]{f.Player,true,false});
        Check(f.Player.input[0].jmp&&f.Player.input[0].thrw,"fresh physical presses remained blocked after release");

        cfg.Bind("DarknessWeakness","Tier0Movement",1d).Value=.2;
        save.karma=9;flightType.GetMethod("UpdateToggle",All).Invoke(flight,new object[]{true,true,true,true,true});double faithBefore=f.Faith;
        paidTick(1);Near(0,effective());Check(statusText().Contains("DARK 3 IMMUNE"),"10级 did not display immunity");Near(1,(double)movement.Invoke(system,new object[]{f.Player}));Near(faithBefore,f.Faith);
        object normal=profileMethod.Invoke(system,new object[]{f.Player});Type normalType=normal.GetType();
        Near(1,(double)normalType.GetField("CostMultiplier",All).GetValue(normal));Near(1,(double)normalType.GetField("DamageMultiplier",All).GetValue(normal));
        Near(0,(double)normalType.GetField("AddedWindup",All).GetValue(normal));Near(0,(double)normalType.GetField("FlightSeconds",All).GetValue(normal));
        save.karma=8;paidTick(.025);Near(2,effective());
        Check(statusText().Contains("DARK 3→2")&&statusText().Contains("FLIGHT 1.5s"),"10→9 did not restore tier-two effects and the pre-immunity flight fraction");Near(faithBefore,f.Faith);
    }

    internal static void SkillLearningAirMeditationUsesCurrentTier()
    {
        var inputBoundary=Plugin.Assembly.GetType("TheRadiance.FaceLaserInput",true);
        var reader=inputBoundary.GetField("Reader",All);object oldReader=reader.GetValue(null);
        var conflict=inputBoundary.GetField("ThrowConflictReader",All);object oldConflict=conflict.GetValue(null);
        var physical=Plugin.GetProperty("PhysicalThrowOverride",All);object oldPhysical=physical.GetValue(null);
        bool throwHeld=false,laserHeld=false,meditationHeld=true;
        reader.SetValue(null,new Func<KeyCode,bool>(key=>(key==KeyCode.F&&meditationHeld)||(key==KeyCode.L&&laserHeld)));
        conflict.SetValue(null,new Func<Player,KeyCode,bool>((_,__)=>false));
        physical.SetValue(null,new Func<Player,bool>(_=>throwHeld));
        try
        {
            var f=new Fixture(30);
            Set(f.PluginInstance,"Logger",new ManualLogSource("FaceLaserPluginTests"));
            var data=f.Player.room.game.GetStorySession.saveState.deathPersistentSaveData;
            var recovery=(ConfigEntry<double>)Plugin.GetField("meditationRecovery",All).GetValue(f.PluginInstance);recovery.Value=1d;
            data.unrecognizedSaveStrings.Clear();data.unrecognizedSaveStrings.Add("THERADIANCE_SKILL_LEARNING_V1<dpB>7");
            data.karma=6;for(int i=0;i<8;i++)f.Update(false,1);
            Check(f.Meditating,"tier 7 did not permit actual moving airborne meditation in PlayerUpdate");
            data.karma=5;f.Update(false,1);
            Check(!f.Meditating,"tier 6 retained airborne moving meditation after current tier dropped");
            data.karma=6;f.Update(false,1);
            Check(f.Meditating,"tier 7 failed to restore airborne moving meditation");
            throwHeld=true;f.Update(true,1);
            Check(!f.Meditating,"actual Throw did not interrupt airborne meditation");

            meditationHeld=false;throwHeld=false;laserHeld=true;data.karma=2;
            data.unrecognizedSaveStrings.Clear();data.unrecognizedSaveStrings.Add("THERADIANCE_SKILL_LEARNING_V1<dpB>0");
            double faithBeforeLockedL=f.Faith;
            f.Update(false,1);
            Check(f.LaserPhase=="Ready","locked L press started a laser warning");
            Check(f.SkillFeedback=="SKILL: 神力4级领悟","locked L press did not show its tier requirement");Near(faithBeforeLockedL,f.Faith);
            data.karma=3;data.unrecognizedSaveStrings.Clear();data.unrecognizedSaveStrings.Add("THERADIANCE_SKILL_LEARNING_V1<dpB>4");f.Update(false,1);
            Check(f.LaserPhase=="Ready","holding L across tier 4 automatically started the newly learned laser");Near(faithBeforeLockedL,f.Faith);
            laserHeld=false;f.Update(false,1);laserHeld=true;f.Update(false,1);
            Check(f.LaserPhase=="Telegraph","fresh L press after tier 4 did not start the production laser warning");Near(faithBeforeLockedL,f.Faith);
            for(int i=0;i<8;i++)f.Update(false,1);
            Check(f.LaserPhase=="Flash","unlocked PlayerUpdate laser did not reach its actual fire event");Near(faithBeforeLockedL-6,f.Faith);

            laserHeld=false; // This assertion isolates Throw feedback after the prior L warning scenario.
            var sword=new Fixture(30);Set(sword.PluginInstance,"Logger",new ManualLogSource("FaceLaserPluginTests"));sword.AddSwordTarget();
            var swordData=sword.Player.room.game.GetStorySession.saveState.deathPersistentSaveData;
            swordData.karma=2;swordData.unrecognizedSaveStrings.Clear();swordData.unrecognizedSaveStrings.Add("THERADIANCE_SKILL_LEARNING_V1<dpB>0");
            object lockedAttack=sword.SwordInstance;
            lockedAttack.GetType().GetMethod("TryFire",All).Invoke(lockedAttack,new[]{(object)true,true,false,sword.FaithState,2d,.4d});
            Check(sword.SwordFeedback=="NoTarget","test precondition: sword feedback did not contain a stale refusal");
            throwHeld=true;double swordFaith=sword.Faith;sword.Update(true,0);
            Check(sword.SwordFeedback=="None","locked Throw did not clear stale sword feedback");
            Check(sword.SkillFeedback=="SKILL: 神力7级领悟","locked Throw did not show the tier-7 requirement on its press edge");
            Check(sword.SwordCount==0,"locked Throw launched a flying sword");Near(swordFaith,sword.Faith);
            swordData.karma=6;swordData.unrecognizedSaveStrings.Clear();swordData.unrecognizedSaveStrings.Add("THERADIANCE_SKILL_LEARNING_V1<dpB>7");
            sword.Update(true,0);
            Check(sword.SwordCount==0,"holding locked Throw across stage 7 auto-fired a sword");Near(swordFaith,sword.Faith);
            throwHeld=false;sword.Update(false,0,physicalThrowReleased:true);throwHeld=true;sword.Update(true,0);
            Check(sword.SwordCount>0,"released and re-pressed learned Throw did not fire a sword");Near(swordFaith-2,sword.Faith);
            Check(sword.SwordFeedback=="Fired","learned Throw did not preserve normal sword feedback");
        }
        finally { reader.SetValue(null,oldReader); conflict.SetValue(null,oldConflict); physical.SetValue(null,oldPhysical); }
    }

    internal static void DarknessInterruptionCancelsCastWithoutDroppingFlight()
    {
        var boundary=Plugin.Assembly.GetType("TheRadiance.FaceLaserInput",true);var reader=boundary.GetField("Reader",All);var old=reader.GetValue(null);
        reader.SetValue(null,new Func<KeyCode,bool>(key=>key==KeyCode.L));
        try
        {
            var f=new Fixture(20);f.Player.room.game.GetStorySession.saveState.deathPersistentSaveData.karma=0;var cfg=f.ConfigureDarkness();cfg.Bind("DarknessWeakness","Tier3InterruptInterval",8d).Value=.5;
            f.StartDarkFlight();f.Update(false,1);Check(f.LaserPhase=="Telegraph","precondition: no laser preparation");
            bool interrupted=false;for(int i=0;i<29;i++){f.Update(false,1);interrupted|=f.DarkInterrupted;}
            Check(interrupted,"tier3 did not interrupt actual PlayerUpdate");Near(20,f.Faith);
            Check(f.LaserPhase!="Telegraph"&&f.LaserPhase!="Flash","interrupt failed to cancel pending laser");Check(f.DarkFlying,"body tremor dropped flight");
            f.Update(false,1);Near(20,f.Faith);Check(f.LaserPhase!="Telegraph","held skill auto-rearmed after interruption");
        }
        finally{reader.SetValue(null,old);}
    }

    internal static void DarknessInterruptedSwordRequiresRealThrowRelease()
    {
        var boundary=Plugin.Assembly.GetType("TheRadiance.FaceLaserInput",true);var reader=boundary.GetField("Reader",All);var old=reader.GetValue(null);reader.SetValue(null,new Func<KeyCode,bool>(_=>false));
        try
        {
            var f=new Fixture(20);f.Player.room.game.GetStorySession.saveState.deathPersistentSaveData.karma=0;var cfg=f.ConfigureDarkness();cfg.Bind("DarknessWeakness","Tier3InterruptInterval",8d).Value=.5;
            f.AddSwordTarget();for(int i=0;i<14;i++)f.Update(false,0);
            for(int i=0;i<5;i++)f.Update(true,0);
            cfg.Bind("DarknessWeakness","Tier3InterruptInterval",8d).Value=30;
            for(int i=0;i<20;i++)f.Update(true,0);Near(20,f.Faith);
            f.Update(false,0,physicalThrowReleased:true);for(int i=0;i<10;i++)f.Update(true,0);Near(16.5,f.Faith);
        }
        finally{reader.SetValue(null,old);}
    }

    internal static void ValidIntentAndLowFaithBlockSwordThroughPlayerUpdate()
    {
        var physical=Plugin.GetProperty("PhysicalThrowOverride",All);object old=physical.GetValue(null);
        var inputBoundary=Plugin.Assembly.GetType("TheRadiance.FaceLaserInput",true);var conflict=inputBoundary.GetField("ThrowConflictReader",All);object oldConflict=conflict.GetValue(null);
        physical.SetValue(null,new Func<Player,bool>(p=>{var field=typeof(Player).GetField("input",All);var prop=typeof(Player).GetProperty("input",All);var input=(Array)(field!=null?field.GetValue(p):prop.GetValue(p));object current=input.GetValue(0);return (bool)current.GetType().GetField("thrw",All).GetValue(current);}));
        conflict.SetValue(null,new Func<Player,KeyCode,bool>((_,__)=>false));
        try {
            RunCase(20d, expectFire: true);
            RunCase(3d, expectFire: false);
            FundsCanRunOutBeforeLaserFire();
            DirectionlessLStartsOrbAndSuppressesThrow();
            ThrowPressedDuringCastRequiresASecondRelease();
            PauseAndStunUseActualPluginLifecycle();
            PausePressCannotBecomeACastOnResume();
            ShelterDoorCancelsTheWarning();
            ShutdownReleasesOwnedEffects();
            ThrowBindingConflictPreservesTheOriginalThrow();
            RoomChangeCancelsTheOwnedWarning();
            ExactCostDeathRunsThroughPlayerUpdate();
            OrbHoldWaitsForTargetsAndFiresAcrossThreeCooldowns();
            SkillRejectionsAreVisibleThroughTheExistingFoodMeterState();
            DirectionalLaserFiresAfterDirectionFirstAndOnAllEightDirections();
            LaserPressDuringCooldownIsVisibleAndNeverQueued();
            NewDirectionalLWorksAfterGroundSpikesWhileOldIStaysHeld();
            OrbWaitingDoesNotAutoResumeInAnotherRoom();
            OrbInitialChargeIInputShowsBusyWithoutQueuing();
            HeldOrbLowFaithPauseStunAndIInterruptAreNative();
        } finally { physical.SetValue(null,old); conflict.SetValue(null,oldConflict); }
    }

    private static void HeldOrbLowFaithPauseStunAndIInterruptAreNative()
    {
        var inputType=Plugin.Assembly.GetType("TheRadiance.FaceLaserInput",true);
        var low=new Fixture(12);low.AddTarget();var lr=inputType.GetField("Reader",All);var old=(Func<KeyCode,bool>)lr.GetValue(null);bool down=true;
        lr.SetValue(null,new Func<KeyCode,bool>(key=>key==KeyCode.L&&down));
        try {
            for(int i=0;i<14;i++)low.Update(false,0);
            Check(low.OrbCount==1,"low-faith precondition did not launch the first Orb");Near(6,low.Faith);
            Check(low.SpendFaith(5.5d),"fixture could not reduce the held stream below Orb cost");
            for(int i=0;i<61;i++)low.Update(false,0);
            low.CaptureTrace("low-faith-repeat-stopped");
            Check(low.SkillFeedback=="SKILL: LOW FAITH","actual repeat refusal did not report LOW FAITH");
            Check(low.OrbGesture=="Consumed"&&low.OrbCount==1,"insufficient-faith repeat did not stop the stream");Near(.5,low.Faith);
            low.RecoverFaith(10d);for(int i=0;i<20;i++)low.Update(false,0);
            low.CaptureTrace("faith-recovered-but-held-stream-consumed");
            Check(low.OrbCount==1,"faith recovery auto-restarted the held rejected stream");Near(10.5,low.Faith);
            down=false;low.Update(false,0);down=true;for(int i=0;i<14;i++)low.Update(false,0);
            Check(low.OrbCount==2,"true L release/repress did not restart after faith recovery");Near(4.5,low.Faith);
        } finally { lr.SetValue(null,old); }

        var pause=new Fixture(12);pause.AddTarget();var pr=inputType.GetField("Reader",All);var pauseOld=(Func<KeyCode,bool>)pr.GetValue(null);bool held=true;
        pr.SetValue(null,new Func<KeyCode,bool>(key=>key==KeyCode.L&&held));
        try {
            for(int i=0;i<4;i++)pause.Update(false,0);
            pause.SetGamePaused(true);pause.RunPausedGameUpdate(keyDown:true);pause.SetGamePaused(false);
            for(int i=0;i<11;i++)pause.Update(false,0);
            Check(pause.OrbCount==1,"pause consumed Orb hold time instead of freezing then resuming it");Near(6,pause.Faith);
        } finally { pr.SetValue(null,pauseOld); }

        var stun=new Fixture(30);stun.AddTarget();var sr=inputType.GetField("Reader",All);var stunOld=(Func<KeyCode,bool>)sr.GetValue(null);bool stunL=true;
        sr.SetValue(null,new Func<KeyCode,bool>(key=>key==KeyCode.L&&stunL));
        try {
            for(int i=0;i<4;i++)stun.Update(false,0);
            stun.SetStunned(true);stun.Update(false,0);stun.SetStunned(false);
            stun.CaptureTrace("orb-cancelled-by-stun");
            for(int i=0;i<20;i++)stun.Update(false,0);
            Check(stun.OrbCount==0&&stun.OrbGesture=="Consumed","stun did not cancel the held Orb without delayed launch");Near(30,stun.Faith);
            stunL=false;stun.Update(false,0);stunL=true;for(int i=0;i<14;i++)stun.Update(false,0);
            Check(stun.OrbCount==1,"fresh Orb press after stun did not work");Near(24,stun.Faith);
        } finally { sr.SetValue(null,stunOld); }

        var interrupt=new Fixture(30);interrupt.AddTarget();var ir=inputType.GetField("Reader",All);var interruptOld=(Func<KeyCode,bool>)ir.GetValue(null);bool orbL=true,spikeI=false;
        ir.SetValue(null,new Func<KeyCode,bool>(key=>(key==KeyCode.L&&orbL)||(key==KeyCode.I&&spikeI)));
        try {
            for(int i=0;i<14;i++)interrupt.Update(false,0);
            Check(interrupt.OrbCount==1,"I interruption precondition did not launch Orb");
            spikeI=true;interrupt.Update(false,0,directionY:1);
            interrupt.CaptureTrace("fresh-up-I-interrupts-Orb");
            Check(interrupt.GroundSpikesCasting,"fresh up+I did not interrupt Orb repeat with GroundSpikes");
            for(int i=0;i<15;i++)interrupt.Update(false,0,directionY:1);
            interrupt.CaptureTrace("GroundSpikes-finished-with-I-held");
            Check(!interrupt.GroundSpikesCasting,"GroundSpikes did not complete");
            for(int i=0;i<70;i++)interrupt.Update(false,0,directionY:1);
            interrupt.CaptureTrace("held-L-after-I-interruption");
            Check(interrupt.OrbCount==1,"held L auto-resumed after I interrupted the Orb stream");Near(16,interrupt.Faith);
        } finally { ir.SetValue(null,interruptOld); }
    }

    private static void OrbInitialChargeIInputShowsBusyWithoutQueuing()
    {
        var f=new Fixture(30);f.AddTarget();var boundary=Plugin.Assembly.GetType("TheRadiance.FaceLaserInput",true);
        var reader=boundary.GetField("Reader",All);var old=(Func<KeyCode,bool>)reader.GetValue(null);bool lDown=true,iDown=false;
        reader.SetValue(null,new Func<KeyCode,bool>(key=>(key==KeyCode.L&&lDown)||(key==KeyCode.I&&iDown)));
        try {
            f.Update(false,0);
            Check(f.OrbGesture=="Orb"&&!f.OrbPrimed,"test did not enter the initial Orb charge phase");
            // Keep the fresh I edge outside L's 0.1s direction grace while it
            // remains inside the 0.35s initial Orb charge.
            for(int tick=0;tick<4;tick++)f.Update(false,0);
            iDown=true;f.Update(false,0,directionY:1);
            Check(f.SkillFeedback=="SKILL: BUSY","I rejected by the Orb charge had no visible BUSY feedback");
            f.CaptureTrace("fresh-I-during-initial-Orb-charge");
            Check(f.OrbGesture=="Orb"&&!f.GroundSpikesCasting,"I incorrectly interrupted the initial Orb charge");
            Near(30,f.Faith);
            for(int tick=0;tick<13;tick++)f.Update(false,0,directionY:1);
            Check(f.OrbCount==1,"held I was queued and fired GroundSpikes after the Orb charge");
            Check(!f.GroundSpikesCasting,"held I queued a spike cast after Orb launch");Near(24,f.Faith);
        } finally { reader.SetValue(null,old); }
    }

    private static void OrbWaitingDoesNotAutoResumeInAnotherRoom()
    {
        var f=new Fixture(30);var boundary=Plugin.Assembly.GetType("TheRadiance.FaceLaserInput",true);
        var reader=boundary.GetField("Reader",All);var old=(Func<KeyCode,bool>)reader.GetValue(null);bool down=true;
        reader.SetValue(null,new Func<KeyCode,bool>(key=>key==KeyCode.L&&down));
        try {
            Creature target=f.AddTarget();f.RemoveTarget(target);
            for(int i=0;i<20;i++)f.Update(false,0);
            f.CaptureTrace("orb-held-no-target");
            Check(f.OrbGesture=="Orb","precondition failed: no-target Orb stream did not remain pending");
            f.CaptureTrace("orb-wait-before-room-change");
            Near(30,f.Faith);Check(f.OrbCount==0,"precondition failed: no-target wait spawned an Orb");

            f.ChangeRoom();f.AddTarget();f.Update(false,0);
            f.CaptureTrace("orb-held-after-room-change");
            Check(f.OrbCount==0,"held Orb resumed and spawned in a new room without a new L edge");
            Check(f.OrbGesture=="Consumed","room change did not cancel the pending Orb gesture");Near(30,f.Faith);

            down=false;f.Update(false,0);down=true;f.Update(false,0);
            for(int i=0;i<13;i++)f.Update(false,0);
            Check(f.OrbCount==1,"a fresh L press after room change did not start a new Orb in the new room");Near(24,f.Faith);
        } finally { reader.SetValue(null,old); }
    }

    private static void NewDirectionalLWorksAfterGroundSpikesWhileOldIStaysHeld()
    {
        var f=new Fixture(30);var input=Plugin.Assembly.GetType("TheRadiance.FaceLaserInput",true);
        var reader=input.GetField("Reader",All);var old=(Func<KeyCode,bool>)reader.GetValue(null);bool iDown=true,lDown=false;
        reader.SetValue(null,new Func<KeyCode,bool>(key=>(key==KeyCode.I&&iDown)||(key==KeyCode.L&&lDown)));
        try {
            f.Update(false,0,directionY:1);
            Check(f.GroundSpikesCasting,"held I did not start the real GroundSpikes cast");
            for(int tick=0;tick<15;tick++)f.Update(false,0,directionY:1);
            Check(!f.GroundSpikesCasting,"GroundSpikes cast did not finish");
            Near(22,f.Faith);
            lDown=true;f.Update(false,1,directionY:1);
            Check(f.LaserPhase=="Telegraph","fresh directional L after GroundSpikes was blocked by the held old I gesture");
            lDown=false;for(int tick=0;tick<8;tick++)f.Update(false,1,directionY:1);
            Check(f.LaserPhase=="Flash","post-GroundSpikes directional laser did not Fire");Near(16,f.Faith);
        } finally { reader.SetValue(null,old); }
    }

    private static void LaserPressDuringCooldownIsVisibleAndNeverQueued()
    {
        var f=new Fixture(30);var input=Plugin.Assembly.GetType("TheRadiance.FaceLaserInput",true);
        var reader=input.GetField("Reader",All);var old=(Func<KeyCode,bool>)reader.GetValue(null);bool down=true;
        reader.SetValue(null,new Func<KeyCode,bool>(key=>key==KeyCode.L&&down));
        try {
            f.Update(false,1);
            down=false;for(int i=0;i<8;i++)f.Update(false,1);
            Check(f.LaserPhase=="Flash","initial directional L did not fire");Near(24,f.Faith);
            // Re-press on the laser's final flash tick is a visible BUSY refusal.
            for(int i=0;i<4;i++)f.Update(false,1);
            down=true;f.Update(false,1);
            f.CaptureTrace("directional-L-busy-on-active-flash-edge");
            Check(f.SkillFeedback=="SKILL: BUSY","press during the active flash was not shown as busy");Near(24,f.Faith);
            down=false;f.Update(false,1);
            // A fresh press while the 1s cooldown is active is a normal rejection,
            // not a queued cast; holding across expiry must not silently fire later.
            for(int i=0;i<7;i++)f.Update(false,1);
            down=true;f.Update(false,1);
            f.CaptureTrace("directional-L-cooldown-edge");
            Check(f.LaserPhase=="Cooldown","cooldown press incorrectly opened a second cast");
            Check(f.SkillFeedback=="SKILL: COOLDOWN","laser cooldown refusal was not visible: "+f.SkillFeedback);Near(24,f.Faith);
            for(int i=0;i<45;i++)f.Update(false,1);
            Check(f.LaserPhase=="Ready","laser cooldown did not finish");Near(24,f.Faith);
            down=false;f.Update(false,1);down=true;f.Update(false,1);
            Check(f.LaserPhase=="Telegraph","fresh post-cooldown press failed after a real release");
        } finally { reader.SetValue(null,old); }
    }

    private static void SkillRejectionsAreVisibleThroughTheExistingFoodMeterState()
    {
        var f=new Fixture(4); var input=Plugin.Assembly.GetType("TheRadiance.FaceLaserInput",true);
        var reader=input.GetField("Reader",All);var oldReader=(Func<KeyCode,bool>)reader.GetValue(null);
        var conflict=input.GetField("ThrowConflictReader",All);var oldConflict=(Func<Player,KeyCode,bool>)conflict.GetValue(null);
        bool down=true;reader.SetValue(null,new Func<KeyCode,bool>(key=>key==KeyCode.L&&down));
        try {
            f.Update(false,1);
            Check(f.SkillFeedback=="SKILL: LOW FAITH","low-faith L press had no user-visible refusal status");
            Near(4,f.Faith);Check(f.LaserPhase=="Ready","low-faith L started a laser");
            down=false;f.Update(false,0,physicalThrowReleased:true);down=true;
            conflict.SetValue(null,new Func<Player,KeyCode,bool>((_,__)=>true));
            f.Update(false,1);
            Check(f.SkillFeedback=="SKILL: CONFLICT","conflicting L press had no user-visible refusal status");
            Near(4,f.Faith);
        } finally { reader.SetValue(null,oldReader);conflict.SetValue(null,oldConflict); }
    }

    private static void DirectionalLaserFiresAfterDirectionFirstAndOnAllEightDirections()
    {
        int[,] directions={{1,0},{1,1},{0,1},{-1,1},{-1,0},{-1,-1},{0,-1},{1,-1}};
        for(int i=0;i<directions.GetLength(0);i++)
        {
            var f=new Fixture(20);var input=Plugin.Assembly.GetType("TheRadiance.FaceLaserInput",true);
            var reader=input.GetField("Reader",All);var old=(Func<KeyCode,bool>)reader.GetValue(null);bool down=false;
            reader.SetValue(null,new Func<KeyCode,bool>(key=>key==KeyCode.L&&down));
            try {
                if(i==0) { down=true;f.Update(false,directions[i,0],directionY:directions[i,1]); }
                else { f.Update(false,directions[i,0],directionY:directions[i,1]);down=true;f.Update(false,directions[i,0],directionY:directions[i,1]); }
                Check(f.LaserPhase=="Telegraph",$"direction-first L was swallowed for vector {directions[i,0]},{directions[i,1]}");
                down=false;
                for(int tick=0;tick<8;tick++)f.Update(false,directions[i,0],directionY:directions[i,1]);
                Check(f.LaserPhase=="Flash",$"directional L did not Fire for vector {directions[i,0]},{directions[i,1]}");
                Near(14,f.Faith);
            } finally { reader.SetValue(null,old); }
        }

        var repeat=new Fixture(30);var boundary=Plugin.Assembly.GetType("TheRadiance.FaceLaserInput",true);
        var r=boundary.GetField("Reader",All);var original=(Func<KeyCode,bool>)r.GetValue(null);bool keyDown=true;
        r.SetValue(null,new Func<KeyCode,bool>(key=>key==KeyCode.L&&keyDown));
        try {
            repeat.Update(false,1);
            keyDown=false;for(int tick=0;tick<52;tick++)repeat.Update(false,1);
            Check(repeat.LaserPhase=="Ready","first directional cast did not finish its cooldown");
            keyDown=true;repeat.Update(false,0,directionY:1);
            Check(repeat.LaserPhase=="Telegraph","fresh post-cooldown L edge was blocked by the previous gesture");
            keyDown=false;for(int tick=0;tick<8;tick++)repeat.Update(false,0,directionY:1);
            Check(repeat.LaserPhase=="Flash","fresh post-cooldown laser did not Fire");Near(18,repeat.Faith);
        } finally { r.SetValue(null,original); }
    }

    private static void OrbHoldWaitsForTargetsAndFiresAcrossThreeCooldowns()
    {
        var f=new Fixture(30); var input=Plugin.Assembly.GetType("TheRadiance.FaceLaserInput",true);
        var reader=input.GetField("Reader",All); var old=(Func<KeyCode,bool>)reader.GetValue(null);
        var target=f.AddTarget();
        reader.SetValue(null,new Func<KeyCode,bool>(key=>key==KeyCode.L));
        try {
            // L begins while no target exists. It must remain a held Orb gesture,
            // with no charge spent or cooldown started, then fire when a target arrives.
            f.RemoveTarget(target);
            for(int i=0;i<20;i++)f.Update(false,0);
            Check(f.OrbGesture=="Orb","directionless L with no target consumed the gesture");
            Near(30,f.Faith);Near(0,f.OrbCooldown);Check(f.OrbCount==0,"no-target wait spawned an Orb");
            target=f.AddTarget();
            f.Update(false,1); // direction arrives after L; gesture stays Orb
            for(int i=0;i<13;i++)f.Update(false,1);
            Check(f.OrbCount==1,"target restoration did not produce exactly one Orb"); Near(24,f.Faith);
            Check(ReferenceEquals(target,f.LatestOrbTarget()),"first Orb did not bind its eligible target");
            f.UpdateLatestOrb(10);
            f.CaptureTrace("first-actual-Orb-hit");
            Check(target.AcceptedHits==1&&target.dead,"actual spawned first Orb did not reach and kill its accepted target");

            // The first target has now died. A different eligible target must be
            // acquired by the next actual Plugin spawn and receive real Violence.
            var second=f.AddTarget(250);f.RemoveTarget(target);
            for(int i=0;i<61;i++)f.Update(false,0);
            Check(f.OrbCount==2,"replacement target did not produce exactly one Orb");Near(18,f.Faith);
            Check(ReferenceEquals(second,f.LatestOrbTarget()),"repeat Orb did not acquire the second target");
            f.UpdateLatestOrb(16);
            f.CaptureTrace("second-actual-Orb-hit");
            Check(second.AcceptedHits==1&&second.dead,"actual repeat Orb did not hit the second target after the first died");

            // Losing every target after that shot waits through the cooldown, then
            // one returning target produces exactly one shot without catch-up.
            f.RemoveTarget(second);
            for(int i=0;i<61;i++)f.Update(false,0);
            f.CaptureTrace("orb-held-no-target-after-cooldown");
            Check(f.OrbGesture=="Orb","temporary no-target stopped the held stream");
            Near(18,f.Faith);Near(0,f.OrbCooldown);Check(f.OrbCount==2,"no-target wait spawned an extra Orb");
            Creature third=f.AddTarget(); f.Update(false,0);
            f.CaptureTrace("target-return-after-cooldown");
            Check(f.OrbCount==3,"target return did not produce exactly one Orb"); Near(12,f.Faith);

            // Keep the same physical L hold through >=3 full cooldowns; one real
            // HomingOrb and one six-faith charge per opportunity, never catch-up bursts.
            for(int i=0;i<61;i++)f.Update(false,0);
            f.CaptureTrace("fourth-Orb-after-third-cooldown");
            Check(f.OrbCount==4,"third cooldown did not produce exactly one Orb"); Near(6,f.Faith);
            Check(f.OrbGesture=="Orb","held Orb did not remain active after the fourth real spawn");
        } finally { reader.SetValue(null,old); }
    }

    private static void ThrowPressedDuringCastRequiresASecondRelease()
    {
        var f=new Fixture(20); var input=Plugin.Assembly.GetType("TheRadiance.FaceLaserInput",true);
        var reader=input.GetField("Reader",All); var old=(Func<KeyCode,bool>)reader.GetValue(null);
        bool laserDown=true;
        reader.SetValue(null,new Func<KeyCode,bool>(key=>key==KeyCode.L&&laserDown));
        try {
            f.Update(throwHeld:false,directionX:1); Check(f.LaserPhase=="Telegraph","warning did not start");
            laserDown=false; f.Update(throwHeld:false,directionX:1,physicalThrowReleased:true);
            Check(!f.ThrowLocked,"test must clear the original throw latch before the later press");
            f.Update(throwHeld:true,directionX:1);
            for(int i=0;i<50;i++)f.Update(throwHeld:true,directionX:1);
            Check(f.SwordFeedback!="NoTarget","throw held during the laser leaked through after it ended");
            f.Update(throwHeld:false,directionX:1,physicalThrowReleased:true);
            f.Update(throwHeld:true,directionX:1);
            Check(f.SwordFeedback=="NoTarget","a real release and repress did not restore sword input");
        } finally { reader.SetValue(null,old); }
    }

    private static void FundsCanRunOutBeforeLaserFire()
    {
        var f=new Fixture(20);var input=Plugin.Assembly.GetType("TheRadiance.FaceLaserInput",true);var reader=input.GetField("Reader",All);var old=(Func<KeyCode,bool>)reader.GetValue(null);bool l=true;
        reader.SetValue(null,new Func<KeyCode,bool>(key=>key==KeyCode.L&&l));
        try
        {
            f.Update(false,1);Check(f.LaserPhase=="Telegraph","valid laser did not begin warning");
            Check(f.SpendFaith(17d),"test could not lower faith below the fire cost");l=false;
            for(int i=0;i<8;i++)f.Update(false,1);
            Check(f.LaserPhase=="Ready","laser fired after its balance fell below cost during warning");Near(3d,f.Faith);
        }
        finally { reader.SetValue(null,old); }
    }

    private static void RunCase(double initialFaith, bool expectFire)
    {
        var f = new Fixture(initialFaith);
        Type inputBoundary = Plugin.Assembly.GetType("TheRadiance.FaceLaserInput", true);
        FieldInfo reader = inputBoundary.GetField("Reader", All);
        var originalReader = (Func<KeyCode, bool>)reader.GetValue(null);
        FieldInfo throwReleaseReader = inputBoundary.GetField("ThrowReleaseReader", All);
        var originalThrowReleaseReader = (Func<Player, bool>)throwReleaseReader.GetValue(null);
        bool laserDown = true;
        bool throwReleased = false;
        var observedKeys = new List<KeyCode>();
        var observedKeyValues = new List<string>();
        reader.SetValue(null, new Func<KeyCode, bool>(key => { observedKeys.Add(key); bool down=key == KeyCode.L && laserDown; observedKeyValues.Add(key+"="+down); return down; }));
        throwReleaseReader.SetValue(null, new Func<Player, bool>(_ => throwReleased));
        try
        {
            f.Update(throwHeld: true, directionX: 1);
            Check(f.LaserPhase == (expectFire ? "Telegraph" : "Ready"), "PlayerUpdate did not apply start-time laser availability");
            Check(f.SwordFeedback != "NoTarget", "same-frame throw escaped the laser priority branch");
            laserDown = false; // Physical L release does not cancel the shot.
            for (int i = 0; i < 8; i++) f.Update(throwHeld: true, directionX: 1);
            Check(f.SwordFeedback != "NoTarget", "held throw became a delayed sword during or after the laser");
            if (expectFire)
            {
                Check(f.LaserPhase == "Flash", "successful laser did not enter one flash after telegraph");
                Near(initialFaith - 6d, f.Faith);
            }
            else
            {
                Check(f.LaserPhase == "Ready", "low-faith laser should be rejected before warning");
                Near(initialFaith, f.Faith);
                f.RecoverFaith(4d);
                f.Update(throwHeld: true, directionX: 1);
                Check(f.LaserPhase == "Ready", "fund recovery while the rejected L hold remained down retried the gesture");
                Near(initialFaith+4d, f.Faith);
                laserDown = true;
                f.Update(throwHeld: true, directionX: 1);
                Check(f.LaserPhase == "Telegraph", "fresh L press after recovery did not start a warning");
                laserDown = false;
                for (int i = 0; i < 8; i++) f.Update(throwHeld: true, directionX: 1);
                Check(f.LaserPhase == "Flash", "re-pressed valid laser did not fire");
                Near(initialFaith+4d-6d, f.Faith);
            }
            // Run through cooldown while holding the remapped throw. The real sword
            // input must remain suppressed until an actual throw release is observed.
            for (int i = 0; i < 45; i++) f.Update(throwHeld: true, directionX: 1);
            Check(f.SwordFeedback != "NoTarget", "cooldown completion auto-fired a continuously held throw");
            f.Update(throwHeld: false, directionX: 1, physicalThrowReleased: true);
            Check(f.ReleaseReaderObserved && !f.ThrowLocked, $"physical release was not consumed (read={f.ReleaseReaderObserved}, lock={f.ThrowLocked})");
            throwReleased = true;
            f.Update(throwHeld: false, directionX: 1, physicalThrowReleased: true);
            throwReleased = false;
            f.Update(throwHeld: true, directionX: 1);
            Check(f.SwordFeedback == "NoTarget", $"real throw release/repress did not restore the sword attempt (phase={f.LaserPhase}, lock={f.ThrowLocked}, input={f.ThrowInput})");
        }
        catch (Exception error) { System.IO.File.WriteAllText("artifacts/face-laser-native-error.txt",error.ToString()); throw new Exception("Observed physical keys: " + string.Join(",", observedKeyValues) + "; faith meditates=" + f.Meditating + "; recovery=" + f.MeditationRecovery + "; target=" + error.GetBaseException().TargetSite + "; " + error); }
        finally { reader.SetValue(null, originalReader); throwReleaseReader.SetValue(null, originalThrowReleaseReader); }
    }

    private static void DirectionlessLStartsOrbAndSuppressesThrow()
    {
        var f=new Fixture(20);
        var inputBoundary=Plugin.Assembly.GetType("TheRadiance.FaceLaserInput",true);
        FieldInfo reader=inputBoundary.GetField("Reader",All); var old=(Func<KeyCode,bool>)reader.GetValue(null);
        reader.SetValue(null,new Func<KeyCode,bool>(key=>key==KeyCode.L));
        try {
            f.Update(throwHeld:true,directionX:0);
            Check(f.LaserPhase=="Ready","directionless L incorrectly started a laser");
            Check(f.ThrowLocked,"directionless L did not claim the orb gesture before throw arbitration");
            Check(f.SwordFeedback!="NoTarget","directionless L allowed a same-frame held throw to fire");
        } finally { reader.SetValue(null,old); }
    }

    private static void PauseAndStunUseActualPluginLifecycle()
    {
        var f=new Fixture(20); var input=Plugin.Assembly.GetType("TheRadiance.FaceLaserInput",true);
        var reader=input.GetField("Reader",All); var old=(Func<KeyCode,bool>)reader.GetValue(null); bool keyDown=true;
        reader.SetValue(null,new Func<KeyCode,bool>(key=>key==KeyCode.L&&keyDown));
        try {
            f.Update(throwHeld:true,directionX:1); Check(f.LaserPhase=="Telegraph","Plugin did not start warning");
            keyDown=false; f.SetGamePaused(true);
            f.RunPausedGameUpdate(keyDown:false); // The actual game-level pause hook samples input; PlayerUpdate is skipped.
            Check(f.LaserPhase=="Telegraph","pause game hook mutated telegraph phase"); Near(20,f.Faith);
            f.SetGamePaused(false); f.SetStunned(true); f.Update(throwHeld:true,directionX:1);
            Check(f.LaserPhase=="Ready","Plugin did not cancel warning after stun"); Near(20,f.Faith); Check(f.ThrowLocked,"interrupted attempt released the sword lock early");
            f.Update(throwHeld:false,directionX:0,physicalThrowReleased:false);
            Check(f.ThrowLocked,"masked throw input cleared the physical release lock");
            f.SetStunned(false); f.Update(throwHeld:false,directionX:0,physicalThrowReleased:true);
            Check(!f.ThrowLocked,"real throw release after stun did not clear the lock");
        } finally { reader.SetValue(null,old); }
    }

    private static void PausePressCannotBecomeACastOnResume()
    {
        var f=new Fixture(20); var input=Plugin.Assembly.GetType("TheRadiance.FaceLaserInput",true);
        var reader=input.GetField("Reader",All); var old=(Func<KeyCode,bool>)reader.GetValue(null);
        reader.SetValue(null,new Func<KeyCode,bool>(key=>key==KeyCode.L));
        try {
            f.SetGamePaused(true); f.RunPausedGameUpdate(keyDown:true); f.SetGamePaused(false);
            f.Update(throwHeld:false,directionX:1);
            Check(f.LaserPhase=="Ready","L held during real game pause became a delayed cast after resume");
            Near(20,f.Faith);
        } finally { reader.SetValue(null,old); }
    }

    private static void ShelterDoorCancelsTheWarning()
    {
        var f=new Fixture(20); var input=Plugin.Assembly.GetType("TheRadiance.FaceLaserInput",true);
        var reader=input.GetField("Reader",All); var old=(Func<KeyCode,bool>)reader.GetValue(null); bool keyDown=true;
        reader.SetValue(null,new Func<KeyCode,bool>(key=>key==KeyCode.L&&keyDown));
        try {
            f.Update(false,1); Check(f.LaserPhase=="Telegraph","warning did not start"); keyDown=false;
            f.SetShelterDoorMoving(true); f.Update(false,1);
            Check(f.LaserPhase=="Ready","moving door only froze instead of cancelling warning"); Near(20,f.Faith);
            f.SetShelterDoorMoving(false); for(int i=0;i<10;i++)f.Update(false,1);
            Check(f.LaserPhase=="Ready","cancelled door warning resumed after door stopped"); Near(20,f.Faith);
        } finally { reader.SetValue(null,old); }
    }

    internal static void ShutdownReleasesOwnedEffects()
    {
        foreach(string phase in new[]{"Telegraph","Flash"}) {
            var f=new Fixture(20); var input=Plugin.Assembly.GetType("TheRadiance.FaceLaserInput",true);
            var reader=input.GetField("Reader",All); var old=(Func<KeyCode,bool>)reader.GetValue(null); bool down=true;
            reader.SetValue(null,new Func<KeyCode,bool>(key=>key==KeyCode.L&&down));
            try {
                f.Update(false,1); down=false;
                if(phase=="Flash") for(int i=0;i<8;i++)f.Update(false,1);
                Check(f.ActiveLaserCount==1,$"fixture did not own {phase} effect");
                if(phase=="Flash") f.SetGamePaused(true);
                f.ShutdownGame(); Check(f.ActiveLaserCount==0,$"shutdown retained {phase} effect");
                Check(f.LaserPhase=="Ready","shutdown left an unfinished state");
            } finally { reader.SetValue(null,old); }
        }
    }

    private static void ThrowBindingConflictPreservesTheOriginalThrow()
    {
        var f=new Fixture(20); var input=Plugin.Assembly.GetType("TheRadiance.FaceLaserInput",true);
        var reader=input.GetField("Reader",All); var oldReader=(Func<KeyCode,bool>)reader.GetValue(null);
        var conflict=input.GetField("ThrowConflictReader",All); var oldConflict=(Func<Player,KeyCode,bool>)conflict.GetValue(null);
        bool keyDown=true, clash=true;
        reader.SetValue(null,new Func<KeyCode,bool>(key=>key==KeyCode.L&&keyDown));
        conflict.SetValue(null,new Func<Player,KeyCode,bool>((_,__)=>clash));
        try {
            f.Update(throwHeld:true,directionX:1);
            Check(f.LaserPhase=="Ready","conflicting throw key started laser");
            Check(f.SwordFeedback=="NoTarget","disabled laser conflict stole throw action");
            clash=false;
            f.Update(throwHeld:true,directionX:1);
            Check(f.LaserPhase=="Ready","held key became a delayed cast after conflict removal");
            keyDown=false; f.Update(throwHeld:false,directionX:1);
            keyDown=true; f.Update(throwHeld:false,directionX:1);
            Check(f.LaserPhase=="Telegraph","new key edge after releasing the conflict did not cast");
        } finally { reader.SetValue(null,oldReader); conflict.SetValue(null,oldConflict); }
    }

    private static void ExactCostDeathRunsThroughPlayerUpdate()
    {
        var f=new Fixture(6, interceptDie:true); var input=Plugin.Assembly.GetType("TheRadiance.FaceLaserInput",true);
        var reader=input.GetField("Reader",All); var old=(Func<KeyCode,bool>)reader.GetValue(null); bool down=true;
        reader.SetValue(null,new Func<KeyCode,bool>(key=>key==KeyCode.L&&down));
        try {
            double attemptedInfectionRecovery=double.NaN;
            ((DeathInterceptPlayer)f.Player).BeforeDie=()=>attemptedInfectionRecovery=(double)Plugin.GetMethod("RecoverFaith",All).Invoke(f.PluginInstance,new object[]{f.Player,5d});
            f.Update(false,1); down=false; for(int i=0;i<8;i++)f.Update(false,1);
            Near(0,f.Faith); Check(f.IsDead && f.DeathCalls==1,$"exact-cost final shot did not invoke Player.Die once (dead={f.IsDead}, calls={f.DeathCalls}, phase={f.LaserPhase})");
            Near(0,attemptedInfectionRecovery); Near(0,f.Faith);
        } finally { reader.SetValue(null,old); }
    }

    private static void RoomChangeCancelsTheOwnedWarning()
    {
        var f=new Fixture(20); var input=Plugin.Assembly.GetType("TheRadiance.FaceLaserInput",true);
        var reader=input.GetField("Reader",All); var old=(Func<KeyCode,bool>)reader.GetValue(null); bool keyDown=true;
        reader.SetValue(null,new Func<KeyCode,bool>(key=>key==KeyCode.L&&keyDown));
        try {
            f.Update(throwHeld:false,directionX:1); Check(f.LaserPhase=="Telegraph","Plugin did not create room-owned warning");
            keyDown=false; f.ChangeRoom(); f.Update(throwHeld:false,directionX:1);
            Check(f.LaserPhase=="Ready","room transition did not cancel the active warning"); Near(20,f.Faith);
        } finally { reader.SetValue(null,old); }
    }

    internal static void SharedTeleportMeditationThroughPlayerUpdate()
    {
        var inputBoundary=Plugin.Assembly.GetType("TheRadiance.FaceLaserInput",true);
        var reader=inputBoundary.GetField("Reader",All);object oldReader=reader.GetValue(null);
        var grabProperty=Plugin.GetProperty("PhysicalGrabOverride",All);object oldGrab=grabProperty.GetValue(null);
        var keyProperty=Plugin.GetProperty("KeyboardGrabBindingOverride",All);object oldBinding=keyProperty.GetValue(null);
        var throwProperty=Plugin.GetProperty("PhysicalThrowOverride",All);object oldThrow=throwProperty.GetValue(null);
        var release=inputBoundary.GetField("ThrowReleaseReader",All);object oldRelease=release.GetValue(null);
        bool meditationDown=true,grabDown=false;KeyCode grabBinding=KeyCode.F;
        reader.SetValue(null,new Func<KeyCode,bool>(key=>key==KeyCode.F&&meditationDown));
        release.SetValue(null,new Func<Player,bool>(_=>false));
        throwProperty.SetValue(null,new Func<Player,bool>(_=>false));
        grabProperty.SetValue(null,new Func<Player,bool>(_=>grabDown));
        keyProperty.SetValue(null,new Func<Player,KeyCode?>(_=>grabBinding));
        try
        {
            var f=new Fixture(30);Set(f.PluginInstance,"Logger",new ManualLogSource("SharedTeleportMeditationTests"));
            ((ConfigEntry<double>)Plugin.GetField("meditationRecovery",All).GetValue(f.PluginInstance)).Value=1d;
            f.Update(false,1); // F is down, but the native Grab action is not.
            Check(!f.TeleportPreviewPresent,"keyboard meditation key substituted for an unpressed native Grab action");
            Check(!f.Meditating,"shared gesture meditated before the threshold");
            grabDown=true;f.Update(false,1);
            Check(f.TeleportPreviewPresent&&f.TeleportPreviewValid&&f.TeleportPreviewTargetSafe,
                "actual PlayerUpdate did not create a valid safe native-Grab preview");
            Check(f.TeleportOccupied&&!f.Meditating,"actual preview did not exclude FaithState meditation");
            double faithBefore=f.Faith;
            grabBinding=KeyCode.G;f.Update(false,1); // F and the old action remain down; binding change is not release.
            Check(!f.TeleportOccupied&&!f.TeleportPreviewPresent,"changing Grab binding failed to cancel the old preview");
            Check(!f.Meditating&&Math.Abs(f.Faith-faithBefore)<1e-8,"binding change synthesized a cast or meditation");

            meditationDown=false;grabDown=false;f.Update(false,0);f.Update(false,0);
            grabBinding=KeyCode.F;meditationDown=false;grabDown=true;
            f.Update(false,1); // Native controller/action input works without global F.
            Check(f.TeleportPreviewPresent&&f.TeleportPreviewValid&&!f.Meditating,
                "native Grab action did not preview independently of the keyboard meditation key");
        }
        finally { reader.SetValue(null,oldReader);grabProperty.SetValue(null,oldGrab);keyProperty.SetValue(null,oldBinding);release.SetValue(null,oldRelease);throwProperty.SetValue(null,oldThrow); }

        reader.SetValue(null,new Func<KeyCode,bool>(key=>key==KeyCode.F&&meditationDown));
        release.SetValue(null,new Func<Player,bool>(_=>false));
        throwProperty.SetValue(null,new Func<Player,bool>(_=>false));
        grabProperty.SetValue(null,new Func<Player,bool>(_=>grabDown));
        keyProperty.SetValue(null,new Func<Player,KeyCode?>(_=>grabBinding));
        try
        {
            var paused=new Fixture(30);Set(paused.PluginInstance,"Logger",new ManualLogSource("SharedGesturePauseTests"));
            paused.SetGamePaused(true);meditationDown=true;grabDown=true;
            paused.RunPausedGameUpdate(true,KeyCode.F); // Real RainWorldGameUpdate hook observes while PlayerUpdate is skipped.
            paused.SetGamePaused(false);paused.Update(false,0);
            Check(!paused.TeleportPreviewPresent&&!paused.Meditating,"pause-start F created an immediate gesture on resume");
            paused.Update(false,1);paused.Update(false,0);
            Check(!paused.TeleportPreviewPresent&&!paused.Meditating,"direction during the held paused gesture synthesized a preview");
            meditationDown=false;grabDown=false;paused.Update(false,0);
            meditationDown=true;grabDown=true;paused.Update(false,1);
            Check(paused.TeleportPreviewPresent&&paused.TeleportPreviewValid,
                "real release followed by a fresh shared press did not restore teleport");
        }
        finally { reader.SetValue(null,oldReader);grabProperty.SetValue(null,oldGrab);keyProperty.SetValue(null,oldBinding);release.SetValue(null,oldRelease);throwProperty.SetValue(null,oldThrow); }

        reader.SetValue(null,new Func<KeyCode,bool>(key=>key==KeyCode.F&&meditationDown));
        release.SetValue(null,new Func<Player,bool>(_=>false));
        throwProperty.SetValue(null,new Func<Player,bool>(_=>false));
        grabProperty.SetValue(null,new Func<Player,bool>(_=>grabDown));
        keyProperty.SetValue(null,new Func<Player,KeyCode?>(_=>grabBinding));
        try
        {
            meditationDown=true;grabDown=true;grabBinding=KeyCode.F;
            var preparing=new Fixture(30);Set(preparing.PluginInstance,"Logger",new ManualLogSource("TeleportPreparationMutexTests"));
            var save=preparing.Player.room.game.GetStorySession.saveState.deathPersistentSaveData;save.karma=0;
            preparing.ConfigureDarkness();
            preparing.Update(false,1);
            Check(preparing.TeleportPreviewPresent&&preparing.TeleportPreviewValid&&preparing.TeleportPreviewTargetSafe,
                "darkness-preparation case failed to produce a safe effective preview");
            preparing.AcknowledgeDisplayedTeleportMarker();
            Check(preparing.TeleportPreviewAcknowledged,"production preview draw callback did not record the displayed safe target");
            meditationDown=false;grabDown=false;preparing.Update(false,1);
            object profile=Plugin.GetMethod("WeaknessFor",All).Invoke(preparing.PluginInstance,new object[]{preparing.Player});
            double windup=(double)profile.GetType().GetField("AddedWindup",All).GetValue(profile);
            Check(preparing.TeleportOccupied&&preparing.TeleportPreparationRemaining>.2,
                $"release did not enter preparation: occupied={preparing.TeleportOccupied}, remaining={preparing.TeleportPreparationRemaining}, windup={windup}, drawn={preparing.TeleportPreviewAcknowledged}");
            grabBinding=KeyCode.G;meditationDown=true;
            for(int i=0;i<8;i++)preparing.Update(false,0);
            Check(preparing.TeleportOccupied&&preparing.TeleportPreparationRemaining>0,
                "preparation unexpectedly completed before the 0.2-second meditation decision");
            Check(!preparing.Meditating,"real PlayerUpdate began FaithState meditation during TeleportSystem.Preparing");
        }
        finally { reader.SetValue(null,oldReader);grabProperty.SetValue(null,oldGrab);keyProperty.SetValue(null,oldBinding);release.SetValue(null,oldRelease);throwProperty.SetValue(null,oldThrow); }
    }

    internal static void MeditationPresentationThroughPlayerUpdate()
    {
        var inputBoundary = Plugin.Assembly.GetType("TheRadiance.FaceLaserInput", true);
        var reader = inputBoundary.GetField("Reader", All);
        var conflict = inputBoundary.GetField("ThrowConflictReader", All);
        var release = inputBoundary.GetField("ThrowReleaseReader", All);
        var physical = Plugin.GetProperty("PhysicalThrowOverride", All);
        object oldReader = reader.GetValue(null), oldConflict = conflict.GetValue(null);
        object oldRelease = release.GetValue(null), oldPhysical = physical.GetValue(null);
        bool held = true;
        reader.SetValue(null, new Func<KeyCode, bool>(key => key == KeyCode.F && held));
        conflict.SetValue(null, new Func<Player, KeyCode, bool>((_, __) => false));
        physical.SetValue(null, new Func<Player, bool>(_ => false));
        try
        {
            var f = new Fixture(30);
            Set(f.PluginInstance, "Logger", new ManualLogSource("MeditationPresentationTests"));
            var plagueType = Plugin.Assembly.GetType("TheRadiance.PlagueSystem", true);
            object plague = Activator.CreateInstance(plagueType, All, null, new object[] {
                new Func<Player, bool>(p => ReferenceEquals(p, f.Player)),
                new Func<Player, double, double>((_, amount) => amount), 0.25f, 1d, 5d, 30d, 120f, null
            }, null);
            Set(f.PluginInstance, "plague", plague);
            FeedbackProbeCreature distantTarget = f.AddTarget(800f);
            var plagueHosts = (IDictionary)plagueType.GetField("hosts", All).GetValue(plague);
            var data = f.Player.room.game.GetStorySession.saveState.deathPersistentSaveData;
            ((ConfigEntry<double>)Plugin.GetField("meditationRecovery", All).GetValue(f.PluginInstance)).Value = 1d;
            int requests = 0, stops = 0;
            bool playing = false, missing = false;
            Func<Room, Vector2, Tuple<Func<bool>, Action>> audio = (room, position) => {
                Check(room == f.Player.room && position == f.Player.mainBodyChunk.pos, "wrong meditation audio origin");
                requests++;
                if (missing) return null;
                playing = true;
                return Tuple.Create<Func<bool>, Action>(() => playing, () => { playing = false; stops++; });
            };
            Type type = Plugin.Assembly.GetType("TheRadiance.MeditationPresentation", true);
            object presentation = Activator.CreateInstance(type, All, null, new object[] { (Action<string>)(_ => { }), audio }, null);
            Set(f.PluginInstance, "meditationPresentation", presentation);
            data.karma = 9;
            for (int i=0;i<7;i++) f.Update(false,1);
            Check(!plagueHosts.Contains(distantTarget.abstractCreature), "holding the key before FaithState enters meditation must not scream");
            f.Update(false,1);
            Check(f.Meditating && requests == 1, "0.2-second held key did not request exactly one meditation start");
            Check(plagueHosts.Contains(distantTarget.abstractCreature), "real PlayerUpdate meditation edge did not infect an out-of-range room target");
            f.Update(false,1);
            Check(requests == 1, "held key repeated sound");
            Check(f.Room.updateList.FindAll(item => item.GetType().Name == "MeditationScreamRing").Count == 1,
                "continued meditation created another scream ring");
            f.SetPaused(true);
            f.RunPausedGameUpdate(true,KeyCode.F);
            f.Update(false,1); // PlayerUpdate is skipped by the native game loop; this clears only FaithState's transient flag.
            Check(!f.Meditating && requests == 1, "pause must not request sound");
            f.SetPaused(false);
            f.Update(false,1);
            Check(f.Meditating && requests == 1, "resume must preserve selected meditation");
            data.karma = 8; f.Update(false,1);
            Check(f.Meditating && requests == 1, "drop to tier 9 must preserve real meditation");
            data.karma = 9; f.Update(false,1);
            Check(f.Meditating && requests == 1, "upgrade mid-meditation must not request sound");
            Check(f.Room.updateList.FindAll(item => item.GetType().Name == "MeditationScreamRing").Count == 1,
                "tier changes during one meditation must not create another scream");
            held = false; f.Update(false,1);
            Check(!f.Meditating && requests == 1, "release must stop meditation without another request");
            FeedbackProbeCreature reentryTarget = f.AddTarget(850f);
            held = true;
            for (int i=0;i<8;i++) f.Update(false,1);
            Check(f.Meditating && requests == 1 && playing, "restart must not interrupt or overlap active audio");
            Check(plagueHosts.Contains(reentryTarget.abstractCreature), "a fresh successful meditation entry must scream even while the prior start audio is still active");
            Check(f.Room.updateList.FindAll(item => item.GetType().Name == "MeditationScreamRing").Count == 2,
                "ending and re-entering meditation must create one new scream");
            playing = false; f.Update(false,1);
            Check(requests == 1, "completion during a held meditation must not replay");
            held = false; f.Update(false,1); held = true;
            for (int i=0;i<8;i++) f.Update(false,1);
            Check(f.Meditating && requests == 2, "new edge after actual completion must request once");
            held = false; data.karma = 8; f.Update(false,1);
            data.karma = 9; held = true;
            for (int i=0;i<8;i++) f.Update(false,1);
            Check(f.Meditating && requests == 2, "drop and regain tier must not clear audio occupancy");
            type.GetMethod("ClearSession", All).Invoke(presentation, new object[] { f.Player.room.game });
            Check(stops == 1 && !playing, "session must release its own sound");
            missing = true; f.Update(false,1);
            Check(requests == 3 && !playing, "missing clip must still allow a start attempt");
            held = false; f.Update(false,1); held = true; missing = false;
            for (int i=0;i<8;i++) f.Update(false,1);
            Check(requests == 4 && playing, "missing clip must not leave an occupancy lock");
        }
        finally
        {
            reader.SetValue(null, oldReader); conflict.SetValue(null, oldConflict);
            release.SetValue(null, oldRelease); physical.SetValue(null, oldPhysical);
        }
    }
    internal sealed class Fixture
    {
        private readonly object plugin = Program.Bare<TheRadiance.Plugin>();
        private readonly Player player;
        private Room room = Program.Bare<Room>();
        private object faith;
        private readonly object laser, sword;
        private static readonly ConstructorInfo FaithCtor = Plugin.Assembly.GetType("TheRadiance.FaithState", true)
            .GetConstructor(All, null, new[] { typeof(double), typeof(double) }, null);

        internal ConfigFile ConfigureDarkness()
        {
            string directory=System.IO.Path.GetFullPath(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"..","..","..","..","..","artifacts","darkness"));
            System.IO.Directory.CreateDirectory(directory);var cfg=new ConfigFile(System.IO.Path.Combine(directory,"laser.cfg"),false);cfg.SaveOnConfigSet=false;
            var type=Plugin.Assembly.GetType("TheRadiance.DarknessSystem",true);
            object system=Activator.CreateInstance(type,All,null,new object[]{cfg,(Func<Player,bool>)(p=>p==player)},null);Set(plugin,"darkness",system);
            cfg.Bind("DarknessWeakness","TestDarkness",-1d).Value=1;
            object flying=Activator.CreateInstance(Plugin.Assembly.GetType("TheRadiance.FlightState",true),true);
            for(int i=0;i<12;i++)type.GetMethod("Tick",All).Invoke(system,new[]{(object)player,.025d,true,false,flying});
            return cfg;
        }

        private object darkFlight;
        internal void StartDarkFlight()
        {
            darkFlight=Activator.CreateInstance(Plugin.Assembly.GetType("TheRadiance.FlightState",true),true);
            darkFlight.GetType().GetMethod("UpdateToggle",All).Invoke(darkFlight,new object[]{true,true,true,true,true});AddToTable("flightStates",player.abstractCreature,darkFlight);
        }
        internal bool DarkFlying=>(bool)darkFlight.GetType().GetProperty("IsFlying",All).GetValue(darkFlight);
        internal bool DarkInterrupted
        {
            get{var system=Plugin.GetField("darkness",All).GetValue(plugin);return (bool)system.GetType().GetMethod("ControlsInterrupted",All).Invoke(system,new object[]{player});}
        }
        internal Fixture(double initialFaith, bool interceptDie = false, string configDirectory = "artifacts")
        {
            player = interceptDie ? (Player)Program.Bare<DeathInterceptPlayer>() : Program.Bare<Player>();
            var inputReader=Plugin.Assembly.GetType("TheRadiance.FaceLaserInput",true);
            inputReader.GetField("ThrowConflictReader",All).SetValue(null,new Func<Player,KeyCode,bool>((_,__)=>false));
            var abstractCreature = Program.Bare<AbstractCreature>(); abstractCreature.realizedCreature = player;
            abstractCreature.state = Program.Bare<PlayerState>();
            player.abstractPhysicalObject = abstractCreature; player.SlugCatClass = new SlugcatStats.Name("Radiance");
            Set(player, "bodyChunks", new[] { new BodyChunk(player, 0, new Vector2(100, 100), 5f, 1f),
                new BodyChunk(player, 1, new Vector2(100, 80), 5f, 1f) });
            player.room = room; Set(player, "stun", 0); Set(player, "dead", false);
            var roomAbs = Program.Bare<AbstractRoom>(); roomAbs.creatures = new List<AbstractCreature>();
            roomAbs.size = new RWCustom.IntVector2(30,30);
            room.Tiles = new Room.Tile[30,30];
            for(int x=0;x<30;x++)for(int y=0;y<30;y++)room.Tiles[x,y]=new Room.Tile(x,y,y==0?Room.Tile.TerrainType.Solid:Room.Tile.TerrainType.Air,false,false,false,0,0);
            roomAbs.creatures.Add(abstractCreature); Set(room, "abstractRoom", roomAbs);
            Set(room, "updateList", new List<UpdatableAndDeletable>()); Set(room, "drawableObjects", new List<IDrawable>());
            SetPhysicalObjects(room);
            var game = Program.Bare<RainWorldGame>(); game.session = Program.Bare<StoryGameSession>();
            var radianceName = new SlugcatStats.Name("Radiance", false);
            var radianceSave = Program.Bare<SaveState>(); radianceSave.saveStateNumber = radianceName;
            var persistent = new DeathPersistentSaveData(radianceName) { karma = 9, karmaCap = 9 };
            persistent.unrecognizedSaveStrings.Add("THERADIANCE_SKILL_LEARNING_V1<dpB>10");
            radianceSave.deathPersistentSaveData = persistent;
            Set(game.session, "saveStateNumber", radianceName); Set(game.session, "saveState", radianceSave);
            Set(game.session,"Players",new List<AbstractCreature>{abstractCreature});
            Set(game, "cameras", new RoomCamera[0]); game.rainWorld = Program.Bare<RainWorld>();
            Set(game,"paused",false);
            game.rainWorld.Shaders = new Dictionary<string,FShader>(); Set(room, "game", game);
            Set(room,"Width",30); Set(room,"Height",30);
            var grabbedType = player.GetType().GetField("grabbedBy", All)?.FieldType ?? player.GetType().GetProperty("grabbedBy", All)?.PropertyType;
            if (grabbedType != null) Set(player, "grabbedBy", Activator.CreateInstance(grabbedType));
            SetInput(throwHeld: false, directionX: 0);

            System.IO.Directory.CreateDirectory(configDirectory);
            var config = new ConfigFile(System.IO.Path.Combine(configDirectory, "face-laser-native-test.cfg"), false);
            if(configDirectory!="artifacts")config.SaveOnConfigSet=false;
            Set(plugin, "initialFaith", config.Bind("Faith", "InitialFaith", initialFaith));
            Set(plugin, "passiveDecay", config.Bind("Faith", "DecayPerSecond", 0d));
            Set(plugin, "meditationKey", config.Bind("Meditation", "Key", KeyCode.F));
            // Disable meditation recovery so the no-Unity fixture never constructs a LightSource.
            var recovery = config.Bind("Meditation", "RecoveryPerSecond", 0d); recovery.Value = 0d;
            Set(plugin, "meditationRecovery", recovery);
            Set(plugin, "swordCost", config.Bind("FlyingSword", "FaithCost", 2d));
            Set(plugin, "swordCooldown", config.Bind("FlyingSword", "CooldownSeconds", 0.4d));
            Set(plugin, "swordDamage", config.Bind("FlyingSword", "Damage", 10f));
            Set(plugin, "faceLaserKey", config.Bind("FaceLaser", "Key", KeyCode.L));
            var configuredLaserCost = config.Bind("FaceLaser", "FaithCost", 6d);
            configuredLaserCost.Value = 6d; // Pin this fixture to the deployed 0.6.2 contract, independent of stale local fixture config.
            Set(plugin, "faceLaserCost", configuredLaserCost);
            Set(plugin, "faceLaserTelegraph", config.Bind("FaceLaser", "TelegraphSeconds", 0.2d));
            Set(plugin, "faceLaserCooldown", config.Bind("FaceLaser", "CooldownSeconds", 1d));
            Set(plugin, "faceLaserDamage", config.Bind("FaceLaser", "Damage", 10f));
            Set(plugin, "faceLaserWidth", config.Bind("FaceLaser", "BeamWidth", 8f));
            Set(plugin, "faceLaserFlash", config.Bind("FaceLaser", "FlashSeconds", 0.15d));
            Set(plugin, "groundSkillsKey", config.Bind("GroundSkills", "Key", KeyCode.I));
            Set(plugin, "orbHoldSeconds", config.Bind("HomingOrb", "HoldSeconds", 0.35d));
            Set(plugin, "orbCost", config.Bind("HomingOrb", "FaithCost", 6d));
            Set(plugin, "orbCooldown", config.Bind("HomingOrb", "CooldownSeconds", 1.5d));
            Set(plugin, "orbDamage", config.Bind("HomingOrb", "Damage", 10f));
            Set(plugin, "orbRadius", config.Bind("HomingOrb", "ExplosionRadius", 100f));
            Set(plugin, "orbSpeed", config.Bind("HomingOrb", "SpeedPerTick", 12f));
            Set(plugin, "orbLifetime", config.Bind("HomingOrb", "LifetimeSeconds", 4d));
            Set(plugin, "spikesCost", config.Bind("GroundSpikes", "FaithCost", 8d));
            Set(plugin, "spikesDamage", config.Bind("GroundSpikes", "Damage", 10f));
            Set(plugin, "spikesTelegraph", config.Bind("GroundSpikes", "TelegraphSeconds", 0.3d));
            Set(plugin, "spikesCooldown", config.Bind("GroundSpikes", "CooldownSeconds", 2d));
            Set(plugin, "maxSpikeAnchors", config.Bind("GroundSpikes", "MaxAnchors", 256));
            Set(plugin, "spikeSpacing", config.Bind("GroundSpikes", "MinSpacing", 20f));
            Set(plugin, "spikeHeight", config.Bind("GroundSpikes", "Height", 100f));
            Set(plugin, "spikeActiveTicks", config.Bind("GroundSpikes", "ActiveTicks", 8));
            Set(plugin, "rainCost", config.Bind("SwordRain", "FaithCost", 10d));
            Set(plugin, "rainDamage", config.Bind("SwordRain", "Damage", 10f));
            Set(plugin, "rainTelegraph", config.Bind("SwordRain", "TelegraphSeconds", 0.4d));
            Set(plugin, "rainCooldown", config.Bind("SwordRain", "CooldownSeconds", 3d));
            Set(plugin, "rainLanes", config.Bind("SwordRain", "Lanes", 20));
            Set(plugin, "rainLaneSpacing", config.Bind("SwordRain", "LaneSpacing", 20f));
            Set(plugin, "maxRainLanes", config.Bind("SwordRain", "MaxLanes", 256));
            Set(plugin, "rainWidth", config.Bind("SwordRain", "LaneWidth", 8f));
            Set(plugin, "rainTravel", config.Bind("SwordRain", "TravelSeconds", 0.6d));
            Set(plugin, "rainSwordRotate180", config.Bind("SkillArtwork", "RainSwordRotate180", false));
            Set(plugin, "skillObjects", Activator.CreateInstance(Plugin.GetField("skillObjects", All).FieldType));
            Set(plugin, "plague", Activator.CreateInstance(Plugin.Assembly.GetType("TheRadiance.PlagueSystem", true), All, null,
                new object[] { new Func<Player, bool>(_ => true), new Func<Player, double, double>((_, n) => n), 0.25f, 1d, 5d, 30d, 120f, null }, null));
            Set(plugin, "labels", new Dictionary<FoodMeter, FLabel>());
            foreach (string name in new[] { "states", "swordStates", "flightStates", "meditationLights", "selfGlows", "meditationTeleportGestures", "faceLaserStates", "faceLaserEffects", "skillStates" })
            {
                FieldInfo field = Plugin.GetField(name, All); Set(plugin, name, Activator.CreateInstance(field.FieldType));
            }
            Set(plugin, "radianceDeaths", Activator.CreateInstance(Plugin.GetField("radianceDeaths", All).FieldType));
            Set(plugin, "activeRadianceDeaths", Activator.CreateInstance(Plugin.GetField("activeRadianceDeaths", All).FieldType));
            Set(plugin, "activeFaceLasers", Activator.CreateInstance(Plugin.GetField("activeFaceLasers", All).FieldType));
            Set(plugin, "activeSelfGlows", Activator.CreateInstance(Plugin.GetField("activeSelfGlows", All).FieldType));
            Type teleportType=Plugin.Assembly.GetType("TheRadiance.TeleportSystem",true);
            object teleport=Activator.CreateInstance(teleportType,All,null,new object[]{120f,5d,1d,null,null,new Func<Player,float>(_=>120f),null},null);
            teleportType.GetField("WeaknessProfile",All).SetValue(teleport,Delegate.CreateDelegate(
                teleportType.GetField("WeaknessProfile",All).FieldType,plugin,Plugin.GetMethod("WeaknessFor",All)));
            Set(plugin,"teleport",teleport);
            faith = FaithCtor.Invoke(new object[] { initialFaith, 0d });
            laser = Activator.CreateInstance(LaserState, true); sword = Activator.CreateInstance(SwordState, true);
            AddToTable("states", abstractCreature, faith); AddToTable("faceLaserStates", abstractCreature, laser);
            AddToTable("swordStates", abstractCreature, sword);
            MethodInfo stateFor=Plugin.GetMethod("StateFor",All,null,new[]{typeof(Player)},null);
            faith=stateFor.Invoke(plugin,new object[]{player});
            faith.GetType().GetField("remaining",All).SetValue(faith,(decimal)initialFaith);
        }

        internal object SkillState { get { object table=Plugin.GetField("skillStates",All).GetValue(plugin); return table.GetType().GetProperty("Item").GetValue(table,new object[]{player.abstractCreature}); } }
        internal object SwordInstance => sword;
        private object CurrentFaithState => faith;
        internal double Faith => (double)CurrentFaithState.GetType().GetProperty("Remaining", All).GetValue(CurrentFaithState);
        internal object FaithState => CurrentFaithState;
        internal object PluginInstance => plugin;
        internal Player Player => player;
        internal Room Room => room;
        internal int DeathCalls => player is DeathInterceptPlayer test ? test.Calls : 0;
        internal bool IsDead => (bool)(typeof(Player).GetField("dead",All)?.GetValue(player) ?? typeof(Player).GetProperty("dead",All).GetValue(player));
        internal int ActiveLaserCount => (int)Plugin.GetField("activeFaceLasers",All).GetValue(plugin).GetType().GetProperty("Count").GetValue(Plugin.GetField("activeFaceLasers",All).GetValue(plugin));
        internal int LaserDirectionX => (int)LaserState.GetProperty("DirectionX",All).GetValue(laser);
        internal string LaserPhase => laser.GetType().GetProperty("Phase", All).GetValue(laser).ToString();
        internal string SkillFeedback { get { object table=Plugin.GetField("skillStates",All).GetValue(plugin);object state=table.GetType().GetProperty("Item").GetValue(table,new object[]{player.abstractCreature});return (string)state.GetType().GetField("Feedback",All).GetValue(state); } }
        internal string SkillCast => SkillState.GetType().GetField("Cast",All).GetValue(SkillState).ToString();
        internal int SkillEffectCount(string name) { int count=0;foreach(object item in (IEnumerable)Plugin.GetField("skillObjects",All).GetValue(plugin))if(item?.GetType().Name==name)count++;return count; }
        internal int WarningCount { get { int count=0;foreach(object item in (IEnumerable)Plugin.GetField("skillObjects",All).GetValue(plugin))if(item?.GetType().Name=="SkillWarning"&&!((UpdatableAndDeletable)item).slatedForDeletetion)count++;return count; } }
        internal int DestroyedWarningCount { get { int count=0;foreach(object item in (IEnumerable)Plugin.GetField("skillObjects",All).GetValue(plugin))if(item?.GetType().Name=="SkillWarning"&&((UpdatableAndDeletable)item).slatedForDeletetion)count++;return count; } }
        internal bool SkillWarningActive => SkillState.GetType().GetField("Warning",All).GetValue(SkillState)!=null;
        internal double SpikesCooldown => (double)SkillState.GetType().GetField("SpikesCooldown",All).GetValue(SkillState);
        internal double RainCooldown => (double)SkillState.GetType().GetField("RainCooldown",All).GetValue(SkillState);
        internal string OrbGesture { get { object table=Plugin.GetField("skillStates",All).GetValue(plugin); object state=table.GetType().GetProperty("Item").GetValue(table,new object[]{player.abstractCreature}); object input=state.GetType().GetField("Input",All).GetValue(state); return input.GetType().GetProperty("Gesture",All).GetValue(input).ToString(); } }
        internal bool OrbPrimed { get { object table=Plugin.GetField("skillStates",All).GetValue(plugin);object state=table.GetType().GetProperty("Item").GetValue(table,new object[]{player.abstractCreature});object input=state.GetType().GetField("Input",All).GetValue(state);return (bool)input.GetType().GetProperty("OrbPrimed",All).GetValue(input); } }
        internal bool GroundSpikesCasting {
            get { object table=Plugin.GetField("skillStates",All).GetValue(plugin);object state=table.GetType().GetProperty("Item").GetValue(table,new object[]{player.abstractCreature});return state.GetType().GetField("Cast",All).GetValue(state).ToString()=="GroundSpikes"; }
        }
        private int observedOrbSpawns;
        private int ActiveOrbCount { get { object values=Plugin.GetField("skillObjects",All).GetValue(plugin); int n=0; foreach(object item in (IEnumerable)values) if(item?.GetType().Name=="HomingOrb") n++; return n; } }
        internal int OrbCount => observedOrbSpawns;
        internal double OrbCooldown { get { object table=Plugin.GetField("skillStates",All).GetValue(plugin);object state=table.GetType().GetProperty("Item").GetValue(table,new object[]{player.abstractCreature});return (double)state.GetType().GetField("OrbCooldown",All).GetValue(state); } }
        private int simulationFrame;
        internal void CaptureTrace(string label)
        {
            object table=Plugin.GetField("skillStates",All).GetValue(plugin);
            object state=table.GetType().GetProperty("Item").GetValue(table,new object[]{player.abstractCreature});
            object input=state.GetType().GetField("Input",All).GetValue(state);Type inputType=input.GetType();
            var playerInputField=typeof(Player).GetField("input",All);var playerInputProperty=typeof(Player).GetProperty("input",All);
            var packages=(Array)(playerInputField!=null?playerInputField.GetValue(player):playerInputProperty.GetValue(player));object package=packages.GetValue(0);
            var selected=(Creature)Plugin.GetMethod("NearestSkillTarget",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{player,player.mainBodyChunk.pos});
            int accepted=0;foreach(AbstractCreature abs in room.abstractRoom.creatures)if(abs.realizedCreature is FeedbackProbeCreature probe)accepted+=probe.AcceptedHits;
            Console.WriteLine($"TRACE frame={simulationFrame} event={label} L={(bool)inputType.GetField("previousL",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(input)} I={(bool)inputType.GetField("previousI",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(input)} dir={package.GetType().GetField("x",All).GetValue(package)},{package.GetType().GetField("y",All).GetValue(package)} gesture={inputType.GetProperty("Gesture",All).GetValue(input)} held={inputType.GetField("heldSeconds",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(input):0.000} primed={inputType.GetProperty("OrbPrimed",All).GetValue(input)} waiting={inputType.GetProperty("OrbWaitingForTarget",All).GetValue(input)} casting={inputType.GetProperty("IsCasting",All).GetValue(input)} cast={state.GetType().GetField("Cast",All).GetValue(state)} intent={state.GetType().GetField("LastIntent",All).GetValue(state)} cooldown={state.GetType().GetField("OrbCooldown",All).GetValue(state):0.000} faith={Faith:0.0} eligibleTarget={(selected==null?"none":selected.mainBodyChunk.pos.x.ToString("0"))} targets={room.abstractRoom.creatures.Count-1} orbSpawns={OrbCount} acceptedHits={accepted} feedback={SkillFeedback??"-"}");
        }
        internal string SwordFeedback => sword.GetType().GetProperty("Feedback", All).GetValue(sword).ToString();
        internal int SwordCount { get { int count=0; foreach(var item in room.updateList) if(item?.GetType().Name=="FlyingSword")count++; return count; } }
        internal bool ThrowLocked {
            get { object table=Plugin.GetField("skillStates",All).GetValue(plugin);object state=table.GetType().GetProperty("Item").GetValue(table,new object[]{player.abstractCreature});object input=state.GetType().GetField("Input",All).GetValue(state);return (bool)input.GetType().GetProperty("ThrowSuppressed",All).GetValue(input); }
        }
        internal bool ReleaseReaderObserved { get; private set; }
        internal bool ThrowInput {
            get { var field=typeof(Player).GetField("input",All); var prop=typeof(Player).GetProperty("input",All);
                var input=(Array)(field!=null?field.GetValue(player):prop.GetValue(player)); object current=input.GetValue(0);
                return (bool)current.GetType().GetField("thrw",All).GetValue(current); }
        }
        internal bool Meditating => (bool)CurrentFaithState.GetType().GetProperty("IsMeditating", All).GetValue(CurrentFaithState);
        internal double MeditationRecovery => (double)((ConfigEntry<double>)Plugin.GetField("meditationRecovery", All).GetValue(plugin)).Value;
        internal void SetPaused(bool value) => Set(GetGame(),"pauseUpdate",value);
        internal void SetGamePaused(bool value) => Set(GetGame(),"paused",value);
        internal void RunPausedGameUpdate(bool keyDown,KeyCode observedKey=KeyCode.L)
        {
            var boundary=Plugin.Assembly.GetType("TheRadiance.FaceLaserInput",true);
            var reader=boundary.GetField("Reader",All); var old=(Func<KeyCode,bool>)reader.GetValue(null);
            reader.SetValue(null,new Func<KeyCode,bool>(key=>key==observedKey&&keyDown));
            try {
                On.RainWorldGame.orig_Update noop=_=>{};
                On.RainWorldGame.orig_Update orig=game=>Plugin.GetMethod("TeleportGameUpdate",All).Invoke(plugin,new object[]{noop,game});
                Plugin.GetMethod("RainWorldGameUpdate",All).Invoke(plugin,new object[]{orig,GetGame()});
            } finally { reader.SetValue(null,old); }
        }
        internal bool TeleportOccupied => (bool)Plugin.GetField("teleport",All).GetValue(plugin).GetType()
            .GetMethod("IsOccupied",All).Invoke(Plugin.GetField("teleport",All).GetValue(plugin),new object[]{player});
        internal bool TeleportPreviewValid => (bool)Plugin.GetField("teleport",All).GetValue(plugin).GetType()
            .GetMethod("HasValidPreview",All).Invoke(Plugin.GetField("teleport",All).GetValue(plugin),new object[]{player});
        internal double TeleportPreparationRemaining => (double)Plugin.GetField("teleport",All).GetValue(plugin).GetType()
            .GetMethod("PreparationRemaining",All).Invoke(Plugin.GetField("teleport",All).GetValue(plugin),new object[]{player});
        internal bool TeleportPreviewTargetSafe
        {
            get {
                object tele=Plugin.GetField("teleport",All).GetValue(plugin);
                var sessions=(System.Collections.IDictionary)tele.GetType().GetField("sessions",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(tele);
                object session=sessions[player];Vector2 target=(Vector2)session.GetType().GetField("Shown",All).GetValue(session);
                return (bool)tele.GetType().GetMethod("ValidDestination",BindingFlags.Static|BindingFlags.NonPublic)
                    .Invoke(null,new object[]{room,player,target,120f});
            }
        }
        internal bool TeleportPreviewPresent
        {
            get {
                object tele=Plugin.GetField("teleport",All).GetValue(plugin);
                var sessions=(System.Collections.IDictionary)tele.GetType().GetField("sessions",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(tele);
                object session=sessions[player];object preview=session.GetType().GetField("Preview",All).GetValue(session);
                return preview!=null && !((UpdatableAndDeletable)preview).slatedForDeletetion;
            }
        }
        internal bool TeleportPreviewAcknowledged
        {
            get {
                object tele=Plugin.GetField("teleport",All).GetValue(plugin);
                var sessions=(System.Collections.IDictionary)tele.GetType().GetField("sessions",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(tele);
                return sessions.Contains(player) && (bool)sessions[player].GetType().GetField("HasDrawn",All).GetValue(sessions[player]);
            }
        }
        internal void AcknowledgeDisplayedTeleportMarker()
        {
            object tele=Plugin.GetField("teleport",All).GetValue(plugin);
            var sessions=(System.Collections.IDictionary)tele.GetType().GetField("sessions",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(tele);
            object session=sessions[player];object preview=session.GetType().GetField("Preview",All).GetValue(session);
            Vector2 target=(Vector2)session.GetType().GetField("Shown",All).GetValue(session);
            Delegate drawn=(Delegate)preview.GetType().GetField("onDrawn",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(preview);
            if(drawn==null)throw new Exception("The production preview did not install its draw acknowledgement.");
            drawn.DynamicInvoke(preview,target,true);
        }
        internal void SetShelterDoorMoving(bool moving)
        {
            if(!moving) { Set(room,"shelterDoor",null); return; }
            var door=Program.Bare<ShelterDoor>(); Set(door,"closedFac",0.5f); Set(room,"shelterDoor",door);
        }
        internal void ShutdownGame()
        {
            On.RainWorldGame.orig_ShutDownProcess orig=_=>{};
            Plugin.GetMethod("RainWorldGameShutDownProcess",All).Invoke(plugin,new object[]{orig,GetGame()});
        }
        internal void RecoverFaith(double amount)
        {
            Plugin.GetMethod("RecoverFaith",All).Invoke(plugin,new object[]{player,amount});
        }
        internal bool SpendFaith(double amount) => (bool)faith.GetType().GetMethod("TrySpend",All).Invoke(faith,new object[]{amount});
        internal FeedbackProbeCreature AddTarget(float x=200) { var c=(FeedbackProbeCreature)Program.Bare<FeedbackProbeCreature>(); var abs=Program.Bare<AbstractCreature>(); abs.creatureTemplate=Program.Bare<CreatureTemplate>(); var health=new HealthState(abs);health.health=.1f;abs.state=health; abs.realizedCreature=c; Set(abs,"rippleLayer",0); Set(c,"abstractPhysicalObject",abs); Set(c,"room",room); Set(c,"bodyChunks",new[]{new BodyChunk(c,0,new Vector2(x,100),5f,1f)}); Set(c,"canBeHitByWeapons",true); room.abstractRoom.creatures.Add(abs); return c; }
        internal void AddSwordTarget(){var target=AddTarget();room.physicalObjects[0].Add(target);}
        internal void RemoveTarget(Creature target) { room.abstractRoom.creatures.Remove(target.abstractCreature); }
        internal Creature LatestOrbTarget() { object latest=null;foreach(object item in (IEnumerable)Plugin.GetField("skillObjects",All).GetValue(plugin))if(item?.GetType().Name=="HomingOrb")latest=item;return (Creature)latest.GetType().GetField("target",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(latest); }
        internal void UpdateLatestOrb(int ticks) { object latest=null;foreach(object item in (IEnumerable)Plugin.GetField("skillObjects",All).GetValue(plugin))if(item?.GetType().Name=="HomingOrb")latest=item;if(latest==null)throw new Exception("No current Plugin-spawned HomingOrb to update");for(int i=0;i<ticks&&!((UpdatableAndDeletable)latest).slatedForDeletetion;i++)((UpdatableAndDeletable)latest).Update(false); }
        internal void SetStunned(bool value) => Set(player,"stun",value?10:0);
        internal void ChangeRoom()
        {
            var next=Program.Bare<Room>(); var abs=Program.Bare<AbstractRoom>(); abs.creatures=new List<AbstractCreature>(); abs.size=new RWCustom.IntVector2(30,30);
            Set(next,"abstractRoom",abs); Set(next,"updateList",new List<UpdatableAndDeletable>()); Set(next,"drawableObjects",new List<IDrawable>()); SetPhysicalObjects(next);
            Set(next,"game",GetGame()); Set(next,"Width",30); Set(next,"Height",30);
            next.Tiles=new Room.Tile[30,30];for(int x=0;x<30;x++)for(int y=0;y<30;y++)next.Tiles[x,y]=new Room.Tile(x,y,Room.Tile.TerrainType.Air,false,false,false,0,0);
            Set(player,"room",next);room=next;
        }
        private static void SetPhysicalObjects(Room value)
        {
            var layers = new List<PhysicalObject>[8];
            for (int i = 0; i < layers.Length; i++) layers[i] = new List<PhysicalObject>();
            Set(value, "physicalObjects", layers);
        }
        private RainWorldGame GetGame() {
            var field=typeof(Room).GetField("game",All); return (RainWorldGame)(field!=null?field.GetValue(room):typeof(Room).GetProperty("game",All).GetValue(room));
        }
        internal void Update(bool throwHeld, int directionX, bool physicalThrowReleased = false, int directionY = 0)
        {
            simulationFrame++;
            Type inputBoundary=Plugin.Assembly.GetType("TheRadiance.FaceLaserInput",true);
            // Per call test signal emulates the result of the production GetActive/GetButton(4) reader.
            ReleaseReaderObserved=false;
            inputBoundary.GetField("ThrowReleaseReader",All).SetValue(null,new Func<Player,bool>(_=>{ReleaseReaderObserved=true;return physicalThrowReleased;}));
            SetInput(throwHeld, directionX, directionY);
            On.Player.orig_Update orig = (_, __) => { };
            int beforeOrbs=ActiveOrbCount;
            try { Plugin.GetMethod("PlayerUpdate", All).Invoke(plugin, new object[] { orig, player, false }); }
            catch (TargetInvocationException e) when (e.InnerException is SecurityException &&
                e.InnerException.TargetSite?.Name == "UpdateMeditationLight")
            {
                // Rain World implements its LightSource/Player null checks with Unity ECalls.
                // PlayerUpdate has already completed attack arbitration and faith updates before this unrelated render-only hook.
            }
            int afterOrbs=ActiveOrbCount;if(afterOrbs>beforeOrbs)observedOrbSpawns+=afterOrbs-beforeOrbs;
            if(afterOrbs>beforeOrbs)CaptureTrace("PlayerUpdate-spawn");
        }
        private void SetInput(bool throwHeld, int directionX, int directionY = 0)
        {
            var field = typeof(Player).GetField("input", All); var property = typeof(Player).GetProperty("input", All);
            Type inputType = field?.FieldType ?? property?.PropertyType ?? throw new Exception("Missing native Player.input member");
            Type packageType = inputType.GetElementType();
            Array input = Array.CreateInstance(packageType, 2); object now = Activator.CreateInstance(packageType);
            Set(now, "thrw", throwHeld); Set(now, "x", directionX); Set(now, "y", directionY); input.SetValue(now, 0); input.SetValue(Activator.CreateInstance(packageType), 1);
            Set(player, "input", input);
        }
        private void AddToTable(string name, AbstractCreature key, object value)
        {
            object table = Plugin.GetField(name, All).GetValue(plugin);
            MethodInfo add = table.GetType().GetMethod("Add", new[] { typeof(AbstractCreature), value.GetType() })
                ?? Array.Find(table.GetType().GetMethods(), method => method.Name == "Add" && method.GetParameters().Length == 2);
            add.Invoke(table, new[] { (object)key, value });
        }
    }

    private sealed class DeathInterceptPlayer : Player
    {
        public DeathInterceptPlayer(AbstractCreature abstractCreature, World world) : base(abstractCreature, world) { }
        internal int Calls;
        internal Action BeforeDie;
        public override void Die()
        {
            Calls++; BeforeDie?.Invoke();
            dead=true;
            ((CreatureState)abstractCreature.state).Die();
        }
    }

    private static void Set(object target, string name, object value)
    {
        for (Type t = target.GetType(); t != null; t = t.BaseType)
        {
            var field = t.GetField(name, All | BindingFlags.DeclaredOnly) ?? t.GetField("<" + name + ">k__BackingField", All | BindingFlags.DeclaredOnly);
            if (field != null) { field.SetValue(target, value); return; }
            var prop = t.GetProperty(name, All | BindingFlags.DeclaredOnly);
            if (prop?.GetSetMethod(true) != null) { prop.GetSetMethod(true).Invoke(target, new[] { value }); return; }
        }
        throw new Exception("Unknown fixture member " + target.GetType().Name + "." + name);
    }
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static void Near(double expected, double actual) { if (Math.Abs(expected - actual) > 0.001) throw new Exception($"expected {expected}, got {actual}"); }
}

internal sealed class FeedbackProbeCreature : Creature
{
    private FeedbackProbeCreature() : base(null, null) { }
    internal int AcceptedHits;
    internal bool MoveChunkOnDeath;
    public override void Die() { dead=true; if(MoveChunkOnDeath)mainBodyChunk.pos+=new Vector2(1000,1000); }
    public override void Violence(BodyChunk source, Vector2? momentum, BodyChunk hitChunk,
        PhysicalObject.Appendage.Pos appendage, DamageType type, float damage, float stun)
    {
        AcceptedHits++;
        if(abstractCreature.state is HealthState health){health.health-=damage;if(health.health<=0)Die();}
    }
}
