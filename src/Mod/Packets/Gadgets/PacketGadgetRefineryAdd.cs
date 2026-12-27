using Lidgren.Network;

namespace SRMultiplayer.Packets
{
    /// <summary>Something was put into the refinery.</summary>
    [Packet(PacketType.GadgetRefineryAdd)]
    public class PacketGadgetRefineryAdd : Packet
    {
        public ushort ID;
        public int Count;

        public PacketGadgetRefineryAdd() { }
        public PacketGadgetRefineryAdd(NetIncomingMessage im) { Deserialize(im); }
    }
}
