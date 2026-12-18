using TheRadiance;

static void Near(float expected, float actual)
{
    if (Math.Abs(expected - actual) > 0.00001f) throw new Exception($"expected {expected}, got {actual}");
}

// Keep defaults an exact no-op, including no cumulative whole-velocity scaling.
Near(0f, SpecialMovementTuning.SlidePropulsionDelta(8f, 1f));
Near(.5f, SpecialMovementTuning.SlideFriction(.5f, 1f));
float x = 3f, y = 4f;
SpecialMovementTuning.ScaleAxes(ref x, ref y, 1f, 1f);
Near(3f, x); Near(4f, y);

// Each control changes only its intended impulse/axis or slide retention coefficient.
Near(4f, SpecialMovementTuning.SlidePropulsionDelta(8f, 1.5f));
Near((float)Math.Pow(.5, .5), SpecialMovementTuning.SlideFriction(.5f, 2f));
Near(.25f, SpecialMovementTuning.SlideFriction(.5f, .5f));
x = 3f; y = 4f; SpecialMovementTuning.ScaleAxes(ref x, ref y, 2f, .5f);
Near(6f, x); Near(2f, y);
x = 10f; y = 20f; SpecialMovementTuning.ScaleDelta(7f, 18f, ref x, ref y, 2f, .5f);
Near(13f, x); Near(19f, y);

// Rivulet baseline matches native launch ratios while Current remains an exact no-op.
var current = SpecialMovementTuning.Preset.Current;
var rivulet = SpecialMovementTuning.Preset.Rivulet;
Near(1f, SpecialMovementTuning.BackflipY(current, 0));
Near(12f / 9f, SpecialMovementTuning.BackflipY(rivulet, 0));
Near(10f / 7f, SpecialMovementTuning.BackflipY(rivulet, 1));
Near(9f / 5f, SpecialMovementTuning.BackflipBoost(rivulet));
Near(25f, SpecialMovementTuning.SlideTargetAmplitude(18.1f, false, rivulet, false));
Near(18.1f, SpecialMovementTuning.SlideTargetAmplitude(18.1f, false, current, false));
Near(25f, SpecialMovementTuning.SlideTargetAmplitude(25f, false, rivulet, true)); // native Rivulet is not doubled
Near(2f, SpecialMovementTuning.SlideJumpX(rivulet));
Near(10f / 8.5f, SpecialMovementTuning.SlideJumpY(rivulet));
Near(1.5f, SpecialMovementTuning.RollLaunchX(rivulet));
Near(3f, SpecialMovementTuning.ChargedJumpXBonus(rivulet, 4f));
Near(0f, SpecialMovementTuning.ChargedJumpXBonus(current, 4f));

foreach (float movement in new[] { 1f, .85f, .65f }) {
    foreach (var (native, target) in new[] { (18.1f, 25f), (14f, 20f), (18.1f, 18.1f) })
        Near(target * 1.5f * movement, native + SpecialMovementTuning.SlideCorrection(native, target, 1.5f, movement));
    Near(4f - 4f * movement, SpecialMovementTuning.TurnFlipX(8f, 0f, movement));
    x = 17f; y = 2f;
    SpecialMovementTuning.ScaleDelta(7f, -2f, ref x, ref y, 1.2f * movement, 1.2f * movement);
    Near(7f + 12f * movement, x); Near(-2f + 4.8f * movement, y);
}

Console.WriteLine("Special movement tuning cases passed (pure production transforms; native Unity physics not simulated).");
