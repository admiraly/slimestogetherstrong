using System.Collections.Generic;
using Lidgren.Network;

namespace SRMultiplayer.Packets
{
    /// <summary>What just happened in the shared world that counts for achievements.</summary>
    [Packet(PacketType.AchievementCounts)]
    public class PacketAchievementCounts : Packet
    {
        /// <summary>By AchievementsDirector.IntStat: how often it happened, or how much came in.</summary>
        public Dictionary<ushort, int> Sums { get; } = new Dictionary<ushort, int>();
        /// <summary>By AchievementsDirector.IntStat: how many there are at once.</summary>
        public Dictionary<ushort, int> Records { get; } = new Dictionary<ushort, int>();
        /// <summary>What pink slimes ate on the ranch.</summary>
        public List<ushort> PinkSlimeFoods { get; } = new List<ushort>();

        public PacketAchievementCounts() { }
        public PacketAchievementCounts(NetIncomingMessage im) { Deserialize(im); }

        public override void Serialize(NetOutgoingMessage om)
        {
            base.Serialize(om);

            Write(om, Sums);
            Write(om, Records);
            om.Write(PinkSlimeFoods.Count);
            foreach (ushort food in PinkSlimeFoods) om.Write(food);
        }

        public override void Deserialize(NetIncomingMessage im)
        {
            base.Deserialize(im);

            Read(im, Sums);
            Read(im, Records);
            int count = im.ReadCount(16);
            for (int i = 0; i < count; i++) PinkSlimeFoods.Add(im.ReadUInt16());
        }

        private static void Write(NetOutgoingMessage om, Dictionary<ushort, int> counts)
        {
            om.Write(counts.Count);
            foreach (var count in counts)
            {
                om.Write(count.Key);
                om.Write(count.Value);
            }
        }

        private static void Read(NetIncomingMessage im, Dictionary<ushort, int> counts)
        {
            int count = im.ReadCount(48);
            for (int i = 0; i < count; i++) counts.Add(im.ReadUInt16(), im.ReadInt32());
        }
    }
}
