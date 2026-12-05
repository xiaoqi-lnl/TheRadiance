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
    internal bool IsMeditating { get; private set; }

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
    private int QuarterPips => (int)(remaining * 40m / Maximum);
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
        decimal gain = Math.Min((decimal)amount, Maximum - remaining);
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
            remaining = Math.Min(Maximum, Math.Max(0m, remaining + (recovery - decayPerSecond) * (decimal)seconds));
        }
        if (remaining > 0m) return false;
        IsMeditating = false;
        deathRequested = true;
        return true;
    }
}
