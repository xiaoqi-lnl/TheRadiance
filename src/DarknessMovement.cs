using System;
using System.Collections.Generic;
using System.Reflection;
namespace TheRadiance;

// Only the current player's native voluntary-locomotion call sees scaled factors.
// SlugcatStats is a shared read-only getter: return a movement-local clone, never edit the shared object.
internal static class DarknessMovement
{
    private sealed class Scope
    {
        internal float Factor;
        internal bool SpeedsScaled;
        internal SlugcatStats Original,Copy;
    }
    private static readonly Dictionary<Player,Scope> scopes=new();
    private static readonly FieldInfo speeds=typeof(Player).GetField("dynamicRunSpeed",BindingFlags.Instance|BindingFlags.NonPublic);
    private static readonly MethodInfo clone=typeof(object).GetMethod("MemberwiseClone",BindingFlags.Instance|BindingFlags.NonPublic);
    private static IDisposable statsHook;
    internal static void Attach()
    {
        if(statsHook==null)statsHook=new MonoMod.RuntimeDetour.Hook(typeof(Player).GetProperty("slugcatStats").GetGetMethod(),
            (Func<Func<Player,SlugcatStats>,Player,SlugcatStats>)((orig,self)=>Stats(self,orig(self))));
    }
    internal static void Detach(){statsHook?.Dispose();statsHook=null;scopes.Clear();}
    internal static SlugcatStats Stats(Player player,SlugcatStats original)
    {
        if(original==null||!scopes.TryGetValue(player,out var scope))return original;
        if(!ReferenceEquals(original,scope.Original))
        {
            scope.Original=original;scope.Copy=(SlugcatStats)clone.Invoke(original,null);
            scope.Copy.poleClimbSpeedFac*=scope.Factor;scope.Copy.corridorClimbSpeedFac*=scope.Factor;
        }
        return scope.Copy;
    }
    internal static void Run(Player player,float factor,Action movement)
    {
        if(factor>=1){movement();return;}
        scopes.TryGetValue(player,out var previous);var scope=new Scope{Factor=factor};scopes[player]=scope;
        try{movement();}
        finally
        {
            if(scope.SpeedsScaled&&speeds.GetValue(player) is float[] values)
                for(int i=0;i<values.Length;i++)values[i]/=factor;
            if(previous==null)scopes.Remove(player);else scopes[player]=previous;
        }
    }
    internal static void ScaleBodyMode(Player player)
    {
        if(!scopes.TryGetValue(player,out var scope)||scope.SpeedsScaled)return;
        if(speeds.GetValue(player) is float[] values){for(int i=0;i<values.Length;i++)values[i]*=scope.Factor;scope.SpeedsScaled=true;}
    }
    internal static void StopJump(Player player)
    {var input=player.input[0];input.jmp=false;player.input[0]=input;player.wantToJump=0;}
    internal static void StopInput(Player player)
    {
        var input=player.input[0];input.x=input.y=0;input.analogueDir=UnityEngine.Vector2.zero;input.jmp=false;input.thrw=false;player.input[0]=input;player.wantToJump=0;
    }
}
