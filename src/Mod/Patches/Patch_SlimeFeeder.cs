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
    [HarmonyPatch(typeof(SlimeFeeder))]
    [HarmonyPatch("SetFeederSpeed")]
    class SlimeFeeder_SetFeederSpeed
    {
        static void Prefix(SlimeFeeder __instance, SlimeFeeder.FeedSpeed speed)
        {
            if (!Globals.IsMultiplayer || Globals.HandlePacket) return;

            var id = __instance.model.gameObj.GetComponent<LandPlotLocation>().id;

            new PacketLandPlotFeederSpeed()
            {
                ID = id,
                Speed = (byte)speed
            }.Send();
        }
    }

    /// <summary>
    /// Only the owner's feeder feeds. The others hear each time how far it is, also those that are away: they would make up for
    /// everything it did meanwhile when they come home.
    /// </summary>
    [HarmonyPatch(typeof(SlimeFeeder))]
    [HarmonyPatch("ProcessFeedOperation")]
    class SlimeFeeder_ProcessFeedOperation
    {
        static bool Prefix(SlimeFeeder __instance, out bool __state)
        {
            return __state = !Globals.IsMultiplayer || Globals.HandlePacket || __instance.model.gameObj.GetComponent<NetworkLandplot>().IsLocal;
        }

        static void Postfix(SlimeFeeder __instance, bool __state)
        {
            if (!Globals.IsMultiplayer || Globals.HandlePacket || !__state) return;

            new PacketLandPlotFeed()
            {
                ID = __instance.model.gameObj.GetComponent<LandPlotLocation>().id,
                NextTime = __instance.model.nextFeedingTime,
                Remaining = __instance.model.remainingFeedOperations
            }.Send();
        }
    }
}
