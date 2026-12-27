using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Lidgren.Network;
using UnityEngine;

namespace SRMultiplayer.Packets
{
    public abstract class Packet : IPacket
    {
        /// <summary>
        /// Parameterless constructor to be used through inheritance
        /// </summary>
        public Packet() { }

        /// <summary>
        /// Incoming message based construtor that deserielizes the item for the message
        /// </summary>
        public Packet(NetIncomingMessage im) { Deserialize(im); }


        /// <summary>
        /// Searilizes the given packet item 
        /// </summary>
        /// <param name="om">Outgoing Message that the packet should be added to</param>
        public virtual void Serialize(NetOutgoingMessage om)
        {
            var format = PacketFormat.Of(GetType());
            om.Write((ushort)format.Type);
            format.WriteFields(om, this);
        }

        /// <summary>
        /// Deserializes the given packet item 
        /// </summary>
        /// <param name="om">Incoming Message that the packet should be deserialized from</param>
        public virtual void Deserialize(NetIncomingMessage im)
        {
            PacketFormat.Of(GetType()).ReadFields(im, this);
        }

        public PacketType GetPacketType() => PacketFormat.Of(GetType()).Type;
    }
}
