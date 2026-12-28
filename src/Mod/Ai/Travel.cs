using System;
using System.Collections;
using System.Collections.Generic;
using MonomiPark.SlimeRancher.Regions;
using UnityEngine;

namespace SRMultiplayer.Ai
{
    /// <summary>Gets the AI player to places far away, along the ways that Ways knows. When it doesn't get through somewhere it looks for another way.</summary>
    internal static class Travel
    {
        private const float Ahead = 40; // metres: how far it feels its way over the ground at a time
        private const float AtSpot = 1.5f, PassesAt = 4, TakesOffAt = 0.5f, InTeleporter = 0.7f; // metres from a spot
        private const float LooksAround = 30; // metres of way
        private const float MovedOn = 5; // metres: what it couldn't get to before, it may get to from here
        private const int Attempts = 12;

        /// <summary>Goes to where a place is near and everything around it is loaded, from where it can walk up to it. Not arrived: there is no way.</summary>
        /// <param name="notBy">The ends of ways that didn't lead to the place after all. This one is added. Null: it may be near already.</param>
        /// <param name="enough">Checked on the way: whether there is no need to go on.</param>
        public static IEnumerator To(Vector3 place, RegionRegistry.RegionSetId set, ICollection<Ways.Spot> notBy = null, Func<bool> enough = null)
        {
            Paths.Reach reach = null;
            var notTo = new HashSet<Ways.Spot>(); // the spots near it that it can't get to
            var stuckAt = Body.Position;
            var failed = new HashSet<object>(); // the keys of legs
            for (int attempt = 0; attempt < Attempts; attempt++)
            {
                Body.GiveUp();
                if (!Body.IsOnGround) yield return Body.Land();
                if (Body.DistanceTo(stuckAt) > MovedOn)
                {
                    reach = null;
                    notTo.Clear();
                    stuckAt = Body.Position;
                }
                var way = new Ways.Survey(reach, notTo).WayTo(place, set, notBy);
                if (way == null)
                {
                    SRMP.Log($"There is no way from {Body.Position} to {place} in {set}", "AI");
                    yield break;
                }
#if DEBUG
                SRMP.Log($"way to {place}: {string.Join(" ", way.ConvertAll(leg => $"{leg.By}{leg.To.Place}"))}", "AI");
#endif
                int next = 0, singly = 0; // up to there it goes one leg at a time, to find out which one it is that it can't get along
                while (next < way.Count)
                {
                    if (enough != null && enough())
                    {
                        Body.GiveUp();
                        yield break;
                    }
                    int before = next, wasSingly = singly, displaced = Body.Displaced;
                    var leg = way[next];
                    switch (leg.By)
                    {
                        case Ways.By.Foot:
                            int last = next;
                            while (last + 1 < way.Count && last + 1 >= singly && way[last + 1].By == Ways.By.Foot && Body.DistanceTo(way[last + 1].To.Place) < Ahead) last++;
                            var then = last + 1 < way.Count ? way[last + 1] : null;
                            if (then != null && then.By == Ways.By.Teleporter)
                            {
                                var entrance = way[last].To.Place;
                                yield return Body.WalkTo(() => Paths.StandAt(entrance, out var under) ? under : entrance, InTeleporter, enough); // some hang above their ground
                                if (Body.Displaced == displaced)
                                {
                                    if (Body.Arrived) leg = then;
                                    else if (last > next) TakeSingly();
                                    break;
                                }
                                yield return Body.Land();
                                next = last + 2;
                                if (Body.DistanceTo(then.To.Place) > PassesAt) next = -1; // it has several exits
                                break;
                            }
                            var goal = way[last].To.Place;
                            bool isLeap = then != null && (then.By == Ways.By.Jump || then.By == Ways.By.Jetpack), passes = then != null && then.By == Ways.By.Foot;
                            if (isLeap) yield return Body.WalkAndStop(() => goal, TakesOffAt);
                            else yield return Body.WalkTo(() => goal, AtSpot, () => (passes && Body.DistanceTo(goal) < PassesAt) || (enough != null && enough()));
                            if (Body.Arrived || (passes && Body.DistanceTo(goal) < PassesAt)) next = last + 1;
                            else if (Body.Displaced != displaced) leg = Nearest(way, next, last, Body.DisplacedFrom);
                            else if (last > next) TakeSingly();
                            break;

                            void TakeSingly()
                            {
                                singly = last + 1;
                                next = way.IndexOf(Nearest(way, next, last, Body.Position));
                            }
                        case Ways.By.Jump:
                        case Ways.By.Jetpack:
                            yield return Body.Leap(leg.To.Place, leg.By == Ways.By.Jump ? Leaps.Kind.Jump : Leaps.Kind.Jetpack);
                            if (Body.Arrived) next++;
                            break;
                        case Ways.By.Home:
                        case Ways.By.Player:
                            yield return Body.Teleport(leg.By == Ways.By.Home ? (byte?)null : leg.Player);
                            if (Body.Arrived) next = Body.DistanceTo(leg.To.Place) < PassesAt ? next + 1 : -1; // a player may have moved on meanwhile
                            break;
                    }
                    if (next > before || (singly > wasSingly && Body.Displaced == displaced && !(enough != null && enough()))) continue;
                    if (next < 0 || (enough != null && enough())) break;
                    if (Body.Displaced != displaced) // it ran into a teleporter on the way, or fell and was knocked out: not there again
                    {
                        Ways.Bar(leg);
                        break;
                    }
                    // What begins where it is standing is on no map. A leap may just have gone wrong, so it tries that once more
                    if (leg == way[0] && leg.By != Ways.By.Home && leg.By != Ways.By.Player)
                    {
                        notTo.Add(leg.To);
                        reach = new Paths.Reach();
                        yield return reach.Explore(Body.Position, LooksAround);
                    }
                    else if (leg.By == Ways.By.Foot || !failed.Add(leg.Key)) Ways.Bar(leg);
                    SRMP.Log($"Couldn't get by {leg.By} from {leg.From.Place} to {leg.To.Place}, at {Body.Position}", "AI");
                    break;
                }
                if (next < way.Count) continue;
                if (notBy != null && way.Count > 0) notBy.Add(way[way.Count - 1].To);
                Body.Arrive();
                yield break;
            }
            Body.GiveUp();
        }

        /// <summary>Of these legs of the way, the one that goes past a place.</summary>
        private static Ways.Leg Nearest(List<Ways.Leg> way, int first, int last, Vector3 place)
        {
            var nearest = way[first];
            float least = float.PositiveInfinity;
            for (int i = first; i <= last; i++)
            {
                float off = Vector3.Distance(place, way[i].From.Place) + Vector3.Distance(place, way[i].To.Place) - Vector3.Distance(way[i].From.Place, way[i].To.Place);
                if (off >= least) continue;
                least = off;
                nearest = way[i];
            }
            return nearest;
        }
    }
}
