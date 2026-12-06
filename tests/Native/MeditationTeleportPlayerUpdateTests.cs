using System;
using System.Reflection;
using TheRadiance;

internal static class MeditationTeleportPlayerUpdateTests
{
    private const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    internal static void SharedGestureSelectionFeedsProductionMeditationGate()
    {
        MethodInfo playerUpdate = typeof(Plugin).GetMethod("PlayerUpdate", All);
        MethodInfo gate = typeof(Plugin).GetMethod("MeditationGestureAllows", All);
        if (playerUpdate == null || gate == null) throw new Exception("PlayerUpdate meditation path is missing.");
        byte[] il = playerUpdate.GetMethodBody().GetILAsByteArray();
        int token = gate.MetadataToken;
        bool callsGate = false;
        for (int i = 0; i <= il.Length - 4; i++)
            if (BitConverter.ToInt32(il, i) == token) { callsGate = true; break; }
        if (!callsGate) throw new Exception("PlayerUpdate does not consume the shared gesture meditation gate.");

        Type gestureType = typeof(Plugin).Assembly.GetType("TheRadiance.MeditationTeleportGesture", true);
        object gesture = Activator.CreateInstance(gestureType, true);
        MethodInfo step = gestureType.GetMethod("Step", All);
        object room = new object();
        object tele = step.Invoke(gesture, new object[] { true, true, true, true, room });
        if ((bool)gate.Invoke(null, new[] { tele })) throw new Exception("Selected teleport reached meditation.");
        Type teleportType = typeof(Plugin).Assembly.GetType("TheRadiance.TeleportState", true);
        object teleport = Activator.CreateInstance(teleportType, true);
        object preview = teleportType.GetMethod("Step", All).Invoke(teleport, new object[] { true, true, true, true, true });
        if (!Equals("Preview", preview.ToString())) throw new Exception("Teleport preview was not active for the shared gesture.");
        object sameTick = step.Invoke(gesture, new object[] { true, true, false, true, room });
        if ((bool)gate.Invoke(null, new[] { sameTick })) throw new Exception("Held teleport fell back to meditation.");

        Type faithType = typeof(Plugin).Assembly.GetType("TheRadiance.FaithState", true);
        object faith = Activator.CreateInstance(faithType, All, null, new object[] { 50d, 0d }, null);
        faithType.GetMethod("Tick", All).Invoke(faith, new object[] { .025d, true, gate.Invoke(null, new[] { sameTick }), 2.4d });
        if ((bool)faithType.GetProperty("IsMeditating", All).GetValue(faith))
            throw new Exception("Production meditation gate allowed FaithState.IsMeditating during teleport preview.");
    }
}
