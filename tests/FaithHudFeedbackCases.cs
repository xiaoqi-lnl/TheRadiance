using System;
namespace TheRadiance;

internal static class FaithHudFeedbackCases
{
    internal static void RunAll()
    {
        var settings = FaithHudSettings.Defaults;
        var state = new FaithHudVisualState(1234);

        Near(1d, state.Sample(0.5f, 20, 0, settings).Gain);
        Near(1d, state.Sample(0.5f, 20.001, 0, settings).Gain);
        Near(1.625d, FaithHudVisualState.BlinkFrequency(10, settings));
        Near(2.4125d, FaithHudVisualState.BlinkFrequency(1, settings));
        True(FaithHudVisualState.BlinkFrequency(1, settings) > FaithHudVisualState.BlinkFrequency(10, settings));
        Near(2.5d, FaithHudVisualState.BlinkFrequency(0, settings));
        Near(0d, FaithHudVisualState.BlinkFrequency(100, settings));
        var bobSettings = new FaithHudSettings(blinkEnabled: false, darknessEnabled: false);
        True(PeakBob(15, bobSettings) >= .95 && PeakBob(15, bobSettings) <= 1.5);
        True(PeakBob(19.9, bobSettings) >= .95 && PeakBob(19.9, bobSettings) <= 1.5);
        True(PeakBob(0, bobSettings) <= 1.5);
        var thresholdState = new FaithHudVisualState(4321);
        thresholdState.Advance(.025, true, 19.9, 0, bobSettings);
        Equal(0d, thresholdState.Sample(0f, 20, 0, bobSettings).OffsetY); // no tick needed at the cutoff
        var noBobSettings = new FaithHudSettings(blinkEnabled: false, darknessEnabled: false, darknessBobPixels: 0);
        Equal(0d, PeakBob(19.9, noBobSettings));
        var customThresholdSettings = new FaithHudSettings(blinkEnabled: false, darknessEnabled: false, lowFaithThreshold: 30);
        True(PeakBob(29.9, customThresholdSettings) >= .95);
        Equal(0d, PeakBob(30, customThresholdSettings));

        state.Advance(.025, true, 10, 0, settings);
        var alert = state.Sample(.5f, 10, 0, settings);
        True(alert.Gain < 1 && alert.Gain >= .55);
        var first = state.Sample(.5f, 10, 0, settings);
        var repeated = state.Sample(.5f, 10, 0, settings);
        Near(first.Gain, repeated.Gain);
        Near(first.OffsetY, repeated.OffsetY);
        Equal(0d, first.OffsetX);

        var calm = new FaithHudVisualState(1234);
        calm.Advance(.025, true, 10, .15, settings);
        True(calm.Sample(.5f, 10, 0, settings).Gain > .99d); // low-faith blink remains enabled in bright conditions
        True(Math.Abs(calm.Sample(.5f, 10, 0, settings).OffsetY) > .001d);
        Equal(0d, calm.Sample(.5f, 20, 0, settings).OffsetY); // recovered threshold takes effect without another tick
        var blinkOff = new FaithHudSettings(blinkEnabled: false);
        var noBlink = new FaithHudVisualState(1234);
        noBlink.Advance(.025, true, 10, 0, blinkOff);
        Near(1d, noBlink.Sample(.5f, 10, 0, blinkOff).Gain);
        True(Math.Abs(noBlink.Sample(.5f, 10, 0, blinkOff).OffsetY) > .001d);

        var dark = new FaithHudVisualState(1234);
        for (var i = 0; i < 300; i++) dark.Advance(.025, true, 10, 1, settings);
        var dark0 = dark.Sample(.5f, 10, 0, settings);
        var dark1 = dark.Sample(.5f, 10, 1, settings);
        var dark2 = dark.Sample(.5f, 10, 2, settings);
        Near(.45, dark0.DarknessGain, 1e-5);
        Near(.45, dark1.DarknessGain, 1e-5);
        True(Math.Abs(dark0.OffsetY) <= 1.5);
        True(Math.Abs(dark1.OffsetY) <= 1.5);
        True(Math.Abs(dark2.OffsetY) <= 1.5);
        True(dark0.OffsetY != dark1.OffsetY || dark0.OffsetY != dark2.OffsetY);
        Near(dark0.OffsetY, dark.Sample(.5f, 10, 0, settings).OffsetY);

        var highFaithDark = new FaithHudVisualState(1234);
        for (var i = 0; i < 300; i++) highFaithDark.Advance(.025, true, 100, 1, settings);
        Near(.45, highFaithDark.Sample(.5f, 100, 0, settings).DarknessGain, 1e-5);
        Equal(0d, highFaithDark.Sample(.5f, 100, 0, settings).OffsetY);

        dark.Advance(10, false, 10, 0, settings);
        var darkPaused = dark.Sample(0, 10, 0, settings);
        foreach (float stacker in new[] { 0f, .5f, 1f })
        {
            var paused = dark.Sample(stacker, 10, 0, settings);
            Near(darkPaused.OffsetY, paused.OffsetY);
            Near(darkPaused.DarknessGain, paused.DarknessGain);
        }

        var disabled = new FaithHudSettings(enabled: false);
        dark.Advance(.025, true, 100, 1, disabled);
        var off = dark.Sample(.5f, 10, 0, disabled);
        Near(1, off.Gain);
        Equal(0, off.OffsetY);
        Near(1, off.DarknessGain);

        var sanitized = new FaithHudSettings(lowFaithThreshold: double.NaN, blinkMinHz: 5, blinkMaxHz: .1,
            blinkMinimumGain: double.PositiveInfinity, darknessStart: double.NaN,
            darknessMinimumGain: double.NaN, darknessBobPixels: double.NaN, darknessBobHz: double.NaN,
            darknessResponseSeconds: double.NaN);
        var normalized = sanitized.Normalize();
        Near(20, normalized.LowFaithThreshold);
        True(normalized.BlinkMinHz <= normalized.BlinkMaxHz);
        Near(.55, normalized.BlinkMinimumGain);
        Near(.15, normalized.DarknessStart);
        Near(.45, normalized.DarknessMinimumGain);
        Near(1.5, normalized.DarknessBobPixels);
        Near(.2, normalized.DarknessResponseSeconds);
    }

    private static double PeakBob(double faith, FaithHudSettings settings)
    {
        var state = new FaithHudVisualState(4321);
        double peak = 0;
        for (int i = 0; i < 40; i++)
        {
            state.Advance(1d / 40, true, faith, 0, settings);
            peak = Math.Max(peak, Math.Abs(state.Sample(1f, faith, 0, settings).OffsetY));
        }
        return peak;
    }

    private static void True(bool value) { if (!value) throw new Exception("expected true"); }
    private static void Equal<T>(T expected, T actual) where T : IEquatable<T> { if (!expected.Equals(actual)) throw new Exception($"expected {expected}, got {actual}"); }
    private static void Near(double expected, double actual, double tolerance = 1e-8) { if (double.IsNaN(actual) || double.IsInfinity(actual) || Math.Abs(expected - actual) > tolerance) throw new Exception($"expected {expected}, got {actual}"); }
}
