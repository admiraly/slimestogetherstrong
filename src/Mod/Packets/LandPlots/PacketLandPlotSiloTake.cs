using Lidgren.Network;
using UnityEngine;

namespace SRMultiplayer.Packets
{
    /// <summary>A guest asks for an item from a storage slot. The host takes it out and sends this back, then the guest gets the item.</summary>
    [Packet(PacketType.LandPlotSiloTake)]
    public class PacketLandPlotSiloTake : Packet
    {
        public string ID;
        public int Slot;
        public ushort Ident;
        public byte RegionSet;
        public Vector3 Position;
        public Quaternion Rotation;

        public PacketLandPlotSiloTake() { }
        public PacketLandPlotSiloTake(NetIncomingMessage im) { Deserialize(im); }
    }
}
