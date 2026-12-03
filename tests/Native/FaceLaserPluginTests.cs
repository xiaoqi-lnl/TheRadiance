using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Serialization;
using System.Security;
using BepInEx.Configuration;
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
        } finally { physical.SetValue(null,old); conflict.SetValue(null,oldConflict); }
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

    private static void ShutdownReleasesOwnedEffects()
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

    private sealed class Fixture
    {
        private readonly object plugin = Program.Bare<TheRadiance.Plugin>();
        private readonly Player player;
        private readonly Room room = Program.Bare<Room>();
        private readonly object faith, laser, sword;
        private static readonly ConstructorInfo FaithCtor = Plugin.Assembly.GetType("TheRadiance.FaithState", true)
            .GetConstructor(All, null, new[] { typeof(double), typeof(double) }, null);

        internal Fixture(double initialFaith, bool interceptDie = false)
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
            roomAbs.creatures.Add(abstractCreature); Set(room, "abstractRoom", roomAbs);
            Set(room, "updateList", new List<UpdatableAndDeletable>()); Set(room, "drawableObjects", new List<IDrawable>());
            SetPhysicalObjects(room);
            var game = Program.Bare<RainWorldGame>(); game.session = Program.Bare<StoryGameSession>();
            Set(game.session,"Players",new List<AbstractCreature>{abstractCreature});
            Set(game, "cameras", new RoomCamera[0]); game.rainWorld = Program.Bare<RainWorld>();
            Set(game,"paused",false);
            game.rainWorld.Shaders = new Dictionary<string,FShader>(); Set(room, "game", game);
            Set(room,"Width",30); Set(room,"Height",30);
            var grabbedType = player.GetType().GetField("grabbedBy", All)?.FieldType ?? player.GetType().GetProperty("grabbedBy", All)?.PropertyType;
            if (grabbedType != null) Set(player, "grabbedBy", Activator.CreateInstance(grabbedType));
            SetInput(throwHeld: false, directionX: 0);

            System.IO.Directory.CreateDirectory("artifacts");
            var config = new ConfigFile(System.IO.Path.Combine("artifacts", "face-laser-native-test.cfg"), false);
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
            Set(plugin, "skillObjects", Activator.CreateInstance(Plugin.GetField("skillObjects", All).FieldType));
            Set(plugin, "plague", Activator.CreateInstance(Plugin.Assembly.GetType("TheRadiance.PlagueSystem", true), All, null,
                new object[] { new Func<Player, bool>(_ => true), new Func<Player, double, double>((_, n) => n), 0.25f, 1d, 5d, 120f, null }, null));
            Set(plugin, "labels", new Dictionary<FoodMeter, FLabel>());
            foreach (string name in new[] { "states", "swordStates", "flightStates", "meditationLights", "faceLaserStates", "faceLaserEffects", "skillStates" })
            {
                FieldInfo field = Plugin.GetField(name, All); Set(plugin, name, Activator.CreateInstance(field.FieldType));
            }
            Set(plugin, "activeFaceLasers", Activator.CreateInstance(Plugin.GetField("activeFaceLasers", All).FieldType));
            faith = FaithCtor.Invoke(new object[] { initialFaith, 0d });
            laser = Activator.CreateInstance(LaserState, true); sword = Activator.CreateInstance(SwordState, true);
            AddToTable("states", abstractCreature, faith); AddToTable("faceLaserStates", abstractCreature, laser);
            AddToTable("swordStates", abstractCreature, sword);
        }

        internal double Faith => (double)faith.GetType().GetProperty("Remaining", All).GetValue(faith);
        internal object PluginInstance => plugin;
        internal Player Player => player;
        internal int DeathCalls => player is DeathInterceptPlayer test ? test.Calls : 0;
        internal bool IsDead => (bool)(typeof(Player).GetField("dead",All)?.GetValue(player) ?? typeof(Player).GetProperty("dead",All).GetValue(player));
        internal int ActiveLaserCount => (int)Plugin.GetField("activeFaceLasers",All).GetValue(plugin).GetType().GetProperty("Count").GetValue(Plugin.GetField("activeFaceLasers",All).GetValue(plugin));
        internal string LaserPhase => laser.GetType().GetProperty("Phase", All).GetValue(laser).ToString();
        internal string SwordFeedback => sword.GetType().GetProperty("Feedback", All).GetValue(sword).ToString();
        internal bool ThrowLocked {
            get { object table=Plugin.GetField("skillStates",All).GetValue(plugin);object state=table.GetType().GetProperty("Item").GetValue(table,new object[]{player.abstractCreature});object input=state.GetType().GetField("Input",All).GetValue(state);return (bool)input.GetType().GetProperty("ThrowSuppressed",All).GetValue(input); }
        }
        internal bool ReleaseReaderObserved { get; private set; }
        internal bool ThrowInput {
            get { var field=typeof(Player).GetField("input",All); var prop=typeof(Player).GetProperty("input",All);
                var input=(Array)(field!=null?field.GetValue(player):prop.GetValue(player)); object current=input.GetValue(0);
                return (bool)current.GetType().GetField("thrw",All).GetValue(current); }
        }
        internal bool Meditating => (bool)faith.GetType().GetProperty("IsMeditating", All).GetValue(faith);
        internal double MeditationRecovery => (double)((ConfigEntry<double>)Plugin.GetField("meditationRecovery", All).GetValue(plugin)).Value;
        internal void SetPaused(bool value) => Set(GetGame(),"pauseUpdate",value);
        internal void SetGamePaused(bool value) => Set(GetGame(),"paused",value);
        internal void RunPausedGameUpdate(bool keyDown)
        {
            var boundary=Plugin.Assembly.GetType("TheRadiance.FaceLaserInput",true);
            var reader=boundary.GetField("Reader",All); var old=(Func<KeyCode,bool>)reader.GetValue(null);
            reader.SetValue(null,new Func<KeyCode,bool>(key=>key==KeyCode.L&&keyDown));
            try {
                On.RainWorldGame.orig_Update orig=_=>{};
                Plugin.GetMethod("RainWorldGameUpdate",All).Invoke(plugin,new object[]{orig,GetGame()});
            } finally { reader.SetValue(null,old); }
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
        internal void SetStunned(bool value) => Set(player,"stun",value?10:0);
        internal void ChangeRoom()
        {
            var next=Program.Bare<Room>(); var abs=Program.Bare<AbstractRoom>(); abs.creatures=new List<AbstractCreature>(); abs.size=new RWCustom.IntVector2(30,30);
            Set(next,"abstractRoom",abs); Set(next,"updateList",new List<UpdatableAndDeletable>()); Set(next,"drawableObjects",new List<IDrawable>()); SetPhysicalObjects(next);
            Set(next,"game",GetGame()); Set(next,"Width",30); Set(next,"Height",30); Set(player,"room",next);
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
        internal void Update(bool throwHeld, int directionX, bool physicalThrowReleased = false)
        {
            Type inputBoundary=Plugin.Assembly.GetType("TheRadiance.FaceLaserInput",true);
            // Per call test signal emulates the result of the production GetActive/GetButton(4) reader.
            ReleaseReaderObserved=false;
            inputBoundary.GetField("ThrowReleaseReader",All).SetValue(null,new Func<Player,bool>(_=>{ReleaseReaderObserved=true;return physicalThrowReleased;}));
            SetInput(throwHeld, directionX);
            On.Player.orig_Update orig = (_, __) => { };
            try { Plugin.GetMethod("PlayerUpdate", All).Invoke(plugin, new object[] { orig, player, false }); }
            catch (TargetInvocationException e) when (e.InnerException is SecurityException &&
                e.InnerException.TargetSite?.Name == "UpdateMeditationLight")
            {
                // Rain World implements its LightSource/Player null checks with Unity ECalls.
                // PlayerUpdate has already completed attack arbitration and faith updates before this unrelated render-only hook.
            }
        }
        private void SetInput(bool throwHeld, int directionX)
        {
            var field = typeof(Player).GetField("input", All); var property = typeof(Player).GetProperty("input", All);
            Type inputType = field?.FieldType ?? property?.PropertyType ?? throw new Exception("Missing native Player.input member");
            Type packageType = inputType.GetElementType();
            Array input = Array.CreateInstance(packageType, 2); object now = Activator.CreateInstance(packageType);
            Set(now, "thrw", throwHeld); Set(now, "x", directionX); input.SetValue(now, 0); input.SetValue(Activator.CreateInstance(packageType), 1);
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
