using Lidgren.Network;
using MonomiPark.SlimeRancher.Regions;
using SRMultiplayer.Packets;
using System.Collections.Generic;
using UnityEngine;

namespace SRMultiplayer.Networking
{
    /// <summary>
    /// Sends where this player's actors are, all in the same frame ten times a second, so a hundred slimes take two messages instead of a hundred.
    /// Actors no other player can see are sent once a second: enough for them to be in the right place when someone comes closer.
    /// </summary>
    public class ActorPositionSender : MonoBehaviour
    {
        private const int FarInterval = 10; // in rounds
        private const float NearSize = 2; // times the volume the game keeps actors awake in, so there is time to speed up before a player gets there

        private static readonly PacketActorPositions s_Moving = new PacketActorPositions(), s_AtRest = new PacketActorPositions();
        private static readonly HashSet<Region> s_NearRegions = new HashSet<Region>();
        private static List<Region> s_Found = new List<Region>();
        private static int s_Round;
        private float m_Timer;

        /// <summary>Whether actors report in this frame.</summary>
        public static bool Due { get; private set; }

        /// <summary>Whether it is this actor's turn in this round.</summary>
        public static bool IsTurnOf(int id, RegionMember member)
        {
            return IsNear(member) || (s_Round + (uint)id) % FarInterval == 0;
        }

        /// <summary>Adds a pose to this round. The pose of an actor that came to rest is resent until it arrives.</summary>
        public static void Add(int id, Vector3 position, Quaternion rotation, bool atRest)
        {
            var packet = atRest ? s_AtRest : s_Moving;
            if (packet.Poses.Count == 0)
            {
                packet.SendTime = PlaybackBuffer.OwnerNow;
            }
            packet.Poses.Add(new PacketActorPositions.Pose() { ID = id, Position = position, Rotation = rotation });
            if (packet.Poses.Count == PacketActorPositions.MaxPoses)
            {
                Send(packet);
            }
        }

        /// <summary>Sends the poses of actors at rest at once instead of at the end of the frame.</summary>
        public static void SendAtRest()
        {
            Send(s_AtRest);
        }

        private void LateUpdate()
        {
            Send(s_Moving);
            SendAtRest();

            m_Timer -= Time.deltaTime;
            Due = m_Timer <= 0 && Globals.IsMultiplayer;
            if (Due)
            {
                m_Timer = Mathf.Max(m_Timer + PlaybackBuffer.SendInterval, 0f); // keeps step instead of resetting; a hitch doesn't queue up sends
                s_Round++;
                FindNearRegions();
            }
        }

        private static void Send(PacketActorPositions packet)
        {
            if (packet.Poses.Count == 0) return;
            packet.Owner = Globals.LocalID;
            packet.Send(packet == s_AtRest ? NetDeliveryMethod.ReliableOrdered : NetDeliveryMethod.Unreliable); // ordered, so it can't overtake the packets that create the actor or change its owner
            packet.Poses.Clear();
        }

        // An actor is awake on another player's game only if one of its regions is within the wake volume there.
        private static void FindNearRegions()
        {
            s_NearRegions.Clear();
            var context = SRSingleton<SceneContext>.Instance;
            if (context == null || context.Player == null) return;
            var size = context.Player.GetComponentInChildren<RegionLoader>().WakeSize * NearSize;
            foreach (var player in Globals.Players.Values)
            {
                if (player.IsLocal || !player.HasLoaded || !context.RegionRegistry.regionsTrees.ContainsKey(player.CurrentRegionSet)) continue;
                context.RegionRegistry.GetContaining(player.CurrentRegionSet, ref s_Found, new Bounds(player.transform.position, size));
                s_NearRegions.UnionWith(s_Found);
            }
        }

        private static bool IsNear(RegionMember member)
        {
            if (member == null || member.regions.Count == 0) return true; // outside every region the game never puts it to sleep
            foreach (var region in member.regions)
            {
                if (s_NearRegions.Contains(region)) return true;
            }
            return false;
        }
    }
}
