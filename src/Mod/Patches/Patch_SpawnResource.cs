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
    [HarmonyPatch(typeof(SpawnResource))]
    [HarmonyPatch("Update")]
    class SpawnResource_Update
    {
        static bool Prefix(SpawnResource __instance)
        {
            if (!Globals.IsMultiplayer) return true;

            var netSpawnResource = __instance.GetComponent<NetworkSpawnResource>();
            if (netSpawnResource != null && netSpawnResource.LandPlot != null)
            {
                return netSpawnResource.LandPlot.IsLocal;
            }
            return (netSpawnResource != null && netSpawnResource.IsLocal);
        }
    }

    [HarmonyPatch(typeof(SpawnResource))]
    [HarmonyPatch("UpdateToTime")]
    class SpawnResource_UpdateToTime
    {
        static bool Prefix(SpawnResource __instance, out (double nextSpawnTime, bool watered)? __state)
        {
            __state = null;
            if (!Globals.IsMultiplayer || Globals.HandlePacket) return true;

            var netSpawnResource = __instance.GetComponent<NetworkSpawnResource>();
            bool isLocal = netSpawnResource != null && (netSpawnResource.LandPlot != null ? netSpawnResource.LandPlot.IsLocal : netSpawnResource.IsLocal);
            if (isLocal)
            {
                __state = (__instance.model.nextSpawnTime, __instance.IsWatered());
            }
            return isLocal;
        }

        static void Postfix(SpawnResource __instance, (double nextSpawnTime, bool watered)? __state)
        {
            if (__state == null) return;

            if (__instance.model.nextSpawnTime > __state.Value.nextSpawnTime || __instance.IsWatered() != __state.Value.watered)
            {
                new PacketSpawnResources()
                {
                    SpawnResources = new List<PacketSpawnResources.SpawnResourceData>() { __instance.GetComponent<NetworkSpawnResource>().GetState() }
                }.Send();
            }
        }
    }

    [HarmonyPatch(typeof(SpawnResource))]
    [HarmonyPatch("AddLiquid")]
    class SpawnResource_AddLiquid
    {
        static void Postfix(SpawnResource __instance, Identifiable.Id liquidId, float amount)
        {
            if (!Globals.IsMultiplayer || Globals.HandlePacket || !Identifiable.IsWater(liquidId)) return;

            var netSpawnResource = __instance.GetComponent<NetworkSpawnResource>();
            netSpawnResource.ShowWater();
            new PacketSpawnResourceWater()
            {
                PlotID = netSpawnResource.PlotID,
                ResourceID = netSpawnResource.ID,
                Amount = amount
            }.Send();
        }
    }
}