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
        var clock = new OrbArtworkClock();
        Near(13.5f, clock.DrawDegrees(0, .5f, false), "active fractional-frame pose");
        Near(13.5f, clock.DrawDegrees(0, .9f, true), "pause freezes last presented pose");
        Near(13.5f, clock.DrawDegrees(0, .1f, true), "paused redraw with different interpolation remains fixed");
        Near(13.5f, clock.DrawDegrees(0, .5f, false), "same active frame across cameras does not advance");
        Near(27f, clock.DrawDegrees(1, 0f, false), "resume continues from next simulation tick");

        var resumeClock = new OrbArtworkClock();
        Near(51.3f, resumeClock.DrawDegrees(1, .9f, false), "last active fractional pose before pause");
        Near(51.3f, resumeClock.DrawDegrees(1, .1f, true), "pause retains the actual last presented pose");
        Near(51.3f, resumeClock.DrawDegrees(1, .1f, false), "same-age resume cannot snap backwards");
        Near(53.73f, resumeClock.DrawDegrees(1, .99f, false), "active interpolation resumes after catching up to the held pose");
    }

    private static void Near(float expected, float actual, string label)
    {
        if (Math.Abs(expected - actual) > .001f)
            throw new System.InvalidOperationException($"{label}: expected {expected}, got {actual}.");
    }
}
