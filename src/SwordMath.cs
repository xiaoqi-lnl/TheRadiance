using System;
namespace TheRadiance;

internal static class SwordMath
{
    internal static double TurnTowards(double current, double desired, double maxTurn)
    {
        double delta = (desired - current) % (2 * Math.PI);
        if (delta > Math.PI) delta -= 2 * Math.PI;
        if (delta < -Math.PI) delta += 2 * Math.PI;
        return current + Math.Max(-maxTurn, Math.Min(maxTurn, delta));
    }

    internal static bool IsCompanion(bool recognized, double like, double tempLike) => recognized || (like > 0.5 && tempLike > 0.5);
    internal static bool IsSimulationPaused(bool menu, bool dialogFrozen, bool gamePaused) => menu || dialogFrozen || gamePaused;
    internal static bool CanUseInput(bool sleeping, bool mapLocked, bool scripted) => !sleeping && !mapLocked && !scripted;
    internal static bool CanSee(bool visualContact, bool solidBetween) => visualContact && !solidBetween;

    internal static bool CanTarget(bool isPlayer, bool dead, bool companion) => !isPlayer && !dead && !companion;
    internal static bool ShouldTarget(bool companion, bool? infectionSnapshot, bool currentlyEligible) =>
        !companion && (infectionSnapshot ?? currentlyEligible);
}
