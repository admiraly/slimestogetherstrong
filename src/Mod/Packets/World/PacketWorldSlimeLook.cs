using Lidgren.Network;

namespace SRMultiplayer.Packets
{
    /// <summary>A look this type of slime has: unlocked, and the one they all wear when it is the chosen one. Like the ranch's colours, it belongs to the world.</summary>
    [Packet(PacketType.WorldSlimeLook)]
    public class PacketWorldSlimeLook : Packet
    {
        public ushort Slime;
        public byte Look;
        public bool Chosen;

        public PacketWorldSlimeLook() { }
        public PacketWorldSlimeLook(NetIncomingMessage im) { Deserialize(im); }
    }
}
