using System;

namespace TheRadiance;

internal enum TeleportInput { None, Preview, Cast }

internal sealed class TeleportState
{
    private bool previousDown, aiming;
    private double cooldownRemaining;
    internal bool Ready => cooldownRemaining <= 1e-8;
    internal bool Aiming => aiming;
    internal bool PressedThisStep { get; private set; }

    internal TeleportInput Step(bool eligible, bool controlsActive, bool down, bool direction, bool sameRoom)
    {
        PressedThisStep = false;
        if (!controlsActive)
        {
            aiming = false;
            previousDown = true; // Require a real release before another physical press.
            return TeleportInput.None;
        }
        bool pressed = down && !previousDown;
        PressedThisStep = pressed;
        bool released = !down && previousDown;
        previousDown = down;
        if (!eligible || !sameRoom || !direction)
        {
            aiming = false;
            return TeleportInput.None;
        }
        if (pressed) aiming = true;
        if (!aiming) return TeleportInput.None;
        if (released) { aiming = false; return TeleportInput.Cast; }
        return down ? TeleportInput.Preview : TeleportInput.None;
    }

    internal void Cancel() { aiming = false; previousDown = true; }

    internal void Advance(double seconds, bool active)
    {
        if (active) cooldownRemaining = Math.Max(0d, cooldownRemaining - seconds);
    }
    internal void Commit(double seconds) => cooldownRemaining = seconds;
}
