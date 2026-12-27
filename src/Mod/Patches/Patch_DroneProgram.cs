using HarmonyLib;
using SRMultiplayer.Networking;
using SRMultiplayer.Packets;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace SRMultiplayer.Patches
{
    [HarmonyPatch(typeof(DroneProgram))]
    [HarmonyPatch("Action")]
    class DroneProgram_Action
    {
        static bool Prefix(DroneProgram __instance)
        {
            if (!Globals.IsMultiplayer || Globals.HandlePacket) return true;

            var netDrone = __instance.GetComponentInParent<NetworkDrone>();
            return (netDrone != null && netDrone.IsLocal);
        }
    }

    /// <summary>Pulls an item in and takes it a moment later. By then it, or the drone, may belong to another player.</summary>
    [HarmonyPatch(typeof(DroneProgramSourceDynamic))]
    [HarmonyPatch("SphereCastPickupCoroutine")]
    class DroneProgramSourceDynamic_SphereCastPickupCoroutine
    {
        static IEnumerator Postfix(IEnumerator pickup, DroneProgramSourceDynamic __instance, Identifiable identifiable, List<Collider> disabledColliders)
        {
            if (Globals.IsMultiplayer) NetworkActor.Claim(identifiable.gameObject); // in time for the pickup
            if (pickup.MoveNext()) yield return pickup.Current; // the game's delay
            if (Globals.IsMultiplayer && identifiable != null && !(DroneAuthority.IsOwnedHere(__instance) && NetworkActor.Claim(identifiable.gameObject)))
            {
                foreach (var collider in disabledColliders) collider.enabled = true;
                yield break;
            }
            while (pickup.MoveNext()) yield return pickup.Current;
        }
    }
}