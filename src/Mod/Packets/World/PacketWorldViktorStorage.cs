using Lidgren.Network;

namespace SRMultiplayer.Packets
{
    /// <summary>What one of the storages in Viktor's lab holds. The host sends it after each change, also after one it refused.</summary>
    [Packet(PacketType.WorldViktorStorage)]
    public class PacketWorldViktorStorage : Packet
    {
        public string ID;
        public ushort Ident;
        public int Count;

        public static PacketWorldViktorStorage Describe(string id)
        {
            var storage = SRSingleton<SceneContext>.Instance.GameModel.Glitch.storage[id];
            return new PacketWorldViktorStorage() { ID = id, Ident = (ushort)storage.id, Count = storage.count };
        }

        public PacketWorldViktorStorage() { }
        public PacketWorldViktorStorage(NetIncomingMessage im) { Deserialize(im); }
    }
}
