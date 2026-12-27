using Lidgren.Network;

namespace SRMultiplayer.Packets
{
    /// <summary>A player took what this spray station in the Slimulation had.</summary>
    [Packet(PacketType.SlimulationStation)]
    public class PacketSlimulationStation : Packet
    {
        public string ID;

        public PacketSlimulationStation() { }
        public PacketSlimulationStation(NetIncomingMessage im) { Deserialize(im); }
    }
}
