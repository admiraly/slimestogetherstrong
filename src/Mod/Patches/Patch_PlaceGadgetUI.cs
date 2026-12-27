using HarmonyLib;
using SRMultiplayer.Packets;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace SRMultiplayer.Patches
{
    [HarmonyPatch(typeof(PlaceGadgetUI))]
    [HarmonyPatch("Place")]
    class PlaceGadgetUI_Place
    {
        /// <summary>A guest asks the host to place it: another player may be using the same site, or the last gadget of the kind, at the same moment.</summary>
        static bool Prefix(PlaceGadgetUI __instance, Gadget.Id id)
        {
            if (!Globals.IsClient) return true;

            var toPlayer = SRSingleton<SceneContext>.Instance.Player.transform.position - __instance.site.transform.position;
            Announce(__instance.site, id, Quaternion.LookRotation(new Vector3(toPlayer.x, 0, toPlayer.z), Vector3.up).eulerAngles.y);
            __instance.PlayPurchaseCue();
            __instance.Close();
            return false;
        }

        static void Postfix(PlaceGadgetUI __instance, Gadget.Id id)
        {
            if (Globals.IsServer) Announce(__instance.site, id, __instance.site.attached.transform.eulerAngles.y);
        }

        static void Announce(GadgetSite site, Gadget.Id id, float rotation)
        {
            new PacketGadgetSpawn()
            {
                ID = site.id,
                Ident = (ushort)id,
                Rotation = rotation
            }.Send();
        }
    }

    [HarmonyPatch(typeof(PlaceGadgetUI))]
    [HarmonyPatch("PickUp")]
    class PlaceGadgetUI_PickUp
    {
        /// <summary>A guest asks the host here too: when two players pick up the same gadget, there is still only one.</summary>
        static bool Prefix(PlaceGadgetUI __instance)
        {
            var site = __instance.site;
            if (!Globals.IsClient || !site.HasAttached() || site.DestroysOnRemoval() || site.DestroysLinkedPairOnRemoval()) return true; // the game says why not

            new PacketGadgetPickUp() { ID = site.id, Ident = (ushort)site.GetAttachedId() }.Send();
            __instance.Play(SRSingleton<GameContext>.Instance.UITemplates.removeGadgetCue);
            __instance.purchaseUI.PlayPurchaseFX();
            return false;
        }
    }
}
