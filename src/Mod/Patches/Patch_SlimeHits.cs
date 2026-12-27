using HarmonyLib;
using SRMultiplayer.Networking;
using SRMultiplayer.Packets;
using System.Collections.Generic;
using UnityEngine;

namespace SRMultiplayer.Patches
{
    /// <summary>
    /// A gold slime drops plorts and a lucky slime coins when an item hits it, and both run away. Each game tells the others which item hit
    /// one, because where it is drawn differs a little. The game that simulates the slime reacts, once to each item, whoever saw it first.
    /// They also run away from a player who comes near, and that only the player's own game notices.
    /// </summary>
    static class SlimeHits
    {
        internal static void Send(Component slime, GameObject item)
        {
            if (!Globals.IsMultiplayer || Globals.HandlePacket) return;

            var netItem = item.GetComponent<NetworkActor>();
            if (netItem != null) Send(slime, netItem.ID);
        }

        internal static void SendNear(Component slime)
        {
            if (!SlimeEffects.SimulatedHere(slime)) Send(slime, 0);
        }

        static void Send(Component slime, int item)
        {
            var netSlime = slime.GetComponent<NetworkActor>();
            if (netSlime == null) return;

            new PacketActorHit()
            {
                ID = netSlime.ID,
                Item = item,
                Player = Globals.LocalID
            }.Send();
        }

        internal static void Receive(PacketActorHit packet)
        {
            if (!Globals.Actors.TryGetValue(packet.ID, out var slime) || !Globals.Players.TryGetValue(packet.Player, out var player)) return;

            if (packet.Item == 0)
            {
                if (SlimeEffects.SimulatedHere(slime)) RunFrom(slime, player.PlayerObj);
                return;
            }
            if (!Globals.Actors.TryGetValue(packet.Item, out var item)) return;

            var ident = (Identifiable.Id)item.Ident;
            var gold = slime.GetComponent<GoldSlimeProducePlorts>();
            if (gold != null && gold.IdentCausesPlorts(ident) && IsNew(slime, gold.colliders, item))
            {
                Globals.Announce(gold.ProducePlort);
                slime.GetComponent<GoldSlimeFlee>()?.StartFleeing(player.PlayerObj);
            }
            var lucky = slime.GetComponent<LuckySlimeProduceCoins>();
            if (lucky != null && Identifiable.IsAnimal(ident) && IsNew(slime, lucky.colliders, item))
            {
                Globals.Announce(() => lucky.ProduceCoins(item.gameObject));
                slime.GetComponent<LuckySlimeFlee>()?.StartFleeing(player.PlayerObj);
            }
        }

        static void RunFrom(NetworkActor slime, GameObject player)
        {
            var gold = slime.GetComponent<GoldSlimeFlee>();
            if (gold != null && !gold.IsFleeing()) gold.StartFleeing(player);
            var lucky = slime.GetComponent<LuckySlimeFlee>();
            if (lucky != null && !IsFleeing(lucky)) lucky.Flee(player, false);
        }

        internal static bool IsFleeing(LuckySlimeFlee slime) => slime.fleeProximityDisappearTime.HasValue || slime.fleeTriggeredDisappearTime.HasValue;

        static bool IsNew(NetworkActor slime, HashSet<GameObject> hits, NetworkActor item) => hits.Add(item.gameObject) && SlimeEffects.SimulatedHere(slime);
    }

    [HarmonyPatch(typeof(GoldSlimeProducePlorts), "ProcessCollisionEnter")]
    class GoldSlimeProducePlorts_ProcessCollisionEnter
    {
        static void Prefix(GoldSlimeProducePlorts __instance, out int __state) => __state = __instance.colliders.Count;

        static void Postfix(GoldSlimeProducePlorts __instance, Collision collision, int __state)
        {
            if (__instance.colliders.Count > __state) SlimeHits.Send(__instance, collision.gameObject);
        }
    }

    /// <summary>The jump and the sparks show at once in the thrower's game too, but the plorts come from the one that simulates the slime.</summary>
    [HarmonyPatch(typeof(GoldSlimeProducePlorts), "ProduceAt")]
    class GoldSlimeProducePlorts_ProduceAt
    {
        static bool Prefix(GoldSlimeProducePlorts __instance) => SlimeEffects.SimulatedHere(__instance);
    }

    [HarmonyPatch(typeof(LuckySlimeProduceCoins), "ProcessCollisionEnter")]
    class LuckySlimeProduceCoins_ProcessCollisionEnter
    {
        static void Prefix(LuckySlimeProduceCoins __instance, out int __state) => __state = __instance.colliders.Count;

        static void Postfix(LuckySlimeProduceCoins __instance, Collision collision, int __state)
        {
            if (__instance.colliders.Count > __state) SlimeHits.Send(__instance, collision.gameObject);
        }
    }

    [HarmonyPatch(typeof(GoldSlimeFlee), "OnTriggerEnter")]
    class GoldSlimeFlee_OnTriggerEnter
    {
        static void Prefix(GoldSlimeFlee __instance, out bool __state) => __state = __instance.IsFleeing();

        static void Postfix(GoldSlimeFlee __instance, bool __state)
        {
            if (!__state && __instance.IsFleeing()) SlimeHits.SendNear(__instance);
        }
    }

    [HarmonyPatch(typeof(LuckySlimeFlee), "OnTriggerEnter")]
    class LuckySlimeFlee_OnTriggerEnter
    {
        static void Prefix(LuckySlimeFlee __instance, out bool __state) => __state = SlimeHits.IsFleeing(__instance);

        static void Postfix(LuckySlimeFlee __instance, bool __state)
        {
            if (!__state && SlimeHits.IsFleeing(__instance)) SlimeHits.SendNear(__instance);
        }
    }
}
