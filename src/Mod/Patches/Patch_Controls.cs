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

    [HarmonyPatch(typeof(SavedProfile))]
    [HarmonyPatch("PushBindings")]
    class SavedProfile_PushBindings
    {
        static void Postfix(BindingsV05 bindingsData) => Controls.OnKeysLoaded((bindingsData?.bindings ?? Enumerable.Empty<BindingV01>()).Select(b => b.action).ToList());
    }
}
