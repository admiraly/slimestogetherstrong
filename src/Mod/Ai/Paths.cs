using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using UnityEngine;

namespace SRMultiplayer.Ai
{
    /// <summary>
    /// Finds the way for the AI player. The game has no map of where one can walk, so this feels its way over the ground in small steps with
    /// the same body and the same obstacles as the player's (A* on a grid whose squares are only looked at when they are needed).
    /// </summary>
    public static class Paths
    {
        public const float StepHeight = 0.45f; // higher than that takes a jump
        public const float ThingSize = 1; // metres: of most things that aren't in the vacpack
        private const float Cell = 0.75f, JumpHeight = 1.6f, Drop = 5, Steepest = 0.72f; // cos of 44 degrees
        private const int MaxSquares = 15000;
        private const float WorthGoing = 10; // metres closer
        private const double MillisecondsPerFrame = 6;
        private const float JumpCosts = 2, EdgeCosts = 3; // metres it would rather walk
        private const float Impatience = 1.3f; // how much it prefers squares closer to the goal: far faster, and the way is hardly longer

        private static readonly Stopwatch s_Clock = new Stopwatch();
        private static int s_Obstacles;
        private static float s_Radius, s_Height, s_Eyes;
        private static Vector3 s_Nozzle; // of the vacpack, as seen from the eyes
        private static List<Collider> s_Deadly;

        private struct Square : IEquatable<Square>
        {
            public int X, Y, Z;
            public bool Equals(Square other) => X == other.X && Y == other.Y && Z == other.Z;
            public override bool Equals(object other) => other is Square square && Equals(square);
            public override int GetHashCode() => (X * 73856093) ^ (Y * 19349663) ^ (Z * 83492791);
        }

        private class Node
        {
            public Vector3 Place;
            public Node Before;
            public float Length;
            public bool Closed, IsEdge;
        }

#if DEBUG
        /// <summary>For each of the eight ways from here: where one would stand, or what is against it.</summary>
        internal static IEnumerable<string> ProbeForTests(Vector3 from)
        {
            yield return $"layers {System.Convert.ToString(s_Obstacles, 2)} radius {s_Radius} height {s_Height} stands={StandAt(from, out from)} at {from}";
            for (int i = 0; i < 8; i++)
            {
                var to = from + Quaternion.Euler(0, i * 45, 0) * Vector3.forward * Cell;
                string what = $"{i * 45}: ";
                if (!Physics.Raycast(to + Vector3.up * (JumpHeight + 0.1f), Vector3.down, out var ground, JumpHeight + 0.1f + Drop, s_Obstacles, QueryTriggerInteraction.Ignore)) { yield return what + "no ground"; continue; }
                what += $"ground {ground.point.y - from.y:0.00} normal {ground.normal.y:0.00} {ground.collider.name}/{LayerMask.LayerToName(ground.collider.gameObject.layer)} deadly={IsDeadly(ground.point)}";
                what += " inside=" + string.Join(",", Physics.OverlapCapsule(Low(ground.point), High(ground.point), s_Radius * 0.9f, s_Obstacles, QueryTriggerInteraction.Ignore).Select(c => c.name + "/" + LayerMask.LayerToName(c.gameObject.layer)));
                yield return what + $" step={StepTo(from, to, out _)}";
            }
        }
#endif

#if DEBUG
        internal static Vector3Int SquareForTests(Vector3 place) { var square = SquareOf(place); return new Vector3Int(square.X, square.Y, square.Z); }
#endif

        /// <summary>The middles of the eight squares around this one.</summary>
        internal static IEnumerable<Vector3> Around(Vector3 place)
        {
            for (int x = -1; x <= 1; x++)
            {
                for (int z = -1; z <= 1; z++)
                {
                    if (x != 0 || z != 0) yield return new Vector3((Mathf.Round(place.x / Cell) + x) * Cell, place.y, (Mathf.Round(place.z / Cell) + z) * Cell);
                }
            }
        }

        /// <summary>Whether the last search found a way.</summary>
        public static bool Found { get; private set; }

        internal static void Awake(vp_FPController legs, Transform eyes, Transform nozzle)
        {
            s_Eyes = eyes.position.y - legs.transform.position.y;
            s_Nozzle = eyes.InverseTransformPoint(nozzle.position);
            s_Obstacles = 0;
            foreach (int layer in Enumerable.Range(0, 32))
            {
                if (!Physics.GetIgnoreLayerCollision(vp_Layer.Player, layer) && !IsForMovingThings(layer)) s_Obstacles |= 1 << layer;
            }
            s_Radius = legs.CharacterController.radius;
            s_Height = legs.CharacterController.height;
            // Also the seas in other parts of the world, which are inactive from here
            s_Deadly = Resources.FindObjectsOfTypeAll<KillOnTrigger>().Where(k => k.gameObject.scene.IsValid()).Select(k => k.GetComponent<Collider>()).Where(c => c != null).ToList();
        }

        private static bool IsForMovingThings(int layer) =>
            layer == vp_Layer.Player || layer == vp_Layer.Launched || layer == vp_Layer.Held || layer == vp_Layer.Actor || layer == vp_Layer.ActorIgnorePlayer || layer == vp_Layer.ActorEchoes ||
            layer == vp_Layer.Beatrix || layer == vp_Layer.VacCone || layer == vp_Layer.Drone || layer == vp_Layer.RaycastOnly || layer == vp_Layer.IgnoreRaycast;

        /// <summary>Whether nothing solid is in between, apart from the thing itself.</summary>
        /// <param name="size">How far from there it still is the thing itself.</param>
        public static bool IsClear(Vector3 from, Vector3 to, float size = ThingSize)
        {
            var way = to - from;
            return way.magnitude <= size || !Physics.Raycast(from, way, way.magnitude - size, s_Obstacles, QueryTriggerInteraction.Ignore);
        }

        /// <summary>Whether someone who stands here can get at something: they see it, and their vacpack does too, which is beside them and must not touch it.</summary>
        /// <param name="size">How large it is. 0: it is only a place, which they have to see.</param>
        internal static bool CanGetAt(Vector3 feet, Vector3 to, float size)
        {
            const float Closest = 0.8f; // metres
            var eyes = feet + Vector3.up * s_Eyes;
            if (size <= 0 || to == eyes) return IsClear(eyes, to);
            var nozzle = eyes + Quaternion.LookRotation(to - eyes) * s_Nozzle;
            return Vector3.Distance(nozzle, to) > Closest && IsClear(eyes, to, size) && IsClear(nozzle, to, size);
        }

        /// <summary>The ground under a place, or the place itself if there is none.</summary>
        internal static Vector3 Below(Vector3 place) => Physics.Raycast(place, Vector3.down, out var ground, Drop, s_Obstacles, QueryTriggerInteraction.Ignore) ? ground.point : place;

        /// <summary>Whether someone here stands on something, or would land on it from a jump.</summary>
        public static bool IsAboveGround(Vector3 place) => Physics.Raycast(place + Vector3.up * 0.5f, Vector3.down, 2.5f, s_Obstacles, QueryTriggerInteraction.Ignore);

        /// <summary>
        /// Fills way with the corners from one place to within some metres of the other, where one can see it. There are none if one is there already.
        /// Without a way there, it leads to where one is clearly closer, if there is such a place: from there more of the world is loaded.
        /// </summary>
        public static IEnumerator Find(Vector3 from, Vector3 to, float within, List<Vector3> way, float size = 0)
        {
            way.Clear();
            Found = false;
            bool stands = StandAt(from, out from);
            if (!stands && !StandNear(from, out from)) yield break;
            if (IsOutOfReach(to, within, size))
            {
#if DEBUG
                SRMP.Log($"{to} is out of reach within {within}", "AI");
#endif
                yield break;
            }

            var nodes = new Dictionary<Square, Node>();
            var open = new Heap<Node>();
            var start = new Node() { Place = from };
            nodes.Add(SquareOf(from), start);
            open.Add(start, 0);
            s_Clock.Restart();
            var closest = start;
            while (open.Count > 0 && nodes.Count < MaxSquares)
            {
                if (s_Clock.Elapsed.TotalMilliseconds > MillisecondsPerFrame)
                {
                    yield return null;
                    s_Clock.Restart();
                }
                var node = open.Take();
                if (node.Closed) continue;
                node.Closed = true;
                if (Vector3.Distance(node.Place, to) < Vector3.Distance(closest.Place, to)) closest = node;
                if (Vector3.Distance(node.Place, to) <= within && CanGetAt(node.Place, to, size))
                {
                    Found = true;
                    closest = node;
                    break;
                }
                foreach (var middle in Around(node.Place))
                {
                    if (!StepTo(node.Place, middle, out var place)) continue;
                    var square = SquareOf(place);
                    bool isNew = !nodes.TryGetValue(square, out var next);
                    if (isNew) nodes.Add(square, next = new Node() { IsEdge = IsEdge(place) });
                    float length = node.Length + Vector3.Distance(node.Place, place) + (place.y - node.Place.y > StepHeight ? JumpCosts : 0) + (next.IsEdge ? EdgeCosts : 0);
                    if (!isNew && (next.Closed || next.Length <= length)) continue;
                    next.Place = place;
                    next.Before = node;
                    next.Length = length;
                    open.Add(next, length + Impatience * Vector3.Distance(place, to));
                }
            }

#if DEBUG
            if (!Found) SRMP.Log($"no way from {from} to {to} within {within}: looked at {nodes.Count} squares, closest {closest.Place}", "AI");
#endif
            if (!Found && Vector3.Distance(from, to) - Vector3.Distance(closest.Place, to) < WorthGoing) yield break;
            for (; closest.Before != null; closest = closest.Before) way.Add(closest.Place);
            way.Reverse();
            Straighten(from, way);
            if (!stands) way.Insert(0, from); // on a post, or against something: first off it
        }

        /// <summary>Where one can walk to from some place, and how far that is.</summary>
        internal sealed class Reach
        {
            private readonly Dictionary<Square, float> m_Lengths = new Dictionary<Square, float>();

            /// <summary>Infinitely far if one can't get there.</summary>
            public float LengthTo(Vector3 place)
            {
                var square = SquareOf(place);
                for (int y = -1; y <= 1; y++)
                {
                    if (m_Lengths.TryGetValue(new Square() { X = square.X, Y = square.Y + y, Z = square.Z }, out float length)) return length;
                }
                return float.PositiveInfinity;
            }

            /// <summary>Looks around, up to so many metres of way.</summary>
            public IEnumerator Explore(Vector3 from, float metres)
            {
                m_Lengths.Clear();
                if (!StandAt(from, out from) && !StandNear(from, out from)) yield break;
                var open = new Heap<KeyValuePair<Vector3, float>>();
                m_Lengths.Add(SquareOf(from), 0);
                open.Add(new KeyValuePair<Vector3, float>(from, 0), 0);
                s_Clock.Restart();
                while (open.Count > 0)
                {
                    if (s_Clock.Elapsed.TotalMilliseconds > MillisecondsPerFrame)
                    {
                        yield return null;
                        s_Clock.Restart();
                    }
                    var here = open.Take();
                    if (here.Value > m_Lengths[SquareOf(here.Key)]) continue; // there was a shorter way
                    foreach (var middle in Around(here.Key))
                    {
                        if (!StepTo(here.Key, middle, out var place)) continue;
                        float length = here.Value + Vector3.Distance(here.Key, place);
                        var square = SquareOf(place);
                        if (length > metres || (m_Lengths.TryGetValue(square, out float known) && known <= length)) continue;
                        m_Lengths[square] = length;
                        open.Add(new KeyValuePair<Vector3, float>(place, length), length);
                    }
                }
            }
        }

        /// <summary>Whether there is ground near this place, but nowhere to stand from where one could get at it. Saves looking for a way for a long time.</summary>
        private static bool IsOutOfReach(Vector3 to, float within, float size)
        {
            bool isLoaded = false;
            foreach (var ground in GroundNear(to, within))
            {
                isLoaded = true;
                if (CanReachFrom(ground, to, within, size, out _)) return false;
            }
            return isLoaded;
        }

        /// <summary>The best place to stand for getting at something, out in the open, or null.</summary>
        /// <param name="notFrom">Another side than this is better.</param>
        internal static Vector3? PlaceFor(Vector3 to, float within, Vector3? notFrom, float size)
        {
            const float BestFrom = 2, OtherSide = 1.5f; // metres
            foreach (var ground in GroundNear(to, within).OrderBy(ground => Mathf.Abs(Vector3.Distance(ground, to) - BestFrom) - (notFrom == null ? 0 : Vector3.Distance(ground, notFrom.Value))))
            {
                if (notFrom != null && Vector3.Distance(ground, notFrom.Value) < OtherSide) continue;
                // From the other side too, as one sees out of a rock but not into it
                if (CanReachFrom(ground, to, within, size, out var place) && !IsInRock(place) && IsClear(to, place + Vector3.up * s_Eyes)) return place;
            }
            return null;
        }

        /// <summary>Whether what someone here shoots gets into an opening: it is thicker than a line, and would bounce off what is around it.</summary>
        /// <param name="opening">How far around that place it counts as in.</param>
        private static bool FitsInto(Vector3 feet, Vector3 to, float opening)
        {
            const float Thickness = 0.4f; // metres around its middle, with something to spare
            var eyes = feet + Vector3.up * s_Eyes;
            var nozzle = eyes + Quaternion.LookRotation(to - eyes) * s_Nozzle;
            return !Physics.SphereCast(nozzle, Thickness, to - nozzle, out _, Mathf.Max(0, Vector3.Distance(nozzle, to) - opening), s_Obstacles, QueryTriggerInteraction.Ignore);
        }

        /// <summary>From where to shoot into an opening, or null if there is no such place: not too close, and so that it doesn't matter if one stands a bit beside it.</summary>
        /// <param name="notFrom">Where that has gone wrong.</param>
        internal static Vector3? PlaceToShootFrom(Vector3 to, float within, float opening, ICollection<Vector3> notFrom)
        {
            const float BestFrom = 2.5f, Beside = 0.6f, OtherPlace = 1.5f; // metres
            var from = Body.Position;
            bool IsGood(Vector3 place) => CanGetAt(place, to, ThingSize) && FitsInto(place, to, opening);
            Vector3? best = null;
            foreach (var ground in GroundNear(to, within).OrderBy(ground => Mathf.Abs(Vector3.Distance(ground, to) - BestFrom) + Vector3.Distance(ground, from) / 4))
            {
                if (notFrom.Any(other => Vector3.Distance(ground, other) < OtherPlace) || !CanReachFrom(ground, to, within, ThingSize, out var place) || IsInRock(place) || !IsGood(place)) continue;
                if (Enumerable.Range(0, 4).All(side => IsGood(place + Quaternion.Euler(0, side * 90, 0) * Vector3.forward * Beside))) return place;
                best = best ?? place;
            }
            return best;
        }

        private static IEnumerable<Vector3> GroundNear(Vector3 to, float within)
        {
            int reach = Mathf.CeilToInt(within / Cell);
            for (int x = -reach; x <= reach; x++)
            {
                for (int z = -reach; z <= reach; z++)
                {
                    var above = to + new Vector3(x * Cell, within, z * Cell);
                    foreach (var ground in Physics.RaycastAll(above, Vector3.down, within * 2 + Drop, s_Obstacles, QueryTriggerInteraction.Ignore)) yield return ground.point;
                }
            }
        }

        private static bool CanReachFrom(Vector3 ground, Vector3 to, float within, float size, out Vector3 place)
        {
            place = ground;
            return Vector3.Distance(ground, to) <= within && StandAt(ground, out place) && Vector3.Distance(place, to) <= within && CanGetAt(place, to, size);
        }

        // Rocks and hills are hollow: there is ground in them, with only the back of a surface above it
        internal static bool IsInRock(Vector3 place)
        {
            bool before = Physics.queriesHitBackfaces;
            Physics.queriesHitBackfaces = false;
            bool open = !Physics.Raycast(place + Vector3.up, Vector3.up, out var ceiling, 100, s_Obstacles, QueryTriggerInteraction.Ignore);
            Physics.queriesHitBackfaces = true;
            bool any = Physics.Raycast(place + Vector3.up, Vector3.up, out var surface, 100, s_Obstacles, QueryTriggerInteraction.Ignore);
            Physics.queriesHitBackfaces = before;
            return any && (open || surface.distance < ceiling.distance - 0.01f);
        }

        private static Square SquareOf(Vector3 place) => new Square() { X = Mathf.RoundToInt(place.x / Cell), Y = Mathf.RoundToInt(place.y), Z = Mathf.RoundToInt(place.z / Cell) };

        private const float HeldUpSeconds = 60, HeldUpAround = 0.6f, HeldUpHeight = 1.5f; // metres

        private static readonly List<KeyValuePair<Vector3, float>> s_HeldUp = new List<KeyValuePair<Vector3, float>>(); // places, and until when

        /// <summary>Something here holds it up on the way there that this doesn't see: for a while the ways go around it.</summary>
        internal static void HoldUp(Vector3 at, Vector3 towards)
        {
            var way = towards - at;
            way.y = 0;
            s_HeldUp.RemoveAll(place => place.Value < Time.time);
            s_HeldUp.Add(new KeyValuePair<Vector3, float>(at + way.normalized * Mathf.Min(way.magnitude, Cell), Time.time + HeldUpSeconds));
        }

        private static bool IsHeldUpAt(Vector3 place)
        {
            foreach (var other in s_HeldUp)
            {
                var way = other.Key - place;
                if (other.Value > Time.time && Mathf.Abs(way.y) < HeldUpHeight && way.x * way.x + way.z * way.z < HeldUpAround * HeldUpAround) return true;
            }
            return false;
        }

        /// <summary>Whether one can go from one place to the next in a straight line, and where one then stands.</summary>
        internal static bool StepTo(Vector3 from, Vector3 to, out Vector3 place)
        {
            to.y = from.y;
            if (!StandAt(to, out place) || IsHeldUpAt(place)) return false;
            var way = place - from;
            float height = Mathf.Max(from.y, place.y) - from.y;
            way.y = 0;
            return !Physics.CapsuleCast(Low(from) + Vector3.up * height, High(from) + Vector3.up * height, s_Radius * 0.9f, way, way.magnitude, s_Obstacles, QueryTriggerInteraction.Ignore);
        }

        /// <summary>Whether its body can move in a straight line from one place to the other, without touching anything.</summary>
        internal static bool IsFree(Vector3 from, Vector3 to)
        {
            var way = to - from;
            return !Physics.CapsuleCast(Low(from), High(from), s_Radius * 0.9f, way, way.magnitude, s_Obstacles, QueryTriggerInteraction.Ignore);
        }

        /// <summary>Every surface in a column below a place, from the top.</summary>
        internal static IEnumerable<Vector3> SurfacesBelow(Vector3 above, float depth) =>
            Physics.RaycastAll(above, Vector3.down, depth, s_Obstacles, QueryTriggerInteraction.Ignore).Where(ground => ground.normal.y >= Steepest).Select(ground => ground.point).OrderByDescending(ground => ground.y);

        /// <summary>The ground at or below a place, if one can stand there.</summary>
        internal static bool StandAt(Vector3 at, out Vector3 place)
        {
            place = at;
            if (!Physics.Raycast(at + Vector3.up * (JumpHeight + 0.1f), Vector3.down, out var ground, JumpHeight + 0.1f + Drop, s_Obstacles, QueryTriggerInteraction.Ignore)) return false;
            if (ground.normal.y < Steepest || ground.collider.gameObject.layer == vp_Layer.Mountains) return false;
            place = ground.point;
            return !IsDeadly(place) && !Physics.CheckCapsule(Low(place), High(place), s_Radius * 0.9f, s_Obstacles, QueryTriggerInteraction.Ignore);
        }

        private static bool StandNear(Vector3 at, out Vector3 place)
        {
            for (int i = 0; i < 16; i++)
            {
                if (StandAt(at + Quaternion.Euler(0, i * 45, 0) * Vector3.forward * (i < 8 ? Cell : Cell * 2), out place)) return true;
            }
            place = at;
            return false;
        }

        // The middle of the body's lower and upper ball. The lower one is a bit higher than the body's, for slopes and small steps
        private static Vector3 Low(Vector3 place) => place + Vector3.up * (s_Radius + 0.2f);
        private static Vector3 High(Vector3 place) => place + Vector3.up * (s_Height - s_Radius);

        /// <summary>Whether one more step could be a deep fall.</summary>
        internal static bool IsEdge(Vector3 place)
        {
            for (int side = 0; side < 4; side++)
            {
                var next = place + Quaternion.Euler(0, side * 90, 0) * Vector3.forward * Cell * 1.4f + Vector3.up;
                if (!Physics.Raycast(next, Vector3.down, out var ground, 3, s_Obstacles, QueryTriggerInteraction.Ignore) || IsDeadly(ground.point)) return true;
            }
            return false;
        }

        private static bool IsDeadly(Vector3 place)
        {
            foreach (var sea in s_Deadly)
            {
                if (sea != null && sea.enabled && sea.gameObject.activeInHierarchy && sea.bounds.Contains(place + Vector3.up * 0.3f)) return true;
            }
            return false;
        }

        /// <summary>Leaves out the corners between which one can walk straight, away from deep falls.</summary>
        private static void Straighten(Vector3 from, List<Vector3> way)
        {
            const int Furthest = 16;
            int kept = 0;
            for (int i = 0; i < way.Count;)
            {
                int next = i;
                for (int j = Mathf.Min(way.Count - 1, i + Furthest); j > i; j--)
                {
                    if (!IsStraight(from, way[j])) continue;
                    next = j;
                    break;
                }
                from = way[kept++] = way[next];
                i = next + 1;
            }
            way.RemoveRange(kept, way.Count - kept);
        }

        private static bool IsStraight(Vector3 from, Vector3 to)
        {
            var flat = new Vector3(to.x - from.x, 0, to.z - from.z);
            int steps = Mathf.CeilToInt(flat.magnitude / Cell);
            for (int i = 1; i <= steps; i++)
            {
                if (!StepTo(from, new Vector3(to.x - flat.x * (steps - i) / steps, 0, to.z - flat.z * (steps - i) / steps), out var place) || Mathf.Abs(place.y - from.y) > StepHeight || IsEdge(place)) return false;
                from = place;
            }
            return Mathf.Abs(from.y - to.y) < 0.5f;
        }
    }
}
