using SRMultiplayer.Packets;

namespace SRMultiplayer.Networking
{
    /// <summary>
    /// What passes between the host and a guest who doesn't have the host's world yet. The guest loads an empty one first:
    /// what happens in there must never reach the host's save, and what the host does meanwhile is in the world it sends.
    /// </summary>
    public static class JoinGate
    {
        /// <summary>Packets about who is here, which don't need a world.</summary>
        public static bool IsAboutPlayers(PacketType type) =>
            type == PacketType.PlayerJoined || type == PacketType.PlayerLeft || type == PacketType.PlayerLoaded || type == PacketType.PlayerChat;

        /// <summary>
        /// What a guest without the host's world may send. The regions it stands in tell the host which actors to send. One who left inside
        /// the Slimulation is put back there just before everything has arrived.
        /// </summary>
        public static bool GuestMaySend(PacketType type) => IsAboutPlayers(type) || type == PacketType.RegionChange || type == PacketType.SlimulationEnter;
    }
}
