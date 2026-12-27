using HarmonyLib;
using MonomiPark.SlimeRancher.DataModel;
using SRMultiplayer.Networking;
using SRMultiplayer.Packets;
using System;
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
        /// <summary>A guest only asks: the host lets the first one have the prizes, whose game then opens the pod for real.</summary>
        static bool Prefix(TreasurePod __instance)
        {
            if (!Globals.IsMultiplayer || Globals.HandlePacket || !__instance.HasKey() || __instance.CurrState == TreasurePod.State.OPEN) return true;

            new PacketTreasurePodOpen()
            {
                ID = __instance.id,
                Player = Globals.LocalID
            }.Send();
            return Globals.IsServer;
        }
    }
}