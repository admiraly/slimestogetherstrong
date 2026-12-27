using Lidgren.Network;

namespace SRMultiplayer.Packets
{
    [Packet(PacketType.WorldSlimeGateOpen)]
    public class PacketWorldSlimeGateOpen : Packet
    {
        public string ID;

        public PacketWorldSlimeGateOpen() { }
        public PacketWorldSlimeGateOpen(NetIncomingMessage im) { Deserialize(im); }
    }
}
