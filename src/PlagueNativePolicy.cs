using System.Collections;
using System.Reflection;
using UnityEngine;

namespace TheRadiance;

// The two private Daddy capture members are verified against the actual game assembly by the build contract test.
internal static class PlagueNativePolicy
{
    private const BindingFlags InstanceFields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly FieldInfo DaddyFood = typeof(DaddyLongLegs).GetField("eatObjects", InstanceFields);

    private static readonly MethodInfo CloneMethod = typeof(object).GetMethod("MemberwiseClone", InstanceFields);

    internal static CreatureTemplate CloneTemplate(CreatureTemplate original)
    {
        if (!original.quantified) return original;
        // The native copy constructor omits template fields; a shallow private copy preserves all
        // native parameters and changes only identity. Relationships remain an isolated equal table.
        var copy = (CreatureTemplate)CloneMethod.Invoke(original, null);
        copy.quantified = false;
        copy.relationships = (CreatureTemplate.Relationship[])original.relationships.Clone();
        return copy;
    }

    internal static void ClearDaddyCaptures(DaddyLongLegs daddy, System.Func<Player, bool> protectedPlayer)
    {
        foreach (DaddyTentacle tentacle in daddy.tentacles)
        {
            if (tentacle.grabChunk?.owner is Player player && protectedPlayer(player)) tentacle.grabChunk = null;
            if (tentacle.huntCreature?.representedCreature.realizedCreature is Player prey && protectedPlayer(prey))
                tentacle.huntCreature = null;
        }
        IList food = (IList)DaddyFood.GetValue(daddy);
        for (int i = food.Count - 1; i >= 0; i--)
        {
            object entry = food[i];
            FieldInfo chunkField = entry.GetType().GetField("chunk", InstanceFields);
            BodyChunk chunk = (BodyChunk)chunkField.GetValue(entry);
            if (chunk.owner is not Player player || !protectedPlayer(player)) continue;
            food.RemoveAt(i);
            if (player.collisionLayer == 0) player.ChangeCollisionLayer(1);
            daddy.graphicsModule?.ReleaseSpecificInternallyContainedObjectSprites((PhysicalObject)player);
            Vector2 away = player.mainBodyChunk.pos - daddy.mainBodyChunk.pos;
            foreach (BodyChunk body in player.bodyChunks)
                body.vel += (away.sqrMagnitude > 0.01f ? away.normalized : Vector2.up) * 4f;
        }
    }

    internal static bool ProtectedBitePoint(BigEel eel, Vector2 pos, float margin, System.Func<Player, bool> protectedPlayer)
    {
        if (eel.room == null) return false;
        foreach (AbstractCreature abs in eel.room.abstractRoom.creatures)
            if (abs.realizedCreature is Player player && protectedPlayer(player))
                foreach (BodyChunk chunk in player.bodyChunks)
                    if ((chunk.pos - pos).sqrMagnitude < 0.0001f && Mathf.Abs(chunk.rad * 0.5f - margin) < 0.001f)
                        return true;
        return false;
    }
}
