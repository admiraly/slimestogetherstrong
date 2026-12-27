using Lidgren.Network;

namespace SRMultiplayer.Packets
{
    /// <summary>A player watered a garden or a wild patch.</summary>
    [Packet(PacketType.SpawnResourceWater)]
    public class PacketSpawnResourceWater : Packet
    {
        public string PlotID; // empty for a wild patch
        public int ResourceID;
        public float Amount;

        public PacketSpawnResourceWater() { }
        public PacketSpawnResourceWater(NetIncomingMessage im) { Deserialize(im); }
    }
}
