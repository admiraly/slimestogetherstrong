using HarmonyLib;
using SRMultiplayer.Features;

namespace SRMultiplayer.Patches
{
    /// <summary>The game makes this joint for whatever the player's vacpack catches, and for nothing else.</summary>
    [HarmonyPatch(typeof(WeaponVacuum))]
    [HarmonyPatch("CreateJoint")]
    class WeaponVacuum_CreateJoint
    {
        static void Postfix(Vacuumable vacuumable) => RanchAlerts.OnCaught(vacuumable);
    }
}
