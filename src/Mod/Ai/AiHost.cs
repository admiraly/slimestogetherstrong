using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using SRMultiplayer.Networking;
using SRMultiplayer.Packets;
using UnityEngine;

namespace SRMultiplayer.Ai
{
    /// <summary>
    /// Brings the AI player into the host's world and sends it away: starts a second copy of the game that joins as a guest. When this game
    /// isn't hosting, it does so for this PC only, for as long as the AI player is here.
    /// </summary>
    public class AiHost : MonoBehaviour
    {
        /// <summary>The host keeps the AI player's vacpack and place under this, as for every guest.</summary>
        public static readonly Guid PlayerId = new Guid("51e7e5a1-0000-4000-8000-000000000a11");
        public const string PlayerName = "AI Player";

        private const float JoinSeconds = 180; // a slow PC needs a while to load the world
        private const float BetweenCalls = 5; // seconds, for guests

        public static AiHost Instance { get; private set; }

        private Process m_Process;
        private string m_Secret;
        private PacketAiOrder m_Task; // what it is doing, because it forgets that when it has to join again. Null: nothing
        private int m_Orders; // so far
        private float m_JoinUntil, m_NextCall;

        public static string Folder => Path.Combine(SRMP.ModDataPath, "AiPlayer");

        private void Awake() => Instance = this;

        private void OnDestroy() => Close();

        /// <summary>Lets the AI player in without the join code, which it isn't told, and only from this PC.</summary>
        internal bool IsAiPlayer(JoinRequest request, System.Net.IPAddress from) =>
            m_Process != null && request.PlayerId == PlayerId && request.Code == m_Secret && System.Net.IPAddress.IsLoopback(from);

        internal string SecretOrNull => m_Process == null ? null : m_Secret;

        /// <summary>A player here or a guest wants the AI player to come.</summary>
        internal void Call(byte player)
        {
            if (m_Process != null || !Globals.GameLoaded || Globals.IsClient) return;
            if (player != Globals.LocalID && Time.realtimeSinceStartup < m_NextCall) return;
            m_NextCall = Time.realtimeSinceStartup + BetweenCalls;
            bool wasHosting = Globals.IsServer;
            if (!wasHosting && !NetworkServer.Instance.StartServer(0, true))
            {
                Report(AiState.Failed, "couldn't open a port on this PC");
                return;
            }
            byte caller = player == 0 ? Globals.LocalID : player; // 0: from single player, before there were numbers
            m_Task = Numbered(new PacketAiOrder() { Player = caller, Order = (byte)Order.Come, Where = "" });
            m_JoinUntil = Time.realtimeSinceStartup + JoinSeconds;
            try
            {
                Launch(out m_Process);
                Report(AiState.Coming, "");
                SRMP.Log("The AI player is coming");
            }
            catch (Exception e)
            {
                SRMP.Log("Couldn't start the AI player's game: " + e);
                m_Process = null;
                Report(AiState.Failed, "its copy of the game didn't start");
                if (!wasHosting) NetworkServer.Instance.StopHosting();
            }
        }

        /// <summary>Sends it away. In single player the world is an ordinary single-player one again afterwards.</summary>
        internal void SendAway(string why = null)
        {
            if (m_Process == null) return;
            Player?.Connection.Disconnect("The AI player isn't needed any more.");
            Close();
            Report(why == null ? AiState.Away : AiState.Failed, why ?? "");
            if (NetworkServer.Instance.OnlyHere) NetworkServer.Instance.StopHosting();
        }

        /// <summary>The friends have to go. The AI player stays, so this game goes on hosting for it alone.</summary>
        internal void StopHosting()
        {
            NetworkServer.Instance.StopHosting();
            if (m_Process != null && !NetworkServer.Instance.StartServer(0, true)) Report(AiState.Failed, "couldn't open a port on this PC");
        }

        private PacketAiOrder Numbered(PacketAiOrder order)
        {
            order.Number = ++m_Orders;
            return order;
        }

        /// <summary>This game now hosts on another port. The AI player goes back to the menu by itself, joins again and goes on with its task.</summary>
        internal void OnHosting()
        {
            if (m_Process == null) return;
            if (m_Task != null) m_Task.Player = Globals.LocalID; // the guests had to go, so what they wanted is for the player here now
            m_JoinUntil = Time.realtimeSinceStartup + JoinSeconds;
            Report(AiState.Coming, "");
            TellPort();
        }

        /// <summary>The AI player in this world, or null.</summary>
        internal static NetworkPlayer Player => Globals.Players.Values.FirstOrDefault(p => p != null && p.UUID == PlayerId);

        private void Launch(out Process process)
        {
            m_Secret = Guid.NewGuid().ToString("N");
            var config = Path.Combine(Folder, "Config");
            Directory.CreateDirectory(config);

            string game = Path.GetFullPath(Application.dataPath);
            game = game.Substring(0, game.Length - "_Data".Length) + ".x86_64";
            string log = Path.Combine(Folder, "player.log");
            bool nice = File.Exists("/usr/bin/nice"); // the player's own game comes first
            var start = new ProcessStartInfo()
            {
                FileName = nice ? "/usr/bin/nice" : game,
                Arguments = (nice ? $"-n 5 \"{game}\" " : "") + $"-batchmode -nographics -logFile \"{log}\"",
                WorkingDirectory = Path.GetDirectoryName(game),
                UseShellExecute = false,
                RedirectStandardInput = true
            };
#if DEBUG
            start.Arguments += AutoTest.ArgumentsForAi();
#endif
            var variables = start.EnvironmentVariables;
            variables[AiGame.SecretVariable] = m_Secret;
            variables[AiGame.DlcVariable] = string.Join(",", SRSingleton<GameContext>.Instance.DLCDirector.Installed.Select(d => ((int)d).ToString()));
            variables["XDG_CONFIG_HOME"] = config; // its own settings and saves
            variables["XDG_RUNTIME_DIR"] = config; // where the game looks for Discord, which would show the AI player's doings as the player's
            // Batch mode still plays sound. Without any sound device it doesn't, and with ALSA's null device its sound thread would never sleep
            variables["PULSE_SERVER"] = "unix:/nonexistent";
            variables["PIPEWIRE_REMOTE"] = "/nonexistent";
            variables["ALSA_CONFIG_PATH"] = "/dev/null";
            // Steam must not take it for the player's game: no overlay, no controllers, nothing for their account
            foreach (string name in variables.Keys.Cast<string>().Where(n => n.StartsWith("Steam", StringComparison.Ordinal) || n == "LD_PRELOAD").ToList()) variables.Remove(name);

            process = Process.Start(start);
            TellPort(process);
        }

        private void TellPort() => TellPort(m_Process);

        private static void TellPort(Process process)
        {
            try
            {
                process.StandardInput.WriteLine(NetworkServer.Instance.Port);
                process.StandardInput.Flush();
            }
            catch (IOException) { } // it has ended: Update sees that
        }

        /// <summary>Ends its game at once, also while it is still starting. It has nothing to save.</summary>
        private void Close()
        {
            if (m_Process == null) return;
            try { m_Process.Kill(); } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { } // it has ended already
            try { m_Process.StandardInput.Close(); } catch (IOException) { }
            m_Process.Dispose();
            m_Process = null;
        }

        private void Update()
        {
            if (m_Process == null) return;
            if (!Globals.GameLoaded || !Globals.IsServer)
            {
                Close(); // the player left the world
                AiStatus.Clear();
                return;
            }
            var player = Player;
            if (m_Process.HasExited)
            {
                SRMP.Log($"The AI player's game ended (exit code {m_Process.ExitCode}). Its log: {Path.Combine(Folder, "player.log")}");
                SendAway("its copy of the game ended. Its log is in SlimesTogetherStrong/AiPlayer");
            }
            else if (player != null && player.HasLoaded)
            {
                m_JoinUntil = Time.realtimeSinceStartup + JoinSeconds;
            }
            else if (Time.realtimeSinceStartup > m_JoinUntil)
            {
                SendAway("it couldn't join");
            }
        }

        /// <summary>The AI player is in the world: it goes to whoever called it, or on with what it was doing before it had to join again.</summary>
        internal void OnLoaded(NetworkPlayer player)
        {
            if (player.UUID != PlayerId) return;
            AiStatus.Set(new PacketAiState() { Player = player.ID, State = (byte)AiState.Here, Doing = "" });
            m_Task?.Send(player);
        }

        internal void OnLeft(NetworkPlayer player)
        {
            if (player.UUID == PlayerId && m_Process != null) Report(AiState.Coming, ""); // it comes back by itself
        }

        private static void Report(AiState state, string doing) => AiStatus.Set(new PacketAiState() { State = (byte)state, Doing = doing });

        /// <summary>The AI player says what it is doing.</summary>
        internal static void OnState(PacketAiState packet, NetworkPlayer player)
        {
            if (player.UUID != PlayerId) return;
            Require.Known((Order)packet.Order);
            if ((Order)packet.Order == Order.Wait && packet.Number == Instance.m_Task?.Number) Instance.m_Task = null; // it's done
            packet.Player = player.ID;
            packet.State = (byte)AiState.Here;
            packet.Doing = ChatUI.Shorten(packet.Doing, AiStatus.LongestDoing);
            AiStatus.Set(packet);
        }

        /// <summary>A player wants something from the AI player.</summary>
        internal static void OnOrder(PacketAiOrder packet, byte player)
        {
            Require.Known((Order)packet.Order);
            Require.Known((Identifiable.Id)packet.Item);
            Require.That(packet.Where.Length <= AiStatus.LongestWhere, "too long");
            packet.Player = player;
            switch ((Order)packet.Order)
            {
                case Order.Call: Instance.Call(player); break;
                case Order.SendAway: Instance.SendAway(); break;
                default:
                    var ai = Player;
                    if (ai == null || !ai.HasLoaded) break;
                    Instance.m_Task = Instance.Numbered(packet);
                    packet.Send(ai);
                    break;
            }
        }
    }
}
