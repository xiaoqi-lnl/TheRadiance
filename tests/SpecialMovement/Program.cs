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

Console.WriteLine("Special movement tuning cases passed (pure production transforms; native Unity physics not simulated).");
