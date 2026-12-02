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

[BepInPlugin(ModId, "The Radiance", "0.6.2")]
[BepInDependency("slime-cubed.slugbase")]
[BepInDependency("dressmyslugcat", BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BaseUnityPlugin
{
    public const string ModId = "local.theradiance";
    internal const double DefaultFaceLaserFaithCost = 6d;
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
    private PlagueSystem plague;
    private TeleportSystem teleport;
    private FeatherTailGraphics featherTail;
    private ConfigEntry<float> flightGravityScale;
    private ConfigEntry<float> flightMaxSpeed;
    private ConfigEntry<float> flightSteering;
    private ConfigEntry<float> flightIdleDrag;
    private readonly ConditionalWeakTable<AbstractCreature, SwordAttackState> swordStates = new();
    private readonly ConditionalWeakTable<AbstractCreature, FlightState> flightStates = new();
    private readonly ConditionalWeakTable<Player, LightSource> meditationLights = new();
    private ConfigEntry<KeyCode> faceLaserKey;
    private ConfigEntry<double> faceLaserCost, faceLaserTelegraph, faceLaserCooldown, faceLaserFlash;
    private ConfigEntry<float> faceLaserDamage, faceLaserWidth;
    private readonly ConditionalWeakTable<AbstractCreature, FaceLaserState> faceLaserStates = new();
    private readonly ConditionalWeakTable<AbstractCreature, FaceLaser> faceLaserEffects = new();
    private readonly HashSet<FaceLaser> activeFaceLasers = new();
    private bool dmsMainMenuHooked;
    private bool dmsBindingWarningReported;
    private bool dmsBindingRegistered;
    private bool faceLaserConflictWarningReported;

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
        faceLaserKey = Config.Bind("FaceLaser", "Key", KeyCode.L,
            "Tap with a direction to fire the face laser. Its physical key is independent of the remapped throw action.");
        faceLaserConflictWarningReported = false;
        faceLaserCost = Config.Bind("FaceLaser", "FaithCost", DefaultFaceLaserFaithCost,
            new ConfigDescription("Faith spent when the beam fires, after its warning.", new AcceptableValueRange<double>(0, 100)));
        faceLaserDamage = Config.Bind("FaceLaser", "Damage", 10f,
            new ConfigDescription("Native blunt damage per creature hit once per beam.", new AcceptableValueRange<float>(0.1f, 100f)));
        faceLaserTelegraph = Config.Bind("FaceLaser", "TelegraphSeconds", 0.2d,
            new ConfigDescription("Warning time before the beam fires.", new AcceptableValueRange<double>(0, 3)));
        faceLaserCooldown = Config.Bind("FaceLaser", "CooldownSeconds", 1d,
            new ConfigDescription("Cooldown after firing.", new AcceptableValueRange<double>(0, 10)));
        faceLaserWidth = Config.Bind("FaceLaser", "BeamWidth", 8f,
            new ConfigDescription("Beam width in world pixels.", new AcceptableValueRange<float>(1, 64)));
        faceLaserFlash = Config.Bind("FaceLaser", "FlashSeconds", 0.15d,
            new ConfigDescription("Visible beam time; damage is applied only once when it appears.", new AcceptableValueRange<double>(0, 2)));
        var plagueDamage = Config.Bind("Plague", "DamagePerSecond", 0.25f,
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
        DivineProgression.Attach();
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
        var teleportRange = Config.Bind("Teleport", "Range", 120f,
            new ConfigDescription("Maximum teleport distance in pixels.", new AcceptableValueRange<float>(20f, 500f)));
        var teleportCost = Config.Bind("Teleport", "FaithCost", 5d,
            new ConfigDescription("Faith spent on a successful teleport.", new AcceptableValueRange<double>(0d, 100d)));
        var teleportCooldown = Config.Bind("Teleport", "CooldownSeconds", 1d,
            new ConfigDescription("Active simulation seconds between successful teleports.", new AcceptableValueRange<double>(0d, 20d)));
        teleport = new TeleportSystem(teleportRange.Value, teleportCost.Value, teleportCooldown.Value, featherTail.ResetAfterTeleport);
        On.RainWorldGame.Update += TeleportGameUpdate;
        On.RainWorldGame.ShutDownProcess += TeleportShutdown;
        On.Player.Jump += PlayerJump;
        On.Creature.Violence += CreatureViolence;
        On.Player.CanIPickThisUp += CanPickUp;
        On.Player.ctor += PlayerCtor;
        On.Player.Update += PlayerUpdate;
        On.PlayerGraphics.DrawSprites += PlayerGraphicsDrawSprites;
        On.RainWorldGame.Update += RainWorldGameUpdate;
        On.RainWorldGame.ShutDownProcess += RainWorldGameShutDownProcess;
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
        On.RainWorldGame.Update -= TeleportGameUpdate;
        On.RainWorldGame.ShutDownProcess -= TeleportShutdown;
        teleport?.Clear(null);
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
        featherTail?.Detach();
        plague?.Detach();
        DivineProgression.Detach();
        On.Player.Jump -= PlayerJump;
        On.Creature.Violence -= CreatureViolence;
        On.Player.CanIPickThisUp -= CanPickUp;
        On.Player.ctor -= PlayerCtor;
        On.Player.Update -= PlayerUpdate;
        On.PlayerGraphics.DrawSprites -= PlayerGraphicsDrawSprites;
        On.RainWorldGame.Update -= RainWorldGameUpdate;
        On.RainWorldGame.ShutDownProcess -= RainWorldGameShutDownProcess;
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

    private void PlayerGraphicsDrawSprites(On.PlayerGraphics.orig_DrawSprites orig, PlayerGraphics self,
        RoomCamera.SpriteLeaser sLeaser, RoomCamera rCam, float timeStacker, Vector2 camPos)
    {
        Player player = self?.owner as Player;
        if (player == null || !IsRadiance(player) || player.dead || !player.Consious
            || !states.TryGetValue(player.abstractCreature, out FaithState state) || !state.IsMeditating)
        {
            orig(self, sLeaser, rCam, timeStacker, camPos);
            return;
        }

        // Native PlayerGraphics.DefaultFaceSprite selects the B (closed-eye) family when
        // eyesClosedTime > 0. DMS captures that native frame name inside DrawSprites and
        // maps FaceB through the active skin atlas, so no skin or input override is needed.
        int previousEyesClosedTime = player.eyesClosedTime;
        player.eyesClosedTime = Math.Max(previousEyesClosedTime, 2);
        try { orig(self, sLeaser, rCam, timeStacker, camPos); }
        finally { player.eyesClosedTime = previousEyesClosedTime; }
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
        UpdateTeleport(self, state, active);
        SwordAttackState attack = swordStates.GetValue(self.abstractCreature, _ => new SwordAttackState());
        bool attackActive = active && !SwordMath.IsSimulationPaused(room.game.pauseMenu != null, room.game.pauseUpdate, room.game.GamePaused);
        attack.Advance(SimulationStep, attackActive);
        FaceLaserState laserState = faceLaserStates.GetValue(self.abstractCreature, _ => new FaceLaserState());
        bool keyConflict = faceLaserKey.Value == meditationKey.Value
            || FaceLaserInput.ThrowConflictReader(self, faceLaserKey.Value);
        bool canStartLaser = attackActive && !keyConflict && self.Consious && !self.inShortcut &&
            !self.enteringShortCut.HasValue && self.grabbedBy.Count == 0 &&
            SwordMath.CanUseInput(self.Sleeping, self.standStillOnMapButton && self.input[0].mp, self.controller != null);
        bool keyDown = FaceLaserInput.IsDown(faceLaserKey.Value);
        FaceLaserAction laserAction;
        if (keyConflict)
        {
            laserState.ObservePhysicalKey(keyDown);
            laserAction = FaceLaserAction.None;
        }
        else laserAction = laserState.Step(SimulationStep, attackActive, canStartLaser,
            keyDown, self.input[0].x, self.input[0].y, state, faceLaserCost.Value,
            faceLaserTelegraph.Value, faceLaserCooldown.Value, faceLaserFlash.Value);
        if (keyConflict && !faceLaserConflictWarningReported)
        {
            Logger.LogWarning("Face laser is disabled because its key conflicts with Meditation or the current Throw binding. Rebind FaceLaser/Key or the conflicting action.");
            faceLaserConflictWarningReported = true;
        }
        if (laserAction == FaceLaserAction.Started)
        {
            var effect = new FaceLaser(self, laserState.DirectionX, laserState.DirectionY, (float)faceLaserFlash.Value);
            faceLaserEffects.Remove(self.abstractCreature);
            faceLaserEffects.Add(self.abstractCreature, effect);
            activeFaceLasers.Add(effect);
            room.AddObject(effect);
        }
        bool laserEffectInRoom = faceLaserEffects.TryGetValue(self.abstractCreature, out FaceLaser roomLaser)
            && ReferenceEquals(roomLaser.room, room) && !roomLaser.slatedForDeletetion;
        bool canContinueLaser = laserEffectInRoom && self.Consious && !self.dead && !self.inShortcut &&
            !keyConflict &&
            !self.enteringShortCut.HasValue && self.grabbedBy.Count == 0 &&
            SwordMath.CanUseInput(self.Sleeping, self.standStillOnMapButton && self.input[0].mp, self.controller != null) &&
            (room.shelterDoor == null || (!room.shelterDoor.IsOpening && !room.shelterDoor.IsClosing));
        bool wasTelegraphing = laserState.IsTelegraphing;
        FaceLaserAction laserProgress = laserState.Advance(SimulationStep, attackActive, canContinueLaser,
            state, faceLaserCost.Value, faceLaserTelegraph.Value, faceLaserCooldown.Value, faceLaserFlash.Value);
        Vector2 headOrigin = FaceLaserHeadOrigin(self, new Vector2(laserState.DirectionX, laserState.DirectionY).normalized);
        if (faceLaserEffects.TryGetValue(self.abstractCreature, out FaceLaser visualLaser))
            visualLaser.AdvanceVisual((float)SimulationStep, attackActive, headOrigin);
        if (laserProgress == FaceLaserAction.Fire && faceLaserEffects.TryGetValue(self.abstractCreature, out FaceLaser activeLaser))
        {
            Vector2 direction = new Vector2(laserState.DirectionX, laserState.DirectionY).normalized;
            Vector2 origin = FaceLaserHeadOrigin(self, direction);
            activeLaser.Fire(origin, faceLaserDamage.Value, faceLaserWidth.Value, plague);
            if (state.Remaining <= 0) self.Die();
        }
        else if (((wasTelegraphing && !laserState.IsActive && laserState.Phase == FaceLaserPhase.Ready)
            || (attackActive && !canContinueLaser))
            && faceLaserEffects.TryGetValue(self.abstractCreature, out FaceLaser cancelledLaser))
            cancelledLaser.Cancel();
        activeFaceLasers.RemoveWhere(laser => laser.slatedForDeletetion);
        bool physicalThrowReleased = false;
        if (laserState.RequiresThrowRelease) physicalThrowReleased = FaceLaserInput.IsThrowReleased(self);
        bool laserAttemptThisFrame = laserAction == FaceLaserAction.Started || laserAction == FaceLaserAction.BlockSword
            || laserProgress == FaceLaserAction.Fire || laserProgress == FaceLaserAction.BlockSword;
        bool attacking = FaceLaserArbitration.AllowSword(self.input[0].thrw, physicalThrowReleased, laserState, laserAttemptThisFrame);
        bool canAttack = attackActive && self.Consious && !self.inShortcut &&
            !self.enteringShortCut.HasValue && self.grabbedBy.Count == 0 &&
            SwordMath.CanUseInput(self.Sleeping, self.standStillOnMapButton && self.input[0].mp, self.controller != null);
        Creature target = attacking && canAttack && attack.Ready
            ? FlyingSword.FindTarget(room, self, self.mainBodyChunk.pos) : null;
        if (FlyingSword.TryFireVolley(self, target, attacking, canAttack, attack, state,
            swordCost.Value, swordDamage.Value, swordCooldown.Value,
            (shotTarget, damage, speed, offset) => room.AddObject(new FlyingSword(self, shotTarget, damage, speed, offset,
                message => Logger.LogInfo(message)))))
        {
            room.PlaySound(SoundID.Slugcat_Throw_Spear, self.mainBodyChunk.pos, 0.6f, 1.4f);
            Logger.LogDebug($"Flying sword fired: target={target.Template.type}, cost={swordCost.Value}.");
        }
        bool moving = self.input[0].x != 0 || self.input[0].y != 0 || self.input[0].jmp
            || self.input[0].analogueDir.sqrMagnitude > 0.01f
            || (self.mainBodyChunk.pos - self.mainBodyChunk.lastPos).sqrMagnitude > 1f
            || (self.bodyChunks[1].pos - self.bodyChunks[1].lastPos).sqrMagnitude > 1f;
        // F may also be bound to vanilla pickup. That input must not disqualify meditation.
        bool meditate = active && !flight.IsFlying && !attacking && !laserState.IsActive && laserAction != FaceLaserAction.Started
            && FaceLaserInput.IsDown(meditationKey.Value) && self.Consious && !moving
            && !self.inShortcut && !self.enteringShortCut.HasValue && self.grabbedBy.Count == 0;
        bool depleted = state.Tick(SimulationStep, active, meditate, meditationRecovery.Value);
        if (wasMeditating != state.IsMeditating)
            Logger.LogInfo($"Meditation {(state.IsMeditating ? "started" : "stopped")}: faith={state.Remaining:F2}.");
        MirrorFood(self, state);
        UpdateMeditationLight(self, state.IsMeditating);
        plague.PlayerTick(self, state.IsMeditating, canAttack);
        if (depleted)
        {
            Logger.LogInfo("Radiance faith depleted: triggering death.");
            self.Die();
        }
    }

    private void UpdateTeleport(Player player, FaithState faith, bool active)
    {
        Room room = player.room;
        bool simulation = active && room != null && !SwordMath.IsSimulationPaused(room.game.pauseMenu != null, room.game.pauseUpdate, room.game.GamePaused);
        bool eligible = simulation && player.Consious && !player.Sleeping && !player.inShortcut &&
            !player.enteringShortCut.HasValue && player.grabbedBy.Count == 0 && player.controller == null && !player.input[0].mp;
        bool controlsActive = false, grabDown = false;
        if (room != null)
        {
            Options.ControlSetup controls = room.game.rainWorld.options.controls[player.playerState.playerNumber];
            controlsActive = controls.GetActive();
            if (controlsActive) grabDown = controls.GetButton(3); // PlayerInputLogic maps 3 to Grab.
        }
        Vector2 direction = player.input[0].analogueDir;
        if (direction.sqrMagnitude < 0.01f) direction = new Vector2(player.input[0].x, player.input[0].y);
        teleport.Tick(player, faith, simulation, eligible, controlsActive, grabDown, direction);
    }

    private void TeleportGameUpdate(On.RainWorldGame.orig_Update orig, RainWorldGame self)
    {
        if (SwordMath.IsSimulationPaused(self.pauseMenu != null, self.pauseUpdate, self.GamePaused)) teleport.CancelGame(self);
        orig(self);
        if (SwordMath.IsSimulationPaused(self.pauseMenu != null, self.pauseUpdate, self.GamePaused)) teleport.CancelGame(self);
    }

    private void TeleportShutdown(On.RainWorldGame.orig_ShutDownProcess orig, RainWorldGame self)
    {
        teleport.Clear(self);
        orig(self);
    }

    private void RainWorldGameUpdate(On.RainWorldGame.orig_Update orig, RainWorldGame self)
    {
        // The native paused branch skips Player.Update entirely. Observe physical L
        // here so a press made while paused cannot become a fresh cast on resume.
        if (self.GamePaused && self.IsStorySession)
            foreach (AbstractCreature abstractPlayer in self.Players)
                if (abstractPlayer?.realizedCreature is Player player && IsRadiance(player))
                    faceLaserStates.GetValue(abstractPlayer, _ => new FaceLaserState())
                        .ObservePhysicalKey(FaceLaserInput.IsDown(faceLaserKey.Value));
        orig(self);
    }

    private void RainWorldGameShutDownProcess(On.RainWorldGame.orig_ShutDownProcess orig, RainWorldGame self)
    {
        foreach (FaceLaser laser in activeFaceLasers.Where(laser => laser.BelongsTo(self)).ToArray())
            ReleaseFaceLaser(laser);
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

    private static Vector2 FaceLaserHeadOrigin(Player player, Vector2 direction)
    {
        Vector2 head = player.bodyChunks[0].pos;
        if (player.graphicsModule is PlayerGraphics graphics && graphics.head != null)
            head = graphics.head.pos;
        return head + direction * 4f; // brow/front edge of the native head, with a body-chunk fallback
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

    private void RainWorldGameWin(On.RainWorldGame.orig_Win orig, RainWorldGame self, bool malnourished, bool fromWarpPoint)
    {
        bool radianceStory = self != null && self.IsStorySession && self.StoryCharacter.value == CharacterId;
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
    private void ShelterClose(On.ShelterDoor.orig_Close orig, ShelterDoor self)
    {
        if (self.room.game.IsStorySession && self.room.game.StoryCharacter.value == CharacterId)
        {
            bool malnourished = self.room.game.GetStorySession.saveState.malnourished;
            foreach (Player player in self.room.PlayersInRoom)
                if (IsRadiance(player) && !player.dead &&
                    StateFor(player).RefuseSleep(ref player.sleepCounter, ref player.forceSleepCounter, ref player.sleepCurlUp, malnourished)) return;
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
