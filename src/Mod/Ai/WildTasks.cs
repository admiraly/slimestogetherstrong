using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MonomiPark.SlimeRancher.Regions;
using SRMultiplayer.Features;
using SRMultiplayer.Networking;
using UnityEngine;
using static SRMultiplayer.Ai.Errands;

namespace SRMultiplayer.Ai
{
    /// <summary>What the AI player does out in the wild, and what it brings from there.</summary>
    internal static class WildTasks
    {
        public const int MostToBring = 100;

        private const int Portion = 5; // of what it brings, before it looks where the player is now
        private const float Bounces = 40; // metres: farther away nothing gets that it has just shot

        private const int Tries = 4; // to get to a part of the wild
        private const float Elsewhere = 10; // metres between the places where it tries that
        private const float GrowSeconds = 3; // for plants and the places where slimes turn up, once someone is there
        private const float TurnUpSeconds = 8; // more, if what it wants isn't among that: every second something else may turn up
        private const float FromGordo = 7, AroundGordo = 15; // metres from its mouth
        private const float DigestSeconds = 1.5f; // until what was shot at a gordo is eaten, or isn't

        // ---------------------------------------------------------------- bring me some of these

        /// <summary>Fetches these for a player: from the silos if there are any, or else from wherever they lie, grow or live.</summary>
        public static IEnumerator Bring(byte player, Identifiable.Id id, int count)
        {
            string name = Identifiable.GetName(id);
            count = Mathf.Clamp(count, 1, MostToBring);
            if (!Wild.IsPortable(id))
            {
                AiPlayer.Conclusion = $"I can't carry {name}";
                yield break;
            }
            Begin(false);
            var searched = new HashSet<Region>();
            var delivered = new HashSet<int>(); // actors: what it has brought already isn't there to be brought again
            IEnumerable<int> Around() => Surroundings.Near(Body.Position, Bounces).Where(actor => actor.Ident == (int)id).Select(actor => actor.ID);
            int brought = 0;
            while (brought < count)
            {
                Say($"Getting {name}");
                yield return Get(id, count - brought, searched, delivered);
                int has = Mathf.Min(Hands.Ammo.GetCount(id), count - brought);
                if (has == 0) break;
                if (Tasks.Find(player) != null) Say($"Bringing {has} {name} to {Tasks.Find(player).Username}");
                for (int left = has; left > 0; left -= Portion)
                {
                    yield return Tasks.GoTo(player, Tasks.FollowTo);
                    if (!Body.Arrived)
                    {
                        AiPlayer.Conclusion = "The player who wanted this has left";
                        yield break;
                    }
                    int before = Hands.Ammo.GetCount(id);
                    var others = new HashSet<int>(Around());
                    yield return Hands.Shoot(id, Mathf.Min(left, Portion), () => InFrontOf(player));
                    brought += before - Hands.Ammo.GetCount(id);
                    delivered.UnionWith(Around().Where(actor => !others.Contains(actor)));
                    if (!Hands.Done) break;
                }
                if (!Hands.Done) break;
            }
            if (brought >= count) yield break;
            string full = Hands.HasRoomFor(id) ? null : Problems(); // its vacpack is full of what it couldn't put away
            AiPlayer.Conclusion = full ?? (brought == 0 ? $"I found no {name}" : $"I found only {brought} {name}");
        }

        /// <summary>On the ground between that player and the AI player.</summary>
        private static Vector3 InFrontOf(byte player)
        {
            var leader = Tasks.Find(player);
            return leader == null ? Body.Position + Body.Forward : Vector3.Lerp(leader.transform.position, Body.Position, 0.5f) + Vector3.up * 0.3f;
        }

        /// <summary>Fills its vacpack with some of these, up to this many, wherever they are. It goes to each place where new ones may turn up once.</summary>
        /// <param name="except">Actors that it leaves where they are.</param>
        private static IEnumerator Get(Identifiable.Id id, int count, ICollection<Region> searched, ICollection<int> except = null)
        {
            if (!Hands.HasRoomFor(id) && Hands.Ammo.GetCount(id) == 0) yield return Deliver();
            int Wanted() => Mathf.Min(count - Hands.Ammo.GetCount(id), Hands.RoomFor(id));
            IEnumerable<NetworkActor> Loose() => Globals.Actors.Values.Where(actor => actor != null && actor.Ident == (int)id && except?.Contains(actor.ID) != true && Wild.IsFree(actor));
            string doing = $"Getting {Identifiable.GetName(id)}";

            yield return Fetch(id, count);
            yield return Gather(doing, Loose, Wanted);
            while (Wanted() > 0 && Nearest(Wild.Areas.SelectMany(Wild.PartsOf).Where(part => !searched.Contains(part)), part => Wild.SourcesOf(id, part).Select(source => source.transform.position)) is KeyValuePair<Region, List<Vector3>> next)
            {
                searched.Add(next.Key);
                yield return GoAndWait(next.Value, next.Key, () => Loose().Any(thing => !Ranch.IsFar(thing)));
                yield return Gather(doing, Loose, Wanted);
            }
        }

        /// <summary>Of these parts of the wild the one that takes the shortest way, and the places in it, the nearest first. Null if there is no way to any.</summary>
        private static KeyValuePair<Region, List<Vector3>>? Nearest(IEnumerable<Region> parts, Func<Region, IEnumerable<Vector3>> placesIn)
        {
            var survey = new Ways.Survey();
            KeyValuePair<Region, List<Vector3>>? nearest = null;
            float least = float.PositiveInfinity;
            foreach (var part in parts)
            {
                var places = placesIn(part).Select(place => new KeyValuePair<Vector3, float>(place, survey.LengthTo(place, part.setId))).Where(place => place.Value < float.PositiveInfinity).OrderBy(place => place.Value).ToList();
                if (places.Count == 0 || places[0].Value >= least) continue;
                least = places[0].Value;
                nearest = new KeyValuePair<Region, List<Vector3>>(part, places.Select(place => place.Key).ToList());
            }
            return nearest;
        }

        private static RegionRegistry.RegionSetId RegionSetHere => SRSingleton<SceneContext>.Instance.PlayerState.model.currRegionSetId;

        /// <summary>Goes to a part of the wild, to the first of these places that it gets to, and waits for what turns up there.</summary>
        /// <param name="isThere">Whether something that it wants has. Null: it wants whatever there is.</param>
        private static IEnumerator GoAndWait(List<Vector3> places, Region part, Func<bool> isThere = null)
        {
            if (part.Hibernated || part.setId != RegionSetHere)
            {
                var tried = new List<Vector3>();
                foreach (var place in places)
                {
                    if (tried.Any(other => Vector3.Distance(other, place) < Elsewhere)) continue;
                    yield return Travel.To(place, part.setId);
                    if (Body.Arrived) break;
                    tried.Add(place);
                    if (tried.Count == Tries) yield break;
                }
                if (!Body.Arrived) yield break;
                yield return GrowSeconds;
            }
            for (float until = Time.time + TurnUpSeconds; isThere != null && !isThere() && Time.time < until;) yield return 0.5f;
        }

        // ---------------------------------------------------------------- collect what there is

        /// <summary>Collects the fruit, vegetables, plorts and crafting materials in a whole area, one part of it after the other.</summary>
        public static IEnumerator Collect(ZoneDirector.Zone area, bool sell)
        {
            if (!Wild.IsKnown(area))
            {
                AiPlayer.Conclusion = "No player has been there yet";
                yield break;
            }
            Begin(sell);
            string doing = $"Collecting in {Wild.NameOf(area)}";
            bool IsWanted(NetworkActor actor)
            {
                var id = (Identifiable.Id)actor.Ident;
                return Identifiable.IsPlort(id) || Identifiable.IsCraft(id) || Identifiable.IsFruit(id) || Identifiable.IsVeggie(id);
            }
            IEnumerable<NetworkActor> LooseIn(Region part) => Globals.Actors.Values.Where(actor => actor != null && IsWanted(actor) && Wild.IsIn(actor, part) && Wild.IsFree(actor));

            var parts = Wild.PartsOf(area);
            var survey = new Ways.Survey();
            string where = Wild.NameOf(area) + (parts.Any(part => part.GetComponentsInChildren<SpawnResource>(true).Any(plant => !Gates.AreOpenTo(plant.transform.position))) ? ", as far as its gates are open" :
                parts.Any(part => part.GetComponentsInChildren<SpawnResource>(true).Any(plant => survey.LengthTo(plant.transform.position, part.setId) == float.PositiveInfinity)) ? ", as far as I can get" : "");
            int collected = 0;
            while (Nearest(parts, part => LooseIn(part).Select(actor => actor.transform.position).Concat(Wild.In<SpawnResource>(part).Select(plant => plant.transform.position))) is KeyValuePair<Region, List<Vector3>> next)
            {
                var part = next.Key;
                parts.Remove(part);
                Say(doing);
                yield return GoAndWait(next.Value, part);
                int before = Hands.Taken;
                yield return Gather(doing, () => LooseIn(part));
                collected += Hands.Taken - before;
            }
            yield return Deliver();
            AiPlayer.Conclusion = Problems() ?? (collected == 0 ? $"There was nothing to collect in {where}" : $"Collected {collected} things in {where}");
        }

        // ---------------------------------------------------------------- feed a gordo

        /// <summary>The nearest gordo to a place that still eats, or null. None that is behind a closed gate.</summary>
        public static NetworkGordo NearestGordo(Vector3 around, float within) => Globals.Gordos.Values
            .Where(gordo => gordo != null && gordo.gameObject.activeInHierarchy && gordo.Gordo.CanEat() && Vector3.Distance(gordo.transform.position, around) < within && Gates.AreOpenTo(gordo.transform.position))
            .OrderBy(gordo => Vector3.Distance(gordo.transform.position, around)).FirstOrDefault();

        public static string NameOf(GordoEat gordo) => Identifiable.GetName(gordo.GetComponent<GordoIdentifiable>().id);

        /// <summary>Brings a gordo what it eats until it pops. What it leaves behind is for the players.</summary>
        public static IEnumerator FeedGordo(string id)
        {
            GordoEat Find() => Globals.Gordos.TryGetValue(id, out var found) && found != null ? found.Gordo : null;
            bool IsHungry() => Find() != null && Find().CanEat();
            if (!IsHungry())
            {
                AiPlayer.Conclusion = "That gordo has popped already";
                yield break;
            }
            string name = NameOf(Find());
            var region = Find().GetComponentInParent<Region>(true);
            var place = MouthOf(Find(), out _);
            if (!Gates.AreOpenTo(place))
            {
                AiPlayer.Conclusion = $"The {name} is behind a closed gate";
                yield break;
            }
            Begin(false);
            var searched = new Dictionary<Identifiable.Id, HashSet<Region>>(Identifiable.idComparer);
            var gone = new HashSet<Identifiable.Id>(Identifiable.idComparer);
            while (IsHungry())
            {
                // Next to it lies what missed it, or what the players have put there for it
                bool isHere = !region.Hibernated && region.setId == RegionSetHere && Body.DistanceTo(place) < Ranch.Far;
                var menu = MenuOf(Find());
                int Portions(Identifiable.Id kind) => menu.First(entry => entry.eats == kind).NumToProduce();
                int Missing(Identifiable.Id kind) => IsHungry() ? Mathf.CeilToInt((Find().GetTargetCount() - Find().GetEatenCount()) / (float)Portions(kind)) : 0;
                var food = BestFood(menu, gone, isHere ? place : (Vector3?)null);
                if (food == Identifiable.Id.NONE)
                {
                    AiPlayer.Conclusion = $"I found nothing more to eat for the {name} ({Find().GetEatenCount()} of {Find().GetTargetCount()})";
                    yield break;
                }
                Say($"Getting {Identifiable.GetName(food)} for the {name}");
                if (isHere) yield return Gather($"Getting {Identifiable.GetName(food)} for the {name}", () => Surroundings.Near(place, AroundGordo).Where(actor => actor.Ident == (int)food), () => Mathf.Min(Missing(food) - Hands.Ammo.GetCount(food), Hands.RoomFor(food)));
                if (!searched.TryGetValue(food, out var parts)) searched.Add(food, parts = new HashSet<Region>());
                if (Hands.Ammo.GetCount(food) < Missing(food)) yield return Get(food, Missing(food), parts);
                if (Hands.Ammo.GetCount(food) == 0)
                {
                    gone.Add(food);
                    continue;
                }

                Say($"Feeding the {name}");
                if (!IsHungry()) break;
                yield return GoTo(Find(), region);
                if (!Body.Arrived)
                {
                    AiPlayer.Conclusion = $"I couldn't get to the {name}";
                    yield break;
                }
                int before = IsHungry() ? Find().GetEatenCount() : 0;
                yield return Hands.Shoot(food, Mathf.Min(Hands.Ammo.GetCount(food), Missing(food)), () => Find() != null ? MouthOf(Find(), out _) : place);
                yield return DigestSeconds;
                if (IsHungry() && Find().GetEatenCount() == before) gone.Add(food); // it can't get it into its mouth
            }
            AiPlayer.Conclusion = $"The {name} has popped!";
        }

        /// <summary>The game's list also has what turns slimes into largos, which a gordo doesn't take.</summary>
        private static List<SlimeDiet.EatMapEntry> MenuOf(GordoEat gordo)
        {
            var diet = gordo.slimeDefinition.Diet;
            var foods = new HashSet<Identifiable.Id>(diet.GetDietIdentifiableIds(), Identifiable.idComparer);
            return diet.EatMap.Where(entry => foods.Contains(entry.eats)).ToList();
        }

        // What it already carries or what lies there, then what is in the silos, then what has to be found; of these what it likes most
        private static Identifiable.Id BestFood(List<SlimeDiet.EatMapEntry> menu, ICollection<Identifiable.Id> gone, Vector3? here)
        {
            var stock = Ranch.Stock();
            var near = here == null ? new HashSet<Identifiable.Id>() : new HashSet<Identifiable.Id>(Surroundings.Near(here.Value, AroundGordo).Where(actor => IsFree(actor)).Select(actor => (Identifiable.Id)actor.Ident));
            var kinds = Wild.Kinds();
            int Rank(Identifiable.Id kind) => near.Contains(kind) || Hands.Ammo.GetCount(kind) > 0 ? 0 : stock.ContainsKey(kind) ? 1 : 2;
            return menu.Where(entry => !gone.Contains(entry.eats) && !IsRare(entry.eats) && (Rank(entry.eats) < 2 || kinds.Contains(entry.eats)))
                .OrderBy(entry => Rank(entry.eats)).ThenByDescending(entry => entry.isFavorite).ThenByDescending(entry => stock.TryGetValue(entry.eats, out int count) ? count : 0)
                .Select(entry => entry.eats).DefaultIfEmpty(Identifiable.Id.NONE).First();
        }

        /// <summary>A gordo only eats what hits its mouth. It grows, and its mouth with it.</summary>
        private static Vector3 MouthOf(GordoEat gordo, out float size)
        {
            var mouth = gordo.GetComponentInChildren<GordoEatTrigger>(true).GetComponent<SphereCollider>();
            size = mouth.radius * mouth.transform.lossyScale.x + 0.5f;
            return mouth.transform.TransformPoint(mouth.center);
        }

        private static IEnumerator GoTo(GordoEat gordo, Region region)
        {
            var mouth = MouthOf(gordo, out float size);
            var ends = new HashSet<Ways.Spot>();
            for (int tries = 0; tries < Tries; tries++)
            {
                if (tries > 0 || region.Hibernated || region.setId != RegionSetHere || Body.DistanceTo(mouth) > Ranch.Far)
                {
                    yield return Travel.To(mouth, region.setId, tries == 0 ? null : ends);
                    if (!Body.Arrived) yield break;
                }
                yield return Body.WalkTo(() => mouth, FromGordo, null, size);
                if (Body.Arrived) yield break;
            }
        }
    }
}
