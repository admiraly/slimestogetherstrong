using Lidgren.Network;

namespace SRMultiplayer.Packets
{
    /// <summary>What a player wants from the AI player. The host starts it and sends it away, everything else goes on to it.</summary>
    [Packet(PacketType.AiOrder)]
    public class PacketAiOrder : Packet
    {
        public byte Player; // who wants it, set by the host
        public int Number; // set by the host, to tell which order the AI player's reports are about
        public byte Order;
        public string Where; // what it's about, see Ai.Order
        public ushort Item;
        public int Count;

        public PacketAiOrder() { }
        public PacketAiOrder(NetIncomingMessage im) { Deserialize(im); }
    }

    /// <summary>Whether the AI player is here, and what it is doing.</summary>
    [Packet(PacketType.AiState)]
    public class PacketAiState : Packet
    {
        public byte Player; // the AI player's number, 0 while it isn't in the world
        public byte State; // set by the host
        public int Number; // of the last order it got, 0 for none since it joined
        public byte Order;
        public string Doing;

        public PacketAiState() { }
        public PacketAiState(NetIncomingMessage im) { Deserialize(im); }
    }
}
