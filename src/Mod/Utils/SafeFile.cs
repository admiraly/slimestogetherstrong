using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace SRMultiplayer
{
    /// <summary>Writes files so that a crash or a full disk never leaves half a file in place of a good one.</summary>
    public static class SafeFile
    {
        public static string BackupOf(string path) => path + ".bak";

        /// <summary>The name under which an unreadable file is kept.</summary>
        public static string AsideOf(string path) => path + ".bad-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);

        /// <summary>Writes the text next to the file first, then swaps it in. The previous version stays as a .bak.</summary>
        public static void WriteAllText(string path, string text) => WriteAllText(path, text, BackupOf(path));

        /// <summary>The same, but the previous version stays under the given name, or not at all when that is null.</summary>
        public static void WriteAllText(string path, string text, string keepOldAs)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var temp = path + ".tmp";
            using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                var bytes = new UTF8Encoding(false).GetBytes(text);
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }
            if (File.Exists(path)) File.Replace(temp, path, keepOldAs);
            else File.Move(temp, path);
        }

        /// <summary>Returns once everything written to this file so far is on the disk.</summary>
        public static void Flush(string path)
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.ReadWrite)) stream.Flush(true);
        }

        /// <summary>Copies a file and returns only once the copy is on the disk.</summary>
        public static void Copy(string from, string to)
        {
            using (var source = File.OpenRead(from))
            using (var copy = new FileStream(to, FileMode.CreateNew, FileAccess.Write))
            {
                source.CopyTo(copy);
                copy.Flush(true);
            }
        }
    }
}
