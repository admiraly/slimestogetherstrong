using System.Collections;
using System.Collections.Generic;
using System.Linq;
using SRMultiplayer.Networking;
using SRMultiplayer.Packets;
using UnityEngine;

namespace SRMultiplayer.Ai
{
    /// <summary>What the AI player can be asked for, step by step.</summary>
    public static class Tasks
    {
        private const float FollowFrom = 6;
        internal const float FollowTo = 3.5f; // metres from the player it follows
        private const float LooksAround = 20; // for things to pick up and Tarrs, around that player
        private const float TooFar = 30; // it drops what it does and catches up
        private const float Moved = 25; // metres: then the way there may be another one
        private const int Ends = 2; // of ways from which it couldn't walk up to a player

        private static SceneContext Scene => SRSingleton<SceneContext>.Instance;

        /// <summary>The steps of what was asked for, or null for standing still.</summary>
        internal static IEnumerator For(PacketAiOrder order)
        {
            switch ((Order)order.Order)
            {
                case Order.Follow: return Follow(order.Player);
                case Order.Come: return Come(order.Player);
                case Order.GoHome: return GoHome();
                case Order.Feed:
                    var corrals = order.Where.Length == 0 ? null : order.Where.Split(',');
                    return RanchTasks.Once(area => RanchTasks.Feed(area, corrals), (plot, type) => type == LandPlot.Id.CORRAL && (corrals == null || corrals.Contains(plot)), false, "The slimes have all they need");
                case Order.Plorts: return RanchTasks.Once(RanchTasks.Plorts, RanchTasks.IsUsed, order.Where == Errands.SellPlorts, "There are no plorts to collect");
                case Order.RunRanch: return RanchTasks.Run(order.Where == Errands.SellPlorts);
                case Order.ClearUp: return RanchTasks.Once(RanchTasks.ClearUp, RanchTasks.IsUsed, order.Where == Errands.SellPlorts, "There is nothing to clear up");
                case Order.Harvest: return RanchTasks.Once(RanchTasks.Harvest, (plot, type) => type == LandPlot.Id.GARDEN, false, "Nothing is ripe in the gardens");
                case Order.Chickens: return RanchTasks.Once(RanchTasks.Chickens, (plot, type) => type == LandPlot.Id.COOP, false, "There are no extra chickens");
                case Order.Bring: return WildTasks.Bring(order.Player, (Identifiable.Id)order.Item, order.Count);
                case Order.FeedGordo: return WildTasks.FeedGordo(order.Where);
                case Order.Collect: return WildTasks.Collect((ZoneDirector.Zone)order.Count, order.Where == Errands.SellPlorts);
                default: return null;
            }
        }

        /// <summary>That player, or null if they have left. Then the AI player itself may have their number.</summary>
        internal static NetworkPlayer Find(byte id) => Globals.Players.TryGetValue(id, out var player) && player != null && !player.IsLocal && player.HasLoaded && player.PlayerObj != null ? player : null;

        private static float DistanceTo(NetworkPlayer player) =>
            player.CurrentRegionSet == Scene.PlayerState.model.currRegionSetId ? Body.DistanceTo(player.transform.position) : float.PositiveInfinity;

        private static IEnumerator Come(byte id)
        {
            var player = Find(id);
            if (player != null) AiPlayer.Say($"Coming to {player.Username}");
            yield return GoTo(id, FollowTo);
            if (!Body.Arrived) AiPlayer.Conclusion = "The player who called me has left";
        }

        private static IEnumerator GoHome()
        {
            AiPlayer.Say("Going home");
            yield return Body.Teleport(null);
            if (!Body.Arrived) AiPlayer.Conclusion = Features.Teleport.Obstacle(null) ?? "I couldn't get home";
        }

        /// <summary>Goes to a player, however long it takes. Not arrived: they left.</summary>
        internal static IEnumerator GoTo(byte id, float within)
        {
            var ends = new HashSet<Ways.Spot>(); // from where it couldn't walk up to them
            for (int failures = 0; Find(id) != null;)
            {
                var player = Find(id);
                var place = player.transform.position;
                var set = player.CurrentRegionSet;
                bool HasLeft() => Find(id) == null || Find(id).CurrentRegionSet != set || Vector3.Distance(Find(id).transform.position, place) > Moved;
                bool isFar = DistanceTo(player) > Ranch.Far;
                if (!isFar && failures < 2)
                {
                    yield return Body.WalkTo(() => Find(id) != null ? Find(id).transform.position : Body.Position, within, () => Find(id) == null || DistanceTo(Find(id)) > Ranch.Far);
                    if (Body.Arrived) yield break;
                    failures++;
                    yield return 0.5f;
                    continue;
                }
                if (isFar) ends.Clear();
                failures = 0;
                if (ends.Count >= Ends && Features.Teleport.Obstacle(id) == null) // they are where one can't walk to
                {
                    ends.Clear();
                    yield return Body.Teleport(id);
                    if (!Body.Arrived) yield return 2f;
                    continue;
                }
                yield return Travel.To(place, set, isFar ? null : ends, HasLeft);
                if (Body.Arrived || HasLeft()) continue;
                AiPlayer.Say($"{Features.Teleport.Obstacle(id) ?? $"I can't get to {Find(id).Username}"}, so I wait here");
                ends.Clear();
                yield return 2f;
            }
            Body.GiveUp();
        }

        /// <summary>Stays with a player, picks up what lies around them and keeps Tarrs away with water.</summary>
        private static IEnumerator Follow(byte id)
        {
            for (; ; )
            {
                var leader = Find(id);
                if (leader == null)
                {
                    AiPlayer.Conclusion = "The player I followed has left";
                    yield break;
                }
                bool TooFarBehind() => Find(id) == null || DistanceTo(Find(id)) > TooFar;
                string following = $"Following {leader.Username}";
                float distance = DistanceTo(leader);
                var place = leader.transform.position;

                var tarr = distance > TooFar || Hands.Water == 0 ? null : Surroundings.NearestTarr(place, LooksAround);
                if (tarr != null)
                {
                    AiPlayer.Say("Keeping a Tarr away");
                    yield return Hands.Spray(tarr, TooFarBehind);
                    if (!Body.Arrived && !TooFarBehind()) Surroundings.Avoid(tarr);
                    continue;
                }
                // In the air there is nowhere to go to: it waits for them to land
                if (distance > FollowFrom && (distance > TooFar || Paths.IsAboveGround(place)))
                {
                    AiPlayer.Say(following);
                    yield return GoTo(id, FollowTo);
                    continue;
                }
                var item = distance > TooFar ? null : Surroundings.NearestLoose(place, LooksAround);
                if (item != null)
                {
                    AiPlayer.Say($"Picking up {Surroundings.NameOf(item)}");
                    yield return Hands.Take(item, TooFarBehind);
                    if (!Hands.Done) Surroundings.Avoid(item);
                    continue;
                }
                var water = Hands.Water >= Hands.EnoughWater ? null : Surroundings.NearestWater(place, LooksAround);
                if (water != null)
                {
                    AiPlayer.Say("Getting water");
                    yield return Hands.Fill(water, TooFarBehind);
                    if (!Hands.Done) Surroundings.Avoid(water.gameObject);
                    continue;
                }
                AiPlayer.Say(following);
                Body.LookAt(place + Vector3.up * 1.5f);
                yield return 0.2f;
            }
        }
    }
}
