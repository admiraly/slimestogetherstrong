using System.IO;
using System.Text;

namespace SRMultiplayer
{
    /// <summary>Writes files so that a crash or a full disk never leaves half a file in place of a good one.</summary>
    public static class SafeFile
    {
        public static string BackupOf(string path) => path + ".bak";

        /// <summary>Writes the text next to the file first, then swaps it in. The previous version stays as a .bak.</summary>
        public static void WriteAllText(string path, string text)
        {
            var temp = path + ".tmp";
            using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                var bytes = new UTF8Encoding(false).GetBytes(text);
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }
            if (File.Exists(path)) File.Replace(temp, path, BackupOf(path));
            else File.Move(temp, path);
        }
    }
}
