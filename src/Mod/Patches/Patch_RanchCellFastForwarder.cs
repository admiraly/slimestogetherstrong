using HarmonyLib;
using SRMultiplayer.Networking;

namespace SRMultiplayer.Patches
{
    /// <summary>
    /// The drones work while someone sleeps, and only those of the game that owns the ranch. That the night is over counts for every game,
    /// whoever came or left meanwhile: until then this one holds back what it shows of the money.
    /// </summary>
    [HarmonyPatch(typeof(RanchCellFastForwarder))]
    [HarmonyPatch("OnFastForwardChanged")]
    class RanchCellFastForwarder_OnFastForwardChanged
    {
        static bool Prefix(RanchCellFastForwarder __instance, bool isFastForwarding)
        {
            return !Globals.IsMultiplayer || !isFastForwarding || __instance.GetComponent<NetworkRegion>().IsLocal;
        }
    }

    /// <summary>With several players a ranch sleeps once none of them is there, and <see cref="NetworkRegion"/> notes the time and catches up on it.</summary>
    [HarmonyPatch(typeof(RanchCellFastForwarder))]
    [HarmonyPatch("OnHibernationStateChanged")]
    class RanchCellFastForwarder_OnHibernationStateChanged
    {
        static bool Prefix() => !Globals.IsMultiplayer;
    }
}
