using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using InControl;
using SRMultiplayer.Networking;
using Unity.Jobs.LowLevel.Unsafe;
using UnityEngine;

namespace SRMultiplayer.Ai
{
    /// <summary>
    /// The AI player's own copy of the game, without picture, sound and controllers. The host's game starts it and says on its input which
    /// port to join. That input closes when the host's game ends in whatever way, and this one with it.
    /// </summary>
    public class AiGame : MonoBehaviour
    {
        internal const string SecretVariable = "STS_AI_SECRET", DlcVariable = "STS_AI_DLCS";
        private const float MenuSeconds = 1, RetrySeconds = 5;
        private const float WithoutWorldSeconds = 300; // longer than the host waits for it
        private const int FramesPerSecond = 30, Workers = 2;

        /// <summary>What lets it join instead of the join code, or null in every game that isn't the AI player's.</summary>
        internal static readonly string Secret = Environment.GetEnvironmentVariable(SecretVariable);

        public static bool Active => Secret != null;

        internal static IEnumerable<DLCPackage.Id> Dlcs => (Environment.GetEnvironmentVariable(DlcVariable) ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(id => (DLCPackage.Id)int.Parse(id));

        private static volatile int s_Port;

        private float m_NextTry, m_WithoutWorldSince;

        private void Awake()
        {
            if (!Active) { enabled = false; return; }
            new Thread(Listen) { IsBackground = true, Name = "AI player: orders from the host's game" }.Start(); // first, so that this game ends with the host's whatever else happens
            JobsUtility.JobWorkerCount = Math.Max(1, Math.Min(Workers, JobsUtility.JobWorkerMaximumCount)); // not one for every processor core: there is little for them to do
            AudioListener.volume = 0;
            Physics.IgnoreLayerCollision(vp_Layer.Player, vp_Layer.Player);
            Globals.UserData.UUID = AiHost.PlayerId;
            Globals.Username = AiHost.PlayerName;
            foreach (var device in InputManager.Devices.ToList()) InputManager.DetachDevice(device);
            InputManager.OnDeviceAttached += InputManager.DetachDevice; // the controllers are for the player at this PC
        }

        // The game sets its own frame rate right after the mods have loaded
        private void Start()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = FramesPerSecond; // without a picture it would run as fast as it can
            m_WithoutWorldSince = Time.realtimeSinceStartup;
        }

        private static void Listen()
        {
            try
            {
                using (var input = new StreamReader(Console.OpenStandardInput()))
                {
                    for (string line; (line = input.ReadLine()) != null;)
                    {
                        if (int.TryParse(line, out int port)) s_Port = port;
                    }
                }
            }
            catch (IOException) { }
            End();
        }

        // Nothing here needs saving: the world is the host's
        private static void End() => System.Diagnostics.Process.GetCurrentProcess().Kill();

        private void Update()
        {
            if (Globals.GameLoaded) m_WithoutWorldSince = Time.realtimeSinceStartup;
            else if (Time.realtimeSinceStartup > m_WithoutWorldSince + WithoutWorldSeconds) End(); // nobody needs it any more, but its input is still open
            // While a world loads the main menu still counts as the scene
            if (Globals.GameLoaded || !Levels.isMainMenu() || SRSingleton<GameContext>.Instance.AutoSaveDirector.IsLoadingGame()) { m_NextTry = Time.realtimeSinceStartup + MenuSeconds; return; }
            var client = SRSingleton<NetworkClient>.Instance;
            if (s_Port == 0 || client.IsJoining || Time.realtimeSinceStartup < m_NextTry) return;
            m_NextTry = Time.realtimeSinceStartup + RetrySeconds;
            client.Join("127.0.0.1", s_Port, Secret);
        }
    }
}
