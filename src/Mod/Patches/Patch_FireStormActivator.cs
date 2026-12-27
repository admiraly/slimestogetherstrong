using HarmonyLib;
using SRMultiplayer.Networking;
using SRMultiplayer.Packets;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace SRMultiplayer.Patches
{
    [HarmonyPatch(typeof(FirestormActivator))]
    [HarmonyPatch("Update")]
    class FirestormActivator_Update
    {
        static bool Prefix(FirestormActivator __instance)
        {
            if (!Globals.IsMultiplayer) return true;

            if (Globals.IsServer)
            {
                return true;
            }
            __instance.MaybeUpdatePlayerState();
            return false;
        }
    }

    [HarmonyPatch(typeof(FirestormActivator))]
    [HarmonyPatch("MaybeShutdownFirestorm")]
    class FirestormActivator_MaybeShutdownFirestorm
    {
        static void Prefix(FirestormActivator __instance)
        {
            if (!Globals.IsMultiplayer) return;

            // The end time stays reached until the next storm, so only the first time counts.
            if (__instance.worldModel.currFirestormMode != FirestormActivator.Mode.IDLE && __instance.timeDir.HasReached(__instance.worldModel.endFirestormTime))
            {
                new PacketFireStormMode()
                {
                    Mode = (byte)FirestormActivator.Mode.IDLE
                }.Send();
            }
        }
    }

    [HarmonyPatch(typeof(FirestormActivator))]
    [HarmonyPatch("MaybeStartFirestorm")]
    class FirestormActivator_MaybeStartFirestorm
    {
        static void Prefix(FirestormActivator __instance)
        {
            if (!Globals.IsMultiplayer) return;

            if (__instance.timeDir.HasReached(__instance.worldModel.nextFirestormTime))
            {
                new PacketFireStormMode()
                {
                    Mode = (byte)FirestormActivator.Mode.PREPARING
                }.Send();
            }
        }
    }

    [HarmonyPatch(typeof(FirestormActivator))]
    [HarmonyPatch("MaybeTriggerNearbyColumns")]
    class FirestormActivator_MaybeTriggerNearbyColumns
    {
        static void Prefix(FirestormActivator __instance, out bool __state)
        {
            __state = Globals.IsMultiplayer && __instance.timeDir.HasReached(__instance.worldModel.nextFirecolumnTime) && !__instance.timeDir.HasReached(__instance.worldModel.endFirecolumnsTime);
            if (__state)
            {
                new PacketFireStormMode()
                {
                    Mode = (byte)FirestormActivator.Mode.ACTIVE
                }.Send();
            }
        }

        static void Postfix(FirestormActivator __instance, bool __state)
        {
            if (__state) NetworkFireColumn.BurnNearGuests(__instance);
        }
    }
}
