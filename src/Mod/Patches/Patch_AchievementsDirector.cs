using System;
using HarmonyLib;
using SRMultiplayer.Ai;
using SRMultiplayer.Networking;
using SRMultiplayer.Packets;

namespace SRMultiplayer.Patches
{
    [HarmonyPatch(typeof(AchievementsDirector), "AddToStat", typeof(AchievementsDirector.IntStat), typeof(int))]
    class AchievementsDirector_AddToIntStat
    {
        static bool Prefix() => AchievementCounts.Counts;

        static void Postfix(AchievementsDirector.IntStat stat, int amount) => AchievementCounts.OnAdded(stat, amount);
    }

    [HarmonyPatch(typeof(AchievementsDirector), "MaybeUpdateMaxStat")]
    class AchievementsDirector_MaybeUpdateMaxStat
    {
        static bool Prefix(AchievementsDirector.IntStat stat) => AchievementCounts.CountsRecord(stat);

        static void Postfix(AchievementsDirector.IntStat stat, int val) => AchievementCounts.OnRecord(stat, val);
    }

    [HarmonyPatch(typeof(AchievementsDirector), "AddToStat", typeof(AchievementsDirector.EnumStat), typeof(Enum))]
    class AchievementsDirector_AddToEnumStat
    {
        static bool Prefix() => AchievementCounts.Counts;

        static void Postfix(AchievementsDirector.EnumStat stat, Enum val) => AchievementCounts.OnNew(stat, val);
    }

    /// <summary>Here the game gives the achievements that were reached in this frame. The AI player gets none.</summary>
    [HarmonyPatch(typeof(AchievementsDirector), "LateUpdate")]
    class AchievementsDirector_LateUpdate
    {
        static bool Prefix(AchievementsDirector __instance)
        {
            if (AiGame.Active || !AchievementCounts.Counts) return false;

            AchievementCounts.LeaveOutOld(__instance.postUpdateAchievementChecks);
            return true;
        }

        static void Postfix() => AchievementCounts.Send();
    }

    /// <summary>
    /// The next achievement in line is shown when the one before goes away, also when that is because the player leaves the world. The game
    /// then failed to show it and, because of that, to load the player's profile in the main menu. Its other popups have a check like this.
    /// </summary>
    [HarmonyPatch(typeof(AchievementsDirector), "MaybePopupNext")]
    class AchievementsDirector_MaybePopupNext
    {
        static bool Prefix(AchievementsDirector __instance) => __instance != null && __instance.gameObject.scene.isLoaded;
    }

    /// <summary>Whoever fabricates a gadget, the host does it. Everyone's game goes by its count.</summary>
    [HarmonyPatch(typeof(AchievementsDirector), "AddToStat", typeof(AchievementsDirector.GameIntStat), typeof(int))]
    class AchievementsDirector_AddToStat
    {
        static void Postfix(AchievementsDirector __instance, AchievementsDirector.GameIntStat stat)
        {
            if (!Globals.IsServer || stat != AchievementsDirector.GameIntStat.FABRICATED_GADGETS) return;

            new PacketGadgetsFabricated() { Count = __instance.GetGameIntStat(stat) }.Send();
        }
    }
}
