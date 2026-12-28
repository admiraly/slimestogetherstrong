using Lidgren.Network;
using SRMultiplayer.Packets;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using UnityEngine;

namespace SRMultiplayer.Networking
{
    public class NetworkServer : MonoBehaviour
    {
        public static NetworkServer Instance { get; private set; }

        public const int BasePort = 16500;
        public const int PortCount = 10;
        private const int MaxGuests = 8;

        private NetServer m_Server;
        private PortMapper m_PortMapper;

        public int Port { get; private set; }

        /// <summary>Hosting for the AI player on this PC, and for no one else.</summary>
        public bool OnlyHere { get; private set; }

        public PortMapper.MappingStatus PortMapping => m_PortMapper?.Status ?? PortMapper.MappingStatus.Off;
        public string PublicAddress => m_PortMapper?.PublicAddress;
        public List<NetConnection> Connections => m_Server.Connections;

        public static bool UPnPEnabled
        {
            get { return PlayerPrefs.GetInt("SRMP_UPnP", 1) == 1; }
            set { PlayerPrefs.SetInt("SRMP_UPnP", value ? 1 : 0); }
        }

        public enum ServerStatus
        {
            Stopped,
            Running
        }
        public ServerStatus Status { get; private set; }

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            Disconnect();
        }

        private void OnApplicationQuit()
        {
            Disconnect();
            m_PortMapper?.WaitUntilClosed(TimeSpan.FromSeconds(4)); // or the router keeps the port open for up to an hour
        }

        /// <summary>
        /// Starts hosting on the given port, or on the first free port from BasePort when port is 0.
        /// Returns false if no port could be bound. With onlyHere it's on any free port, and only this PC can reach it.
        /// </summary>
        public bool StartServer(int port = 0, bool onlyHere = false)
        {
            if (Status == ServerStatus.Running && (onlyHere || !OnlyHere)) return true;
            var server = onlyHere ? BindHere() : Bind(port);
            if (server == null)
            {
                SRMP.Log(port > 0 ? $"Port {port} is in use" : $"Ports {BasePort}-{BasePort + PortCount - 1} are all in use");
                return false;
            }
            if (Status == ServerStatus.Running) StopHosting(); // so far only for the AI player, who comes along
            m_Server = server;
            OnlyHere = onlyHere;
            SaveBackup.Backup("host-start", force: true);
            Port = m_Server.Port;
            Status = ServerStatus.Running;
            SRMP.Log("Hosting on port " + Port + (onlyHere ? " for this PC only" : ""));
            if (!onlyHere) m_PortMapper = m_Server.UPnP != null ? new PortMapper(m_Server.UPnP, Port, m_PortMapper) : null; // the last one may still be closing its port

            Globals.DisableAchievements = true;
            Globals.PartyID = Guid.NewGuid();
            ShareWorld();
            Ai.AiHost.Instance.OnHosting();
            return true;
        }

        /// <summary>
        /// Stops hosting for good: remembers the guests for the world's next save, tells everyone and closes the port. For leaving the world.
        /// </summary>
        public void Disconnect()
        {
            if (Status == ServerStatus.Stopped) return;
            NetworkPlayer.RememberAll();
            Status = ServerStatus.Stopped;
            m_PortMapper?.Stop();
            m_Server.Shutdown("The host closed the game or stopped hosting.");
            m_Server = null;
        }

        /// <summary>
        /// Stops hosting but keeps playing: also turns the world back into an ordinary single-player one.
        /// </summary>
        public void StopHosting()
        {
            Disconnect();
            UnshareWorld();
        }

        private static NetServer Bind(int port)
        {
            int first = port > 0 ? port : BasePort;
            int last = port > 0 ? port : BasePort + PortCount - 1;
            for (int p = first; p <= last; p++)
            {
                var config = Configuration(p);
                config.EnableUPnP = UPnPEnabled;
                config.EnableMessageType(NetIncomingMessageType.DiscoveryRequest);
#if DEBUG
                AutoTest.ApplyLag(config);
                config.EnableUPnP &= !AutoTest.Active || AutoTest.UPnP; // tests must never open a port on a real router
#endif
                var server = Start(config);
                if (server != null) return server;
            }
            return null;
        }

        private static NetServer BindHere()
        {
            var config = Configuration(0);
            config.LocalAddress = IPAddress.Loopback;
            return Start(config);
        }

        private static NetPeerConfiguration Configuration(int port)
        {
            var config = new NetPeerConfiguration(Globals.NetworkAppId) { Port = port, MaximumConnections = MaxGuests + 1 }; // and the AI player
            config.EnableMessageType(NetIncomingMessageType.ConnectionApproval);
            config.SuppressUnreliableUnorderedAcks = true; // nothing waits for them, and a full window would drop positions before they are sent; both sides must agree
            return config;
        }

        private static NetServer Start(NetPeerConfiguration config)
        {
            var server = new NetServer(config);
            try
            {
                server.Start();
                return server;
            }
            catch (System.Net.Sockets.SocketException)
            {
                server.Socket?.Close();
                return null;
            }
        }

        /// <summary>Gives every region and actor of the loaded world its network part, owned by the host where the host is.</summary>
        private static void ShareWorld()
        {
            Globals.LocalID = FreePlayerId();
            Globals.LocalPlayer = SRSingleton<SceneContext>.Instance.Player.AddComponent<NetworkPlayer>();
            Globals.LocalPlayer.ID = Globals.LocalID;
            Globals.LocalPlayer.Username = Globals.Username;
            Globals.LocalPlayer.HasLoaded = true;
            Globals.LocalPlayer.Spawn();
            Globals.Players.Add(Globals.LocalID, Globals.LocalPlayer);
            Globals.ClientLoaded = true;

            foreach (var netRegion in Globals.Regions.Values)
            {
                if (netRegion.Region.root.activeInHierarchy)
                {
                    netRegion.AddPlayer(Globals.LocalPlayer);
                    netRegion.TakeOwnership();
                }
            }
            foreach (var actor in SRSingleton<SceneContext>.Instance.GameModel.AllActors().Values)
            {
                if (actor.ident != Identifiable.Id.NONE && actor.ident != Identifiable.Id.PLAYER && !Identifiable.SCENE_OBJECTS.Contains(actor.ident))
                {
                    var netActor = actor.transform.gameObject.AddComponent<NetworkActor>();
                    netActor.ID = Utils.GetRandomActorID();
                    netActor.Ident = (ushort)actor.ident;
                    netActor.RegionSet = (byte)actor.currRegionSetId;
                    if (actor.transform.gameObject.activeInHierarchy)
                    {
                        netActor.Owner = Globals.LocalID;
                    }

                    Globals.Actors.Add(netActor.ID, netActor);
                }
            }
            foreach (var landPlot in SRSingleton<SceneContext>.Instance.GameModel.AllLandPlots().Values)
            {
                var netLandPlot = landPlot.gameObj.GetComponent<NetworkLandplot>();
                netLandPlot.Plot = landPlot.gameObj.GetComponentInChildren<LandPlot>(true);
            }
        }

        /// <summary>
        /// Undoes <see cref="ShareWorld"/>, so actors other players owned come back to life and hosting again starts clean.
        /// Removes components at once: a deferred removal would still be there if the player hosts again this frame.
        /// </summary>
        private static void UnshareWorld()
        {
            foreach (var netRegion in Globals.Regions.Values) netRegion.Unshare();
            foreach (var netActor in Globals.Actors.Values.ToList())
            {
                if (netActor == null) continue;
                NetworkActorFX.ClearMoods(netActor);
                DestroyImmediate(netActor);
            }
            Globals.Actors.Clear();
            foreach (var player in Globals.Players.Values.ToList())
            {
                if (player == null) continue;
                if (player.IsLocal)
                {
                    DestroyImmediate(player.PlayerObj);
                    DestroyImmediate(player); // the component only: it sits on the game's own player
                }
                else
                {
                    DestroyImmediate(player.gameObject);
                }
            }
            Globals.Players.Clear();
            Globals.LocalPlayer = null;
            Globals.LocalID = 0;
            Globals.ClientLoaded = false;
            Globals.DisableAchievements = false;
            // A menu that is open stops the time again, as in every single-player world, and the keys for playing with it
            if (SRSingleton<SceneContext>.Instance.TimeDirector.HasPauser() && !Levels.isSpecial()) Time.timeScale = 0;
        }

        private static byte FreePlayerId()
        {
            byte id = 1;
            while (Globals.Players.ContainsKey(id)) id++; // MaxGuests keeps this far below 255
            return id;
        }

        private void Update()
        {
            NetIncomingMessage im;
            while ((im = m_Server?.ReadMessage()) != null)
            {
                switch (im.MessageType)
                {
                    case NetIncomingMessageType.DiscoveryRequest:
                        OnDiscoveryRequest(im);
                        break;
                    case NetIncomingMessageType.ConnectionApproval:
                        OnConnectionApproval(im);
                        break;
                    case NetIncomingMessageType.StatusChanged:
                        OnStatusChanged(im);
                        break;
                    case NetIncomingMessageType.Data:
                        OnData(im);
                        break;
                    case NetIncomingMessageType.WarningMessage:
                    case NetIncomingMessageType.ErrorMessage:
                        SRMP.Log("[SERVER] " + im.ReadString());
                        break;
                }
                m_Server?.Recycle(im);
            }
        }

        /// <summary>Answers "is there a game here?" from the local network or a VPN. The internet gets no answer.</summary>
        private void OnDiscoveryRequest(NetIncomingMessage im)
        {
            if (!PrivateNetwork.Contains(im.SenderEndPoint.Address)) return;
            NetOutgoingMessage response = m_Server.CreateMessage();
            response.Write("Game of " + Globals.Username);
            response.Write(Port);
            m_Server.SendDiscoveryResponse(response, im.SenderEndPoint);
        }

        /// <summary>Lets a guest in or tells them why not. A request that can't be read is refused too, so it never keeps a connection slot.</summary>
        private void OnConnectionApproval(NetIncomingMessage im)
        {
            var connection = im.SenderConnection;
            string refusal;
            try
            {
                var request = JoinRequest.Read(im, Globals.ProtocolNumber, Globals.Version, Settings.HostCode, Ai.AiHost.Instance.SecretOrNull);
                refusal = ReasonToRefuse(request, im.SenderEndPoint.Address);
                if (refusal == null)
                {
                    Accept(connection, request);
                    return;
                }
            }
            catch (Exception e)
            {
                SRMP.Log("[SERVER] Unreadable join request: " + e.Message);
                refusal = "The host couldn't read your join request.";
            }
            connection.Deny(refusal);
        }

        /// <summary>Why this guest can't join, or null. Someone without the code learns nothing but that it's wrong.</summary>
        private static string ReasonToRefuse(JoinRequest request, IPAddress from)
        {
            if (request.Protocol != Globals.ProtocolNumber)
                return $"Version mismatch: the host runs Slimes Together Strong {Globals.Version} (protocol {Globals.ProtocolNumber}), you run protocol {request.Protocol}. Install the same release.";
            if (request.Version != Globals.Version)
                return $"Version mismatch: the host runs Slimes Together Strong {Globals.Version}, you run {request.Version}. Install the same release.";
            if (Ai.AiHost.Instance.IsAiPlayer(request, from)) return null; // this very game, so it has the same mods and DLCs
            if (request.Code != Settings.HostCode)
                return "That join code isn't right. The host finds it on their Multiplayer screen.";
            if (!Settings.IsValidUsername(request.Username))
                return "That username isn't allowed. " + Settings.UsernameRules;
            if (Globals.Players.Values.Count(p => p != null && !p.IsLocal && p.UUID != Ai.AiHost.PlayerId && p.UUID != request.PlayerId) >= MaxGuests)
                return "This game is full.";
            if (request.PlayerId == Guid.Empty || request.PlayerId == Ai.AiHost.PlayerId)
                return "Your game sent no player ID.";
            if (Globals.Players.Values.Any(p => p != null && p.UUID != request.PlayerId && string.Equals(p.Username, request.Username, StringComparison.OrdinalIgnoreCase)))
                return $"Someone called {request.Username} is already in this game. Pick another username.";

            // Both games must run the same SRML mods (id@version), apart from mods either side ignores.
            var ignored = Globals.UserData.IgnoredMods ?? new List<string>();
            var guestMods = request.Mods.Where(m => !ignored.Contains(Globals.ModId(m))).ToList();
            var missing = Globals.Mods.Except(guestMods).ToList();
            var extra = guestMods.Except(Globals.Mods).ToList();
            if (missing.Count > 0 || extra.Count > 0)
            {
                return "Mods mismatch. Everyone needs the same SRML mods.\n"
                    + (missing.Count > 0 ? "You're missing: " + string.Join(", ", missing) + "\n" : "")
                    + (extra.Count > 0 ? "The host doesn't have: " + string.Join(", ", extra) + "\n" : "");
            }

            if (Globals.UserData.CheckDLC)
            {
                var hostDlcs = SRSingleton<GameContext>.Instance.DLCDirector.Installed.ToList();
                var guestDlcs = request.Dlcs.Select(d => (DLCPackage.Id)d).ToList();
                if (!new HashSet<DLCPackage.Id>(hostDlcs).SetEquals(guestDlcs))
                    return "DLC mismatch. The host has: " + ListOf(hostDlcs) + "\nYou have: " + ListOf(guestDlcs);
            }
            return null;
        }

        private static string ListOf(List<DLCPackage.Id> dlcs) => dlcs.Count == 0 ? "none" : string.Join(", ", dlcs);

        private void Accept(NetConnection connection, JoinRequest request)
        {
            // A guest who lost the connection can be back before the host notices that they were gone.
            var before = Globals.Players.Values.FirstOrDefault(p => p != null && p.UUID == request.PlayerId);
            if (before != null)
            {
                before.Connection.Disconnect("You were disconnected because someone with your player ID joined.");
                RemovePlayer(before);
            }

            byte id = FreePlayerId();
            var player = new GameObject(request.Username + "(" + id + ")").AddComponent<NetworkPlayer>();
            player.Connection = connection;
            player.UUID = request.PlayerId;
            player.ID = id;
            player.Username = request.Username;
            player.Mods = request.Mods;
            player.DLCs = request.Dlcs.Select(d => (DLCPackage.Id)d).ToList();
            connection.Tag = player;
            Globals.Players.Add(id, player);

            NetOutgoingMessage hail = CreateMessage();
            hail.Write(id);
            hail.Write(Globals.PartyID.ToByteArray());
            hail.Write((byte)SRSingleton<SceneContext>.Instance.GameModel.currGameMode);
            connection.Approve(hail);
        }

        private void OnStatusChanged(NetIncomingMessage im)
        {
            var status = (NetConnectionStatus)im.ReadByte();
            var player = im.SenderConnection.Tag as NetworkPlayer;
            if (player is null) return; // refused, or already gone

            if (status == NetConnectionStatus.Connected)
            {
                SRMP.Log($"Player connected: {player} with mods [{string.Join(", ", player.Mods)}] and DLCs [{string.Join(", ", player.DLCs)}]");
                new PacketPlayerJoined()
                {
                    ID = player.ID,
                    Username = player.Username
                }.SendToAllExcept(player);

                // Not with the approval: whoever joins, loads or leaves before the guest is connected can't be announced to them.
                foreach (var other in Globals.Players.Values.Where(p => p != player))
                {
                    new PacketPlayerJoined() { ID = other.ID, Username = other.Username }.Send(player);
                    if (other.HasLoaded) new PacketPlayerLoaded() { ID = other.ID }.Send(player);
                }
            }
            else if (status == NetConnectionStatus.Disconnected)
            {
                RemovePlayer(player);
            }
        }

        private void RemovePlayer(NetworkPlayer player)
        {
            player.Connection.Tag = null;
            if (player.HasLoaded) player.Remember();
            Globals.Players.Remove(player.ID);
            player.OnLeft();
            Ai.AiHost.Instance.OnLeft(player);
            SRMP.Log($"Player disconnected: {player}");
            Destroy(player.gameObject);
            SendToAll(new PacketPlayerLeft()
            {
                ID = player.ID
            });
        }

        private void OnData(NetIncomingMessage im)
        {
            var player = im.SenderConnection.Tag as NetworkPlayer;
            if (player is null) return;

            var type = PacketType.Unknown;
            Globals.HandlePacket = true;
            try
            {
                type = (PacketType)im.ReadUInt16();
                NetworkHandlerServer.HandlePacket(type, im, player);
            }
            catch (Exception ex)
            {
                SRMP.Log($"[SERVER] Could not handle packet {type} from {player}\n{ex}");
            }
            finally
            {
                Globals.HandlePacket = false;
            }
        }

        public void SendToAll(Packet packet, NetDeliveryMethod method = NetDeliveryMethod.ReliableOrdered, int sequence = 0)
        {
            if (m_Server == null) return; // single player before hosting: there is no one to send to
            var om = CreateMessage();
            packet.Serialize(om);

            m_Server?.SendToAll(om, method, sequence);
        }

        public void SendToAll(NetOutgoingMessage packet, NetDeliveryMethod method = NetDeliveryMethod.ReliableOrdered, int sequence = 0)
        {
            m_Server?.SendToAll(packet, method, sequence);
        }

        public void SendToAll(NetOutgoingMessage packet, NetworkPlayer player, NetDeliveryMethod method = NetDeliveryMethod.ReliableOrdered, int sequence = 0)
        {
            m_Server?.SendToAll(packet, player.Connection, method, sequence);
        }

        internal void SendTo(Packet packet, List<NetConnection> cons, NetDeliveryMethod method, int sequence)
        {
            if (m_Server != null && cons.Count > 0) // no server: single player, or closing the game
            {
                var om = CreateMessage();
                packet.Serialize(om);

                m_Server.SendMessage(om, cons, method, sequence);
            }
        }

        public void SendToAllExcept(Packet packet, NetworkPlayer player, NetDeliveryMethod method = NetDeliveryMethod.ReliableOrdered, int sequence = 0)
        {
            var om = CreateMessage();
            packet.Serialize(om);

            List<NetConnection> cons = new List<NetConnection>();
            foreach (var p in Globals.Players.Values.ToList())
            {
                if (p.ID != player.ID)
                {
                    cons.Add(p.Connection);
                }
            }
            if (cons.Count > 0)
            {
                m_Server?.SendMessage(om, cons, method, sequence);
            }
        }

        public void Send(NetConnection connection, IPacket packet, NetDeliveryMethod method = NetDeliveryMethod.ReliableOrdered, int sequence = 0)
        {
            var om = CreateMessage();
            packet.Serialize(om);

            connection.SendMessage(om, method, sequence);
        }

        public NetOutgoingMessage CreateMessage()
        {
            return m_Server?.CreateMessage();
        }
    }
}
