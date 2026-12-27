using HarmonyLib;
using SRMultiplayer.Networking;
using UnityEngine;

namespace SRMultiplayer.Patches
{
    [HarmonyPatch(typeof(LemonPhasor))]
    [HarmonyPatch("OnTriggerEnter")]
    class LemonPhasor_OnTriggerEnter
    {
        static bool Prefix(Collider col)
        {
            if (!Globals.IsMultiplayer) return true;

            var netActor = col.GetComponent<NetworkActor>();
            return netActor == null || netActor.IsLocal; // else its owner's game makes the lemon
        }
    }
}
