using System;
using System.Linq;
using System.Security.Cryptography;

namespace SRMultiplayer.Networking
{
    /// <summary>
    /// The code a guest types to join. The host's game makes it once and keeps it, so a friend types it once.
    /// </summary>
    public static class JoinCode
    {
        public const int Length = 8;

        // 32 symbols, without the look-alikes I, O, 0 and 1. Eight of them are 40 random bits, far too many to guess over a network.
        private const string Symbols = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

        public static string Create()
        {
            var bytes = new byte[Length];
            using (var random = RandomNumberGenerator.Create()) random.GetBytes(bytes);
            return new string(bytes.Select(b => Symbols[b % Symbols.Length]).ToArray());
        }

        public static bool IsValid(string code) => code != null && code.Length == Length && code.All(c => Symbols.IndexOf(c) >= 0);

        /// <summary>What a player typed, without dashes, spaces and lower case.</summary>
        public static string Normalize(string typed) => new string((typed ?? "").Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).ToArray());

        /// <summary>ABCDEFGH as ABCD-EFGH, for reading aloud.</summary>
        public static string Format(string code) => code.Length == Length ? code.Substring(0, Length / 2) + "-" + code.Substring(Length / 2) : code;
    }
}
