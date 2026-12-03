namespace TheRadiance;

internal sealed class SkillPlayerState
{
    internal readonly SkillInputState Input = new();
    internal DarknessProfile Weakness = DarknessProfile.Normal, LaserWeakness = DarknessProfile.Normal;
    internal SkillIntent Cast;
    internal double CastRemaining;
    internal double LaserCooldown, OrbCooldown, SpikesCooldown, RainCooldown;
    internal Room CastRoom;
    internal Room OrbRoom;
    internal SkillIntent LastIntent;
    internal SkillWarning Warning;
    internal bool LastLConflict, LastIConflict;
    internal bool HasConflictSnapshot;
    internal string Feedback;
    internal double FeedbackRemaining;
    internal void SetFeedback(string message, double seconds = 1.5d)
    { Feedback=message; FeedbackRemaining=string.IsNullOrEmpty(message)?0:seconds; }
    internal void TickFeedback(double dt)
    { if(FeedbackRemaining<=0)return; FeedbackRemaining=System.Math.Max(0,FeedbackRemaining-dt); if(FeedbackRemaining<=0)Feedback=null; }
    internal double Cooldown(SkillIntent intent) => intent switch {
        SkillIntent.FaceLaser=>LaserCooldown, SkillIntent.Orb=>OrbCooldown,
        SkillIntent.GroundSpikes=>SpikesCooldown, SkillIntent.SwordRain=>RainCooldown, _=>0
    };
    internal void SetCooldown(SkillIntent intent,double value)
    { switch(intent){case SkillIntent.FaceLaser:LaserCooldown=value;break;case SkillIntent.Orb:OrbCooldown=value;break;case SkillIntent.GroundSpikes:SpikesCooldown=value;break;case SkillIntent.SwordRain:RainCooldown=value;break;} }
    internal void TickCooldowns(double dt)
    { LaserCooldown=System.Math.Max(0,LaserCooldown-dt);OrbCooldown=System.Math.Max(0,OrbCooldown-dt);SpikesCooldown=System.Math.Max(0,SpikesCooldown-dt);RainCooldown=System.Math.Max(0,RainCooldown-dt); }
    internal void ClearCast()
    { Warning?.Destroy();Warning=null;Cast=SkillIntent.None;CastRemaining=0;CastRoom=null;Input.SetCasting(false); }
}
