using Lidgren.Network;

namespace SRMultiplayer.Packets
{
    /// <summary>A player came near this gordo, which makes it burst, or it has now burst.</summary>
    [Packet(PacketType.EchoNoteGordo)]
    public class PacketEchoNoteGordo : Packet
    {
        public string ID;
        public bool Burst;

        public PacketEchoNoteGordo() { }
        public PacketEchoNoteGordo(NetIncomingMessage im) { Deserialize(im); }
    }
}
