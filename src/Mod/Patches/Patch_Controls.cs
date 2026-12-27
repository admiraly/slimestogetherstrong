using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using InControl;
using MonomiPark.SlimeRancher;
using MonomiPark.SlimeRancher.Persist;
using SRMultiplayer.Features;

namespace SRMultiplayer.Patches
{
    [HarmonyPatch(typeof(OptionsUI))]
    [HarmonyPatch("CreateKeyBindingLine")]
    class OptionsUI_CreateKeyBindingLine
    {
        static void Postfix(OptionsUI __instance, string label) => Controls.AddLines(label, __instance.uiBundle, (text, action) => __instance.CreateKeyBindingLine(text, action));
    }

    [HarmonyPatch(typeof(GamepadPanel))]
    [HarmonyPatch("CreateGamepadBindingLine")]
    class GamepadPanel_CreateGamepadBindingLine
    {
        static void Postfix(GamepadPanel __instance, string label) => Controls.AddLines(label, __instance.uiBundle, (text, action) => __instance.CreateGamepadBindingLine(text, action));
    }

    /// <summary>Also reads the keys of the mod's own set of actions, which the game doesn't know of.</summary>
    [HarmonyPatch(typeof(SavedProfile))]
    [HarmonyPatch("PushBindings")]
    class SavedProfile_PushBindings
    {
        static void Prefix(ref BindingsV05 bindingsData, out List<BindingV01> __state)
        {
            __state = bindingsData?.bindings ?? new List<BindingV01>();
            bindingsData = new BindingsV05() { bindings = __state.Where(b => !IsOnMap(b)).ToList() };
        }

        static void Postfix(List<BindingV01> __state)
        {
            foreach (var binding in __state.Where(IsOnMap)) SRInput.AddOrReplaceBinding(Controls.Find(binding.action), binding);
            Controls.OnKeysLoaded(__state.Select(b => b.action).ToList());
        }

        private static bool IsOnMap(BindingV01 binding) => Controls.OnMap.Any(a => a.Name == binding.action);
    }

    [HarmonyPatch(typeof(SavedProfile))]
    [HarmonyPatch("PullBindings")]
    class SavedProfile_PullBindings
    {
        static void Prefix(ref IEnumerable<PlayerAction> actions)
        {
            if (actions.Contains(SRInput.Actions.vac)) actions = actions.Concat(Controls.OnMap); // with those for playing, not again with those for menus. SRML has filtered them, so it's another list
        }
    }

    [HarmonyPatch(typeof(InputDirector))]
    [HarmonyPatch("ResetKeyMouseDefaults")]
    class InputDirector_ResetKeyMouseDefaults
    {
        static void Postfix() => Controls.ResetOnMap(BindingSourceType.MouseBindingSource, BindingSourceType.KeyBindingSource);
    }

    [HarmonyPatch(typeof(InputDirector))]
    [HarmonyPatch("ResetGamepadDefaults")]
    class InputDirector_ResetGamepadDefaults
    {
        static void Postfix() => Controls.ResetOnMap(BindingSourceType.DeviceBindingSource);
    }
}
