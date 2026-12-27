using Lidgren.Network;

namespace SRMultiplayer.Packets
{
    /// <summary>A slime of the sender has bitten another player.</summary>
    [Packet(PacketType.PlayerBitten)]
    public class PacketPlayerBitten : Packet
    {
        public byte Player;
        public int Slime;

        public PacketPlayerBitten() { }
        public PacketPlayerBitten(NetIncomingMessage im) { Deserialize(im); }
    }
}
