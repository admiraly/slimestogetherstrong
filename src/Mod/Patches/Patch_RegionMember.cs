using HarmonyLib;
using MonomiPark.SlimeRancher.Regions;

namespace SRMultiplayer.Patches
{
    /// <summary>
    /// An actor that sleeps here moves with the player who carries it, and wakes once it is where this player is. Waking makes the game look up
    /// its cells again in the middle of doing so, which forgets what had changed: the old cell went on listing the actor, even after it was
    /// gone, and slimes and drones in the new one didn't find it. The second look has nothing to add.
    /// </summary>
    [HarmonyPatch(typeof(RegionMember))]
    [HarmonyPatch("UpdateRegionMembership")]
    class RegionMember_UpdateRegionMembership
    {
        private static RegionMember s_Updating;

        static bool Prefix(RegionMember __instance, out RegionMember __state)
        {
            __state = s_Updating;
            if (ReferenceEquals(s_Updating, __instance)) return false;

            s_Updating = __instance;
            return true;
        }

        static void Finalizer(RegionMember __state) => s_Updating = __state;
    }
}
