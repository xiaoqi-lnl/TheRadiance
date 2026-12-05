using System;
namespace TheRadiance;

internal enum SwordFeedback { None, Cooldown, NoTarget, LowFaith, Fired }

internal sealed class SwordAttackState
{
    internal const float DefaultDamage = 10f;
    private double cooldownRemaining;
    internal bool Ready => cooldownRemaining <= 1e-8;
    internal SwordFeedback Feedback { get; private set; }

    internal void Advance(double seconds, bool active)
    {
        if (active) cooldownRemaining = Math.Max(0, cooldownRemaining - seconds);
    }

    internal void ClearFeedback() => Feedback = SwordFeedback.None;

    internal bool TryFire(bool held, bool canAct, bool hasTarget, FaithState faith, double cost, double cooldownSeconds)
    {
        Feedback = SwordFeedback.None;
        if (!held || !canAct) return false;
        if (!Ready) { Feedback = SwordFeedback.Cooldown; return false; }
        if (!hasTarget) { Feedback = SwordFeedback.NoTarget; return false; }
        if (!faith.TrySpend(cost)) { Feedback = SwordFeedback.LowFaith; return false; }
        cooldownRemaining = cooldownSeconds;
        Feedback = SwordFeedback.Fired;
        return true;
    }
}
