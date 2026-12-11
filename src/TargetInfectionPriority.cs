using System;

namespace TheRadiance;

/// <summary>Live infection lookup shared by projectile selectors; absent hosts rank as uninfected.</summary>
internal static class TargetInfectionPriority
{
    internal static Func<AbstractCreature, int> SeverityLookup;

    internal static int Rank(AbstractCreature creature)
    {
        // 0 = uninfected, 1 = light, 2 = heavy. Query each selection so promotions are immediate.
        int severity = SeverityLookup?.Invoke(creature) ?? 0;
        return severity < 0 ? 0 : severity > 2 ? 2 : severity;
    }

    internal static bool Prefer(int rank, float distance, int bestRank, float bestDistance, bool laterWinsTie) =>
        rank < bestRank || rank == bestRank && (laterWinsTie ? distance <= bestDistance : distance < bestDistance);
}
