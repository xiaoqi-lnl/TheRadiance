using System;

namespace TheRadiance;

internal enum RadianceSkill { Plague, Meditation, Flight, FaceLaser, Orb, Teleport, FlyingSword, GroundSpikes, SwordRain }

internal static class SkillLearningRules
{
    internal static int ObserveTier(int learnedStage, int currentTier)
    {
        int currentStage = currentTier >= 10 ? 10 : currentTier >= 7 ? 7 : currentTier >= 4 ? 4 : 0;
        return Math.Max(NormalizeStage(learnedStage), currentStage);
    }

    internal static int NormalizeStage(int stage) => stage >= 10 ? 10 : stage >= 7 ? 7 : stage >= 4 ? 4 : 0;

    internal static bool IsLearned(int stage, RadianceSkill skill)
    {
        stage = NormalizeStage(stage);
        return skill switch
        {
            RadianceSkill.Plague or RadianceSkill.Meditation or RadianceSkill.Flight => true,
            RadianceSkill.FaceLaser or RadianceSkill.Orb or RadianceSkill.Teleport => stage >= 4,
            RadianceSkill.FlyingSword => stage >= 7,
            RadianceSkill.GroundSpikes or RadianceSkill.SwordRain => stage >= 10,
            _ => false
        };
    }

    internal static int TierFromStage(int stage) => NormalizeStage(stage) switch { 10 => 10, 7 => 7, 4 => 4, _ => 1 };
    internal static float MeditationRadius(int tier) => (tier >= 10 ? 255f : tier >= 7 ? 170f : tier >= 4 ? 127.5f : 85f) * 1.25f;
    internal static bool AllowsAirborneMeditation(int tier) => tier >= 7;
    internal static bool AllowsMeditationScream(int tier) => tier >= 10;
    internal static float TeleportMultiplier(int tier) => tier >= 10 ? 1.5f : 1f;
    internal static int RequiredTier(RadianceSkill skill) => skill switch
    {
        RadianceSkill.FaceLaser or RadianceSkill.Orb or RadianceSkill.Teleport => 4,
        RadianceSkill.FlyingSword => 7,
        RadianceSkill.GroundSpikes or RadianceSkill.SwordRain => 10,
        _ => 1
    };
}
