using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using TheRadiance;
using UnityEngine;

internal static class SwordTrajectoryBoundaryCases
{
    private static readonly BindingFlags InstancePrivate = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly BindingFlags StaticPrivate = BindingFlags.Static | BindingFlags.NonPublic;

    internal static readonly (string Name, Action Test)[] Cases = {
        ("Production sword movement keeps tier 5 and 10 fan distinct, then homes on the shared target", () => {
            foreach (int tier in new[] { 5, 10 })
            {
                Type trajectoryType = typeof(Plugin).Assembly.GetType("TheRadiance.SwordTrajectory", false);
                if (trajectoryType == null) throw new Exception("SwordTrajectory production state is missing");
                MethodInfo steer = trajectoryType.GetMethod("Steer", InstancePrivate | BindingFlags.Public | BindingFlags.NonPublic);
                if (steer == null) throw new Exception("SwordTrajectory.Steer production method is missing");
                MethodInfo growthFactory = typeof(Plugin).Assembly.GetType("TheRadiance.SwordGrowth", true)
                    .GetMethod("ForTier", StaticPrivate);
                object profile = growthFactory.Invoke(null, new object[] { tier, 10f, 20f, 0.4d });
                int count = Convert.ToInt32(Read(profile, "ProjectileCount"));
                float speed = Convert.ToSingle(Read(profile, "Speed"));
                float fanStep = Convert.ToSingle(Read(profile, "FanAngleRadians"));
                var shots = new List<(object State, Vector2 Position, Vector2 Velocity)>();
                float center = (count - 1) * 0.5f;
                for (int i = 0; i < count; i++)
                {
                    float offset = (i - center) * fanStep;
                    object state = Activator.CreateInstance(trajectoryType,
                        BindingFlags.Instance | BindingFlags.NonPublic, null, new object[] { offset }, null);
                    var velocity = new Vector2((float)Math.Cos(offset) * speed, (float)Math.Sin(offset) * speed);
                    shots.Add((state, Vector2.zero, velocity));
                }

                Vector2 target = new(1000f, 0f);
                for (int frame = 0; frame < 12; frame++)
                {
                    for (int i = 0; i < shots.Count; i++)
                    {
                        var shot = shots[i];
                        Vector2 aim = target - shot.Position;
                        Vector2 velocity = (Vector2)steer.Invoke(shot.State, new object[] { shot.Velocity, aim, speed });
                        shots[i] = (shot.State, shot.Position + velocity, velocity); // CosmeticSprite base.Update advances pos by vel.
                    }
                    if (frame == 0)
                    {
                        float spread = shots[shots.Count - 1].Position.y - shots[0].Position.y;
                        if (spread < 1f) throw new Exception($"first traveled frame erased the tier-{tier} fan: {spread}");
                    }
                }

                foreach (var shot in shots)
                {
                    Vector2 toTarget = target - shot.Position;
                    float alignment = Vector2.Dot(shot.Velocity.normalized, toTarget.normalized);
                    if (alignment < 0.999f) throw new Exception($"tier-{tier} sword did not converge toward the shared target: {alignment}");
                }
            }
        }),
        ("FlyingSword.Update is wired to the tested trajectory-steering state", () => {
            Type swordType = typeof(Plugin).Assembly.GetType("TheRadiance.FlyingSword", true);
            Type trajectoryType = typeof(Plugin).Assembly.GetType("TheRadiance.SwordTrajectory", true);
            MethodInfo update = swordType.GetMethod("Update", BindingFlags.Instance | BindingFlags.Public);
            MethodInfo steer = trajectoryType.GetMethod("Steer", InstancePrivate | BindingFlags.Public | BindingFlags.NonPublic);
            if (update == null || steer == null || !Calls(update, steer))
                throw new Exception("FlyingSword.Update does not call the trajectory state exercised by the movement regression");
        }),
    };

    private static object Read(object value, string property) => value.GetType().GetProperty(property,
        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).GetValue(value);

    private static bool Calls(MethodInfo caller, MethodInfo callee)
    {
        byte[] il = caller.GetMethodBody().GetILAsByteArray();
        var opcodes = new Dictionary<short, OpCode>();
        foreach (FieldInfo field in typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static))
            if (field.GetValue(null) is OpCode opcode) opcodes[opcode.Value] = opcode;
        int offset = 0;
        while (offset < il.Length)
        {
            short value = il[offset++] == 0xfe ? (short)(0xfe00 | il[offset++]) : (short)il[offset - 1];
            if (!opcodes.TryGetValue(value, out OpCode opcode)) throw new Exception("unknown IL opcode");
            int operandSize;
            if (opcode.OperandType == OperandType.InlineMethod)
            {
                int token = BitConverter.ToInt32(il, offset);
                if (caller.Module.ResolveMethod(token) == callee) return true;
                operandSize = 4;
            }
            else operandSize = opcode.OperandType switch
            {
                OperandType.InlineNone => 0,
                OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
                OperandType.InlineVar => 2,
                OperandType.InlineI8 or OperandType.InlineR => 8,
                OperandType.InlineSwitch => 4 + 4 * BitConverter.ToInt32(il, offset),
                _ => 4,
            };
            offset += operandSize;
        }
        return false;
    }
}
