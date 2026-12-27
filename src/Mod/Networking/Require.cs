using System;
using System.IO;

namespace SRMultiplayer.Networking
{
    /// <summary>
    /// Refuses values from a guest that mean nothing in this game before they reach the host's world and save, where some would
    /// stop the save from loading. Throws, so like a packet that can't be read it is logged and neither applied nor passed on.
    /// </summary>
    internal static class Require
    {
        public const int MaxItems = 100000; // in one packet; far more than any storage holds

        public static void That(bool ok, string problem)
        {
            if (!ok) throw new InvalidDataException("Refused: " + problem);
        }

        /// <summary>Knows what other SRML mods add too.</summary>
        public static void Known<T>(T value) where T : struct, Enum
        {
            That(Enum.IsDefined(typeof(T), value), $"there is no {typeof(T)} {value}");
        }

        /// <summary>Also refuses NaN.</summary>
        public static void Between(double value, double min, double max)
        {
            That(value >= min && value <= max, $"{value} isn't between {min} and {max}");
        }

        public static void Finite(double value) => Between(value, float.MinValue, float.MaxValue);
    }
}
