using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using HUD;
using UnityEngine;

namespace TheRadiance;

[BepInPlugin(ModId, "The Radiance", "0.6.5")]
[BepInDependency("slime-cubed.slugbase")]
[BepInDependency("dressmyslugcat", BepInDependency.DependencyFlags.SoftDependency)]
public sealed partial class Plugin : BaseUnityPlugin
{
    public const string ModId = "local.theradiance";
    internal const double DefaultFaceLaserFaithCost = 6d;
    internal static Func<Player, KeyCode, bool> PhysicalSkillKeyOverride { get; set; }
    internal static Func<Player, bool> PhysicalThrowOverride { get; set; }
    internal static Func<Player, bool> PhysicalGrabOverride { get; set; }
    internal static Func<Player, KeyCode?> KeyboardGrabBindingOverride { get; set; }
    private const string CharacterId = "Radiance";
    private const double SimulationStep = 1d / 40d;
    private readonly ConditionalWeakTable<AbstractCreature, FaithState> states = new();
    private readonly Dictionary<FoodMeter, FLabel> labels = new();
    private readonly Dictionary<FoodMeter, MothFaithExtensionBar> mothFaithBars = new();
    private DarknessSystem darkness;
    private FaithHudFeedback faithHudFeedback;
    private MeditationPresentation meditationPresentation;
    private DarknessProfile WeaknessFor(Player player) => darkness?.Profile(player) ?? DarknessProfile.Normal;
    private ConfigEntry<double> initialFaith;
    private ConfigEntry<double> passiveDecay;
    private ConfigEntry<KeyCode> meditationKey;
    private ConfigEntry<double> meditationRecovery;
    private ConfigEntry<float> selfGlowTier1To3Radius, selfGlowTier4To6Radius, selfGlowTier7To9Radius, selfGlowTier10Radius;
    private ConfigEntry<float> jumpMultiplier;
    private ConfigEntry<string> specialMovementPreset;
    private ConfigEntry<float> slideSpeedMultiplier, slideDistanceMultiplier;
    private ConfigEntry<float> backflipHorizontalMultiplier, backflipVerticalMultiplier;
    private ConfigEntry<float> longJumpHorizontalMultiplier, longJumpVerticalMultiplier;
    private ConfigEntry<double> swordCost;
    private ConfigEntry<double> swordCooldown;
    private ConfigEntry<float> swordDamage;
    private PlagueSystem plague;
    private FatalHitSystem fatalHits;
    private TeleportSystem teleport;
    private FeatherTailGraphics featherTail;
    private ConfigEntry<float> flightGravityScale;
    private ConfigEntry<float> flightMaxSpeed;
    private ConfigEntry<float> flightSteering;
    private ConfigEntry<float> flightIdleDrag;
    private readonly ConditionalWeakTable<AbstractCreature, SwordAttackState> swordStates = new();
    private readonly ConditionalWeakTable<AbstractCreature, FlightState> flightStates = new();
    private readonly ConditionalWeakTable<Player, LightSource> meditationLights = new();
    private readonly ConditionalWeakTable<PlayerGraphics, SelfGlowState> selfGlows = new();
    private readonly HashSet<SelfGlowState> activeSelfGlows = new();
    private readonly ConditionalWeakTable<Player, RadianceDeathFade> radianceDeaths = new();
    private readonly HashSet<RadianceDeathFade> activeRadianceDeaths = new();
    private RadianceDeathArtwork radianceDeathArtwork;
    internal Func<SkillSoundEvent, Room, Vector2, bool> RadianceDeathSoundForTests;
    private ConfigEntry<string> radianceDeathParticleImagePath;
    private static readonly ConditionalWeakTable<Player, MeditationArmPose> meditationArmPoses = new();
    private readonly ConditionalWeakTable<Player, MeditationTeleportGesture> meditationTeleportGestures = new();
    private ConfigEntry<KeyCode> faceLaserKey;
    private ConfigEntry<double> faceLaserCost, faceLaserTelegraph, faceLaserCooldown, faceLaserFlash;
    private ConfigEntry<float> faceLaserDamage, faceLaserWidth;
    private readonly ConditionalWeakTable<AbstractCreature, FaceLaserState> faceLaserStates = new();
    private readonly ConditionalWeakTable<AbstractCreature, FaceLaser> faceLaserEffects = new();
    private readonly HashSet<FaceLaser> activeFaceLasers = new();
    private ConfigEntry<KeyCode> groundSkillsKey;
    private ConfigEntry<double> orbHoldSeconds, orbCost, orbCooldown, orbLifetime, spikesCost, spikesCooldown, spikesTelegraph, rainCost, rainCooldown, rainTelegraph, rainTravel;
    private ConfigEntry<float> orbDamage, orbRadius, orbSpeed, spikesDamage, spikeHeight, spikeSpacing, rainDamage, rainWidth, rainLaneSpacing;
    private ConfigEntry<int> maxSpikeAnchors, spikeActiveTicks, rainLanes, maxRainLanes;
    private ConfigEntry<string> orbImagePath, spikeImagePath, rainImagePath;
    private ConfigEntry<bool> rainSwordRotate180;
    private SkillArtwork skillArtwork;
    private ConfigEntry<float> karmaIconScale;
    private KarmaArtwork karmaArtwork;
    private readonly Dictionary<AbstractCreature, SkillPlayerState> skillStates = new();
    private readonly List<UpdatableAndDeletable> skillObjects = new();
    private OracleInfectionSystem oracleInfection;
    private ConfigEntry<bool> debugTierEnabled;
    private ConfigEntry<KeyCode> debugTierDecreaseKey, debugTierIncreaseKey, debugTierMaxKey, debugSpawnMothEggKey, debugMaxFaithKey;
    private DebugTierControl debugTier;
    private ConfigEntry<int> mothEggFaithSegment;
    private ConfigEntry<float> mothEggRoomSpawnChance, mothEggMeditationSeconds, mothAlertRadius, mothAttackCooldownSeconds;
    private MothFamiliarSystem mothFamiliars;
    private bool dmsMainMenuHooked;
    private bool dmsBindingWarningReported;
    private bool dmsBindingRegistered;

    private void OnEnable()
    {
        darkness = new DarknessSystem(Config, IsRadiance);
        faithHudFeedback = new FaithHudFeedback(Config);
        SkillAudio.Attach(Config, SkillAudio.ModRootFromPluginLocation(Info.Location), message => Logger.LogWarning(message));
        radianceDeathParticleImagePath = Config.Bind("DeathPresentation", "ParticleImage", RadianceDeathArtwork.DefaultPath,
            "Optional death-particle PNG relative to the mod folder; missing or invalid images use gold points. Independent of the optional death WAV.");
        radianceDeathArtwork = new RadianceDeathArtwork(radianceDeathParticleImagePath.Value, message => Logger.LogWarning(message));
        meditationPresentation = new MeditationPresentation(message => Logger.LogWarning(message));
        On.RainWorld.OnModsInit += DmsModsInit;
        initialFaith = Config.Bind("Faith", "InitialFaith", 100d,
            new ConfigDescription("Starting faith each cycle (0-100).", new AcceptableValueRange<double>(0, 100)));
        passiveDecay = Config.Bind("Faith", "DecayPerSecond", 0.4d,
            new ConfigDescription("Faith lost per simulation second. 0 disables passive decay. Applied on next cycle.", new AcceptableValueRange<double>(0, 20)));
        meditationKey = Config.Bind("Meditation", "Key", KeyCode.F,
            "Hold this key while stationary to meditate. Radiance cannot pick up items.");
        meditationRecovery = Config.Bind("Meditation", "RecoveryPerSecond", FaithState.DefaultMeditationRecovery,
            new ConfigDescription("Extra faith recovered per simulated second while meditating; passive decay still applies.", new AcceptableValueRange<double>(0, 100)));
        selfGlowTier1To3Radius = Config.Bind("SelfGlow", "Tier1To3Radius", 300f,
            new ConfigDescription("Radiance's own-light radius in room pixels at tiers 1-3.", new AcceptableValueRange<float>(50f, 1000f)));
        selfGlowTier4To6Radius = Config.Bind("SelfGlow", "Tier4To6Radius", 375f,
            new ConfigDescription("Radiance's own-light radius in room pixels at tiers 4-6.", new AcceptableValueRange<float>(50f, 1000f)));
        selfGlowTier7To9Radius = Config.Bind("SelfGlow", "Tier7To9Radius", 450f,
            new ConfigDescription("Radiance's own-light radius in room pixels at tiers 7-9.", new AcceptableValueRange<float>(50f, 1000f)));
        selfGlowTier10Radius = Config.Bind("SelfGlow", "Tier10Radius", 600f,
            new ConfigDescription("Radiance's own-light radius in room pixels at tier 10.", new AcceptableValueRange<float>(50f, 1000f)));
        jumpMultiplier = Config.Bind("Movement", "JumpMultiplier", JumpTuning.DefaultMultiplier,
            new ConfigDescription("Normal standing jump vertical launch/held boost multiplier; 1 restores vanilla. Special slide jumps use their own multipliers.", new AcceptableValueRange<float>(0.5f, 3f)));
        specialMovementPreset = Config.Bind("Movement", "SpecialMovementPreset", "Current",
            new ConfigDescription("Special-action baseline: Current preserves existing Radiance tuning; Rivulet borrows Rivulet's stronger action impulses. Other movement and identity are unchanged.", new AcceptableValueList<string>("Current", "Rivulet")));
        slideSpeedMultiplier = Config.Bind("Movement", "SlideSpeedMultiplier", SpecialMovementTuning.DefaultMultiplier,
            new ConfigDescription("Radiance belly-slide horizontal propulsion impulse multiplier; 1 keeps the native impulse. Not a whole-velocity multiplier.", new AcceptableValueRange<float>(0.5f, 3f)));
        slideDistanceMultiplier = Config.Bind("Movement", "SlideDistanceMultiplier", SpecialMovementTuning.DefaultMultiplier,
            new ConfigDescription("Radiance belly-slide horizontal momentum retention multiplier; 1 keeps native friction. Distance is approximate and interacts with speed, terrain and collisions.", new AcceptableValueRange<float>(0.5f, 3f)));
        backflipHorizontalMultiplier = Config.Bind("Movement", "BackflipHorizontalMultiplier", SpecialMovementTuning.DefaultMultiplier,
            new ConfigDescription("Radiance slide backflip horizontal launch multiplier; 1 keeps native launch.", new AcceptableValueRange<float>(0.5f, 3f)));
        backflipVerticalMultiplier = Config.Bind("Movement", "BackflipVerticalMultiplier", SpecialMovementTuning.DefaultMultiplier,
            new ConfigDescription("Radiance slide backflip vertical launch and its native held jump boost multiplier; 1 keeps native values.", new AcceptableValueRange<float>(0.5f, 3f)));
        longJumpHorizontalMultiplier = Config.Bind("Movement", "LongJumpHorizontalMultiplier", SpecialMovementTuning.DefaultMultiplier,
            new ConfigDescription("Radiance slide jump, charged long jump and roll-launch horizontal velocity multiplier; 1 keeps native values.", new AcceptableValueRange<float>(0.5f, 3f)));
        longJumpVerticalMultiplier = Config.Bind("Movement", "LongJumpVerticalMultiplier", SpecialMovementTuning.DefaultMultiplier,
            new ConfigDescription("Radiance slide jump, charged long jump and roll-launch vertical launch multiplier; 1 keeps native values.", new AcceptableValueRange<float>(0.5f, 3f)));
        swordCost = Config.Bind("FlyingSword", "FaithCost", 2d,
            new ConfigDescription("Faith spent per sword. No target or insufficient faith costs nothing.", new AcceptableValueRange<double>(0, 100)));
        swordCooldown = Config.Bind("FlyingSword", "CooldownSeconds", 0.4d,
            new ConfigDescription("Simulation seconds between swords while held.", new AcceptableValueRange<double>(0.1, 5)));
        swordDamage = Config.Bind("FlyingSword", "Damage", SwordAttackState.DefaultDamage,
            new ConfigDescription("Configured stab damage at current tiers 1–9; tier 10 uses a fixed 10,000,000 base before environmental modifiers. Tier 1–9 retains current-tier sword damage growth.", new AcceptableValueRange<float>(0.1f, 20f)));
        faceLaserKey = Config.Bind("FaceLaser", "Key", KeyCode.L,
            "Tap with a direction to fire the face laser. Its physical key is independent of the remapped throw action.");
        faceLaserCost = Config.Bind("FaceLaser", "FaithCost", DefaultFaceLaserFaithCost,
            new ConfigDescription("Faith spent when the beam fires, after its warning.", new AcceptableValueRange<double>(0, 100)));
        faceLaserDamage = Config.Bind("FaceLaser", "Damage", 10f,
            new ConfigDescription("Configured blunt damage at current tiers 1–9; current tier 10 uses a fixed 10,000,000 base before environmental modifiers.", new AcceptableValueRange<float>(0.1f, 100f)));
        faceLaserTelegraph = Config.Bind("FaceLaser", "TelegraphSeconds", 0.2d,
            new ConfigDescription("Warning time before the beam fires.", new AcceptableValueRange<double>(0, 3)));
        faceLaserCooldown = Config.Bind("FaceLaser", "CooldownSeconds", 1d,
            new ConfigDescription("Cooldown after firing.", new AcceptableValueRange<double>(0, 10)));
        faceLaserWidth = Config.Bind("FaceLaser", "BeamWidth", 8f,
            new ConfigDescription("Beam width in world pixels.", new AcceptableValueRange<float>(1, 64)));
        faceLaserFlash = Config.Bind("FaceLaser", "FlashSeconds", 0.15d,
            new ConfigDescription("Visible beam time; damage is applied only once when it appears.", new AcceptableValueRange<double>(0, 2)));
        groundSkillsKey = Config.Bind("GroundSkills", "Key", KeyCode.I, "Up+I launches floor spikes; down+I launches sword rain.");
        orbHoldSeconds = Config.Bind("HomingOrb", "HoldSeconds", .35d, new ConfigDescription("Hold L without a direction this long to launch the first homing orb; continue holding to repeat on cooldown.", new AcceptableValueRange<double>(.05, 2)));
        orbCost = Config.Bind("HomingOrb", "FaithCost", 6d, new ConfigDescription("Spent when a targetable orb launches.", new AcceptableValueRange<double>(0,100)));
        orbDamage = Config.Bind("HomingOrb", "Damage", 10f, new ConfigDescription("Configured explosion damage at current tiers 1–9; current tier 10 uses a fixed 10,000,000 base before environmental modifiers.", new AcceptableValueRange<float>(0,100)));
        orbCooldown = Config.Bind("HomingOrb", "CooldownSeconds", 1d, new ConfigDescription("Active simulation cooldown after launch.", new AcceptableValueRange<double>(0,10)));
        orbRadius = Config.Bind("HomingOrb", "ExplosionRadius", 100f, new ConfigDescription("Explosion radius in room pixels.", new AcceptableValueRange<float>(10,400)));
        orbSpeed = Config.Bind("HomingOrb", "SpeedPerTick", 14.4f, new ConfigDescription("Projectile speed per 40Hz simulation tick.", new AcceptableValueRange<float>(1,40)));
        orbLifetime = Config.Bind("HomingOrb", "LifetimeSeconds", OrbConfigMigration.DefaultLifetimeSeconds, new ConfigDescription("Maximum active flight time.", new AcceptableValueRange<double>(.1,20)));
        var orbDefaultsVersion = Config.Bind("Migration", "HomingOrbDefaultsVersion", 0, "Versioned one-time migration marker for HomingOrb default tuning.");
        int previousOrbDefaultsVersion = orbDefaultsVersion.Value;
        OrbConfigDefaults orbDefaults = OrbConfigMigration.Migrate(previousOrbDefaultsVersion, orbCooldown.Value, orbSpeed.Value, orbLifetime.Value);
        orbCooldown.Value = orbDefaults.CooldownSeconds;
        orbSpeed.Value = orbDefaults.SpeedPerTick;
        orbLifetime.Value = orbDefaults.LifetimeSeconds;
        orbDefaultsVersion.Value = orbDefaults.MigrationVersion;
        if (previousOrbDefaultsVersion < OrbConfigMigration.CurrentVersion) Config.Save();
        spikesCost = Config.Bind("GroundSpikes", "FaithCost", 8d, new ConfigDescription("Spent when floor spikes appear.", new AcceptableValueRange<double>(0,100)));
        spikesDamage = Config.Bind("GroundSpikes", "Damage", 10f, new ConfigDescription("Configured stab damage at current tiers 1–9; current tier 10 uses a fixed 10,000,000 base before environmental modifiers.", new AcceptableValueRange<float>(0,100)));
        spikesTelegraph = Config.Bind("GroundSpikes", "TelegraphSeconds", .3d, new ConfigDescription("Active-time warning before spikes rise.", new AcceptableValueRange<double>(0,3)));
        spikesCooldown = Config.Bind("GroundSpikes", "CooldownSeconds", 2d, new ConfigDescription("Active simulation cooldown after emergence.", new AcceptableValueRange<double>(0,10)));
        maxSpikeAnchors = Config.Bind("GroundSpikes", "MaxAnchors", 256, new ConfigDescription("Room-wide cap on spike anchors.", new AcceptableValueRange<int>(1,256)));
        spikeSpacing = Config.Bind("GroundSpikes", "MinSpacing", 20f, new ConfigDescription("Minimum distance between anchors in pixels.", new AcceptableValueRange<float>(10,200)));
        spikeHeight = Config.Bind("GroundSpikes", "Height", 100f, new ConfigDescription("Spike rise height, clipped by solid ceilings.", new AcceptableValueRange<float>(10,400)));
        spikeActiveTicks = Config.Bind("GroundSpikes", "ActiveTicks", 8, new ConfigDescription("Rise/damage lifetime in 40Hz ticks.", new AcceptableValueRange<int>(1,40)));
        rainCost = Config.Bind("SwordRain", "FaithCost", 10d, new ConfigDescription("Spent when sword rain begins.", new AcceptableValueRange<double>(0,100)));
        rainDamage = Config.Bind("SwordRain", "Damage", 10f, new ConfigDescription("Configured stab damage at current tiers 1–9; current tier 10 uses a fixed 10,000,000 base before environmental modifiers.", new AcceptableValueRange<float>(0,100)));
        rainTelegraph = Config.Bind("SwordRain", "TelegraphSeconds", .4d, new ConfigDescription("Active-time warning before rain starts.", new AcceptableValueRange<double>(0,3)));
        rainCooldown = Config.Bind("SwordRain", "CooldownSeconds", 3d, new ConfigDescription("Active simulation cooldown after rain begins.", new AcceptableValueRange<double>(0,10)));
        rainLanes = Config.Bind("SwordRain", "Lanes", 20, new ConfigDescription("Manual lane count used only when LaneSpacing is 0.", new AcceptableValueRange<int>(1,256)));
        rainLaneSpacing = Config.Bind("SwordRain", "LaneSpacing", 20f, new ConfigDescription("Room-relative lane spacing in pixels; 0 uses the manual Lanes count.", new AcceptableValueRange<float>(0,200)));
        maxRainLanes = Config.Bind("SwordRain", "MaxLanes", 256, new ConfigDescription("Maximum number of evenly spaced rain lanes in one room.", new AcceptableValueRange<int>(1,256)));
        rainWidth = Config.Bind("SwordRain", "LaneWidth", 8f, new ConfigDescription("Visual and hit lane width in pixels.", new AcceptableValueRange<float>(1,32)));
        rainTravel = Config.Bind("SwordRain", "TravelSeconds", 1.5d, new ConfigDescription("Top-to-bottom active travel time in simulation seconds (40 active ticks per second).", new AcceptableValueRange<double>(.1,5)));
        orbImagePath=Config.Bind("SkillArtwork","OrbImage",SkillArtwork.DefaultOrbImage,"Optional PNG path relative to the mod folder; leave empty or missing to use the procedural orb.");
        spikeImagePath=Config.Bind("SkillArtwork","SpikeImage",SkillArtwork.DefaultSpikeImage,"Optional PNG path relative to the mod folder; tip points up, root at bottom center.");
        rainImagePath=Config.Bind("SkillArtwork","RainSwordImage",SkillArtwork.DefaultRainImage,"Optional PNG path relative to the mod folder; image aspect and full silhouette are preserved.");
        rainSwordRotate180=Config.Bind("SkillArtwork","RainSwordRotate180",false,"Rotate custom rain sword art 180 degrees; useful when source art points up.");
        skillArtwork=new SkillArtwork(orbImagePath.Value,spikeImagePath.Value,rainImagePath.Value,message=>Logger.LogWarning(message));
        var plagueDamage = Config.Bind("Plague", "DamagePerSecond", 0.25f,
            new ConfigDescription("Base Light infection damage each simulated second; Heavy damage remains 2x. Native resistances still apply.", new AcceptableValueRange<float>(0, 10)));
        var plagueFaith = Config.Bind("Plague", "FaithPerDamageTick", 1d,
            new ConfigDescription("Faith from a successful Light infection damage tick; Heavy uses 1.5x from the pre-hit severity snapshot.", new AcceptableValueRange<double>(0, 20)));
        var plagueDeathRewardCoefficient = Config.Bind("Plague", "DeathRewardCoefficient", 5d,
            new ConfigDescription("Logarithmic death-faith coefficient; H0=1 and base reward = clamp(roundAway(coefficient * log2(1 + H/H0)), 1, cap).", new AcceptableValueRange<double>(0.1, 20)));
        var plagueDeathRewardCap = Config.Bind("Plague", "DeathRewardCap", 30,
            new ConfigDescription("Integer maximum Light base death reward before the Heavy 1.5x multiplier; Heavy is not capped again.", new AcceptableValueRange<int>(1, 100)));
        var plagueBurstRadius = Config.Bind("Plague", "BurstRadius", 120f,
            new ConfigDescription("Death-spore infection radius in pixels; infection passes through terrain within the same room and ripple layer.", new AcceptableValueRange<float>(20, 500)));
        plague = new PlagueSystem(IsRadiance, RecoverFaith, plagueDamage.Value, plagueFaith.Value,
            plagueDeathRewardCoefficient.Value, plagueDeathRewardCap.Value, plagueBurstRadius.Value,
            message => Logger.LogInfo(message));
        plague.MeditationRadiusFor = player => DivineProgression.TryGetTier(player, out int tier)
            ? SkillLearningRules.MeditationRadius(tier) : PlagueSystem.MeditationRadius;
        var auraImage = Config.Bind("PlagueVisuals", "AuraImage", PlagueRingArt.DefaultAuraImage,
            "Optional square transparent PNG, relative to mod assets. Empty or unavailable uses the thin range ring. Restart after changing artwork.");
        var deathImage = Config.Bind("PlagueVisuals", "DeathImage", PlagueRingArt.DefaultDeathImage,
            "Optional separate death-spread ring PNG. Preserve a transparent center and draw the circular boundary at the canvas edges.");
        var meditationScreamImage = Config.Bind("PlagueVisuals", "MeditationScreamImage", PlagueRingArt.DefaultMeditationScreamImage,
            "Optional expanding meditation-scream ring PNG relative to mod assets; missing or invalid art uses the program ring.");
        var ringRotation = Config.Bind("PlagueVisuals", "RotationDegreesPerSecond", PlagueRingArt.DefaultRotation,
            new ConfigDescription("Clockwise ring rotation per simulated second. 0 disables rotation; negative reverses it. Pause freezes rotation.",
                new AcceptableValueRange<float>(-180f, 180f)));
        plague.ConfigureRingArt(new PlagueRingArt(auraImage.Value, deathImage.Value, ringRotation.Value,
            message => Logger.LogWarning(message), meditationScreamImage.Value));
        plague.OwnerDamageMultiplier = player => (float)WeaknessFor(player).DamageMultiplier;
        Logger.LogInfo("Initialization stage: registering Plague hooks (C damage interceptors first).");
        plague.Attach();
        Logger.LogInfo("Initialization stage complete: Plague hooks registered.");
        fatalHits = new FatalHitSystem(IsRadiance, plague.BlocksDamage);
        fatalHits.Attach();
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
        karmaIconScale = Config.Bind("KarmaArtwork", "IconScale", 1.6f,
            new ConfigDescription("Scale for frameless custom Radiance Karma artwork; 1.6 improves fine-detail visibility.", new AcceptableValueRange<float>(0.25f, 3f)));
        karmaArtwork = new KarmaArtwork(Info.Location, IsRadiance, () => karmaIconScale.Value, message => Logger.LogWarning(message));
        karmaArtwork.VoidOverlay = new KarmaVoidOverlay(Info.Location, IsRadiance,
            player => darkness?.EnvironmentTier(player) ?? 0, message => Logger.LogWarning(message));
        karmaArtwork.Attach();
        flightGravityScale = Config.Bind("Flight", "GravityScale", FlightMath.DefaultGravityScale,
            new ConfigDescription("Fraction of normal gravity retained while flight mode is active.", new AcceptableValueRange<float>(0f, 1f)));
        flightMaxSpeed = Config.Bind("Flight", "MaxSpeed", FlightMath.DefaultMaxSpeed,
            new ConfigDescription("Target directional speed while flying, in world units per simulation tick.", new AcceptableValueRange<float>(1f, 20f)));
        flightSteering = Config.Bind("Flight", "Steering", FlightMath.DefaultSteering,
            new ConfigDescription("How quickly flight velocity responds to directional input.", new AcceptableValueRange<float>(0.01f, 1f)));
        flightIdleDrag = Config.Bind("Flight", "IdleDrag", FlightMath.DefaultIdleDrag,
            new ConfigDescription("Velocity retained each tick on an unsteered flight axis.", new AcceptableValueRange<float>(0f, 1f)));
        var teleportRange = Config.Bind("Teleport", "Range", 120f,
            new ConfigDescription("Maximum teleport distance in pixels.", new AcceptableValueRange<float>(20f, 500f)));
        var teleportCost = Config.Bind("Teleport", "FaithCost", 5d,
            new ConfigDescription("Faith spent on a successful teleport.", new AcceptableValueRange<double>(0d, 100d)));
        var teleportCooldown = Config.Bind("Teleport", "CooldownSeconds", 1d,
            new ConfigDescription("Active simulation seconds between successful teleports.", new AcceptableValueRange<double>(0d, 20d)));
        teleport = new TeleportSystem(teleportRange.Value, teleportCost.Value, teleportCooldown.Value,
            featherTail.ResetAfterTeleport, null,
            player => DivineProgression.TryGetTier(player, out int tier) ? teleportRange.Value * SkillLearningRules.TeleportMultiplier(tier) : teleportRange.Value,
            player => SkillStateFor(player).SetFeedback(SkillLearning.RequiredFeedback(player, RadianceSkill.Teleport)));
        teleport.WeaknessProfile = WeaknessFor;
        DivineProgression.Attach();
        On.RainWorldGame.Update += TeleportGameUpdate;
        On.RainWorldGame.ShutDownProcess += TeleportShutdown;
        On.Player.Jump += PlayerJump;
        AttachDialogues();
        oracleInfection = new OracleInfectionSystem(
            Config,
            IsRadiance,
            player => player?.abstractCreature != null && states.TryGetValue(player.abstractCreature, out FaithState fs) && fs.IsMeditating,
            player => StateFor(player).Remaining,
            () => dialogueRoot,
            message => Logger.LogWarning(message),
            message => Logger.LogInfo(message));
        oracleInfection.Attach();
        dreamKey=Config.Bind("Dream","Key",KeyCode.E,"Hold to read; down to set a gate, up to return.");
        debugTierEnabled = Config.Bind("DebugTier", "Enabled", false,
            "Enable in-game Radiance divine tier debug hotkeys (tiers 1-10). Disabled by default.");
        debugTierDecreaseKey = Config.Bind("DebugTier", "DecreaseKey", KeyCode.F6,
            "Decrease Radiance divine tier by 1 (minimum tier 1).");
        debugTierIncreaseKey = Config.Bind("DebugTier", "IncreaseKey", KeyCode.F7,
            "Increase Radiance divine tier by 1 (maximum tier 10).");
        debugTierMaxKey = Config.Bind("DebugTier", "MaxTierKey", KeyCode.F8,
            "Set Radiance divine tier directly to 10 (maximum).");
        debugSpawnMothEggKey = Config.Bind("DebugTier", "SpawnMothEggKey", KeyCode.F9,
            "Spawn a test moth egg in front of Radiance when DebugTier.Enabled is true.");
        debugMaxFaithKey = Config.Bind("DebugTier", "MaxFaithKey", KeyCode.F10,
            "Fill Radiance's faith to the effective maximum (including moth egg bonus) when DebugTier.Enabled is true.");
        debugTier = new DebugTierControl(
            () => debugTierEnabled.Value,
            () => debugTierDecreaseKey.Value,
            () => debugTierIncreaseKey.Value,
            () => debugTierMaxKey.Value,
            IsRadiance,
            message => Logger.LogInfo(message));
        mothEggFaithSegment = Config.Bind("MothFamiliar", "EggFaithSegment", (int)MothFamiliarRules.DefaultEggFaithSegment,
            new ConfigDescription("Temporary bonus faith capacity per unhatched moth egg.", new AcceptableValueRange<int>(5, 50)));
        mothEggRoomSpawnChance = Config.Bind("MothFamiliar", "EggRoomSpawnChance", MothFamiliarRules.DefaultSpawnChance,
            new ConfigDescription("Deterministic per-room spawn chance for moth eggs in SI/CC/UW.", new AcceptableValueRange<float>(0f, 1f)));
        mothEggMeditationSeconds = Config.Bind("MothFamiliar", "EggMeditationSeconds", 1.5f,
            new ConfigDescription("Meditation seconds required near a moth egg to absorb it into the dream.", new AcceptableValueRange<float>(0.3f, 10f)));
        mothAlertRadius = Config.Bind("MothFamiliar", "AlertRadius", MothFamiliarRules.DefaultAlertRadius,
            new ConfigDescription("Guard alert radius in pixels around Radiance.", new AcceptableValueRange<float>(120f, 800f)));
        mothAttackCooldownSeconds = Config.Bind("MothFamiliar", "AttackCooldownSeconds", 0.65f,
            new ConfigDescription("Seconds between familiar guard strikes.", new AcceptableValueRange<float>(0.2f, 3f)));
        var familiarKey = Config.Bind("MothFamiliar", "CommandKey", KeyCode.R,
            "Tap to gather or release familiars; hold for one second to send them into the dream.");
        mothFamiliars = new MothFamiliarSystem(
            IsRadiance,
            StateFor,
            plague,
            DreamNotice,
            message => Logger.LogInfo(message),
            message => Logger.LogWarning(message),
            () => mothEggFaithSegment.Value,
            () => mothEggRoomSpawnChance.Value,
            () => mothEggMeditationSeconds.Value,
            () => mothAlertRadius.Value,
            () => mothAttackCooldownSeconds.Value,
            () => debugTierEnabled.Value,
            () => debugSpawnMothEggKey.Value,
            () => familiarKey.Value);
        mothFamiliars.Attach();
        On.OverWorld.WorldLoaded += DreamWorldLoaded;
        On.RoomCamera.ApplyFade += DreamApplyFade;
        On.RoomCamera.ApplyPalette += DreamApplyPalette;
        On.Creature.Violence += CreatureViolence;
        On.Player.CanIPickThisUp += CanPickUp;
        On.Player.ctor += PlayerCtor;
        On.Player.Die += PlayerDie;
        On.Player.Update += PlayerUpdate;
        DarknessMovement.Attach();
        On.Player.MovementUpdate += PlayerMovementUpdate;
        On.Player.UpdateAnimation += PlayerUpdateAnimation;
        On.Player.UpdateBodyMode += PlayerBodyMode;
        On.RainWorldGame.Update += RainWorldGameUpdate;
        On.RainWorldGame.ShutDownProcess += RainWorldGameShutDownProcess;
        On.PlayerGraphics.DrawSprites += PlayerGraphicsDrawSprites;
        On.PlayerGraphics.Update += PlayerGraphicsUpdate;
        On.Player.checkInput += PlayerCheckInput;
        On.BodyChunk.Update += BodyChunkUpdate;
        On.Player.AddFood += AddFood;
        On.Player.AddQuarterFood += AddQuarterFood;
        On.Player.FoodInRoom_bool += FoodInRoom;
        On.Player.FoodInRoom_Room_bool += FoodInRoomAt;
        On.ShelterDoor.Close += ShelterClose;
        On.RainWorldGame.Win += RainWorldGameWin;
        On.HUD.FoodMeter.Draw += DrawFoodMeter;
        On.HUD.FoodMeter.ClearSprites += ClearFoodMeter;
        Logger.LogInfo($"Faith and meditation loaded: decay={passiveDecay.Value}/s, hold {meditationKey.Value}, recovery={meditationRecovery.Value}/s before decay.");
    }

    private void OnDisable()
    {
        ClearRadianceDeaths(null);
        RadianceDeathParticles.Clear(null);
        radianceDeathArtwork = null;
        foreach (SelfGlowState glow in activeSelfGlows.ToArray())
        {
            glow.Clear();
            selfGlows.Remove(glow.Graphics);
        }
        activeSelfGlows.Clear();
        faithHudFeedback?.Dispose();
        faithHudFeedback = null;
        meditationPresentation?.Clear();
        meditationPresentation = null;
        DamageDiagnostics.Clear();
        karmaArtwork?.Dispose();
        karmaArtwork = null;
        DarknessMovement.Detach();
        darkness = null;
        On.RainWorld.OnModsInit -= DmsModsInit;
        if (dmsMainMenuHooked)
        {
            On.Menu.MainMenu.ctor -= DmsMainMenuCtor;
            dmsMainMenuHooked = false;
        }
        dmsBindingWarningReported = false;
        dmsBindingRegistered = false;
        DmsDefaultSkinBinding.Remove(GetDmsAssembly());
        foreach (FaceLaser laser in activeFaceLasers.ToArray()) ReleaseFaceLaser(laser);
        foreach (UpdatableAndDeletable item in skillObjects) item?.Destroy();
        skillObjects.Clear();
        skillStates.Clear();
        featherTail?.Detach();
        fatalHits?.Detach();
        fatalHits = null;
        plague?.Detach();
        DivineProgression.Detach();
        teleport?.Clear(null);
        On.RainWorldGame.Update -= TeleportGameUpdate;
        On.RainWorldGame.ShutDownProcess -= TeleportShutdown;
        On.Player.Jump -= PlayerJump;
        On.OverWorld.WorldLoaded -= DreamWorldLoaded;
        EndDream();journey=null;DisposeDreamAudio();
        DisposeDreamFocusResources();
        On.RoomCamera.ApplyFade -= DreamApplyFade;
        On.RoomCamera.ApplyPalette -= DreamApplyPalette;
        oracleInfection?.Detach();
        oracleInfection = null;
        mothFamiliars?.Detach();
        mothFamiliars = null;
        debugTier = null;
        DetachDialogues();
        On.Creature.Violence -= CreatureViolence;
        On.Player.CanIPickThisUp -= CanPickUp;
        On.Player.ctor -= PlayerCtor;
        On.Player.Die -= PlayerDie;
        On.Player.Update -= PlayerUpdate;
        On.Player.MovementUpdate -= PlayerMovementUpdate;
        On.Player.UpdateAnimation -= PlayerUpdateAnimation;
        On.Player.UpdateBodyMode -= PlayerBodyMode;
        On.RainWorldGame.Update -= RainWorldGameUpdate;
        On.RainWorldGame.ShutDownProcess -= RainWorldGameShutDownProcess;
        On.PlayerGraphics.DrawSprites -= PlayerGraphicsDrawSprites;
        On.PlayerGraphics.Update -= PlayerGraphicsUpdate;
        On.Player.checkInput -= PlayerCheckInput;
        On.BodyChunk.Update -= BodyChunkUpdate;
        On.Player.AddFood -= AddFood;
        On.Player.AddQuarterFood -= AddQuarterFood;
        On.Player.FoodInRoom_bool -= FoodInRoom;
        On.Player.FoodInRoom_Room_bool -= FoodInRoomAt;
        On.ShelterDoor.Close -= ShelterClose;
        On.RainWorldGame.Win -= RainWorldGameWin;
        On.HUD.FoodMeter.Draw -= DrawFoodMeter;
        On.HUD.FoodMeter.ClearSprites -= ClearFoodMeter;
        foreach (FLabel label in labels.Values) label.RemoveFromContainer();
        labels.Clear();
        foreach (MothFaithExtensionBar bar in mothFaithBars.Values) bar.Dispose();
        mothFaithBars.Clear();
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
    internal static bool IsRadianceSave(SaveState state) => state?.saveStateNumber.value == CharacterId;

    private FaithState StateFor(Player player) => StateFor(player,
        player?.room?.game ?? FaithCarryover.GameFromWorld(player?.abstractCreature?.world));

    private FaithState StateFor(Player player, RainWorldGame game)
    {
        if (player == null || player.abstractCreature == null)
            return new FaithState(initialFaith.Value, passiveDecay.Value);

        if (IsRadiance(player) && game != null && game.IsStorySession
            && game.StoryCharacter != null && game.StoryCharacter.value == CharacterId)
        {
            SaveState save = game.GetStorySession?.saveState;
            if (save != null && player.playerState != null && player.playerState.playerNumber >= 0)
            {
                FaithState carried = FaithCarryover.GetState(game, save, player.playerState.playerNumber, passiveDecay.Value);
                if (states.TryGetValue(player.abstractCreature, out FaithState cached))
                {
                    if (!ReferenceEquals(cached, carried))
                    {
                        states.Remove(player.abstractCreature);
                        states.Add(player.abstractCreature, carried);
                    }
                }
                else states.Add(player.abstractCreature, carried);
                mothFamiliars?.SyncPlayerBonus(player, carried);
                return carried;
            }

            // A Radiance story must never fall back to InitialFaith=100 while its save/slot is initializing.
            return states.GetValue(player.abstractCreature,
                _ => FaithState.FromExact(FaithCarryoverRules.FirstCycleFaith, passiveDecay.Value));
        }

        // Arena Radiance and every other character keep the existing config-based initialization.
        return states.GetValue(player.abstractCreature,
            _ => new FaithState(initialFaith.Value, passiveDecay.Value));
    }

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
        FaithState state = StateFor(self, FaithCarryover.GameFromWorld(world));
        MirrorFood(self, state);
        Logger.LogInfo($"Radiance initialized: faith={state.Remaining:F2}, decay={passiveDecay.Value:F2}/s.");
    }

    private void PlayerUpdate(On.Player.orig_Update orig, Player self, bool eu)
    {
        skillObjects?.RemoveAll(item => item == null || item.slatedForDeletetion);
        if (self != null && radianceDeaths.TryGetValue(self, out RadianceDeathFade deathPresentation))
        {
            if (!self.dead) ClearRadianceDeath(self);
            else
            {
                deathPresentation.ObserveRoom(self.room);
                RadianceDeathParticles.ClearOwner(self, self.room);
                deathPresentation.Advance(self.room?.game != null && SwordMath.IsSimulationPaused(
                    self.room.game.pauseMenu != null, self.room.game.pauseUpdate, self.room.game.GamePaused));
            }
        }
        if(self==dreamPlayer && self.dead)EndDream();
        if (!IsRadiance(self)) { if (self != null) teleport?.ClearGravityRamp(self); orig(self, eu); return; }
        FlightState flight = flightStates.GetValue(self.abstractCreature, _ => new FlightState());
        if (HasFlightSupport(self)) flight.Cancel();
        orig(self, eu);
        teleport?.AdvanceGravityRamp(self);
        DamageDiagnostics.Record(self,DamageDiagnosticEvent.Spawn,Logger);
        bool supportedAfterNative = HasFlightSupport(self);
        if (self.dead || supportedAfterNative) flight.Cancel();

        FaithState faith = StateFor(self); bool wasMeditating = faith.IsMeditating; Room room = self.room;
        bool simulationFrozen=room==null || SwordMath.IsSimulationPaused(room.game.pauseMenu!=null,room.game.pauseUpdate,room.game.GamePaused);
        bool active = room != null && room.game.IsStorySession && !simulationFrozen && !self.dead
            && (room.shelterDoor == null || (!room.shelterDoor.IsOpening && !room.shelterDoor.IsClosing));
        darkness?.TickPaid(self, SimulationStep, active, supportedAfterNative, flight, faith);
        bool interrupted=darkness?.ControlsInterrupted(self)==true;
        Options.ControlSetup gestureControls = FaceLaserInput.ControlsFor(self);
        bool meditationDown = !DreamBusy() && FaceLaserInput.IsDown(meditationKey.Value);
        bool sharedMeditationGrab = KeyboardGrabBinding(self,gestureControls) == meditationKey.Value;
        bool gestureCanRun = active && !simulationFrozen && !interrupted && self.Consious && !self.dead
            && !self.inShortcut && !self.enteringShortCut.HasValue && self.grabbedBy.Count == 0
            && (gestureControls == null || gestureControls.GetActive());
        bool gestureDirection = self.input[0].x != 0 || self.input[0].y != 0 || self.input[0].analogueDir.sqrMagnitude >= .01f;
        MeditationTeleportGesture gesture = meditationTeleportGestures.GetValue(self, _ => new MeditationTeleportGesture());
        bool grabDown = PhysicalGrabDown(self, gestureControls);
        SharedGestureResult sharedGesture;
        if (simulationFrozen) { sharedGesture = gesture.ObserveFrozen(meditationDown, grabDown, sharedMeditationGrab, room); }
        else sharedGesture = gesture.Step(meditationDown, grabDown, sharedMeditationGrab, gestureDirection, gestureCanRun, room);
        bool teleportBusyBefore = teleport?.IsOccupied(self) == true;
        if (sharedGesture.CancelTeleport) teleport?.CancelPlayerGesture(self);
        else UpdateTeleport(self, faith, active, sharedMeditationGrab ? sharedGesture.TeleportDown : (bool?)null);
        bool teleportBusyDuringUpdate = teleportBusyBefore || teleport?.IsOccupied(self) == true;
        SwordAttackState attack = swordStates.GetValue(self.abstractCreature, _ => new SwordAttackState());
        bool attackActive = active && !SwordMath.IsSimulationPaused(room.game.pauseMenu != null, room.game.pauseUpdate, room.game.GamePaused);
        attack.Advance(SimulationStep, attackActive);
        bool canAttack = attackActive && !interrupted && self.Consious && !self.inShortcut && !self.enteringShortCut.HasValue && self.grabbedBy.Count == 0
            && SwordMath.CanUseInput(self.Sleeping, self.standStillOnMapButton && self.input[0].mp, self.controller != null);
        SkillPlayerState skills = SkillStateFor(self); skills.TickCooldowns(attackActive ? SimulationStep : 0); skills.TickFeedback(attackActive ? SimulationStep : 0);
        if(skills.Input.IStreamActive && !ReferenceEquals(skills.IStreamRoom,room))
        { skills.Input.StopIStream(); skills.IStreamRoom=null; }
        if(skills.Input.Gesture==SkillGesture.Orb&&skills.OrbRoom!=null&&!ReferenceEquals(skills.OrbRoom,room))
        { skills.Input.StopOrbStream(); skills.OrbRoom=null; skills.SetFeedback(null); }
        FaceLaserState laserState = faceLaserStates.GetValue(self.abstractCreature, _ => new FaceLaserState());
        bool castBusy=skills.Cast!=SkillIntent.None || laserState.IsActive;
        bool castEligible=!interrupted && room!=null && room.game.IsStorySession && !self.dead && self.Consious && !self.inShortcut
            && !self.enteringShortCut.HasValue && self.grabbedBy.Count==0
            && SwordMath.CanUseInput(self.Sleeping,self.standStillOnMapButton && self.input[0].mp,self.controller!=null)
            && (room.shelterDoor==null || (!room.shelterDoor.IsOpening && !room.shelterDoor.IsClosing));
        if(skills.Cast!=SkillIntent.None)
        {
            if(!castEligible || skills.CastRoom!=room){skills.ClearCast();skills.Input.Cancel();}
            else if(attackActive&&skills.AdvanceCast(SimulationStep,WeaknessFor(self)))ResolveSkill(self,faith,skills);
        }
        Options.ControlSetup controls = FaceLaserInput.ControlsFor(self);
        bool lConflict = faceLaserKey.Value == meditationKey.Value || faceLaserKey.Value == groundSkillsKey.Value || FaceLaserInput.ThrowConflictReader(self, faceLaserKey.Value);
        bool iConflict = groundSkillsKey.Value == meditationKey.Value || groundSkillsKey.Value == faceLaserKey.Value || FaceLaserInput.ThrowConflictReader(self, groundSkillsKey.Value);
        if (!skills.HasConflictSnapshot || lConflict != skills.LastLConflict || iConflict != skills.LastIConflict)
        {
            if (lConflict || iConflict) Logger?.LogWarning($"Skill key conflict: L entry {(lConflict ? "disabled" : "enabled")}, I entry {(iConflict ? "disabled" : "enabled")}; meditation and Throw remain unchanged.");
            skills.LastLConflict=lConflict;skills.LastIConflict=iConflict;skills.HasConflictSnapshot=true;
        }
        bool physicalL=SkillKeyDown(self,faceLaserKey.Value), physicalI=SkillKeyDown(self,groundSkillsKey.Value);
        bool physicalThrow=PhysicalThrowOverride?.Invoke(self) ?? (controls != null ? controls.GetButton(4) : self.input[0].thrw);
        bool throwReleaseObserved=FaceLaserInput.IsThrowReleased(self);
        darkness?.ObserveThrow(self,physicalThrow,throwReleaseObserved);
        if(interrupted)skills.Input.Cancel();
        // Resolve availability both on the physical edge and during the tiny L
        // direction-choice window. This is not a cooldown/unlock input queue.
        bool lPress=skills.Input.IsNewLPress(physicalL),iPress=skills.Input.IsNewIPress(physicalI);
        bool newL=lPress&&!lConflict,newI=iPress&&!iConflict;
        bool directional=self.input[0].x!=0||self.input[0].y!=0||self.input[0].analogueDir.sqrMagnitude>=.01f;
        bool selectingL=newL||skills.Input.DirectionPending;
        bool laserAvailable=!selectingL||CanBeginSkillAtPress(SkillIntent.FaceLaser,self,faith,skills,laserState,canAttack);
        bool orbAvailable=!selectingL||CanBeginSkillAtPress(SkillIntent.Orb,self,faith,skills,laserState,canAttack);
        bool spikesAvailable=!newI||self.input[0].y<=0||CanBeginSkillAtPress(SkillIntent.GroundSpikes,self,faith,skills,laserState,canAttack);
        bool rainAvailable=!newI||self.input[0].y>=0||CanBeginSkillAtPress(SkillIntent.SwordRain,self,faith,skills,laserState,canAttack);
        bool orbTarget=!skills.Input.OrbWaitingForTarget||NearestSkillTarget(self,self.mainBodyChunk.pos)!=null;
        bool orbRepeatReady=skills.Input.Gesture==SkillGesture.Orb&&skills.Input.OrbPrimed&&physicalL&&skills.OrbCooldown<=0
            &&(!skills.Input.OrbWaitingForTarget||orbTarget);
        bool orbRepeatAvailable=!orbRepeatReady||CanBeginSkillAtPress(SkillIntent.Orb,self,faith,skills,laserState,canAttack);
        SkillIntent iStreamIntent=skills.Input.IStreamIntent;
        bool iDirectionMatches=iStreamIntent==SkillIntent.GroundSpikes?self.input[0].y>0:
            iStreamIntent==SkillIntent.SwordRain&&self.input[0].y<0;
        bool iRepeatReady=iStreamIntent!=SkillIntent.None&&physicalI&&!iConflict&&iDirectionMatches&&skills.Cast==SkillIntent.None
            &&!laserState.IsActive&&skills.Cooldown(iStreamIntent)<=0;
        bool iRepeatAvailable=!iRepeatReady||CanBeginSkillAtPress(iStreamIntent,self,faith,skills,laserState,canAttack);
        skills.Input.PrepareIRepeat(iRepeatReady,iRepeatAvailable);
        bool lockedFlyingSword=physicalThrow&&!SkillLearning.IsLearned(self,RadianceSkill.FlyingSword);
        bool lockedFlyingSwordPress=lockedFlyingSword&&skills.Input.IsNewThrowPress(physicalThrow);
        if(lockedFlyingSword)
        {
            skills.Input.SuppressThrowUntilRelease();
            if(lockedFlyingSwordPress)
            {
                skills.SetFeedback(SkillLearning.RequiredFeedback(self,RadianceSkill.FlyingSword));
                attack.ClearFeedback();
            }
        }
        if(lPress && !iPress)
        {
            string refused=lConflict?"SKILL: CONFLICT":castBusy?"SKILL: BUSY":!canAttack?"SKILL: LOCKED":
                directional&&!laserAvailable?SkillBlockFeedback(SkillIntent.FaceLaser,self,faith,skills,laserState,canAttack):
                !directional&&!orbAvailable&&!laserAvailable?SkillBlockFeedback(SkillIntent.Orb,self,faith,skills,laserState,canAttack):null;
            if(refused!=null)skills.SetFeedback(refused);
            else skills.SetFeedback(null);
        }
        else if(iPress)
        {
            string refused=iConflict?"SKILL: CONFLICT":castBusy?"SKILL: BUSY":!canAttack?"SKILL: LOCKED":
                skills.Input.Gesture==SkillGesture.Orb&&!skills.Input.OrbPrimed?"SKILL: BUSY":
                self.input[0].y>0&&!spikesAvailable?SkillBlockFeedback(SkillIntent.GroundSpikes,self,faith,skills,laserState,canAttack):
                self.input[0].y<0&&!rainAvailable?SkillBlockFeedback(SkillIntent.SwordRain,self,faith,skills,laserState,canAttack):
                self.input[0].y==0?"SKILL: LOCKED":null;
            if(refused!=null)skills.SetFeedback(refused);
            else if(self.input[0].y!=0)skills.SetFeedback(null);
        }
        if(orbRepeatReady&&!orbRepeatAvailable)
            skills.SetFeedback(SkillBlockFeedback(SkillIntent.Orb,self,faith,skills,laserState,canAttack));
        else if(orbRepeatReady&&orbRepeatAvailable&&orbTarget)skills.Input.ResumeOrbTarget();
        if(!simulationFrozen&&skills.Input.DirectionPending&&physicalL&&(lConflict||castBusy||!canAttack))
            skills.SetFeedback(lConflict?"SKILL: CONFLICT":castBusy?"SKILL: BUSY":"SKILL: LOCKED");
        skills.Input.SetCasting(castBusy || skills.Cast!=SkillIntent.None || laserState.IsActive);
        SkillInputResult input=simulationFrozen
            ? new SkillInputResult(SkillIntent.None,0,0,false,true,skills.Input.Gesture!=SkillGesture.None)
            : skills.Input.Step(physicalL,physicalI,physicalThrow,self.input[0].x,self.input[0].y,
                self.input[0].analogueDir.x,self.input[0].analogueDir.y,SimulationStep,attackActive,!lConflict,!iConflict,
                canAttack,canAttack,orbHoldSeconds.Value,throwReleaseObserved,laserAvailable,orbAvailable,spikesAvailable,rainAvailable,orbRepeatReady,orbRepeatAvailable);
        if(input.RejectedIntent!=SkillIntent.None)
            skills.SetFeedback(CanBeginSkillAtPress(input.RejectedIntent,self,faith,skills,laserState,canAttack)
                ? "SKILL: RELEASE L" : SkillBlockFeedback(input.RejectedIntent,self,faith,skills,laserState,canAttack));
        skills.LastIntent=input.Intent;
        if(input.Intent==SkillIntent.GroundSpikes||input.Intent==SkillIntent.SwordRain)skills.IStreamRoom=room;
        if(!skills.Input.IStreamActive)skills.IStreamRoom=null;
        if(simulationFrozen)skills.Input.ObserveFrozen(physicalL,physicalI,physicalThrow,throwReleaseObserved);
        skills.OrbRoom=skills.Input.Gesture==SkillGesture.Orb?room:null;
        FaceLaserAction laserAction=FaceLaserAction.None;
        if (input.Intent == SkillIntent.FaceLaser)
        {
            laserAction=laserState.TryStart(attackActive,canAttack,input.DirectionX==0?0:(int)Math.Sign(input.DirectionX),
                input.DirectionY==0?0:(int)Math.Sign(input.DirectionY),WeaknessFor(self).Windup(faceLaserTelegraph.Value));
            if (laserAction == FaceLaserAction.Started)
            {
                skills.LaserWeakness = WeaknessFor(self);
                var effect=new FaceLaser(self,laserState.DirectionX,laserState.DirectionY,(float)faceLaserFlash.Value);
                faceLaserEffects.Remove(self.abstractCreature);faceLaserEffects.Add(self.abstractCreature,effect);
                activeFaceLasers.Add(effect);room.AddObject(effect);
            }
        }
        else if (input.Intent != SkillIntent.None && skills.Cast == SkillIntent.None) BeginSkill(self,faith,skills,input);

        bool laserEffectInRoom=faceLaserEffects.TryGetValue(self.abstractCreature,out FaceLaser roomLaser)
            && ReferenceEquals(roomLaser.room,room) && !roomLaser.slatedForDeletetion;
        bool canContinueLaser=laserEffectInRoom && castEligible && SkillLearning.IsLearned(self, RadianceSkill.FaceLaser)
            && (room.shelterDoor==null || (!room.shelterDoor.IsOpening && !room.shelterDoor.IsClosing));
        bool wasTelegraphing=laserState.IsTelegraphing;
        if(laserState.IsTelegraphing)skills.LaserWeakness=WeaknessFor(self);
        FaceLaserAction laserProgress=laserState.Advance(SimulationStep,attackActive,canContinueLaser,faith,
            skills.LaserWeakness.Cost(faceLaserCost.Value),skills.LaserWeakness.Windup(faceLaserTelegraph.Value),faceLaserCooldown.Value,faceLaserFlash.Value);
        if(wasTelegraphing&&attackActive&&canContinueLaser&&!laserState.IsActive&&faith.Remaining+1e-9<skills.LaserWeakness.Cost(faceLaserCost.Value))
            skills.SetFeedback("SKILL: LOW FAITH");
        Vector2 laserDirection=new Vector2(laserState.DirectionX,laserState.DirectionY).normalized;
        if(!castEligible && laserState.IsActive){laserState.CancelCast();if(faceLaserEffects.TryGetValue(self.abstractCreature,out FaceLaser invalidLaser))invalidLaser.Cancel();}
        if(faceLaserEffects.TryGetValue(self.abstractCreature,out FaceLaser visualLaser))
            visualLaser.AdvanceVisual((float)SimulationStep,attackActive,FaceLaserHeadOrigin(self,laserDirection));
        if(laserProgress==FaceLaserAction.Fire && faceLaserEffects.TryGetValue(self.abstractCreature,out FaceLaser activeLaser))
        {
            float configured=faceLaserDamage.Value;
            float selectedBase=SkillDamageRules.ConfiguredAttackBase(self,configured);
            float damage=skills.LaserWeakness.Damage(selectedBase);
            activeLaser.TrackParticles = item => skillObjects.Add(item);
            activeLaser.Fire(FaceLaserHeadOrigin(self,laserDirection),damage,faceLaserWidth.Value,plague);
            DamageDiagnostics.Record(self,DamageDiagnosticEvent.Laser,Logger,configured,selectedBase,
                skills.LaserWeakness.DamageMultiplier,damage,damage);
            if(faith.Remaining<=0)self.Die();
        }
        else if(((wasTelegraphing && !laserState.IsActive && laserState.Phase==FaceLaserPhase.Ready)
            || (attackActive && !canContinueLaser)) && faceLaserEffects.TryGetValue(self.abstractCreature,out FaceLaser cancelledLaser))
            cancelledLaser.Cancel();
        activeFaceLasers.RemoveWhere(laser=>laser.slatedForDeletetion);
        skills.Input.SetCasting(skills.Cast!=SkillIntent.None || laserState.IsActive);
        bool attacking=!simulationFrozen && physicalThrow && input.AllowSword;
        PhysicalObject target=attacking && canAttack && attack.Ready ? FlyingSword.FindPhysicalTarget(room,self,self.mainBodyChunk.pos) : null;
        if (!simulationFrozen) TryFireDarkVolley(self,room,target,attacking,canAttack,attack,faith,
            (shotTarget,damage,speed,offset)=>room.AddObject(new FlyingSword(self,shotTarget,damage,speed,offset,message=>Logger.LogInfo(message))));
        bool externalPush = oracleInfection?.IsPushingPlayer(self) == true;
        bool moving=self.input[0].x!=0 || self.input[0].y!=0 || self.input[0].jmp || self.input[0].analogueDir.sqrMagnitude>.01f
            || (!externalPush && ((self.mainBodyChunk.pos-self.mainBodyChunk.lastPos).sqrMagnitude>1f || (self.bodyChunks[1].pos-self.bodyChunks[1].lastPos).sqrMagnitude>1f));
        bool hasTier = DivineProgression.TryGetTier(self, out int currentTier);
        bool airborneMeditation = hasTier && SkillLearningRules.AllowsAirborneMeditation(currentTier) && !IsGrounded(self);
        if(!simulationFrozen)
        {
            try { TickDream(self,faith,interrupted || teleportBusyDuringUpdate || attacking || laserState.IsActive || skills.Cast!=SkillIntent.None); }
            catch(Exception error){ DreamError(error); }
        }
        bool meditate=!DreamBusy() && active && !teleportBusyDuringUpdate && !interrupted && (!flight.IsFlying || airborneMeditation) && !attacking && !input.BlockMeditation && !laserState.IsActive
            && input.Intent!=SkillIntent.FaceLaser && MeditationGestureAllows(sharedGesture) && self.Consious && (!moving || airborneMeditation)
            && !self.inShortcut && !self.enteringShortCut.HasValue && self.grabbedBy.Count==0;
        bool depleted=faith.Tick(SimulationStep,active,meditate,meditationRecovery.Value);
        oracleInfection?.TickPlayerInRoom(self,faith,SimulationStep,active && !depleted);
        bool meditationScream = meditationPresentation?.Observe(self, room, room != null && simulationFrozen,
            faith.IsMeditating, hasTier ? currentTier : 0) == true;
        if (meditationScream) plague.MeditationScream(self);
        meditationArmPoses.GetValue(self, _ => new MeditationArmPose()).Step(faith.IsMeditating, simulationFrozen);
        if(wasMeditating!=faith.IsMeditating)Logger.LogInfo($"Meditation {(faith.IsMeditating?"started":"stopped")}: faith={faith.Remaining:F2}.");
        MirrorFood(self,faith);UpdateMeditationLight(self,faith.IsMeditating);
        plague.PlayerTick(self,faith.IsMeditating,canAttack && !input.BlockMeditation && !laserState.IsActive);
        if(depleted){Logger.LogInfo("Radiance faith depleted: triggering death.");self.Die();}
        faithHudFeedback?.Tick(self,faith,SimulationStep,active && !depleted && !self.dead,darkness);
    }

    private void PlayerDie(On.Player.orig_Die orig, Player self)
    {
        teleport?.ClearGravityRamp(self);
        bool wasDead = self.dead;
        if (!wasDead) ClearRadianceDeath(self);
        orig(self);
        if (wasDead || !IsRadiance(self) || !self.dead || self.abstractCreature == null) return;
        if (radianceDeaths.TryGetValue(self, out _)) return;

        var presentation = new RadianceDeathFade(self);
        radianceDeaths.Add(self, presentation);
        activeRadianceDeaths.Add(presentation);
        Room room = self.room;
        if (room == null) return;
        try
        {
            var particles = new RadianceDeathParticles(self, radianceDeathArtwork?.Get());
            room.AddObject(particles);
        }
        catch (Exception error)
        {
            Logger.LogWarning("Optional Radiance death particles could not start: " + error.Message);
        }
        try
        {
            Vector2 position = self.mainBodyChunk?.pos ?? Vector2.zero;
            if (RadianceDeathSoundForTests != null) RadianceDeathSoundForTests(SkillSoundEvent.PlayerDeath, room, position);
            else SkillAudio.Play(SkillSoundEvent.PlayerDeath, room, position);
        }
        catch (Exception error) { Logger.LogWarning("Optional Radiance death sound could not start: " + error.Message); }
    }


    private void ClearRadianceDeath(Player player)
    {
        if (player == null || !radianceDeaths.TryGetValue(player, out RadianceDeathFade state)) return;
        state.Restore();
        RadianceDeathParticles.ClearOwner(player);
        activeRadianceDeaths.Remove(state);
        radianceDeaths.Remove(player);
    }

    private void ClearRadianceDeaths(RainWorldGame game)
    {
        foreach (RadianceDeathFade state in activeRadianceDeaths.ToArray())
        {
            if (game != null && !state.BelongsTo(game)) continue;
            state.Restore();
            if (state.Owner != null) radianceDeaths.Remove(state.Owner);
            activeRadianceDeaths.Remove(state);
        }
    }

    private bool TryFireDarkVolley(Player self,Room room,PhysicalObject target,bool attacking,bool canAttack,
        SwordAttackState attack,FaithState faith,Action<PhysicalObject,float,float,float> launch)
    {
        DarknessProfile profile=darkness?.SwordProfile(self)??DarknessProfile.Normal;
        bool eligible=attacking&&canAttack&&attack.Ready&&target!=null&&faith.Remaining>=profile.Cost(swordCost.Value);
        bool ready=darkness==null||darkness.PrepareSword(self,SimulationStep,eligible,out profile);
        if(!ready&&eligible)return false;
        float configured=swordDamage.Value;
        float selectedBase=SkillDamageRules.ConfiguredAttackBase(self,configured);
        float inputDamage=profile.Damage(selectedBase);
        bool fired=TryFireVolleyWithSound(self,room,target,attacking,canAttack,attack,faith,profile.Cost(swordCost.Value),
            inputDamage,swordCooldown.Value,(shotTarget,damage,speed,offset)=>{
                launch(shotTarget,damage,speed,offset);
                DamageDiagnostics.Record(self,DamageDiagnosticEvent.Sword,Logger,configured,selectedBase,
                    profile.DamageMultiplier,inputDamage,damage);
            });
        darkness?.SwordFinished(self);
        return fired;
    }

    private void UpdateTeleport(Player player, FaithState faith, bool active, bool? sharedGrabDown = null)
    {
        if (teleport == null) return;
        Room room = player.room;
        bool simulation = active && room != null && !SwordMath.IsSimulationPaused(
            room.game.pauseMenu != null, room.game.pauseUpdate, room.game.GamePaused);
        bool eligible = simulation && SkillLearning.IsLearned(player, RadianceSkill.Teleport) && darkness?.ControlsInterrupted(player)!=true && player.Consious && !player.Sleeping && !player.inShortcut
            && !player.enteringShortCut.HasValue && player.grabbedBy.Count == 0
            && player.controller == null && !player.input[0].mp;
        bool controlsActive = false, grabDown = false;
        if (room != null)
        {
            Options.ControlSetup controls = FaceLaserInput.ControlsFor(player);
            controlsActive = controls != null && controls.GetActive() || PhysicalGrabOverride != null;
            if (controlsActive) grabDown = sharedGrabDown ?? PhysicalGrabDown(player, controls);
        }
        Vector2 direction = player.input[0].analogueDir;
        if (direction.sqrMagnitude < 0.01f) direction = new Vector2(player.input[0].x, player.input[0].y);
        teleport.Tick(player, faith, simulation, eligible, controlsActive, grabDown, direction);
    }

    private static bool PhysicalGrabDown(Player player, Options.ControlSetup controls)
    {
        if (PhysicalGrabOverride != null) return PhysicalGrabOverride(player);
        return controls != null && controls.GetActive() && controls.GetButton(3);
    }

    private KeyCode? KeyboardGrabBinding(Player player, Options.ControlSetup controls) =>
        KeyboardGrabBindingOverride?.Invoke(player) ?? (controls == null ? (KeyCode?)null : controls.KeyboardPickUp);

    internal static bool MeditationGestureAllows(SharedGestureResult gesture) => gesture.BeginMeditation;

    private void TeleportGameUpdate(On.RainWorldGame.orig_Update orig, RainWorldGame self)
    {
        if (SwordMath.IsSimulationPaused(self.pauseMenu != null, self.pauseUpdate, self.GamePaused))
            teleport.CancelGame(self);
        orig(self);
        if (SwordMath.IsSimulationPaused(self.pauseMenu != null, self.pauseUpdate, self.GamePaused))
            teleport.CancelGame(self);
    }

    private void TeleportShutdown(On.RainWorldGame.orig_ShutDownProcess orig, RainWorldGame self)
    {
        teleport.Clear(self);
        orig(self);
    }

    private static bool SkillKeyDown(Player player,KeyCode key)=>PhysicalSkillKeyOverride?.Invoke(player,key) ?? FaceLaserInput.IsDown(key);
    private static RadianceSkill SkillFor(SkillIntent intent) => intent switch
    {
        SkillIntent.FaceLaser => RadianceSkill.FaceLaser,
        SkillIntent.Orb => RadianceSkill.Orb,
        SkillIntent.GroundSpikes => RadianceSkill.GroundSpikes,
        SkillIntent.SwordRain => RadianceSkill.SwordRain,
        _ => RadianceSkill.Plague
    };
    private static bool SkillLearned(Player player, SkillIntent intent) =>
        intent == SkillIntent.None || SkillLearning.IsLearned(player, SkillFor(intent));
    private static string SkillRequirementFeedback(Player player, SkillIntent intent) =>
        SkillLearning.RequiredFeedback(player, SkillFor(intent));
    private bool CanBeginSkillAtPress(SkillIntent intent,Player player,FaithState faith,SkillPlayerState skills,FaceLaserState laser,bool canAct)
    {
        if (!SkillLearned(player, intent)) return false;
        if(!canAct||player?.room==null||faith.Remaining<=0)return false;
        double cost;double cooldown;
        switch(intent)
        {
            case SkillIntent.FaceLaser: cost=faceLaserCost.Value;cooldown=0;break;
            case SkillIntent.Orb: cost=orbCost.Value;cooldown=skills.Cooldown(intent);break;
            case SkillIntent.GroundSpikes: cost=spikesCost.Value;cooldown=skills.Cooldown(intent);break;
            case SkillIntent.SwordRain: cost=rainCost.Value;cooldown=skills.Cooldown(intent);break;
            default:return false;
        }
        cost=WeaknessFor(player).Cost(cost);
        if(faith.Remaining+1e-9<cost||cooldown>0)return false;
        switch(intent)
        {
            case SkillIntent.FaceLaser:return laser.Phase==FaceLaserPhase.Ready;
            case SkillIntent.Orb:return true;
            case SkillIntent.GroundSpikes:return GroundSpikesEffect.HasAnchors(player.room,maxSpikeAnchors.Value,spikeSpacing.Value);
            default:return true;
        }
    }
    private string SkillBlockFeedback(SkillIntent intent,Player player,FaithState faith,SkillPlayerState skills,FaceLaserState laser,bool canAct)
    {
        string required = SkillRequirementFeedback(player, intent);
        if (required != null) return required;
        if(!canAct||player?.room==null)return "SKILL: LOCKED";
        double cost=intent switch{SkillIntent.FaceLaser=>faceLaserCost.Value,SkillIntent.Orb=>orbCost.Value,SkillIntent.GroundSpikes=>spikesCost.Value,SkillIntent.SwordRain=>rainCost.Value,_=>0};
        cost=WeaknessFor(player).Cost(cost);
        if(faith.Remaining+1e-9<cost)return "SKILL: LOW FAITH";
        if(skills.Cooldown(intent)>0)return "SKILL: COOLDOWN";
        if(intent==SkillIntent.FaceLaser&&laser.Phase==FaceLaserPhase.Cooldown)return "SKILL: COOLDOWN";
        if(intent==SkillIntent.FaceLaser&&laser.Phase!=FaceLaserPhase.Ready)return "SKILL: BUSY";
        if(intent==SkillIntent.GroundSpikes&&!GroundSpikesEffect.HasAnchors(player.room,maxSpikeAnchors.Value,spikeSpacing.Value))return "SKILL: LOCKED";
        return "SKILL: BUSY";
    }
    private SkillPlayerState SkillStateFor(Player player)
    {if(!skillStates.TryGetValue(player.abstractCreature,out SkillPlayerState state))skillStates[player.abstractCreature]=state=new SkillPlayerState();return state;}

    private void BeginSkill(Player player,FaithState faith,SkillPlayerState skills,SkillInputResult input)
    {
        SkillIntent intent=input.Intent;double cost,cooldown,warning;
        if (!SkillLearned(player, intent)) { if(intent==SkillIntent.GroundSpikes||intent==SkillIntent.SwordRain)skills.Input.StopIStream(); skills.SetFeedback(SkillRequirementFeedback(player, intent)); return; }
        switch(intent)
        {
            case SkillIntent.Orb:cost=orbCost.Value;cooldown=orbCooldown.Value;warning=0;break;
            case SkillIntent.GroundSpikes:cost=spikesCost.Value;cooldown=spikesCooldown.Value;warning=spikesTelegraph.Value;break;
            case SkillIntent.SwordRain:cost=rainCost.Value;cooldown=rainCooldown.Value;warning=rainTelegraph.Value;break;
            default:return;
        }
        var weakness = WeaknessFor(player);
        cost=weakness.Cost(cost);double baseWarning=warning;warning=weakness.Windup(baseWarning);
        if(skills.Cooldown(intent)>0){if(intent==SkillIntent.Orb)skills.Input.StopOrbStream();if(intent==SkillIntent.GroundSpikes||intent==SkillIntent.SwordRain)skills.Input.StopIStream();skills.SetFeedback("SKILL: COOLDOWN");Logger?.LogInfo($"{intent} rejected; cooldown active.");return;}
        if(faith.Remaining<=0 || faith.Remaining+1e-9<cost){if(intent==SkillIntent.Orb)skills.Input.StopOrbStream();if(intent==SkillIntent.GroundSpikes||intent==SkillIntent.SwordRain)skills.Input.StopIStream();skills.SetFeedback("SKILL: LOW FAITH");Logger?.LogInfo($"{intent} rejected; insufficient faith.");return;}
        if(intent==SkillIntent.Orb && NearestSkillTarget(player,player.mainBodyChunk.pos)==null){skills.Input.WaitForOrbTarget();skills.SetFeedback(null);Logger?.LogInfo("HomingOrb waiting for an eligible target; held gesture retained.");return;}
        skills.SetFeedback(null);
        if(intent==SkillIntent.GroundSpikes && !GroundSpikesEffect.HasAnchors(player.room,maxSpikeAnchors.Value,spikeSpacing.Value)){skills.Input.StopIStream();skills.SetFeedback("SKILL: LOCKED");Logger?.LogInfo("GroundSpikes rejected: no anchors.");return;}
        skills.Weakness=weakness;
        skills.Cast=intent;skills.CastBaseWindup=baseWarning;skills.CastElapsed=0;skills.CastRemaining=warning;skills.CastRoom=player.room;skills.Input.SetCasting(true);
        if(warning>0){int warningLanes=intent==SkillIntent.SwordRain?RainLaneCount(player.room):1;skills.Warning=new SkillWarning(player,intent,maxSpikeAnchors.Value,spikeSpacing.Value,warningLanes);player.room.AddObject(skills.Warning);skillObjects.Add(skills.Warning);}
        if(warning<=0)ResolveSkill(player,faith,skills);
    }

    private void ResolveSkill(Player player,FaithState faith,SkillPlayerState skills)
    {
        SkillIntent intent=skills.Cast;if(intent==SkillIntent.None)return;
        if (!SkillLearned(player, intent)) { skills.ClearCast();if(intent==SkillIntent.GroundSpikes||intent==SkillIntent.SwordRain)skills.Input.StopIStream(); skills.SetFeedback(SkillRequirementFeedback(player, intent)); return; }
        if(player.dead||player.room==null||player.room!=skills.CastRoom||!player.Consious||player.inShortcut||player.enteringShortCut.HasValue||player.grabbedBy.Count>0||faith.Remaining<=0)
        {skills.ClearCast();skills.Input.Cancel();return;}
        Creature orbTarget=intent==SkillIntent.Orb?NearestSkillTarget(player,player.mainBodyChunk.pos):null;
        if(intent==SkillIntent.Orb && orbTarget==null){skills.ClearCast();skills.Input.WaitForOrbTarget();Logger?.LogInfo("HomingOrb lost all eligible targets; held gesture waiting.");return;}
        if(intent==SkillIntent.GroundSpikes && !GroundSpikesEffect.HasAnchors(player.room,maxSpikeAnchors.Value,spikeSpacing.Value)){skills.ClearCast();skills.Input.StopIStream();skills.SetFeedback("SKILL: LOCKED");return;}
        double cost=intent switch{SkillIntent.Orb=>orbCost.Value,SkillIntent.GroundSpikes=>spikesCost.Value,SkillIntent.SwordRain=>rainCost.Value,_=>double.MaxValue};
        cost=skills.Weakness.Cost(cost);
        if(skills.Cooldown(intent)>0 || faith.Remaining<=0 || faith.Remaining+1e-9<cost){skills.ClearCast();if(intent==SkillIntent.Orb)skills.Input.StopOrbStream();if(intent==SkillIntent.GroundSpikes||intent==SkillIntent.SwordRain)skills.Input.StopIStream();skills.SetFeedback(faith.Remaining+1e-9<cost?"SKILL: LOW FAITH":"SKILL: COOLDOWN");return;}
        UpdatableAndDeletable effect;
        switch(intent)
        {
            case SkillIntent.Orb:
                int orbTier = DivineProgression.TryGetTier(player, out int currentOrbTier) ? currentOrbTier : 1;
                effect=new HomingOrb(player,orbTarget,skills.Weakness.Damage(SkillDamageRules.ConfiguredAttackBase(player,orbDamage.Value)),orbRadius.Value,orbSpeed.Value,orbLifetime.Value,plague,item=>skillObjects.Add(item),skillArtwork?.Orb(),OrbWallWindowRules.TicksForTier(orbTier));break;
            case SkillIntent.GroundSpikes:effect=new GroundSpikesEffect(player,skills.Weakness.Damage(SkillDamageRules.ConfiguredAttackBase(player,spikesDamage.Value)),maxSpikeAnchors.Value,spikeSpacing.Value,spikeHeight.Value,spikeActiveTicks.Value,plague,skillArtwork?.Spike());if(!((GroundSpikesEffect)effect).HasAnyAnchor){skills.ClearCast();skills.Input.StopIStream();return;}break;
            case SkillIntent.SwordRain:effect=new SwordRainEffect(player,skills.Weakness.Damage(SkillDamageRules.ConfiguredAttackBase(player,rainDamage.Value)),RainLaneCount(player.room),rainWidth.Value,rainTravel.Value,plague,skillArtwork?.RainSword(),rainSwordRotate180.Value);break;
            default:skills.ClearCast();return;
        }
        if(!faith.TrySpend(cost)){skills.ClearCast();if(intent==SkillIntent.Orb)skills.Input.StopOrbStream();if(intent==SkillIntent.GroundSpikes||intent==SkillIntent.SwordRain)skills.Input.StopIStream();skills.SetFeedback("SKILL: LOW FAITH");return;}
        player.room.AddObject(effect);skillObjects.Add(effect);
        SkillSoundEvent? soundEvent = intent switch
        {
            SkillIntent.Orb => SkillSoundEvent.OrbLaunch,
            SkillIntent.GroundSpikes => SkillSoundEvent.SpikesRelease,
            SkillIntent.SwordRain => SkillSoundEvent.SwordRainRelease,
            _ => null
        };
        if (soundEvent.HasValue) SkillAudio.Play(soundEvent.Value, player.room, player.mainBodyChunk.pos);
        skills.SetCooldown(intent,intent==SkillIntent.Orb?orbCooldown.Value:intent==SkillIntent.GroundSpikes?spikesCooldown.Value:rainCooldown.Value);
        skills.ClearCast();if(faith.Remaining<=0)player.Die();
    }

    private static bool TryFireVolleyWithSound(Player player, Room room, PhysicalObject target, bool held, bool canAct,
        SwordAttackState attack, FaithState faith, double cost, float damage, double cooldown,
        System.Action<PhysicalObject, float, float, float> launch)
    {
        if (!SkillLearning.IsLearned(player, RadianceSkill.FlyingSword)) return false;
        bool fired = FlyingSword.TryFireVolley(player, target, held, canAct, attack, faith, cost, damage, cooldown, launch);
        if (!fired) return false;
        if (!SkillAudio.Play(SkillSoundEvent.SwordVolley, room, player.mainBodyChunk.pos))
            room.PlaySound(SoundID.Slugcat_Throw_Spear, player.mainBodyChunk.pos, .6f, 1.4f);
        return true;
    }

    private int RainLaneCount(Room room)=>SwordRainEffect.LaneCountForRoom(room,rainLaneSpacing.Value,maxRainLanes.Value,rainLanes.Value);

    private static Creature NearestSkillTarget(Player owner,Vector2 origin)
        => HomingOrb.FindTarget(owner, origin);

    internal static Vector2 FaceLaserHeadOrigin(Player player, Vector2 direction)
    {
        Vector2 head = player.bodyChunks[0].pos;
        if (player.graphicsModule is PlayerGraphics graphics && graphics.head != null) head = graphics.head.pos;
        return head + direction * 4f;
    }

    private void RainWorldGameUpdate(On.RainWorldGame.orig_Update orig, RainWorldGame self)
    {
        // The native paused branch skips Player.Update entirely. Observe physical L
        // here so a press made while paused cannot become a fresh cast on resume.
        if (self.IsStorySession && SwordMath.IsSimulationPaused(self.pauseMenu != null,self.pauseUpdate,self.GamePaused))
            foreach (AbstractCreature abstractPlayer in self.Players)
                if (abstractPlayer?.realizedCreature is Player player && IsRadiance(player))
                {
                    Options.ControlSetup controls=FaceLaserInput.ControlsFor(player);
                    bool meditationDown=FaceLaserInput.IsDown(meditationKey.Value);
                    bool grabDown=PhysicalGrabDown(player,controls);
                    bool shared=(KeyboardGrabBinding(player,controls) ?? (KeyCode?)null)==meditationKey.Value;
                    meditationTeleportGestures.GetValue(player,_=>new MeditationTeleportGesture())
                        .ObserveFrozen(meditationDown,grabDown,shared,player.room);
                    SkillPlayerState skills=SkillStateFor(player);
                    bool l=SkillKeyDown(player,faceLaserKey.Value),i=SkillKeyDown(player,groundSkillsKey.Value);
                    bool throwing=PhysicalThrowOverride?.Invoke(player) ?? self.rainWorld.options.controls[player.playerState.playerNumber].GetButton(4);
                    bool release=FaceLaserInput.IsThrowReleased(player);
                    skills.Input.ObserveFrozen(l,i,throwing,release);
                }
        orig(self);
        if (debugTier != null && debugTier.TryUpdate(self, out int debugNewTier)
            && dreamPlayer != null && !dreamFailed && words == null
            && dreamInput.Mode == DreamAction.None && journey == null)
            DreamNotice($"神力等级：{debugNewTier} 级");
        if (debugTier != null && debugTier.TryFillMaxFaith(
                self,
                debugMaxFaithKey?.Value ?? KeyCode.None,
                player => StateFor(player, self),
                (player, faith) => mothFamiliars?.SyncPlayerBonus(player, faith),
                MirrorFood,
                out FaithState filledFaith))
        {
            (int eggCount, _, decimal seg, decimal invested) = mothFamiliars != null
                ? mothFamiliars.GetHudStatus(self)
                : (0, 0, MothFamiliarRules.DefaultEggFaithSegment, 0m);
            if (eggCount > 0)
            {
                decimal totalReq = eggCount * seg;
                DreamNotice($"信仰与梦境卵已补满（{filledFaith.Remaining:F0} / {filledFaith.EffectiveMaximum:0}，+{eggCount}卵 {invested:0}/{totalReq:0}）");
            }
            else
            {
                DreamNotice($"信仰已补满（{filledFaith.Remaining:F0} / {filledFaith.EffectiveMaximum:0}）");
            }
        }
        meditationPresentation?.Update(self);
        try { DreamUpdate(self); } catch(Exception error){ DreamError(error); }
    }

    private void RainWorldGameShutDownProcess(On.RainWorldGame.orig_ShutDownProcess orig, RainWorldGame self)
    {
        EndDream();journey=null;dreamFailed=false;
        oracleInfection?.ClearSession(self);
        ClearRadianceDeaths(self);
        RadianceDeathParticles.Clear(self);
        meditationPresentation?.ClearSession(self);
        foreach (SelfGlowState glow in activeSelfGlows.Where(glow => glow.BelongsTo(self)).ToArray())
        {
            glow.Clear();
            activeSelfGlows.Remove(glow);
            selfGlows.Remove(glow.Graphics);
        }
        foreach (FaceLaser laser in activeFaceLasers.Where(laser => laser.BelongsTo(self)).ToArray())
            ReleaseFaceLaser(laser);
        foreach(UpdatableAndDeletable item in skillObjects.ToArray())
            if(item==null || item.room==null || item.room.game==self){item?.Destroy();skillObjects.Remove(item);}
        foreach(SkillPlayerState state in skillStates.Values)
            if(state.CastRoom==null || state.CastRoom.game==self){state.ClearCast();state.Input.Cancel();}
        orig(self);
    }

    private void ReleaseFaceLaser(FaceLaser laser)
    {
        if (laser == null) return;
        Player owner = laser.Owner;
        laser.Cancel();
        activeFaceLasers.Remove(laser);
        if (owner?.abstractCreature == null) return;
        if (faceLaserStates.TryGetValue(owner.abstractCreature, out FaceLaserState state)) state.Cancel();
        faceLaserStates.Remove(owner.abstractCreature);
        faceLaserEffects.Remove(owner.abstractCreature);
    }

    private void PlayerGraphicsUpdate(On.PlayerGraphics.orig_Update orig,PlayerGraphics self)
    {
        orig(self);
        darkness?.ApplyGasp(self);
        Player player = self?.owner as Player;
        if (player == null) return;
        if (!SelfGlowRules.IsCurrentGraphics(player, self))
        {
            if (selfGlows.TryGetValue(self, out SelfGlowState stale))
            {
                stale.Clear();
                activeSelfGlows.Remove(stale);
                selfGlows.Remove(self);
            }
            return;
        }
        foreach (SelfGlowState stale in activeSelfGlows.Where(glow => ReferenceEquals(glow.Owner, player) && !ReferenceEquals(glow.Graphics, self)).ToArray())
        {
            stale.Clear();
            activeSelfGlows.Remove(stale);
            selfGlows.Remove(stale.Graphics);
        }
        bool hasTier = DivineProgression.TryGetTier(player, out int tier);
        bool eligible = IsRadiance(player) && player.room?.game != null && !player.dead
            && !player.inShortcut && !player.enteringShortCut.HasValue && !player.DreamState;
        bool frozen = player?.room?.game != null && SwordMath.IsSimulationPaused(
            player.room.game.pauseMenu != null, player.room.game.pauseUpdate, player.room.game.GamePaused);
        if (!selfGlows.TryGetValue(self, out SelfGlowState glow))
        {
            if (!eligible || frozen) return;
            glow = new SelfGlowState(self);
            selfGlows.Add(self, glow);
            activeSelfGlows.Add(glow);
        }
        glow.Update(self, hasTier ? tier : 1, eligible, frozen,
            selfGlowTier1To3Radius.Value, selfGlowTier4To6Radius.Value,
            selfGlowTier7To9Radius.Value, selfGlowTier10Radius.Value);
        if (!eligible)
        {
            activeSelfGlows.Remove(glow);
            selfGlows.Remove(self);
        }
    }

    private void PlayerGraphicsDrawSprites(On.PlayerGraphics.orig_DrawSprites orig, PlayerGraphics self,
        RoomCamera.SpriteLeaser sLeaser, RoomCamera rCam, float timeStacker, Vector2 camPos)
    {
        RadianceDeathFade death = self?.owner is Player dying && radianceDeaths.TryGetValue(dying, out RadianceDeathFade found)
            ? found : null;
        death?.BeforeDraw(sLeaser);
        double offset=self?.owner is Player owner && IsRadiance(owner) && !owner.dead && darkness!=null?darkness.TremorOffset(owner):0;
        DarknessShiver.Draw(self,offset,()=>PlayerGraphicsDrawBase(orig,self,sLeaser,rCam,timeStacker,camPos));
        if (death != null && self?.owner is Player dyingPlayer && !sLeaser.deleteMeNextFrame && rCam?.room == dyingPlayer.room)
            death.AfterDraw(sLeaser);
        else death?.Forget(sLeaser);
    }

    private void PlayerGraphicsDrawBase(On.PlayerGraphics.orig_DrawSprites orig, PlayerGraphics self,
        RoomCamera.SpriteLeaser sLeaser, RoomCamera rCam, float timeStacker, Vector2 camPos)
    {
        Player player = self?.owner as Player;
        if (player == null || !IsRadiance(player) || player.dead || !player.Consious
            || player.abstractCreature == null || !states.TryGetValue(player.abstractCreature, out FaithState state))
        {
            orig(self, sLeaser, rCam, timeStacker, camPos);
            return;
        }

        if (player==dreamPlayer && (words!=null || (dreamInput.Mode==DreamAction.Read && dreamFile!=null)))
        {
            int closed=player.eyesClosedTime, blink=self.blink;
            var look=self.lookDirection;
            var last=self.lastLookDir;
            try
            {
                player.eyesClosedTime=0;
                self.blink=0;
                var delta=DreamOrigin-player.mainBodyChunk.pos;
                if(delta.sqrMagnitude>1) self.lastLookDir=self.lookDirection=delta.normalized;
                orig(self,sLeaser,rCam,timeStacker,camPos);
            }
            finally
            {
                player.eyesClosedTime=closed; self.blink=blink;
                self.lookDirection=look; self.lastLookDir=last;
            }
            return;
        }

        // The pose retains its closing tail after meditation stops; eyes use the live meditation state only.
        if (!state.IsMeditating)
        {
            meditationArmPoses.GetValue(player, _ => new MeditationArmPose())
                .Draw(player, self, timeStacker, () => orig(self, sLeaser, rCam, timeStacker, camPos));
            return;
        }

        int previousEyesClosedTime = player.eyesClosedTime;
        player.eyesClosedTime = Math.Max(previousEyesClosedTime, 2);
        try
        {
            meditationArmPoses.GetValue(player, _ => new MeditationArmPose())
                .Draw(player, self, timeStacker, () => orig(self, sLeaser, rCam, timeStacker, camPos));
        }
        finally { player.eyesClosedTime = previousEyesClosedTime; }
    }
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
        bool interrupted=darkness?.ControlsInterrupted(self)==true;
        darkness?.FilterInput(self,controls.GetActive()&&!jumpReleased,jumpReleased);
        flight.ObserveJumpRelease(jumpReleased);
        if(darkness?.JumpBlocked(self)==true)flight.SuppressUntilJumpRelease();
        if(interrupted)return;
        if (darkness != null && !darkness.CanFlyPaid(self,StateFor(self),SimulationStep)) flight.Cancel();
        else if (UpdateFlightToggle(self, flight, jumpPressed, jumpReleased))
            Logger.LogInfo($"Flight mode {(flight.IsFlying ? "enabled" : "disabled")}.");
    }

    private void BodyChunkUpdate(On.BodyChunk.orig_Update orig, BodyChunk self)
    {
        if (!(self.owner is Player player) || !IsRadiance(player) || player.dead || player.room == null)
        {
            orig(self);
            return;
        }

        float gravityScale = teleport?.GravityScaleFor(player) ?? 1f;
        FlightState flight = null;
        bool flying = player.abstractCreature != null
            && flightStates.TryGetValue(player.abstractCreature, out flight) && flight.IsFlying;
        if (flying && darkness != null && !darkness.CanFlyPaid(player, StateFor(player), SimulationStep))
        {
            flight.Cancel();
            flying = false;
        }

        if (gravityScale >= 1f) RunBodyChunkUpdate(orig, self, player, flying);
        else TeleportGravityPhysics.RunWithScale(player, gravityScale,
            () => RunBodyChunkUpdate(orig, self, player, flying));
    }

    private void RunBodyChunkUpdate(On.BodyChunk.orig_Update orig, BodyChunk self, Player player, bool flying)
    {
        if (flying)
        {
            Vector2 input = darkness?.ControlsInterrupted(player) == true ? Vector2.zero : player.input[0].analogueDir;
            if (input.sqrMagnitude < 0.01f && darkness?.ControlsInterrupted(player) != true)
                input = new Vector2(player.input[0].x, player.input[0].y);
            if (input.sqrMagnitude > 1f) input.Normalize();

            FlightMath.Apply(player.gravity, flightGravityScale.Value, input.x, input.y,
                flightMaxSpeed.Value * (float)(darkness?.MovementMultiplier(player) ?? 1), flightSteering.Value,
                flightIdleDrag.Value, ref self.vel.x, ref self.vel.y);
        }
        // Native gravity, friction, position integration and collision all use this frame's effective gravity.
        orig(self);
    }

    private float SpecialMoveFactor(Player player) =>
        player.room?.game?.IsStorySession == true ? (float)(darkness?.MovementMultiplier(player) ?? 1) : 1f;

    private void PlayerMovementUpdate(On.Player.orig_MovementUpdate orig,Player self,bool eu)
    {
        bool affects=IsRadiance(self)&&self.room?.game?.IsStorySession==true&&!self.dead;
        DarknessMovement.Run(self,affects?(float)(darkness?.MovementMultiplier(self)??1):1,()=>orig(self,eu));
    }
    private void PlayerUpdateAnimation(On.Player.orig_UpdateAnimation orig, Player self)
    {
        bool tuneBellySlide = IsRadiance(self) && !self.dead && self.animation == Player.AnimationIndex.BellySlide
            && self.room?.game != null
            && !SwordMath.IsSimulationPaused(self.room.game.pauseMenu != null, self.room.game.pauseUpdate, self.room.game.GamePaused)
            && (self.abstractCreature == null || !flightStates.TryGetValue(self.abstractCreature, out FlightState slideFlight) || !slideFlight.IsFlying);
        bool nativeUpdateCompleted = false;
        float nativeFriction = tuneBellySlide ? self.surfaceFriction : 0f;
        float effectiveSlideFriction = tuneBellySlide
            ? SpecialMovementTuning.SlideFriction(nativeFriction, slideDistanceMultiplier.Value) : 0f;
        bool slidePropulsionIsFrictioned = tuneBellySlide && self.bodyChunks[0].ContactPoint.y == 0;
        if (tuneBellySlide && slideDistanceMultiplier.Value != 1f)
            self.surfaceFriction = effectiveSlideFriction;
        int slideRollCounter = tuneBellySlide ? self.rollCounter : 0;
        int slideRollDirection = tuneBellySlide ? self.rollDirection : 0;
        bool slideIsLong = tuneBellySlide && self.longBellySlide;
        bool slideIsRivulet = tuneBellySlide && self.isRivulet;
        bool slideIsGourmand = tuneBellySlide && self.isGourmand;
        bool slideGourmandExhausted = tuneBellySlide && self.gourmandExhausted;
        bool slideIsSlugpup = tuneBellySlide && self.isSlugpup;
        try
        {
        bool affects = IsRadiance(self) && self.room?.game != null && !self.dead
            && !SwordMath.IsSimulationPaused(self.room.game.pauseMenu != null, self.room.game.pauseUpdate, self.room.game.GamePaused)
            && (self.abstractCreature == null || !flightStates.TryGetValue(self.abstractCreature, out FlightState flight) || !flight.IsFlying);
        if (!affects || (self.animation != Player.AnimationIndex.DeepSwim && self.animation != Player.AnimationIndex.SurfaceSwim))
        {
            orig(self);
            nativeUpdateCompleted = true;
            return;
        }
        }
        finally
        {
            if (tuneBellySlide && slideDistanceMultiplier.Value != 1f)
                self.surfaceFriction = nativeFriction;
            if (tuneBellySlide && nativeUpdateCompleted && self.animation == Player.AnimationIndex.BellySlide)
            {
                var preset = ReadSpecialMovementPreset();
                float shortImpulse = 18.1f, longImpulse = 14f;
                if (slideIsRivulet) { shortImpulse = 25f; longImpulse = 20f; }
                else if (slideIsGourmand) { shortImpulse = slideGourmandExhausted ? 14f : 45f; longImpulse = slideGourmandExhausted ? 10f : 40f; }
                else if (slideIsSlugpup) { shortImpulse = 9f; longImpulse = 7f; }
                float nativeAmplitude = slideIsLong ? longImpulse : shortImpulse;
                float targetAmplitude = SpecialMovementTuning.SlideTargetAmplitude(nativeAmplitude, slideIsLong, preset,
                    slideIsRivulet || slideIsGourmand || slideIsSlugpup);
                float addedImpulse = SpecialMovementTuning.SlideCorrection(nativeAmplitude, targetAmplitude,
                    slideSpeedMultiplier.Value, SpecialMoveFactor(self)) * slideRollDirection
                    * Mathf.Sin(slideRollCounter / (slideIsLong ? 39f : 15f) * Mathf.PI);
                if (slidePropulsionIsFrictioned) addedImpulse *= effectiveSlideFriction;
                self.bodyChunks[0].vel.x += addedImpulse;
            }
        }

        bool deepSwim = self.animation == Player.AnimationIndex.DeepSwim;
        bool wasSwimming = self.bodyMode == Player.BodyModeIndex.Swimming;
        bool swimBoostPressed = deepSwim && self.input != null && self.input.Length > 1
            && self.input[0].jmp && !self.input[1].jmp
            && SwimSpeedSystem.WaterJumpReady(self) && self.airInLungs > self.slugcatStats.swimBoostMinAir;
        bool surfaceJumpPressed = !deepSwim && self.input != null && self.input.Length > 1
            && !SwimSpeedSystem.ShouldScaleSurfaceStroke(self.input[0].jmp, self.input[1].jmp);
        bool energyCellCap = deepSwim && SwimSpeedSystem.UsesEnergyCellSpeedCap(self);
        Vector2 firstBefore = self.bodyChunks[0].vel;
        Vector2 secondBefore = self.bodyChunks[1].vel;
        orig(self);

        if (deepSwim && wasSwimming && self.room != null && !self.dead && self.bodyMode == Player.BodyModeIndex.Swimming
            && self.animation == Player.AnimationIndex.DeepSwim)
        {
            // DeepSwim's non-jump velocity changes are its swim stroke, except for the
            // active EnergyCell speed cap, which must retain its native braking.
            // Scale only those new per-update impulses, never accumulated velocity or physics forces.
            if (!swimBoostPressed)
            {
                float factor = SwimSpeedSystem.SpeedMultiplier;
                SwimSpeedSystem.ScaleDeepStroke(firstBefore, secondBefore, self.bodyChunks[0], self.bodyChunks[1], factor, energyCellCap);
            }
        }
        else if (!deepSwim && wasSwimming && self.animation == Player.AnimationIndex.SurfaceSwim && self.room != null && !self.dead
            && self.bodyMode == Player.BodyModeIndex.Swimming)
        {
            // Surface propulsion consumes dynamicRunSpeed after UpdateAnimation. Scale that native
            // swim speed in place (native SurfaceSwim resets it each call, so no frame-to-frame
            // multiplication); leave buoyancy, vertical steering and water jumps intact.
            if (!surfaceJumpPressed)
            {
                SwimSpeedSystem.ScaleSurfaceRunSpeed(self, SwimSpeedSystem.SpeedMultiplier);
                SwimSpeedSystem.ScaleSurfaceStroke(firstBefore, secondBefore, self.bodyChunks[0], self.bodyChunks[1], SwimSpeedSystem.SpeedMultiplier);
            }
        }
    }
    private void PlayerBodyMode(On.Player.orig_UpdateBodyMode orig,Player self)
    { orig(self);DarknessMovement.ScaleBodyMode(self); }

    private void PlayerJump(On.Player.orig_Jump orig, Player self)
    {
        var preset = IsRivuletPreset(self) ? SpecialMovementTuning.Preset.Rivulet : SpecialMovementTuning.Preset.Current;
        bool radiance = IsRadiance(self) && !self.dead;
        bool jumpUsesGenericMovement = self.bodyMode != Player.BodyModeIndex.WallClimb
            && self.bodyMode != Player.BodyModeIndex.CorridorClimb;
        bool bellySlide = radiance && jumpUsesGenericMovement && self.animation == Player.AnimationIndex.BellySlide;
        bool bellyBackflip = bellySlide && (self.whiplashJump || self.input[0].x == -self.rollDirection);
        bool slideJump = bellySlide && !bellyBackflip;
        bool genericSlideCounterBackflipCandidate = radiance && jumpUsesGenericMovement && self.standing
            && self.slideCounter > 0 && self.slideCounter < 10
            && self.animation != Player.AnimationIndex.LedgeGrab
            && self.animation != Player.AnimationIndex.ClimbOnBeam
            && self.animation != Player.AnimationIndex.Roll
            && self.animation != Player.AnimationIndex.BellySlide
            && self.animation != Player.AnimationIndex.AntlerClimb
            && self.animation != Player.AnimationIndex.ZeroGSwim
            && self.animation != Player.AnimationIndex.ZeroGPoleGrab;
        bool chargedLongJumpCandidate = radiance && jumpUsesGenericMovement && !self.standing && self.superLaunchJump >= 20;
        bool wasStanding = self.standing;
        int superLaunchBefore = radiance ? self.superLaunchJump : 0;
        bool rollLaunch = radiance && jumpUsesGenericMovement && self.animation == Player.AnimationIndex.Roll;
        Vector2 firstBefore = radiance ? self.bodyChunks[0].vel : Vector2.zero;
        Vector2 secondBefore = radiance ? self.bodyChunks[1].vel : Vector2.zero;
        // Capture vanilla's branch before Jump changes animation/body state.
        bool normalJump = IsRadiance(self) && !self.dead && self.standing
            && self.animation == Player.AnimationIndex.None && self.slideCounter <= 0
            && (self.bodyMode == Player.BodyModeIndex.Stand || self.bodyMode == Player.BodyModeIndex.Default);
        orig(self);
        bool slideCounterBackflip = genericSlideCounterBackflipCandidate
            && self.animation == Player.AnimationIndex.Flip && self.slideCounter == 0 && self.jumpBoost > 0f;
        bool chargedLongJump = chargedLongJumpCandidate && !wasStanding && superLaunchBefore >= 20
            && self.superLaunchJump == 0 && self.jumpBoost == 6f;
        if (bellyBackflip || slideCounterBackflip)
        {
            float movement = SpecialMoveFactor(self);
            float xMultiplier = backflipHorizontalMultiplier.Value * (bellyBackflip ? SpecialMovementTuning.WhiplashX(preset) : 1f);
            bool preservePainFlip = self.PainJumps && slideCounterBackflip;
            float firstVertical = backflipVerticalMultiplier.Value * (bellyBackflip ? SpecialMovementTuning.WhiplashY(preset, 0) : preservePainFlip ? 1f : SpecialMovementTuning.BackflipY(preset, 0));
            float secondVertical = backflipVerticalMultiplier.Value * (bellyBackflip ? SpecialMovementTuning.WhiplashY(preset, 1) : preservePainFlip ? 1f : SpecialMovementTuning.BackflipY(preset, 1));
            if (bellyBackflip) xMultiplier *= movement;
            else if (movement != 1f)
            {
                self.bodyChunks[0].vel.x = SpecialMovementTuning.TurnFlipX(firstBefore.x, self.bodyChunks[0].vel.x, movement);
                self.bodyChunks[1].vel.x = SpecialMovementTuning.TurnFlipX(secondBefore.x, self.bodyChunks[1].vel.x, movement);
            }
            firstVertical *= movement;
            secondVertical *= movement;
            if (movement == 1f && xMultiplier == 1f && firstVertical == 1f && secondVertical == 1f) return;
            SpecialMovementTuning.ScaleAxes(ref self.bodyChunks[0].vel.x, ref self.bodyChunks[0].vel.y,
                xMultiplier, firstVertical);
            SpecialMovementTuning.ScaleAxes(ref self.bodyChunks[1].vel.x, ref self.bodyChunks[1].vel.y,
                xMultiplier, secondVertical);
            if (self.jumpBoost > 0f) self.jumpBoost *= backflipVerticalMultiplier.Value * SpecialMovementTuning.BackflipBoost(preset);
            return;
        }
        if (slideJump || chargedLongJump || rollLaunch)
        {
            float movement = SpecialMoveFactor(self);
            float hx = longJumpHorizontalMultiplier.Value * movement * (slideJump ? SpecialMovementTuning.SlideJumpX(preset) : rollLaunch ? SpecialMovementTuning.RollLaunchX(preset) : 1f);
            float vy = longJumpVerticalMultiplier.Value * movement * (slideJump ? SpecialMovementTuning.SlideJumpY(preset) : 1f);
            if ((!chargedLongJump || preset != SpecialMovementTuning.Preset.Rivulet) && hx == 1f && vy == 1f && longJumpVerticalMultiplier.Value == 1f) return;
            if (slideJump || rollLaunch)
            {
                SpecialMovementTuning.ScaleAxes(ref self.bodyChunks[0].vel.x, ref self.bodyChunks[0].vel.y,
                    hx, vy);
                SpecialMovementTuning.ScaleAxes(ref self.bodyChunks[1].vel.x, ref self.bodyChunks[1].vel.y,
                    hx, vy);
            }
            else
            {
                float nativeSecondYDelta = self.bodyChunks[1].vel.y - secondBefore.y;
                float rivuletBonus = !self.PainJumps ? SpecialMovementTuning.ChargedJumpXBonus(preset, nativeSecondYDelta) : 0f;
                float direction = self.bodyChunks[0].pos.x > self.bodyChunks[1].pos.x ? 1f : -1f;
                if (rivuletBonus != 0f)
                {
                    self.bodyChunks[0].vel.x += direction * rivuletBonus;
                    self.bodyChunks[1].vel.x += direction * rivuletBonus;
                }
                SpecialMovementTuning.ScaleDelta(firstBefore.x, firstBefore.y, ref self.bodyChunks[0].vel.x, ref self.bodyChunks[0].vel.y,
                    hx, vy);
                SpecialMovementTuning.ScaleDelta(secondBefore.x, secondBefore.y, ref self.bodyChunks[1].vel.x, ref self.bodyChunks[1].vel.y,
                    hx, vy);
                self.jumpBoost *= longJumpVerticalMultiplier.Value;
            }
            return;
        }
        if (!normalJump) return;
        float firstY = self.bodyChunks[0].vel.y;
        float secondY = self.bodyChunks[1].vel.y;
        float boost = self.jumpBoost;
        JumpTuning.Apply(true, jumpMultiplier.Value, ref firstY, ref secondY, ref boost);
        self.bodyChunks[0].vel.y = firstY;
        self.bodyChunks[1].vel.y = secondY;
        self.jumpBoost = boost;
    }
    private SpecialMovementTuning.Preset ReadSpecialMovementPreset()
    {
        return string.Equals(specialMovementPreset?.Value, "Rivulet", StringComparison.OrdinalIgnoreCase)
            ? SpecialMovementTuning.Preset.Rivulet : SpecialMovementTuning.Preset.Current;
    }
    private bool IsRivuletPreset(Player player) => ReadSpecialMovementPreset() == SpecialMovementTuning.Preset.Rivulet && !player.isRivulet;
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

    private void RainWorldGameWin(On.RainWorldGame.orig_Win orig, RainWorldGame self, bool malnourished, bool fromWarpPoint)
    {
        bool radianceStory = self != null && self.IsStorySession && self.StoryCharacter != null
            && self.StoryCharacter.value == CharacterId;
        if (radianceStory && !fromWarpPoint && malnourished) return;
        if (radianceStory && !fromWarpPoint)
        {
            foreach (AbstractCreature abstractPlayer in self.Players)
            {
                if (abstractPlayer?.state?.dead == true) continue;
                FaithState state = states.GetValue(abstractPlayer, _ => new FaithState(initialFaith.Value, passiveDecay.Value));
                if (!FaithState.SleepWinAllowed(true, fromWarpPoint, state.CanHibernate)) return;
            }
        }
        orig(self, malnourished, fromWarpPoint);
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
            (int eggCount, int readyCount, decimal seg, decimal investedFaith) = mothFamiliars != null
                ? mothFamiliars.GetHudStatus(player)
                : (0, 0, MothFamiliarRules.DefaultEggFaithSegment, 0m);
            if (eggCount > 0 || state.BonusMaximum > 0m)
            {
                if (eggCount <= 0)
                {
                    seg = Math.Max(1m, (decimal)(mothEggFaithSegment?.Value ?? (int)MothFamiliarRules.DefaultEggFaithSegment));
                    eggCount = Math.Max(1, Math.Min(MothFamiliarRules.MaxTotalFamiliars, (int)Math.Ceiling((double)(state.BonusMaximum / seg))));
                }
                decimal totalRequired = eggCount * seg;
                decimal displayedInvested = Math.Min(totalRequired, Math.Max(0m, investedFaith) + Math.Max(0m, state.ExactRemaining - FaithState.Maximum));
                string readyText = readyCount > 0 ? "·待孵" : "";
                label.text = string.Format(CultureInfo.InvariantCulture, "FAITH {0:F1} / 100 (+{1}卵 {2:0}/{3:0}{4}){5}",
                    state.Remaining, eggCount, displayedInvested, totalRequired, readyText, state.IsMeditating ? "  MEDITATING" : "");
                if (!mothFaithBars.TryGetValue(self, out MothFaithExtensionBar bar))
                {
                    bar = new MothFaithExtensionBar(self.hud.fContainers[1]);
                    mothFaithBars.Add(self, bar);
                }
                bar.Update(self, state, eggCount, investedFaith, seg, timeStacker);
            }
            else
            {
                label.text = string.Format(CultureInfo.InvariantCulture, "FAITH {0:F1} / 100{1}", state.Remaining, state.IsMeditating ? "  MEDITATING" : "");
                if (mothFaithBars.TryGetValue(self, out MothFaithExtensionBar bar))
                    bar.Hide();
            }
            if (swordStates.TryGetValue(player.abstractCreature, out SwordAttackState attack))
            {
                if (attack.Feedback == SwordFeedback.NoTarget) label.text += "  SWORD: NO TARGET";
                else if (attack.Feedback == SwordFeedback.LowFaith) label.text += "  SWORD: LOW FAITH";
            }
            if(skillStates.TryGetValue(player.abstractCreature,out SkillPlayerState skill))
            {
                if(skill.Input.Gesture==SkillGesture.Orb&&skill.Input.OrbWaitingForTarget)label.text += "  ORB: NO TARGET";
                else if(skill.FeedbackRemaining>0&&!string.IsNullOrEmpty(skill.Feedback))label.text += "  "+skill.Feedback;
            }
            label.text += darkness?.Status(player) ?? "";
            label.x = self.pos.x - 8f;
            label.y = self.pos.y + 30f;
            label.color = state.Remaining <= 20 ? new Color(1f, 0.4f, 0.2f) : new Color(1f, 0.86f, 0.5f);
            label.alpha = 1f;
        }
        if (IsRadiance(player) && !self.IsPupFoodMeter && faithHudFeedback != null)
            faithHudFeedback.Draw(self, player, StateFor(player), timeStacker, () => orig(self, timeStacker));
        else orig(self, timeStacker);
    }

    private void ClearFoodMeter(On.HUD.FoodMeter.orig_ClearSprites orig, FoodMeter self)
    {
        faithHudFeedback?.Clear(self);
        if (labels.TryGetValue(self, out FLabel label))
        {
            label.RemoveFromContainer();
            labels.Remove(self);
        }
        if (mothFaithBars.TryGetValue(self, out MothFaithExtensionBar bar))
        {
            bar.Dispose();
            mothFaithBars.Remove(self);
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
