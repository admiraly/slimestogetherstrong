using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using SRMultiplayer.Networking;
using UnityEngine;
using static SRMultiplayer.Ai.Errands;

namespace SRMultiplayer.Ai
{
    /// <summary>The AI player's work on the ranch, one part of it after the other.</summary>
    internal static class RanchTasks
    {
        private const float FromCorral = 7; // metres from its middle: outside, and close enough to shoot into it
        private const float RestSeconds = 20; // between two rounds
        private const int LooksForLitter = 4; // times, at most
        private const int TriesPerSlime = 3; // in one round, for bringing one back
        private const float HopsSeconds = 4; // until a slime that it couldn't get may have hopped somewhere else
        private const float RollsFor = 10; // seconds: longer than that it doesn't wait for something to lie still
        private const float HeldWithin = 4.5f, HeldInFront = 25; // metres and degrees from a player
        private const int FeederStock = 20; // how many of a food it leaves in a feeder

        // ---------------------------------------------------------------- one part after the other

        /// <summary>Does this all over the ranch, then puts away what it carries.</summary>
        /// <param name="which">Which plots it's about, by their ID and what is on them.</param>
        /// <param name="sell">Whether to sell plorts instead of storing them.</param>
        /// <param name="nothing">What to say if there was nothing to do.</param>
        public static IEnumerator Once(Func<DroneNetwork, IEnumerator> job, Func<string, LandPlot.Id, bool> which, bool sell, string nothing)
        {
            yield return GoOver(job, which, sell);
            AiPlayer.Conclusion = Problems() ?? (HasWorked ? null : nothing);
        }

        /// <summary>Everything, over and over.</summary>
        public static IEnumerator Run(bool sell)
        {
            for (; ; )
            {
                yield return GoOver(Everything, IsUsed, sell);
                AiPlayer.Say(Problems() ?? "Everything on the ranch is done for now");
                yield return RestSeconds;
            }
        }

        private static IEnumerator Everything(DroneNetwork area)
        {
            yield return ClearUp(area);
            yield return Plorts(area);
            yield return Harvest(area);
            yield return Chickens(area);
            yield return Feed(area, null);
        }

        /// <summary>Whether there is anything on this plot.</summary>
        public static bool IsUsed(string plot, LandPlot.Id type) => type != LandPlot.Id.EMPTY;

        private static IEnumerator GoOver(Func<DroneNetwork, IEnumerator> job, Func<string, LandPlot.Id, bool> which, bool sell)
        {
            Begin(sell);
            foreach (var area in Ranch.Areas(which))
            {
                var plot = Ranch.PlotIn(area, which);
                if (plot == null) continue; // someone has just removed the last one
                if (Ranch.IsFar(plot))
                {
                    AiPlayer.Say($"Going to {Ranch.NameOf(area)}");
                    yield return Travel.To(plot.transform.position, Ranch.RegionOf(plot).setId);
                    if (!Body.Arrived)
                    {
                        NoWayTo(Ranch.NameOf(area));
                        continue;
                    }
                }
                Ranch.Notice(area);
                yield return job(area);
                yield return Deliver(); // before it goes on, so that everything stays where it's from if there is a silo
            }
            yield return Deliver(); // what it had before, if there was nowhere to go
        }

        /// <summary>The plorts in and around the corrals, and those in the plort collectors.</summary>
        public static IEnumerator Plorts(DroneNetwork area)
        {
            yield return Return(Ranch.PlotIn(area, IsUsed));
            yield return Gather("Collecting plorts", () => Ranch.In(area).Where(actor => Identifiable.IsPlort((Identifiable.Id)actor.Ident)));
            yield return Empty("Emptying a plort collector", Ranch.Plots(LandPlot.Id.CORRAL, area).SelectMany(p => p.plortCollectors));
        }

        /// <summary>The ripe fruit and vegetables in the gardens.</summary>
        public static IEnumerator Harvest(DroneNetwork area)
        {
            foreach (var garden in Ranch.Plots(LandPlot.Id.GARDEN, area))
            {
                if (garden.plot == null) continue; // someone has removed it
                yield return Return(garden.plot);
                var crop = new HashSet<NetworkActor>(); // also what rolls off the plot once it's loose
                yield return Gather("Harvesting", () =>
                {
                    crop.UnionWith(Ranch.On(garden.plot).Where(actor => (Identifiable.IsFruit((Identifiable.Id)actor.Ident) || Identifiable.IsVeggie((Identifiable.Id)actor.Ident)) && IsFree(actor)));
                    return crop.Where(actor => actor != null && actor.gameObject.activeInHierarchy && !actor.IsUsedUp);
                });
            }
        }

        /// <summary>The chickens that a coop doesn't need, as the game's drones count them, and the old ones in its collector. The chicks are left to grow up.</summary>
        public static IEnumerator Chickens(DroneNetwork area)
        {
            foreach (var coop in Ranch.Plots(LandPlot.Id.COOP, area))
            {
                var tracker = coop.trackers.FirstOrDefault();
                if (tracker == null || coop.plot == null) continue;
                yield return Return(coop.plot);
                yield return Gather("Collecting chickens", () => Ranch.On(coop.plot).Where(actor => Identifiable.MEAT_CLASS.Contains((Identifiable.Id)actor.Ident))
                    .GroupBy(actor => (Identifiable.Id)actor.Ident).SelectMany(kind => kind.OrderBy(actor => actor.ID).Skip(DroneProgramSourceCoop.GetSkipCount(kind.Key, tracker))));
                yield return Empty("Collecting old chickens", coop.elderCollectors);
            }
        }

        // ---------------------------------------------------------------- clearing up

        /// <summary>Brings slimes back that got out, which would eat what lies around, and puts away what else is outside the plots.</summary>
        public static IEnumerator ClearUp(DroneNetwork area)
        {
            bool IsOut(Vector3 place) => !area.Plots.Any(p => p.plot != null && p.plot.typeId != LandPlot.Id.EMPTY && Ranch.IsOn(p.plot, place));
            IEnumerable<NetworkActor> Outside(Func<Identifiable.Id, bool> which) => Ranch.In(area).Where(actor => which((Identifiable.Id)actor.Ident) && IsOut(actor.transform.position));
            bool IsLitter(Identifiable.Id kind) =>
                Identifiable.IsPlort(kind) || Identifiable.IsCraft(kind) || Identifiable.IsFruit(kind) || Identifiable.IsVeggie(kind) || Identifiable.MEAT_CLASS.Contains(kind);
            List<NetworkActor> Litter() => Outside(IsLitter).Where(Surroundings.HasLain).ToList();
            int Rolling() => Outside(IsLitter).Count(actor => !Surroundings.HasLain(actor) && !Identifiable.MEAT_CLASS.Contains((Identifiable.Id)actor.Ident)); // chickens never lie still for long

            // One that it still had in its vacpack when it was stopped
            foreach (var id in Hands.Carried.Where(Identifiable.IsSlime).Distinct().ToList())
            {
                var home = HomeOf(id, false);
                if (home == null) continue;
                Say($"Bringing back a {Identifiable.GetName(id)}");
                yield return At(home, () => Hands.Throw(id, home.transform.position, FromCorral, Hands.Ammo.GetCount(id)));
            }
            IEnumerable<GameObject> Escaped() => Outside(kind => Identifiable.IsSlime(kind) && !Identifiable.IsTarr(kind))
                .Where(actor => IsFree(actor) && !IsCarried(actor.gameObject) && HomeOf((Identifiable.Id)actor.Ident, IsLarge(actor.gameObject)) != null).Select(actor => actor.gameObject);
            yield return Return(Ranch.PlotIn(area, IsUsed));
            var missed = new HashSet<GameObject>();
            for (int tries = Escaped().Count() * TriesPerSlime; tries > 0; tries--) // not without end: from a corral with low walls they come out again and again
            {
                yield return Return(Ranch.PlotIn(area, IsUsed));
                var slime = Surroundings.Nearest(Escaped());
                if (slime == null) break;
                var id = Identifiable.GetId(slime);
                bool isLarge = IsLarge(slime);
                var home = HomeOf(id, isLarge);
                bool IsSeenTo() => slime == null || (!IsOut(slime.transform.position) && !slime.GetComponent<Vacuumable>().isCaptive()) || IsCarried(slime); // a player was faster. On its way into the vacpack it may cross a plot
                Say($"Bringing back a {Identifiable.GetName(id)}");
                if (isLarge)
                {
                    yield return Hands.Carry(slime, home.transform.position, FromCorral, IsSeenTo);
                    if (!Hands.Done) yield return Miss(slime);
                    continue;
                }
                if (!Hands.HasRoomFor(id)) yield return Deliver();
                yield return Hands.Take(slime, IsSeenTo);
                if (Hands.Done) yield return At(home, () => Hands.Throw(id, home.transform.position, FromCorral));
                else yield return Miss(slime);
            }

            // It may sit on top of something, where one can't get at it
            IEnumerator Miss(GameObject slime)
            {
                if (missed.Add(slime))
                {
                    yield return HopsSeconds;
                    yield return Hands.ChangeSides(slime);
                }
                else
                {
                    Surroundings.Avoid(slime);
                }
            }

            for (int looks = 0, before = -1; looks < LooksForLitter && Hands.Load != before; looks++) // again if there was any: some of it may have rolled away
            {
                before = Hands.Load;
                for (float until = Time.time + RollsFor; Rolling() > 0 && Time.time < until;) yield return 0.5f;
                yield return Gather("Clearing up", Litter);
            }
        }

        private static bool IsLarge(GameObject slime) => slime.GetComponent<Vacuumable>().size != Vacuumable.Size.NORMAL;

        // A player holds a large slime in front of them. Only their own game knows, but everyone sees it there, and it belongs to that game
        private static bool IsCarried(GameObject slime)
        {
            if (!IsLarge(slime) || !Globals.Players.TryGetValue(slime.GetComponent<NetworkActor>().Owner, out var player) || player == null || player.IsLocal) return false;
            var way = slime.transform.position - player.transform.position;
            way.y = 0;
            return way.magnitude < HeldWithin && Vector3.Angle(player.transform.forward, way) < HeldInFront;
        }

        /// <summary>The corral with the most slimes like this one, or null: then nobody knows where it belongs. It can't teleport with a large one.</summary>
        private static LandPlot HomeOf(Identifiable.Id id, bool isLarge)
        {
            return Ranch.Plots(LandPlot.Id.CORRAL).Where(p => !Surroundings.IsAvoided(p.plot.gameObject) && !(isLarge && Ranch.IsFar(p.plot)))
                .Select(p => new { p.plot, count = Ranch.On(p.plot).Count(actor => (Identifiable.Id)actor.Ident == id) })
                .Where(p => p.count > 0).OrderBy(p => Ranch.IsFar(p.plot)).ThenByDescending(p => p.count).FirstOrDefault()?.plot;
        }

        // ---------------------------------------------------------------- feeding

        /// <param name="corrals">Their plots' IDs, or null for all.</param>
        public static IEnumerator Feed(DroneNetwork area, ICollection<string> corrals)
        {
            foreach (var corral in Ranch.Plots(LandPlot.Id.CORRAL, area).Where(p => corrals == null || corrals.Contains(Ranch.IdOf(p.plot))).ToList())
            {
                var feeder = corral.feeders.FirstOrDefault();
                var tried = new HashSet<Identifiable.Id>(Identifiable.idComparer);
                for (; ; )
                {
                    yield return Return(corral.plot);
                    if (corral.plot == null) break;
                    var hungry = feeder == null ? Hungry(corral.plot) : Slimes(corral.plot).ToList();
                    if (hungry.Count == 0 || (feeder != null && feeder.count >= FeederStock)) break;
                    var foods = Foods(hungry, feeder == null || feeder.count == 0 ? Identifiable.Id.NONE : feeder.id);
                    if (foods.Count == 0 && tried.Count == 0 && (feeder == null || feeder.count == 0)) NoFoodFor((Identifiable.Id)hungry[0].GetComponent<NetworkActor>().Ident);
                    var food = foods.FirstOrDefault(id => !tried.Contains(id));
                    if (food == Identifiable.Id.NONE) break;
                    tried.Add(food);

                    int count = feeder == null ? hungry.Count(slime => slime.DoesEat(food)) : FeederStock - feeder.count;
                    Say($"Getting {Identifiable.GetName(food)} for the slimes");
                    yield return Fetch(food, count);
                    count = Mathf.Min(count, Hands.Ammo.GetCount(food));
                    if (count == 0) continue;
                    Say("Feeding the slimes");
                    if (feeder == null) yield return At(corral.plot, () => Hands.Throw(food, corral.plot.transform.position, FromCorral, count));
                    else yield return At(feeder.catcher, () => Hands.Put(food, count, feeder));
                    if (feeder != null) break;
                }
            }
        }

        private static IEnumerable<SlimeEat> Slimes(LandPlot corral) => Ranch.On(corral).Where(actor => actor.SlimeEat != null && !Identifiable.IsTarr((Identifiable.Id)actor.Ident)).Select(actor => actor.SlimeEat);

        /// <summary>The slimes in this corral that would eat now and have nothing to eat there.</summary>
        private static List<SlimeEat> Hungry(LandPlot corral)
        {
            var hungry = Slimes(corral).Where(slime => slime.WantsToEat()).ToList();
            foreach (var food in Ranch.On(corral).Where(actor => Identifiable.IsFood((Identifiable.Id)actor.Ident)).ToList())
            {
                var eater = hungry.FirstOrDefault(slime => slime.DoesEat((Identifiable.Id)food.Ident));
                if (eater != null) hungry.Remove(eater);
            }
            return hungry;
        }

        /// <summary>What there is for them to eat, the best first: what most of them like most, then what most of them eat, then what there is most of.</summary>
        /// <param name="only">What is in the feeder already, which takes one kind at a time, or NONE.</param>
        private static List<Identifiable.Id> Foods(List<SlimeEat> slimes, Identifiable.Id only)
        {
            var stock = Ranch.Stock();
            foreach (var id in Hands.Carried) stock[id] = (stock.TryGetValue(id, out int count) ? count : 0) + Hands.Ammo.GetCount(id);
            bool Likes(SlimeEat slime, Identifiable.Id id) => slime.GetEatMapById(id)?.Any(e => e.isFavorite) == true;
            return stock.Keys.Where(id => (only == Identifiable.Id.NONE || id == only) && Identifiable.IsFood(id) && !IsRare(id) && slimes.Any(slime => slime.DoesEat(id)))
                .OrderByDescending(id => slimes.Count(slime => Likes(slime, id))).ThenByDescending(id => slimes.Count(slime => slime.DoesEat(id))).ThenByDescending(id => stock[id]).ToList();
        }
    }
}
