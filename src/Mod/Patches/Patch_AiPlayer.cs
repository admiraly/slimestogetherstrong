using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using SRMultiplayer.Ai;
using UnityEngine;

namespace SRMultiplayer.Patches
{
    /// <summary>What is different in the AI player's own copy of the game: these do nothing in any other.</summary>
    [HarmonyPatch(typeof(WeaponVacuum), "ConsumeVacItem")]
    class AiPlayer_WeaponVacuum_ConsumeVacItem
    {
        static bool Prepare() => AiGame.Active;

        static bool Prefix(GameObject gameObj) => Hands.Wants(gameObj);
    }

    /// <summary>It keeps an eye on what it shoots.</summary>
    [HarmonyPatch(typeof(Vacuumable), "Launch")]
    class AiPlayer_Vacuumable_Launch
    {
        static bool Prepare() => AiGame.Active;

        static void Postfix(Vacuumable __instance, Vacuumable.LaunchSource source)
        {
            if (source == Vacuumable.LaunchSource.PLAYER) Hands.OnShot(__instance.gameObject);
        }
    }

    /// <summary>Nor does it empty a silo that it only happens to be near.</summary>
    [HarmonyPatch(typeof(SiloCatcher), "OnTriggerStay")]
    class AiPlayer_SiloCatcher_OnTriggerStay
    {
        static bool Prepare() => AiGame.Active;

        static bool Prefix() => Hands.Pulls;
    }

    /// <summary>It gets to know the plots before they are awake for the first time, when the game does. They must not be there twice then.</summary>
    [HarmonyPatch(typeof(DroneNetwork), "Register", typeof(LandPlot))]
    class AiPlayer_DroneNetwork_Register
    {
        static bool Prepare() => AiGame.Active;

        static void Prefix(DroneNetwork __instance, LandPlot p) => __instance.Deregister(p);
    }

    /// <summary>It can't be hurt.</summary>
    [HarmonyPatch(typeof(PlayerState), "CanBeDamaged")]
    class AiPlayer_PlayerState_CanBeDamaged
    {
        static bool Prepare() => AiGame.Active;

        static void Postfix(ref bool __result) => __result = false;
    }

    /// <summary>Nor knocked out, which would make time fly for everyone.</summary>
    [HarmonyPatch(typeof(PlayerDeathHandler), "OnDeath")]
    class AiPlayer_PlayerDeathHandler_OnDeath
    {
        static bool Prepare() => AiGame.Active;

        static bool Prefix()
        {
            AiPlayer.Instance.OnKnockedOut();
            return false;
        }
    }

    /// <summary>It runs without Steam, so the host's game has told it which DLCs there are.</summary>
    [HarmonyPatch(typeof(SteamDLCProvider), "Refresh")]
    class AiPlayer_SteamDLCProvider_Refresh
    {
        static bool Prepare() => AiGame.Active;

        static bool Prefix(SteamDLCProvider __instance, ref IEnumerator __result)
        {
            foreach (var id in AiGame.Dlcs) __instance.SetState(id, DLCPackage.State.INSTALLED);
            __result = new List<object>().GetEnumerator();
            return false;
        }
    }
}
