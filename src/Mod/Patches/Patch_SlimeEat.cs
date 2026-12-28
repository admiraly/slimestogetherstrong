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
            var netActor = NetworkActor.Of(slime);
            if (netActor == null) return true;
            return netActor.IsLocal || (netActor.Owner == 0 && Globals.IsServer);
        }

        /// True when the slime can use up this food here. Food of another player is asked for, so the next bite gets it.
        internal static bool MayEat(SlimeEat slime, GameObject food)
        {
            return MaySimulate(slime) && (!Globals.IsMultiplayer || Globals.HandlePacket || food == null || NetworkActor.Claim(food));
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

        static void Postfix(SlimeEat __instance, GameObject obj, bool __result)
        {
            if (__result) SlimeEatAuthority.MayEat(__instance, obj); // asks for the food in time for the end of the bite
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

        static void Postfix(SlimeEat __instance, GameObject obj, bool __result)
        {
            if (__result) SlimeEatAuthority.MayEat(__instance, obj); // asks for the food in time for the end of the bite
        }
    }

    [HarmonyPatch(typeof(SlimeEat), "EatImmediate")]
    class SlimeEat_EatImmediate
    {
        static bool Prefix(SlimeEat __instance, GameObject target) => SlimeEatAuthority.MayEat(__instance, target);
    }

    /// <summary>The food or the slime may have gone to another player since the bite began. Then nothing is eaten.</summary>
    [HarmonyPatch(typeof(SlimeEat), "FinishChomp")]
    class SlimeEat_FinishChomp
    {
        static bool Prefix(SlimeEat __instance, GameObject chomping) => SlimeEatAuthority.MayEat(__instance, chomping);
    }

    /// <summary>Food that a slime catches in the air counts for an achievement. The slime may be another game's, and there the food only looks thrown if it's told.</summary>
    [HarmonyPatch(typeof(Vacuumable), "Launch")]
    class Vacuumable_Launch
    {
        static void Postfix(Vacuumable __instance, Vacuumable.LaunchSource source)
        {
            if (source == Vacuumable.LaunchSource.PLAYER && Identifiable.IsFood(Identifiable.GetId(__instance.gameObject))) SlimeMoods.Send(__instance, PacketActorFX.FXType.Thrown, true);
        }
    }

    [HarmonyPatch(typeof(Chomper), "StartChomp")]
    class Chomper_StartChomp_Thrown
    {
        private const float FlightSeconds = 3; // that something thrown is in the air at most

        static void Postfix(Chomper __instance, GameObject other)
        {
            if (!Globals.IsMultiplayer || __instance.metadata == null || other == null) return;

            var food = other.GetComponent<NetworkActor>();
            if (food != null && Time.time < food.ThrownAt + FlightSeconds) __instance.metadata.isLaunched = true;
        }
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