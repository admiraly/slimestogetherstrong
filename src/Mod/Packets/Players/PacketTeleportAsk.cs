using Lidgren.Network;

namespace SRMultiplayer.Packets
{
    /// <summary>A player is about to teleport to another one and asks that one's game where to arrive.</summary>
    [Packet(PacketType.TeleportAsk)]
    public class PacketTeleportAsk : Packet
    {
        public byte Visitor; // set by the host
        public byte Friend;

        public PacketTeleportAsk() { }
        public PacketTeleportAsk(NetIncomingMessage im) { Deserialize(im); }
    }
}
