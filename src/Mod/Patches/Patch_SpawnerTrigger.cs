using HarmonyLib;
using SRMultiplayer.Networking;
using UnityEngine;

namespace SRMultiplayer.Patches
{
    [HarmonyPatch(typeof(SpawnerTrigger))]
    [HarmonyPatch("OnTriggerEnter")]
    class SpawnerTrigger_OnTriggerEnter
    {
        static bool Prefix(SpawnerTrigger __instance, Collider collider)
        {
            if (!Globals.IsMultiplayer) return true;

            var who = collider.isTrigger ? null : collider.GetComponentInParent<Identifiable>();
            if (who != null && who.id == Identifiable.Id.PLAYER)
            {
                __instance.GetComponent<NetworkSpawnerTrigger>()?.Enter();
            }
            return false;
        }
    }
}
