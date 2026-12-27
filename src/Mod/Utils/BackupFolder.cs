using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace SRMultiplayer
{
    /// <summary>
    /// The backups of one world: a folder each, named after when and why it was made. One that was cut short never counts as a
    /// backup, and old ones only go once a new one is complete.
    /// </summary>
    public class BackupFolder
    {
        public const int KeepNewest = 30;
        public const int KeepDays = 30; // damage can go unnoticed for longer than the newest ones reach back
        private const string Unfinished = ".unfinished";

        // Anything else in here, such as a backup the player renamed, is theirs and stays.
        private static readonly Regex s_Name = new Regex(@"^\d{4}-\d\d-\d\d_\d\d-\d\d-\d\d_[a-z-]+$");

        private readonly DirectoryInfo m_Root;

        public BackupFolder(string path) => m_Root = new DirectoryInfo(path);

        /// <summary>Copies the files, given as their path in the backup and where they are now, and returns the new backup's path.</summary>
        public string Add(DateTime now, string reason, IEnumerable<KeyValuePair<string, string>> files)
        {
            var path = Path.Combine(m_Root.FullName, now.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture) + "_" + reason);
            var unfinished = path + Unfinished;
            try
            {
                foreach (var file in files)
                {
                    var copy = Path.Combine(unfinished, file.Key);
                    Directory.CreateDirectory(Path.GetDirectoryName(copy));
                    SafeFile.Copy(file.Value, copy);
                }
                Directory.Move(unfinished, path);
            }
            finally
            {
                if (Directory.Exists(unfinished)) Directory.Delete(unfinished, true); // a full disk needs the space back
            }
            RemoveOld(Path.GetFileName(path));
            return path;
        }

        /// <summary>Keeps the newest backups, the last one of each of the newest days, and always the one just made, whatever the clock did.</summary>
        private void RemoveOld(string justMade)
        {
            var folders = m_Root.GetDirectories();
            foreach (var crashed in folders.Where(f => f.Name.EndsWith(Unfinished))) crashed.Delete(true);

            var backups = folders.Where(f => s_Name.IsMatch(f.Name)).OrderByDescending(f => f.Name, StringComparer.Ordinal).ToList();
            var lastOfDays = backups.GroupBy(f => f.Name.Substring(0, "yyyy-MM-dd".Length)).Take(KeepDays).Select(day => day.First());
            var kept = backups.Take(KeepNewest).Concat(lastOfDays).Concat(backups.Where(f => f.Name == justMade));
            foreach (var old in backups.Except(kept)) old.Delete(true);
        }
    }
}
