using Lidgren.Network;

namespace SRMultiplayer.Packets
{
    /// <summary>An item hit a gold or a lucky slime in the sender's game.</summary>
    [Packet(PacketType.ActorHit)]
    public class PacketActorHit : Packet
    {
        public int ID;
        public int Item; // 0: nothing hit it, the player came near
        public byte Player; // set by the host

        public PacketActorHit() { }
        public PacketActorHit(NetIncomingMessage im) { Deserialize(im); }
    }
}
