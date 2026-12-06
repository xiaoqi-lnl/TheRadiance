using TheRadiance;

internal static class MeditationTeleportGestureCases
{
    internal static readonly (string, Action)[] Cases = {
        ("Shared native Grab direction-first remains teleport until real action release", () => {
            var g=new MeditationTeleportGesture(); object room=new();
            var r=Step(g,true,true,true,true,true,room); Eq(SharedGestureChoice.Teleport,r.Choice); True(r.TeleportDown); False(r.BeginMeditation);
            r=Step(g,true,true,true,false,true,room); Eq(SharedGestureChoice.Teleport,r.Choice); True(r.TeleportDown); False(r.BeginMeditation);
            r=Step(g,false,false,true,false,true,room); Eq(SharedGestureChoice.Idle,r.Choice); False(r.TeleportDown);
        }),
        ("Shared key-first direction arriving at the 0.2 second boundary selects teleport", () => {
            var g=new MeditationTeleportGesture(); object room=new();
            for(int i=0;i<7;i++){var r=Step(g,true,true,true,false,true,room);Eq(SharedGestureChoice.Pending,r.Choice);False(r.TeleportDown);False(r.BeginMeditation);}
            var last=Step(g,true,true,true,true,true,room);Eq(SharedGestureChoice.Teleport,last.Choice);True(last.TeleportDown);False(last.BeginMeditation);
        }),
        ("Shared key selects meditation on tick eight and later air direction does not switch it", () => {
            var g=new MeditationTeleportGesture(); object room=new();
            for(int i=0;i<7;i++) Step(g,true,true,true,false,true,room);
            var eighth=Step(g,true,true,true,false,true,room);Eq(SharedGestureChoice.Meditation,eighth.Choice);True(eighth.BeginMeditation);False(eighth.TeleportDown);
            var moving=Step(g,true,true,true,true,true,room);Eq(SharedGestureChoice.Meditation,moving.Choice);True(moving.BeginMeditation);False(moving.TeleportDown);
        }),
        ("Short shared hold released before threshold never meditates", () => {
            var g=new MeditationTeleportGesture(); object room=new();
            for(int i=0;i<7;i++) Step(g,true,true,true,false,true,room);
            var r=Step(g,false,false,true,false,true,room);Eq(SharedGestureChoice.Idle,r.Choice);False(r.BeginMeditation);
        }),
        ("Non-shared meditation key ignores independent direction and waits full threshold", () => {
            var g=new MeditationTeleportGesture(); object room=new();
            for(int i=0;i<7;i++){var r=Step(g,true,false,false,true,true,room);Eq(SharedGestureChoice.Pending,r.Choice);False(r.TeleportDown);}
            var r8=Step(g,true,false,false,true,true,room);Eq(SharedGestureChoice.Meditation,r8.Choice);True(r8.BeginMeditation);
        }),
        ("Pause preserves elapsed ticks and paused release-repress consumes gesture", () => {
            var g=new MeditationTeleportGesture(); object room=new();
            for(int i=0;i<4;i++)Step(g,true,true,true,false,true,room);
            for(int i=0;i<20;i++)g.ObserveFrozen(true,true,true,room);
            var resumed=g.Step(true,true,true,false,true,room);Eq(SharedGestureChoice.Pending,resumed.Choice);
            for(int i=0;i<3;i++)resumed=g.Step(true,true,true,false,true,room);
            Eq(SharedGestureChoice.Meditation,resumed.Choice); // four pre-pause ticks + four active ticks
            var r=new MeditationTeleportGesture();r.ObserveFrozen(false,false,true,room);r.ObserveFrozen(true,true,true,room);
            var blocked=r.Step(true,true,true,true,true,room);Eq(SharedGestureChoice.Suppressed,blocked.Choice);False(blocked.TeleportDown);
        }),
        ("Pause-start tele input cannot be queued into Preview after resume", () => {
            var g=new MeditationTeleportGesture(); object room=new();
            g.ObserveFrozen(true,true,true,room);
            var resumed=g.Step(true,true,true,false,true,room);Eq(SharedGestureChoice.Suppressed,resumed.Choice);False(resumed.TeleportDown);
        }),
        ("Binding and room changes cancel a chosen teleport instead of releasing it", () => {
            var g=new MeditationTeleportGesture();object room=new(),other=new();
            var r=Step(g,true,true,true,true,true,room);Eq(SharedGestureChoice.Teleport,r.Choice);
            r=Step(g,true,true,false,true,true,room);Eq(SharedGestureChoice.Suppressed,r.Choice);True(r.CancelTeleport);False(r.TeleportDown);
            var h=new MeditationTeleportGesture();Step(h,true,true,true,true,true,room);
            r=Step(h,true,true,true,true,true,other);Eq(SharedGestureChoice.Suppressed,r.Choice);True(r.CancelTeleport);
        }),
        ("Two players keep independent shared-key gesture ownership", () => {
            object room=new();var a=new MeditationTeleportGesture();var b=new MeditationTeleportGesture();
            for(int i=0;i<7;i++)Step(a,true,true,true,false,true,room);
            var bChoice=Step(b,true,true,true,true,true,room);Eq(SharedGestureChoice.Teleport,bChoice.Choice);
            var aChoice=Step(a,true,true,true,false,true,room);Eq(SharedGestureChoice.Meditation,aChoice.Choice);
            True(aChoice.BeginMeditation);False(bChoice.BeginMeditation);
        }),
    };
    private static SharedGestureResult Step(MeditationTeleportGesture g,bool med,bool grab,bool shared,bool direction,bool active,object room)
        => g.Step(med,grab,shared,direction,active,room);
    private static void Eq(SharedGestureChoice e,SharedGestureChoice a){if(e!=a)throw new Exception($"expected {e}, got {a}");}
    private static void True(bool v){if(!v)throw new Exception("expected true");}
    private static void False(bool v){if(v)throw new Exception("expected false");}
}
