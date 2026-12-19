using System;

namespace TheRadiance;

internal sealed class FaithState
{
    internal const int Maximum = 100;
    internal const double DefaultMeditationRecovery = 2.4;
    internal const int SleepThreshold = 60;
    private decimal remaining;
    private readonly decimal decayPerSecond;
    private bool deathRequested;

    internal FaithState(double initial, double decayPerSecond)
    {
        if (double.IsNaN(initial) || initial < 0 || initial > Maximum)
            throw new ArgumentOutOfRangeException(nameof(initial));
        if (double.IsNaN(decayPerSecond) || double.IsInfinity(decayPerSecond) || decayPerSecond < 0)
            throw new ArgumentOutOfRangeException(nameof(decayPerSecond));
        remaining = (decimal)initial;
        this.decayPerSecond = (decimal)decayPerSecond;
    }

    internal double Remaining => (double)remaining;
    internal decimal ExactRemaining => remaining;
    internal decimal BonusMaximum { get; private set; }
    internal decimal EffectiveMaximum => Maximum + BonusMaximum;
    internal bool IsMeditating { get; private set; }

    internal void SetBonusMaximum(decimal bonus)
    {
        BonusMaximum = bonus < 0m ? 0m : bonus;
        if (remaining > EffectiveMaximum) remaining = EffectiveMaximum;
    }

    internal void ApplyHibernationSettlement(decimal nextFaith, decimal nextBonusMaximum)
    {
        BonusMaximum = nextBonusMaximum < 0m ? 0m : nextBonusMaximum;
        decimal clamped = nextFaith < 0m ? 0m : nextFaith;
        if (clamped > EffectiveMaximum) clamped = EffectiveMaximum;
        remaining = clamped;
    }

    internal void FillToMaximum()
    {
        if (deathRequested || remaining <= 0m) return;
        remaining = EffectiveMaximum;
    }

    internal decimal DepositOverflow(decimal maxAmount)
    {
        if (maxAmount <= 0m || remaining <= Maximum) return 0m;
        decimal deposit = Math.Min(remaining - Maximum, maxAmount);
        remaining -= deposit;
        return deposit;
    }

    private FaithState(decimal initial, double decayPerSecond, bool exact)
    {
        if (initial < 0m || initial > Maximum)
            throw new ArgumentOutOfRangeException(nameof(initial));
        if (double.IsNaN(decayPerSecond) || double.IsInfinity(decayPerSecond) || decayPerSecond < 0)
            throw new ArgumentOutOfRangeException(nameof(decayPerSecond));
        remaining = initial;
        this.decayPerSecond = (decimal)decayPerSecond;
    }

    internal static FaithState FromExact(decimal initial, double decayPerSecond) =>
        new FaithState(initial, decayPerSecond, true);
    private int QuarterPips => (int)(Math.Min(Maximum, remaining) * 40m / Maximum);
    internal int WholeFood => QuarterPips / 4;
    internal int QuarterFood => QuarterPips % 4;
    internal bool CanHibernate => remaining >= SleepThreshold;
    internal static bool SleepWinAllowed(bool radianceStory, bool fromWarpPoint, bool canHibernate) => !radianceStory || fromWarpPoint || canHibernate;

    internal bool RefuseSleep(ref int sleepCounter, ref int forceSleepCounter, ref float curl, bool malnourished = false)
    {
        if (CanHibernate && !malnourished) return false;
        // Vanilla enters forced sleep before asking the shelter to close.
        // If closure is refused, undo that sleep state so inputs remain usable.
        sleepCounter = 0;
        forceSleepCounter = 0;
        curl = 0f;
        return true;
    }

    internal bool TrySpend(double amount)
    {
        if (double.IsNaN(amount) || double.IsInfinity(amount) || amount < 0)
            throw new ArgumentOutOfRangeException(nameof(amount));
        if (deathRequested || remaining <= 0 || remaining < (decimal)amount) return false;
        remaining -= (decimal)amount;
        IsMeditating = false;
        return true;
    }

    internal double Recover(double amount)
    {
        if (double.IsNaN(amount) || double.IsInfinity(amount) || amount < 0)
            throw new ArgumentOutOfRangeException(nameof(amount));
        if (deathRequested || remaining <= 0) return 0;
        decimal gain = Math.Min((decimal)amount, EffectiveMaximum - remaining);
        if (gain < 0m) gain = 0m;
        remaining += gain;
        return (double)gain;
    }

    // Called once per simulation update, not once per rendered frame.
    internal bool Tick(double seconds, bool active, bool meditating = false, double recoveryPerSecond = 0)
    {
        IsMeditating = false;
        if (!active || deathRequested) return false;
        if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds < 0)
            throw new ArgumentOutOfRangeException(nameof(seconds));
        if (double.IsNaN(recoveryPerSecond) || double.IsInfinity(recoveryPerSecond) || recoveryPerSecond < 0)
            throw new ArgumentOutOfRangeException(nameof(recoveryPerSecond));
        if (remaining > 0m)
        {
            IsMeditating = meditating && recoveryPerSecond > 0;
            decimal recovery = IsMeditating ? (decimal)recoveryPerSecond : 0m;
            remaining = Math.Min(EffectiveMaximum, Math.Max(0m, remaining + (recovery - decayPerSecond) * (decimal)seconds));
        }
        if (remaining > 0m) return false;
        IsMeditating = false;
        deathRequested = true;
        return true;
    }
}
