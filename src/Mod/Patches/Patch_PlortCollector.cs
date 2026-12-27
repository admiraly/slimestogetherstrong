using HarmonyLib;
using SRMultiplayer.Networking;
using SRMultiplayer.Packets;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SRMultiplayer.Patches
{
    [HarmonyPatch(typeof(PlortCollector))]
    [HarmonyPatch("DoCollection")]
    class PlortCollector_DoCollection
    {
        static bool Prefix(PlortCollector __instance)
        {
            if (!Globals.IsMultiplayer) return true;

            var netLandplot = __instance.model.gameObj.GetComponent<NetworkLandplot>();
            return (netLandplot != null && netLandplot.IsLocal);
        }

        static void Postfix(PlortCollector __instance)
        {
            if (!Globals.IsMultiplayer) return;

            var netLandplot = __instance.model.gameObj.GetComponent<NetworkLandplot>();
            if (netLandplot != null && netLandplot.IsLocal)
            {
                new PacketLandPlotCollect()
                {
                    ID = __instance.model.gameObj.GetComponent<LandPlotLocation>().id,
                    collectorNextTime = __instance.model.collectorNextTime,
                    endCollectAt = __instance.endCollectAt,
                    forceCollectUntil = __instance.forceCollectUntil
                }.Send();
            }
        }
    }

    /// <summary>Update stores every plort that has reached the collector. One that still belongs to another player has to wait there.</summary>
    [HarmonyPatch(typeof(PlortCollector))]
    [HarmonyPatch("Update")]
    class PlortCollector_Update
    {
        static void Prefix(PlortCollector __instance, out List<PlortCollector.JointReference> __state)
        {
            __state = null;
            if (!Globals.IsMultiplayer || __instance.joints.Count == 0 || __instance.timeDir.HasReached(__instance.endCollectAt)) return;

            __state = __instance.joints.Where(j => j.vacuumable != null
                && (j.vacuumable.transform.position - __instance.collectPt.position).sqrMagnitude <= PlortCollector.COLLECT_DIST_SQR
                && !NetworkActor.Claim(j.vacuumable.gameObject)).ToList();
            __instance.joints.RemoveAll(__state.Contains);
        }

        static void Postfix(PlortCollector __instance, List<PlortCollector.JointReference> __state)
        {
            if (__state != null) __instance.joints.AddRange(__state);
        }
    }

    [HarmonyPatch(typeof(PlortCollector))]
    [HarmonyPatch("StartCollection")]
    class PlortCollector_StartCollection
    {
        static void Prefix(PlortCollector __instance)
        {
            if (!Globals.IsMultiplayer || Globals.HandlePacket) return;

            if (__instance.joints.Count == 0 && __instance.timeDir.HasReached(__instance.forceCollectUntil))
            {
                new PacketLandPlotStartCollection()
                {
                    ID = __instance.model.gameObj.GetComponent<LandPlotLocation>().id
                }.Send();
            }
        }
    }
}