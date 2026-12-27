using HarmonyLib;
using SRMultiplayer.Networking;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace SRMultiplayer.Patches
{
    /// <summary>
    /// What becomes of an actor as time passes happens once, in the game that simulates it: a chick grows up, a puddle slime dries out,
    /// an angry tangle slime lets go of a pollen cloud. The other games hear of the result.
    /// </summary>
    [HarmonyPatch]
    class AsTimePasses
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(TransformAfterTime), "Update");
            yield return AccessTools.Method(typeof(DestroyOnTouching), "FixedUpdate");
            yield return AccessTools.Method(typeof(PollenCloudController), "Update");
        }

        static bool Prefix(MonoBehaviour __instance)
        {
            if (SlimeEatAuthority.MaySimulate(__instance)) return true;

            switch (__instance)
            {
                case TransformAfterTime chick: // the time a feeder saves it counts here too, for when this game has to go on with it
                    var now = chick.timeDir.WorldTime();
                    if (chick.feeders.Count > 0) chick.model.transformTime -= now - chick.lastWorldTime;
                    chick.lastWorldTime = now;
                    return false;
                case PollenCloudController pollen: // the cloud on the slime grows here too, until it lets go of it
                    var cloud = pollen.cloud.gameObject;
                    float size = cloud.activeSelf ? cloud.transform.localScale.x / pollen.maxCloudScale : 0f;
                    if (size + pollen.timeDir.DeltaWorldTime() * pollen.pctGrowthPerGameSec < PollenCloudController.RELEASE_CUTOFF) return true;
                    cloud.transform.localScale = Vector3.zero;
                    cloud.SetActive(false);
                    return false;
                default:
                    return false;
            }
        }
    }

    [HarmonyPatch(typeof(DestroyOnTouching))]
    [HarmonyPatch("UpdateDestroyTime")]
    class DestroyOnTouching_UpdateDestroyTime
    {
        static bool Prefix(DestroyOnTouching __instance)
        {
            if (!Globals.IsMultiplayer || Globals.HandlePacket) return true;

            var entity = __instance.GetComponent<NetworkActor>();
            return (entity != null && entity.IsLocal);
        }
    }

    /// <summary>
    /// A wild slime that nobody was near for a while may be gone when a player comes back. One that another player looks after wasn't alone,
    /// and a guest decides once the slime is theirs, in <see cref="NetworkActor.SetOwnership"/>.
    /// </summary>
    [HarmonyPatch(typeof(MaybeCullOnReenable))]
    [HarmonyPatch("DoCullCheck")]
    class MaybeCullOnReenable_DoCullCheck
    {
        static bool Prefix(MaybeCullOnReenable __instance)
        {
            if (SlimeEffects.SimulatedHere(__instance)) return true;

            if (NetworkActor.Of(__instance).Owner != 0 && __instance.model != null) __instance.model.disabledAtTime = null;
            return false;
        }
    }
}
