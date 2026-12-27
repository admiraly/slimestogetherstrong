using HarmonyLib;
using SRMultiplayer.Networking;
using SRMultiplayer.Packets;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace SRMultiplayer.Patches
{
    /// <summary>
    /// The game bursts a gordo in a coroutine on the gordo, which dies with the rewards when the player leaves the area.
    /// Another player can still be there and the host may never have been, so run it on the region, which stays active.
    /// This has to be patched before MaybeEat, or the patched MaybeEat has the original compiled into it.
    /// </summary>
    [HarmonyPatch(typeof(GordoEat))]
    [HarmonyPatch("ReachedTarget")]
    class GordoEat_ReachedTarget
    {
        static void Postfix(GordoEat __instance, ref IEnumerator __result)
        {
            if (!Globals.IsMultiplayer) return;

            __instance.GetComponent<NetworkGordo>().Region.StartCoroutine(Burst(__instance, __result));
            __result = Enumerable.Empty<object>().GetEnumerator();
        }

        static IEnumerator Burst(GordoEat gordo, IEnumerator burst)
        {
            while (gordo != null && burst.MoveNext()) // a snare can be removed meanwhile, with its gordo
            {
                yield return burst.Current;
            }
        }
    }

    [HarmonyPatch(typeof(GordoEat))]
    [HarmonyPatch("MaybeEat")]
    class GordoEat_MaybeEat
    {
        static bool Prefix(GordoEat __instance, ref bool __result, Collider col)
        {
            if (!Globals.IsMultiplayer || Globals.HandlePacket) return true;

            var netActor = col.GetComponent<NetworkActor>();
            // The food's owner simulates the eat (and announces it). Food nobody owns is eaten by the host,
            // as for slimes (SlimeEatAuthority), so it can't sit uneaten forever.
            if (netActor != null && (netActor.IsLocal || (netActor.Owner == 0 && Globals.IsServer)))
            {
                return true;
            }
            __result = false;
            return false;
        }

        static void Postfix(GordoEat __instance, ref bool __result, Collider col)
        {
            if (!Globals.IsMultiplayer || Globals.HandlePacket) return;

            if(__result)
            {
                Identifiable component = col.GetComponent<Identifiable>();
                List<SlimeDiet.EatMapEntry> eatMap = __instance.slimeDefinition.Diet.EatMap;
                for (int i = 0; i < eatMap.Count; i++)
                {
                    SlimeDiet.EatMapEntry eatMapEntry = eatMap[i];
                    if (eatMapEntry.eats == component.id)
                    {
                        new PacketGordoEat()
                        {
                            ID = __instance.GetComponent<NetworkGordo>().ID,
                            Position = col.transform.position,
                            Rotation = col.transform.localRotation,
                            Count = eatMapEntry.NumToProduce(),
                            Favorite = eatMapEntry.isFavorite
                        }.Send();
                        return;
                    }
                }
            }
        }
    }

    /// <summary>The host alone gives the rewards, so they can't be given twice. Guests only see the gordo burst.</summary>
    [HarmonyPatch(typeof(GordoEat))]
    [HarmonyPatch("ImmediateReachedTarget")]
    class GordoEat_ImmediateReachedTarget
    {
        static bool Prefix(GordoEat __instance)
        {
            if (Globals.IsServer)
            {
                // A snared gordo sets this up when the host first comes near it, which may not have happened yet.
                __instance.rewards = __instance.GetComponent<GordoRewardsBase>();
                __instance.rewards.SetupActiveRewards();
            }
            if (!Globals.IsClient) return true;

            __instance.GetComponent<NetworkGordo>().ShowRewards();
            __instance.gameObject.SetActive(false);
            __instance.SetEatenCount(-1);
            return false;
        }

        static void Postfix(GordoEat __instance)
        {
            if (!Globals.IsServer) return;

            // The game doesn't find the snare of a gordo that burst in an area the host isn't in.
            var site = __instance.GetComponentInParent<GadgetSite>(true);
            if (site != null && site.HasAttached())
            {
                site.DestroyAttached();
            }
        }
    }
}