using Lidgren.Network;

namespace SRMultiplayer.Packets
{
    [Packet(PacketType.ExchangeProgress)]
    public class PacketExchangeProgress : Packet
    {
        public byte Type;
        public ushort Ident;
        public int Progress;
        public bool Completed;

        public PacketExchangeProgress() { }
        public PacketExchangeProgress(NetIncomingMessage im) { Deserialize(im); }
    }
}
