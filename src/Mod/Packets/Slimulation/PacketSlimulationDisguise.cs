using Lidgren.Network;

namespace SRMultiplayer.Packets
{
    /// <summary>This disguise in the Slimulation is over.</summary>
    [Packet(PacketType.SlimulationDisguise)]
    public class PacketSlimulationDisguise : Packet
    {
        public string ID;
        public bool Sprayed; // not just gone by itself

        public PacketSlimulationDisguise() { }
        public PacketSlimulationDisguise(NetIncomingMessage im) { Deserialize(im); }
    }
}
