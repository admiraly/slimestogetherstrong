using Lidgren.Network;
using System.Collections.Generic;

namespace SRMultiplayer.Packets
{
    /// <summary>The gordos that are only there on some days in the real world, as the host has them, and the instruments they gave.</summary>
    [Packet(PacketType.WorldHolidays)]
    public class PacketWorldHolidays : Packet
    {
        public List<string> PartyGordos { get; set; }
        public List<string> EchoNoteGordos { get; set; }
        public List<string> BurstEchoNoteGordos { get; set; }
        public List<string> Instruments { get; set; }
        public short Instrument; // the chosen one; -1 is none

        public PacketWorldHolidays() { }
        public PacketWorldHolidays(NetIncomingMessage im) { Deserialize(im); }

        public override void Serialize(NetOutgoingMessage om)
        {
            base.Serialize(om);
            foreach (var list in new[] { PartyGordos, EchoNoteGordos, BurstEchoNoteGordos, Instruments })
            {
                om.Write(list.Count);
                foreach (var entry in list) om.Write(entry);
            }
        }

        public override void Deserialize(NetIncomingMessage im)
        {
            base.Deserialize(im);
            PartyGordos = Read(im);
            EchoNoteGordos = Read(im);
            BurstEchoNoteGordos = Read(im);
            Instruments = Read(im);
        }

        private static List<string> Read(NetIncomingMessage im)
        {
            var list = new List<string>();
            for (int i = im.ReadCount(); i > 0; i--) list.Add(im.ReadString());
            return list;
        }
    }
}
