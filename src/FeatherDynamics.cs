using System;

namespace TheRadiance;

// Cosmetic only: a supported root and one damped tip, independent of native tail physics.
internal sealed class FeatherDynamics
{
    internal TailPoint Tip { get; private set; }
    internal TailPoint LastTip { get; private set; }
    private TailPoint velocity, previousRoot;
    private bool initialized;

    internal void Reset() => initialized = false;

    internal void Step(TailPoint root, TailPoint direction, double length, bool active)
    {
        if (!active) return;
        direction = Unit(direction);
        var desired = Add(root, Multiply(direction, length));
        if (!initialized || Distance(root, previousRoot) > Math.Max(120, length * 3))
        {
            initialized = true;
            Tip = LastTip = desired;
            velocity = new TailPoint(0, 0);
            previousRoot = root;
            return;
        }
        LastTip = Tip;
        velocity = Add(Multiply(velocity, 0.86), Multiply(Subtract(desired, Tip), 0.075));
        velocity = Add(velocity, new TailPoint(0, -0.015));
        Tip = Constrain(root, direction, length, Add(Tip, velocity));
        previousRoot = root;
    }

    internal TailPoint PointAt(TailPoint root, TailPoint direction, double length, double stacker, double along)
    {
        direction = Unit(direction);
        along = Clamp(along, 0, 1);
        var straight = Multiply(direction, length);
        bool currentRoom = initialized && Distance(root, previousRoot) <= Math.Max(120, length * 3);
        var tip = currentRoom ? Add(LastTip, Multiply(Subtract(Tip, LastTip), Clamp(stacker, 0, 1))) : Add(root, straight);
        tip = Constrain(root, direction, length, tip);
        // Quadratic centerline: root tangent stays supported, displacement grows toward the tip.
        var bend = Subtract(Subtract(tip, root), straight);
        return Add(root, Add(Multiply(straight, along), Multiply(bend, along * along)));
    }

    private static TailPoint Constrain(TailPoint root, TailPoint direction, double length, TailPoint tip)
    {
        var normal = new TailPoint(-direction.Y, direction.X);
        var relative = Subtract(tip, root);
        double forward = Clamp(relative.X * direction.X + relative.Y * direction.Y, length * 0.8, length);
        double sideways = Clamp(relative.X * normal.X + relative.Y * normal.Y, -length * 0.35, length * 0.35);
        relative = Add(Multiply(direction, forward), Multiply(normal, sideways));
        double magnitude = Math.Sqrt(relative.X * relative.X + relative.Y * relative.Y);
        if (magnitude > length) relative = Multiply(relative, length / magnitude);
        return Add(root, relative);
    }
    private static TailPoint Unit(TailPoint p)
    {
        double length = Math.Sqrt(p.X * p.X + p.Y * p.Y);
        return length < 1e-9 ? new TailPoint(1, 0) : Multiply(p, 1 / length);
    }
    private static TailPoint Add(TailPoint a, TailPoint b) => new(a.X + b.X, a.Y + b.Y);
    private static TailPoint Subtract(TailPoint a, TailPoint b) => new(a.X - b.X, a.Y - b.Y);
    private static TailPoint Multiply(TailPoint p, double n) => new(p.X * n, p.Y * n);
    private static double Clamp(double value, double min, double max) => Math.Max(min, Math.Min(max, value));
    private static double Distance(TailPoint a, TailPoint b) { var p = Subtract(a, b); return Math.Sqrt(p.X * p.X + p.Y * p.Y); }
}
