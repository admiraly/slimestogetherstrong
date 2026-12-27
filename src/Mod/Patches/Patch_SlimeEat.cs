using HarmonyLib;
using SRMultiplayer.Networking;
using SRMultiplayer.Packets;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace SRMultiplayer.Patches
{
    /// <summary>
    /// calm-coop fix for "slimes sometimes don't produce plorts".
    /// Upstream gated only Produce (2 s after eating) on ownership, while any peer's copy of the slime
    /// could eat and destroy the food. When a non-owner's copy ate, the food vanished everywhere and
    /// nobody produced. Now only the copy that may simulate the slime can start eating, and the
    /// decision to produce is latched at eat time so an ownership change during digestion can't lose it.
    /// </summary>
    internal static class SlimeEatAuthority
    {
        /// True when this peer should run eating for the slime: we own it, or nobody does and we are the host.
        internal static bool MaySimulate(Component slime)
        {
            if (!Globals.IsMultiplayer || Globals.HandlePacket) return true;
            var netActor = slime.GetComponent<NetworkActor>();
            if (netActor == null) return true;
            return netActor.IsLocal || (netActor.Owner == 0 && Globals.IsServer);
        }
    }

    [HarmonyPatch(typeof(SlimeEat), "MaybeSpinAndChomp")]
    class SlimeEat_MaybeSpinAndChomp
    {
        static bool Prefix(SlimeEat __instance, ref bool __result)
        {
            if (SlimeEatAuthority.MaySimulate(__instance)) return true;
            __result = false;
            return false;
        }
    }

    [HarmonyPatch(typeof(SlimeEat), "MaybeChomp")]
    class SlimeEat_MaybeChomp
    {
        static bool Prefix(SlimeEat __instance, ref bool __result)
        {
            if (SlimeEatAuthority.MaySimulate(__instance)) return true;
            __result = false;
            return false;
        }
    }

    [HarmonyPatch(typeof(SlimeEat), "EatImmediate")]
    class SlimeEat_EatImmediate
    {
        static bool Prefix(SlimeEat __instance) => SlimeEatAuthority.MaySimulate(__instance);
    }

    [HarmonyPatch(typeof(SlimeEat))]
    [HarmonyPatch("Produce")]
    class SlimeEat_Produce
    {
        static bool Prefix(SlimeEat __instance, int count)
        {
            if (!Globals.IsMultiplayer || Globals.HandlePacket) return true;

            var netActor = __instance.GetComponent<NetworkActor>();
            if (netActor == null) return true;
            bool owed = netActor.OwedProduces > 0;
            if (owed) netActor.OwedProduces--;
            if (owed || netActor.IsLocal)
            {
                new PacketActorFX()
                {
                    ID = netActor.ID,
                    Type = (byte)PacketActorFX.FXType.SlimeProduceFX,
                    Count = count
                }.Send();
                return true;
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(SlimeEat))]
    [HarmonyPatch("EatAndProduce")]
    class SlimeEat_EatAndProduce
    {
        static void Prefix(SlimeEat __instance, GameObject target, SlimeDiet.EatMapEntry em, bool immediateMode, bool skipDelays, bool skipProduction)
        {
            if (!Globals.IsMultiplayer || Globals.HandlePacket) return;

            var netActor = __instance.GetComponent<NetworkActor>();
            if (netActor != null && SlimeEatAuthority.MaySimulate(__instance))
            {
                // Latch "this peer produces" now, while we know we were allowed to eat.
                if (!skipProduction) netActor.OwedProduces++;
                if (!immediateMode)
                {
                    new PacketActorFX()
                    {
                        ID = netActor.ID,
                        Type = em.isFavorite ? (byte)PacketActorFX.FXType.SlimeEatFavoriteFX : (byte)PacketActorFX.FXType.SlimeEatFX,
                    }.Send();
                }
            }
        }
    }

    [HarmonyPatch(typeof(SlimeEat))]
    [HarmonyPatch("EatAndTransform")]
    class SlimeEat_EatAndTransform
    {
        static void Prefix(SlimeEat __instance, GameObject target, SlimeDiet.EatMapEntry em, bool immediateMode)
        {
            if (!Globals.IsMultiplayer || Globals.HandlePacket) return;

            var netActor = __instance.GetComponent<NetworkActor>();
            if (netActor != null && SlimeEatAuthority.MaySimulate(__instance))
            {
                if (!immediateMode)
                {
                    new PacketActorFX()
                    {
                        ID = netActor.ID,
                        Type = (byte)PacketActorFX.FXType.SlimeTransformFX,
                    }.Send();
                }
            }
        }
    }
}