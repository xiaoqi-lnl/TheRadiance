using System;

namespace TheRadiance;

internal static class FlightMath
{
    internal const float DefaultGravityScale = 0.22f;
    internal const float DefaultMaxSpeed = 6f;
    internal const float DefaultSteering = 0.22f;
    internal const float DefaultIdleDrag = 0.92f;

    internal static bool HasGroundContact(int contactY) => contactY < 0;

    internal static void Apply(float effectiveGravity, float gravityScale, float inputX, float inputY,
        float maxSpeed, float steering, float idleDrag, ref float velocityX, ref float velocityY)
    {
        gravityScale = Clamp(gravityScale, 0f, 1f);
        maxSpeed = Math.Max(0f, maxSpeed);
        steering = Clamp(steering, 0f, 1f);
        idleDrag = Clamp(idleDrag, 0f, 1f);

        float magSq = inputX * inputX + inputY * inputY;
        if (magSq > 1f)
        {
            float invMag = 1f / (float)Math.Sqrt(magSq);
            inputX *= invMag;
            inputY *= invMag;
        }

        if (Math.Abs(inputX) > 0.001f) velocityX = Lerp(velocityX, inputX * maxSpeed, steering);
        else velocityX *= idleDrag;

        // Vanilla already applied full gravity. Reconstruct pre-gravity vertical speed,
        // apply flight steering/drag, then reapply only the configured gravity fraction.
        float preGravityY = velocityY + effectiveGravity;
        if (Math.Abs(inputY) > 0.001f)
            velocityY = Lerp(preGravityY, inputY * maxSpeed, steering) - effectiveGravity * gravityScale;
        else
            velocityY = preGravityY * idleDrag - effectiveGravity * gravityScale;
    }

    private static float Lerp(float from, float to, float amount) => from + (to - from) * amount;
    private static float Clamp(float value, float min, float max) => Math.Max(min, Math.Min(max, value));
}
