using HarmonyLib;
using SRMultiplayer.Packets;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace SRMultiplayer.Patches
{
    [HarmonyPatch(typeof(AchievementsDirector))]
    [HarmonyPatch("Update")]
    class AchievementsDirector_Update
    {
        static bool Prefix()
        {
            if (!Globals.DisableAchievements) return true;

            return false;
        }
    }

    [HarmonyPatch(typeof(AchievementsDirector))]
    [HarmonyPatch("LateUpdate")]
    class AchievementsDirector_LateUpdate
    {
        static bool Prefix()
        {
            if (!Globals.DisableAchievements) return true;

            return false;
        }
    }

    /// <summary>Whoever fabricates a gadget, the host does it. Everyone's game goes by its count.</summary>
    [HarmonyPatch(typeof(AchievementsDirector))]
    [HarmonyPatch("AddToStat", new[] { typeof(AchievementsDirector.GameIntStat), typeof(int) })]
    class AchievementsDirector_AddToStat
    {
        static void Postfix(AchievementsDirector __instance, AchievementsDirector.GameIntStat stat)
        {
            if (!Globals.IsServer || stat != AchievementsDirector.GameIntStat.FABRICATED_GADGETS) return;

            new PacketGadgetsFabricated() { Count = __instance.GetGameIntStat(stat) }.Send();
        }
    }
}
