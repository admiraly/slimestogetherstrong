using HarmonyLib;
using SRMultiplayer.Packets;

namespace SRMultiplayer.Patches
{
    /// <summary>
    /// A player sleeps or died, so time skips ahead for everyone. Both can do that at once: the longest skip counts, and one that is
    /// already over would turn the clocks back.
    /// </summary>
    [HarmonyPatch(typeof(TimeDirector))]
    [HarmonyPatch("FastForwardTo")]
    class TimeDirector_FastForwardTo
    {
        static bool Prefix(TimeDirector __instance, double fastForwardUntil)
        {
            if (!Globals.IsMultiplayer) return true;
            if (__instance.HasReached(fastForwardUntil) || __instance.worldModel.fastForwardUntil >= fastForwardUntil) return false;

            if (!Globals.HandlePacket) new PacketWorldFastForward() { FastForwardTill = fastForwardUntil }.Send();
            return true;
        }
    }

    /// <summary>
    /// Dying skips ahead only after some seconds. When another player's skip wakes the player before that, their own must not start any more:
    /// its sound would play for good.
    /// </summary>
    [HarmonyPatch(typeof(LockOnDeath))]
    [HarmonyPatch("Update")]
    class LockOnDeath_Update
    {
        static void Prefix(LockOnDeath __instance, out bool __state) => __state = __instance.locked;

        static void Postfix(LockOnDeath __instance, bool __state)
        {
            if (Globals.IsMultiplayer && __state && !__instance.locked) __instance.StopAllCoroutines(); // its only one is the delayed skip
        }
    }
}
