#nullable disable
using System;
using System.Reflection;

internal static class TeleportStateCases
{
    private static readonly BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    internal static readonly (string, Action)[] Cases = {
        ("Directional Grab press previews; physical release casts once", () => {
            object s=New(); Same("Preview",Step(s,true,true,true,true,true));
            Same("Preview",Step(s,true,true,true,true,true));
            Same("Cast",Step(s,true,true,false,true,true));
            Same("None",Step(s,true,true,false,true,true));
        }),
        ("Stationary Grab never arms on later movement", () => {
            object s=New(); Same("None",Step(s,true,true,true,false,true));
            Same("None",Step(s,true,true,true,true,true));
            Same("None",Step(s,true,true,false,true,true));
        }),
        ("Losing direction or eligibility cancels without release cast", () => {
            object s=New(); Step(s,true,true,true,true,true); Same("None",Step(s,true,true,true,false,true));
            Same("None",Step(s,true,true,false,true,true));
            Step(s,true,true,true,true,true); Same("None",Step(s,false,true,false,true,true));
            Same("None",Step(s,true,true,false,true,true));
        }),
        ("Synthetic inactive control and room change cancel and require a new press", () => {
            object s=New(); Step(s,true,true,true,true,true);
            Same("None",Step(s,true,false,false,true,true));
            Same("None",Step(s,true,true,true,true,true));
            Same("None",Step(s,true,true,false,true,true));
            Same("Preview",Step(s,true,true,true,true,true));
            Same("None",Step(s,true,true,true,true,false));
            Same("None",Step(s,true,true,false,true,true));
        }),
        ("Cooldown advances only while active and begins only on commit", () => {
            object s=New(); True(Ready(s)); Step(s,true,true,true,true,true); Step(s,true,true,false,true,true); True(Ready(s));
            Invoke(s,"Commit",1d); False(Ready(s)); Invoke(s,"Advance",0.5d,false); False(Ready(s));
            Invoke(s,"Advance",1d,true); True(Ready(s));
        }),
    };
    private static object New() { Type t=Assembly.GetExecutingAssembly().GetType("TheRadiance.TeleportState"); if(t==null)throw new Exception("TeleportState missing"); return Activator.CreateInstance(t,true); }
    private static object Invoke(object o,string n,params object[] a) => o.GetType().GetMethod(n,Flags).Invoke(o,a);
    private static string Step(object s,bool eligible,bool controls,bool down,bool direction,bool sameRoom) => Invoke(s,"Step",eligible,controls,down,direction,sameRoom).ToString();
    private static bool Ready(object s) => (bool)s.GetType().GetProperty("Ready",Flags).GetValue(s);
    private static void Same(string a,string b) { if(a!=b)throw new Exception($"expected {a}, got {b}"); }
    private static void True(bool b) { if(!b)throw new Exception("expected true"); }
    private static void False(bool b) { if(b)throw new Exception("expected false"); }
}
