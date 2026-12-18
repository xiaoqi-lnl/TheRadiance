using UnityEngine;

namespace TheRadiance;

/// <summary>
/// Inspector treats creature-originated, non-appendage hits as zero damage.
/// Active skills have already performed their own target and collision checks;
/// passing a null physics source lets the native damage path honor their numeric
/// damage without broadening who can be hit.
/// </summary>
internal static class SkillDamageSource
{
    internal static bool RequiresNullSource(Creature target, Player owner) =>
        target is MoreSlugcats.Inspector && owner?.SlugCatClass?.value == "Radiance";

    internal static Vector2? MomentumForActiveHit(Creature target, Player owner, Vector2? momentum) =>
        RequiresNullSource(target, owner) ? Vector2.zero : momentum;

    internal static BodyChunk ForActiveHit(Creature target, Player owner) =>
        RequiresNullSource(target, owner) ? null : owner.mainBodyChunk;
}
