namespace TheRadiance;

internal sealed class FlightState
{
    internal bool IsFlying { get; private set; }
    internal bool SuppressToggleUntilJumpRelease { get; private set; }

    internal bool UpdateToggle(bool jumpPressed, bool jumpReleased, bool airborne, bool canToggle, bool allowToggleThisFrame)
    {
        bool changed = false;
        // A processed false Jump can be synthetic (stun, sleep or map input masking).
        if (jumpReleased) SuppressToggleUntilJumpRelease = false;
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

    internal void ObserveJumpRelease(bool released){if(released)SuppressToggleUntilJumpRelease=false;}
    internal void SuppressUntilJumpRelease() => SuppressToggleUntilJumpRelease = true;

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
