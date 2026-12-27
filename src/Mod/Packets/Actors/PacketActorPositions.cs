using Lidgren.Network;
using System.Collections.Generic;
using UnityEngine;

namespace SRMultiplayer.Packets
{
    /// <summary>Where actors of one owner are at one moment.</summary>
    [Packet(PacketType.ActorPosition)]
    public class PacketActorPositions : Packet
    {
        public struct Pose
        {
            public int ID;
            public Vector3 Position;
            public Quaternion Rotation;
        }

        private const int PoseSize = 20;
        public const int MaxPoses = 58; // 1175 bytes, so the message is never split up: not over a VPN or IPv6 either, where only 1280 bytes are sure to get through whole

        public byte Owner; // the owner the sender believes the actors have; receivers drop poses from any other
        public double SendTime; // the owner's clock in seconds
        public List<Pose> Poses { get; set; } = new List<Pose>();
        public NetDeliveryMethod Delivery { get; private set; } // how it arrived, to pass it on the same way

        public PacketActorPositions() { }
        public PacketActorPositions(NetIncomingMessage im) { Deserialize(im); }

        public override void Serialize(NetOutgoingMessage om)
        {
            base.Serialize(om);

            om.Write(Poses.Count);
            foreach (var pose in Poses)
            {
                om.Write(pose.ID);
                om.Write(pose.Position);
                om.Write(pose.Rotation);
            }
        }

        public override void Deserialize(NetIncomingMessage im)
        {
            base.Deserialize(im);

            Delivery = im.DeliveryMethod;
            int count = im.ReadCount(PoseSize * 8);
            for (int i = 0; i < count; i++)
            {
                Poses.Add(new Pose() { ID = im.ReadInt32(), Position = im.ReadVector3(), Rotation = im.ReadQuaternion() });
            }
        }
    }
}
