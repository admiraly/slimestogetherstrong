using HarmonyLib;

namespace SRMultiplayer.Patches
{
    /// <summary>
    /// No tutorials while playing together: the world isn't the guests' own, and time doesn't stand still to read them. In the host's save they stay
    /// as they are, so they come when playing alone.
    /// </summary>
    [HarmonyPatch(typeof(TutorialDirector))]
    [HarmonyPatch("ShouldPopupDisplay")]
    class TutorialDirector_ShouldPopupDisplay
    {
        static bool Prefix(ref bool __result)
        {
            if (!Globals.IsMultiplayer) return true;

            __result = false;
            return false;
        }
    }
}
