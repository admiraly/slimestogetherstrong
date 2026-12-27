using HarmonyLib;
using SRMultiplayer.Networking;
using SRMultiplayer.Packets;
using System.Collections;
using UnityEngine;

namespace SRMultiplayer.Patches
{
    [HarmonyPatch(typeof(Vacuumable))]
    [HarmonyPatch("capture")]
    class Vacuumable_capture
    {
        static void Prefix(Vacuumable __instance)
        {
            if (!Globals.IsMultiplayer) return;

            var netActor = __instance.GetComponentInParent<NetworkActor>();
            if (netActor != null && !netActor.IsLocal)
            {
                netActor.TakeOwnership();
            }
        }
    }

    [HarmonyPatch(typeof(Vacuumable))]
    [HarmonyPatch("TryConsume")]
    class Vacuumable_TryConsume
    {
        static bool Prefix(Vacuumable __instance)
        {
            if (!Globals.IsMultiplayer || Globals.HandlePacket) return true;

            var netActor = __instance.GetComponent<NetworkActor>();
            return (netActor != null && netActor.IsLocal);
        }
    }

    /// <summary>
    /// With a slow connection an item can reach the vacpack before the answer that it's ours now. It waits there for that: turning it away would
    /// spit it out as if the vacpack was full, and it couldn't be sucked up again for a second.
    /// </summary>
    [HarmonyPatch(typeof(WeaponVacuum))]
    [HarmonyPatch("StartConsuming")]
    class WeaponVacuum_StartConsuming
    {
        const float LongestWait = 1.5f;

        static void Postfix(Vacuumable vacuumable, ref IEnumerator __result)
        {
            if (Globals.IsMultiplayer) __result = OnceItIsOurs(vacuumable, __result);
        }

        static IEnumerator OnceItIsOurs(Vacuumable vacuumable, IEnumerator consuming)
        {
            if (consuming.MoveNext()) yield return consuming.Current; // it flies to the vacpack

            var netActor = vacuumable != null ? vacuumable.GetComponent<NetworkActor>() : null;
            for (float end = Time.time + LongestWait; netActor != null && netActor.IsAskedFor && Time.time < end;) yield return null;

            while (consuming.MoveNext()) yield return consuming.Current;
        }
    }
}