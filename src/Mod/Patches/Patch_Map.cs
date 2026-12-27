using HarmonyLib;
using SRMultiplayer.Features;

namespace SRMultiplayer.Patches
{
    [HarmonyPatch(typeof(Map))]
    [HarmonyPatch("Start")]
    class Map_Start
    {
        static void Postfix(Map __instance)
        {
            __instance.gameObject.AddComponent<Teleport>();
            __instance.gameObject.AddComponent<Pings>();
            __instance.mapUI.gameObject.AddComponent<MapPinsView>();
            __instance.mapUI.gameObject.AddComponent<TeleportButtons>();
        }
    }
}
