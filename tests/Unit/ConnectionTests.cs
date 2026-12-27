using System.Net;
using System.Net.Sockets;
using Lidgren.Network;
using Xunit;

/// <summary>Real connections between two peers on this computer.</summary>
public class ConnectionTests : IDisposable
{
    private readonly NetServer m_Server = new(new NetPeerConfiguration("test") { LocalAddress = IPAddress.Loopback });
    private readonly NetClient m_Client = new(new NetPeerConfiguration("test") { LocalAddress = IPAddress.Loopback });

    public ConnectionTests()
    {
        m_Server.Start();
        m_Client.Start();
        m_Client.Connect(new IPEndPoint(IPAddress.Loopback, m_Server.Port));
        Until(() => m_Client.ConnectionStatus == NetConnectionStatus.Connected && m_Guest?.Status == NetConnectionStatus.Connected);
    }

    public void Dispose()
    {
        m_Client.Shutdown("");
        m_Server.Shutdown("");
    }

    private NetConnection? m_Guest; // the client, as the server sees it
    private byte[]? m_Received;

    /// <summary>Handles both sides' messages until something is true. A connection's status only changes when its messages are read.</summary>
    private void Until(Func<bool> done)
    {
        for (int i = 0; i < 300; i++)
        {
            while (m_Client.ReadMessage() != null) { }
            for (NetIncomingMessage im; (im = m_Server.ReadMessage()) != null;)
            {
                m_Guest ??= im.SenderConnection;
                if (im.MessageType == NetIncomingMessageType.Data) m_Received = im.ReadBytes(im.LengthBytes);
            }
            if (done()) return;
            Thread.Sleep(10);
        }
        Assert.Fail("Still waiting after 3 seconds.");
    }

    [Theory]
    [InlineData(100)]
    [InlineData(5_000)]
    [InlineData(1_000_000)]
    public void Messages_of_any_normal_size_arrive_whole(int size)
    {
        var data = new byte[size];
        new Random(1).NextBytes(data);
        var message = m_Client.CreateMessage();
        message.Write(data);
        m_Client.SendMessage(message, NetDeliveryMethod.ReliableOrdered);
        Until(() => m_Received != null);
        Assert.Equal(data, m_Received);
    }

    // The first fragment of a message that claims to be 256 MB, or whose header makes no sense, sent as raw bytes from the guest's own port.
    [Theory]
    [InlineData(1, int.MaxValue, 1000, 0)]
    [InlineData(1, 8000, 0, 0)]
    [InlineData(1, 8000, 100, 50)]
    [InlineData(1, 8000, 100, 9)]
    [InlineData(1, 800, 10, 0)]
    public void A_made_up_fragment_disconnects_its_sender(int group, int totalBits, int chunkSize, int chunk)
    {
        var header = new byte[32];
        int length = NetFragmentationHelper.WriteHeader(header, 0, group, totalBits, chunkSize, chunk);
        var body = header.Take(length).Concat(new byte[200]).ToArray();
        int bits = body.Length * 8;
        var packet = new byte[] { (byte)NetMessageType.UserUnreliable, 1, 0, (byte)bits, (byte)(bits >> 8) }.Concat(body).ToArray();
        m_Client.RawSend(packet, 0, packet.Length, new IPEndPoint(IPAddress.Loopback, m_Server.Port));
        Until(() => m_Server.ConnectionsCount == 0);
        Assert.Null(m_Received);
    }

    private static void Relay(UdpClient socket, Action<byte[], IPEndPoint> forward) => new Thread(() =>
    {
        var from = new IPEndPoint(IPAddress.Any, 0);
        try { while (true) forward(socket.Receive(ref from), from); }
        catch (Exception e) when (e is SocketException or ObjectDisposedException) { /* the test is over */ }
    }) { IsBackground = true }.Start();

    /// <summary>Some routers answer from another port than the one that was asked. The guest must accept that.</summary>
    [Fact]
    public void A_host_answering_from_another_port_can_be_joined()
    {
        using var asked = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));    // what the guest connects to
        using var answering = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0)); // what the guest hears back from
        var host = new IPEndPoint(IPAddress.Loopback, m_Server.Port);
        var guest = new NetClient(new NetPeerConfiguration("test") { LocalAddress = IPAddress.Loopback });
        guest.Start();
        try
        {
            var guestEnd = new IPEndPoint(IPAddress.Loopback, guest.Port);
            Relay(asked, (data, _) => answering.Send(data, data.Length, host));
            Relay(answering, (data, from) => answering.Send(data, data.Length, from.Port == host.Port ? guestEnd : host));
            guest.Connect((IPEndPoint)asked.Client.LocalEndPoint!);
            var problems = new List<string>();
            Until(() =>
            {
                for (NetIncomingMessage im; (im = guest.ReadMessage()) != null;)
                    if (im.MessageType is NetIncomingMessageType.ErrorMessage or NetIncomingMessageType.WarningMessage) problems.Add(im.ReadString());
                return guest.ConnectionStatus == NetConnectionStatus.Connected && m_Server.ConnectionsCount == 2;
            });
            Assert.Empty(problems);
        }
        finally { guest.Shutdown(""); }
    }

    [Fact]
    public void Every_refused_guest_hears_why_and_frees_its_place()
    {
        var config = new NetPeerConfiguration("test") { LocalAddress = IPAddress.Loopback, MaximumConnections = 8 };
        config.EnableMessageType(NetIncomingMessageType.ConnectionApproval);
        var host = new NetServer(config);
        host.Start();
        var guests = Enumerable.Range(0, 8).Select(_ => new NetClient(new NetPeerConfiguration("test") { LocalAddress = IPAddress.Loopback })).ToList();
        try
        {
            foreach (var guest in guests) guest.Start();
            for (int round = 0; round < 3; round++) // from the second on, only places that were freed are left
            {
                var answers = new Dictionary<NetClient, string>();
                foreach (var guest in guests) guest.Connect(new IPEndPoint(IPAddress.Loopback, host.Port));
                Until(() =>
                {
                    for (NetIncomingMessage im; (im = host.ReadMessage()) != null;)
                        if (im.MessageType == NetIncomingMessageType.ConnectionApproval) im.SenderConnection.Deny("wrong code");
                    foreach (var guest in guests)
                        for (NetIncomingMessage im; (im = guest.ReadMessage()) != null;)
                            if (im.MessageType == NetIncomingMessageType.StatusChanged && (NetConnectionStatus)im.ReadByte() == NetConnectionStatus.Disconnected) answers[guest] = im.ReadString();
                    return answers.Count == guests.Count;
                });
                Assert.All(answers.Values, answer => Assert.Equal("wrong code", answer));
            }
        }
        finally
        {
            foreach (var guest in guests) guest.Shutdown("");
            host.Shutdown("");
        }
    }

    [Theory]
    [InlineData("2001:db8::1 192.0.2.1 192.0.2.2", "192.0.2.1")]
    [InlineData("2001:db8::1 2001:db8::2", "2001:db8::1")]
    [InlineData("", null)]
    public void A_name_with_both_kinds_of_address_is_joined_over_IPv4(string addresses, string? expected)
    {
        var all = addresses.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(IPAddress.Parse).ToArray();
        Assert.Equal(expected, NetUtility.PreferIPv4(all)?.ToString());
    }
}
