using Lidgren.Network;

namespace SRMultiplayer.Packets
{
    /// <summary>Rush mode: a player opened a reward that gives the party more time.</summary>
    [Packet(PacketType.WorldEndTime)]
    public class PacketWorldEndTime : Packet
    {
        public double Added; // seconds in the game

        public PacketWorldEndTime() { }
        public PacketWorldEndTime(NetIncomingMessage im) { Deserialize(im); }
    }
}
