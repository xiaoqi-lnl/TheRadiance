using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using HUD;
using UnityEngine;

namespace TheRadiance;

[BepInPlugin(ModId, "The Radiance", "0.5.2")]
[BepInDependency("slime-cubed.slugbase")]
[BepInDependency("dressmyslugcat", BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BaseUnityPlugin
{
    public const string ModId = "local.theradiance";
    internal static Func<Player, KeyCode, bool> PhysicalSkillKeyOverride { get; set; }
    internal static Func<Player, bool> PhysicalThrowOverride { get; set; }
    private const string CharacterId = "Radiance";
    private const double SimulationStep = 1d / 40d;
    private readonly ConditionalWeakTable<AbstractCreature, FaithState> states = new();
    private readonly Dictionary<FoodMeter, FLabel> labels = new();
    private ConfigEntry<double> initialFaith;
    private ConfigEntry<double> passiveDecay;
    private ConfigEntry<KeyCode> meditationKey;
    private ConfigEntry<double> meditationRecovery;
    private ConfigEntry<float> jumpMultiplier;
    private ConfigEntry<double> swordCost;
    private ConfigEntry<double> swordCooldown;
    private ConfigEntry<float> swordDamage;
    private ConfigEntry<KeyCode> skillLKey, skillIKey;
    private ConfigEntry<double> orbHoldSeconds, laserCost, laserCooldown, laserTelegraph, laserFlash;
    private ConfigEntry<float> laserWidth;
    private ConfigEntry<float> laserDamage;
    private ConfigEntry<double> orbCost, orbCooldown;
    private ConfigEntry<float> orbDamage, orbRadius, orbSpeed;
    private ConfigEntry<double> orbLifetime;
    private ConfigEntry<double> spikesCost, spikesCooldown, spikesTelegraph;
    private ConfigEntry<float> spikesDamage, spikeHeight, spikeSpacing;
    private ConfigEntry<int> maxSpikeAnchors, spikeActiveTicks;
    private ConfigEntry<double> rainCost, rainCooldown, rainTelegraph;
    private ConfigEntry<float> rainDamage, rainWidth;
    private ConfigEntry<int> rainLanes;
    private ConfigEntry<double> rainTravel;
    private readonly Dictionary<AbstractCreature, SkillPlayerState> skillStates = new();
    private readonly List<UpdatableAndDeletable> skillObjects = new();
    private PlagueSystem plague;
    private FeatherTailGraphics featherTail;
    private ConfigEntry<float> flightGravityScale;
    private ConfigEntry<float> flightMaxSpeed;
    private ConfigEntry<float> flightSteering;
    private ConfigEntry<float> flightIdleDrag;
    private readonly ConditionalWeakTable<AbstractCreature, SwordAttackState> swordStates = new();
    private readonly ConditionalWeakTable<AbstractCreature, FlightState> flightStates = new();
    private readonly ConditionalWeakTable<Player, LightSource> meditationLights = new();
    private bool dmsMainMenuHooked;
    private bool dmsBindingWarningReported;
    private bool dmsBindingRegistered;

    private void OnEnable()
    {
        On.RainWorld.OnModsInit += DmsModsInit;
        initialFaith = Config.Bind("Faith", "InitialFaith", 100d,
            new ConfigDescription("Starting faith each cycle (0-100).", new AcceptableValueRange<double>(0, 100)));
        passiveDecay = Config.Bind("Faith", "DecayPerSecond", 0.4d,
            new ConfigDescription("Faith lost per simulation second. 0 disables passive decay. Applied on next cycle.", new AcceptableValueRange<double>(0, 20)));
        meditationKey = Config.Bind("Meditation", "Key", KeyCode.F,
            "Hold this key while stationary to meditate. Radiance cannot pick up items.");
        meditationRecovery = Config.Bind("Meditation", "RecoveryPerSecond", FaithState.DefaultMeditationRecovery,
            new ConfigDescription("Extra faith recovered per simulated second while meditating; passive decay still applies.", new AcceptableValueRange<double>(0, 100)));
        jumpMultiplier = Config.Bind("Movement", "JumpMultiplier", JumpTuning.DefaultMultiplier,
            new ConfigDescription("Normal standing jump vertical launch/held boost multiplier; 1 restores vanilla. Does not alter wall jumps, flips or long jumps.", new AcceptableValueRange<float>(0.5f, 3f)));
        swordCost = Config.Bind("FlyingSword", "FaithCost", 2d,
            new ConfigDescription("Faith spent per sword. No target or insufficient faith costs nothing.", new AcceptableValueRange<double>(0, 100)));
        swordCooldown = Config.Bind("FlyingSword", "CooldownSeconds", 0.4d,
            new ConfigDescription("Simulation seconds between swords while held.", new AcceptableValueRange<double>(0.1, 5)));
        swordDamage = Config.Bind("FlyingSword", "Damage", SwordAttackState.DefaultDamage,
            new ConfigDescription("Stab damage per sword.", new AcceptableValueRange<float>(0.1f, 20f)));
        skillLKey = Config.Bind("FaceLaser", "Key", KeyCode.L, "Shared key for directional laser and no-direction homing orb.");
        skillIKey = Config.Bind("GroundSkills", "Key", KeyCode.I, "Shared key for up+I ground spikes and down+I sword rain.");
        orbHoldSeconds = Config.Bind("HomingOrb", "HoldSeconds", 0.35d, new ConfigDescription("Hold L without direction this long to launch one orb.", new AcceptableValueRange<double>(0.05, 2)));
        laserCost = Config.Bind("FaceLaser", "FaithCost", 4d, new ConfigDescription("Prototype faith cost; spent only when the beam appears.", new AcceptableValueRange<double>(0,100)));
        laserDamage = Config.Bind("FaceLaser", "Damage", 10f, new ConfigDescription("Prototype native stab damage.", new AcceptableValueRange<float>(0,100)));
        laserTelegraph = Config.Bind("FaceLaser", "TelegraphSeconds", 0.2d, new ConfigDescription("Prototype warning duration in active simulation seconds.", new AcceptableValueRange<double>(0,3)));
        laserCooldown = Config.Bind("FaceLaser", "CooldownSeconds", 1d, new ConfigDescription("Prototype cooldown in active simulation seconds.", new AcceptableValueRange<double>(0,10)));
        laserWidth = Config.Bind("FaceLaser", "BeamWidth", 8f, new ConfigDescription("Prototype beam width in pixels.", new AcceptableValueRange<float>(1,32)));
        laserFlash = Config.Bind("FaceLaser", "FlashSeconds", 0.15d, new ConfigDescription("Prototype visible flash duration; damage occurs only once.", new AcceptableValueRange<double>(0.025,1)));
        orbCost = Config.Bind("HomingOrb", "FaithCost", 6d, new ConfigDescription("Prototype faith cost, checked at launch.", new AcceptableValueRange<double>(0,100)));
        orbDamage = Config.Bind("HomingOrb", "Damage", 10f, new ConfigDescription("Prototype native explosion damage.", new AcceptableValueRange<float>(0,100)));
        orbCooldown = Config.Bind("HomingOrb", "CooldownSeconds", 1.5d, new ConfigDescription("Prototype cooldown in active simulation seconds.", new AcceptableValueRange<double>(0,10)));
        orbRadius = Config.Bind("HomingOrb", "ExplosionRadius", 100f, new ConfigDescription("Prototype explosion radius in pixels.", new AcceptableValueRange<float>(10,400)));
        orbSpeed = Config.Bind("HomingOrb", "SpeedPerTick", 12f, new ConfigDescription("Prototype speed in world units per simulation tick.", new AcceptableValueRange<float>(1,40)));
        orbLifetime = Config.Bind("HomingOrb", "LifetimeSeconds", 4d, new ConfigDescription("Prototype maximum lifetime in active simulation seconds.", new AcceptableValueRange<double>(0.1,20)));
        spikesCost = Config.Bind("GroundSpikes", "FaithCost", 8d, new ConfigDescription("Prototype faith cost, spent when spikes appear.", new AcceptableValueRange<double>(0,100)));
        spikesDamage = Config.Bind("GroundSpikes", "Damage", 10f, new ConfigDescription("Prototype native stab damage.", new AcceptableValueRange<float>(0,100)));
        spikesTelegraph = Config.Bind("GroundSpikes", "TelegraphSeconds", 0.3d, new ConfigDescription("Prototype warning duration in active simulation seconds.", new AcceptableValueRange<double>(0,3)));
        spikesCooldown = Config.Bind("GroundSpikes", "CooldownSeconds", 2d, new ConfigDescription("Prototype cooldown in active simulation seconds.", new AcceptableValueRange<double>(0,10)));
        maxSpikeAnchors = Config.Bind("GroundSpikes", "MaxAnchors", 24, new ConfigDescription("Prototype whole-room spike cap.", new AcceptableValueRange<int>(1,64)));
        spikeSpacing = Config.Bind("GroundSpikes", "MinSpacing", 40f, new ConfigDescription("Prototype minimum surface-anchor spacing in pixels.", new AcceptableValueRange<float>(10,200)));
        spikeHeight = Config.Bind("GroundSpikes", "Height", 100f, new ConfigDescription("Prototype rise height in pixels, clipped by solid ceilings.", new AcceptableValueRange<float>(10,400)));
        spikeActiveTicks = Config.Bind("GroundSpikes", "ActiveTicks", 8, new ConfigDescription("Prototype visible/hit active duration in 40Hz ticks.", new AcceptableValueRange<int>(1,40)));
        rainCost = Config.Bind("SwordRain", "FaithCost", 10d, new ConfigDescription("Prototype faith cost, spent when rain appears.", new AcceptableValueRange<double>(0,100)));
        rainDamage = Config.Bind("SwordRain", "Damage", 10f, new ConfigDescription("Prototype native stab damage.", new AcceptableValueRange<float>(0,100)));
        rainTelegraph = Config.Bind("SwordRain", "TelegraphSeconds", 0.4d, new ConfigDescription("Prototype warning duration in active simulation seconds.", new AcceptableValueRange<double>(0,3)));
        rainCooldown = Config.Bind("SwordRain", "CooldownSeconds", 3d, new ConfigDescription("Prototype cooldown in active simulation seconds.", new AcceptableValueRange<double>(0,10)));
        rainLanes = Config.Bind("SwordRain", "Lanes", 20, new ConfigDescription("Prototype number of evenly spaced room-width lanes.", new AcceptableValueRange<int>(1,80)));
        rainWidth = Config.Bind("SwordRain", "LaneWidth", 8f, new ConfigDescription("Prototype lane width in pixels.", new AcceptableValueRange<float>(1,32)));
        rainTravel = Config.Bind("SwordRain", "TravelSeconds", 0.6d, new ConfigDescription("Prototype top-to-bottom travel duration in active simulation seconds.", new AcceptableValueRange<double>(0.1,5)));        var plagueDamage = Config.Bind("Plague", "DamagePerSecond", 0.25f,
            new ConfigDescription("Base infection damage each simulated second; native resistances still apply.", new AcceptableValueRange<float>(0, 10)));
        var plagueFaith = Config.Bind("Plague", "FaithPerDamageTick", 1d,
            new ConfigDescription("Faith from a successful infection damage tick.", new AcceptableValueRange<double>(0, 20)));
        var plagueDeathFaith = Config.Bind("Plague", "FaithOnDeath", 5d,
            new ConfigDescription("Faith from each infected death, only once.", new AcceptableValueRange<double>(0, 100)));
        var plagueBurstRadius = Config.Bind("Plague", "BurstRadius", 120f,
            new ConfigDescription("Death-spore infection radius in pixels; infection passes through terrain within the same room and ripple layer.", new AcceptableValueRange<float>(20, 500)));
        plague = new PlagueSystem(IsRadiance, RecoverFaith, plagueDamage.Value, plagueFaith.Value,
            plagueDeathFaith.Value, plagueBurstRadius.Value, message => Logger.LogInfo(message));
        var auraImage = Config.Bind("PlagueVisuals", "AuraImage", PlagueRingArt.DefaultAuraImage,
            "Optional square transparent PNG, relative to mod assets. Empty or unavailable uses the thin range ring. Restart after changing artwork.");
        var deathImage = Config.Bind("PlagueVisuals", "DeathImage", PlagueRingArt.DefaultDeathImage,
            "Optional separate death-spread ring PNG. Preserve a transparent center and draw the circular boundary at the canvas edges.");
        var ringRotation = Config.Bind("PlagueVisuals", "RotationDegreesPerSecond", PlagueRingArt.DefaultRotation,
            new ConfigDescription("Clockwise ring rotation per simulated second. 0 disables rotation; negative reverses it. Pause freezes rotation.",
                new AcceptableValueRange<float>(-180f, 180f)));
        plague.ConfigureRingArt(new PlagueRingArt(auraImage.Value, deathImage.Value, ringRotation.Value,
            message => Logger.LogWarning(message)));
        plague.Attach();
        var featherEnabled = Config.Bind("FeatherTail", "Enabled", true, "Render custom tail feathers when artwork is installed. Tail physics are unchanged.");
        var featherScale = Config.Bind("FeatherTail", "Scale", 1f,
            new ConfigDescription("Feather length multiplier.", new AcceptableValueRange<float>(0.25f, 3f)));
        var featherWidth = Config.Bind("FeatherTail", "WidthScale", 1f,
            new ConfigDescription("Feather width multiplier.", new AcceptableValueRange<float>(0.25f, 3f)));
        var featherSpread = Config.Bind("FeatherTail", "SpreadDegrees", 28f,
            new ConfigDescription("Outer feather spread in degrees.", new AcceptableValueRange<float>(0f, 70f)));
        featherTail = new FeatherTailGraphics(IsRadiance, () => featherEnabled.Value,
            () => featherScale.Value, () => featherWidth.Value, () => featherSpread.Value,
            message => Logger.LogWarning(message));
        featherTail.Attach();
        flightGravityScale = Config.Bind("Flight", "GravityScale", FlightMath.DefaultGravityScale,
            new ConfigDescription("Fraction of normal gravity retained while flight mode is active.", new AcceptableValueRange<float>(0f, 1f)));
        flightMaxSpeed = Config.Bind("Flight", "MaxSpeed", FlightMath.DefaultMaxSpeed,
            new ConfigDescription("Target directional speed while flying, in world units per simulation tick.", new AcceptableValueRange<float>(1f, 20f)));
        flightSteering = Config.Bind("Flight", "Steering", FlightMath.DefaultSteering,
            new ConfigDescription("How quickly flight velocity responds to directional input.", new AcceptableValueRange<float>(0.01f, 1f)));
        flightIdleDrag = Config.Bind("Flight", "IdleDrag", FlightMath.DefaultIdleDrag,
            new ConfigDescription("Velocity retained each tick on an unsteered flight axis.", new AcceptableValueRange<float>(0f, 1f)));
        On.Player.Jump += PlayerJump;
        On.Creature.Violence += CreatureViolence;
        On.Player.CanIPickThisUp += CanPickUp;
        On.Player.ctor += PlayerCtor;
        On.Player.Update += PlayerUpdate;
        On.PlayerGraphics.DrawSprites += PlayerGraphicsDrawSprites;
        On.RainWorldGame.ShutDownProcess += SkillsShutdown;
        On.Player.checkInput += PlayerCheckInput;
        On.BodyChunk.Update += BodyChunkUpdate;
        On.Player.AddFood += AddFood;
        On.Player.AddQuarterFood += AddQuarterFood;
        On.Player.FoodInRoom_bool += FoodInRoom;
        On.Player.FoodInRoom_Room_bool += FoodInRoomAt;
        On.ShelterDoor.Close += ShelterClose;
        On.HUD.FoodMeter.Draw += DrawFoodMeter;
        On.HUD.FoodMeter.ClearSprites += ClearFoodMeter;
        Logger.LogInfo($"Faith and meditation loaded: decay={passiveDecay.Value}/s, hold {meditationKey.Value}, recovery={meditationRecovery.Value}/s before decay.");
    }

    private void OnDisable()
    {
        On.RainWorld.OnModsInit -= DmsModsInit;
        if (dmsMainMenuHooked)
        {
            On.Menu.MainMenu.ctor -= DmsMainMenuCtor;
            dmsMainMenuHooked = false;
        }
        dmsBindingWarningReported = false;
        dmsBindingRegistered = false;
        DmsDefaultSkinBinding.Remove(GetDmsAssembly());
        featherTail?.Detach();
        plague?.Detach();
        On.Player.Jump -= PlayerJump;
        On.Creature.Violence -= CreatureViolence;
        On.Player.CanIPickThisUp -= CanPickUp;
        On.Player.ctor -= PlayerCtor;
        On.Player.Update -= PlayerUpdate;
        On.PlayerGraphics.DrawSprites -= PlayerGraphicsDrawSprites;
        On.RainWorldGame.ShutDownProcess -= SkillsShutdown;
        foreach (UpdatableAndDeletable item in skillObjects) item?.Destroy();
        skillObjects.Clear();
        skillStates.Clear();
        On.Player.checkInput -= PlayerCheckInput;
        On.BodyChunk.Update -= BodyChunkUpdate;
        On.Player.AddFood -= AddFood;
        On.Player.AddQuarterFood -= AddQuarterFood;
        On.Player.FoodInRoom_bool -= FoodInRoom;
        On.Player.FoodInRoom_Room_bool -= FoodInRoomAt;
        On.ShelterDoor.Close -= ShelterClose;
        On.HUD.FoodMeter.Draw -= DrawFoodMeter;
        On.HUD.FoodMeter.ClearSprites -= ClearFoodMeter;
        foreach (FLabel label in labels.Values) label.RemoveFromContainer();
        labels.Clear();
    }

    private void DmsModsInit(On.RainWorld.orig_OnModsInit orig, RainWorld self)
    {
        orig(self);
        if (dmsMainMenuHooked || GetDmsAssembly() == null) return;
        On.Menu.MainMenu.ctor += DmsMainMenuCtor;
        dmsMainMenuHooked = true;
    }

    private void DmsMainMenuCtor(On.Menu.MainMenu.orig_ctor orig, Menu.MainMenu self, ProcessManager manager, bool showRegionSpecificBkg)
    {
        orig(self, manager, showRegionSpecificBkg);
        var dmsAssembly = GetDmsAssembly();
        if (dmsAssembly == null) return;
        try
        {
            bool registered = DmsDefaultSkinBinding.TryRegister(dmsAssembly);
            if (registered && !dmsBindingRegistered)
            {
                Logger.LogInfo("Dress My Slugcat default appearance registered for Radiance.");
                dmsBindingRegistered = true;
            }
            else if (!registered && !dmsBindingWarningReported)
            {
                Logger.LogWarning("Dress My Slugcat is enabled, but the Radiance skin atlas is not ready; no default appearance was registered.");
                dmsBindingWarningReported = true;
            }
        }
        catch (Exception exception)
        {
            if (!dmsBindingWarningReported)
            {
                Logger.LogWarning("Dress My Slugcat default appearance could not be registered: " + exception.GetBaseException().Message);
                dmsBindingWarningReported = true;
            }
        }
    }

    private static System.Reflection.Assembly GetDmsAssembly()
    {
        if (!Chainloader.PluginInfos.TryGetValue("dressmyslugcat", out var info) || info.Instance == null) return null;
        return info.Instance.GetType().Assembly;
    }

    private static bool IsRadiance(Player player) => player != null && player.SlugCatClass.value == CharacterId;

    private FaithState StateFor(Player player) => states.GetValue(player.abstractCreature,
        _ => new FaithState(initialFaith.Value, passiveDecay.Value));

    private double RecoverFaith(Player player, double amount)
    {
        if (!IsRadiance(player) || player.dead) return 0;
        FaithState state = StateFor(player);
        double gained = state.Recover(amount);
        MirrorFood(player, state);
        return gained;
    }

    private void PlayerCtor(On.Player.orig_ctor orig, Player self, AbstractCreature creature, World world)
    {
        orig(self, creature, world);
        if (!IsRadiance(self)) return;
        FaithState state = StateFor(self);
        MirrorFood(self, state);
        Logger.LogInfo($"Radiance initialized: faith={state.Remaining:F2}, decay={passiveDecay.Value:F2}/s.");
    }

    private void PlayerUpdate(On.Player.orig_Update orig, Player self, bool eu)
    {
        skillObjects.RemoveAll(item => item==null || item.slatedForDeletetion);
        if (!IsRadiance(self)) { orig(self, eu); return; }

        FlightState flight = flightStates.GetValue(self.abstractCreature, _ => new FlightState());
        if (HasFlightSupport(self)) flight.Cancel();

        // Use this frame's input and actual displacement after vanilla has processed input/physics.
        orig(self, eu);

        // Native movement may have landed or grabbed a beam during this update.
        if (self.dead || HasFlightSupport(self)) flight.Cancel();

        FaithState state = StateFor(self);
        bool wasMeditating = state.IsMeditating;
        Room room = self.room;
        bool active = room != null && room.game.IsStorySession && room.game.pauseMenu == null && !self.dead
            && (room.shelterDoor == null || (!room.shelterDoor.IsOpening && !room.shelterDoor.IsClosing));
        SwordAttackState attack = swordStates.GetValue(self.abstractCreature, _ => new SwordAttackState());
        bool attackActive = active && !SwordMath.IsSimulationPaused(room.game.pauseMenu != null, room.game.pauseUpdate, room.game.GamePaused);
        attack.Advance(SimulationStep, attackActive);
        bool canAttack = attackActive && self.Consious && !self.inShortcut && !self.enteringShortCut.HasValue && self.grabbedBy.Count == 0
            && SwordMath.CanUseInput(self.Sleeping, self.standStillOnMapButton && self.input[0].mp, self.controller != null);
        SkillPlayerState skills = SkillStateFor(self);
        skills.TickCooldowns(attackActive ? SimulationStep : 0);
        if (skills.Cast != SkillIntent.None)
        {
            if (!canAttack || skills.CastRoom != room || self.dead || self.inShortcut || self.enteringShortCut.HasValue)
            {
                skills.ClearCast(); skills.Input.Cancel();
            }
            else if (attackActive)
            {
                skills.CastRemaining -= SimulationStep;
                if (skills.CastRemaining <= 1e-9) ResolveSkill(self, state, skills);
            }
        }
        Options.ControlSetup controls = room.game.rainWorld.options.controls[self.playerState.playerNumber];
        bool lConflict = skillLKey.Value == meditationKey.Value || skillLKey.Value == controls.KeyboardThrow || skillLKey.Value == skillIKey.Value;
        bool iConflict = skillIKey.Value == meditationKey.Value || skillIKey.Value == controls.KeyboardThrow || skillIKey.Value == skillLKey.Value;
        if (!skills.HasConflictSnapshot || skills.LastLConflict != lConflict || skills.LastIConflict != iConflict)
        {
            if (lConflict || iConflict) Logger.LogWarning($"Skill key conflict: L entry {(lConflict ? "disabled" : "enabled")}, I entry {(iConflict ? "disabled" : "enabled")}; meditation and game throw remain unchanged.");
            skills.LastLConflict=lConflict; skills.LastIConflict=iConflict; skills.HasConflictSnapshot=true;
        }
        bool physicalL = SkillKeyDown(self,skillLKey.Value), physicalI = SkillKeyDown(self,skillIKey.Value), physicalThrow = PhysicalThrowOverride?.Invoke(self) ?? controls.GetButton(4);
        SkillInputResult skillResult = skills.Input.Step(physicalL, physicalI, physicalThrow,
            self.input[0].x, self.input[0].y, self.input[0].analogueDir.x, self.input[0].analogueDir.y,
            SimulationStep, attackActive, !lConflict, !iConflict, canAttack, canAttack, orbHoldSeconds.Value);
        skills.Input.SetCasting(skills.Cast != SkillIntent.None);
        if (skillResult.Intent != SkillIntent.None && skills.Cast == SkillIntent.None)
            BeginSkill(self, state, skills, skillResult);
        bool attacking = physicalThrow && skillResult.AllowSword;
        Creature target = attacking && canAttack && attack.Ready ? FlyingSword.FindTarget(room, self, self.mainBodyChunk.pos) : null;
        if (attack.TryFire(attacking, canAttack, target != null, state, swordCost.Value, swordCooldown.Value))
        {
            room.AddObject(new FlyingSword(self, target, swordDamage.Value, message => Logger.LogInfo(message)));
            room.PlaySound(SoundID.Slugcat_Throw_Spear, self.mainBodyChunk.pos, 0.6f, 1.4f);
            Logger.LogDebug($"Flying sword fired: target={target.Template.type}, cost={swordCost.Value}.");
        }        bool moving = self.input[0].x != 0 || self.input[0].y != 0 || self.input[0].jmp
            || self.input[0].analogueDir.sqrMagnitude > 0.01f
            || (self.mainBodyChunk.pos - self.mainBodyChunk.lastPos).sqrMagnitude > 1f
            || (self.bodyChunks[1].pos - self.bodyChunks[1].lastPos).sqrMagnitude > 1f;
        // F may also be bound to vanilla pickup. That input must not disqualify meditation.
        bool meditate = active && !flight.IsFlying && !attacking && !skillResult.BlockMeditation && Input.GetKey(meditationKey.Value) && self.Consious && !moving
            && !self.inShortcut && !self.enteringShortCut.HasValue && self.grabbedBy.Count == 0;
        bool depleted = state.Tick(SimulationStep, active, meditate, meditationRecovery.Value);
        if (wasMeditating != state.IsMeditating)
            Logger.LogInfo($"Meditation {(state.IsMeditating ? "started" : "stopped")}: faith={state.Remaining:F2}.");
        MirrorFood(self, state);
        UpdateMeditationLight(self, state.IsMeditating);
        plague.PlayerTick(self, state.IsMeditating, canAttack && !skillResult.BlockMeditation);
        if (depleted)
        {
            Logger.LogInfo("Radiance faith depleted: triggering death.");
            self.Die();
        }
    }

    private static bool SkillKeyDown(Player player,KeyCode key) => PhysicalSkillKeyOverride?.Invoke(player,key) ?? Input.GetKey(key);

    private SkillPlayerState SkillStateFor(Player player)
    {
        if (!skillStates.TryGetValue(player.abstractCreature, out SkillPlayerState value))
            skillStates[player.abstractCreature] = value = new SkillPlayerState();
        return value;
    }

    private void BeginSkill(Player player, FaithState faith, SkillPlayerState skills, SkillInputResult input)
    {
        SkillIntent intent=input.Intent;
        double cost, cooldown, warning;
        switch(intent)
        {
            case SkillIntent.FaceLaser: cost=laserCost.Value;cooldown=laserCooldown.Value;warning=laserTelegraph.Value;break;
            case SkillIntent.Orb: cost=orbCost.Value;cooldown=orbCooldown.Value;warning=0;break;
            case SkillIntent.GroundSpikes: cost=spikesCost.Value;cooldown=spikesCooldown.Value;warning=spikesTelegraph.Value;break;
            case SkillIntent.SwordRain: cost=rainCost.Value;cooldown=rainCooldown.Value;warning=rainTelegraph.Value;break;
            default:return;
        }
        if (skills.Cooldown(intent)>0 || faith.Remaining<=0 || faith.Remaining+1e-9<cost)
        {
            Logger?.LogInfo($"{intent} rejected: {(skills.Cooldown(intent)>0 ? "cooldown" : "insufficient faith")}; gesture consumed.");
            return;
        }
        if (intent==SkillIntent.Orb && NearestSkillTarget(player,player.mainBodyChunk.pos)==null)
        {
            Logger.LogInfo("HomingOrb rejected: no eligible target; no faith or cooldown consumed.");
            return;
        }
        if (intent==SkillIntent.GroundSpikes && !GroundSpikesEffect.HasAnchors(player.room,maxSpikeAnchors.Value,spikeSpacing.Value))
        {
            Logger.LogInfo("GroundSpikes rejected: no eligible room floor/platform anchors.");
            return;
        }
        skills.Cast=intent;skills.CastRemaining=warning;skills.CastRoom=player.room;skills.DirectionX=input.DirectionX;skills.DirectionY=input.DirectionY;skills.Input.SetCasting(true);
        if (warning>0)
        {
            Vector2 direction=input.Intent==SkillIntent.FaceLaser ? new Vector2(input.DirectionX,input.DirectionY) : Vector2.up;
            skills.Warning=new SkillWarning(player,intent,direction,maxSpikeAnchors.Value,spikeSpacing.Value,rainLanes.Value);player.room.AddObject(skills.Warning);skillObjects.Add(skills.Warning);
        }
        if (warning<=0) ResolveSkill(player,faith,skills);
    }

    private void ResolveSkill(Player player, FaithState faith, SkillPlayerState skills)
    {
        SkillIntent intent=skills.Cast;
        if (intent==SkillIntent.None)return;
        if (player.dead||player.room==null||player.room!=skills.CastRoom||!player.Consious||player.inShortcut||player.enteringShortCut.HasValue||player.grabbedBy.Count>0||faith.Remaining<=0)
        {skills.ClearCast();skills.Input.Cancel();return;}
        Creature orbTarget=null;
        if(intent==SkillIntent.Orb)
        {
            orbTarget=NearestSkillTarget(player,player.mainBodyChunk.pos);
            if(orbTarget==null){Logger?.LogInfo("HomingOrb cancelled at launch: no eligible target.");skills.ClearCast();return;}
        }
        double cost=intent switch {SkillIntent.FaceLaser=>laserCost.Value,SkillIntent.Orb=>orbCost.Value,SkillIntent.GroundSpikes=>spikesCost.Value,SkillIntent.SwordRain=>rainCost.Value,_=>double.MaxValue};
        if(faith.Remaining+1e-9<cost||!faith.TrySpend(cost)){Logger?.LogInfo($"{intent} cancelled at release: faith unavailable.");skills.ClearCast();return;}
        UpdatableAndDeletable effect;
        switch(intent)
        {
            case SkillIntent.FaceLaser: effect=new FaceLaserEffect(player,new Vector2(skills.DirectionX,skills.DirectionY),laserDamage.Value,laserWidth.Value,Math.Max(1,Mathf.RoundToInt((float)laserFlash.Value*40f)),plague);skills.SetCooldown(intent,laserCooldown.Value);break;
            case SkillIntent.Orb: effect=new HomingOrb(player,orbTarget,orbDamage.Value,orbRadius.Value,orbSpeed.Value,orbLifetime.Value,plague,item=>skillObjects.Add(item));skills.SetCooldown(intent,orbCooldown.Value);break;
            case SkillIntent.GroundSpikes: effect=new GroundSpikesEffect(player,spikesDamage.Value,maxSpikeAnchors.Value,spikeSpacing.Value,spikeHeight.Value,spikeActiveTicks.Value,plague);skills.SetCooldown(intent,spikesCooldown.Value);break;
            case SkillIntent.SwordRain: effect=new SwordRainEffect(player,rainDamage.Value,rainLanes.Value,rainWidth.Value,rainTravel.Value,plague);skills.SetCooldown(intent,rainCooldown.Value);break;
            default:skills.ClearCast();return;
        }
        player.room.AddObject(effect);skillObjects.Add(effect);
        Logger?.LogInfo($"{intent} launched; faith={faith.Remaining:F2}.");
        skills.ClearCast();
    }

    private static Creature NearestSkillTarget(Player owner, Vector2 origin)
    {
        if(owner?.room==null)return null;Creature nearest=null;float best=800f*800f;
        foreach(AbstractCreature abs in owner.room.abstractRoom.creatures)
        {
            Creature candidate=abs.realizedCreature;
            if(!SkillEffectMath.Eligible(candidate,owner))continue;
            float distance=(candidate.mainBodyChunk.pos-origin).sqrMagnitude;
            if(distance<best){best=distance;nearest=candidate;}
        }
        return nearest;
    }

    private void SkillsShutdown(On.RainWorldGame.orig_ShutDownProcess orig, RainWorldGame game)
    {
        foreach (UpdatableAndDeletable item in skillObjects.ToArray())
            if (item==null || item.room==null || item.room.game==game) { item?.Destroy(); skillObjects.Remove(item); }
        foreach (SkillPlayerState state in skillStates.Values)
            if (state.CastRoom==null || state.CastRoom.game==game) { state.ClearCast(); state.Input.Cancel(); }
        orig(game);
    }
    private void PlayerGraphicsDrawSprites(On.PlayerGraphics.orig_DrawSprites orig, PlayerGraphics self, RoomCamera.SpriteLeaser sLeaser, RoomCamera rCam, float timeStacker, Vector2 camPos)
    {
        orig(self,sLeaser,rCam,timeStacker,camPos);
        if(self.owner is not Player player||!IsRadiance(player)||player.room==null)return;
        RainWorldGame game=player.room.game;
        if(!SwordMath.IsSimulationPaused(game.pauseMenu!=null,game.pauseUpdate,game.GamePaused))return;
        bool throwHeld;
        if (PhysicalThrowOverride!=null) throwHeld=PhysicalThrowOverride(player);
        else throwHeld=game.rainWorld.options.controls[player.playerState.playerNumber].GetButton(4);
        SkillStateFor(player).Input.ObserveFrozen(SkillKeyDown(player,skillLKey.Value),SkillKeyDown(player,skillIKey.Value),throwHeld);    }
    private void CreatureViolence(On.Creature.orig_Violence orig, Creature self, BodyChunk source,
        Vector2? directionAndMomentum, BodyChunk hitChunk, PhysicalObject.Appendage.Pos hitAppendage,
        Creature.DamageType type, float damage, float stunBonus)
    {
        if (self is Player player && IsRadiance(player) && (damage > 0f || stunBonus > 0f)
            && !plague.BlocksDamage(self, source, type)
            && flightStates.TryGetValue(player.abstractCreature, out FlightState flight))
        {
            if (flight.CancelFromHit())
                Logger.LogInfo("Flight mode disabled by hit.");
        }
        orig(self, source, directionAndMomentum, hitChunk, hitAppendage, type, damage, stunBonus);
    }

    private static bool IsGrounded(Player player)
    {
        for (int i = 0; i < player.bodyChunks.Length; i++)
            if (player.bodyChunks[i] != null && FlightMath.HasGroundContact(player.bodyChunks[i].ContactPoint.y)) return true;
        return false;
    }

    private void PlayerCheckInput(On.Player.orig_checkInput orig, Player self)
    {
        orig(self);
        if (!IsRadiance(self)) return;

        FlightState flight = flightStates.GetValue(self.abstractCreature, _ => new FlightState());
        bool jumpPressed = self.input[0].jmp && !self.input[1].jmp;
        // Read the unmasked, player-specific remapped action. Processed false Jump
        // during stun/sleep/map lock must not be mistaken for a physical release.
        // RWInput.PlayerInputLogic uses action 0 for Jump; GetButton preserves keyboard/gamepad bindings.
        Options.ControlSetup controls = self.room.game.rainWorld.options.controls[self.playerState.playerNumber];
        bool jumpReleased = controls.GetActive() && !controls.GetButton(0);
        // checkInput precedes physics and pole-jump handling. An attached Jump must
        // remain a native departure jump, not toggle flight before leaving the beam.
        if (UpdateFlightToggle(self, flight, jumpPressed, jumpReleased))
            Logger.LogInfo($"Flight mode {(flight.IsFlying ? "enabled" : "disabled")}.");
    }

    private void BodyChunkUpdate(On.BodyChunk.orig_Update orig, BodyChunk self)
    {
        if (!(self.owner is Player player) || !IsRadiance(player) || player.dead || player.room == null
            || !flightStates.TryGetValue(player.abstractCreature, out FlightState flight) || !flight.IsFlying)
        {
            orig(self);
            return;
        }

        Vector2 input = player.input[0].analogueDir;
        if (input.sqrMagnitude < 0.01f) input = new Vector2(player.input[0].x, player.input[0].y);
        if (input.sqrMagnitude > 1f) input.Normalize();

        FlightMath.Apply(player.gravity, flightGravityScale.Value, input.x, input.y,
            flightMaxSpeed.Value, flightSteering.Value, flightIdleDrag.Value, ref self.vel.x, ref self.vel.y);
        // Native gravity, friction, position integration and collision all use the corrected velocity.
        orig(self);
    }

    private void PlayerJump(On.Player.orig_Jump orig, Player self)
    {
        // Capture vanilla's branch before Jump changes animation/body state.
        bool normalJump = IsRadiance(self) && !self.dead && self.standing
            && self.animation == Player.AnimationIndex.None && self.slideCounter <= 0
            && (self.bodyMode == Player.BodyModeIndex.Stand || self.bodyMode == Player.BodyModeIndex.Default);
        orig(self);
        if (!normalJump) return;
        float firstY = self.bodyChunks[0].vel.y;
        float secondY = self.bodyChunks[1].vel.y;
        float boost = self.jumpBoost;
        JumpTuning.Apply(true, jumpMultiplier.Value, ref firstY, ref secondY, ref boost);
        self.bodyChunks[0].vel.y = firstY;
        self.bodyChunks[1].vel.y = secondY;
        self.jumpBoost = boost;
    }
    private static bool CanPickUp(On.Player.orig_CanIPickThisUp orig, Player self, PhysicalObject item) =>
        !IsRadiance(self) && orig(self, item);

    private void UpdateMeditationLight(Player player, bool meditating)
    {
        meditationLights.TryGetValue(player, out LightSource light);
        if (light != null && (light.slatedForDeletetion || light.room != player.room || !meditating))
        {
            light.Destroy();
            meditationLights.Remove(player);
            light = null;
        }
        if (!meditating || player.room == null) return;
        if (light == null)
        {
            light = new LightSource(player.mainBodyChunk.pos, false, new Color(1f, 0.78f, 0.35f), player)
            {
                requireUpKeep = true,
                affectedByPaletteDarkness = 0f,
                noGameplayImpact = true
            };
            player.room.AddObject(light);
            meditationLights.Add(player, light);
        }
        light.stayAlive = true;
        light.setPos = player.mainBodyChunk.pos;
        light.setRad = 85f + 5f * Mathf.Sin(Time.time * 3f);
        light.setAlpha = 0.65f + 0.06f * Mathf.Sin(Time.time * 3f);
    }
    private static void MirrorFood(Player player, FaithState state)
    {
        // Write the mirror directly: AddFood/SubtractFood also alter score and shared co-op food.
        player.playerState.foodInStomach = state.WholeFood;
        player.playerState.quarterFoodPoints = state.QuarterFood;
    }

    private static void AddFood(On.Player.orig_AddFood orig, Player self, int amount)
    {
        if (!IsRadiance(self)) orig(self, amount);
    }

    private static void AddQuarterFood(On.Player.orig_AddQuarterFood orig, Player self)
    {
        if (!IsRadiance(self)) orig(self);
    }

    private int FoodInRoom(On.Player.orig_FoodInRoom_bool orig, Player self, bool eatAndDestroy) =>
        IsRadiance(self) ? StateFor(self).WholeFood : orig(self, eatAndDestroy);

    private int FoodInRoomAt(On.Player.orig_FoodInRoom_Room_bool orig, Player self, Room room, bool eatAndDestroy) =>
        IsRadiance(self) ? StateFor(self).WholeFood : orig(self, room, eatAndDestroy);

    private void ShelterClose(On.ShelterDoor.orig_Close orig, ShelterDoor self)
    {
        if (self.room.game.IsStorySession && self.room.game.StoryCharacter.value == CharacterId)
        {
            foreach (Player player in self.room.PlayersInRoom)
                if (IsRadiance(player) && !player.dead &&
                    StateFor(player).RefuseSleep(ref player.sleepCounter, ref player.forceSleepCounter, ref player.sleepCurlUp)) return;
        }
        orig(self);
    }

    private void DrawFoodMeter(On.HUD.FoodMeter.orig_Draw orig, FoodMeter self, float timeStacker)
    {
        Player player = self.hud.owner as Player;
        if (IsRadiance(player) && !self.IsPupFoodMeter)
        {
            FaithState state = StateFor(player);
            self.visibleCounter = 40;
            self.fade = 1f;
            self.survivalLimit = FaithState.SleepThreshold / 10;
            // The vanilla meter normally animates loss only during shelter settlement.
            if (self.showCount > state.WholeFood && self.eatCircleDelay > 7) self.eatCircleDelay = 7;
            // Vanilla quarter pips only animate upward; explicitly mirror passive loss.
            if (self.quarterPipShower != null) self.quarterPipShower.displayQuarterFood = state.QuarterFood;
            if (!labels.TryGetValue(self, out FLabel label))
            {
                string font = RWCustom.Custom.GetFont();
                label = new FLabel(font, "") { alignment = FLabelAlignment.Left };
                self.hud.fContainers[1].AddChild(label);
                labels.Add(self, label);
                Logger.LogInfo($"Faith HUD initialized using current-language font: {font}.");
            }
            label.text = string.Format(CultureInfo.InvariantCulture, "FAITH {0:F1} / 100{1}", state.Remaining, state.IsMeditating ? "  MEDITATING" : "");
            if (swordStates.TryGetValue(player.abstractCreature, out SwordAttackState attack))
            {
                if (attack.Feedback == SwordFeedback.NoTarget) label.text += "  SWORD: NO TARGET";
                else if (attack.Feedback == SwordFeedback.LowFaith) label.text += "  SWORD: LOW FAITH";
            }
            label.x = self.pos.x - 8f;
            label.y = self.pos.y + 30f;
            label.color = state.Remaining <= 20 ? new Color(1f, 0.4f, 0.2f) : new Color(1f, 0.86f, 0.5f);
            label.alpha = 1f;
        }
        orig(self, timeStacker);
    }

    private void ClearFoodMeter(On.HUD.FoodMeter.orig_ClearSprites orig, FoodMeter self)
    {
        if (labels.TryGetValue(self, out FLabel label))
        {
            label.RemoveFromContainer();
            labels.Remove(self);
        }
        orig(self);
    }

    private static bool HasFlightSupport(Player player) => IsGrounded(player)
        || player.bodyMode == Player.BodyModeIndex.ClimbingOnBeam
        || player.animation == Player.AnimationIndex.HangFromBeam
        || player.animation == Player.AnimationIndex.GetUpOnBeam
        || player.animation == Player.AnimationIndex.StandOnBeam
        || player.animation == Player.AnimationIndex.ClimbOnBeam
        || player.animation == Player.AnimationIndex.GetUpToBeamTip
        || player.animation == Player.AnimationIndex.HangUnderVerticalBeam
        || player.animation == Player.AnimationIndex.BeamTip
        || player.animation == Player.AnimationIndex.ZeroGPoleGrab;

    private static bool UpdateFlightToggle(Player player, FlightState flight, bool jumpPressed, bool jumpReleased)
    {
        // Beam tiles alone are not support: only vanilla's actual attachment states count.
        bool airborne = !HasFlightSupport(player);
        bool canToggle = airborne && player.Submersion <= 0.1f && !player.dead && player.Consious && player.room != null;
        return flight.UpdateToggle(jumpPressed, jumpReleased, airborne, canToggle, airborne);
    }
}
















