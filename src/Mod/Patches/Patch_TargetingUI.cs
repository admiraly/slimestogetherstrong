using HarmonyLib;
using SRMultiplayer.Features;

namespace SRMultiplayer.Patches
{
    [HarmonyPatch(typeof(TargetingUI))]
    [HarmonyPatch("Update")]
    class TargetingUI_Update
    {
        static void Postfix(TargetingUI __instance) => SlimeInfo.Update(__instance);
    }
}
