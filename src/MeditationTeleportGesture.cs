#nullable disable
using System;

namespace TheRadiance;

internal enum SharedGestureChoice { Idle, Pending, Teleport, Meditation, Suppressed }

internal readonly struct SharedGestureResult
{
    internal readonly SharedGestureChoice Choice;
    internal readonly bool TeleportDown;
    internal readonly bool BeginMeditation;
    internal SharedGestureResult(SharedGestureChoice choice, bool teleportDown, bool beginMeditation)
    { Choice = choice; TeleportDown = teleportDown; BeginMeditation = beginMeditation; }
}

// One instance per player. The timer advances only on active simulation updates.
internal sealed class MeditationTeleportGesture
{
    private const int MeditationTicks = 8; // 0.2 simulated seconds at 40 Hz
    private int heldTicks;
    private SharedGestureChoice choice;
    private object context;
    private bool hasContext;
    private bool gestureShared;
    private bool observingPause, pauseSawDown, releasedDuringPause, repressDuringPause;

    internal void ObserveFrozen(bool keyDown)
    {
        if (!observingPause && choice != SharedGestureChoice.Idle)
            pauseSawDown = true;
        if (!observingPause && keyDown && choice == SharedGestureChoice.Idle)
            repressDuringPause = true;
        observingPause = true;
        if (keyDown)
        {
            pauseSawDown = true;
            if (releasedDuringPause) repressDuringPause = true;
        }
        else if (pauseSawDown) releasedDuringPause = true;
    }

    internal SharedGestureResult FrozenResult =>
        new SharedGestureResult(choice, false, false);

    internal SharedGestureResult Step(bool keyDown, bool sharedKey, bool direction, bool active, object room)
    {
        if (observingPause)
        {
            if (repressDuringPause) choice = keyDown ? SharedGestureChoice.Suppressed : SharedGestureChoice.Idle;
            else if (releasedDuringPause) choice = SharedGestureChoice.Idle;
            observingPause = pauseSawDown = releasedDuringPause = repressDuringPause = false;
            heldTicks = 0;
        }
        if (hasContext && !ReferenceEquals(context, room))
        {
            context = room;
            heldTicks = 0;
            choice = keyDown ? SharedGestureChoice.Suppressed : SharedGestureChoice.Idle;
        }
        else if (!hasContext) { context = room; hasContext = true; }
        if (!active)
        {
            if (keyDown) choice = SharedGestureChoice.Suppressed;
            else { choice = SharedGestureChoice.Idle; heldTicks = 0; }
            return new SharedGestureResult(choice, false, false);
        }
        if (!keyDown)
        {
            choice = SharedGestureChoice.Idle;
            heldTicks = 0;
            return new SharedGestureResult(choice, false, false);
        }
        if (choice == SharedGestureChoice.Suppressed)
            return new SharedGestureResult(choice, false, false);

        if (choice == SharedGestureChoice.Idle)
        {
            choice = SharedGestureChoice.Pending;
            heldTicks = 0;
            gestureShared = sharedKey;
        }
        else if (choice == SharedGestureChoice.Pending && gestureShared != sharedKey)
        {
            choice = SharedGestureChoice.Suppressed;
            return new SharedGestureResult(choice, false, false);
        }
        if (choice == SharedGestureChoice.Pending)
        {
            if (sharedKey && direction) choice = SharedGestureChoice.Teleport;
            else
            {
                heldTicks++;
                if (heldTicks >= MeditationTicks) choice = SharedGestureChoice.Meditation;
            }
        }
        bool teleport = sharedKey && choice == SharedGestureChoice.Teleport;
        bool meditate = choice == SharedGestureChoice.Meditation;
        return new SharedGestureResult(choice, teleport, meditate);
    }
}
