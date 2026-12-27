using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace SRMultiplayer
{
    /// <summary>
    /// userdata.json: this player's ID and two settings players edit by hand. Hosts keep a guest's vacpack and position under
    /// that ID, so it has to survive a typo. A copy of the last good version stays next to it as a .bak.
    /// </summary>
    public static class UserDataFile
    {
        // The only ID in the file, so it is found whatever else in there is broken.
        private static readonly Regex s_Id = new Regex(@"\b[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}\b", RegexOptions.IgnoreCase);

        /// <summary>
        /// Reads the player's data, repairs the file if it is broken and makes one if there is none.
        /// Throws only when a new ID can't be stored: whatever a host kept under it would be out of reach after a restart.
        /// </summary>
        public static UserData Load(string path, Action<string> log)
        {
            var copy = SafeFile.BackupOf(path);
            var text = ReadText(path, log);
            var copyText = ReadText(copy, log);
            var copyData = Parse(copyText, out _);

            if (Parse(text, out string error) is UserData data)
            {
                if (text != copyText)
                {
                    bool otherId = FindId(copyText) is Guid old && old != data.UUID;
                    var keepAs = otherId ? SafeFile.AsideOf(copy) : null;
                    if (otherId) log("The player ID in userdata.json was changed. The file with the old one is kept as " + Path.GetFileName(keepAs));
                    Write(copy, text, keepAs, log);
                }
                return data;
            }

            var id = FindId(text) ?? FindId(copyText);
            data = copyData ?? new UserData { CheckDLC = true, IgnoredMods = new List<string>() };
            data.UUID = id ?? Guid.NewGuid();
            var repaired = JsonConvert.SerializeObject(data, Formatting.Indented);
            if (id == null)
            {
                SafeFile.WriteAllText(copy, repaired, SafeFile.AsideOf(copy));
                SafeFile.WriteAllText(path, repaired, SafeFile.AsideOf(path));
                log(text == null ? "Made a new player ID" : $"There is no player ID left in userdata.json ({error}). Made a new one; the old file is kept next to it");
            }
            else
            {
                // The copy goes first, so the ID is in a whole file at every moment.
                if (Write(copy, repaired, null, log) && Write(path, repaired, SafeFile.AsideOf(path), log))
                    log(text == null ? "userdata.json was gone. Restored it from its copy" : $"userdata.json is broken ({error}). Repaired it with the same player ID; the broken file is kept next to it");
            }
            return data;
        }

        private static UserData? Parse(string text, out string error)
        {
            error = "no player ID";
            if (text == null) return null;
            try
            {
                var data = JsonConvert.DeserializeObject<UserData>(text);
                if (data.UUID == Guid.Empty) return null;
                data.IgnoredMods = data.IgnoredMods ?? new List<string>();
                return data;
            }
            catch (JsonException e)
            {
                error = e is JsonReaderException ? e.Message : "a value isn't valid"; // the other messages quote the value, and the ID stays out of the log
                return null;
            }
        }

        private static Guid? FindId(string text)
        {
            if (text == null) return null;
            foreach (Match match in s_Id.Matches(text))
            {
                var id = new Guid(match.Value);
                if (id != Guid.Empty) return id;
            }
            return null;
        }

        private static string ReadText(string path, Action<string> log)
        {
            if (!File.Exists(path)) return null;
            try
            {
                return File.ReadAllText(path);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                log($"Couldn't read {path}: {e.Message}");
                return null;
            }
        }

        // The ID is still in the file this leaves alone, so a full disk costs nothing: the next start tries again.
        private static bool Write(string path, string text, string keepOldAs, Action<string> log)
        {
            try
            {
                SafeFile.WriteAllText(path, text, keepOldAs);
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                log($"Couldn't write {path}: {e.Message}");
                return false;
            }
        }
    }
}
