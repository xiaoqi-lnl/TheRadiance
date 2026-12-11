using System.Reflection;
using UnityEngine;

namespace TheRadiance;

internal static class SwimSpeedSystem
{
    internal const float SpeedMultiplier = 1.8f;
    private static readonly FieldInfo DynamicRunSpeed = typeof(Player).GetField(
        "dynamicRunSpeed", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo WaterJumpDelay = typeof(Player).GetField(
        "waterJumpDelay", BindingFlags.Instance | BindingFlags.NonPublic);

    internal static bool WaterJumpReady(Player player)
        => WaterJumpDelay?.GetValue(player) is int delay && delay == 0;

    internal static bool ShouldScaleSurfaceStroke(bool currentJump, bool previousJump)
        => !currentJump || previousJump;

    // Match the native DeepSwim branch: the cell cap is applied only while steering.
    internal static bool UsesEnergyCellSpeedCap(Player player)
        => ModManager.MSC && player.grasps[0]?.grabbed is MoreSlugcats.EnergyCell cell
            && cell.usingTime > 0f && cell.Submersion != 0f
            && (player.input[0].ZeroGGamePadIntVec.x != 0 || player.input[0].ZeroGGamePadIntVec.y != 0);

    internal static void ScaleDeepStroke(Vector2 firstBefore, Vector2 secondBefore,
        BodyChunk first, BodyChunk second, float factor, bool energyCellCap = false)
    {
        // Once vanilla has clamped the main chunk, its delta contains braking,
        // not just propulsion. Preserve that capped result instead of multiplying
        // the clamp's deceleration. Uncapped strokes still gain 1.8x, up to the
        // same native 75-unit cap. The rear chunk has no such native speed cap.
        if (!energyCellCap || first.vel.magnitude < 74.999f)
        {
            first.vel = ScaleVelocityDelta(firstBefore, first.vel, factor);
            if (energyCellCap) first.vel = Vector2.ClampMagnitude(first.vel, 75f);
        }
        second.vel = ScaleVelocityDelta(secondBefore, second.vel, factor);
    }

    internal static Vector2 ScaleVelocityDelta(Vector2 before, Vector2 after, float factor)
        => before + (after - before) * factor;

    internal static void ScaleSurfaceStroke(Vector2 firstBefore, Vector2 secondBefore,
        BodyChunk first, BodyChunk second, float factor)
    {
        first.vel = ScaleHorizontalVelocityDelta(firstBefore, first.vel, factor);
        second.vel = ScaleHorizontalVelocityDelta(secondBefore, second.vel, factor);
    }

    internal static Vector2 ScaleHorizontalVelocityDelta(Vector2 before, Vector2 after, float factor)
        => new Vector2(before.x + (after.x - before.x) * factor, after.y);

    internal static bool ScaleSurfaceRunSpeed(Player player, float factor)
    {
        if (player == null || factor <= 0f || DynamicRunSpeed?.GetValue(player) is not float[] speeds
            || speeds.Length == 0)
            return false;
        speeds[0] *= factor;
        return true;
    }
}
