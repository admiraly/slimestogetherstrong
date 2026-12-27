using Lidgren.Network;

namespace SRMultiplayer.Packets
{
    /// <summary>A guest asks for a pin on the map or for its removal, or the host tells everyone of it.</summary>
    [Packet(PacketType.MapPin)]
    public class PacketMapPin : Packet
    {
        public int ID; // the host's to give
        public bool Removed;
        public float X;
        public float Y;
        public int Player; // the number of the one who placed it, given by the host too

        public PacketMapPin() { }
        public PacketMapPin(NetIncomingMessage im) { Deserialize(im); }
    }
}
