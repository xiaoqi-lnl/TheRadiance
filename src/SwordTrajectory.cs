using System;
using UnityEngine;

namespace TheRadiance;

internal sealed class SwordTrajectory
{
    private const float FanDecayPerUpdate = 0.015f;
    private float remainingFanOffset;

    internal SwordTrajectory(float initialFanOffset) => remainingFanOffset = initialFanOffset;

    internal Vector2 Steer(Vector2 velocity, Vector2 aim, float speed)
    {
        if (aim.sqrMagnitude <= 0.01f) return velocity;
        double desired = Math.Atan2(aim.y, aim.x) + remainingFanOffset;
        double angle = SwordMath.TurnTowards(Math.Atan2(velocity.y, velocity.x), desired,
            25d * Math.PI / 180d);
        remainingFanOffset = MoveTowards(remainingFanOffset, 0f, FanDecayPerUpdate);
        return new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)) * speed;
    }

    private static float MoveTowards(float current, float target, float maxDelta)
    {
        if (Math.Abs(target - current) <= maxDelta) return target;
        return current + Math.Sign(target - current) * maxDelta;
    }
}
