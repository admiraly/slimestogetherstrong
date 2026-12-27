using HarmonyLib;
using SRMultiplayer.Networking;
using System.Linq;
using UnityEngine;

namespace SRMultiplayer.Patches
{
    /// <summary>An area with too many slimes or animals loses some. With two players in it, only the game that owns the area takes them away.</summary>
    [HarmonyPatch(typeof(CellDirector))]
    [HarmonyPatch("Despawn")]
    class CellDirector_Despawn
    {
        static bool Prefix(CellDirector __instance) => !Globals.IsMultiplayer || __instance.region.GetComponent<NetworkRegion>().IsLocal;
    }

    /// <summary>The game takes those far from its own player, so that nobody sees them vanish. This makes it far from every player.</summary>
    [HarmonyPatch(typeof(CellDirector))]
    [HarmonyPatch("GetDespawnWeight")]
    class CellDirector_GetDespawnWeight
    {
        static void Postfix(CellDirector __instance, GameObject actor, ref float __result)
        {
            if (!Globals.IsMultiplayer) return;

            var at = actor.transform.position;
            float own = (__instance.player.transform.position - at).sqrMagnitude;
            foreach (var other in Globals.Players.Values.Where(p => p != null && !p.IsLocal && p.HasLoaded))
            {
                float theirs = (other.transform.position - at).sqrMagnitude;
                if (theirs < own)
                {
                    __result *= theirs / own;
                    own = theirs;
                }
            }
        }
    }
}
