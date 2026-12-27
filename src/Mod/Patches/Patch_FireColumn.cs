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
    [HarmonyPatch(typeof(FireColumn))]
    [HarmonyPatch("ActivateFire")]
    class FireColumn_ActivateFire
    {
        static void Prefix(FireColumn __instance)
        {
            if (!Globals.IsServer) return;

            var netColumn = __instance.GetComponent<NetworkFireColumn>();
            if (netColumn != null && !netColumn.IsBurning && __instance.isActiveAndEnabled && !__instance.fireActive && !__instance.deactivating)
            {
                netColumn.Announce();
            }
        }
    }

    /// <summary>Everyone's columns throw fireballs, which each game shows for itself. But slimes are there for everyone, so only the area's owner throws those.</summary>
    [HarmonyPatch(typeof(FireColumn))]
    [HarmonyPatch("IsHibernating")]
    class FireColumn_IsHibernating
    {
        static void Postfix(FireColumn __instance, ref bool __result)
        {
            if (!Globals.IsMultiplayer) return;

            var netColumn = __instance.GetComponent<NetworkFireColumn>();
            if (netColumn != null && !netColumn.Region.IsLocal) __result = true; // then the game leaves the slimes out
        }
    }
}
