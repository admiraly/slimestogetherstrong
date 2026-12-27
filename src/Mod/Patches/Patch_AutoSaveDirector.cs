using HarmonyLib;
using MonomiPark.SlimeRancher.DataModel;
using MonomiPark.SlimeRancher.Persist;
using SRMultiplayer;
using SRMultiplayer.Networking;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace SRMultiplayer.Patches
{
    [HarmonyPatch(typeof(FileStorageProvider))]
    [HarmonyPatch("StoreGameData")]
    class FileStorageProvider_StoreGameData
    {
        // The guests' files are on the disk once written. If the world weren't, a power cut could leave guests newer than their world.
        static void Postfix(FileStorageProvider __instance, string name)
        {
            if (Globals.IsServer) SafeFile.Flush(__instance.GetFullFilePath(name));
        }
    }

    [HarmonyPatch(typeof(AutoSaveDirector))]
    [HarmonyPatch("SaveGame")]
    class AutoSaveDirector_SaveGame
    {
        /// <summary>
        /// The display name of the throwaway world a guest loads while joining (NetworkClient). It only mirrors
        /// the host's world, so it must never be written: a stray save (the game also saves on quit, which can
        /// run after the mod has already disconnected) would become the guest's newest save and hijack Continue.
        /// </summary>
        internal const string GuestWorldName = "SRMultiplayerGame";

        internal static bool IsGuestWorld(AutoSaveDirector director) => director?.SavedGame?.GetDisplayName() == GuestWorldName;

        static bool Prefix(AutoSaveDirector __instance, out bool __state)
        {
            return __state = !Globals.IsClient && !IsGuestWorld(__instance);
        }

        // Not reached when the game couldn't save the world: then the guests' files must stay as old as the world's.
        static void Postfix(bool __state)
        {
            if (!__state) return;
            NetworkPlayer.SaveAll();
            if (Globals.IsServer) SaveBackup.Backup("autosave", force: false);
        }
    }
}