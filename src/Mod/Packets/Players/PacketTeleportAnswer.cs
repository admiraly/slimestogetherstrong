using Lidgren.Network;
using UnityEngine;

namespace SRMultiplayer.Packets
{
    /// <summary>The answer to PacketTeleportAsk.</summary>
    [Packet(PacketType.TeleportAnswer)]
    public class PacketTeleportAnswer : Packet
    {
        public byte Visitor;
        public byte Friend; // set by the host
        public byte Place; // a Teleport.Place: whether nobody may arrive there
        public Vector3 Position;
        public float Rotation;
        public byte RegionSet;

        public PacketTeleportAnswer() { }
        public PacketTeleportAnswer(NetIncomingMessage im) { Deserialize(im); }
    }
}
