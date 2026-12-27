using Lidgren.Network;

namespace SRMultiplayer.Packets
{
    /// <summary>This slime is a glitch slime in disguise.</summary>
    [Packet(PacketType.ActorGlitch)]
    public class PacketActorGlitch : Packet
    {
        public int ID;

        public PacketActorGlitch() { }
        public PacketActorGlitch(NetIncomingMessage im) { Deserialize(im); }
    }
}
