using HarmonyLib;
using MonomiPark.SlimeRancher.DataModel;
using SRMultiplayer.Networking;
using SRMultiplayer.Packets;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SRMultiplayer.Patches
{
    [HarmonyPatch(typeof(TreasurePod))]
    [HarmonyPatch("Activate")]
    class TreasurePodModel_Activate
    {
        /// <summary>The host opens the pod for everyone, so its prizes come once and don't depend on the player who opened it staying there.</summary>
        static bool Prefix(TreasurePod __instance)
        {
            if (!Globals.IsMultiplayer || !__instance.HasKey() || __instance.CurrState == TreasurePod.State.OPEN) return true;

            if (Globals.IsServer) __instance.GetComponent<NetworkTreasurePod>().Open();
            else new PacketTreasurePodOpen() { ID = __instance.id }.Send();
            return false;
        }
    }

    [HarmonyPatch(typeof(TreasurePod))]
    [HarmonyPatch("SpawnQueuedPrizeObjs")]
    class TreasurePod_SpawnQueuedPrizeObjs
    {
        /// <summary>NetworkTreasurePod.HandOut does it: this stops as soon as the host is elsewhere.</summary>
        static bool Prefix(ref IEnumerator __result)
        {
            if (!Globals.IsMultiplayer) return true;

            __result = Enumerable.Empty<object>().GetEnumerator();
            return false;
        }
    }
}