using Lidgren.Network;
using System.Collections.Generic;

namespace SRMultiplayer.Packets
{
    /// <summary>To the guests: what is a slime in disguise in this part of the Slimulation.</summary>
    [Packet(PacketType.SlimulationCell)]
    public class PacketSlimulationCell : Packet
    {
        public string ID;
        public List<string> Disguises { get; set; }

        public PacketSlimulationCell() { }
        public PacketSlimulationCell(NetIncomingMessage im) { Deserialize(im); }

        public override void Serialize(NetOutgoingMessage om)
        {
            base.Serialize(om);
            om.Write(Disguises.Count);
            foreach (var disguise in Disguises) om.Write(disguise);
        }

        public override void Deserialize(NetIncomingMessage im)
        {
            base.Deserialize(im);
            Disguises = new List<string>();
            for (int i = im.ReadCount(); i > 0; i--) Disguises.Add(im.ReadString());
        }
    }
}
