using Lidgren.Network;
using SRMultiplayer.Packets;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SRMultiplayer.Networking
{
    public class NetworkClient : SRSingleton<NetworkClient>
    {
        private NetClient m_Client;

        public enum ConnectionStatus
        {
            Disconnected,
            Connecting,
            Connected
        }

        public struct LocalGame
        {
            public string Name;
            public string IP;
            public int Port;
        }

        public ConnectionStatus Status;
        public NetPeerStatistics Statistics { get { return m_Client.Statistics; } }
        public NetConnection Connection { get { return m_Client?.ServerConnection; } }
        public int Port { get { return m_Client.Port; } }
        public List<LocalGame> LocalGames = new List<LocalGame>();

        private void Start() => OpenSocket();

        private void OpenSocket()
        {
            NetPeerConfiguration config = new NetPeerConfiguration(Globals.NetworkAppId);
            config.EnableMessageType(NetIncomingMessageType.DiscoveryResponse);

            config.SuppressUnreliableUnorderedAcks = true; // nothing waits for them, and a full window would drop positions before they are sent; both sides must agree
            AutoTest.ApplyLag(config);
            m_Client = new NetClient(config);
            m_Client.Start();
        }

        public void SendDiscoverMessage()
        {
            LocalGames.Clear();
            for (int port = NetworkServer.BasePort; port < NetworkServer.BasePort + NetworkServer.PortCount; port++)
                m_Client.DiscoverLocalPeers(port);
        }

        public bool IsJoining => Status != ConnectionStatus.Disconnected;

        // What the player picked to join, remembered as a recent host once the connection succeeds.
        private string m_JoinName, m_JoinAddress, m_JoinCode;

        /// <summary>
        /// Joins the game at host (an IP address or a name) and port with the host's join code.
        /// </summary>
        public void Join(string host, int port, string code, string name = null)
        {
            if (IsJoining) return;
            host = host?.Trim();
            if (string.IsNullOrEmpty(host))
            {
                Fail("Type the host's IP address.");
                return;
            }
            IPAddress address = null;
            try { address = NetUtility.Resolve(host); } catch (Exception e) { SRMP.Log($"Couldn't resolve {host}: {e.Message}"); }
            if (address == null)
            {
                Fail($"Couldn't find {host}. Check the address.");
                return;
            }
            if (IPAddress.IPv6Loopback.Equals(address)) address = IPAddress.Loopback;

            m_JoinName = name;
            m_JoinAddress = Settings.FormatAddress(host, port);
            m_JoinCode = code;
            SRMP.Log("Joining " + m_JoinAddress);
            Status = ConnectionStatus.Connecting;
            try
            {
                // When the host never heard that this guest left, it takes a join from the same port for part of the old connection.
                m_Client.Shutdown("goodbye");
                OpenSocket();

                var hail = CreateMessage();
                new JoinRequest
                {
                    Protocol = Globals.ProtocolNumber,
                    Code = code,
                    PlayerId = Globals.UserData.UUID,
                    Username = Globals.Username,
                    Mods = Globals.Mods,
                    Dlcs = SRSingleton<GameContext>.Instance.DLCDirector.Installed.Select(dlc => (byte)dlc).ToList()
                }.Write(hail);
                m_Client.Connect(new IPEndPoint(address, port), hail);
            }
            catch (Exception e)
            {
                Status = ConnectionStatus.Disconnected;
                SRMP.Log($"Couldn't connect to {m_JoinAddress}: {e}");
                Fail($"Couldn't connect to {m_JoinAddress}. {e.Message}");
            }
        }

        private static void Fail(string message) => MultiplayerUI.Instance.ConnectResponse(MultiplayerUI.ConnectError.Message, message);

        private void Update()
        {
            NetIncomingMessage im;
            while ((im = m_Client?.ReadMessage()) != null)
            {
                switch (im.MessageType)
                {
                    case NetIncomingMessageType.DebugMessage:
                    case NetIncomingMessageType.ErrorMessage:
                    case NetIncomingMessageType.WarningMessage:
                    case NetIncomingMessageType.VerboseDebugMessage:
                        {
                            string text = im.ReadString();
                            SRMP.Log("[NetworkClient] " + text);
                        }
                        break;
                    case NetIncomingMessageType.DiscoveryResponse:
                        {
                            var game = new LocalGame()
                            {
                                Name = im.ReadString(),
                                Port = im.ReadInt32(),
                                IP = im.SenderEndPoint.Address.ToString()
                            };
                            if (LocalGames.Any(g => g.IP == game.IP && g.Port == game.Port)) break;
                            LocalGames.Add(game);
                        }
                        break;
                    case NetIncomingMessageType.StatusChanged:
                        {
                            NetConnectionStatus status = (NetConnectionStatus)im.ReadByte();
                            string reason = im.ReadString();
                            SRMP.Log("[NetworkClient] " + NetUtility.ToHexString(im.SenderConnection.RemoteUniqueIdentifier) + " " + status + ": " + reason);

                            if (status == NetConnectionStatus.Connected)
                            {
                                Status = ConnectionStatus.Connected;
                                Settings.JoinCode = m_JoinCode;
                                RecentHosts.Remember(m_JoinName, m_JoinAddress, m_JoinCode);
                                try
                                {
                                    EnterHostsWorld(im.SenderConnection.RemoteHailMessage);
                                }
                                catch (Exception e)
                                {
                                    SRMP.Log("Couldn't enter the host's world: " + e);
                                    Disconnect("Error while joining");
                                    Fail("Couldn't enter the host's world. The log has the details.");
                                }
                            }
                            else if (status == NetConnectionStatus.Disconnected)
                            {
                                if (reason != "goodbye")
                                {
                                    if(reason.Equals("kicked"))
                                    {
                                        MultiplayerUI.Instance.ConnectResponse(MultiplayerUI.ConnectError.Kicked);
                                    }
                                    else
                                    {
                                        MultiplayerUI.Instance.ConnectResponse(MultiplayerUI.ConnectError.Message, reason);
                                    }
                                }
                                Status = ConnectionStatus.Disconnected;
                                if (SceneManager.GetActiveScene().buildIndex == 3)
                                {
                                    SceneManager.LoadScene(2);
                                }
                            }
                        }
                        break;
                    case NetIncomingMessageType.Data:
                        {
                            var type = PacketType.Unknown;
                            Globals.HandlePacket = true;
                            try
                            {
                                type = (PacketType)im.ReadUInt16();
                                NetworkHandlerClient.HandlePacket(type, im);
                            }
                            catch (Exception ex)
                            {
                                SRMP.Log($"[NetworkClient] Could not handle packet {type}\n{ex}");
                            }
                            finally
                            {
                                Globals.HandlePacket = false;
                            }
                        }
                        break;
                    default:
                        SRMP.Log("[NetworkClient] Unhandled type: " + im.MessageType + " " + im.LengthBytes + " bytes " + im.DeliveryMethod + "|" + im.SequenceChannel);
                        break;
                }
                m_Client.Recycle(im);
            }

        }

        /// <summary>Reads who is in the host's game, then loads a fresh world for the host's one to be copied into.</summary>
        private void EnterHostsWorld(NetIncomingMessage hail)
        {
            Globals.LocalID = hail.ReadByte();
            int playerCount = hail.ReadCount();
            for (int i = 0; i < playerCount; i++)
            {
                byte id = hail.ReadByte();
                string username = hail.ReadString();
                bool hasLoaded = hail.ReadBoolean();

                var playerObject = new GameObject($"{username} ({id})");
                var player = playerObject.AddComponent<NetworkPlayer>();
                DontDestroyOnLoad(playerObject);

                player.ID = id;
                player.Username = username;
                player.HasLoaded = hasLoaded;
                Globals.Players.Add(id, player);

                if (id == Globals.LocalID)
                {
                    Globals.LocalPlayer = player;
                }
            }
            Globals.PartyID = new Guid(hail.ReadBytes(16));
            var gameMode = (PlayerState.GameMode)hail.ReadByte();
            Globals.HostSaveName = hail.ReadString();

            SRSingleton<GameContext>.Instance.AutoSaveDirector.LoadNewGame(Patches.AutoSaveDirector_SaveGame.GuestWorldName, Identifiable.Id.GOLD_SLIME, gameMode, () =>
            {
                Disconnect("Error loading save");

                SceneManager.LoadScene(2);
            });
        }

        public void Disconnect(string message = "goodbye")
        {
            Status = ConnectionStatus.Disconnected;
            m_Client?.Disconnect(message);
        }

        public void Send(Packet packet, NetDeliveryMethod method, int sequence)
        {
            if (m_Client == null || m_Client.ConnectionStatus != NetConnectionStatus.Connected) return;

            var om = CreateMessage();
            packet.Serialize(om);

            m_Client?.SendMessage(om, method, sequence);
        }

        public void Send(NetOutgoingMessage om, NetDeliveryMethod method, int sequence)
        {
            if (m_Client == null || m_Client.ConnectionStatus != NetConnectionStatus.Connected) return;

            m_Client?.SendMessage(om, method, sequence);
        }

        public NetOutgoingMessage CreateMessage()
        {
            return m_Client?.CreateMessage();
        }
    }
}