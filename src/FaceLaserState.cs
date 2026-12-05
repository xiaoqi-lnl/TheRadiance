using System;

namespace TheRadiance;

internal enum FaceLaserPhase { Ready, Telegraph, Flash, Cooldown }
internal enum FaceLaserAction { None, Started, Fire }

// Per-player Laser lifecycle state. SkillInputState owns all physical input arbitration.
internal sealed class FaceLaserState
{
    private double remaining,elapsed;
    private double cooldownRemaining;
    internal FaceLaserPhase Phase { get; private set; }
    internal int DirectionX { get; private set; }
    internal int DirectionY { get; private set; }
    internal bool IsActive => Phase == FaceLaserPhase.Telegraph || Phase == FaceLaserPhase.Flash;
    internal bool IsTelegraphing => Phase == FaceLaserPhase.Telegraph;

    // The shared SkillInputState owns all physical-key edges and I/L priority.
    // This transition accepts its single Laser intent; this class only owns the
    // laser telegraph/flash/cooldown timeline after that decision.
    internal FaceLaserAction TryStart(bool simulationActive, bool canStart, int x, int y, double telegraph)
    {
        if (Phase != FaceLaserPhase.Ready || !simulationActive || !canStart || (x == 0 && y == 0))
            return FaceLaserAction.None;
        DirectionX = Math.Sign(x);
        DirectionY = Math.Sign(y);
        Phase = FaceLaserPhase.Telegraph;
        elapsed = 0;
        remaining = Math.Max(0, telegraph);
        return FaceLaserAction.Started;
    }

    internal FaceLaserAction Advance(double dt, bool simulationActive, bool canContinue,
        FaithState faith, double cost, double telegraph, double cooldown, double flash)
    {
        // Pauses freeze time, but loss of cast eligibility (including a moving
        // shelter door) cancels a warning immediately even when simulation is frozen.
        if (Phase == FaceLaserPhase.Telegraph && !canContinue) { Cancel(); return FaceLaserAction.None; }
        if (!simulationActive) return FaceLaserAction.None;
        if (Phase == FaceLaserPhase.Telegraph)
        {
            double step=Math.Max(0,dt);
            remaining=Math.Max(0,telegraph-elapsed)-step;
            elapsed+=step;
            if (remaining > 0) return FaceLaserAction.None;
            if (!faith.TrySpend(cost)) { Phase = FaceLaserPhase.Ready; remaining = 0; return FaceLaserAction.None; }
            Phase = FaceLaserPhase.Flash;
            elapsed=0;
            remaining = Math.Max(0, flash);
            cooldownRemaining = Math.Max(0, cooldown);
            return FaceLaserAction.Fire;
        }
        if (Phase == FaceLaserPhase.Flash)
        {
            if (!canContinue)
            {
                Phase = cooldownRemaining > 0 ? FaceLaserPhase.Cooldown : FaceLaserPhase.Ready;
                remaining = Math.Max(0, cooldownRemaining);
                return FaceLaserAction.None;
            }
            remaining -= Math.Max(0, dt);
            cooldownRemaining -= Math.Max(0, dt);
            if (remaining <= 0)
            {
                Phase = cooldownRemaining > 0 ? FaceLaserPhase.Cooldown : FaceLaserPhase.Ready;
                remaining = Math.Max(0, cooldownRemaining);
            }
            return FaceLaserAction.None;
        }
        if (Phase == FaceLaserPhase.Cooldown)
        {
            remaining -= Math.Max(0, dt);
            cooldownRemaining = remaining;
            if (remaining <= 0) { Phase = FaceLaserPhase.Ready; remaining = cooldownRemaining = 0; }
        }
        return FaceLaserAction.None;
    }

    internal void Cancel()
    {
        Phase = FaceLaserPhase.Ready;
        remaining = elapsed = 0;
        DirectionX = DirectionY = 0;
    }

    internal void CancelCast()
    {
        if (Phase == FaceLaserPhase.Telegraph) { Phase = FaceLaserPhase.Ready; remaining = elapsed = 0; DirectionX = DirectionY = 0; return; }
        if (Phase == FaceLaserPhase.Flash)
        {
            Phase = cooldownRemaining > 0 ? FaceLaserPhase.Cooldown : FaceLaserPhase.Ready;
            remaining = Math.Max(0,cooldownRemaining);
            elapsed=0;
            DirectionX = DirectionY = 0;
        }
    }

}

internal static class FaceLaserMath
{
    internal static bool HitsRay(float originX, float originY, float directionX, float directionY,
        float endX, float endY, float pointX, float pointY, float radius, float roomWidth, float roomHeight)
    {
        if (pointX < 0 || pointY < 0 || pointX > roomWidth || pointY > roomHeight) return false;
        return HitsRay(originX, originY, directionX, directionY, endX, endY, pointX, pointY, radius);
    }

    internal static bool HitsRay(float originX, float originY, float directionX, float directionY,
        float endX, float endY, float pointX, float pointY, float radius)
    {
        float dx = pointX-originX, dy = pointY-originY;
        float along = dx*directionX + dy*directionY;
        if (along < 0 || along > endX*directionX + endY*directionY) return false;
        float cross = dx*directionY - dy*directionX;
        return cross*cross <= radius*radius;
    }
}
