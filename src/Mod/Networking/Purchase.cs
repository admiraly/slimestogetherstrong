using UnityEngine;

namespace SRMultiplayer.Networking
{
    /// <summary>
    /// Two players can buy the same upgrade, blueprint, door or plot at the same moment. So a guest sends along what it paid, and
    /// the host gives that back when another player was first.
    /// </summary>
    internal static class Purchase
    {
        private const int MaxPrice = 1000000; // far more than anything costs

        private static int s_Paid, s_Frame;

        public static void OnPaid(int amount)
        {
            s_Paid = amount;
            s_Frame = Time.frameCount;
        }

        /// <summary>What was paid for the thing about to be announced: the game takes the money and hands the thing over in the same frame. 0 when it was free.</summary>
        public static int TakePaid()
        {
            int paid = s_Frame == Time.frameCount ? s_Paid : 0;
            s_Paid = 0;
            return paid;
        }

        /// <summary>Host only.</summary>
        public static void GiveBack(int paid)
        {
            if (paid == 0) return;
            Require.Between(paid, 0, MaxPrice);
            AchievementCounts.WithoutCounting(() => Globals.Announce(() => SRSingleton<SceneContext>.Instance.PlayerState.AddCurrency(paid)));
        }
    }
}
