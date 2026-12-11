using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;

namespace TheRadiance;

// Species can run lethal checks after base.Violence, or bypass base entirely (Lizard).
// Wrap their existing On hooks, not their health/AI implementations. Build each typed
// adapter once at Attach; hook adapters are normal closed generic methods so RuntimeDetour
// sees no compiler-generated closure parameter at registration.
internal sealed class PlagueDamageHooks
{
    private static class OriginalInvoker<TOriginal>
    {
        internal static readonly Func<Delegate, object[], Action> Factory = CreateOriginalInvoker(typeof(TOriginal));
    }

    private readonly Action<Creature, Action> legacyScope;
    private readonly Action<Creature, BodyChunk, Creature.DamageType, float, Creature, object, Action<float>> scope;
    private readonly Action<string> log;
    private readonly List<(EventInfo Event, Delegate Handler)> attached = new();

    internal PlagueDamageHooks(Action<Creature, Action> scope) : this(scope, null) { }

    internal PlagueDamageHooks(Action<Creature, Action> scope, Action<string> log) { legacyScope = scope; this.log = log; }

    internal PlagueDamageHooks(Action<Creature, BodyChunk, Creature.DamageType, float, Creature, object, Action<float>> scope, Action<string> log) { this.scope = scope; this.log = log; }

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
        ParameterInfo[] parameters = hook.EventHandlerType.GetMethod("Invoke").GetParameters();
        Type originalType = parameters[0].ParameterType;
        Type invokerType = typeof(OriginalInvoker<>).MakeGenericType(originalType);
        FieldInfo factoryField = invokerType.GetField(nameof(OriginalInvoker<Delegate>.Factory), BindingFlags.Static | BindingFlags.NonPublic);
        factoryField.GetValue(null); // Force factory construction during registration, not the first hit.
        MethodInfo method = typeof(PlagueDamageHooks).GetMethod(nameof(HandleNativeDamage), BindingFlags.Instance | BindingFlags.NonPublic)
            .MakeGenericMethod(originalType, parameters[1].ParameterType);
        return Delegate.CreateDelegate(hook.EventHandlerType, this, method);
    }

    private static Func<Delegate, object[], Action> CreateOriginalInvoker(Type originalType)
    {
        ParameterExpression original = Expression.Parameter(typeof(Delegate), "original");
        ParameterExpression arguments = Expression.Parameter(typeof(object[]), "arguments");
        ParameterInfo[] parameters = originalType.GetMethod("Invoke").GetParameters();
        Expression[] callArguments = parameters.Select((parameter, index) =>
            (Expression)Expression.Convert(Expression.ArrayIndex(arguments, Expression.Constant(index)), parameter.ParameterType)).ToArray();
        InvocationExpression call = Expression.Invoke(Expression.Convert(original, originalType), callArguments);
        Expression<Action> action = Expression.Lambda<Action>(call);
        return Expression.Lambda<Func<Delegate, object[], Action>>(action, original, arguments).Compile();
    }

    private void HandleNativeDamage<TOriginal, TCreature>(TOriginal original, TCreature self,
        BodyChunk source, UnityEngine.Vector2? momentum, BodyChunk hitChunk,
        PhysicalObject.Appendage.Pos appendage, Creature.DamageType type, float damage, float stun)
    {
        var arguments = new object[] { self, source, momentum, hitChunk, appendage, type, damage, stun };
        Action<float> nativeCall = scaledDamage =>
        {
            arguments[6] = scaledDamage;
            OriginalInvoker<TOriginal>.Factory((Delegate)(object)original, arguments)();
        };
        if (scope != null) scope((Creature)(object)self, source, type, damage, null, null, nativeCall);
        else legacyScope((Creature)(object)self, () => nativeCall(damage));
    }

    internal void Attach()
    {
        string current = "enumerating declared Violence overrides";
        EventInfo currentHook = null;
        try
        {
            foreach (EventInfo hook in NativeEvents())
            {
                currentHook = hook;
                current = hook.DeclaringType?.FullName + "." + hook.Name;
                log?.Invoke("Plague C native hook registering: " + current);
                Delegate handler = CreateHandler(hook);
                hook.AddEventHandler(null, handler);
                attached.Add((hook, handler));
                log?.Invoke("Plague C native hook registered: " + current);
            }
        }
        catch (Exception exception)
        {
            string detail = currentHook == null ? "" : " event(" + string.Join(",", currentHook.EventHandlerType.GetMethod("Invoke").GetParameters().Select(p => p.ParameterType.FullName)) + ")";
            log?.Invoke("Plague C native hook registration failed at " + current + detail + ": " + exception);
            Detach();
            throw;
        }
    }

    internal void Detach()
    {
        for (int i = attached.Count - 1; i >= 0; i--)
            attached[i].Event.RemoveEventHandler(null, attached[i].Handler);
        attached.Clear();
    }
}
