using HarmonyLib;
using System;
using UnityEngine;

namespace SRMultiplayer.Patches
{
    /// <summary>Adds a Multiplayer button after Load on the main menu.</summary>
    [HarmonyPatch(typeof(MainMenuUI), "Start")]
    class MainMenuUI_Start
    {
        [HarmonyPriority(Priority.Last)]
        static void Postfix(MainMenuUI __instance)
        {
            try
            {
                // Back at the menu, a save picked on the Host page but quit before hosting started must not host the next load.
                NativeMultiplayerMenu.HostWhenLoaded = false;
                // The New Game screen's name box is the game's text field: keep a copy for the Multiplayer screen's fields.
                var nameField = __instance.newGameUI.GetComponent<NewGameUI>()?.gameNameField?.gameObject
                    ?? __instance.newGameUI.transform.Find("Panel/InfoPanel/GameName")?.gameObject;
                NativeMultiplayerMenu.CacheFieldTemplate(nameField);
                var load = __instance.loadBtn;
                var button = NativeMultiplayerMenu.CloneButton(load, load.transform.parent, NativeMultiplayerMenu.Label, () =>
                {
                    var screen = NativeMultiplayerMenu.Open(__instance.optionsUI);
                    __instance.gameObject.SetActive(false);
                    screen.onDestroy += () => { if (__instance != null) __instance.gameObject.SetActive(true); };
                });
                button.transform.SetSiblingIndex(load.transform.GetSiblingIndex() + 1);
                NativeMultiplayerMenu.LinkColumn(load.transform.parent);
            }
            catch (Exception e) { SRMP.Log("Couldn't add the Multiplayer button to the main menu: " + e); }
        }
    }

    /// <summary>Continue can appear or disappear when the menu comes back, so link the buttons again.</summary>
    [HarmonyPatch(typeof(MainMenuUI), "MaybeShowContinue")]
    class MainMenuUI_MaybeShowContinue
    {
        static void Postfix(MainMenuUI __instance)
        {
            if (__instance.loadBtn != null) NativeMultiplayerMenu.LinkColumn(__instance.loadBtn.transform.parent);
        }
    }

    /// <summary>Adds a Multiplayer and an AI Player button after Options on the pause menu.</summary>
    [HarmonyPatch(typeof(PauseMenu), "Awake")]
    class PauseMenu_Awake
    {
        static void Postfix(PauseMenu __instance)
        {
            try
            {
                var options = __instance.optionsButton;
                Add(NativeMultiplayerMenu.Label, 1, () => NativeMultiplayerMenu.Open(__instance.optionsUI));
                Add(Ai.AiMenu.Label, 2, Ai.AiMenu.Open);
                void Add(string label, int place, Func<ColumnScreen> open) => NativeMultiplayerMenu
                    .CloneButton(options, options.transform.parent, label, () => __instance.WaitFor(open().gameObject))
                    .transform.SetSiblingIndex(options.transform.GetSiblingIndex() + place);
                NativeMultiplayerMenu.LinkColumn(options.transform.parent);
            }
            catch (Exception e) { SRMP.Log("Couldn't add the mod's buttons to the pause menu: " + e); }
        }
    }
}
