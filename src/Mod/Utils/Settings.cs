using SRMultiplayer.Networking;
using System;
using System.Globalization;
using System.Text.RegularExpressions;
using UnityEngine;

namespace SRMultiplayer
{
    /// <summary>
    /// The player's settings (username, the address to join, the port to host on) and
    /// the rules for usernames and addresses. Stored in PlayerPrefs, like the rest of the game's settings.
    /// </summary>
    public static class Settings
    {
        public const int DefaultPort = 16500;
        public const int MaxUsernameLength = 24;

        private const string UsernameKey = "SRMP_Username";
        private const string JoinHostKey = "SRMP_IP";
        private const string JoinPortKey = "SRMP_JoinPort";
        private const string HostPortKey = "SRMP_HostPort";
        private const string HostCodeKey = "STS_HostCode";
        private const string JoinCodeKey = "STS_JoinCode";

        /// <summary>
        /// Letters (any language), digits, spaces and _ - . ; starts with a letter, digit or _.
        /// No &lt; or &gt;, so a name can't carry rich-text tags into name tags or chat.
        /// </summary>
        public static readonly Regex UsernamePattern = new Regex(@"^[\p{L}\p{N}_][\p{L}\p{N}_ .\-]*$");

        public const string UsernameRules = "Use 1 to 24 letters, numbers, spaces, _ - or . (start with a letter or number).";

        public static bool IsValidUsername(string name) =>
            !string.IsNullOrEmpty(name) && name.Length <= MaxUsernameLength && name == name.Trim() && UsernamePattern.IsMatch(name);

        public static string Username
        {
            get { return PlayerPrefs.GetString(UsernameKey, ""); }
            set { PlayerPrefs.SetString(UsernameKey, value); PlayerPrefs.Save(); }
        }

        public static string JoinHost
        {
            get { return PlayerPrefs.GetString(JoinHostKey, ""); }
            set { PlayerPrefs.SetString(JoinHostKey, value ?? ""); }
        }

        public static int JoinPort
        {
            get { return ClampPort(PlayerPrefs.GetInt(JoinPortKey, DefaultPort)); }
            set { PlayerPrefs.SetInt(JoinPortKey, ClampPort(value)); }
        }

        public static int HostPort
        {
            get { return ClampPort(PlayerPrefs.GetInt(HostPortKey, DefaultPort)); }
            set { PlayerPrefs.SetInt(HostPortKey, ClampPort(value)); }
        }

        /// <summary>The code guests need to join this player's games. Made on first use, then always the same.</summary>
        public static string HostCode
        {
            get
            {
                if (s_HostCode == null)
                {
                    s_HostCode = PlayerPrefs.GetString(HostCodeKey, "");
#if DEBUG
                    s_HostCode = AutoTest.HostCode ?? s_HostCode;
#endif
                    if (!Networking.JoinCode.IsValid(s_HostCode))
                    {
                        s_HostCode = Networking.JoinCode.Create();
                        PlayerPrefs.SetString(HostCodeKey, s_HostCode);
                        PlayerPrefs.Save();
                    }
                }
                return s_HostCode;
            }
        }
        private static string s_HostCode;

        /// <summary>The code this player last typed to join someone.</summary>
        public static string JoinCode
        {
            get { return PlayerPrefs.GetString(JoinCodeKey, ""); }
            set { PlayerPrefs.SetString(JoinCodeKey, value ?? ""); PlayerPrefs.Save(); }
        }

        /// <summary>Sets the username if it's valid; returns whether it was.</summary>
        public static bool TrySetUsername(string name)
        {
            name = name?.Trim();
            if (!IsValidUsername(name)) return false;
            Globals.Username = name;
            Username = name;
            return true;
        }

        public static bool TryParsePort(string text, out int port)
        {
            port = 0;
            return int.TryParse(text?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out port) && port >= 1 && port <= 65535;
        }

        private static int ClampPort(int port) => port >= 1 && port <= 65535 ? port : DefaultPort;

        /// <summary>
        /// Splits "host", "host:port", "[ipv6]:port" or a bare IPv6 address. Without a port, uses defaultPort.
        /// </summary>
        public static bool TryParseAddress(string text, int defaultPort, out string host, out int port)
        {
            host = null;
            port = defaultPort;
            if (string.IsNullOrWhiteSpace(text)) return false;
            text = text.Trim();

            if (text.StartsWith("["))
            {
                int close = text.IndexOf(']');
                if (close < 2) return false;
                host = text.Substring(1, close - 1);
                string rest = text.Substring(close + 1);
                if (rest.Length == 0) return true;
                return rest.StartsWith(":") && TryParsePort(rest.Substring(1), out port);
            }

            int colon = text.LastIndexOf(':');
            if (colon > 0 && text.IndexOf(':') == colon) // exactly one colon: host:port
            {
                host = text.Substring(0, colon).Trim();
                return host.Length > 0 && TryParsePort(text.Substring(colon + 1), out port);
            }

            host = text; // a plain host name, IPv4 address, or IPv6 address without brackets
            return host.IndexOf(' ') < 0;
        }

        public static string FormatAddress(string host, int port) =>
            (host.Contains(":") ? "[" + host + "]" : host) + ":" + port.ToString(CultureInfo.InvariantCulture);
    }
}
