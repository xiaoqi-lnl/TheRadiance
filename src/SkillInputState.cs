using System;
namespace TheRadiance;

internal enum SkillIntent { None, FaceLaser, Orb, GroundSpikes, SwordRain }
internal enum SkillGesture { None, Laser, Orb, GroundSpikes, SwordRain, Consumed }

internal readonly struct SkillInputResult
{
    internal SkillIntent Intent { get; }
    internal SkillIntent RejectedIntent { get; }
    internal float DirectionX { get; }
    internal float DirectionY { get; }
    internal bool AllowSword { get; }
    internal bool BlockMeditation { get; }
    internal bool GestureActive { get; }
    internal SkillInputResult(SkillIntent intent, float x, float y, bool sword, bool meditation, bool gesture, SkillIntent rejectedIntent = SkillIntent.None)
    { RejectedIntent=rejectedIntent; Intent=intent; DirectionX=x; DirectionY=y; AllowSword=sword; BlockMeditation=meditation; GestureActive=gesture; }
}

/// <summary>Per-player gesture lock and priority arbiter. Feed actual physical key states, not masked InputPackage values.</summary>
internal sealed class SkillInputState
{
    private bool previousL, previousI, previousThrow;
    private bool suppressThrow;
    private SkillGesture gesture;
    private double heldSeconds;
    private float lockedX, lockedY;
    private bool casting, orbPrimed, orbWaitingForTarget;
    private bool directionPending, pressLaserAvailable, pressOrbAvailable;
    private SkillIntent iStreamIntent;
    private bool iRepeatReady, iRepeatAvailable, frozenIConsumed;
    private bool frozenIStreamContext;
    private const double DirectionGraceSeconds = .1;

    internal bool IsCasting => casting;
    internal bool OrbWaitingForTarget => orbWaitingForTarget;
    internal bool OrbPrimed => orbPrimed;
    internal bool DirectionPending => gesture==SkillGesture.Orb && directionPending;
    internal bool ThrowSuppressed => suppressThrow;
    internal SkillIntent IStreamIntent => iStreamIntent;
    internal bool IStreamActive => iStreamIntent!=SkillIntent.None;
    internal void PrepareIRepeat(bool ready,bool available)
    { iRepeatReady=ready; iRepeatAvailable=available; }
    internal void StopIStream() { iStreamIntent=SkillIntent.None; iRepeatReady=iRepeatAvailable=false; }
    internal SkillGesture Gesture => gesture;
    internal bool IsNewLPress(bool held) => held && !previousL;
    internal bool IsNewIPress(bool held) => held && !previousI;
    internal bool IsNewThrowPress(bool held) => held && !previousThrow;
    internal void SetCasting(bool value) => casting=value;
    internal void SuppressThrowUntilRelease() => suppressThrow=true;
    internal void StopOrbStream() { if(gesture==SkillGesture.Orb) gesture=SkillGesture.Consumed; heldSeconds=0; orbPrimed=false; orbWaitingForTarget=false; directionPending=false; }
    internal void WaitForOrbTarget() { if(gesture==SkillGesture.Orb && orbPrimed) orbWaitingForTarget=true; }
    internal void ResumeOrbTarget() { orbWaitingForTarget=false; }

    // Called from RainWorldGame.Update while simulation is frozen: observes physical releases only.
    internal void ObserveFrozen(bool lHeld, bool iHeld, bool throwHeld, bool throwReleaseObserved = true)
    {
        if(!iHeld) frozenIStreamContext=false;
        else if(iStreamIntent!=SkillIntent.None) frozenIStreamContext=true;
        // A frozen frame cannot safely observe direction edges, so end any held-I repeat stream.
        StopIStream();
        bool throwPressed=throwHeld&&!previousThrow;
        if(throwPressed&&(casting||gesture!=SkillGesture.None||frozenIStreamContext))
            suppressThrow=true;
        if (!lHeld) { if (gesture==SkillGesture.Orb) { gesture=SkillGesture.Consumed; heldSeconds=0; orbPrimed=false; orbWaitingForTarget=false; directionPending=false; } else if (gesture==SkillGesture.Laser) gesture=SkillGesture.None; }
        if (!iHeld) { if (gesture==SkillGesture.GroundSpikes || gesture==SkillGesture.SwordRain) gesture=SkillGesture.None; StopIStream(); frozenIConsumed=false; }
        else if (!previousI) frozenIConsumed=true;
        if (!throwHeld && throwReleaseObserved) { suppressThrow=false; previousThrow=false; }
        else if (throwHeld) previousThrow=true;
        previousL=lHeld; previousI=iHeld;
    }

    internal void Cancel()
    {
        if (gesture == SkillGesture.Orb) { gesture=SkillGesture.Consumed; orbPrimed=false; orbWaitingForTarget=false; directionPending=false; }
        StopIStream();
        casting=false;
        heldSeconds=0;
        suppressThrow=true;
    }

    internal SkillInputResult Step(bool lHeld, bool iHeld, bool throwHeld,
        float x, float y, float analogX, float analogY, double dt, bool active,
        bool lAvailable, bool iAvailable, bool canAct, bool swordCanAct, double orbHoldSeconds,
        bool throwReleaseObserved = true, bool laserAvailable = true, bool orbAvailable = true,
        bool spikesAvailable = true, bool rainAvailable = true, bool orbRepeatReady = false, bool orbRepeatAvailable = true)
    {
        // A frozen stream's pending context expires on the first live sample.
        // Any Throw already claimed while frozen remains locked by suppressThrow.
        frozenIStreamContext=false;
        bool lPressed=lHeld && !previousL, iPressed=iHeld && !previousI;
        bool lReleased=!lHeld && previousL;
        bool throwPressed=throwHeld && !previousThrow;
        if (!throwHeld && throwReleaseObserved) { suppressThrow=false; previousThrow=false; }
        else if (throwHeld) previousThrow=true;
        previousL=lHeld; previousI=iHeld;

        // A key pressed while paused is consumed by ObserveFrozen and cannot
        // become a delayed release or a new stream on the first live tick.
        if(frozenIConsumed) { iPressed=false; if(!iHeld) frozenIConsumed=false; }
        NormalizeDirection(x,y,analogX,analogY,out float selectedX,out float selectedY);
        bool directionalSelection=selectedX!=0||selectedY!=0;
        bool lSelectionAvailable=directionalSelection?laserAvailable:(laserAvailable||orbAvailable);
        if(lPressed&&!casting&&lAvailable&&lSelectionAvailable) StopIStream();

        if (!active || !canAct)
        {
            if (gesture == SkillGesture.Orb) { gesture=SkillGesture.Consumed; orbPrimed=false; orbWaitingForTarget=false; directionPending=false; }
            if (gesture != SkillGesture.None) suppressThrow |= throwHeld;
            heldSeconds=0;
            StopIStream();
            return new SkillInputResult(SkillIntent.None,lockedX,lockedY,false,casting||gesture!=SkillGesture.None,gesture!=SkillGesture.None);
        }

        SkillIntent intent=SkillIntent.None, rejectedIntent=SkillIntent.None;
        bool gestureStarted=false;
        // A completed/rejected one-shot gesture owns only its own physical key.
        // A fresh edge on the other skill key can take over immediately; the
        // still-held key cannot repeat because its previous edge remains latched.
        if(gesture==SkillGesture.Orb && orbPrimed && iPressed && !casting && iAvailable && y!=0 && (y>0?spikesAvailable:rainAvailable))
        { gesture=SkillGesture.None; heldSeconds=0; orbPrimed=false; orbWaitingForTarget=false; directionPending=false; }
        if(!casting&&gesture!=SkillGesture.None&&gesture!=SkillGesture.Orb&&(lPressed||iPressed))
        {gesture=SkillGesture.None;heldSeconds=0;}
        if (casting)
        {
            if (directionPending) StopOrbStream();
            if (throwPressed) suppressThrow=true;
            // The gesture's key edge remains latched in previousL/previousI. The
            // cast itself owns exclusivity; retaining a global gesture afterward
            // would incorrectly block a fresh press of the other skill key.
            if (gesture!=SkillGesture.Orb) gesture=SkillGesture.None;
        }
        // A Throw press made during the Orb hold is part of that spell attempt,
        // even though the delayed charge is not yet a cast. Keep it locked until
        // a real physical release, including after an early cancel.
        else if (throwPressed && (gesture!=SkillGesture.None||iStreamIntent!=SkillIntent.None)) suppressThrow=true;
        else if (gesture == SkillGesture.None)
        {
            if (iPressed && iAvailable && y != 0)
            {
                bool allowed=y>0?spikesAvailable:rainAvailable;
                gesture=allowed?(y>0 ? SkillGesture.GroundSpikes : SkillGesture.SwordRain):SkillGesture.Consumed;
                suppressThrow |= throwHeld;
                if(allowed) { intent=y>0 ? SkillIntent.GroundSpikes : SkillIntent.SwordRain; iStreamIntent=intent; }
                else StopIStream();
                gestureStarted=true;
            }
            else if (lPressed && lAvailable)
            {
                NormalizeDirection(x,y,analogX,analogY,out lockedX,out lockedY);
                bool directional=lockedX!=0 || lockedY!=0;
                bool allowed=directional?laserAvailable:laserAvailable||orbAvailable;
                gesture=allowed?(directional?SkillGesture.Laser:SkillGesture.Orb):SkillGesture.Consumed;
                suppressThrow |= throwHeld;
                gestureStarted=true;
                if (gesture==SkillGesture.Laser) intent=SkillIntent.FaceLaser;
                else if(gesture==SkillGesture.Orb)
                { heldSeconds=0; orbPrimed=false; directionPending=true; pressLaserAvailable=laserAvailable; pressOrbAvailable=orbAvailable; }
            }
        }

        if (gesture==SkillGesture.Orb)
        {
            if (!lAvailable && lHeld) StopOrbStream();
            else if (!lHeld && !lReleased) StopOrbStream();
            else if (!orbPrimed)
            {
                if (directionPending)
                {
                    if (!lHeld) StopOrbStream();
                    else
                    {
                        NormalizeDirection(x,y,analogX,analogY,out float dx,out float dy);
                        // heldSeconds is the age at this input sample. At 40Hz the
                        // fifth sample is +0.100s and still accepts direction.
                        if (heldSeconds <= DirectionGraceSeconds+1e-9 && (dx!=0 || dy!=0))
                        {
                            directionPending=false;
                            if (pressLaserAvailable && laserAvailable)
                            { gesture=SkillGesture.Laser; lockedX=dx; lockedY=dy; intent=SkillIntent.FaceLaser; }
                            else { gesture=SkillGesture.Consumed; rejectedIntent=SkillIntent.FaceLaser; }
                        }
                        else if (heldSeconds+dt > DirectionGraceSeconds+1e-9)
                        {
                            directionPending=false;
                            if (!pressOrbAvailable || !orbAvailable)
                            { gesture=SkillGesture.Consumed; rejectedIntent=SkillIntent.Orb; }
                        }
                    }
                }
                if (gesture==SkillGesture.Orb)
                {
                    // Keep the first Orb's clock anchored to the original L press.
                    heldSeconds += dt;
                    if (heldSeconds + 1e-9 >= orbHoldSeconds) { intent=SkillIntent.Orb; if(lHeld)orbPrimed=true;else{gesture=SkillGesture.Consumed;orbPrimed=false;} heldSeconds=0; }
                    else if(!lHeld) StopOrbStream();
                }
            }
            else if (!lHeld) StopOrbStream();
            else if (orbRepeatReady)
            {
                if (orbRepeatAvailable) intent=SkillIntent.Orb;
                else StopOrbStream();
            }
        }
        if(iStreamIntent!=SkillIntent.None)
        {
            bool directionMatches=iStreamIntent==SkillIntent.GroundSpikes?y>0:y<0;
            if(!iHeld||!iAvailable||!directionMatches) StopIStream();
            else if(iRepeatReady && !casting && intent==SkillIntent.None)
            {
                if(iRepeatAvailable) intent=iStreamIntent;
                else { rejectedIntent=iStreamIntent; StopIStream(); }
            }
        }
        if ((gesture==SkillGesture.Laser || gesture==SkillGesture.GroundSpikes || gesture==SkillGesture.SwordRain) && !lHeld && !iHeld)
            gesture=SkillGesture.None;
        if (gesture==SkillGesture.Consumed && !lHeld && !iHeld) gesture=SkillGesture.None;

        bool blocked=gestureStarted || gesture!=SkillGesture.None || iStreamIntent!=SkillIntent.None || casting || suppressThrow;
        bool allowSword=swordCanAct && !blocked && !(throwHeld && suppressThrow);
        return new SkillInputResult(intent,lockedX,lockedY,allowSword,blocked||casting,gesture!=SkillGesture.None||iStreamIntent!=SkillIntent.None,rejectedIntent);
    }

    private static void NormalizeDirection(float x,float y,float ax,float ay,out float dx,out float dy)
    {
        // Prefer native processed x/y, falling back to the analog direction already accepted by vanilla.
        float sx=x, sy=y;
        if (sx==0 && sy==0 && ax*ax+ay*ay>=0.01f) { sx=ax; sy=ay; }
        if (sx==0 && sy==0) { dx=dy=0; return; }
        // Quantize to the nearest of the eight keyboard directions after the game's existing input/deadzone.
        double angle=Math.Atan2(sy,sx), sector=Math.Round(angle/(Math.PI/4),MidpointRounding.AwayFromZero);
        dx=(float)Math.Cos(sector*Math.PI/4); dy=(float)Math.Sin(sector*Math.PI/4);
        if (Math.Abs(dx)<0.00001f) dx=0;
        if (Math.Abs(dy)<0.00001f) dy=0;
    }
}
