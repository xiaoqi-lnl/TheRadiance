using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;
internal static partial class Program
{
    private static void FaithHudEnvironmentSamplingNative()
    {
        var f = new Fixture();
        object system = DarkSystem(f, out ConfigFile config, .25, 0);
        Type type = system.GetType();
        var sample = type.GetMethod("TrySampleEnvironment", Hidden);
        object[] args = { f.Owner, 0d };

        config.Bind("DarknessWeakness", "Enabled", true).Value = false;
        config.Bind("DarknessWeakness", "TestDarkness", -1d).Value = .7;
        True((bool)sample.Invoke(system, args));
        Near(.7, (double)args[1]); // Diagnostic remains available with gameplay weakness disabled.

        Set(f.Room.abstractRoom, "name", "D1_GRADIENT");
        f.Room.lightSources = new List<LightSource>();
        config.Bind("DarknessWeakness", "GradientRoom", "").Value = "D1_GRADIENT";
        config.Bind("DarknessWeakness", "GradientBottomY", 0d).Value = 0;
        config.Bind("DarknessWeakness", "GradientTopY", 200d).Value = 200;
        config.Bind("DarknessWeakness", "GradientBottomDarkness", 1d).Value = 1;
        config.Bind("DarknessWeakness", "GradientTopDarkness", .2d).Value = .2;
        config.Bind("DarknessWeakness", "TestDarkness", -1d).Value = -1;
        args[1] = 0d;
        True((bool)sample.Invoke(system, args));
        Near(.6, (double)args[1]);

        var own = new LightSource(f.Owner.mainBodyChunk.pos, false, Color.white, f.Owner);
        Set(own, "rad", 200f); Set(own, "alpha", 1f); Set(own, "colorAlpha", 1f);
        f.Room.lightSources = new List<LightSource> { own };
        args[1] = 0d;
        True((bool)sample.Invoke(system, args));
        Near(.6, (double)args[1]); // Radiance's own light does not change ambient darkness.

        var external = new LightSource(f.Owner.mainBodyChunk.pos, false, Color.white, f.Owner);
        Set(external, "tiedToObject", null);
        Set(external, "rad", 200f); Set(external, "alpha", 1f); Set(external, "colorAlpha", 1f);
        f.Room.lightSources.Add(external);
        args[1] = 0d;
        True((bool)sample.Invoke(system, args));
        True((double)args[1] < .6, "real external light did not reduce sampled darkness");

        config.Bind("DarknessWeakness", "GradientRoom", "").Value = "NOT_THIS_ROOM";
        Set(f.Room.game, "cameras", new RoomCamera[0]);
        f.Room.lightSources.Clear();
        args[1] = 99d;
        True(!(bool)sample.Invoke(system, args));
        Near(0, (double)args[1]); // Missing camera is explicitly unavailable, not stale darkness.
    }
}
