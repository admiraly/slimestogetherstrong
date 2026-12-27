using Lidgren.Network;

namespace SRMultiplayer.Packets
{
    /// <summary>How many gadgets the players have fabricated in this world, which decides when better treasure crackers are for sale. Only the host sends it.</summary>
    [Packet(PacketType.GadgetsFabricated)]
    public class PacketGadgetsFabricated : Packet
    {
        public int Count;

        public PacketGadgetsFabricated() { }
        public PacketGadgetsFabricated(NetIncomingMessage im) { Deserialize(im); }
    }
}
