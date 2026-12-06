using TheRadiance;

internal static class MeditationTeleportGestureCases
{
    internal static readonly (string, Action)[] Cases = {
        ("Shared key direction-first belongs to teleport, including direction loss until real release", () => {
            var g = new MeditationTeleportGesture(); object room = new();
            var r = g.Step(true, true, true, true, room);
            Eq(SharedGestureChoice.Teleport, r.Choice); True(r.TeleportDown); False(r.BeginMeditation);
            r = g.Step(true, true, false, true, room);
            Eq(SharedGestureChoice.Teleport, r.Choice); True(r.TeleportDown); False(r.BeginMeditation);
            r = g.Step(false, true, false, true, room); Eq(SharedGestureChoice.Idle, r.Choice);
        }),
        ("Shared key then direction before 0.2 seconds selects teleport on the held press", () => {
            var g = new MeditationTeleportGesture(); object room = new();
            for (int i=0;i<7;i++) { var r=g.Step(true,true,false,true,room); Eq(SharedGestureChoice.Pending,r.Choice); False(r.BeginMeditation); }
            var last=g.Step(true,true,true,true,room); Eq(SharedGestureChoice.Teleport,last.Choice); True(last.TeleportDown); False(last.BeginMeditation);
        }),
        ("Shared key without direction selects meditation exactly on tick eight", () => {
            var g=new MeditationTeleportGesture(); object room=new();
            for(int i=0;i<7;i++) { var r=g.Step(true,true,false,true,room); Eq(SharedGestureChoice.Pending,r.Choice); False(r.BeginMeditation); }
            var eighth=g.Step(true,true,false,true,room); Eq(SharedGestureChoice.Meditation,eighth.Choice); True(eighth.BeginMeditation); False(eighth.TeleportDown);
            var moved=g.Step(true,true,true,true,room); Eq(SharedGestureChoice.Meditation,moved.Choice); True(moved.BeginMeditation); False(moved.TeleportDown);
        }),
        ("Short shared hold released before threshold never meditates", () => {
            var g=new MeditationTeleportGesture(); object room=new();
            for(int i=0;i<7;i++) g.Step(true,true,false,true,room);
            var r=g.Step(false,true,false,true,room); Eq(SharedGestureChoice.Idle,r.Choice); False(r.BeginMeditation);
        }),
        ("Different meditation and Grab keys do not let direction select teleport", () => {
            var g=new MeditationTeleportGesture(); object room=new();
            for(int i=0;i<7;i++) { var r=g.Step(true,false,true,true,room); Eq(SharedGestureChoice.Pending,r.Choice); False(r.TeleportDown); }
            var eighth=g.Step(true,false,true,true,room); Eq(SharedGestureChoice.Meditation,eighth.Choice); True(eighth.BeginMeditation); False(eighth.TeleportDown);
        }),
        ("Changing the Grab binding during a held gesture cannot switch its meaning", () => {
            var g=new MeditationTeleportGesture(); object room=new();
            g.Step(true,false,false,true,room);
            var changed=g.Step(true,true,true,true,room); Eq(SharedGestureChoice.Suppressed,changed.Choice); False(changed.TeleportDown);
        }),
        ("Two players keep independent shared-key gesture ownership", () => {
            object room=new(); var a=new MeditationTeleportGesture(); var b=new MeditationTeleportGesture();
            for(int i=0;i<7;i++) a.Step(true,true,false,true,room);
            var bChoice=b.Step(true,true,true,true,room); Eq(SharedGestureChoice.Teleport,bChoice.Choice);
            var aChoice=a.Step(true,true,false,true,room); Eq(SharedGestureChoice.Meditation,aChoice.Choice);
            True(aChoice.BeginMeditation); False(bChoice.BeginMeditation);
        }),
        ("Pause freezes pending duration and frozen release repress cannot synthesize gesture", () => {
            var g=new MeditationTeleportGesture(); object room=new();
            for(int i=0;i<4;i++) g.Step(true,true,false,true,room);
            for(int i=0;i<20;i++) g.ObserveFrozen(true);
            var resumed=g.Step(true,true,false,true,room); Eq(SharedGestureChoice.Pending,resumed.Choice); False(resumed.BeginMeditation);
            g.ObserveFrozen(false); g.ObserveFrozen(true);
            var blocked=g.Step(true,true,true,true,room); Eq(SharedGestureChoice.Suppressed,blocked.Choice); False(blocked.TeleportDown);
            g.Step(false,true,false,true,room); var fresh=g.Step(true,true,true,true,room); Eq(SharedGestureChoice.Teleport,fresh.Choice);
        }),
        ("A key pressed during pause cannot create a queued teleport on resume", () => {
            var g=new MeditationTeleportGesture(); object room=new();
            g.ObserveFrozen(true);
            var resumed=g.Step(true,true,true,true,room); Eq(SharedGestureChoice.Suppressed,resumed.Choice); False(resumed.TeleportDown);
        }),
        ("Control interruption and room change consume held gesture until actual release", () => {
            var g=new MeditationTeleportGesture(); object room=new(), other=new();
            g.Step(true,true,true,true,room);
            var locked=g.Step(true,true,true,false,room); Eq(SharedGestureChoice.Suppressed,locked.Choice); False(locked.TeleportDown);
            Eq(SharedGestureChoice.Suppressed,g.Step(true,true,true,true,room).Choice);
            g.Step(false,true,false,true,room); Eq(SharedGestureChoice.Teleport,g.Step(true,true,true,true,room).Choice);
            Eq(SharedGestureChoice.Suppressed,g.Step(true,true,true,true,other).Choice);
        }),
    };
    private static void Eq(SharedGestureChoice e,SharedGestureChoice a) { if(e!=a) throw new Exception($"expected {e}, got {a}"); }
    private static void True(bool v) { if(!v) throw new Exception("expected true"); }
    private static void False(bool v) { if(v) throw new Exception("expected false"); }
}
