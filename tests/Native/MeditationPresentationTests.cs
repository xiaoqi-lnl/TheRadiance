using System;
using System.Reflection;
using UnityEngine;

internal static class MeditationPresentationTests
{
    private const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    private static Type Find(string name) => typeof(TheRadiance.Plugin).Assembly.GetType("TheRadiance." + name, true);
    private static object New(string name) => Activator.CreateInstance(Find(name), true);
    private static object Call(object target, string name, params object[] args) => target.GetType().GetMethod(name, All).Invoke(target, args);
    private static object Get(object target, string name) => target.GetType().GetProperty(name, All).GetValue(target);
    private static void Equal(object expected, object actual)
    { if (!Equals(expected, actual)) throw new Exception($"expected {expected}, got {actual}"); }
    private static void Near(float expected, float actual)
    { if (Math.Abs(expected - actual) > .00001f) throw new Exception($"expected {expected}, got {actual}"); }
    private static bool Edge(object state, bool paused, bool meditating, int tier) => (bool)Call(state, "Observe", paused, meditating, tier);
    private static float Alpha(object view) => (float)Get(view, "Alpha");
    private static void Step(object view, object room, bool related, bool wanted, bool paused, int ticks = 1)
    { for (int i = 0; i < ticks; i++) Call(view, "Step", room, related, wanted, paused); }

    internal static void Run()
    {
        object a = New("MeditationEdge"), b = New("MeditationEdge");
        Equal(true, Edge(a, false, true, 10));
        Equal(false, Edge(a, false, true, 10));
        Equal(false, Edge(a, true, false, 10)); // FaithState transient clear
        Equal(true, Get(a, "WantsPresentation"));
        Equal(false, Edge(a, false, true, 10));
        Equal(false, Edge(a, false, false, 10));
        Equal(true, Edge(a, false, true, 10));
        Equal(false, Edge(b, false, true, 9));
        Equal(true, Get(b, "BeganMeditating")); // valid entry does not depend on tier-10 presentation.
        Equal(false, Edge(b, false, true, 10)); // upgrade while meditating
        Equal(false, Get(b, "BeganMeditating"));
        Equal(true, Get(b, "WantsPresentation"));
        Equal(false, Edge(b, false, true, 9));
        Equal(false, Get(b, "WantsPresentation"));
        Equal(false, Edge(b, false, false, 9));
        Equal(true, Edge(b, false, true, 10)); // independent player
        Equal(true, Edge(New("MeditationEdge"), false, true, 10)); // new session state

        // Same production occupancy object, with controllable native completion.
        object audio = New("MeditationAudioOccupancy"), playerA = new(), playerB = new();
        bool busyA = true, busyB = true;
        int startsA = 0, startsB = 0, stopped = 0;
        Func<Tuple<Func<bool>, Action>> startA = () => {
            startsA++; return Tuple.Create<Func<bool>, Action>(() => busyA, () => { busyA = false; stopped++; });
        };
        Func<Tuple<Func<bool>, Action>> startB = () => {
            startsB++; return Tuple.Create<Func<bool>, Action>(() => busyB, () => { busyB = false; stopped++; });
        };
        Equal(true, Call(audio, "TryStart", playerA, startA));
        Equal(false, Call(audio, "TryStart", playerA, startA));
        Equal(true, Call(audio, "TryStart", playerB, startB));
        Equal(1, startsA); Equal(1, startsB);
        Call(audio, "Sweep"); // paused native playback is still busy
        Equal(false, Call(audio, "TryStart", playerA, startA));
        busyA = false;
        Call(audio, "Sweep"); // actual completion, even without simulation time
        Equal(1, startsA);
        Equal(false, Call(audio, "TryStart", playerB, startB));
        Func<Tuple<Func<bool>, Action>> missing = () => null;
        Equal(false, Call(audio, "TryStart", playerA, missing));
        busyA = true;
        Equal(true, Call(audio, "TryStart", playerA, startA));
        Equal(2, startsA);
        Call(audio, "Clear");
        Equal(2, stopped);
        busyA = true;
        Equal(true, Call(audio, "TryStart", playerA, startA));

        object room = new(), otherRoom = new(), view1 = New("MeditationViewport"), view2 = New("MeditationViewport");
        bool wanted = (bool)Get(a, "WantsPresentation") || (bool)Get(b, "WantsPresentation");
        Step(view1, room, true, wanted, false, 12);
        Near(.09f, Alpha(view1)); // two players: one fade, not two
        Near(0f, Alpha(view2));
        Step(view1, room, true, false, true, 80);
        Near(.09f, Alpha(view1));
        Step(view1, room, true, wanted, false, 12);
        Near(.18f, Alpha(view1));
        Step(view2, room, true, wanted, false, 24);
        Near(.18f, Alpha(view2));
        Step(view1, room, true, false, false, 16);
        Near(.09f, Alpha(view1));
        Near(.18f, Alpha(view2));
        Step(view1, room, true, true, false);
        if (Alpha(view1) <= .09f || Alpha(view1) >= .18f) throw new Exception("reversal jumped");
        Step(view1, room, true, false, false, 32);
        Near(0f, Alpha(view1));
        Step(view2, otherRoom, true, false, true);
        Near(0f, Alpha(view2)); // room switch even during pause
        Step(view1, room, true, true, false, 24);
        Step(view1, room, false, false, true);
        Near(0f, Alpha(view1)); // unrelated room
        Equal(null, Get(view1, "Room"));

        var visible = Find("MeditationViewport").GetMethod("Visible", All);
        bool Check(bool same, bool alive, bool active, float x) =>
            (bool)visible.Invoke(null, new object[] { same, alive, active, x, 20f, 100f, 100f });
        Equal(true, Check(true, true, true, 50f));
        Equal(false, Check(false, true, true, 50f));
        Equal(false, Check(true, false, true, 50f));
        Equal(false, Check(true, true, false, 50f));
        Equal(false, Check(true, true, true, 101f));
        Equal(24, Find("MeditationViewport").GetField("FeatherLimit", All).GetRawConstantValue());

        Type fury = Find("FuryFlowGeometry");
        Equal(21, fury.GetField("FragmentCount", All).GetRawConstantValue());
        Equal(63, fury.GetField("LongPathCount", All).GetRawConstantValue());
        Equal(32, fury.GetField("EdgeStripeCount", All).GetRawConstantValue());
        Equal(10, fury.GetField("TopBottomStripeCount", All).GetRawConstantValue());
        Equal(6, fury.GetField("SideStripeCount", All).GetRawConstantValue());
        Equal(95, fury.GetField("PathCount", All).GetRawConstantValue());
        var triangles = (Array)fury.GetMethod("CreateTriangles", All).Invoke(null, null);
        Equal(11400, triangles.Length);
        var covered = fury.GetMethod("IsCovered", All);
        bool Coverage(float x, float y) => (bool)covered.Invoke(null, new object[] { 1600f, 900f, x, y });
        Equal(false, Coverage(.5f, .5f)); // Fury leaves a broad transparent center.
        bool reachesPerimeter = false;
        for (int i = 0; i <= 20; i++)
        {
            float t = i / 20f;
            reachesPerimeter |= Coverage(0f, t) || Coverage(1f, t) || Coverage(t, 0f) || Coverage(t, 1f);
        }
        Equal(true, reachesPerimeter); // Flow bands begin beyond at least one screen edge.
        int vertexCount = (int)fury.GetField("VerticesPerPath", All).GetRawConstantValue();
        Array vertices = Array.CreateInstance(typeof(Vector2), vertexCount);
        Array colors = Array.CreateInstance(typeof(Color), vertexCount);
        var buildPath = Array.Find(fury.GetMethods(All), method => method.Name == "BuildPath" && method.GetParameters().Length == 6);
        buildPath.Invoke(null, new object[] { 0, 1600f, 900f, 1f, vertices, colors });
        float peak = 0f;
        foreach (Color vertexColor in colors) peak = Math.Max(peak, vertexColor.a);
        if (peak < .14f || peak > .18f) throw new Exception($"Fury filter alpha outside intended range: {peak}");
        fury.GetMethod("ScaleVertexAlpha", All).Invoke(null, new object[] { colors, .5f });
        float fadedPeak = 0f;
        bool keepsSoftProfile = false;
        foreach (Color vertexColor in colors)
        {
            fadedPeak = Math.Max(fadedPeak, vertexColor.a);
            keepsSoftProfile |= vertexColor.a > 0f && vertexColor.a < .09f;
        }
        Near(.09f, fadedPeak);
        Equal(true, keepsSoftProfile); // Fade scales vertex opacity without flattening its soft edge.

        buildPath.Invoke(null, new object[] { 0, 1600f, 900f, 3.5f, vertices, colors });
        Near(621.1411f, ((Vector2)vertices.GetValue(83)).x);
        Near(465.77728f, ((Vector2)vertices.GetValue(83)).y); // Existing long flow remains unchanged.

        bool EdgePathsStayWithinBands(float width, float height, float time)
        {
            int first = (int)fury.GetField("LongPathCount", All).GetRawConstantValue();
            int total = (int)fury.GetField("PathCount", All).GetRawConstantValue();
            for (int path = first; path < total; path++)
            {
                buildPath.Invoke(null, new object[] { path, width, height, time, vertices, colors });
                int stripe = path - first;
                bool top = stripe < 10;
                bool bottom = stripe >= 10 && stripe < 20;
                bool left = stripe >= 20 && stripe < 26;
                float minNormal = float.MaxValue, maxNormal = float.MinValue;
                foreach (Vector2 point in vertices)
                {
                    float normal = top ? height - point.y : bottom ? point.y : left ? point.x : width - point.x;
                    minNormal = Math.Min(minNormal, normal);
                    maxNormal = Math.Max(maxNormal, normal);
                    if (top)
                    {
                        if (point.y < height * .9f || point.y > height || point.x < 0f || point.x > width)
                            throw new Exception($"top stripe {stripe} escaped its edge band at {width}x{height}, time {time}: {point}");
                    }
                    else if (bottom)
                    {
                        if (point.y < 0f || point.y > height * .1f || point.x < 0f || point.x > width)
                            throw new Exception($"bottom stripe {stripe} escaped its edge band at {width}x{height}, time {time}: {point}");
                    }
                    else if (point.x < 0f || point.x > width || point.y < 0f || point.y > height)
                        throw new Exception($"edge stripe {stripe} escaped screen at {width}x{height}, time {time}: {point}");
                    if (left && point.x > width * .1f)
                        throw new Exception($"left stripe {stripe} crossed its inner band edge at {width}x{height}, time {time}: {point}");
                    if (!left && !top && !bottom && point.x < width * .9f)
                        throw new Exception($"right stripe {stripe} crossed its inner band edge at {width}x{height}, time {time}: {point}");
                }
                float extent = top || bottom ? height : width;
                if (minNormal < 0f || maxNormal > extent * .1f || maxNormal - minNormal < extent * .03f)
                    throw new Exception($"edge stripe {stripe} span {maxNormal - minNormal} outside 3%-10% at {width}x{height}, time {time}");
            }
            return true;
        }

        Equal(true, EdgePathsStayWithinBands(1600f, 900f, 0f));
        Equal(true, EdgePathsStayWithinBands(1600f, 900f, 3.5f));
        Equal(true, EdgePathsStayWithinBands(1200f, 900f, 1.25f));
        Equal(true, EdgePathsStayWithinBands(1200f, 900f, 4.75f));

        Type plume = Find("MeditationFeatherDynamics");
        Equal(24, plume.GetField("TotalLimit", All).GetRawConstantValue());
        Equal(12, plume.GetField("PerLayerLimit", All).GetRawConstantValue());
        var pixels = plume.GetMethod("PixelsPerWorldUnit", All);
        Near(900f / 17.4213276f, (float)pixels.Invoke(null, new object[] { 900f }));
        Near(1600f * 22.054508f / 30.97125f,
            (float)plume.GetMethod("EmitterWidthPixels", All).Invoke(null, new object[] { 1600f, false }));
        Near(1600f * 11.99603f / 30.97125f,
            (float)plume.GetMethod("EmitterWidthPixels", All).Invoke(null, new object[] { 1600f, true }));
        var opacity = plume.GetMethod("LifeOpacity", All);
        Near(0f, (float)opacity.Invoke(null, new object[] { 0f, 5f }));
        Near(1f, (float)opacity.Invoke(null, new object[] { 2.5f, 5f }));
        Near(0f, (float)opacity.Invoke(null, new object[] { 5f, 5f }));
        object feather = plume.GetMethod("CreateState", All).Invoke(null,
            new object[] { new System.Random(7), 1600f, 900f, 81f, false, true });
        float y = (float)feather.GetType().GetField("Y", All).GetValue(feather);
        float x = (float)feather.GetType().GetField("X", All).GetValue(feather);
        Equal(true, x >= 0f && x <= 1600f && y >= 0f && y <= 900f);
        float scale = (float)feather.GetType().GetField("Scale", All).GetValue(feather);
        Equal(true, scale * 81f >= .5f * (900f / 17.4213276f) && scale * 81f <= .8f * (900f / 17.4213276f));
        Equal(true, (float)feather.GetType().GetField("VelocityY", All).GetValue(feather) < 0f); // Rotated original emitter descends.
        feather.GetType().GetMethod("Step", All).Invoke(feather, new object[] { .1f, 900f / 17.4213276f, 1600f });
        Equal(true, (float)feather.GetType().GetField("Y", All).GetValue(feather) < y);
    }
}
