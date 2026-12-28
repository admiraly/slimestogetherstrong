#if DEBUG
using System;
using System.Collections;
using System.Collections.Generic;
using SRMultiplayer.Ai;
using UnityEngine;

namespace SRMultiplayer.Debugging
{
    /// <summary>Test builds only: what the AI player is told to do by tests, in its own copy of the game.</summary>
    public static class AiTests
    {
        public static IEnumerator Jump()
        {
            float ground = Body.Position.y, top = ground;
            for (float until = Time.time + 2; Time.time < until;)
            {
                Hands.Press(SRInput.Actions.jump, Time.time < until - 1.7f ? 1 : 0);
                top = Mathf.Max(top, Body.Position.y);
                yield return null;
            }
            AutoTest.Out(FormattableString.Invariant($"jump {top - ground:0.00} m"));
        }

        public static IEnumerator Wander(int count, int seed)
        {
            var random = new System.Random(seed);
            int arrived = 0, noWay = 0, failed = 0;
            float slowest = 0;
            for (int i = 0; i < count; i++)
            {
                var from = Body.Position;
                Vector3 to;
                do
                {
                    to = from + Quaternion.Euler(0, random.Next(360), 0) * Vector3.forward * (10 + random.Next(35)) + Vector3.up * (random.Next(16) - 5);
                    yield return null;
                } while (!Paths.StandAt(to, out to) || Paths.IsInRock(to));

                var way = new List<Vector3>();
                float start = Time.realtimeSinceStartup;
                yield return Paths.Find(from, to, 1.5f, way);
                float thought = Time.realtimeSinceStartup - start;
                if (!Paths.Found)
                {
                    noWay++;
                    AutoTest.Out(FormattableString.Invariant($"wander no way from {from} to {to}, found in {thought:0.0} s"));
                    continue;
                }
                if (way.Count == 0) continue;
                float length = Vector3.Distance(from, way[0]);
                for (int j = 1; j < way.Count; j++) length += Vector3.Distance(way[j - 1], way[j]);

                start = Time.realtimeSinceStartup;
                yield return Body.WalkTo(() => to, 1.5f);
                float took = Time.realtimeSinceStartup - start, slow = took / (length / 5 + 1);
                if (Body.Arrived) arrived++; else failed++;
                if (slow > slowest) slowest = slow;
                AutoTest.Out(FormattableString.Invariant($"wander {(Body.Arrived ? "arrived" : "FAILED at " + Body.Position)} from {from} to {to}: {length:0} m, {way.Count} corners, thought {thought:0.00} s, walked {took:0.0} s"));
            }
            AutoTest.Out(FormattableString.Invariant($"wandered arrived={arrived} noway={noWay} failed={failed} slowest={slowest:0.0}"));
        }
    }
}
#endif
