using Lidgren.Network;

namespace SRMultiplayer.Packets
{
    /// <summary>This item comes out of the pod now. The host has created it.</summary>
    [Packet(PacketType.TreasurePodPrize)]
    public class PacketTreasurePodPrize : Packet
    {
        public string ID;
        public int Actor;

        public PacketTreasurePodPrize() { }
        public PacketTreasurePodPrize(NetIncomingMessage im) { Deserialize(im); }
    }
}
