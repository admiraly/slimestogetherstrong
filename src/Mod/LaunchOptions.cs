using SRMultiplayer.Networking;
using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SRMultiplayer
{
    /// <summary>
    /// Options the MultiSlomer launcher passes on the command line:
    ///   -ms-user NAME          the username (saved, so the game remembers it next time)
    ///   -ms-join HOST[:PORT]   join that game as soon as the main menu is up
    ///   -ms-port PORT          the port for -ms-join when HOST has none, and the port to host on (saved)
    ///   -ms-console            open the debug console window
    /// </summary>
    public class LaunchOptions : MonoBehaviour
    {
        private string m_JoinHost;
        private int m_JoinPort;
        private float m_MenuSince = -1;

        public static bool ShowConsole => Array.IndexOf(Environment.GetCommandLineArgs(), "-ms-console") >= 0;

        private static string Arg(string[] args, string name)
        {
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        private void Awake()
        {
            var args = Environment.GetCommandLineArgs();

            var user = Arg(args, "-ms-user");
            if (user != null)
            {
                if (Settings.TrySetUsername(user)) SRMP.Log("Username from the launcher: " + Globals.Username);
                else SRMP.Log($"Ignoring the launcher's username \"{user}\": {Settings.UsernameRules}");
            }

            int port = Settings.DefaultPort;
            var portText = Arg(args, "-ms-port");
            if (portText != null)
            {
                if (Settings.TryParsePort(portText, out port)) Settings.HostPort = port;
                else SRMP.Log($"Ignoring the launcher's port \"{portText}\"");
            }

            var join = Arg(args, "-ms-join");
            if (join != null)
            {
                if (Settings.TryParseAddress(join, port, out m_JoinHost, out m_JoinPort))
                {
                    Settings.JoinHost = m_JoinHost;
                    Settings.JoinPort = m_JoinPort;
                    SRMP.Log($"Will join {Settings.FormatAddress(m_JoinHost, m_JoinPort)} at the main menu");
                }
                else
                {
                    m_JoinHost = null;
                    SRMP.Log($"Ignoring the launcher's address \"{join}\"");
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

            SRMP.Log($"Joining {Settings.FormatAddress(m_JoinHost, m_JoinPort)} (from the launcher)");
            client.Join(m_JoinHost, m_JoinPort);
            m_JoinHost = null;
            SceneManager.activeSceneChanged -= OnSceneChanged;
            enabled = false;
        }
    }
}
