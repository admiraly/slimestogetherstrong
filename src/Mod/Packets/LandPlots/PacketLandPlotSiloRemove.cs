using Lidgren.Network;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SRMultiplayer.Packets
{
    /// <summary>A decoration was taken out of the decorizer. Only the host sends it.</summary>
    [Packet(PacketType.LandPlotSiloRemove)]
    public class PacketLandPlotSiloRemove : Packet
    {
        public ushort Ident;

        public PacketLandPlotSiloRemove() { }
        public PacketLandPlotSiloRemove(NetIncomingMessage im) { Deserialize(im); }
    }
}
