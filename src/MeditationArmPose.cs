using RWCustom;
using UnityEngine;

namespace TheRadiance;

internal sealed class MeditationArmPose
{
    private const int PeriodTicks = 120;
    private const int TransitionTicks = 8;
    private int phase, openTicks, previousOpenTicks;

    internal float HalfSpan => 18f + 1.5f * Mathf.Sin(phase * (2f * Mathf.PI / PeriodTicks));

    internal void Step(bool meditating, bool frozen)
    {
        if (frozen) return;
        previousOpenTicks = openTicks;
        if (meditating)
        {
            if (openTicks < TransitionTicks) openTicks++;
            phase = (phase + 1) % PeriodTicks;
        }
        else if (openTicks > 0)
        {
            openTicks--;
            if (openTicks == 0) phase = 0;
        }
    }

    internal void Draw(Player player, PlayerGraphics graphics, float timeStacker, System.Action draw)
    {
        SlugcatHand[] hands = graphics?.hands;
        if (hands == null || hands.Length < 2)
        {
            draw();
            return;
        }

        float drawStacker = DrawStacker(player, timeStacker);
        Vector2[,] positions = graphics.drawPositions;
        Vector2 body, hips;
        if (positions != null && positions.GetLength(0) > 1 && positions.GetLength(1) > 1)
        {
            body = Vector2.Lerp(positions[0, 1], positions[0, 0], drawStacker);
            hips = Vector2.Lerp(positions[1, 1], positions[1, 0], drawStacker);
        }
        else if (player?.bodyChunks != null && player.bodyChunks.Length > 1)
        {
            body = Vector2.Lerp(player.bodyChunks[0].lastPos, player.bodyChunks[0].pos, drawStacker);
            hips = Vector2.Lerp(player.bodyChunks[1].lastPos, player.bodyChunks[1].pos, drawStacker);
        }
        else
        {
            draw();
            return;
        }

        float tickAmount = previousOpenTicks + (openTicks - previousOpenTicks) * drawStacker;
        float linearAmount = Mathf.Clamp01(tickAmount / TransitionTicks);
        float amount = linearAmount * linearAmount * (3f - 2f * linearAmount);
        if (amount <= 0f) { draw(); return; }

        float angle = Custom.AimFromOneVectorToAnother(hips, body);
        float shoulderHalfWidth = 4.5f * Mathf.Abs(Mathf.Cos(angle / 360f * 2f * Mathf.PI));
        Vector2 leftShoulder = body + Custom.RotateAroundOrigo(new Vector2(-shoulderHalfWidth, -3.5f), angle);
        Vector2 rightShoulder = body + Custom.RotateAroundOrigo(new Vector2(shoulderHalfWidth, -3.5f), angle);
        var left = new HandPose(hands[0]);
        var right = new HandPose(hands[1]);
        try
        {
            BlendPose(hands[0], left, leftShoulder + Vector2.left * HalfSpan, amount, drawStacker);
            BlendPose(hands[1], right, rightShoulder + Vector2.right * HalfSpan, amount, drawStacker);
            draw();
        }
        finally
        {
            left.Restore();
            right.Restore();
        }
    }

    private static float DrawStacker(Player player, float timeStacker)
    {
        Room room = player?.room;
        if (room?.game != null && SwordMath.IsSimulationPaused(
            room.game.pauseMenu != null, room.game.pauseUpdate, room.game.GamePaused)) return 1f;
        return Mathf.Clamp01(float.IsNaN(timeStacker) || float.IsInfinity(timeStacker) ? 1f : timeStacker);
    }

    private static void BlendPose(SlugcatHand hand, HandPose native, Vector2 position, float amount, float drawStacker)
    {
        hand.mode = Limb.Mode.HuntAbsolutePosition;
        hand.reachedSnapPosition = false;
        hand.retractCounter = 0;
        Vector2 nativeRenderPosition = Vector2.Lerp(native.LastPos, native.Pos, drawStacker);
        Vector2 renderedPosition = Vector2.Lerp(nativeRenderPosition, position, amount);
        hand.pos = renderedPosition;
        hand.lastPos = renderedPosition;
    }

    private sealed class HandPose
    {
        private readonly SlugcatHand hand;
        internal Vector2 Pos => pos;
        internal Vector2 LastPos => lastPos;
        private readonly Vector2 pos, lastPos;
        private readonly Limb.Mode mode;
        private readonly int retractCounter;
        private readonly bool reachedSnapPosition;

        internal HandPose(SlugcatHand hand)
        {
            this.hand = hand;
            pos = hand.pos;
            lastPos = hand.lastPos;
            mode = hand.mode;
            retractCounter = hand.retractCounter;
            reachedSnapPosition = hand.reachedSnapPosition;
        }

        internal void Restore()
        {
            hand.pos = pos;
            hand.lastPos = lastPos;
            hand.mode = mode;
            hand.retractCounter = retractCounter;
            hand.reachedSnapPosition = reachedSnapPosition;
        }
    }
}
