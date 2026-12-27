using Lidgren.Network;
using System.Collections.Generic;

namespace SRMultiplayer.Packets
{
    /// <summary>To the guests: the Slimulation as the host made it up. What is in disguise follows for each part of it.</summary>
    [Packet(PacketType.Slimulation)]
    public class PacketSlimulation : Packet
    {
        public Dictionary<string, double> Exits { get; set; } // the ones that open, and when
        public Dictionary<string, double> Nodes { get; set; } // when each starts to make Tarr
        public List<string> UsedStations { get; set; }

        public PacketSlimulation() { }
        public PacketSlimulation(NetIncomingMessage im) { Deserialize(im); }

        public override void Serialize(NetOutgoingMessage om)
        {
            base.Serialize(om);
            foreach (var times in new[] { Exits, Nodes })
            {
                om.Write(times.Count);
                foreach (var entry in times)
                {
                    om.Write(entry.Key);
                    om.Write(entry.Value);
                }
            }
            om.Write(UsedStations.Count);
            foreach (var station in UsedStations) om.Write(station);
        }

        public override void Deserialize(NetIncomingMessage im)
        {
            base.Deserialize(im);
            Exits = ReadTimes(im);
            Nodes = ReadTimes(im);
            UsedStations = new List<string>();
            for (int i = im.ReadCount(); i > 0; i--) UsedStations.Add(im.ReadString());
        }

        private static Dictionary<string, double> ReadTimes(NetIncomingMessage im)
        {
            var times = new Dictionary<string, double>();
            for (int i = im.ReadCount(); i > 0; i--) times.Add(im.ReadString(), im.ReadDouble());
            return times;
        }
    }
}
