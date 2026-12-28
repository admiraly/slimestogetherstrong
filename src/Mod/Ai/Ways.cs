using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Assets.Script.Util.Extensions;
using MonomiPark.SlimeRancher.Regions;
using SRMultiplayer.Networking;
using UnityEngine;

namespace SRMultiplayer.Ai
{
    /// <summary>
    /// The way to places that are far away. Only what is around the player is loaded, so the AI player can't feel its way over there: it follows a map of
    /// all the ways one can walk, jump and fly, which was measured in the game (Ways/*.txt, by tests/ways.sh). It gets around like any other player: also by
    /// the game's teleporters, those that the players have built, and the two on the map, home and to a player.
    /// </summary>
    internal static class Ways
    {
        public enum By : byte { Foot, Jump, Jetpack, Teleporter, Home, Player }

        /// <summary>A place on the map, or one that is there only now, like the other side of a teleporter.</summary>
        public sealed class Spot
        {
            public Vector3 Place;
            public RegionRegistry.RegionSetId Set;
            public bool IsExtra; // it isn't on the map, but always the same: where a teleporter lets one out, for example
            public readonly List<Leg> Legs = new List<Leg>();
        }

        /// <summary>From one spot to the next.</summary>
        public sealed class Leg
        {
            public Spot From, To;
            public float Length; // metres one could have walked in that time
            public By By;
            public string Gate; // the one that has to be open, or null
            public TeleportSource Teleporter; // that it takes, or walks into
            public byte Player;

            /// <summary>What it is known by from one survey to the next. Those on the map stay the same.</summary>
            public object Key => By == By.Teleporter ? Teleporter : Teleporter != null ? new KeyValuePair<TeleportSource, Spot>(Teleporter, From) : By == By.Home || By == By.Player ? (object)new KeyValuePair<By, byte>(By, Player) : From.IsExtra ? new KeyValuePair<Spot, Spot>(From, To) : (object)this;
        }

        private const float Around = 20, AroundHeight = 8; // metres between a place and the spots of the map from where it can be got to
        private const float OffTheMap = 1.5f, Climbs = 2; // how much farther it is there than it looks
        private const float SpotWithin = 12; // metres of way: from wherever one can walk, there is one that close
        private const float TeleporterCosts = 15, MapTeleportCosts = 120; // metres it would rather walk
        private const float JumpCosts = 10, FlightCosts = 80; // the same
        private const float AtPad = 4, OnPadHeight = 2; // metres: a spot that close to a teleporter is on its platform
        private const float BarredSeconds = 300; // where it couldn't get through

        private static readonly Dictionary<Vector3Int, List<Spot>> s_Map = new Dictionary<Vector3Int, List<Spot>>(); // by region set and column
        private static readonly Dictionary<object, float> s_Barred = new Dictionary<object, float>(); // the keys of legs, and until when
        private static readonly Dictionary<KeyValuePair<Vector3, RegionRegistry.RegionSetId>, Spot> s_Extra = new Dictionary<KeyValuePair<Vector3, RegionRegistry.RegionSetId>, Spot>();
        private static readonly Dictionary<TeleportDestination, bool> s_OnTrack = new Dictionary<TeleportDestination, bool>(); // whether it is on one of Nimble Valley's race tracks

        private static SceneContext Scene => SRSingleton<SceneContext>.Instance;
        private static RegionRegistry.RegionSetId SetHere => Scene.PlayerState.model.currRegionSetId;

        private static void Load()
        {
            foreach (var set in new[] { RegionRegistry.RegionSetId.HOME, RegionRegistry.RegionSetId.DESERT, RegionRegistry.RegionSetId.VALLEY, RegionRegistry.RegionSetId.VIKTOR_LAB })
            {
                using (var stream = typeof(Ways).Assembly.GetManifestResourceStream($"SlimesTogetherStrong.Ways.{set}.txt"))
                using (var reader = new StreamReader(stream))
                {
                    var lines = reader.ReadToEnd().Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(line => line.Split(' ')).ToList();
                    float Number(string s) => float.Parse(s, CultureInfo.InvariantCulture);
                    var spots = lines.Select(line => new Spot() { Place = new Vector3(Number(line[0]), Number(line[1]), Number(line[2])), Set = set }).ToList();
                    for (int i = 0; i < lines.Count; i++)
                    {
                        // Each: which spot, how long, and if needed how and through which gate
                        foreach (string[] leg in lines[i].Skip(3).Select(leg => leg.Split('/')))
                        {
                            bool isLeap = leg.Length > 2 && Enum.TryParse(leg[2], out By _);
                            spots[i].Legs.Add(new Leg()
                            {
                                From = spots[i], To = spots[int.Parse(leg[0])], Length = Number(leg[1]), By = isLeap ? (By)Enum.Parse(typeof(By), leg[2]) : By.Foot, Gate = leg.Length > (isLeap ? 3 : 2) ? leg[leg.Length - 1] : null
                            });
                        }
                    }
                    foreach (var column in spots.GroupBy(spot => ColumnOf(set, spot.Place))) s_Map.Add(column.Key, column.ToList());
                }
            }
        }

#if DEBUG
        internal static IEnumerable<Leg> LegsForTests(RegionRegistry.RegionSetId set)
        {
            if (s_Map.Count == 0) Load();
            return s_Map.Where(column => column.Key.y == (int)set).SelectMany(column => column.Value).SelectMany(spot => spot.Legs).ToList();
        }
#endif

        private static Vector3Int ColumnOf(RegionRegistry.RegionSetId set, Vector3 place) => new Vector3Int(Mathf.FloorToInt(place.x / Around), (int)set, Mathf.FloorToInt(place.z / Around));

        /// <summary>How far a spot is from a place near it, or infinitely far if it isn't near.</summary>
        private static float Between(Spot spot, Vector3 place)
        {
            float distance = Vector3.Distance(spot.Place, place), height = Mathf.Abs(spot.Place.y - place.y);
            return distance > Around || height > AroundHeight ? float.PositiveInfinity : distance * OffTheMap + height * Climbs;
        }

        private static IEnumerable<Spot> SpotsAround(RegionRegistry.RegionSetId set, Vector3 place) => SpotsAround(set, place, Around).Where(spot => Between(spot, place) < float.PositiveInfinity);

        private static IEnumerable<Spot> SpotsAround(RegionRegistry.RegionSetId set, Vector3 place, float within)
        {
            var middle = ColumnOf(set, place);
            int columns = Mathf.CeilToInt(within / Around);
            for (int x = -columns; x <= columns; x++)
            {
                for (int z = -columns; z <= columns; z++)
                {
                    if (!s_Map.TryGetValue(middle + new Vector3Int(x, 0, z), out var column)) continue;
                    foreach (var spot in column) if (Vector3.Distance(spot.Place, place) <= within) yield return spot;
                }
            }
        }

        /// <summary>The spots from where one gets to a teleporter: those on its platform, as there may be walls around it. Or else all that are near.</summary>
        private static List<Spot> SpotsAt(RegionRegistry.RegionSetId set, Vector3 place)
        {
            var near = SpotsAround(set, place).ToList();
            var onPad = near.Where(spot => Vector3.Distance(spot.Place, place) < AtPad && Mathf.Abs(spot.Place.y - place.y) < OnPadHeight).ToList();
            return onPad.Count > 0 ? onPad : near;
        }

        /// <summary>It couldn't get along there, so it looks for another way for a while.</summary>
        public static void Bar(Leg leg) => s_Barred[leg.Key] = Time.time + BarredSeconds;

        private static bool IsUsable(Leg leg) => (leg.Gate == null || Gates.IsOpen(leg.Gate)) && (leg.By != By.Jetpack || Scene.PlayerState.model.hasJetpack) && !(s_Barred.TryGetValue(leg.Key, out float until) && Time.time < until);

        /// <summary>How to get from here to everywhere else, as things are now.</summary>
        public sealed class Survey
        {
            private readonly Dictionary<Spot, float> m_Lengths = new Dictionary<Spot, float>();
            private readonly Dictionary<Spot, Leg> m_Before = new Dictionary<Spot, Leg>();
            private readonly Dictionary<Spot, List<Leg>> m_Now = new Dictionary<Spot, List<Leg>>(); // what isn't on the map
            private readonly List<Spot> m_Extra = new List<Spot>();
            private readonly HashSet<Spot> m_Closed = new HashSet<Spot>(); // it could get there, but a closed gate is in between
            private readonly Spot m_Here;

            /// <param name="reach">Where it can walk to from here, if it had to find that out. Otherwise it can probably get to what is near.</param>
            /// <param name="notTo">Spots of the map it can't get to from here, though it looks like it.</param>
            public Survey(Paths.Reach reach = null, ICollection<Spot> notTo = null)
            {
                if (s_Map.Count == 0) Load();
                var here = m_Here = new Spot() { Place = Body.Position, Set = SetHere };
                m_Extra.Add(here);
                foreach (var spot in SpotsAround(here.Set, here.Place))
                {
                    float length = reach == null ? Between(spot, here.Place) : reach.LengthTo(spot.Place);
                    if (length < float.PositiveInfinity && notTo?.Contains(spot) != true) Add(new Leg() { From = here, To = spot, Length = length });
                }
                if (reach != null) LeapFrom(here, reach, notTo);
                AddTeleporters();
                if (Features.Teleport.Obstacle(null) == null)
                {
                    var home = Scene.GetWakeUpDestination();
                    Add(new Leg() { From = here, To = Extra(home.transform.position, home.GetRegionSetId(), true), Length = MapTeleportCosts, By = By.Home });
                }
                foreach (var player in Globals.Players.Values.Where(p => !p.IsLocal && Tasks.Find(p.ID) != null && Features.Teleport.Obstacle(p.ID) == null))
                {
                    Add(new Leg() { From = here, To = Extra(player.transform.position, player.CurrentRegionSet, false), Length = MapTeleportCosts, By = By.Player, Player = player.ID });
                }
                Measure(here);
            }

            /// <param name="stays">Whether it will still be there in the next survey.</param>
            private Spot Extra(Vector3 place, RegionRegistry.RegionSetId set, bool stays)
            {
                var key = new KeyValuePair<Vector3, RegionRegistry.RegionSetId>(place, set);
                if (!stays || !s_Extra.TryGetValue(key, out var spot))
                {
                    spot = new Spot() { Place = place, Set = set, IsExtra = stays };
                    if (stays) s_Extra.Add(key, spot);
                }
                if (m_Extra.Contains(spot)) return spot; // two teleporters lead there
                m_Extra.Add(spot);
                foreach (var next in SpotsAt(set, place)) Add(new Leg() { From = spot, To = next, Length = Between(next, place) });
                return spot;
            }

            private void Add(Leg leg)
            {
                if (!m_Now.TryGetValue(leg.From, out var legs)) m_Now.Add(leg.From, legs = new List<Leg>());
                legs.Add(leg);
            }

            /// <summary>It may stand where none of the leaps on the map begins, so it looks for others from here, to where it can't walk.</summary>
            private void LeapFrom(Spot here, Paths.Reach reach, ICollection<Spot> notTo)
            {
                foreach (var spot in SpotsAround(here.Set, here.Place, Leaps.Furthest))
                {
                    if (notTo?.Contains(spot) == true || reach.LengthTo(spot.Place) < float.PositiveInfinity) continue;
                    var kind = Leaps.IsPossible(here.Place, spot.Place, Leaps.Kind.Jump, out _) ? By.Jump : By.Jetpack;
                    if (kind == By.Jetpack && (!Scene.PlayerState.model.hasJetpack || !Leaps.IsPossible(here.Place, spot.Place, Leaps.Kind.Jetpack, out _))) continue;
                    Add(new Leg() { From = here, To = spot, Length = Vector3.Distance(here.Place, spot.Place) + (kind == By.Jump ? JumpCosts : FlightCosts), By = kind });
                }
            }

            private void AddTeleporters()
            {
                var network = Scene.TeleportNetwork;
                bool isOnTrack = Features.Teleport.Obstacle(null) != null;
                foreach (var gone in s_OnTrack.Keys.Where(exit => exit == null).ToList()) s_OnTrack.Remove(gone);
                foreach (var source in Resources.FindObjectsOfTypeAll<TeleportSource>())
                {
                    // Those with a generator are Nimble Valley's, which has rules of its own: they are only for getting out, should it have ended up there
                    if (!source.gameObject.scene.IsValid() || source.transform.lossyScale == Vector3.zero) continue;
                    if (source.blockingGenerator != null && (!isOnTrack || source.blockingGenerator.model == null)) continue; // without a model it hasn't been near yet, and can't be asked
                    if (!source.IsLinkActive()) continue;
                    var region = source.GetComponentInParent<Region>(true);
                    if (region == null || !IsThere(source, region)) continue;
                    var exits = network.GetDestinations(source.destinationSetName).Where(exit => !IsOnTrack(exit) && exit.IsLinkActive()).ToList();
                    if (exits.Count == 0) continue;
                    var entrance = new Spot() { Place = source.transform.position, Set = region.setId };
                    foreach (var spot in SpotsAt(entrance.Set, entrance.Place)) Add(new Leg() { From = spot, To = entrance, Length = Between(spot, entrance.Place), Teleporter = source });
                    foreach (var exit in exits) // if there are several, chance decides
                    {
                        Add(new Leg() { From = entrance, To = Extra(exit.transform.position, exit.regionSetId, true), Length = TeleporterCosts * exits.Count, By = By.Teleporter, Teleporter = source });
                    }
                }
            }

            /// <summary>Whether it isn't switched off, as those to the vaults are until they have been found. Its whole region is when nobody is near, which doesn't count.</summary>
            private static bool IsThere(TeleportSource source, Region region)
            {
                for (var part = source.transform; part != null && part.gameObject != region.root && part != region.transform; part = part.parent) if (!part.gameObject.activeSelf) return false;
                return true;
            }

            /// <summary>Whether it is one of Nimble Valley's tracks. Mochi's manor is in the same zone, but only the tracks have teleporters with a generator.</summary>
            private static bool IsOnTrack(TeleportDestination exit)
            {
                if (s_OnTrack.TryGetValue(exit, out bool isOnTrack)) return isOnTrack;
                var cell = exit.GetComponentInParent<CellDirector>(true);
                return s_OnTrack[exit] = cell != null && cell.GetComponentsInChildren<TeleportSource>(true).Any(source => source.blockingGenerator != null);
            }

            private void Measure(Spot here)
            {
                var open = new Heap<Spot>();
                m_Lengths.Add(here, 0);
                open.Add(here, 0);
                var done = new HashSet<Spot>();
                while (open.Count > 0)
                {
                    var spot = open.Take();
                    if (!done.Add(spot)) continue;
                    if (spot != here && !Gates.AreOpenTo(spot.Place)) // a jetpack could get around some of the gates
                    {
                        if (m_Before[spot].By != By.Player) m_Closed.Add(spot); // to a player it goes wherever they are, and from there only home or to another
                        continue;
                    }
                    foreach (var leg in m_Now.TryGetValue(spot, out var now) ? spot.Legs.Concat(now) : spot.Legs)
                    {
                        float length = m_Lengths[spot] + leg.Length;
                        if ((m_Lengths.TryGetValue(leg.To, out float known) && known <= length) || !IsUsable(leg)) continue;
                        m_Lengths[leg.To] = length;
                        m_Before[leg.To] = leg;
                        open.Add(leg.To, length);
                    }
                }
            }

            /// <summary>How far it is to a place, or infinitely far if there is no way.</summary>
            public float LengthTo(Vector3 place, RegionRegistry.RegionSetId set) => Last(place, set, null, out float length) == null ? float.PositiveInfinity : length;

            private Spot Last(Vector3 place, RegionRegistry.RegionSetId set, ICollection<Spot> notBy, out float length)
            {
                Spot last = null;
                length = float.PositiveInfinity;
                // If it can't get to those that are closest to the place, it can't get there either, only below it for example
                var near = SpotsAround(set, place).ToList();
                float most = near.Select(spot => Between(spot, place)).DefaultIfEmpty(float.PositiveInfinity).Min() + SpotWithin * OffTheMap;
                foreach (var spot in near.Concat(m_Extra.Where(extra => extra.Set == set)).Where(spot => Between(spot, place) <= most))
                {
                    if (!m_Lengths.TryGetValue(spot, out float before) || m_Closed.Contains(spot) || before + Between(spot, place) >= length || (notBy != null && (spot == m_Here || notBy.Contains(spot)))) continue;
                    length = before + Between(spot, place);
                    last = spot;
                }
                return last;
            }

            /// <summary>The way to where the place is near, or null if there is none.</summary>
            /// <param name="notBy">The ends of ways that it has tried in vain. Null: it may be near already.</param>
            public List<Leg> WayTo(Vector3 place, RegionRegistry.RegionSetId set, ICollection<Spot> notBy = null)
            {
                var last = Last(place, set, notBy, out _);
                if (last == null) return null;
                var way = new List<Leg>();
                for (var spot = last; m_Before.TryGetValue(spot, out var leg); spot = leg.From) way.Add(leg);
                way.Reverse();
                return way;
            }
        }
    }
}
