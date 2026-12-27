using Lidgren.Network;

namespace SRMultiplayer.Packets
{
    /// <summary>Something happened on the ranch that every player should know of. Sent by the game that noticed it.</summary>
    [Packet(PacketType.RanchAlert)]
    public class PacketRanchAlert : Packet
    {
        public byte Kind;
        public byte Part;
        public ushort Ident; // of the slime that escaped

        public PacketRanchAlert() { }
        public PacketRanchAlert(NetIncomingMessage im) { Deserialize(im); }
    }
}
