namespace TheRadiance;

internal sealed class FlightState
{
    internal bool IsFlying { get; private set; }
    internal bool SuppressToggleUntilJumpRelease { get; private set; }

    internal bool UpdateToggle(bool jumpPressed, bool jumpHeld, bool airborne, bool canToggle, bool allowToggleThisFrame)
    {
        bool changed = false;
        if (!jumpHeld) SuppressToggleUntilJumpRelease = false;
        if (!airborne)
        {
            if (IsFlying) { IsFlying = false; changed = true; }
            return changed;
        }
        if (canToggle && allowToggleThisFrame && jumpPressed && !SuppressToggleUntilJumpRelease)
        {
            IsFlying = !IsFlying;
            changed = true;
        }
        return changed;
    }

    internal bool CancelFromHit()
    {
        bool changed = IsFlying;
        IsFlying = false;
        SuppressToggleUntilJumpRelease = true;
        return changed;
    }

    internal bool Cancel()
    {
        bool changed = IsFlying;
        IsFlying = false;
        return changed;
    }
}
