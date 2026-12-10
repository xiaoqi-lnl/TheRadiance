using RWCustom;
using UnityEngine;

namespace TheRadiance;

internal sealed class MeditationArmPose
{
    private const int PeriodTicks = 120;
    private int phase;

    internal float HalfSpan => 18f + 1.5f * Mathf.Sin(phase * (2f * Mathf.PI / PeriodTicks));

    internal void Step(bool meditating, bool frozen)
    {
        if (frozen) return;
        if (!meditating) phase = 0;
        else phase = (phase + 1) % PeriodTicks;
    }

    internal void Draw(Player player, PlayerGraphics graphics, float timeStacker, System.Action draw)
    {
        SlugcatHand[] hands = graphics?.hands;
        if (hands == null || hands.Length < 2)
        {
            draw();
            return;
        }

        Vector2[,] positions = graphics.drawPositions;
        Vector2 body, hips;
        if (positions != null && positions.GetLength(0) > 1 && positions.GetLength(1) > 1)
        {
            body = Vector2.Lerp(positions[0, 1], positions[0, 0], timeStacker);
            hips = Vector2.Lerp(positions[1, 1], positions[1, 0], timeStacker);
        }
        else if (player?.bodyChunks != null && player.bodyChunks.Length > 1)
        {
            body = Vector2.Lerp(player.bodyChunks[0].lastPos, player.bodyChunks[0].pos, timeStacker);
            hips = Vector2.Lerp(player.bodyChunks[1].lastPos, player.bodyChunks[1].pos, timeStacker);
        }
        else
        {
            draw();
            return;
        }

        float angle = Custom.AimFromOneVectorToAnother(hips, body);
        float shoulderHalfWidth = 4.5f * Mathf.Abs(Mathf.Cos(angle / 360f * 2f * Mathf.PI));
        Vector2 leftShoulder = body + Custom.RotateAroundOrigo(new Vector2(-shoulderHalfWidth, -3.5f), angle);
        Vector2 rightShoulder = body + Custom.RotateAroundOrigo(new Vector2(shoulderHalfWidth, -3.5f), angle);
        var left = new HandPose(hands[0]);
        var right = new HandPose(hands[1]);
        SetPose(hands[0], leftShoulder + Vector2.left * HalfSpan);
        SetPose(hands[1], rightShoulder + Vector2.right * HalfSpan);
        try { draw(); }
        finally
        {
            left.Restore();
            right.Restore();
        }
    }

    private static void SetPose(SlugcatHand hand, Vector2 position)
    {
        hand.mode = Limb.Mode.HuntAbsolutePosition;
        hand.reachedSnapPosition = false;
        hand.retractCounter = 0;
        hand.pos = position;
        hand.lastPos = position;
    }

    private sealed class HandPose
    {
        private readonly SlugcatHand hand;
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
