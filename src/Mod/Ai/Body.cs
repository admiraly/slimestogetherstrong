using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace SRMultiplayer.Ai
{
    /// <summary>The AI player's legs and eyes: where it goes and looks.</summary>
    public static class Body
    {
        private const float TurnSpeed = 540; // degrees per second
        private const float NextCorner = 0.5f, LastCorner = 0.1f, RunFrom = 8, SlowsDownAt = 3, StopsFrom = 6, RanPast = 1.5f; // metres
        private const float Slowest = 0.15f; // of its speed
        private const float JumpAfter = 0.8f, RethinkAfter = 2.5f;
        private const int Rethinks = 4, Waits = 10;
        private const float Closer = 0.9f; // than it has to, to things: they may move a little
        private const float StopSeconds = 1.5f;
        private const float StillSpeed = 0.3f; // metres per second
        private const int StopTries = 3;

        private static Vector3? s_LookAt;
        private static vp_FPCamera s_Eyes;
        private static vp_FPController s_Legs;

        public static Vector3 Position => s_Legs.transform.position;
        public static Vector3 EyePosition => s_Eyes.transform.position;

        /// <summary>Whether the last walk got there.</summary>
        public static bool Arrived { get; private set; }

        /// <summary>How often it has got somewhere else without walking there: by a teleporter, which it may also run into by chance, or because it was knocked out.</summary>
        internal static int Displaced { get; private set; }

        /// <summary>Where it was just before that.</summary>
        internal static Vector3 DisplacedFrom { get; private set; }

        private const float InOneFrame = 12; // metres: more than it can walk or fall

        private static Vector3 s_Was;
        private static MonomiPark.SlimeRancher.Regions.RegionRegistry.RegionSetId s_WasIn;

        private static void NoticeDisplacement()
        {
            var set = SRSingleton<SceneContext>.Instance.PlayerState.model.currRegionSetId;
            if (set != s_WasIn || Vector3.Distance(Position, s_Was) > InOneFrame)
            {
                Displaced++;
                DisplacedFrom = s_Was;
            }
            s_Was = Position;
            s_WasIn = set;
        }

        internal static void Awake()
        {
            var player = SRSingleton<SceneContext>.Instance.Player;
            s_Eyes = player.GetComponentInChildren<vp_FPCamera>();
            s_Legs = player.GetComponent<vp_FPController>();
            s_LookAt = null;
            s_Was = Position;
            s_WasIn = SRSingleton<SceneContext>.Instance.PlayerState.model.currRegionSetId;
            SRSingleton<GameContext>.Instance.OptionsDirector.sprintHold = true; // it holds the button down for as long as it wants to run
            Paths.Awake(s_Legs, s_Eyes.transform, Hands.Vacpack.vacOrigin.transform);
            Surroundings.Awake();
        }

        internal static void Update(float deltaTime)
        {
            s_Clock += deltaTime;
            NoticeDisplacement();
            if (s_LookAt == null || s_LookAt.Value == EyePosition) return;
            var wanted = Quaternion.LookRotation(s_LookAt.Value - EyePosition).eulerAngles;
            float step = TurnSpeed * deltaTime;
            s_Eyes.SetRotation(new Vector2(Mathf.MoveTowardsAngle(s_Eyes.Pitch, wanted.x, step), Mathf.MoveTowardsAngle(s_Eyes.Yaw, wanted.y, step)), false);
        }

        private static float s_Clock; // seconds: it stands still while the AI player does, when time flies for example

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
        /// <param name="stops">It gets slower at the end, so as not to slide past the place.</param>
        public static IEnumerator WalkTo(Func<Vector3> place, float within, Func<bool> enough = null, float size = 0, bool stops = false)
        {
            Arrived = false;
            int displaced = Displaced;
            var way = new List<Vector3>();
            float nearest = float.PositiveInfinity;
            for (int rethinks = 0, waits = 0; rethinks <= Rethinks;)
            {
                if (Displaced != displaced) { Stop(); yield break; }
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
                float closest = float.MaxValue, since = s_Clock;
                for (int corner = 0; corner < way.Count && !moved && !stuck;)
                {
                    if (Displaced != displaced || (enough != null && enough())) { Stop(); yield break; }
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
                        since = s_Clock;
                        continue;
                    }

                    if (step.magnitude < closest - 0.2f) { closest = step.magnitude; since = s_Clock; }
                    float slow = s_Clock - since;
                    bool jump = (height > Paths.StepHeight && step.magnitude < 1.5f) || (slow > JumpAfter && slow < JumpAfter + 0.4f);
                    stuck = slow > RethinkAfter;
                    if (stuck) Paths.HoldUp(Position, way[corner]);
#if DEBUG
                    if (slow > 0.4f && slow - Time.deltaTime <= 0.4f) LogHeldUp(way[corner]);
#endif
                    moved = Vector3.Distance(goal, place()) > Mathf.Max(1.5f, within / 2);

                    LookTowards(way[corner]);
                    float remains = Remaining(way, corner);
                    Walk(step, remains > RunFrom && (step.magnitude > SlowsDownAt || IsAhead(way, corner)), jump, stops && !jump ? Mathf.Clamp(remains / StopsFrom, Slowest, 1) : 1);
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
                yield return WalkTo(place, within, null, size, true);
                if (!Arrived) yield break;
                yield return StandStill();
                Arrived = IsThere(place(), within, size);
                if (Arrived) yield break;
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
        /// <param name="slowly">From 0 to 1.</param>
        private static void Walk(Vector3 direction, bool run, bool jump, float slowly = 1)
        {
            var way = Quaternion.Euler(0, -s_Eyes.Yaw, 0) * direction.normalized * slowly;
            Hands.Press(SRInput.Actions.horizontalPos, Mathf.Max(0, way.x));
            Hands.Press(SRInput.Actions.horizontalNeg, Mathf.Max(0, -way.x));
            Hands.Press(SRInput.Actions.verticalPos, Mathf.Max(0, way.z));
            Hands.Press(SRInput.Actions.verticalNeg, Mathf.Max(0, -way.z));
            Hands.Press(SRInput.Actions.run, run && SRSingleton<SceneContext>.Instance.PlayerState.GetCurrEnergy() > 10 ? 1 : 0);
            Hands.Press(SRInput.Actions.jump, jump ? 1 : 0);
        }

        /// <summary>It is where it was going.</summary>
        internal static void Arrive()
        {
            Stop();
            Arrived = true;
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
            yield return Land();
        }

        private const float LoadSeconds = 0.5f, LandSeconds = 5, WorkFreeSeconds = 0.7f;
        private const int WaysOut = 8;

        /// <summary>
        /// Waits until it has ground under its feet: after a teleport that has to load first, and it may be falling. If it hangs between rocks instead, it
        /// jumps in one direction after the other until it gets out.
        /// </summary>
        internal static IEnumerator Land()
        {
            Stop();
            yield return LoadSeconds;
            for (int i = 0; i < WaysOut; i++)
            {
                for (float until = Time.time + (i == 0 ? LandSeconds : WorkFreeSeconds); !s_Legs.Grounded && Time.time < until;) yield return null;
                if (s_Legs.Grounded) yield break;
                var way = Quaternion.Euler(0, i * 360f / WaysOut, 0) * Vector3.forward;
                for (float until = Time.time + WorkFreeSeconds; !s_Legs.Grounded && Time.time < until;)
                {
                    Walk(way, false, true);
                    yield return null;
                }
                Stop();
            }
        }

        internal static bool IsOnGround => s_Legs.Grounded;

        private const float TakeOffSeconds = 0.3f, HoldsJump = 0.55f, MostInAir = 9, WaitsForEnergy = 12;
        private const float LetsGo = 1, Lands = 2.5f; // metres

        /// <summary>Jumps or flies to a place that it can't walk to, from where it stands: see Leaps. Not arrived: it can't, or it landed somewhere else.</summary>
        internal static IEnumerator Leap(Vector3 to, Leaps.Kind kind)
        {
            Arrived = false;
            int displaced = Displaced;
            LookTowards(to);
            yield return StandStill();
            for (float until = Time.time + StopSeconds; !IsLookingAt(new Vector3(to.x, EyePosition.y, to.z), 10) && Time.time < until;) yield return null;
            var player = SRSingleton<SceneContext>.Instance.PlayerState;
            for (float until = Time.time + WaitsForEnergy; kind == Leaps.Kind.Jetpack && player.GetCurrEnergy() < Leaps.FullEnergy && Time.time < until;) yield return 0.1f;
            if (!Leaps.IsPossible(Position, to, kind, out float wait))
            {
#if DEBUG
                SRMP.Log($"can't leap by {kind} from {Position} to {to}", "AI");
#endif
                yield break;
            }

            bool isAbove = false;
            for (float start = Time.time; Time.time < start + MostInAir;)
            {
                float seconds = Time.time - start;
                var left = to - Position;
                left.y = 0;
                isAbove |= left.magnitude < LetsGo;
                // With the button still down, the jetpack would go on where the jump ends
                bool holds = kind == Leaps.Kind.Jump ? seconds < HoldsJump : !isAbove;
                Walk(left, false, holds, seconds < wait ? 0 : isAbove ? left.magnitude / LetsGo * 0.5f : 1);
                if (Displaced != displaced || (seconds > TakeOffSeconds && s_Legs.Grounded)) break;
                yield return null;
            }
            Stop();
            yield return StandStill();
            Arrived = Vector3.Distance(Position, to) < Lands;
#if DEBUG
            if (!Arrived) SRMP.Log($"leapt by {kind} to {to} after {wait} s, but landed at {Position}", "AI");
#endif
        }
    }
}
