namespace TheRadiance;

internal static class TeleportRestraints
{
    internal static void ReleasePlayerRestraints(Room room, Player player)
    {
        if (room?.updateList == null || player == null) return;
        foreach (UpdatableAndDeletable item in new System.Collections.Generic.List<UpdatableAndDeletable>(room.updateList))
        {
            if (item.slatedForDeletetion) continue;
            if (item is Lizard lizard && lizard.room == room && lizard.tongue != null &&
                lizard.tongue.state == LizardTongue.State.Attatched &&
                lizard.tongue.attached?.owner == player)
                lizard.tongue.Retract();

            if (item is TubeWorm worm && worm.room == room && worm.tongues != null)
            {
                foreach (TubeWorm.Tongue tongue in worm.tongues)
                {
                    if (tongue == null || tongue.mode != TubeWorm.Tongue.Mode.AttachedToObject ||
                        tongue.attachedChunk?.owner != player) continue;
                    tongue.Release();
                }
            }

            if (item is DaddyLongLegs daddy && daddy.room == room && daddy.tentacles != null)
                foreach (DaddyTentacle tentacle in daddy.tentacles)
                    if (tentacle != null && tentacle.task == DaddyTentacle.Task.Grabbing &&
                        tentacle.grabChunk?.owner == player)
                        tentacle.SwitchTask(DaddyTentacle.Task.Locomotion);
        }
    }
}
