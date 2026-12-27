using Lidgren.Network;

namespace SRMultiplayer.Packets
{
    /// <summary>To the host: this guest came into the Slimulation.</summary>
    [Packet(PacketType.SlimulationEnter)]
    public class PacketSlimulationEnter : Packet
    {
        public string Entrance; // the exit they arrived at; empty if they joined there

        public PacketSlimulationEnter() { }
        public PacketSlimulationEnter(NetIncomingMessage im) { Deserialize(im); }
    }
}
