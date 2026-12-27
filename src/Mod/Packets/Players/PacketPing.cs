using Lidgren.Network;
using UnityEngine;

namespace SRMultiplayer.Packets
{
    /// <summary>A player marks what they look at.</summary>
    [Packet(PacketType.Ping)]
    public class PacketPing : Packet
    {
        public byte Player; // set by the host
        public int Actor; // 0 if it isn't one
        public Vector3 Position;
        public byte RegionSet;
        public string Name;

        public PacketPing() { }
        public PacketPing(NetIncomingMessage im) { Deserialize(im); }
    }
}
