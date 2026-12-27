using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace SRMultiplayer.Patches
{
    [HarmonyPatch(typeof(IntroUI))]
    [HarmonyPatch("Awake")]
    class IntroUI_Awake
    {
        static void Postfix(IntroUI __instance)
        {
            if (Globals.IsMultiplayer || AutoSaveDirector_SaveGame.IsGuestWorld(SRSingleton<GameContext>.Instance.AutoSaveDirector)) // a guest's world, even when the host was lost while it loaded
            {
                GameObject.Destroy(__instance.gameObject);
            }
        }
    }
}