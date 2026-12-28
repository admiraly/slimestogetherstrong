using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Assets.Script.Util.Extensions;
using SRMultiplayer.Networking;
using UnityEngine;

namespace SRMultiplayer.Ai
{
    /// <summary>Fetching and carrying, which most of the AI player's jobs are made of.</summary>
    internal static class Errands
    {
        public const string SellPlorts = "sell"; // instead of storing them

        private static bool s_Sells;
        private static readonly HashSet<Identifiable.Id> s_NoRoomFor = new HashSet<Identifiable.Id>(Identifiable.idComparer), s_NotRefined = new HashSet<Identifiable.Id>(Identifiable.idComparer),
            s_RefineryFullOf = new HashSet<Identifiable.Id>(Identifiable.idComparer), s_NoFoodFor = new HashSet<Identifiable.Id>(Identifiable.idComparer);
        private static readonly HashSet<string> s_NoWayTo = new HashSet<string>();
        private static readonly HashSet<int> s_GivenUp = new HashSet<int>(); // actors that it couldn't get: it doesn't go back and forth between them
        private const int Failures = 3; // at putting away the same things

        /// <summary>Whether there was anything to do since it began.</summary>
        public static bool HasWorked { get; private set; }

        /// <param name="sells">Whether it sells the plorts instead of storing them.</param>
        internal static void Begin(bool sells)
        {
            Ranch.Learn();
            s_Sells = sells;
            HasWorked = false;
            s_NoRoomFor.Clear();
            s_NotRefined.Clear();
            s_RefineryFullOf.Clear();
            s_NoFoodFor.Clear();
            s_NoWayTo.Clear();
            s_GivenUp.Clear();
        }

        internal static void Say(string doing)
        {
            HasWorked = true;
            AiPlayer.Say(doing);
        }

        internal static void NoFoodFor(Identifiable.Id slime) => s_NoFoodFor.Add(slime);

        internal static void NoWayTo(string place) => s_NoWayTo.Add(place);

        /// <summary>What went wrong since it began, or null.</summary>
        internal static string Problems()
        {
            var problems = new List<string>();
            if (s_NoRoomFor.Count > 0) problems.Add($"No room in the silos for {Names(s_NoRoomFor)}");
            if (s_NotRefined.Count > 0) problems.Add($"No refinery for {Names(s_NotRefined)}");
            if (s_RefineryFullOf.Count > 0) problems.Add($"The refinery is full of {Names(s_RefineryFullOf)}");
            if (s_NoFoodFor.Count > 0) problems.Add($"No food in the silos for {Names(s_NoFoodFor)}");
            if (s_NoWayTo.Count > 0) problems.Add($"I couldn't get to {string.Join(", ", s_NoWayTo)}");
            return problems.Count == 0 ? null : string.Join(". ", problems);
        }

        // As many as everyone's menu has room for
        private static string Names(ICollection<Identifiable.Id> ids) => ids.Count <= 2 ? string.Join(" and ", ids.Select(id => Identifiable.GetName(id))) : $"{Identifiable.GetName(ids.First())} and {ids.Count - 1} others";

        /// <summary>Does something at this place, however far away it is. If it fails it leaves the place alone for a while.</summary>
        internal static IEnumerator At(Component place, Func<IEnumerator> work)
        {
            // Null: someone has removed it meanwhile
            var ends = new HashSet<Ways.Spot>();
            bool isThere = true;
            if (place != null && Ranch.IsFar(place))
            {
                yield return GoTo(place, ends);
                isThere = Body.Arrived;
            }
            if (place != null && isThere) yield return work();
            if (place != null && isThere && !Body.Arrived && !Hands.Done)
            {
                yield return GoTo(place, ends);
                if (place != null && Body.Arrived) yield return work();
            }
            Worked = isThere && Hands.Done;
            if (place == null || Worked) yield break;
            SRMP.Log($"Failed at {place.name} {place.transform.position}: arrived={Body.Arrived}, at {Body.Position}, carrying {string.Join(", ", Hands.Carried)}", "AI");
            Surroundings.Avoid(place.gameObject);
        }

        /// <summary>Whether what it last did somewhere went well.</summary>
        private static bool Worked { get; set; }

        private static IEnumerator GoTo(Component place, ICollection<Ways.Spot> notBy = null) => Travel.To(place.transform.position, Ranch.RegionOf(place).setId, notBy);

        /// <summary>Goes back to a plot if its part of the ranch has fallen asleep meanwhile: nothing on it could be seen then.</summary>
        internal static IEnumerator Return(Component plot)
        {
            if (plot == null || !Ranch.RegionOf(plot).Hibernated) yield break;
            string where = Ranch.NameOf(plot.GetComponentInParent<DroneNetwork>(true));
            yield return GoTo(plot);
            if (!Body.Arrived) NoWayTo(where);
        }

        /// <summary>What the players would rather keep than feed to anyone.</summary>
        internal static bool IsRare(Identifiable.Id food) => food == Identifiable.Id.GINGER_VEGGIE || food == Identifiable.Id.KOOKADOBA_FRUIT;

        /// <summary>Takes these, wherever in the world they are, and carries them away as often as it takes.</summary>
        /// <param name="wanted">How many more it should bring together in its vacpack, or null for all there are.</param>
        internal static IEnumerator Gather(string doing, Func<IEnumerable<NetworkActor>> find, Func<int> wanted = null)
        {
            IEnumerable<NetworkActor> Things()
            {
                var all = find().ToList();
                s_GivenUp.UnionWith(all.Where(thing => Surroundings.IsAvoided(thing.gameObject)).Select(thing => thing.ID));
                return all.Where(thing => !s_GivenUp.Contains(thing.ID) && IsFree(thing));
            }
            int Wanted() => wanted == null ? int.MaxValue : wanted();
            while (Wanted() > 0)
            {
                NetworkActor Next() => Surroundings.Nearest(Things().Where(thing => Hands.HasRoomFor((Identifiable.Id)thing.Ident)));
                var next = Next();
                if (next == null)
                {
                    var rest = Surroundings.Nearest(Things());
                    if (rest == null) yield break;
                    yield return Deliver();
                    next = rest != null && Hands.HasRoomFor((Identifiable.Id)rest.Ident) ? rest : Next(); // where it was may have fallen asleep
                    if (next == null) yield break; // no place for the rest
                }
                Say(doing);
                if (Ranch.IsFar(next))
                {
                    yield return Travel.To(next.transform.position, Ranch.RegionSetOf(next));
                    if (next == null) continue; // it was gone when it got there
                    if (Ranch.IsFar(next))
                    {
                        Surroundings.Avoid(next.gameObject);
                        continue;
                    }
                }
                yield return Hands.TakeAll(() => Things().Where(thing => !Ranch.IsFar(thing)), Wanted);
            }
        }

        // What just slipped out of the vacpack can't be taken for a moment, but it is still there to take
        internal static bool IsFree(NetworkActor actor) =>
            actor != null && !actor.IsUsedUp && actor.TryGetComponent(out Vacuumable item) && (item.enabled || !actor.gameObject.activeInHierarchy) && !item.isCaptive() && !item.isHeld() && DroneNetwork.IsResourceReady(actor.gameObject);

        /// <summary>Empties what collects things by itself.</summary>
        internal static IEnumerator Empty(string doing, IEnumerable<DroneNetwork.StorageMetadata> collectors)
        {
            foreach (var collector in collectors)
            {
                while (collector.catcher != null && collector.count > 0 && !Surroundings.IsAvoided(collector.catcher.gameObject))
                {
                    if (!Hands.HasRoomFor(collector.id))
                    {
                        yield return Deliver();
                        if (!Hands.HasRoomFor(collector.id)) break;
                    }
                    Say(doing);
                    yield return At(collector.catcher, () => Hands.TakeOut(collector.id, Mathf.Min(collector.count, Hands.RoomFor(collector.id)), collector));
                }
            }
        }

        /// <summary>Sells the plorts it carries, if that's wanted, and puts everything else into the silos, or the refinery if it's for building.</summary>
        internal static IEnumerator Deliver()
        {
            if (s_Sells)
            {
                foreach (var id in Hands.Carried.Where(IsForSale).Distinct().ToList())
                {
                    int failures = 0;
                    for (var market = Ranch.Market; market != null && Hands.Ammo.GetCount(id) > 0 && failures < Failures; market = Ranch.Market)
                    {
                        AiPlayer.Say($"Selling {Identifiable.GetName(id)}");
                        var to = market;
                        yield return At(market, () => Hands.Sell(id, Hands.Ammo.GetCount(id), to));
                        if (!Worked) failures++;
                    }
                }
            }
            foreach (var id in Hands.Carried.Where(Identifiable.IsCraft).Distinct().ToList())
            {
                int Space() => SRSingleton<SceneContext>.Instance.GadgetDirector.GetRefinerySpaceAvailable(id);
                var refinery = Ranch.Refinery;
                for (int failures = 0; refinery != null && Space() > 0 && Hands.Ammo.GetCount(id) > 0 && failures < Failures; refinery = Ranch.Refinery)
                {
                    AiPlayer.Say($"Refining {Identifiable.GetName(id)}");
                    var into = refinery;
                    yield return At(refinery, () => Hands.Refine(id, Mathf.Min(Hands.Ammo.GetCount(id), Space()), into));
                    if (!Worked) failures++;
                }
                if (Hands.Ammo.GetCount(id) > 0) (refinery != null && Space() <= 0 ? s_RefineryFullOf : s_NotRefined).Add(id);
            }
            foreach (var id in Hands.Carried.Where(id => !Identifiable.IsCraft(id)).Distinct().ToList())
            {
                int failures = 0;
                for (var slot = Ranch.RoomFor(id); slot != null && Hands.Ammo.GetCount(id) > 0 && failures < Failures; slot = Ranch.RoomFor(id))
                {
                    AiPlayer.Say($"Storing {Identifiable.GetName(id)}");
                    var into = slot;
                    yield return At(slot.catcher, () => Hands.Put(id, Mathf.Min(Hands.Ammo.GetCount(id), into.GetAvailableSpace(id)), into));
                    if (!Worked) failures++;
                }
                if (Hands.Ammo.GetCount(id) > 0) s_NoRoomFor.Add(id);
            }
        }

        // Gold plorts are the one kind that the players may well want to keep
        private static bool IsForSale(Identifiable.Id id) =>
            Identifiable.IsPlort(id) && id != Identifiable.Id.GOLD_PLORT && SRSingleton<SceneContext>.Instance.EconomyDirector.GetCurrValue(id).HasValue && !SRSingleton<SceneContext>.Instance.EconomyDirector.IsMarketShutdown();

        /// <summary>Takes some of these out of the silos, up to this many in its vacpack.</summary>
        internal static IEnumerator Fetch(Identifiable.Id id, int count)
        {
            if (Hands.Ammo.GetCount(id) >= count) yield break;
            if (!Hands.HasRoomFor(id) && Hands.Ammo.GetCount(id) == 0) yield return Deliver();
            for (var slot = Ranch.StockOf(id); slot != null && Hands.Ammo.GetCount(id) < count && Hands.HasRoomFor(id); slot = Ranch.StockOf(id))
            {
                var from = slot;
                yield return At(slot.catcher, () => Hands.TakeOut(id, Mathf.Min(count - Hands.Ammo.GetCount(id), from.count), from));
            }
        }
    }
}
