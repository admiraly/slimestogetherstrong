using HarmonyLib;
using MonomiPark.SlimeRancher.DataModel;
using SRMultiplayer.Networking;
using SRMultiplayer.Packets;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace SRMultiplayer.Patches
{
    [HarmonyPatch(typeof(GordoSnare))]
    [HarmonyPatch("OnTriggerEnter")]
    class GordoSnare_OnTriggerEnter
    {
        static bool Prefix(GordoSnare __instance, Collider col)
        {
            if (!Globals.IsMultiplayer || Globals.HandlePacket) return true;

            var netActor = col.GetComponent<NetworkActor>();
            return (netActor != null && netActor.IsLocal);
        }
    }

    /// <summary>Which gordo comes is random, so the host picks it for everyone.</summary>
    [HarmonyPatch(typeof(GordoSnare))]
    [HarmonyPatch("SnareGordo", new Type[0])]
    class GordoSnare_SnareGordoForBait
    {
        static bool Prefix(GordoSnare __instance)
        {
            if (!Globals.IsClient) return true;

            new PacketGadgetSnareGordo()
            {
                ID = __instance.GetComponentInParent<GadgetSite>(true).id
            }.Send();
            return false;
        }
    }

    [HarmonyPatch(typeof(GordoSnare))]
    [HarmonyPatch("SnareGordo", new Type[] { typeof(Identifiable.Id) })]
    class GordoSnare_SnareGordo
    {
        static void Prefix(GordoSnare __instance, Identifiable.Id id)
        {
            if (!Globals.IsMultiplayer || Globals.HandlePacket) return;

            new PacketGadgetSnareGordo()
            {
                ID = __instance.GetComponentInParent<GadgetSite>(true).id, // the night fills snares in areas that aren't loaded, too
                Ident = (ushort)id
            }.Send();
        }

        static void Postfix(GordoSnare __instance)
        {
            var gordo = __instance.GetComponentInChildren<GordoEat>(true);
            if (gordo != null)
            {
                var netGordo = gordo.gameObject.GetOrAddComponent<NetworkGordo>();
                netGordo.Gordo = gordo;
                netGordo.Region = __instance.GetComponentInParent<NetworkRegion>(true);

                Globals.Gordos[netGordo.ID] = netGordo;
            }
        }
    }

    [HarmonyPatch(typeof(GordoSnare))]
    [HarmonyPatch("AttachBait", new Type[] { typeof(Identifiable.Id) })]
    class GordoSnare_AttachBait
    {
        static void Prefix(GordoSnare __instance, Identifiable.Id id)
        {
            if (!Globals.IsMultiplayer || Globals.HandlePacket) return;

            new PacketGadgetSnareAttach()
            {
                ID = __instance.gameObject.GetComponentInParent<GadgetSite>().id,
                Ident = (ushort)id
            }.Send();
        }
    }
}