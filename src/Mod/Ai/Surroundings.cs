using System.Collections.Generic;
using System.Linq;
using SRMultiplayer.Networking;
using UnityEngine;

namespace SRMultiplayer.Ai
{
    /// <summary>What the AI player notices around it.</summary>
    public static class Surroundings
    {
        private const float LiesStill = 0.3f; // metres
        private const float LiesFor = 2; // seconds: what someone just dropped or shot isn't lying around yet
        private const float AvoidSeconds = 60, LookForWaterEvery = 5;
        private const float NearGordo = 8; // food there is for the gordo
        private const int MostRemembered = 1000; // before it forgets those that are gone

        private class Lying
        {
            public Vector3 Place;
            public float Since;
        }

        private static readonly Dictionary<int, Lying> s_Lying = new Dictionary<int, Lying>(); // by actor
        private static readonly Dictionary<int, float> s_Avoided = new Dictionary<int, float>(); // by object: until when
        private static List<LiquidSource> s_Water = new List<LiquidSource>();
        private static float s_WaterSeenAt;

        /// <summary>Forgets a world it left.</summary>
        internal static void Awake()
        {
            s_Lying.Clear();
            s_Avoided.Clear();
            s_Water.Clear();
            s_WaterSeenAt = float.NegativeInfinity;
        }

        /// <summary>It couldn't get at this, so it leaves it alone for a while.</summary>
        public static void Avoid(GameObject thing)
        {
            if (thing != null) s_Avoided[thing.GetInstanceID()] = Time.time + AvoidSeconds;
        }

        internal static bool IsAvoided(GameObject thing) => s_Avoided.TryGetValue(thing.GetInstanceID(), out float until) && Time.time < until;

        public static string NameOf(GameObject item) => Identifiable.GetName(Identifiable.GetId(item));

        /// <summary>The nearest plort, crafting material, fruit or vegetable that just lies there and that it has room for.</summary>
        public static GameObject NearestLoose(Vector3 around, float within) =>
            Nearest(Near(around, within).Where(actor => HasLain(actor) && IsLoose(actor)).Select(actor => actor.gameObject));

        public static GameObject NearestTarr(Vector3 around, float within) =>
            Nearest(Near(around, within).Where(actor => Identifiable.IsTarr((Identifiable.Id)actor.Ident)).Select(actor => actor.gameObject));

        public static LiquidSource NearestWater(Vector3 around, float within)
        {
            if (Time.time - s_WaterSeenAt > LookForWaterEvery)
            {
                s_WaterSeenAt = Time.time;
                s_Water = Object.FindObjectsOfType<LiquidSource>().Where(w => w.liquidId == Identifiable.Id.WATER_LIQUID).ToList();
            }
            var near = Nearest(s_Water.Where(w => w != null && w.isActiveAndEnabled && w.Available() && Vector3.Distance(Hands.PlaceIn(w, around), around) < within).Select(w => w.gameObject));
            return near == null ? null : near.GetComponent<LiquidSource>();
        }

        /// <summary>Everything that moves or lies around there.</summary>
        internal static IEnumerable<NetworkActor> Near(Vector3 around, float within) =>
            Globals.Actors.Values.Where(actor => actor != null && actor.gameObject.activeInHierarchy && !actor.IsUsedUp && Vector3.Distance(actor.transform.position, around) < within);

        /// <summary>The nearest of these that it hasn't failed to get lately.</summary>
        public static GameObject Nearest(IEnumerable<GameObject> things) =>
            things.Where(thing => !IsAvoided(thing)).OrderBy(thing => Body.DistanceTo(thing.transform.position)).FirstOrDefault();

        internal static NetworkActor Nearest(IEnumerable<NetworkActor> actors) =>
            actors.Where(actor => !IsAvoided(actor.gameObject)).OrderBy(actor => Body.DistanceTo(actor.transform.position)).FirstOrDefault();

        /// <summary>Whether it was at the same place some time ago. False the first time it is looked at.</summary>
        internal static bool HasLain(NetworkActor actor)
        {
            var place = actor.transform.position;
            if (!s_Lying.TryGetValue(actor.ID, out var lying))
            {
                if (s_Lying.Count >= MostRemembered) foreach (int gone in s_Lying.Keys.Where(id => !Globals.Actors.ContainsKey(id)).ToList()) s_Lying.Remove(gone);
                s_Lying.Add(actor.ID, lying = new Lying() { Since = Time.time, Place = place });
            }
            if (Vector3.Distance(lying.Place, place) > LiesStill)
            {
                lying.Place = place;
                lying.Since = Time.time;
            }
            return Time.time - lying.Since > LiesFor;
        }

        private static bool IsLoose(NetworkActor actor)
        {
            var id = (Identifiable.Id)actor.Ident;
            bool isFood = Identifiable.IsFruit(id) || Identifiable.IsVeggie(id);
            if (!isFood && !Identifiable.IsPlort(id) && !Identifiable.IsCraft(id)) return false;
            if (actor.ResourceCycle != null && actor.ResourceCycle.model.state != ResourceCycle.State.EDIBLE) return false; // still grows, or is rotten
            if (!actor.TryGetComponent(out Vacuumable item) || !item.enabled || !item.canCapture() || item.isCaptive() || item.isHeld()) return false;
            var place = actor.transform.position;
            return Hands.HasRoomFor(id) && !CorralRegion.IsWithin(place) && !(isFood && IsNearGordo(place));
        }

        /// <summary>Whether someone may have put this there for a gordo, which may be asleep. One that has burst is switched off itself.</summary>
        internal static bool IsNearGordo(Vector3 place) => SRSingleton<SceneContext>.Instance.GameModel.AllGordos().Values
            .Any(g => g.gameObj != null && g.gameObj.activeSelf && Vector3.Distance(g.gameObj.transform.position, place) < NearGordo);
    }
}
