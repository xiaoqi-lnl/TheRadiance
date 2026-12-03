using System;
using System.Collections.Generic;
using System.Reflection;
using TheRadiance;

internal static class SwordVolleyBoundaryCases
{
    private static readonly BindingFlags Private = BindingFlags.Static | BindingFlags.NonPublic;
    private sealed class Shot { internal Creature Target; internal float Damage, Speed, Offset; }

    internal static readonly (string Name, Action Test)[] Cases = {
        ("Production sword volley emits tier-scaled shots at one target and spends once", () => {
            foreach (int tier in new[] { 1, 5, 10 }) {
                var (owner, faith, attack) = Setup(tier);
                Creature target = Program.Bare<ProbeCreature>();
                var shots = new List<Shot>();
                bool fired = Fire(owner, target, attack, faith, true, true, shots);
                Equal(true, fired);
                Equal(tier == 1 ? 1 : tier == 5 ? 2 : 3, shots.Count);
                Near(8d, Number(Property(faith, "Remaining"))); // one configured cost for the cast
                for (int i = 0; i < shots.Count; i++) {
                    Same(target, shots[i].Target);
                    Near(10d * (1d + (tier - 1d) / 9d), shots[i].Damage);
                    Near(20d + 10d * (tier - 1d) / 9d, shots[i].Speed);
                }
                MethodInfo advance = attack.GetType().GetMethod("Advance", BindingFlags.Instance | BindingFlags.NonPublic);
                double cooldown = 0.4d * (1d - 0.5d * (tier - 1d) / 9d);
                advance.Invoke(attack, new object[] { cooldown - 0.0001d, true });
                Equal(false, (bool)Property(attack, "Ready"));
                advance.Invoke(attack, new object[] { 0.0002d, true });
                Equal(true, (bool)Property(attack, "Ready"));
                if (tier == 1) Near(0, shots[0].Offset);
                else if (tier == 5) { True(shots[0].Offset < 0); True(shots[1].Offset > 0); }
                else { True(shots[0].Offset < shots[1].Offset); Near(0, shots[1].Offset); True(shots[1].Offset < shots[2].Offset); }
            }
        }),
        ("Production sword volley rejects no target without charge or cooldown", () => {
            var (owner, faith, attack) = Setup(5);
            var shots = new List<Shot>();
            Equal(false, Fire(owner, null, attack, faith, true, true, shots));
            Equal(0, shots.Count); Near(10, Number(Property(faith, "Remaining"))); Equal(true, (bool)Property(attack, "Ready"));
        }),
        ("Production sword volley rejects unavailable action without charge", () => {
            var (owner, faith, attack) = Setup(10);
            var shots = new List<Shot>();
            Equal(false, Fire(owner, Program.Bare<ProbeCreature>(), attack, faith, true, false, shots));
            Equal(0, shots.Count); Near(10, Number(Property(faith, "Remaining")));
        }),
    };

    private static (Player Owner, object Faith, object Attack) Setup(int tier)
    {
        var name = new SlugcatStats.Name("Radiance", false);
        SaveState save = Program.Bare<SaveState>();
        save.saveStateNumber = name;
        save.deathPersistentSaveData = Program.Bare<DeathPersistentSaveData>();
        save.deathPersistentSaveData.karma = tier - 1;
        save.deathPersistentSaveData.karmaCap = 9;
        StoryGameSession session = Program.Bare<StoryGameSession>();
        session.saveState = save;
        session.saveStateNumber = name;
        RainWorldGame game = Program.Bare<RainWorldGame>();
        typeof(RainWorldGame).GetField("session", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).SetValue(game, session);
        if (!game.IsStorySession || game.StoryCharacter.value != "Radiance") throw new Exception("fixture is not a Radiance story");
        Room room = Program.Bare<Room>(); room.game = game;
        Player owner = Program.Bare<Player>(); owner.room = room;
        System.Reflection.Assembly assembly = typeof(Plugin).Assembly;
        Type faithType = assembly.GetType("TheRadiance.FaithState", true);
        object faith = Activator.CreateInstance(faithType, BindingFlags.Instance | BindingFlags.NonPublic,
            null, new object[] { 10d, 0d }, null);
        Type attackType = assembly.GetType("TheRadiance.SwordAttackState", true);
        object attack = Activator.CreateInstance(attackType, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
            null, Array.Empty<object>(), null);
        return (owner, faith, attack);
    }

    private static bool Fire(Player owner, Creature target, object attack, object faith, bool held, bool canAct, List<Shot> shots)
    {
        var type = typeof(Plugin).Assembly.GetType("TheRadiance.FlyingSword", true);
        MethodInfo method = null;
        foreach (MethodInfo candidate in type.GetMethods(Private))
        {
            ParameterInfo[] parameters = candidate.GetParameters();
            if (candidate.Name == "TryFireVolley" && parameters.Length == 10 &&
                parameters[1].ParameterType == typeof(Creature) &&
                parameters[9].ParameterType == typeof(Action<Creature, float, float, float>))
            {
                method = candidate;
                break;
            }
        }
        if (method == null) throw new Exception("FlyingSword.TryFireVolley production boundary is missing");
        var launch = new Action<Creature, float, float, float>((shotTarget, damage, speed, offset) => shots.Add(new Shot {
            Target = shotTarget, Damage = damage, Speed = speed, Offset = offset
        }));
        return (bool)method.Invoke(null, new object[] { owner, target, held, canAct, attack, faith, 2d, 10f, 0.4d, launch });
    }

    private static object Property(object value, string name) => value.GetType().GetProperty(name,
        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).GetValue(value);
    private static double Number(object value) => Convert.ToDouble(value);
    private static void Equal(int expected, int actual) { if (expected != actual) throw new Exception($"expected {expected}, got {actual}"); }
    private static void Equal(bool expected, bool actual) { if (expected != actual) throw new Exception($"expected {expected}, got {actual}"); }
    private static void Near(double expected, double actual) { if (Math.Abs(expected - actual) > 0.0001) throw new Exception($"expected {expected}, got {actual}"); }
    private static void Same(object expected, object actual) { if (!ReferenceEquals(expected, actual)) throw new Exception("volley retargeted a projectile"); }
    private static void True(bool value) { if (!value) throw new Exception("expected true"); }
}
