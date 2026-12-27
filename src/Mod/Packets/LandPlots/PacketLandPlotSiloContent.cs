using Lidgren.Network;

namespace SRMultiplayer.Packets
{
    /// <summary>What a slot of a storage holds, as the host knows it.</summary>
    [Packet(PacketType.LandPlotSiloContent)]
    public class PacketLandPlotSiloContent : Packet
    {
        public string ID;
        public int Slot;
        public ushort Ident;
        public int Count;

        public PacketLandPlotSiloContent() { }
        public PacketLandPlotSiloContent(NetIncomingMessage im) { Deserialize(im); }
    }
}
