using Lidgren.Network;
using System.Collections.Generic;

namespace SRMultiplayer.Packets
{
    [Packet(PacketType.WorldDecorizerCleanup)]
    public class PacketWorldDecorizerCleanup : Packet
    {
        public string ID;
        public List<ushort> Idents { get; set; }

        public PacketWorldDecorizerCleanup() { }
        public PacketWorldDecorizerCleanup(NetIncomingMessage im) { Deserialize(im); }

        public override void Serialize(NetOutgoingMessage om)
        {
            base.Serialize(om);

            om.Write(Idents.Count);
            foreach (var ident in Idents)
            {
                om.Write(ident);
            }
        }

        public override void Deserialize(NetIncomingMessage im)
        {
            base.Deserialize(im);

            Idents = new List<ushort>();
            int count = im.ReadCount();
            for (int i = 0; i < count; i++)
            {
                Idents.Add(im.ReadUInt16());
            }
        }
    }
}
