using Lidgren.Network;

namespace SRMultiplayer.Packets
{
    /// <summary>A guest asks to fabricate a gadget. The host pays for it and adds it, then sends back whether it could.</summary>
    [Packet(PacketType.GadgetFabricate)]
    public class PacketGadgetFabricate : Packet
    {
        public ushort ID;
        public bool Made;

        public PacketGadgetFabricate() { }
        public PacketGadgetFabricate(NetIncomingMessage im) { Deserialize(im); }
    }
}
