using Lidgren.Network;

namespace SRMultiplayer.Packets
{
    /// <summary>An auto-feeder has fed: how far it is now.</summary>
    [Packet(PacketType.LandPlotFeed)]
    public class PacketLandPlotFeed : Packet
    {
        public string ID;
        public double NextTime;
        public int Remaining;

        public PacketLandPlotFeed() { }
        public PacketLandPlotFeed(NetIncomingMessage im) { Deserialize(im); }
    }
}
