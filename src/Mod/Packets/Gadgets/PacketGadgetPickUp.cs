using Lidgren.Network;

namespace SRMultiplayer.Packets
{
    /// <summary>A guest asks to pick up this gadget. The host does it, so that it goes back into the stock only once.</summary>
    [Packet(PacketType.GadgetPickUp)]
    public class PacketGadgetPickUp : Packet
    {
        public string ID;
        public ushort Ident;

        public PacketGadgetPickUp() { }
        public PacketGadgetPickUp(NetIncomingMessage im) { Deserialize(im); }
    }
}
