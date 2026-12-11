namespace TheRadiance;

internal static class SelfGlowRules
{
    internal static float EffectiveBorrowRadius(float? pendingRadius, float consumedRadius) => pendingRadius ?? consumedRadius;

    internal static bool CanMaintain(bool eligible, bool hasRoom, bool dead, bool inShortcut,
        bool enteringShortcut, bool dreamState, bool hasBodyChunk) =>
        eligible && hasRoom && !dead && !inShortcut && !enteringShortcut && !dreamState && hasBodyChunk;

    internal static bool IsCurrentGraphics(Player player, PlayerGraphics graphics) =>
        player != null && graphics != null && ReferenceEquals(player.graphicsModule, graphics);

    internal static float RadiusForTier(int tier, float tier1To3, float tier4To6, float tier7To9, float tier10) =>
        tier >= 10 ? tier10 : tier >= 7 ? tier7To9 : tier >= 4 ? tier4To6 : tier1To3;
}
