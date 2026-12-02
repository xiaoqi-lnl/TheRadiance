using System.Collections;
using System.Reflection;
using UnityEngine;

namespace TheRadiance;

// The two private Daddy capture members are verified against the actual game assembly by the build contract test.
internal static class PlagueNativePolicy
{
    private const BindingFlags InstanceFields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly FieldInfo DaddyFood = typeof(DaddyLongLegs).GetField("eatObjects", InstanceFields);

    internal static CreatureTemplate CloneTemplate(CreatureTemplate original)
    {
        var copy = new CreatureTemplate(original) {
            ghostSedationImmune = original.ghostSedationImmune,
            isTooCloseToTerrain = original.isTooCloseToTerrain,
            defaultRelationship = new CreatureTemplate.Relationship(CreatureTemplate.Relationship.Type.Eats, 1f),
            quantified = false,
            relationships = (CreatureTemplate.Relationship[])original.relationships.Clone()
        };
        for (int i = 0; i < copy.relationships.Length; i++)
            copy.relationships[i] = new CreatureTemplate.Relationship(CreatureTemplate.Relationship.Type.Eats, 1f);
        int playerType = CreatureTemplate.Type.Slugcat.Index;
        if (playerType >= 0 && playerType < copy.relationships.Length)
            copy.relationships[playerType] = new CreatureTemplate.Relationship(CreatureTemplate.Relationship.Type.Ignores, 0f);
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
