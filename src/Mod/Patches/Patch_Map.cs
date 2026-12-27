using HarmonyLib;
using SRMultiplayer.Features;

namespace SRMultiplayer.Patches
{
    [HarmonyPatch(typeof(Map))]
    [HarmonyPatch("Start")]
    class Map_Start
    {
        static void Postfix(Map __instance) => __instance.mapUI.gameObject.AddComponent<MapPinsView>();
    }
}
