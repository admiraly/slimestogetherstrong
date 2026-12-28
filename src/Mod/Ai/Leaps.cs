using System;
using UnityEngine;

namespace SRMultiplayer.Ai
{
    /// <summary>
    /// Which jumps and jetpack flights the AI player can do. It flies as fast as one walks until it is above the place where it wants to land, lets
    /// go there and falls onto it: in the air one can steer and stop almost as well as on the ground.
    /// </summary>
    internal static class Leaps
    {
        public enum Kind : byte { Jump, Jetpack }

        public const float Highest = 6; // metres above where it takes off
        public const float Furthest = 36; // metres
        public const float Deepest = 27; // metres below. Falling doesn't hurt in this game
        public const float FullEnergy = 98; // the jetpack's curve needs all that players have from the start

        private const float Beat = 0.125f; // seconds
        // Metres above the ground after each beat, with the button held: as measured with the "leaptest" command of test builds
        private static readonly float[] s_Jump = { 0, 1, 1.5f, 1.9f, 2.1f, 2.1f, 1.7f, 1, -0.1f, -1.5f, -3.1f, -5, -7, -9.3f, -11.8f, -14.4f, -17.3f, -20.3f, -23.6f, -27 };
        private static readonly float[] s_Jetpack =
        {
            0, 1, 1.7f, 2.1f, 2.3f, 2.4f, 2.3f, 2.3f, 2.2f, 2.1f, 2.1f, 2.1f, 2.1f, 2.1f, 2.2f, 2.3f, 2.5f, 2.7f, 3, 3.4f, 3.8f, 4.2f, 4.7f, 5.2f, 5.7f, 5.9f, 6.1f, 6.2f, 6.3f, 6.5f, 6.5f, 6.4f, 5.9f, 5.1f, 4, 2.7f, 1.1f,
            -0.7f, -2.7f, -4.8f, -7.2f, -9.8f, -12.6f, -15.5f, -18.7f, -22, -25.5f
        };
        private static readonly float[] s_JumpWaits = { 0, 0.25f }, s_JetpackWaits = { 0, 1.5f, 3 }; // seconds: straight up first, for what is high above it

        private const float Speed = 9.2f; // metres per second: somewhat less than it has
        private const float GetsGoing = 1.1f, GetsGoingRate = 9; // metres it is behind at first
        private const float Above = 0.35f; // metres above the place at least, once it is there
        private const float Smallest = 0.05f;
        private const float TooShort = 0.3f, OverGround = 0.6f; // metres: it may come down that much before the place, and then nothing may catch it above the ground there

        /// <summary>Whether it can leap from one place to the other, both on the ground, with nothing in the way.</summary>
        /// <param name="wait">How long it has to go straight up first.</param>
        public static bool IsPossible(Vector3 from, Vector3 to, Kind kind, out float wait)
        {
            foreach (float seconds in kind == Kind.Jump ? s_JumpWaits : s_JetpackWaits)
            {
                wait = seconds;
                if (IsPossible(from, to, kind == Kind.Jump ? s_Jump : s_Jetpack, seconds)) return true;
            }
            wait = 0;
            return false;
        }

        private static bool IsPossible(Vector3 from, Vector3 to, float[] heights, float wait)
        {
            var way = to - from;
            float up = way.y;
            way.y = 0;
            float distance = way.magnitude;
            var direction = way.normalized;
            // First whether it is high enough when it gets there, which needs no look at the world
            float arrives = -1;
            for (float t = 0; t <= (heights.Length - 1) * Beat; t += Beat / 2)
            {
                if (GotTo(t - wait) < distance) continue;
                arrives = t;
                break;
            }
            if (arrives < 0 || HeightAfter(heights, arrives) < up + Above) return false;

            var at = from;
            for (float t = Beat / 2; ; t += Beat / 2)
            {
                bool isAbove = t >= arrives;
                var next = from + direction * Mathf.Min(distance, GotTo(t - wait)) + Vector3.up * HeightAfter(heights, t);
                if (isAbove) next = to + Vector3.up * Mathf.Max(Smallest, HeightAfter(heights, arrives) - up);
                if (!Paths.IsFree(at, next)) return false;
                at = next;
                if (!isAbove) continue;
                var before = direction * -TooShort;
                return Paths.IsFree(at, to + Vector3.up * Smallest) && (at.y < to.y + OverGround || Paths.IsFree(at + before, to + before + Vector3.up * OverGround));
            }
        }

        private static float GotTo(float seconds) => seconds <= 0 ? 0 : Speed * seconds - GetsGoing * (1 - Mathf.Exp(-GetsGoingRate * seconds));

        private static float HeightAfter(float[] heights, float seconds)
        {
            int beat = Mathf.Min((int)(seconds / Beat), heights.Length - 2);
            return Mathf.LerpUnclamped(heights[beat], heights[beat + 1], seconds / Beat - beat);
        }
    }
}
