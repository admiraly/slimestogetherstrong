using System.Reflection;
using Lidgren.Network;
using SRMultiplayer.Packets;
using Xunit;

/// <summary>Packets keep the bytes they had when every field was looked up by reflection for every packet.</summary>
public class PacketTests
{
    /// <summary>Every kind of field the mod's packets have, apart from Unity's. The packettest command checks the real packets in the game.</summary>
    [Packet(PacketType.ActorFX)]
    private class Sample
    {
        public string Zone = "";
        public int ID;
        public bool lowercase;
        public byte Owner;
        public ushort Ident;
        public short Offset;
        public float Speed;
        public double SendTime;
        public bool Flag;
        public string Ammo = "";
        public List<int>? Extra { get; set; } // properties are written by the packet itself
    }

    [Packet(PacketType.PlayerLoaded)]
    private class Empty { }

    private static readonly NetPeer s_Peer = new(new NetPeerConfiguration("test"));

    private static Sample Example() => new()
    {
        Zone = "Räumchen 1", ID = -123456789, lowercase = true, Owner = 7, Ident = 65000, Offset = -2, Speed = -0.25f, SendTime = 1234.5678, Ammo = "", Flag = false, Extra = [1]
    };

    private static byte[] Bytes(Action<NetOutgoingMessage> write)
    {
        var message = s_Peer.CreateMessage();
        write(message);
        return message.Data.Take(message.LengthBytes).ToArray();
    }

    [Fact]
    public void Fields_are_written_as_reflection_wrote_them()
    {
        var old = Bytes(m => m.WriteAllFields(Example(), BindingFlags.Public | BindingFlags.Instance));
        Assert.Equal(old, Bytes(m => PacketFormat.Of(typeof(Sample)).WriteFields(m, Example())));
        // Captured from the code before the change, so both can't drift together.
        Assert.Equal("00D66548F1D1FBFBFF1FB4EA73B515294D02010000FA2E480D93D6B58DA195B981C400", Convert.ToHexString(old));
    }

    [Fact]
    public void Fields_come_back_as_they_were_written()
    {
        var data = Bytes(m => PacketFormat.Of(typeof(Sample)).WriteFields(m, Example()));
        var message = new NetIncomingMessage(NetIncomingMessageType.Data) { Data = data, LengthBytes = data.Length };
        var read = new Sample();
        PacketFormat.Of(typeof(Sample)).ReadFields(message, read);
        foreach (var field in typeof(Sample).GetFields()) Assert.Equal(field.GetValue(Example()), field.GetValue(read));
        Assert.Null(read.Extra);
    }

    [Fact]
    public void A_cut_off_packet_is_refused()
    {
        var data = Bytes(m => PacketFormat.Of(typeof(Sample)).WriteFields(m, Example()));
        var message = new NetIncomingMessage(NetIncomingMessageType.Data) { Data = data, LengthBytes = data.Length - 4 };
        Assert.Throws<NetException>(() => PacketFormat.Of(typeof(Sample)).ReadFields(message, new Sample()));
    }

    [Fact]
    public void A_type_keeps_its_number_and_may_have_no_fields()
    {
        Assert.Equal(PacketType.PlayerLoaded, PacketFormat.Of(typeof(Empty)).Type);
        Assert.Empty(Bytes(m => PacketFormat.Of(typeof(Empty)).WriteFields(m, new Empty())));
    }
}
