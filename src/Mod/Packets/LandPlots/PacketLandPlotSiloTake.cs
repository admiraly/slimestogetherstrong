using Lidgren.Network;
using UnityEngine;

namespace SRMultiplayer.Packets
{
    /// <summary>A guest asks for an item from a storage slot, the decorizer or a storage in Viktor's lab. The host takes it out, gives it to the guest and sends this back, then the guest's vacpack pulls it in.</summary>
    [Packet(PacketType.LandPlotSiloTake)]
    public class PacketLandPlotSiloTake : Packet
    {
        public string ID;
        public byte CatcherType;
        public int Slot;
        public ushort Ident;
        public byte RegionSet;
        public Vector3 Position;
        public Quaternion Rotation;
        public int Actor; // in the answer: the item

        public PacketLandPlotSiloTake() { }
        public PacketLandPlotSiloTake(NetIncomingMessage im) { Deserialize(im); }
    }
}
