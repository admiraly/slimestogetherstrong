using Lidgren.Network;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SRMultiplayer.Packets
{
    /// <summary>Something went into the decorizer or a storage in Viktor's lab.</summary>
    [Packet(PacketType.LandPlotSiloInsert)]
    public class PacketLandPlotSiloInsert : Packet
    {
        public string ID;
        public ushort Ident;
        public byte CatcherType;

        public PacketLandPlotSiloInsert() { }
        public PacketLandPlotSiloInsert(NetIncomingMessage im) { Deserialize(im); }
    }
}
