using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;

namespace TheRadiance;

// Species can run lethal checks after base.Violence, or bypass base entirely (Lizard).
// Wrap their existing On hooks, not their health/AI implementations. Build each typed
// adapter once at Attach; the actual hit invokes its original delegate directly.
internal sealed class PlagueDamageHooks
{
    private readonly Action<Creature, Action> scope;
    private readonly List<(EventInfo Event, Delegate Handler)> attached = new();

    internal PlagueDamageHooks(Action<Creature, Action> scope) => this.scope = scope;

    internal static IEnumerable<EventInfo> NativeEvents()
    {
        foreach (Type type in typeof(Creature).Assembly.GetTypes())
        {
            if (!type.IsSubclassOf(typeof(Creature)) || type.GetMethod("Violence",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly) == null) continue;
            Type hooks = typeof(On.Creature).Assembly.GetType("On." + type.FullName);
            yield return hooks?.GetEvent("Violence")
                ?? throw new MissingMemberException("Missing native Violence hook for " + type.FullName);
        }
    }

    internal Delegate CreateHandler(EventInfo hook)
    {
        ParameterExpression[] args = hook.EventHandlerType.GetMethod("Invoke").GetParameters()
            .Select(p => Expression.Parameter(p.ParameterType, p.Name)).ToArray();
        var original = Expression.Lambda<Action>(Expression.Invoke(args[0], args.Skip(1)));
        var body = Expression.Invoke(Expression.Constant(scope), Expression.Convert(args[1], typeof(Creature)), original);
        return Expression.Lambda(hook.EventHandlerType, body, args).Compile();
    }

    internal void Attach()
    {
        try
        {
            foreach (EventInfo hook in NativeEvents())
            {
                Delegate handler = CreateHandler(hook);
                hook.AddEventHandler(null, handler);
                attached.Add((hook, handler));
            }
        }
        catch { Detach(); throw; }
    }

    internal void Detach()
    {
        for (int i = attached.Count - 1; i >= 0; i--)
            attached[i].Event.RemoveEventHandler(null, attached[i].Handler);
        attached.Clear();
    }
}
