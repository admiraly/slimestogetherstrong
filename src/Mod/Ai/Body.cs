using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MonomiPark.SlimeRancher.Regions;
using SRMultiplayer.Features;
using UnityEngine;

namespace SRMultiplayer.Ai
{
    /// <summary>The AI player's legs and eyes: where it goes and looks.</summary>
    public static class Body
    {
        private const float TurnSpeed = 540; // degrees per second
        private const float NextCorner = 0.5f, LastCorner = 0.1f, RunFrom = 8, SlowsDownAt = 3, RanPast = 1.5f; // metres
        private const float JumpAfter = 0.8f, RethinkAfter = 2.5f;
        private const int Rethinks = 2, Waits = 10, SitesTried = 3;
        private const float Closer = 0.9f; // than it has to, to things: they may move a little
        private const float LoadSeconds = 10, AwakeSeconds = 1.5f, StopSeconds = 1.5f;
        private const float StillSpeed = 0.3f; // metres per second
        private const int StopTries = 3;

        private static Vector3? s_LookAt;
        private static vp_FPCamera s_Eyes;
        private static vp_FPController s_Legs;

        public static Vector3 Position => s_Legs.transform.position;
        public static Vector3 EyePosition => s_Eyes.transform.position;

        /// <summary>Whether the last walk got there.</summary>
        public static bool Arrived { get; private set; }

        internal static void Awake()
        {
            var player = SRSingleton<SceneContext>.Instance.Player;
            s_Eyes = player.GetComponentInChildren<vp_FPCamera>();
            s_Legs = player.GetComponent<vp_FPController>();
            s_LookAt = null;
            Paths.Awake(s_Legs, s_Eyes.transform, Hands.Vacpack.vacOrigin.transform);
            Surroundings.Awake();
        }

        internal static void Update(float deltaTime)
        {
            if (s_LookAt == null || s_LookAt.Value == EyePosition) return;
            var wanted = Quaternion.LookRotation(s_LookAt.Value - EyePosition).eulerAngles;
            float step = TurnSpeed * deltaTime;
            s_Eyes.SetRotation(new Vector2(Mathf.MoveTowardsAngle(s_Eyes.Pitch, wanted.x, step), Mathf.MoveTowardsAngle(s_Eyes.Yaw, wanted.y, step)), false);
        }

        public static void LookAt(Vector3 place) => s_LookAt = place;

        /// <summary>Looks at a place as high as its eyes, for walking there.</summary>
        private static void LookTowards(Vector3 place) => LookAt(new Vector3(place.x, EyePosition.y, place.z));

        public static bool IsLookingAt(Vector3 place, float degrees) => Vector3.Angle(s_Eyes.transform.forward, place - EyePosition) < degrees;

        public static Vector3 Forward => s_Eyes.transform.forward;

        public static float DistanceTo(Vector3 place) => Vector3.Distance(Position, place);

        /// <summary>
        /// Walks to within some metres of a place that may move, around what's in the way. Gives up when there is no way there.
        /// </summary>
        /// <param name="enough">Checked on the way: whether there is no need to go on.</param>
        /// <param name="size">How large the thing there is that it wants to get at. 0: it only wants to go there.</param>
        public static IEnumerator WalkTo(Func<Vector3> place, float within, Func<bool> enough = null, float size = 0)
        {
            Arrived = false;
            var way = new List<Vector3>();
            float nearest = float.PositiveInfinity;
            for (int rethinks = 0, waits = 0; rethinks <= Rethinks;)
            {
                var goal = place();
                if (IsThere(goal, within, size)) { Stop(); Arrived = true; yield break; }
                yield return Paths.Find(Position, goal, size > 0 ? within * Closer : within, way, size);
                if (!Paths.Found && way.Count == 0) { Stop(); yield break; }
                if (way.Count == 0) // it is there, but in the air, or can't see the place from here yet
                {
#if DEBUG
                    if (waits == 3) LogHeldUp(goal);
#endif
                    if (++waits > Waits) { Stop(); yield break; }
                    Walk(goal == Position ? Forward : goal - Position, false, false); // it may stand on a slime
                    yield return 0.2f;
                    continue;
                }

                bool moved = false, stuck = false;
                var before = Position; // the corner it comes from
                float closest = float.MaxValue, since = Time.time;
                for (int corner = 0; corner < way.Count && !moved && !stuck;)
                {
                    if (enough != null && enough()) { Stop(); yield break; }
                    // The last corner is only just close enough to the goal, so it goes right up to it
                    bool isLast = corner == way.Count - 1;
                    if (isLast && IsThere(goal, within, size)) break;
                    var step = way[corner] - Position;
                    float height = step.y;
                    step.y = 0;
                    if ((step.magnitude < (isLast ? LastCorner : NextCorner) || (step.magnitude < RanPast && Vector3.Dot(step, way[corner] - before) < 0)) && Mathf.Abs(height) < 1.5f)
                    {
                        before = way[corner];
                        corner++;
                        closest = float.MaxValue;
                        since = Time.time;
                        continue;
                    }

                    if (step.magnitude < closest - 0.2f) { closest = step.magnitude; since = Time.time; }
                    float slow = Time.time - since;
                    bool jump = (height > Paths.StepHeight && step.magnitude < 1.5f) || (slow > JumpAfter && slow < JumpAfter + 0.4f);
                    stuck = slow > RethinkAfter;
#if DEBUG
                    if (slow > 0.4f && slow - Time.deltaTime <= 0.4f) LogHeldUp(way[corner]);
#endif
                    if (stuck && rethinks == Rethinks) // it stands somewhere it can't walk out of: the next corner is a place where it can stand
                    {
                        SRMP.Log($"Stuck at {Position}, going on at {way[corner]}", "AI");
                        s_Legs.SetPosition(way[corner]);
                        s_Legs.Stop();
                    }
                    moved = Vector3.Distance(goal, place()) > Mathf.Max(1.5f, within / 2);

                    LookTowards(way[corner]);
                    Walk(step, Remaining(way, corner) > RunFrom && (step.magnitude > SlowsDownAt || IsAhead(way, corner)), jump);
                    yield return null;
                }
                // It may have gone all the way and still not see the place. A part of a long way brings it closer, though
                float left = Vector3.Distance(Position, goal);
                if (moved || Vector3.Distance(goal, place()) > 0.2f) nearest = float.PositiveInfinity;
                else if (stuck || left > nearest - 1)
                {
#if DEBUG
                    if (!stuck) SRMP.Log($"went all the way to {goal} but isn't there: at {Position}, within {within}, clear={Paths.CanGetAt(Position, goal, size)}, {way.Count} corners, last {way[way.Count - 1]}", "AI");
#endif
                    rethinks++;
                }
                else nearest = left;
                Stop();
            }
        }

        /// <summary>Walks there and comes to a stop, for what it can't do while it is still sliding. When it slides too far it goes back.</summary>
        public static IEnumerator WalkAndStop(Func<Vector3> place, float within, float size = 0)
        {
            for (int tries = 0; tries < StopTries; tries++)
            {
                yield return WalkTo(place, within, null, size);
                if (!Arrived) yield break;
                yield return StandStill();
                if (IsThere(place(), within, size)) yield break;
            }
        }

        /// <summary>Waits until it has come to a stop: from a run it slides for metres.</summary>
        public static IEnumerator StandStill()
        {
            for (float until = Time.time + StopSeconds; s_Legs.CharacterController.velocity.magnitude > StillSpeed && Time.time < until;) yield return null;
        }

        private static bool IsThere(Vector3 goal, float within, float size) => Vector3.Distance(Position, goal) <= within && Paths.CanGetAt(Position, goal, size);

#if DEBUG
        internal static void LogHeldUp(Vector3 corner)
        {
            var ground = s_Legs.m_GroundHit.collider;
            var near = Physics.OverlapSphere(Position + Vector3.up, 0.9f, ~0, QueryTriggerInteraction.Ignore);
            SRMP.Log($"held up at {Position} on the way to {corner}, grounded={s_Legs.Grounded} on {(ground == null ? "nothing" : ground.name)}, speed {s_Legs.CharacterController.velocity}, near {string.Join(", ", System.Linq.Enumerable.Select(near, c => c.name + "/" + LayerMask.LayerToName(c.gameObject.layer)))}", "AI");
        }
#endif

        private static float Remaining(List<Vector3> way, int corner)
        {
            float length = Vector3.Distance(Position, way[corner]);
            for (; corner < way.Count - 1; corner++) length += Vector3.Distance(way[corner], way[corner + 1]);
            return length;
        }

        /// <summary>Whether it goes on in much the same direction after this corner, so that it can keep running.</summary>
        private static bool IsAhead(List<Vector3> way, int corner)
        {
            if (corner == way.Count - 1) return false;
            Vector3 now = way[corner] - Position, then = way[corner + 1] - way[corner];
            now.y = then.y = 0;
            return Vector3.Angle(now, then) < 40;
        }

        /// <summary>One frame of walking, in whatever direction it looks.</summary>
        private static void Walk(Vector3 direction, bool run, bool jump)
        {
            var way = Quaternion.Euler(0, -s_Eyes.Yaw, 0) * direction.normalized;
            Hands.Press(SRInput.Actions.horizontalPos, Mathf.Max(0, way.x));
            Hands.Press(SRInput.Actions.horizontalNeg, Mathf.Max(0, -way.x));
            Hands.Press(SRInput.Actions.verticalPos, Mathf.Max(0, way.z));
            Hands.Press(SRInput.Actions.verticalNeg, Mathf.Max(0, -way.z));
            Hands.Press(SRInput.Actions.run, run && SRSingleton<SceneContext>.Instance.PlayerState.GetCurrEnergy() > 10 ? 1 : 0);
            Hands.Press(SRInput.Actions.jump, jump ? 1 : 0);
        }

        /// <summary>It can't get where it was going.</summary>
        internal static void GiveUp()
        {
            Stop();
            Arrived = false;
        }

        public static void Stop() => Walk(Vector3.zero, false, false);

        /// <summary>Teleports home or to a player, as from the map, and waits until it is there.</summary>
        public static IEnumerator Teleport(byte? player)
        {
            Arrived = false;
            Stop();
            var teleport = Features.Teleport.Instance;
            teleport.Go(player);
            while (teleport.IsBusy) yield return null;
            Arrived = teleport.HasArrived;
            yield return 0.5f; // the ground loads
        }

        /// <summary>Teleports to something on another part of the ranch: to the free gadget site there that is closest to it, where the ground is flat.</summary>
        internal static IEnumerator TeleportTo(Component thing)
        {
            Arrived = false;
            Stop();
            var region = Ranch.RegionOf(thing);
            var sites = region.GetComponentsInChildren<GadgetSite>(true).Where(s => !s.HasAttached()).OrderBy(s => Vector3.Distance(s.transform.position, thing.transform.position)).Take(SitesTried).Select(s => s.transform.position).ToList();
            foreach (var site in sites)
            {
                var place = site + Vector3.up * 0.2f;
                Features.Teleport.Instance.ArriveAt(place, region.setId);
                if (!Features.Teleport.Instance.HasArrived) yield break;
                for (float until = Time.time + LoadSeconds; region.Hibernated && Time.time < until;) yield return 0.1f;
                yield return 0.5f;
                s_Legs.SetPosition(place); // it may have fallen before there was ground
                s_Legs.Stop();
                yield return 0.5f;
                Arrived = !region.Hibernated && Vector3.Distance(Position, place) < 2;
                if (Arrived) yield break;
                SRMP.Log($"Can't stand at {place} in {region.name}: at {Position}, asleep={region.Hibernated}", "AI"); // something has been built or lies there
            }
        }

        /// <summary>Teleports to where it can get at something, wherever in the world that is. Not arrived: it is back where it was.</summary>
        /// <param name="size">How large that is, as for walking.</param>
        /// <param name="notFrom">Where it has tried in vain already.</param>
        internal static IEnumerator TeleportNear(Vector3 thing, RegionRegistry.RegionSetId regionSet, float within, float size, Vector3? notFrom = null)
        {
            Arrived = false;
            Stop();
            var before = Position;
            var setBefore = SRSingleton<SceneContext>.Instance.PlayerState.model.currRegionSetId;
            var above = thing + Vector3.up;
            Features.Teleport.Instance.ArriveAt(above, regionSet);
            if (!Features.Teleport.Instance.HasArrived) yield break;

            var regions = SRSingleton<SceneContext>.Instance.Player.GetComponent<RegionMember>().regions;
            Vector3? place = null;
            for (float start = Time.time, awake = 0; place == null && awake < AwakeSeconds && Time.time < start + LoadSeconds;)
            {
                s_Legs.SetPosition(above); // there may be no ground yet
                s_Legs.Stop();
                yield return null;
                if (regions.Count == 0 || regions.Any(region => region.Hibernated)) continue;
                awake += Time.deltaTime;
                if (awake > 0.5f) place = Paths.PlaceFor(thing, within, notFrom, size);
            }
#if DEBUG
            if (place == null) SRMP.Log($"nowhere to stand near {thing} within {within}, in {string.Join(", ", regions.Select(r => r.name))}", "AI");
#endif
            if (place == null) Features.Teleport.Instance.ArriveAt(before, setBefore);
            else s_Legs.SetPosition(place.Value);
            s_Legs.Stop();
            yield return 0.3f;
            Arrived = place != null;
        }
    }
}
