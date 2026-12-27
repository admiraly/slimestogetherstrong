using Lidgren.Network;

namespace SRMultiplayer.Packets
{
    /// <summary>The instrument the world's echo notes sound like. The host also tells which new ones a gordo gave.</summary>
    [Packet(PacketType.WorldInstrument)]
    public class PacketWorldInstrument : Packet
    {
        public byte Instrument;
        public bool New; // unlocked, not chosen

        public PacketWorldInstrument() { }
        public PacketWorldInstrument(NetIncomingMessage im) { Deserialize(im); }
    }
}
