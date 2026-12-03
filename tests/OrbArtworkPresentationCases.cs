namespace TheRadiance;

internal static class OrbArtworkPresentationCases
{
    internal static void RunAll()
    {
        OrbArtworkSize square = OrbArtworkPresentation.Fit(64f, 64f);
        Near(32f, square.Width, "square artwork width");
        Near(32f, square.Height, "square artwork height");

        OrbArtworkSize landscape = OrbArtworkPresentation.Fit(128f, 64f);
        Near(32f, landscape.Width, "landscape artwork width");
        Near(16f, landscape.Height, "landscape artwork height");

        OrbArtworkSize portrait = OrbArtworkPresentation.Fit(64f, 128f);
        Near(16f, portrait.Width, "portrait artwork width");
        Near(32f, portrait.Height, "portrait artwork height");

        Near(13.5f, OrbArtworkPresentation.RotationDegrees(0, .5f, false), "new orb half-tick angle");
        Near(27f, OrbArtworkPresentation.RotationDegrees(1, 0f, false), "one active tick angle");
        Near(270f, OrbArtworkPresentation.RotationDegrees(10, 0f, false), "quarter active second angle");
        Near(1080f, OrbArtworkPresentation.RotationDegrees(40, 0f, false), "one active second angle");
        Near(27f, OrbArtworkPresentation.RotationDegrees(1, .5f, true), "paused angle ignores interpolation");
        Near(27f, OrbArtworkPresentation.RotationDegrees(1, 0f, true), "paused angle remains stable");
    }

    private static void Near(float expected, float actual, string label)
    {
        if (Math.Abs(expected - actual) > .001f)
            throw new System.InvalidOperationException($"{label}: expected {expected}, got {actual}.");
    }
}
