#nullable disable
namespace TheRadiance;

internal enum SharedGestureChoice { Idle, Pending, Teleport, Meditation, Suppressed }

internal readonly struct SharedGestureResult
{
    internal readonly SharedGestureChoice Choice;
    internal readonly bool TeleportDown;
    internal readonly bool BeginMeditation;
    internal readonly bool CancelTeleport;
    internal SharedGestureResult(SharedGestureChoice choice, bool teleportDown, bool beginMeditation, bool cancelTeleport)
    { Choice = choice; TeleportDown = teleportDown; BeginMeditation = beginMeditation; CancelTeleport = cancelTeleport; }
}

// One input owner per player. Counts only active simulation ticks.
internal sealed class MeditationTeleportGesture
{
    private const int MeditationTicks = 8;
    private int heldTicks;
    private SharedGestureChoice choice;
    private object context;
    private bool hasContext, selectedShared;
    private bool observingPause, pauseSawInput, releasedDuringPause, repressDuringPause;

    internal SharedGestureResult ObserveFrozen(bool meditationDown, bool grabDown, bool sharedKey, object room)
    {
        bool anyDown = sharedKey ? meditationDown || grabDown : meditationDown;
        if (!observingPause)
        {
            if (choice != SharedGestureChoice.Idle) pauseSawInput = true;
            if (choice == SharedGestureChoice.Idle && anyDown) repressDuringPause = true;
        }
        observingPause = true;
        if (anyDown)
        {
            if (!pauseSawInput && choice == SharedGestureChoice.Idle)
                repressDuringPause = true;
            pauseSawInput = true;
            if (releasedDuringPause) repressDuringPause = true;
        }
        else if (pauseSawInput) releasedDuringPause = true;
        return new SharedGestureResult(choice, false, false, false);
    }

    internal SharedGestureResult Resume(bool meditationDown, bool grabDown, bool sharedKey, object room)
    {
        if (!observingPause) return Step(meditationDown, grabDown, sharedKey, false, false, room);
        bool changedRoom = hasContext && !ReferenceEquals(context, room);
        bool changedSource = choice != SharedGestureChoice.Idle && selectedShared != sharedKey;
        bool anyDown = sharedKey ? meditationDown || grabDown : meditationDown;
        bool cancel = choice == SharedGestureChoice.Teleport || changedRoom || changedSource;
        if (repressDuringPause || changedRoom || changedSource)
            choice = anyDown ? SharedGestureChoice.Suppressed : SharedGestureChoice.Idle;
        else if (releasedDuringPause)
            choice = SharedGestureChoice.Idle;
        observingPause = pauseSawInput = releasedDuringPause = repressDuringPause = false;
        if (changedRoom) { context = room; hasContext = true; heldTicks = 0; }
        if (choice == SharedGestureChoice.Idle) heldTicks = 0;
        return new SharedGestureResult(choice, false, false, cancel);
    }

    internal SharedGestureResult Step(bool meditationDown, bool grabDown, bool sharedKey,
        bool direction, bool active, object room)
    {
        if (observingPause)
        {
            SharedGestureResult resumed = Resume(meditationDown, grabDown, sharedKey, room);
            if (resumed.Choice == SharedGestureChoice.Suppressed || resumed.CancelTeleport)
                return resumed;
        }
        bool anyDown = sharedKey ? meditationDown || grabDown : meditationDown;
        bool changedRoom = hasContext && !ReferenceEquals(context, room);
        if (!hasContext || changedRoom) { context = room; hasContext = true; }
        if (changedRoom)
        {
            bool cancel = choice == SharedGestureChoice.Teleport;
            choice = anyDown ? SharedGestureChoice.Suppressed : SharedGestureChoice.Idle;
            heldTicks = 0;
            return new SharedGestureResult(choice, false, false, cancel);
        }
        if (!active)
        {
            bool cancel = choice == SharedGestureChoice.Teleport;
            choice = anyDown ? SharedGestureChoice.Suppressed : SharedGestureChoice.Idle;
            if (!anyDown) heldTicks = 0;
            return new SharedGestureResult(choice, false, false, cancel);
        }

        if (choice != SharedGestureChoice.Idle && selectedShared != sharedKey)
        {
            bool cancel = choice == SharedGestureChoice.Teleport;
            choice = anyDown ? SharedGestureChoice.Suppressed : SharedGestureChoice.Idle;
            heldTicks = 0;
            return new SharedGestureResult(choice, false, false, cancel);
        }
        // A held keyboard key with no corresponding native action is not a physical
        // Grab release: cancel the old preview rather than forwarding false to Cast.
        if (choice == SharedGestureChoice.Teleport && sharedKey && meditationDown && !grabDown)
        {
            choice = SharedGestureChoice.Suppressed;
            return new SharedGestureResult(choice, false, false, true);
        }
        if (!anyDown)
        {
            bool releaseTeleport = choice == SharedGestureChoice.Teleport;
            choice = SharedGestureChoice.Idle;
            heldTicks = 0;
            return new SharedGestureResult(choice, releaseTeleport && grabDown, false, false);
        }
        if (choice == SharedGestureChoice.Suppressed)
            return new SharedGestureResult(choice, false, false, false);
        if (choice == SharedGestureChoice.Idle)
        {
            choice = SharedGestureChoice.Pending;
            heldTicks = 0;
            selectedShared = sharedKey;
        }
        if (choice == SharedGestureChoice.Pending)
        {
            if (sharedKey && grabDown && direction) choice = SharedGestureChoice.Teleport;
            else if (meditationDown && ++heldTicks >= MeditationTicks)
                choice = SharedGestureChoice.Meditation;
            else if (!meditationDown && ++heldTicks >= MeditationTicks)
                choice = SharedGestureChoice.Suppressed;
        }
        bool teleDown = choice == SharedGestureChoice.Teleport && grabDown;
        bool meditate = choice == SharedGestureChoice.Meditation && meditationDown;
        return new SharedGestureResult(choice, teleDown, meditate, false);
    }
}
