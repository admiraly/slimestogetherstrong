using HarmonyLib;
using System;
using System.IO;

namespace SRMultiplayer.Patches
{
    /// <summary>
    /// Test runs only: with -srmp-savedir PATH the game keeps its saves, profile and settings in PATH
    /// instead of the player's real save folder (AppData\LocalLow\Monomi Park\Slime Rancher), so automated
    /// tests can never touch real saves. Without the option nothing changes.
    /// </summary>
    [HarmonyPatch(typeof(FileStorageProvider), "SavePath")]
    static class FileStorageProvider_SavePath
    {
        internal static readonly string Dir = Find();

        private static string Find()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-srmp-savedir");
            if (i < 0 || i + 1 >= args.Length) return null;
            var dir = Path.GetFullPath(args[i + 1]);
            Directory.CreateDirectory(dir);
            return dir;
        }

        static bool Prefix(ref string __result)
        {
            if (Dir == null) return true;
            __result = Dir;
            return false;
        }
    }
}
