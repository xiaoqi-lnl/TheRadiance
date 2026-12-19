using TheRadiance;
using System.Globalization;

var cases = new (string, Action)[] {
    ("Faith HUD visual feedback rules and simulation clock", FaithHudFeedbackCases.RunAll),
    ("Orb art fits arbitrary aspect ratios and rotates on active simulation time", OrbArtworkPresentationCases.RunAll),
    ("Orb wall windows follow the launch tier and migrate old defaults once", () => {
        Equal(80, OrbWallWindowRules.TicksForTier(1));
        Equal(80, OrbWallWindowRules.TicksForTier(6));
        Equal(160, OrbWallWindowRules.TicksForTier(7));
        Equal(160, OrbWallWindowRules.TicksForTier(9));
        Equal(240, OrbWallWindowRules.TicksForTier(10));
        var migrated=OrbConfigMigration.Migrate(0,1.5d,12f,4d);
        Near(1,migrated.CooldownSeconds); NearFloat(14.4,migrated.SpeedPerTick); Near(8,migrated.LifetimeSeconds); Equal(OrbConfigMigration.CurrentVersion,migrated.MigrationVersion);
        var custom=OrbConfigMigration.Migrate(0,2d,16f,6d);
        Near(2,custom.CooldownSeconds); NearFloat(16,custom.SpeedPerTick); Near(6,custom.LifetimeSeconds);
        var customCooldown=OrbConfigMigration.Migrate(0,2d,12f,5d);
        Near(2,customCooldown.CooldownSeconds); NearFloat(14.4,customCooldown.SpeedPerTick); Near(5,customCooldown.LifetimeSeconds);
        var customSpeed=OrbConfigMigration.Migrate(0,1.5d,16f,5d);
        Near(1,customSpeed.CooldownSeconds); NearFloat(16,customSpeed.SpeedPerTick); Near(5,customSpeed.LifetimeSeconds);
        var versionOne=OrbConfigMigration.Migrate(1,1.5d,12f,4d);
        Near(1.5,versionOne.CooldownSeconds); NearFloat(12,versionOne.SpeedPerTick); Near(8,versionOne.LifetimeSeconds); Equal(OrbConfigMigration.CurrentVersion,versionOne.MigrationVersion);
        var repeat=OrbConfigMigration.Migrate(migrated.MigrationVersion,migrated.CooldownSeconds,migrated.SpeedPerTick,migrated.LifetimeSeconds);
        Near(1,repeat.CooldownSeconds); NearFloat(14.4,repeat.SpeedPerTick); Near(8,repeat.LifetimeSeconds);
        var markedOldValue=OrbConfigMigration.Migrate(OrbConfigMigration.CurrentVersion,1.5d,12f,4d);
        Near(1.5,markedOldValue.CooldownSeconds); NearFloat(12,markedOldValue.SpeedPerTick); Near(4,markedOldValue.LifetimeSeconds);
        var fresh=OrbConfigMigration.Migrate(0,1d,14.4f,OrbConfigMigration.DefaultLifetimeSeconds);
        Near(1,fresh.CooldownSeconds); NearFloat(14.4,fresh.SpeedPerTick); Near(8,fresh.LifetimeSeconds);
    }),
    ("Face laser fires once after telegraph and spends at fire time", () => {
        var s=new FaceLaserState(); var f=new FaithState(4,0);
        Equal((int)FaceLaserAction.Started,(int)s.TryStart(true,true,0,-1,0.2));
        Near(4,f.Remaining); Equal((int)FaceLaserAction.Fire,(int)s.Advance(0.2,true,true,f,4,0.2,1,0.15));
        Near(0,f.Remaining); Equal((int)FaceLaserPhase.Flash,(int)s.Phase);
        Equal((int)FaceLaserAction.None,(int)s.Advance(0.2,true,true,f,4,0.2,1,0.15));
    }),
    ("Face laser pause freezes telegraph and cancellation spends nothing", () => {
        var s=new FaceLaserState(); var f=new FaithState(10,0);
        s.TryStart(true,true,1,0,0.2);
        s.Advance(10,false,true,f,4,0.2,1,0.15); Near(10,f.Remaining); True(s.IsTelegraphing);
        s.Cancel(); False(s.IsActive); Near(10,f.Remaining);
    }),
    ("Face laser cancels invalid telegraph before a frozen simulation tick", () => {
        var s=new FaceLaserState(); var f=new FaithState(10,0);
        s.TryStart(true,true,1,0,0.2);
        s.Advance(0.025,false,false,f,4,0.2,1,0.15);
        False(s.IsActive); Near(10,f.Remaining);
    }),
      ("Face laser clips finite-width diagonal hits to the room rectangle", () => {
          False(FaceLaserMath.HitsRay(100,100,0.7071f,0.7071f,500,500,605,590,14,600,600));
          True(FaceLaserMath.HitsRay(100,100,0.7071f,0.7071f,500,500,590,590,14,600,600));
          False(FaceLaserMath.HitsRay(500,100,-0.7071f,0.7071f,-500,500,-5,590,14,600,600));
          False(FaceLaserMath.HitsRay(100,500,0.7071f,-0.7071f,500,-500,605,10,14,600,600));
          False(FaceLaserMath.HitsRay(500,500,-0.7071f,-0.7071f,-500,-500,-5,10,14,600,600));
          True(FaceLaserMath.HitsRay(500,100,-0.7071f,0.7071f,-500,500,10,590,14,600,600));
          True(FaceLaserMath.HitsRay(100,500,0.7071f,-0.7071f,500,-500,590,10,14,600,600));
          True(FaceLaserMath.HitsRay(500,500,-0.7071f,-0.7071f,-500,-500,10,10,14,600,600));
      }),
    ("One simulated second drains 0.4 faith", () => { var s = new FaithState(100, 0.4); for (int i=0;i<40;i++) s.Tick(0.025, true); Near(99.6, s.Remaining); }),
    ("Inactive time does not drain", () => { var s = new FaithState(100, 0.2); False(s.Tick(300, false)); Near(100, s.Remaining); }),
    ("Zero faith requests death immediately", () => { var s = new FaithState(0, 0.2); True(s.Tick(0.025, true)); }),
    ("Crossing zero clamps and requests death", () => { var s = new FaithState(0.1, 0.2); True(s.Tick(1, true)); Near(0, s.Remaining); }),
    ("Death is requested only once", () => { var s = new FaithState(0.1, 0.2); True(s.Tick(1, true)); False(s.Tick(1, true)); }),
    ("Paused zero faith does not request death yet", () => { var s = new FaithState(0, 0.2); False(s.Tick(1, false)); True(s.Tick(0.025, true)); }),
    ("100 faith at 0.4 per second depletes at 250 seconds", () => { var s = new FaithState(100, 0.4); False(s.Tick(249, true)); Near(0.4, s.Remaining); True(s.Tick(1, true)); }),
    ("Food mirrors whole and quarter pips", () => { var s = new FaithState(67.5, 0.2); Equal(6, s.WholeFood); Equal(3, s.QuarterFood); }),
    ("Exactly 60 faith qualifies for sleep", () => True(new FaithState(60, 0.2).CanHibernate)),
    ("Below 60 faith does not qualify for sleep", () => { var s = new FaithState(59.99, 0.2); False(s.CanHibernate); Equal(5, s.WholeFood); Equal(3, s.QuarterFood); }),
    ("New story carryover default is ten", () => DecimalEqual(10m, FaithCarryoverRules.FirstCycleFaith)),
    ("Successful hibernation carryover subtracts sixty with a ten-point floor", () => {
        True(FaithCarryoverRules.TryCalculateNextFaith(60m, out decimal atThreshold)); Near(10, (double)atThreshold);
        True(FaithCarryoverRules.TryCalculateNextFaith(65m, out decimal sixtyFive)); Near(10, (double)sixtyFive);
        True(FaithCarryoverRules.TryCalculateNextFaith(70m, out decimal seventy)); Near(10, (double)seventy);
        True(FaithCarryoverRules.TryCalculateNextFaith(75.5m, out decimal fractional)); Near(15.5, (double)fractional);
        True(FaithCarryoverRules.TryCalculateNextFaith(100m, out decimal full)); Near(40, (double)full);
        False(FaithCarryoverRules.TryCalculateNextFaith(59.99m, out _));
    }),
    ("Faith carryover record round-trips decimal precision and slot identity", () => {
        decimal exact = 15.123456789123456789m;
        string record = FaithCarryoverRules.FormatEntry(2, exact);
        True(FaithCarryoverRules.TryParseEntry(record, out int slot, out decimal restored));
        Equal(2, slot);
        if (exact != restored) throw new Exception("decimal faith precision changed during save serialization");
        FaithState state = FaithState.FromExact(restored, 0);
        if (state.ExactRemaining != exact) throw new Exception("restored FaithState lost decimal precision");
    }),
    ("Updating one carryover slot preserves every other player balance", () => {
        var records = new List<string> { "THERADIANCE_FAITH_CARRYOVER_V1_SLOT_0<dpB>8.5", FaithCarryoverRules.FormatEntry(1, 22.25m), "unrelated-entry" };
        FaithCarryoverRules.WriteSlot(records, 0, 40m);
        True(FaithCarryoverRules.TryReadSlot(records, 0, out decimal first)); Near(40, (double)first);
        True(FaithCarryoverRules.TryReadSlot(records, 1, out decimal second)); Near(22.25, (double)second);
        Equal(3, records.Count);
        if(records[1] != "unrelated-entry") throw new Exception("unrelated save entry changed");
    }),
    ("Missing and malformed carryover records default to ten", () => {
        var records = new List<string> { "THERADIANCE_FAITH_CARRYOVER_V1_SLOT_0<dpB>NaN", "THERADIANCE_FAITH_CARRYOVER_V1_SLOT_1<dpB>80" };
        False(FaithCarryoverRules.TryReadSlot(records, 0, out decimal first)); Near(10, (double)first);
        False(FaithCarryoverRules.TryReadSlot(records, 1, out decimal second)); Near(10, (double)second);
        False(FaithCarryoverRules.TryParseEntry("THERADIANCE_FAITH_CARRYOVER_V1_SLOT_-1<dpB>5", out _, out _));
        foreach (decimal legacy in new[] { 1m, 7.5m, 9.9m }) {
            var old = new[] { "THERADIANCE_FAITH_CARRYOVER_V1_SLOT_3<dpB>" + legacy.ToString(CultureInfo.InvariantCulture) };
            True(FaithCarryoverRules.TryParseEntry(old[0], out int oldSlot, out decimal oldValue)); Equal(3, oldSlot); DecimalEqual(legacy, oldValue);
            True(FaithCarryoverRules.TryReadSlot(old, 3, out decimal upgraded)); DecimalEqual(10m, upgraded);
        }
        foreach(decimal writeValue in new[] { 1m, 9.99m }) {
            bool rejected=false; try { FaithCarryoverRules.FormatEntry(0,writeValue); } catch(ArgumentOutOfRangeException) { rejected=true; }
            True(rejected);
        }
        var preserved = new[] { FaithCarryoverRules.FormatEntry(0,10m), FaithCarryoverRules.FormatEntry(1,15.123456789123456789m), FaithCarryoverRules.FormatEntry(2,40m) };
        for(int i=0;i<preserved.Length;i++){ True(FaithCarryoverRules.TryReadSlot(preserved,i,out decimal v)); DecimalEqual(new[]{10m,15.123456789123456789m,40m}[i],v); }
    }),
    ("Players have separate resource state", () => { var a = new FaithState(100, 0.2); var b = new FaithState(100, 0.2); a.Tick(10, true); Near(98, a.Remaining); Near(100, b.Remaining); }),
    ("Refusing low-faith sleep restores player controls", () => { var s = new FaithState(50, 0.2); int sleep=-24, force=261; float curl=1; True(s.RefuseSleep(ref sleep, ref force, ref curl)); Equal(0, sleep); Equal(0, force); Near(0, curl); }),
    ("Sufficient-faith sleep leaves vanilla state intact", () => { var s = new FaithState(60, 0.2); int sleep=-24, force=261; float curl=1; False(s.RefuseSleep(ref sleep, ref force, ref curl)); Equal(-24, sleep); Equal(261, force); Near(1, curl); }),
    ("Meditation adds recovery while natural decay continues", () => { var s = new FaithState(50, 0.4); False(s.Tick(1, true, true, 4)); Near(53.6, s.Remaining); True(s.IsMeditating); }),
    ("Meditation caps faith at 100", () => { var s = new FaithState(99, 0.4); False(s.Tick(10, true, true, 4)); Near(100, s.Remaining); }),
    ("Releasing meditation resumes passive loss immediately", () => { var s = new FaithState(50, 0.4); s.Tick(1, true, true, 4); s.Tick(1, true, false, 4); Near(53.2, s.Remaining); False(s.IsMeditating); }),
    ("Inactive meditation neither drains nor recovers", () => { var s = new FaithState(50, 0.4); s.Tick(10, false, true, 4); Near(50, s.Remaining); False(s.IsMeditating); }),
    ("Zero faith cannot be saved by starting meditation", () => { var s = new FaithState(0, 0.4); True(s.Tick(1, true, true, 4)); Near(0, s.Remaining); False(s.IsMeditating); }),
    ("Meditation cannot revive a depleted state", () => { var s = new FaithState(0.1, 0.4); True(s.Tick(1, true)); False(s.Tick(10, true, true, 4)); Near(0, s.Remaining); False(s.IsMeditating); }),
    ("Meditation can restore the hibernation threshold", () => { var s = new FaithState(58, 0.4); False(s.CanHibernate); s.Tick(1, true, true, 4); True(s.CanHibernate); Equal(6, s.WholeFood); }),
    ("Forty simulation ticks recover exactly 3.6 net faith", () => { var s = new FaithState(50, 0.4); for(int i=0;i<40;i++) s.Tick(0.025, true, true, 4); Near(53.6, s.Remaining); }),
    ("Default meditation restores exactly 2 net faith per second", () => { var s = new FaithState(50, 0.4); s.Tick(1, true, true, FaithState.DefaultMeditationRecovery); Near(52, s.Remaining); }),
    ("Default meditation takes 25 seconds to restore 50 faith", () => { var s = new FaithState(50, 0.4); s.Tick(24, true, true, FaithState.DefaultMeditationRecovery); Near(98, s.Remaining); s.Tick(1, true, true, FaithState.DefaultMeditationRecovery); Near(100, s.Remaining); }),
    ("Normal jump scales vertical launch and held boost", () => { float a=4,b=3,c=8; JumpTuning.Apply(true,1.2f,ref a,ref b,ref c); NearFloat(4.8,a); NearFloat(3.6,b); NearFloat(9.6,c); }),
    ("Jump multiplier one preserves vanilla values", () => { float a=4,b=3,c=8; JumpTuning.Apply(true,1,ref a,ref b,ref c); NearFloat(4,a); NearFloat(3,b); NearFloat(8,c); }),
    ("Special jump does not get normal jump enhancement", () => { float a=9,b=7,c=5; JumpTuning.Apply(false,1.2f,ref a,ref b,ref c); NearFloat(9,a); NearFloat(7,b); NearFloat(5,c); }),
    ("Failed or downward jump is not amplified", () => { float a=0,b=-3,c=0; JumpTuning.Apply(true,1.2f,ref a,ref b,ref c); NearFloat(0,a); NearFloat(-3,b); NearFloat(0,c); }),
    ("Zero configured decay preserves faith", () => { var s = new FaithState(100, 0); False(s.Tick(10000, true)); Near(100, s.Remaining); }),
    ("Sword spends exact faith cost", () => { var s=new FaithState(10,0.8); True(s.TrySpend(2)); Near(8,s.Remaining); }),
    ("Insufficient faith rejects sword without changing resource", () => { var s=new FaithState(1,0.8); False(s.TrySpend(2)); Near(1,s.Remaining); }),
    ("Exact-cost sword depletes and requests death once", () => { var s=new FaithState(2,0.8); True(s.TrySpend(2)); Near(0,s.Remaining); True(s.Tick(0.025,true)); False(s.Tick(0.025,true)); }),
    ("Free swords require a living positive-faith state", () => { var alive=new FaithState(1,0); True(alive.TrySpend(0)); Near(1,alive.Remaining); var dead=new FaithState(0,0); False(dead.TrySpend(0)); }),
    ("Spending stops active meditation", () => { var s=new FaithState(50,0.8); s.Tick(1,true,true,2.8); True(s.IsMeditating); True(s.TrySpend(2)); False(s.IsMeditating); Near(50,s.Remaining); }),
    ("Dead resource state cannot spend", () => { var s=new FaithState(0,0); s.Tick(1,true); False(s.TrySpend(0)); }),
    ("No target costs nothing and does not start cooldown", () => { var a=new SwordAttackState(); var f=new FaithState(50,0.8); False(a.TryFire(true,true,false,f,2,0.4)); Near(50,f.Remaining); True(a.Ready); True(a.Feedback==SwordFeedback.NoTarget); }),
    ("Unable to act cannot fire or spend", () => { var a=new SwordAttackState(); var f=new FaithState(50,0.8); False(a.TryFire(true,false,true,f,2,0.4)); Near(50,f.Remaining); True(a.Ready); }),
    ("Released input cannot fire", () => { var a=new SwordAttackState(); var f=new FaithState(50,0.8); False(a.TryFire(false,true,true,f,2,0.4)); Near(50,f.Remaining); }),
    ("Held attack obeys cooldown then fires again", () => { var a=new SwordAttackState(); var f=new FaithState(50,0.8); True(a.TryFire(true,true,true,f,2,0.4)); False(a.TryFire(true,true,true,f,2,0.4)); a.Advance(0.375,true); False(a.Ready); a.Advance(0.025,true); True(a.Ready); True(a.TryFire(true,true,true,f,2,0.4)); Near(46,f.Remaining); }),
    ("Paused cooldown does not advance", () => { var a=new SwordAttackState(); var f=new FaithState(50,0.8); True(a.TryFire(true,true,true,f,2,0.4)); a.Advance(100,false); False(a.Ready); Near(48,f.Remaining); }),
    ("Low-faith attack reports failure without cooldown", () => { var a=new SwordAttackState(); var f=new FaithState(1,0.8); False(a.TryFire(true,true,true,f,2,0.4)); True(a.Ready); True(a.Feedback==SwordFeedback.LowFaith); Near(1,f.Remaining); }),
    ("One active attack tick drains cost plus passive decay", () => { var a=new SwordAttackState(); var f=new FaithState(100,0.8); True(a.TryFire(true,true,true,f,2,0.4)); f.Tick(0.025,true,false,2.8); Near(97.98,f.Remaining); }),
    ("Homing turns by no more than its angular limit", () => Near(0.25,SwordMath.TurnTowards(0,Math.PI/2,0.25))),
    ("Homing takes shortest route across angle wrap", () => Near(179*Math.PI/180+0.02,SwordMath.TurnTowards(179*Math.PI/180,-179*Math.PI/180,0.02))),
    ("Homing does not overshoot desired heading", () => Near(0.1,SwordMath.TurnTowards(0,0.1,0.25))),
    ("Players and dead creatures are never eligible", () => { False(SwordMath.CanTarget(true,false,false)); False(SwordMath.CanTarget(false,true,false)); }),
    ("Neutral living creatures are eligible while companions remain protected", () => { True(SwordMath.CanTarget(false,false,false)); False(SwordMath.CanTarget(false,false,true)); }),
    ("Known social-memory companion is protected before tracker recognition", () => True(SwordMath.IsCompanion(false,0.8,0.8))),
    ("Friendship requires both vanilla affinity thresholds", () => { False(SwordMath.IsCompanion(false,0.8,0.5)); False(SwordMath.IsCompanion(false,0.5,0.8)); True(SwordMath.IsCompanion(true,0,0)); }),
    ("Dialog freeze and game pause freeze sword simulation", () => { True(SwordMath.IsSimulationPaused(false,true,false)); True(SwordMath.IsSimulationPaused(false,false,true)); False(SwordMath.IsSimulationPaused(false,false,false)); }),
    ("Map lock sleeping and scripted controller block real attack input", () => { False(SwordMath.CanUseInput(false,true,false)); False(SwordMath.CanUseInput(true,false,false)); False(SwordMath.CanUseInput(false,false,true)); True(SwordMath.CanUseInput(false,false,false)); }),
    ("Precise terrain block rejects approximate visibility", () => { False(SwordMath.CanSee(true,true)); False(SwordMath.CanSee(false,false)); True(SwordMath.CanSee(true,false)); }),
    ("Airborne standing posture without body contact is not grounded", () => { False(FlightMath.HasGroundContact(0)); True(FlightMath.HasGroundContact(-1)); }),
    ("Normal jump can enable flight after body contact clears", () => { var f=new FlightState(); False(f.UpdateToggle(true,false,true,true,false)); f.UpdateToggle(false,true,true,true,true); True(f.UpdateToggle(true,false,true,true,true)); True(f.IsFlying); }),
    ("Upward flight input does not cancel flight while body contact stays clear", () => { var f=new FlightState(); f.UpdateToggle(true,false,true,true,true); f.UpdateToggle(false,true,true,true,true); True(f.IsFlying); }),
    ("Flight starts from an airborne jump press", () => { var f=new FlightState(); True(f.UpdateToggle(true,false,true,true,true)); True(f.IsFlying); }),
    ("Second airborne jump press toggles flight off", () => { var f=new FlightState(); f.UpdateToggle(true,false,true,true,true); f.UpdateToggle(false,true,true,true,true); True(f.UpdateToggle(true,false,true,true,true)); False(f.IsFlying); }),
    ("Ground contact always cancels flight", () => { var f=new FlightState(); f.UpdateToggle(true,false,true,true,true); True(f.UpdateToggle(false,true,false,true,true)); False(f.IsFlying); }),
    ("Ground jump frame cannot accidentally enable flight", () => { var f=new FlightState(); False(f.UpdateToggle(true,false,true,true,false)); False(f.IsFlying); }),
    ("Hit cancels flight and blocks same held jump from reopening it", () => { var f=new FlightState(); f.UpdateToggle(true,false,true,true,true); True(f.CancelFromHit()); False(f.IsFlying); False(f.UpdateToggle(true,false,true,true,true)); False(f.IsFlying); }),
    ("Hit lock clears after jump is released", () => { var f=new FlightState(); f.UpdateToggle(true,false,true,true,true); f.CancelFromHit(); f.UpdateToggle(false,true,true,true,true); True(f.UpdateToggle(true,false,true,true,true)); True(f.IsFlying); }),
    ("Masked Jump during stun is not a physical release", () => {
        var f=new FlightState();
        f.CancelFromHit();
        // Processed Jump is false during stun, but the physical button stays held.
        // The second argument is an explicit physical-release observation.
        for (int i=0;i<5;i++) f.UpdateToggle(false,false,true,false,true);
        True(f.SuppressToggleUntilJumpRelease);
        // Vanilla reports a new processed press on recovery, without a real release.
        False(f.UpdateToggle(true,false,true,true,true));
        False(f.IsFlying);
    }),
    ("Real Jump release during stun allows a later airborne press", () => {
        var f=new FlightState();
        f.CancelFromHit();
        f.UpdateToggle(false,true,true,false,true);
        False(f.SuppressToggleUntilJumpRelease);
        True(f.UpdateToggle(true,false,true,true,true));
        True(f.IsFlying);
    }),
    ("Real Jump release on ground clears hit lock without starting flight", () => {
        var f=new FlightState();
        f.CancelFromHit();
        False(f.UpdateToggle(false,true,false,false,false));
        False(f.SuppressToggleUntilJumpRelease);
        False(f.IsFlying);
        True(f.UpdateToggle(true,false,true,true,true));
    }),
    ("Flight keeps configured gravity while idle", () => { float x=0,y=0; FlightMath.Apply(0.9f,0.22f,0,0,6,0.22f,0.92f,ref x,ref y); y-=0.9f; NearFloat(-0.198f,y); }),
    ("Flight steering normalizes diagonal input", () => { float x=0,y=0; FlightMath.Apply(0,0.22f,1,1,6,0.5f,1f,ref x,ref y); NearFloat(2.1213202f,x); NearFloat(2.1213202f,y); }),
    ("Flight idle drag slows horizontal drift", () => { float x=4,y=0; FlightMath.Apply(0.9f,0.22f,0,0,6,0.22f,0.92f,ref x,ref y); y-=0.9f; NearFloat(3.68f,x); NearFloat(-0.198f,y); }),
    ("Zero-gravity flight from rest has no displacement over 100 native ticks", () => {
        float x=0,y=0;
        double positionY=0;
        for (int i=0;i<100;i++) {
            FlightMath.Apply(0.9f,0f,0,0,6,0.22f,0.92f,ref x,ref y);
            // Native BodyChunk.Update order: gravity, air friction, then integration/collision.
            y=(y-0.9f)*0.999f;
            positionY+=y;
        }
        Near(0,positionY);
        NearFloat(0,y);
    }),
    ("Full flight gravity matches native falling displacement over 100 ticks", () => {
        float x=0,y=0,nativeY=0;
        double positionY=0,nativePositionY=0;
        for (int i=0;i<100;i++) {
            FlightMath.Apply(0.9f,1f,0,0,6,0.22f,1f,ref x,ref y);
            y=(y-0.9f)*0.999f;
            nativeY=(nativeY-0.9f)*0.999f;
            positionY+=y;
            nativePositionY+=nativeY;
        }
        Near(nativePositionY,positionY);
    }),
    ("Flight steering affects the current integration step", () => {
        float x=0,y=0;
        FlightMath.Apply(0.9f,0.22f,0,1,6,1f,0.92f,ref x,ref y);
        y=(y-0.9f)*0.999f;
        NearFloat(5.796198f,y);
    }),
    ("Default flight gravity produces only scaled falling displacement over 100 ticks", () => {
        float x=0,y=0;
        double positionY=0;
        for (int i=0;i<100;i++) {
            FlightMath.Apply(0.9f,FlightMath.DefaultGravityScale,0,0,6,0.22f,0.92f,ref x,ref y);
            y=(y-0.9f)*0.999f;
            positionY+=y;
        }
        // v[n] = .91908*v[n-1] - .197802; sum the geometric series for n=1..100.
        if (Math.Abs(positionY - (-216.6840585))>0.001)
            throw new Exception($"expected deltaY -216.6840585, got {positionY}");
    }),
    ("Upward steering contributes its intended displacement on every tick", () => {
        float x=0,y=0;
        double positionY=0;
        for (int i=0;i<100;i++) {
            FlightMath.Apply(0.9f,0.22f,0,1,6,1f,0.92f,ref x,ref y);
            y=(y-0.9f)*0.999f;
            positionY+=y;
        }
        // Full steering resets to 6 before scaled gravity/friction: 5.796198 per tick.
        if (Math.Abs(positionY-579.6198)>0.001)
            throw new Exception($"expected deltaY 579.6198, got {positionY}");
    }),
    ("Default flying sword damage is ten", () => NearFloat(10,SwordAttackState.DefaultDamage)),
    ("Plague faith recovery adds without meditation", () => { var f=new FaithState(50,0.8); Near(5,f.Recover(5)); Near(55,f.Remaining); False(f.IsMeditating); }),
    ("Plague faith recovery respects maximum and reports actual gain", () => { var f=new FaithState(99,0.8); Near(1,f.Recover(5)); Near(100,f.Remaining); Near(0,f.Recover(5)); }),
    ("Plague faith cannot revive zero or depleted player", () => { var f=new FaithState(0,0.8); Near(0,f.Recover(5)); Near(0,f.Remaining); True(f.Tick(0.025,true)); Near(0,f.Recover(5)); }),
    ("Plague pulses once after forty active simulation ticks", () => { var p=new PlagueState(); int n=0; for(int i=0;i<39;i++) n+=p.Advance(0.025,true,true); Equal(0,n); Equal(1,p.Advance(0.025,true,true)); }),
    ("Plague preserves fractional time across room realization", () => { var p=new PlagueState(); Equal(0,p.Advance(0.75,true,true)); Equal(0,p.Advance(100,true,false)); Equal(1,p.Advance(0.25,true,true)); }),
    ("Paused plague neither pulses nor catches up later", () => { var p=new PlagueState(); Equal(0,p.Advance(100,false,true)); Equal(0,p.Advance(0.5,true,true)); Equal(1,p.Advance(0.5,true,true)); }),
    ("Plague death rewards and burst are consumed once", () => { var p=new PlagueState(); True(p.TryHandleDeath()); False(p.TryHandleDeath()); Equal(0,p.Advance(10,true,true)); }),
    ("Plague larger active steps preserve number of pulses", () => { var p=new PlagueState(); Equal(2,p.Advance(2.5,true,true)); Equal(1,p.Advance(0.5,true,true)); }),
    ("Stateless creatures accumulate poison load across pulses", () => { var p=new PlagueState(); Near(0.25,p.AccumulateStatelessDamage(0.25)); Near(0.5,p.AccumulateStatelessDamage(0.25)); }),
    ("Living nonplayers can be infected but players and dead cannot", () => { True(PlagueRules.CanInfect(false,false)); False(PlagueRules.CanInfect(true,false)); False(PlagueRules.CanInfect(false,true)); }),
    ("Rage attacks other living creatures but never Radiance or itself", () => { True(PlagueRules.RageTarget(false,false,false)); False(PlagueRules.RageTarget(true,false,false)); False(PlagueRules.RageTarget(false,true,false)); False(PlagueRules.RageTarget(false,false,true)); }),
    ("Abstract and inactive-room deaths do not settle in a cached room", () => { False(PlagueRules.CanSettleDeath(false,true)); False(PlagueRules.CanSettleDeath(true,false)); True(PlagueRules.CanSettleDeath(true,true)); }),
    ("Visible faith motes do not depend on gain at the cap", () => { var f=new FaithState(100,0.8); Near(0,f.Recover(5)); True(PlagueRules.ShowMotes(true,true)); False(PlagueRules.ShowMotes(false,true)); False(PlagueRules.ShowMotes(true,false)); }),
    ("Feather tail has seven ordered visual layers", () => { Equal(7,FeatherLayout.Count); for(int i=0;i<7;i++){var p=FeatherLayout.Pose(i,0); True(p.Anchor>=0 && p.Anchor<=1); True(p.LengthScale>0);} }),
    ("Paired feathers mirror their image orientation", () => { for(int i=0;i<6;i+=2){True(FeatherLayout.Pose(i,0).Mirror); False(FeatherLayout.Pose(i+1,0).Mirror);} False(FeatherLayout.Pose(6,0).Mirror); }),
    ("Center feather covers distal layered seam", () => { var center=FeatherLayout.Pose(6,0); True(center.Anchor>FeatherLayout.Pose(0,0).Anchor); True(center.LengthScale>=FeatherLayout.Pose(4,0).LengthScale); }),
    ("Feather phase gives bounded independent movement", () => { var a=FeatherLayout.Pose(0,0); var b=FeatherLayout.Pose(0,1); True(System.Math.Abs(a.AngleDegrees-b.AngleDegrees)>0.01); for(int i=0;i<6;i++) True(System.Math.Abs(FeatherLayout.Pose(i,99).AngleDegrees)<=32); }),
    ("Tail path measures actual segment arc length", () => Near(7,FeatherLayout.PathLength(new[]{new TailPoint(0,0),new TailPoint(3,0),new TailPoint(3,4)}))),
    ("Feather roots interpolate by arc length instead of segment index", () => {var p=FeatherLayout.Sample(new[]{new TailPoint(0,0),new TailPoint(2,0),new TailPoint(2,8)},0.5,out var t); Near(2,p.X);Near(3,p.Y);Near(0,t.X);Near(1,t.Y);}),
    ("Repeated tail points do not create invalid tangents", () => {var p=FeatherLayout.Sample(new[]{new TailPoint(1,2),new TailPoint(1,2),new TailPoint(5,2)},0.5,out var t);Near(3,p.X);Near(2,p.Y);Near(1,t.X);Near(0,t.Y);}),
    ("Tail endpoints are clamped safely", () => {var points=new[]{new TailPoint(2,3),new TailPoint(6,3)};Near(2,FeatherLayout.Sample(points,-1,out _).X);Near(6,FeatherLayout.Sample(points,2,out _).X);}),
    ("Collapsed tail path has a finite usable fallback", () => {var p=FeatherLayout.Sample(new[]{new TailPoint(4,5),new TailPoint(4,5)},0.4,out var t);Near(4,p.X);Near(5,p.Y);Near(1,t.X);Near(0,t.Y);}),
    ("Feather first frame starts extended instead of whipping from origin", () => {var f=new FeatherDynamics();f.Step(new(20,30),new(1,0),40,true);Near(60,f.Tip.X);Near(30,f.Tip.Y);}),
    ("Feather root stays attached while tip lags a transverse movement", () => {var f=new FeatherDynamics();f.Step(new(0,0),new(1,0),40,true);f.Step(new(0,5),new(1,0),40,true);Near(0,f.PointAt(new(0,5),new(1,0),40,1,0).X);Near(5,f.PointAt(new(0,5),new(1,0),40,1,0).Y);True(f.Tip.Y<4);True(f.Tip.Y>0);}),
    ("Feather bends within its length instead of only rotating a rigid quad", () => {var f=new FeatherDynamics();f.Step(new(0,0),new(1,0),40,true);f.Step(new(0,8),new(1,0),40,true);var m=f.PointAt(new(0,8),new(1,0),40,1,0.5);True(Math.Abs(m.Y-8)>0.1);True(Math.Abs(m.Y-(8+f.Tip.Y)/2)>0.1);}),
    ("Feather tip settles after motion stops", () => {var f=new FeatherDynamics();f.Step(new(0,0),new(1,0),40,true);f.Step(new(0,8),new(1,0),40,true);for(int i=0;i<300;i++)f.Step(new(0,8),new(1,0),40,true);True(Math.Abs(f.Tip.Y-8)<0.5);True(f.Tip.X>39);}),
    ("Feather paused updates freeze both interpolation samples", () => {var f=new FeatherDynamics();f.Step(new(0,0),new(1,0),40,true);f.Step(new(0,8),new(1,0),40,true);var tip=f.Tip;var last=f.LastTip;for(int i=0;i<80;i++)f.Step(new(0,100),new(0,1),40,false);Near(tip.X,f.Tip.X);Near(tip.Y,f.Tip.Y);Near(last.X,f.LastTip.X);Near(last.Y,f.LastTip.Y);}),
    ("Teleport resets feather history rather than drawing a room-spanning streak", () => {var f=new FeatherDynamics();f.Step(new(0,0),new(1,0),40,true);f.Step(new(2000,1000),new(1,0),40,true);Near(2040,f.Tip.X);Near(1000,f.Tip.Y);Near(f.Tip.X,f.LastTip.X);}),
    ("Feather sharp turns stay supported and bounded", () => {var f=new FeatherDynamics();f.Step(new(0,0),new(1,0),40,true);for(int i=0;i<120;i++){f.Step(new(0,0),new(0,1),40,true);True(f.Tip.Y>=31.9);True(Math.Abs(f.Tip.X)<=14.01);True(f.Tip.X*f.Tip.X+f.Tip.Y*f.Tip.Y<=1600.00001);}}),
    ("Drawing multiple cameras does not advance feather physics", () => {var f=new FeatherDynamics();f.Step(new(0,0),new(1,0),40,true);f.Step(new(0,8),new(1,0),40,true);var tip=f.Tip;for(int i=0;i<30;i++)f.PointAt(new(0,8),new(1,0),40,i/30d,0.7);Near(tip.X,f.Tip.X);Near(tip.Y,f.Tip.Y);}),
    ("Feather draw interpolates tip with a coherent interpolated root", () => {var f=new FeatherDynamics();f.Step(new(0,0),new(1,0),40,true);f.Step(new(0,5),new(1,0),40,true);var p=f.PointAt(new(0,2.5),new(1,0),40,0.5,1);Near((f.LastTip.X+f.Tip.X)/2,p.X);Near((f.LastTip.Y+f.Tip.Y)/2,p.Y);}),
    ("Reset removes previous room inertia", () => {var f=new FeatherDynamics();f.Step(new(0,0),new(1,0),40,true);f.Step(new(0,8),new(1,0),40,true);f.Reset();f.Step(new(10,20),new(0,1),30,true);Near(10,f.Tip.X);Near(50,f.Tip.Y);Near(f.Tip.Y,f.LastTip.Y);}),
    ("Uninitialized feather can draw a finite straight fallback", () => {var f=new FeatherDynamics();var p=f.PointAt(new(2,3),new(1,0),40,0.5,0.5);Near(22,p.X);Near(3,p.Y);}),
    ("First draw after a room warp cannot use an old room tip", () => {var f=new FeatherDynamics();f.Step(new(0,0),new(1,0),40,true);var p=f.PointAt(new(2000,1000),new(1,0),40,0.5,0.5);Near(2020,p.X);Near(1000,p.Y);}),
    ("Interpolated reversal cannot fold a feather shaft backwards", () => {var f=new FeatherDynamics();f.Step(new(0,0),new(1,0),40,true);f.Step(new(0,0),new(-1,0),40,true);double previous=0;for(int i=1;i<=8;i++){var p=f.PointAt(new(0,0),new(-1,0),40,0.5,i/8d);True(p.X<=previous+1e-8);previous=p.X;}}),
    ("Debug tier karma adjustment clamps 1..10 bounds, steps, and maxes cleanly", () => {
        Equal(0, DivineProgressionRules.AdjustKarma(0, -1));
        Equal(0, DivineProgressionRules.AdjustKarma(-5, -1));
        Equal(1, DivineProgressionRules.AdjustKarma(0, 1));
        Equal(0, DivineProgressionRules.AdjustKarma(1, -1));
        Equal(8, DivineProgressionRules.AdjustKarma(9, -1));
        Equal(9, DivineProgressionRules.AdjustKarma(9, 1));
        Equal(9, DivineProgressionRules.AdjustKarma(20, 1));
        Equal(9, DivineProgressionRules.AdjustKarma(0, DivineProgressionRules.MaximumKarma));
        Equal(9, DivineProgressionRules.AdjustKarma(5, DivineProgressionRules.MaximumKarma));
        Equal(1, DivineProgressionRules.TierFromKarma(0));
        Equal(10, DivineProgressionRules.TierFromKarma(9));
    }),
}.Concat(SkillInputTests.Cases)
 .Concat(SkillInputTests.GraceCases)
 .Concat(ProgressionCases.Cases)
 .Concat(SwordGrowthCases.Cases)
 .Concat(PlagueSeverityCases.Cases)
 .Concat(OracleDialogueCases.Cases)
 .Concat(OracleInfectionCases.Cases)
 .Concat(DreamCases.Cases)
 .Concat(PlagueHeavyWindowCases.Cases)
 .Concat(PlagueRewardCases.Cases)
 .Concat(TeleportStateCases.Cases)
 .Concat(MeditationTeleportGestureCases.Cases)
 .Concat(MothFamiliarCases.Cases).ToArray();
if (args.Length > 0)
{
    cases = cases.Where(test => test.Item1.IndexOf(args[0], StringComparison.OrdinalIgnoreCase) >= 0).ToArray();
    if (cases.Length == 0) throw new ArgumentException("No pure test matched: " + args[0]);
}
int failed = 0;
foreach (var (name, test) in cases) { try { test(); Console.WriteLine("PASS " + name); } catch (Exception e) { failed++; Console.WriteLine("FAIL " + name + ": " + e.Message); } }
Console.WriteLine($"{cases.Length-failed}/{cases.Length} passed");
return failed == 0 ? 0 : 1;
static void Near(double expected, double actual) { if (Math.Abs(expected-actual)>1e-8) throw new Exception($"expected {expected}, got {actual}"); }
static void DecimalEqual(decimal expected, decimal actual) { if (expected!=actual) throw new Exception($"expected {expected}, got {actual}"); }
static void Equal(int expected, int actual) { if (expected!=actual) throw new Exception($"expected {expected}, got {actual}"); }
static void True(bool value) { if (!value) throw new Exception("expected true"); }
static void False(bool value) { if (value) throw new Exception("expected false"); }
static void NearFloat(double expected,float actual) { if(Math.Abs(expected-actual)>0.00001) throw new Exception($"expected {expected}, got {actual}"); }
