using System;
using System.Reflection;
using System.Runtime.Serialization;
using UnityEngine;

internal static class MeditationArmPoseTests
{
    private const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    internal static void Run()
    {
        Type poseType = typeof(TheRadiance.Plugin).Assembly.GetType("TheRadiance.MeditationArmPose", true);
        object pose = Activator.CreateInstance(poseType, All, null, null, null);
        var player = (Player)FormatterServices.GetUninitializedObject(typeof(Player));
        var graphics = (PlayerGraphics)FormatterServices.GetUninitializedObject(typeof(PlayerGraphics));
        Set(graphics, "drawPositions", new[,] {
            { new Vector2(100f, 100f), new Vector2(90f, 90f) },
            { new Vector2(100f, 90f), new Vector2(90f, 80f) }
        });
        var hands = new[] { Hand(91f, 87f, 90f, 87f, 4), Hand(109f, 87f, 110f, 87f, 5) };
        Set(graphics, "hands", hands);
        MethodInfo draw = poseType.GetMethod("Draw", All);
        MethodInfo step = poseType.GetMethod("Step", All);
        for (int i = 0; i < 4; i++) step.Invoke(pose, new object[] { true, false });
        Invoke(draw, pose, player, graphics, 1f, () =>
        {
            True(hands[0].pos.x < 91f && hands[0].pos.x > 77.5f, "arm opening skipped its native-to-pose midpoint");
            True(hands[1].pos.x > 109f && hands[1].pos.x < 122.5f, "right arm opening skipped its midpoint");
        });
        Restore(hands);
        for (int i = 0; i < 116; i++) step.Invoke(pose, new object[] { true, false });
        Action observe = () =>
        {
            Near(67.5f, hands[0].pos.x); Near(86.5f, hands[0].pos.y);
            Near(112.5f, hands[1].pos.x); Near(86.5f, hands[1].pos.y);
            Equal(Limb.Mode.HuntAbsolutePosition, hands[0].mode);
            Equal(Limb.Mode.HuntAbsolutePosition, hands[1].mode);
            Equal(0, hands[0].retractCounter); Equal(0, hands[1].retractCounter);
            Equal(false, hands[0].reachedSnapPosition); Equal(false, hands[1].reachedSnapPosition);
        };

        Invoke(draw, pose, player, graphics, 0f, observe);
        Restore(hands);
        for (int i = 0; i < 4; i++) step.Invoke(pose, new object[] { false, false });
        Invoke(draw, pose, player, graphics, 1f, () =>
        {
            True(hands[0].pos.x < 91f && hands[0].pos.x > 77.5f, "arm closing skipped its native-to-pose midpoint");
            True(hands[1].pos.x > 109f && hands[1].pos.x < 122.5f, "right arm closing skipped its midpoint");
        });
        Restore(hands);
        for (int i = 0; i < 120; i++) step.Invoke(pose, new object[] { true, false });
        CheckAnchor(draw, pose, player, graphics, 0.5f, 72.5f, 117.5f, 91.5f, hands);
        CheckAnchor(draw, pose, player, graphics, 1f, 77.5f, 122.5f, 96.5f, hands);
        CheckAnchor(draw, pose, player, graphics, 0.5f, 72.5f, 117.5f, 91.5f, hands); // second camera uses identical pose
        Set(graphics, "drawPositions", new[,] {
            { new Vector2(100f, 100f), new Vector2(90f, 90f) },
            { new Vector2(90f, 90f), new Vector2(80f, 80f) }
        });
        Invoke(draw, pose, player, graphics, 1f, () =>
        {
            Near(77.275f, hands[0].pos.x); Near(99.775f, hands[0].pos.y);
            Near(117.775f, hands[1].pos.x); Near(95.275f, hands[1].pos.y);
        });
        Restore(hands); // tilted torso matches the native rotated, cosine-scaled shoulders

        Action throwing = () => throw new InvalidOperationException("fixture");
        try { Invoke(draw, pose, player, graphics, 1f, throwing); throw new Exception("expected pose draw exception"); }
        catch (InvalidOperationException e) when (e.Message == "fixture") { }
        Restore(hands);

        PropertyInfo halfSpan = poseType.GetProperty("HalfSpan", All);
        Near(18f, (float)halfSpan.GetValue(pose));
        step.Invoke(pose, new object[] { true, false });
        if ((float)halfSpan.GetValue(pose) <= 18f) throw new Exception("arm pose did not open during simulation");
        float openSpan = (float)halfSpan.GetValue(pose);
        step.Invoke(pose, new object[] { false, true }); // pause freezes the current phase even when input is suspended
        Near(openSpan, (float)halfSpan.GetValue(pose));
        for (int i = 0; i < 8; i++) step.Invoke(pose, new object[] { false, false });
        Near(18f, (float)halfSpan.GetValue(pose));
        Invoke(draw, pose, player, graphics, 1f, () =>
        {
            Near(91f, hands[0].pos.x); Near(87f, hands[0].pos.y);
            Near(109f, hands[1].pos.x); Near(87f, hands[1].pos.y);
        });
        Restore(hands);
    }

    private static SlugcatHand Hand(float x, float y, float lastX, float lastY, int counter)
    {
        var hand = (SlugcatHand)FormatterServices.GetUninitializedObject(typeof(SlugcatHand));
        Set(hand, "pos", new Vector2(x, y)); Set(hand, "lastPos", new Vector2(lastX, lastY));
        Set(hand, "mode", Limb.Mode.Retracted); Set(hand, "retractCounter", counter); Set(hand, "reachedSnapPosition", true);
        return hand;
    }

    private static void CheckAnchor(MethodInfo draw, object pose, Player player, PlayerGraphics graphics, float stacker,
        float leftX, float rightX, float y, SlugcatHand[] hands)
    {
        Invoke(draw, pose, player, graphics, stacker, () =>
        {
            Near(leftX, hands[0].pos.x); Near(y, hands[0].pos.y);
            Near(rightX, hands[1].pos.x); Near(y, hands[1].pos.y);
        });
        Restore(hands);
    }

    private static void Invoke(MethodInfo draw, object pose, Player player, PlayerGraphics graphics, float stacker, Action callback)
    {
        try { draw.Invoke(pose, new object[] { player, graphics, stacker, callback }); }
        catch (TargetInvocationException e) { System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException).Throw(); }
    }

    private static void Restore(SlugcatHand[] hands)
    {
        Equal(new Vector2(91f, 87f), hands[0].pos); Equal(new Vector2(90f, 87f), hands[0].lastPos);
        Equal(new Vector2(109f, 87f), hands[1].pos); Equal(new Vector2(110f, 87f), hands[1].lastPos);
        Equal(Limb.Mode.Retracted, hands[0].mode); Equal(Limb.Mode.Retracted, hands[1].mode);
        Equal(4, hands[0].retractCounter); Equal(5, hands[1].retractCounter);
        Equal(true, hands[0].reachedSnapPosition); Equal(true, hands[1].reachedSnapPosition);
    }

    private static void Set(object instance, string name, object value)
    {
        for (Type type = instance.GetType(); type != null; type = type.BaseType)
        {
            FieldInfo field = type.GetField(name, All);
            if (field != null) { field.SetValue(instance, value); return; }
            PropertyInfo property = type.GetProperty(name, All);
            if (property?.GetSetMethod(true) != null) { property.SetValue(instance, value, null); return; }
        }
        throw new Exception("Could not initialize fixture member " + name);
    }

    private static void True(bool value, string message) { if (!value) throw new Exception(message); }
    private static void Near(float expected, float actual) { if (Math.Abs(expected - actual) > 0.001f) throw new Exception($"expected {expected}, got {actual}"); }
    private static void Equal(object expected, object actual) { if (!object.Equals(expected, actual)) throw new Exception($"expected {expected}, got {actual}"); }
    private static void Equal(int expected, int actual) { if (expected != actual) throw new Exception($"expected {expected}, got {actual}"); }
}
