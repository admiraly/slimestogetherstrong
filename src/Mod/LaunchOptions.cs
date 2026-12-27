using SRMultiplayer.Networking;
using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SRMultiplayer
{
    /// <summary>
    /// Command-line options for shortcuts and scripts:
    ///   -sts-user NAME          the username (saved, so the game remembers it next time)
    ///   -sts-join HOST[:PORT]   join that game as soon as the main menu is up
    ///   -sts-code CODE         the host's join code for -sts-join (default: the last one used)
    ///   -sts-port PORT          the port for -sts-join when HOST has none, and the port to host on (saved)
    ///   -sts-console            open the debug console window
    /// </summary>
    public class LaunchOptions : MonoBehaviour
    {
        private string m_JoinHost;
        private int m_JoinPort;
        private string m_JoinCode;
        private float m_MenuSince = -1;

        public static bool ShowConsole => Array.IndexOf(Environment.GetCommandLineArgs(), "-sts-console") >= 0;

        private static string Arg(string[] args, string name)
        {
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        private void Awake()
        {
            var args = Environment.GetCommandLineArgs();

            var user = Arg(args, "-sts-user");
            if (user != null)
            {
                if (Settings.TrySetUsername(user)) SRMP.Log("Username from the command line: " + Globals.Username);
                else SRMP.Log($"Ignoring the command line's username \"{user}\": {Settings.UsernameRules}");
            }

            int port = Settings.DefaultPort;
            var portText = Arg(args, "-sts-port");
            if (portText != null)
            {
                if (Settings.TryParsePort(portText, out port)) Settings.HostPort = port;
                else SRMP.Log($"Ignoring the command line's port \"{portText}\"");
            }

            var join = Arg(args, "-sts-join");
            if (join != null)
            {
                if (Settings.TryParseAddress(join, port, out m_JoinHost, out m_JoinPort))
                {
                    Settings.JoinHost = m_JoinHost;
                    Settings.JoinPort = m_JoinPort;
                    m_JoinCode = JoinCode.Normalize(Arg(args, "-sts-code") ?? Settings.JoinCode);
                    SRMP.Log($"Will join {Settings.FormatAddress(m_JoinHost, m_JoinPort)} at the main menu");
                }
                else
                {
                    m_JoinHost = null;
                    SRMP.Log($"Ignoring the command line's address \"{join}\"");
                }
            }

            if (m_JoinHost == null) { enabled = false; return; }
            SceneManager.activeSceneChanged += OnSceneChanged;
            if (SceneManager.GetActiveScene().buildIndex == 2) m_MenuSince = Time.realtimeSinceStartup;
        }

        private void OnSceneChanged(Scene from, Scene to)
        {
            m_MenuSince = to.buildIndex == 2 ? Time.realtimeSinceStartup : -1;
        }

        private void Update()
        {
            // Give the main menu a moment to settle, as a player would, then join once.
            if (m_JoinHost == null || m_MenuSince < 0 || Time.realtimeSinceStartup - m_MenuSince < 2f) return;
            var client = SRSingleton<NetworkClient>.Instance;
            if (client == null || client.IsJoining) return;

            SRMP.Log($"Joining {Settings.FormatAddress(m_JoinHost, m_JoinPort)} (from the command line)");
            client.Join(m_JoinHost, m_JoinPort, m_JoinCode);
            m_JoinHost = null;
            SceneManager.activeSceneChanged -= OnSceneChanged;
            enabled = false;
        }
    }
}
