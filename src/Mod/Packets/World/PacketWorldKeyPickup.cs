using Lidgren.Network;

namespace SRMultiplayer.Packets
{
    [Packet(PacketType.WorldKeyPickup)]
    public class PacketWorldKeyPickup : Packet
    {
        public int ID;

        public PacketWorldKeyPickup() { }
        public PacketWorldKeyPickup(NetIncomingMessage im) { Deserialize(im); }
    }
}
