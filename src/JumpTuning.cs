namespace TheRadiance;

internal static class JumpTuning
{
    internal const float DefaultMultiplier = 1.2f;

    internal static void Apply(bool normalJump, float multiplier, ref float firstY, ref float secondY, ref float boost)
    {
        if (!normalJump || firstY <= 0f) return;
        firstY *= multiplier;
        if (secondY > 0f) secondY *= multiplier;
        if (boost > 0f) boost *= multiplier;
    }
}
