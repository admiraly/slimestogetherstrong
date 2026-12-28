using SRMultiplayer.Packets;

namespace SRMultiplayer.Ai
{
    /// <summary>What a player can ask of the AI player. Sent as numbers: new ones go to the end.</summary>
    public enum Order : byte
    {
        Wait, // also stops whatever it is doing
        Call, SendAway,
        Follow, Come, GoHome,
        Feed, // Where: the plots' IDs, separated by commas, or nothing for all corrals
        Plorts, RunRanch, ClearUp, // Where: Errands.SellPlorts to sell the plorts
        Harvest, Chickens,
        Bring, // Item and Count: what and how many
        FeedGordo, // Where: its ID
        Collect // Count: the ZoneDirector.Zone to do it in, Where: as for the plorts on the ranch
    }

    public enum AiState : byte { Away, Coming, Here, Failed }

    /// <summary>What everyone in the world knows about the AI player.</summary>
    public static class AiStatus
    {
        public const int LongestDoing = 200, LongestTag = 60, LongestWhere = 2000;

        public static AiState State { get; private set; }
        public static byte Player { get; private set; }
        public static Order Order { get; private set; }

        /// <summary>What it's doing, or what went wrong.</summary>
        public static string Doing { get; private set; } = "";

        internal static void Set(PacketAiState packet)
        {
            Receive(packet);
            if (Globals.IsServer) packet.Send();
        }

        internal static void Receive(PacketAiState packet)
        {
            State = (AiState)packet.State;
            Player = packet.Player;
            Order = (Order)packet.Order;
            Doing = packet.Doing;
        }

        internal static void Clear()
        {
            Receive(new PacketAiState() { Doing = "" });
            AiScreen.Forget();
        }

        internal static PacketAiState ForJoining() => new PacketAiState() { Player = Player, State = (byte)State, Order = (byte)Order, Doing = Doing };

        internal static bool IsAi(Networking.NetworkPlayer player) => State == AiState.Here && Player == player.ID;

        /// <summary>What to write over a player's head: for the AI player also what it is doing.</summary>
        internal static string NameTag(Networking.NetworkPlayer player) =>
            IsAi(player) && Doing.Length > 0 ? $"{player.Username}\n{(Doing.Length > LongestTag ? ChatUI.Shorten(Doing, LongestTag) + "…" : Doing)}" : player.Username;

        /// <summary>Asks the AI player for something, from a player in this game.</summary>
        public static void Ask(Order order, string where = "", Identifiable.Id item = Identifiable.Id.NONE, int count = 0)
        {
            var packet = new PacketAiOrder() { Order = (byte)order, Where = where, Item = (ushort)item, Count = count };
            if (Globals.IsClient) packet.Send();
            else AiHost.OnOrder(packet, Globals.LocalID);
        }
    }
}
