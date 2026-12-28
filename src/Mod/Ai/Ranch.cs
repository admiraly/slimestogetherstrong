using System;
using System.Collections.Generic;
using System.Linq;
using Assets.Script.Util.Extensions;
using MonomiPark.SlimeRancher.Regions;
using SRMultiplayer.Features;
using SRMultiplayer.Networking;
using UnityEngine;

namespace SRMultiplayer.Ai
{
    /// <summary>What there is on the ranch for the AI player to work with: the same places as the game's drones know.</summary>
    internal static class Ranch
    {
        private const float HalfPlot = 5.5f; // metres
        public const float Far = 60; // metres: from there on it needs to know the way

        private static SceneContext Scene => SRSingleton<SceneContext>.Instance;

        /// <summary>The parts of the ranch that have such plots, the nearest first.</summary>
        /// <param name="which">By a plot's ID and what is on it.</param>
        public static List<DroneNetwork> Areas(Func<string, LandPlot.Id, bool> which) => AllAreas.Where(area => PlotIn(area, which) != null).OrderBy(area => DistanceTo(PlotIn(area, which))).ToList();

        private static IEnumerable<DroneNetwork> AllAreas => Scene.GameModel.AllLandPlots().Values
            .Where(plot => plot.gameObj != null).Select(plot => plot.gameObj.GetComponentInParent<DroneNetwork>(true)).Where(area => area != null).Distinct();

        /// <summary>Where the nearest such plot in this part of the ranch is, or null. Also if it hasn't been there yet.</summary>
        public static Component PlotIn(DroneNetwork area, Func<string, LandPlot.Id, bool> which) => Scene.GameModel.AllLandPlots()
            .Where(plot => which(plot.Key, plot.Value.typeId) && plot.Value.gameObj != null && plot.Value.gameObj.GetComponentInParent<DroneNetwork>(true) == area)
            .Select(plot => plot.Value.gameObj.transform).OrderBy(DistanceTo).FirstOrDefault();

        private static readonly Dictionary<LandPlot, int> s_Known = new Dictionary<LandPlot, int>(); // and how many upgrades they had

        /// <summary>
        /// Gets to know what is new on the ranch, also in parts where it hasn't been. The game's drones only learn of a plot once it is awake,
        /// as they never leave their part, but the AI player has to know every silo.
        /// </summary>
        public static void Learn()
        {
            foreach (var gone in s_Known.Keys.Where(plot => plot == null).ToList()) s_Known.Remove(gone);
            var found = new List<KeyValuePair<NetworkRegion, LandPlot>>();
            foreach (var entry in Scene.GameModel.AllLandPlots())
            {
                var plot = entry.Value.gameObj != null ? entry.Value.gameObj.GetComponentInChildren<LandPlot>(true) : null;
                if (plot == null || (s_Known.TryGetValue(plot, out int upgrades) && upgrades == entry.Value.upgrades.Count) || !Globals.LandPlots.TryGetValue(entry.Key, out var shared)) continue;
                s_Known[plot] = entry.Value.upgrades.Count;
                found.Add(new KeyValuePair<NetworkRegion, LandPlot>(shared.Region, plot));
            }
            foreach (var plots in found.GroupBy(p => p.Key, p => p.Value))
            {
                NetworkRegion.WhileAwake(plots.Key, () =>
                {
                    foreach (var plot in plots)
                    {
                        plot.droneNetwork = plot.GetComponentInParent<DroneNetwork>(true); // it leaves there when it is torn down
                        plot.droneNetwork?.Register(plot);
                    }
                });
            }
        }

        /// <summary>Has another look at what is on the plots there. The game only notices what changes while it is awake.</summary>
        public static void Notice(DroneNetwork area)
        {
            foreach (var plot in area.Plots.Select(p => p.plot).Where(p => p != null).ToList()) area.OnUpgradesChanged(plot);
        }

        /// <summary>The plots with this on them, the nearest first.</summary>
        /// <param name="area">Only those in this part of the ranch.</param>
        public static List<DroneNetwork.LandPlotMetadata> Plots(LandPlot.Id type, DroneNetwork area = null) => (area == null ? AllAreas : new[] { area })
            .SelectMany(a => a.Plots).Where(p => p.plot != null && p.plot.typeId == type).OrderBy(p => DistanceTo(p.plot)).ToList();

#if DEBUG
        internal static IEnumerable<DroneNetwork.LandPlotMetadata> PlotsForTests() => AllAreas.SelectMany(area => area.Plots).Where(p => p.plot != null && p.plot.typeId != LandPlot.Id.EMPTY);
#endif

        public static string IdOf(LandPlot plot) => plot.GetComponentInParent<LandPlotLocation>(true).id;

        public static string NameOf(DroneNetwork area) => RanchParts.NameOf(RanchParts.Of(area.gameObject));

        public static Region RegionOf(Component thing) => thing.GetComponentInParent<Region>(true);

        /// <summary>The part of the world with places of its own that this thing is in, also while it is asleep.</summary>
        public static RegionRegistry.RegionSetId RegionSetOf(NetworkActor actor) => actor.GetComponent<RegionMember>().setId;

        /// <summary>How far away it is. Other parts of the world with places of their own are infinitely far.</summary>
        public static float DistanceTo(Component thing) =>
            RegionOf(thing).setId == Scene.PlayerState.model.currRegionSetId ? Body.DistanceTo(thing.transform.position) : float.PositiveInfinity;

        /// <summary>Whether it's too far to just walk up to it, or it is asleep.</summary>
        public static bool IsFar(NetworkActor actor) =>
            !actor.gameObject.activeInHierarchy || RegionSetOf(actor) != Scene.PlayerState.model.currRegionSetId || Body.DistanceTo(actor.transform.position) > Far;

        /// <summary>Whether it's too far to just walk there.</summary>
        public static bool IsFar(Component thing) => DistanceTo(thing) > Far;

        public static bool IsOn(LandPlot plot, Vector3 place)
        {
            var from = plot.transform.InverseTransformPoint(place);
            return Mathf.Abs(from.x) < HalfPlot && Mathf.Abs(from.z) < HalfPlot;
        }

        /// <summary>Whether this is in a corral. The game only knows that while the corral is awake.</summary>
        public static bool IsInCorral(Vector3 place) => CorralRegion.IsWithin(place) || Scene.GameModel.AllLandPlots().Values.Where(plot => plot.typeId == LandPlot.Id.CORRAL && plot.gameObj != null && !plot.gameObj.activeInHierarchy)
            .Select(plot => plot.gameObj.GetComponentInChildren<LandPlot>(true)).Any(plot => plot != null && IsOn(plot, place));

        /// <summary>Everything that moves or lies around on this plot. Nothing if someone has torn it down.</summary>
        public static IEnumerable<NetworkActor> On(LandPlot plot) => plot == null ? Enumerable.Empty<NetworkActor>() : Surroundings.Near(plot.transform.position, HalfPlot * 3).Where(actor => IsOn(plot, actor.transform.position));

        /// <summary>Everything that moves or lies around in this part of the ranch, and not beyond its borders.</summary>
        public static IEnumerable<NetworkActor> In(DroneNetwork area)
        {
            var region = RegionOf(area);
            return Globals.Actors.Values.Where(actor => actor != null && actor.gameObject.activeInHierarchy && !actor.IsUsedUp &&
                actor.TryGetComponent(out RegionMember member) && member.regions.Contains(region) && CellDirector.IsOnRanch(member));
        }

        private static IEnumerable<DroneNetwork.StorageMetadata> Slots => Plots(LandPlot.Id.SILO).SelectMany(p => p.silos).Where(slot => slot.catcher != null && !Surroundings.IsAvoided(slot.catcher.gameObject));

        /// <summary>The slot in a silo to put these into: where there are some already, or else an empty one, and rather one close by. Null if there is no room.</summary>
        public static DroneNetwork.StorageMetadata RoomFor(Identifiable.Id id) => Slots
            .Where(slot => slot.storage.CanAccept(id, slot.index, false) && slot.GetAvailableSpace(id) > 0)
            .OrderBy(slot => IsFar(slot.catcher)).ThenByDescending(slot => slot.id == id).FirstOrDefault();

        /// <summary>The slot in a silo with the most of these, rather one close by, or null.</summary>
        public static DroneNetwork.StorageMetadata StockOf(Identifiable.Id id) => Slots
            .Where(slot => slot.id == id && slot.count > 0).OrderBy(slot => IsFar(slot.catcher)).ThenByDescending(slot => slot.count).FirstOrDefault();

        /// <summary>What the silos hold, and how many of each.</summary>
        public static Dictionary<Identifiable.Id, int> Stock() => Slots.Where(slot => slot.count > 0)
            .GroupBy(slot => slot.id).ToDictionary(slots => slots.Key, slots => slots.Sum(slot => slot.count), Identifiable.idComparer);

        /// <summary>Where the players have been already: parts of the ranch that are open, or have something on their plots.</summary>
        private static IEnumerable<DroneNetwork> OpenAreas => AllAreas.Where(area => RanchParts.IsOpen(RanchParts.Of(area.gameObject)) || PlotIn(area, RanchTasks.IsUsed) != null);

        /// <summary>The nearest refinery, or null.</summary>
        public static SiloCatcher Refinery => OpenAreas.SelectMany(area => area.RefineryCatchers).Where(r => r != null && !Surroundings.IsAvoided(r.gameObject)).OrderBy(DistanceTo).FirstOrDefault();

        /// <summary>The nearest place to sell plorts, or null.</summary>
        public static ScorePlort Market => OpenAreas.SelectMany(area => area.Markets).Where(m => m != null && !Surroundings.IsAvoided(m.gameObject)).OrderBy(DistanceTo).FirstOrDefault();
    }
}
