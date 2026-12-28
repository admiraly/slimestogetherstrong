using System.Collections.Generic;
using System.Linq;
using MonomiPark.SlimeRancher.Regions;
using SRMultiplayer.Features;
using SRMultiplayer.Networking;
using UnityEngine;

namespace SRMultiplayer.Ai
{
    /// <summary>What there is in the world outside the ranch, as far as the players have been there and the gates are open. The AI player finds no new places for them.</summary>
    internal static class Wild
    {
        // Not Nimble Valley and the Slimulation, which have rules of their own, and not the sea
        private static readonly ZoneDirector.Zone[] s_Areas =
        {
            ZoneDirector.Zone.REEF, ZoneDirector.Zone.QUARRY, ZoneDirector.Zone.MOSS, ZoneDirector.Zone.RUINS, ZoneDirector.Zone.DESERT, ZoneDirector.Zone.WILDS
        };

        private static readonly List<Region> s_Regions = new List<Region>();

        private static SceneContext Scene => SRSingleton<SceneContext>.Instance;

        /// <summary>The areas that a player has been to.</summary>
        public static IEnumerable<ZoneDirector.Zone> Areas => s_Areas.Where(IsKnown);

        public static bool IsKnown(ZoneDirector.Zone area) => s_Areas.Contains(area) && ZoneDirector.HasAccessToZone(area) && Scene.PediaDirector.IsUnlocked(ZoneDirector.zonePediaIdLookup[area]);

        public static string NameOf(ZoneDirector.Zone area) => RanchParts.NameOf(ZoneDirector.zonePediaIdLookup[area]);

        /// <summary>The parts of an area, each of which is awake or asleep as a whole.</summary>
        public static List<Region> PartsOf(ZoneDirector.Zone area) => ZoneDirector.zones.Values.Where(zone => AreaOf(zone.zone) == area)
            .SelectMany(zone => zone.GetComponentsInChildren<CellDirector>(true)).Select(cell => cell.GetComponent<Region>()).Where(part => part != null).ToList();

        /// <summary>Everything of a kind that belongs to a part of an area, but not what is behind a closed gate.</summary>
        public static IEnumerable<T> In<T>(Region part) where T : Component => part.GetComponentsInChildren<T>(true).Where(thing => Gates.AreOpenTo(thing.transform.position));

        // The way to the ruins counts as part of them, as on the map
        private static ZoneDirector.Zone AreaOf(ZoneDirector.Zone zone) => zone == ZoneDirector.Zone.RUINS_TRANSITION ? ZoneDirector.Zone.RUINS : zone;

        /// <summary>The parts of the world around something, which may be asleep.</summary>
        private static List<Region> Around(NetworkActor actor)
        {
            var regions = s_Regions;
            Scene.RegionRegistry.GetContaining(Ranch.RegionSetOf(actor), ref regions, actor.transform.position);
            return regions;
        }

        public static bool IsIn(NetworkActor actor, Region part) => Around(actor).Contains(part);

        public static bool IsOnRanch(NetworkActor actor) => IsRanch(Around(actor));

        private static bool IsRanch(List<Region> parts) => parts.Any(part => part.cellDir != null && part.cellDir.isRanch);

        /// <summary>
        /// Whether the AI player may take this for the players: what lies or grows in the areas they know and what the ranch has produced, but
        /// nothing behind a closed gate, no animals and slimes from the ranch, and no food that is there for someone to eat.
        /// </summary>
        public static bool IsFree(NetworkActor actor)
        {
            var id = (Identifiable.Id)actor.Ident;
            var place = actor.transform.position;
            if (!Gates.AreOpenTo(place)) return false;
            bool isAlive = Identifiable.IsSlime(id) || Identifiable.IsAnimal(id);
            if (!isAlive && Identifiable.IsFood(id) && (CorralRegion.IsWithin(place) || Surroundings.IsNearGordo(place))) return false;
            var parts = Around(actor);
            return IsRanch(parts) ? !isAlive : parts.Any(part => IsKnown(AreaOf(part.GetZoneId())));
        }

        /// <summary>Whether this is something one can carry around in the vacpack.</summary>
        public static bool IsPortable(Identifiable.Id id) => !Identifiable.IsLiquid(id) && Scene.PlayerState.GetPotentialAmmo().Contains(id);

        /// <summary>The plants, and the places where slimes and animals turn up, that can bring forth this kind now. They only do while someone is there.</summary>
        public static IEnumerable<Component> SourcesOf(Identifiable.Id id, Region part)
        {
            if (Identifiable.IsSlime(id)) return In<DirectedSlimeSpawner>(part).Where(source => source.allowDirectedSpawns && Brings(source, id));
            if (Identifiable.IsAnimal(id)) return In<DirectedAnimalSpawner>(part).Where(source => Brings(source, id));
            return In<SpawnResource>(part).Where(source => source.ObjectsToSpawn.Concat(source.BonusObjectsToSpawn).Any(kind => Identifiable.GetId(kind) == id));
        }

        private static bool Brings(DirectedActorSpawner source, Identifiable.Id id)
        {
            float hour = Scene.TimeDirector.CurrHour();
            return source.constraints.Any(c => c.InWindow(hour) && c.slimeset.members.Any(member => Identifiable.GetId(member.prefab) == id));
        }

        /// <summary>All kinds that there are to fetch, or that turn up sooner or later: in the silos, in the areas that the players know, and what the ranch has produced.</summary>
        public static HashSet<Identifiable.Id> Kinds()
        {
            var kinds = new HashSet<Identifiable.Id>(Storage.InSilos().Keys, Identifiable.idComparer);
            foreach (var actor in Globals.Actors.Values)
            {
                if (actor != null && !actor.IsUsedUp && !kinds.Contains((Identifiable.Id)actor.Ident) && IsFree(actor)) kinds.Add((Identifiable.Id)actor.Ident);
            }
            foreach (var part in Areas.SelectMany(PartsOf))
            {
                kinds.UnionWith(In<SpawnResource>(part).SelectMany(source => source.ObjectsToSpawn).Select(kind => Identifiable.GetId(kind)));
                kinds.UnionWith(In<DirectedActorSpawner>(part).SelectMany(source => source.constraints).SelectMany(c => c.slimeset.members).Select(member => Identifiable.GetId(member.prefab)));
            }
            kinds.RemoveWhere(id => !IsPortable(id));
            return kinds;
        }
    }
}
