using HarmonyLib;
using MonomiPark.SlimeRancher.DataModel;
using SRMultiplayer.Networking;
using SRMultiplayer.Packets;

namespace SRMultiplayer.Patches
{
    /// <summary>The player here came near: it starts to burst.</summary>
    [HarmonyPatch(typeof(EchoNoteGordo))]
    [HarmonyPatch("Update")]
    class EchoNoteGordo_Update
    {
        static void Prefix(EchoNoteGordo __instance, out EchoNoteGordoModel.State __state) => __state = __instance.model.state;

        static void Postfix(EchoNoteGordo __instance, EchoNoteGordoModel.State __state)
        {
            if (!Globals.IsMultiplayer || __instance.model.state == __state) return;

            new PacketEchoNoteGordo() { ID = __instance.id }.Send();
        }
    }

    /// <summary>It has burst. The host gives what is inside once, whoever's game gets here first.</summary>
    [HarmonyPatch(typeof(EchoNoteGordo))]
    [HarmonyPatch("OnAnimationEvent_Popped")]
    class EchoNoteGordo_OnAnimationEvent_Popped
    {
        static bool Prefix(EchoNoteGordo __instance, out bool __state)
        {
            __state = __instance.model.state == EchoNoteGordoModel.State.POPPING_2;
            if (!Globals.IsClient) return true;

            if (__state) EchoNoteGordos.Finish(__instance);
            return false;
        }

        static void Postfix(EchoNoteGordo __instance, bool __state)
        {
            if (!Globals.IsMultiplayer || !__state) return;

            if (Globals.IsServer) EchoNoteGordos.Show(__instance, true);
            new PacketEchoNoteGordo() { ID = __instance.id, Burst = true }.Send();
        }
    }

    /// <summary>If the area unloads while it bursts, the animation is gone and the game would never finish. So it starts over the next time.</summary>
    [HarmonyPatch(typeof(EchoNoteGordo))]
    [HarmonyPatch("OnDisable")]
    class EchoNoteGordo_OnDisable
    {
        static void Postfix(EchoNoteGordo __instance)
        {
            if (Globals.IsMultiplayer && __instance.model != null && EchoNoteGordos.IsBursting(__instance))
            {
                __instance.model.state = EchoNoteGordoModel.State.NOT_POPPED;
            }
        }
    }
}
