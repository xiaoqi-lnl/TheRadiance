using UnityEngine;

internal static partial class Program
{
    private static void TeleportVelocityNative()
    {
        var failed = new Fixture(); OpenRoom(failed.Room); Pair(failed.Owner);
        failed.Owner.bodyChunks[0].vel = new Vector2(7, -18);
        failed.Owner.bodyChunks[1].vel = new Vector2(-3, -14);
        object failedFaith = NewFaith(10);
        False(CastTeleport(failed.Owner, failedFaith, NewTeleportState(), new Vector2(400, 100), 120, 5, 1));
        Near(7, failed.Owner.bodyChunks[0].vel.x); Near(-18, failed.Owner.bodyChunks[0].vel.y);
        Near(-3, failed.Owner.bodyChunks[1].vel.x); Near(-14, failed.Owner.bodyChunks[1].vel.y);
        Near(10, FaithLeft(failedFaith));

        AssertSuccessfulTeleportClearsVelocity(new Vector2(220, 100));
        AssertSuccessfulTeleportClearsVelocity(new Vector2(100, 220));
        AssertSuccessfulTeleportClearsVelocity(new Vector2(100, 20));
    }

    private static void AssertSuccessfulTeleportClearsVelocity(Vector2 destination)
    {
        var f = new Fixture(); OpenRoom(f.Room); Pair(f.Owner);
        f.Owner.bodyChunks[0].vel = new Vector2(4, -23);
        f.Owner.bodyChunks[1].vel = new Vector2(-6, -19);
        True(CastTeleport(f.Owner, NewFaith(10), NewTeleportState(), destination, 120, 5, 1));
        Near(0, f.Owner.bodyChunks[0].vel.x); Near(0, f.Owner.bodyChunks[0].vel.y);
        Near(0, f.Owner.bodyChunks[1].vel.x); Near(0, f.Owner.bodyChunks[1].vel.y);
    }
}
