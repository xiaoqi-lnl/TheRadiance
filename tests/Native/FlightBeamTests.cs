using System;
using System.Reflection;
using System.Runtime.ExceptionServices;
using UnityEngine;

// Exercise the real Plugin flight policy with native Player beam/animation states.
internal static class FlightBeamTests
{
    private const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
    private static readonly Type Plugin = typeof(TheRadiance.Plugin);
    private static readonly Type State = Plugin.Assembly.GetType("TheRadiance.FlightState", true);
    private static readonly Player.AnimationIndex[] BeamAnimations = {
        Player.AnimationIndex.HangFromBeam, Player.AnimationIndex.GetUpOnBeam,
        Player.AnimationIndex.StandOnBeam, Player.AnimationIndex.ClimbOnBeam,
        Player.AnimationIndex.GetUpToBeamTip, Player.AnimationIndex.HangUnderVerticalBeam,
        Player.AnimationIndex.BeamTip, Player.AnimationIndex.ZeroGPoleGrab
    };

    internal static void CancelBeforeNativeUpdate()
    {
        ForEachSupport(f => {
            f.Start();
            On.Player.orig_Update next = (player, eu) => {
                Check(!f.Flying, "Attached player reached native physics with flight still active");
                throw new EndNativeStep();
            };
            try { Invoke(Plugin.GetMethod("PlayerUpdate", All), f.Mod, next, f.Player, false); }
            catch (EndNativeStep) { return; }
            throw new Exception("Native update was not forwarded");
        });
    }

    internal static void SupportStates()
    {
        ForEachSupport(f => Check(f.Supported, "Native beam attachment was mistaken for free flight"));
    }

    internal static void JumpOffNeedsNewPress()
    {
        ForEachSupport(f => {
            Check(!f.Input(true, false) && !f.Flying, "Pole jump started flight");
            f.Airborne(); // Vanilla pole jump changes the movement/animation state.
            Check(!f.Input(false, false) && !f.Flying, "Holding the departure jump started flight");
            Check(!f.Input(false, true), "Release started flight");
            Check(f.Input(true, false) && f.Flying, "Fresh airborne press did not start flight");
            f.Input(false, true);
            Check(f.Input(true, false) && !f.Flying, "Second airborne press did not end flight");
        });
    }

    internal static void GrabCancelsFlight()
    {
        ForEachSupport(f => {
            f.Start();
            Check(f.Input(false, false) && !f.Flying, "Grabbing a beam did not cancel flight");
            Check(!f.Input(true, false) && !f.Flying, "Jump while attached reopened flight");
        });
    }

    internal static void BrushingDoesNotCancel()
    {
        var f = new Fixture();
        // Both beams occupy the player's tile, but native movement has not grabbed either.
        f.Player.room.Tiles[0, 0].horizontalBeam = true;
        f.Player.room.Tiles[0, 0].verticalBeam = true;
        Check(!f.Supported, "Beam tile overlap alone was treated as attachment");
        f.Start();
        Check(!f.Input(false, false) && f.Flying, "Brushing a beam cancelled flight");
    }

    private static void ForEachSupport(Action<Fixture> test)
    {
        var f = new Fixture();
        f.Player.bodyMode = Player.BodyModeIndex.ClimbingOnBeam;
        test(f);
        foreach (var animation in BeamAnimations) {
            f = new Fixture(); f.Player.animation = animation; test(f);
        }
    }

    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static object Invoke(MethodInfo method, object target, params object[] arguments)
    {
        if (method == null) throw new Exception("Missing production flight support policy");
        try { return method.Invoke(target, arguments); }
        catch (TargetInvocationException e) { ExceptionDispatchInfo.Capture(e.InnerException).Throw(); throw; }
    }
    private sealed class EndNativeStep : Exception { }

    private sealed class Fixture
    {
        internal readonly TheRadiance.Plugin Mod = Program.Bare<TheRadiance.Plugin>();
        internal readonly Player Player = Program.Bare<Player>();
        private readonly object flight = Activator.CreateInstance(State, true);

        internal Fixture()
        {
            Plugin.GetField("radianceDeaths", All).SetValue(Mod, Activator.CreateInstance(Plugin.GetField("radianceDeaths", All).FieldType));
            Plugin.GetField("activeRadianceDeaths", All).SetValue(Mod, Activator.CreateInstance(Plugin.GetField("activeRadianceDeaths", All).FieldType));
            var creature = Program.Bare<AbstractCreature>();
            creature.realizedCreature = Player; Player.abstractPhysicalObject = creature;
            Player.SlugCatClass = new SlugcatStats.Name("Radiance");
            typeof(PhysicalObject).GetProperty("bodyChunks").GetSetMethod(true).Invoke(Player,
                new object[] { new[] { new BodyChunk(Player, 0, new Vector2(10, 10), 5f, 1f) } });
            Player.room = Program.Bare<Room>();
            Player.room.Tiles = new Room.Tile[1, 1];
            Player.room.Tiles[0, 0] = new Room.Tile(0, 0, Room.Tile.TerrainType.Air, false, false, false, 0, 0);
            Airborne();
            var field = Plugin.GetField("flightStates", All);
            var table = Activator.CreateInstance(field.FieldType);
            field.FieldType.GetMethod("Add").Invoke(table, new[] { creature, flight });
            field.SetValue(Mod, table);
        }
        internal bool Flying => (bool)State.GetProperty("IsFlying", All).GetValue(flight);
        internal bool Supported => (bool)Invoke(Plugin.GetMethod("HasFlightSupport", All), null, Player);
        internal void Start() => Invoke(State.GetMethod("UpdateToggle", All), flight, true, false, true, true, true);
        internal bool Input(bool pressed, bool released) =>
            (bool)Invoke(Plugin.GetMethod("UpdateFlightToggle", All), null, Player, flight, pressed, released);
        internal void Airborne() { Player.bodyMode = Player.BodyModeIndex.Default; Player.animation = Player.AnimationIndex.None; }
    }
}
