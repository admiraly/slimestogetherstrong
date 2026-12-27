using SRMultiplayer.Networking;
using SRMultiplayer.Packets;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace SRMultiplayer
{
    public static class Globals
    {

        //setup global objects for refrence usage
        public static string Version;
        /// <summary>
        /// Players must have the same protocol number to play together. Raise it with every release. The numbers start at 1
        /// and use their own network id ("slimestogetherstrong"), so they never mix with SRMP, calm-coop or MultiSlomer games.
        /// </summary>
        public static int ProtocolNumber = 1;
        /// <summary>Lidgren application id: games with another id can't even complete a handshake.</summary>
        public const string NetworkAppId = "slimestogetherstrong";
        public static UserData UserData;
        public static GameObject BeatrixModel;
        public static RuntimeAnimatorController BeatrixController;
        public static Dictionary<byte, NetworkPlayer> Players = new Dictionary<byte, NetworkPlayer>();
        public static string Username;
        public static byte LocalID;
        public static NetworkPlayer LocalPlayer;
        public static bool HandlePacket;
        /// <summary>Does something for a packet the way a player here would do it, so that the other players hear of it.</summary>
        public static void Announce(Action action)
        {
            bool handling = HandlePacket;
            HandlePacket = false;
            try
            {
                action();
            }
            finally
            {
                HandlePacket = handling;
            }
        }
        public static Guid PartyID;
        // Null-safe: game code patched by the mod can run before the network objects exist.
        public static bool IsClient { get { return NetworkClient.Instance != null && NetworkClient.Instance.Status == NetworkClient.ConnectionStatus.Connected; } }
        public static bool IsServer { get { return NetworkServer.Instance != null && NetworkServer.Instance.Status == NetworkServer.ServerStatus.Running; } }
        public static bool IsMultiplayer { get { return IsClient || IsServer; } }
        public static bool GameLoaded;
        public static bool ClientLoaded;
        public static bool DisableAchievements;
        public static PauseState PauseState;
        public static Dictionary<string, SECTR_AudioCue> Audios = new Dictionary<string, SECTR_AudioCue>();
        public static ActorTable Actors = new ActorTable();
        public static Dictionary<int, NetworkRegion> Regions = new Dictionary<int, NetworkRegion>();
        public static Dictionary<string, NetworkLandplot> LandPlots = new Dictionary<string, NetworkLandplot>();
        public static Dictionary<string, GameObject> FXPrefabs = new Dictionary<string, GameObject>();
        public static Dictionary<string, NetworkAccessDoor> AccessDoors = new Dictionary<string, NetworkAccessDoor>();
        public static Dictionary<string, NetworkGordo> Gordos = new Dictionary<string, NetworkGordo>();
        public static Dictionary<int, NetworkSpawnResource> SpawnResources = new Dictionary<int, NetworkSpawnResource>();
        public static Dictionary<string, NetworkPuzzleSlot> PuzzleSlots = new Dictionary<string, NetworkPuzzleSlot>();
        public static Dictionary<string, NetworkWorldStateMasterSwitch> Switches = new Dictionary<string, NetworkWorldStateMasterSwitch>();
        public static Dictionary<string, NetworkGadgetSite> GadgetSites = new Dictionary<string, NetworkGadgetSite>();
        public static Dictionary<int, NetworkDirectedActorSpawner> Spawners = new Dictionary<int, NetworkDirectedActorSpawner>();
        public static Dictionary<int, NetworkSpawnerTrigger> SpawnerTriggers = new Dictionary<int, NetworkSpawnerTrigger>();
        public static Dictionary<string, NetworkTreasurePod> TreasurePods = new Dictionary<string, NetworkTreasurePod>();
        public static Dictionary<int, NetworkExchangeAcceptor> ExchangeAcceptors = new Dictionary<int, NetworkExchangeAcceptor>();
        public static Dictionary<int, NetworkFireColumn> FireColumns = new Dictionary<int, NetworkFireColumn>();
        public static Dictionary<int, NetworkKookadobaPatchNode> Kookadobas = new Dictionary<int, NetworkKookadobaPatchNode>();
        public static Dictionary<int, NetworkNutcracker> Nutcrackers = new Dictionary<int, NetworkNutcracker>();
        public static Dictionary<int, NetworkRaceTrigger> RaceTriggers = new Dictionary<int, NetworkRaceTrigger>();
        public static List<string> LemonTrees = new List<string>();

        /// <summary>
        /// The other SRML mods this game runs, as "id@version", for comparing with the other players' games.
        /// Taken from SRML's own list of loaded mods, so runtime-generated assemblies (Harmony, MonoMod)
        /// never count as mods. This mod itself is left out (the protocol number covers it), and so is
        /// every mod id listed in IgnoredMods in SlimesTogetherStrong/userdata.json (for client-side-only mods).
        /// </summary>
        public static List<string> Mods
        {
            get
            {
                var ignored = UserData.IgnoredMods ?? new List<string>();
                return SRML.SRModLoader.LoadedMods
                    .Where(m => m.Id != MainSRML.ModId && !ignored.Contains(m.Id))
                    .Select(m => m.Id + "@" + m.Version)
                    .OrderBy(m => m, StringComparer.Ordinal)
                    .ToList();
            }
        }

        /// <summary>The id part of an "id@version" entry of <see cref="Mods"/>.</summary>
        public static string ModId(string entry)
        {
            int at = entry.LastIndexOf('@');
            return at > 0 ? entry.Substring(0, at) : entry;
        }
    }
}
