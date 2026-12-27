using SRMultiplayer.Networking;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace SRMultiplayer
{
    /// <summary>
    /// calm-coop addition: the host's save is the shared world, so back it up automatically, when hosting starts and at most
    /// every 10 minutes while hosting (after an autosave). A backup is a folder in
    /// SlimesTogetherStrong/Backups/&lt;game&gt; (next to the game's executable) and holds all that belongs to that moment:
    ///   saves/   the game's .sav files and the .mod files SRML keeps beside them for other mods
    ///   guests/  the guests' positions and vacpacks
    /// The readme says how to go back to one.
    /// </summary>
    public static class SaveBackup
    {
        private const float MinInterval = 10 * 60;
        private static float s_Last = float.NegativeInfinity;

        public static void Backup(string reason, bool force)
        {
            try
            {
                if (!force && Time.realtimeSinceStartup - s_Last < MinInterval) return;
                var director = SRSingleton<GameContext>.Instance.AutoSaveDirector;
                var game = director.SavedGame?.GetName(); // e.g. 20261211170851_Game1
                if (string.IsNullOrEmpty(game)) { SRMP.Log("Save backup skipped: no current game"); return; }

                var saveFolder = ((FileStorageProvider)director.StorageProvider).SavePath();
                var saves = Directory.GetFiles(saveFolder).Where(f => IsSaveOf(game, f)).ToList();
                if (!saves.Any(f => f.EndsWith(".sav"))) { SRMP.Log($"Save backup skipped: no files for {game} in {saveFolder}"); return; }
                var guests = Directory.Exists(NetworkPlayer.SaveFolder)
                    ? Directory.GetFiles(NetworkPlayer.SaveFolder).Where(f => f.EndsWith(".json") || f.EndsWith(SafeFile.BackupOf(".json"))).ToList()
                    : new List<string>();

                var files = saves.ToDictionary(f => Path.Combine("saves", Path.GetFileName(f)))
                    .Concat(guests.ToDictionary(f => Path.Combine("guests", Path.GetFileName(f))));
                var path = new BackupFolder(Path.Combine(SRMP.ModDataPath, "Backups", game)).Add(DateTime.Now, reason, files);
                s_Last = Time.realtimeSinceStartup;
                SRMP.Log($"Backed up {saves.Count} file(s) from {saveFolder} and {guests.Count} from {NetworkPlayer.SaveFolder} to {path}");
            }
            catch (Exception e)
            {
                SRMP.Log("Save backup failed: " + e.Message);
            }
        }

        // The game numbers its saves (<game>_0.sav and up); a world last saved by a very old version is a single <game>.sav.
        private static bool IsSaveOf(string game, string file)
        {
            var name = Path.GetFileNameWithoutExtension(file);
            return (name == game || name.StartsWith(game + "_", StringComparison.Ordinal)) && (file.EndsWith(".sav") || file.EndsWith(".mod"));
        }
    }
}
