using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using MonomiPark.SlimeRancher;
using MonomiPark.SlimeRancher.DataModel;
using MonomiPark.SlimeRancher.Persist;
using SRMultiplayer.Features;

namespace SRMultiplayer.Patches
{
    [HarmonyPatch(typeof(PlayerModel))]
    [HarmonyPatch("ApplyUpgrade")]
    class PlayerModel_ApplyUpgrade
    {
        static void Postfix(PlayerModel __instance, PlayerState.Upgrade upgrade)
        {
            if (upgrade == PlayerState.Upgrade.LIQUID_SLOT) __instance.ammoDict[PlayerState.AmmoMode.DEFAULT].IncreaseUsableSlots(SlotOrder.Count);
        }
    }

    [HarmonyPatch(typeof(SavedGame))]
    [HarmonyPatch("AmmoDataToSlots", typeof(Dictionary<PlayerState.AmmoMode, List<AmmoDataV02>>))]
    class SavedGame_AmmoDataToSlots
    {
        static void Postfix(Dictionary<PlayerState.AmmoMode, Ammo.Slot[]> __result)
        {
            if (__result != null && __result.TryGetValue(PlayerState.AmmoMode.DEFAULT, out var saved)) __result[PlayerState.AmmoMode.DEFAULT] = SlotOrder.FromSave(saved);
        }
    }

    [HarmonyPatch(typeof(SavedGame))]
    [HarmonyPatch("AmmoDataFromSlots", typeof(Dictionary<PlayerState.AmmoMode, Ammo.Slot[]>))]
    class SavedGame_AmmoDataFromSlots
    {
        static void Postfix(Dictionary<PlayerState.AmmoMode, List<AmmoDataV02>> __result)
        {
            if (__result != null && __result.TryGetValue(PlayerState.AmmoMode.DEFAULT, out var slots)) __result[PlayerState.AmmoMode.DEFAULT] = SlotOrder.ToSave(slots);
        }
    }

    [HarmonyPatch(typeof(AmmoSlotUI))]
    [HarmonyPatch("Awake")]
    class AmmoSlotUI_Awake
    {
        static void Prefix(AmmoSlotUI __instance) => ExtraSlots.AddTo(__instance);
    }

    [HarmonyPatch(typeof(WeaponVacuum))]
    [HarmonyPatch("UpdateSlotForInputs")]
    class WeaponVacuum_UpdateSlotForInputs
    {
        static void Postfix(WeaponVacuum __instance) => ExtraSlots.SelectByKey(__instance);
    }

    /// <summary>The Slimulation only lets players in whose vacpack is empty, but looks at the first four slots.</summary>
    [HarmonyPatch(typeof(GlitchTerminalActivator))]
    [HarmonyPatch("GetLinkState")]
    class GlitchTerminalActivator_GetLinkState
    {
        static void Postfix(ref GlitchTerminalActivator.LinkState __result)
        {
            if (__result != GlitchTerminalActivator.LinkState.ACTIVE && __result != GlitchTerminalActivator.LinkState.PRE_ACTIVE) return;

            var ammo = SRSingleton<SceneContext>.Instance.PlayerState.Ammo;
            if (Enumerable.Range(SlotOrder.Normal, SlotOrder.Extra).Any(slot => ammo.GetSlotCount(slot) > 0)) __result = GlitchTerminalActivator.LinkState.INACTIVE_AMMO;
        }
    }
}
