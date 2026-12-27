using Lidgren.Network;
using System.Collections.Generic;

namespace SRMultiplayer.Packets
{
    /// <summary>The water of gardens and wild patches and when they next grow crops, from the player whose game runs them.</summary>
    [Packet(PacketType.SpawnResources)]
    public class PacketSpawnResources : Packet
    {
        public class SpawnResourceData
        {
            public string PlotID; // empty for a wild patch
            public int ResourceID;
            public float StoredWater;
            public double NextSpawnTime;
            public bool NextSpawnRipens;
        }

        public List<SpawnResourceData> SpawnResources { get; set; }

        public PacketSpawnResources() { }
        public PacketSpawnResources(NetIncomingMessage im) { Deserialize(im); }

        public override void Serialize(NetOutgoingMessage om)
        {
            base.Serialize(om);

            om.Write(SpawnResources.Count);
            foreach (var data in SpawnResources)
            {
                om.Write(data.PlotID);
                om.Write(data.ResourceID);
                om.Write(data.StoredWater);
                om.Write(data.NextSpawnTime);
                om.Write(data.NextSpawnRipens);
            }
        }

        public override void Deserialize(NetIncomingMessage im)
        {
            base.Deserialize(im);

            SpawnResources = new List<SpawnResourceData>();
            int count = im.ReadCount();
            for (int i = 0; i < count; i++)
            {
                SpawnResources.Add(new SpawnResourceData()
                {
                    PlotID = im.ReadString(),
                    ResourceID = im.ReadInt32(),
                    StoredWater = im.ReadFloat(),
                    NextSpawnTime = im.ReadDouble(),
                    NextSpawnRipens = im.ReadBoolean()
                });
            }
        }
    }
}
