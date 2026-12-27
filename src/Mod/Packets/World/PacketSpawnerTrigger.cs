using Lidgren.Network;

namespace SRMultiplayer.Packets
{
    /// <summary>A guest walked into an ambush. The host decides whether it comes, and sends this with the number of slimes to the game that runs the area.</summary>
    [Packet(PacketType.SpawnerTrigger)]
    public class PacketSpawnerTrigger : Packet
    {
        public int ID;
        public int Count;

        public PacketSpawnerTrigger() { }
        public PacketSpawnerTrigger(NetIncomingMessage im) { Deserialize(im); }
    }
}
