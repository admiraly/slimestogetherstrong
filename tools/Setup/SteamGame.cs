using System.Text.RegularExpressions;

namespace SlimesTogetherStrong.Setup;

/// <summary>Finds the folder that Steam installed the game in.</summary>
internal static partial class SteamGame
{
    private const string AppId = "433340";

    // Steam's own package, the distributions' packages, Flatpak and Snap
    private static readonly string[] s_SteamFolders = [".steam/steam", ".local/share/Steam", ".var/app/com.valvesoftware.Steam/.local/share/Steam", "snap/steam/common/.local/share/Steam"];

    [GeneratedRegex("\"path\"\\s+\"((?:[^\"\\\\]|\\\\.)*)\"")]
    private static partial Regex LibraryPath();

    [GeneratedRegex("\"installdir\"\\s+\"((?:[^\"\\\\]|\\\\.)*)\"")]
    private static partial Regex InstallFolder();

    public static string Find() => Find(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));

    internal static string Find(string home)
    {
        var games = new HashSet<string>();
        foreach (var folder in s_SteamFolders)
        {
            var libraries = Path.Combine(home, folder, "steamapps", "libraryfolders.vdf");
            if (!File.Exists(libraries)) continue;
            foreach (Match library in LibraryPath().Matches(File.ReadAllText(libraries)))
            {
                var apps = Path.Combine(Text(library), "steamapps");
                var manifest = Path.Combine(apps, $"appmanifest_{AppId}.acf");
                if (!File.Exists(manifest)) continue;
                var game = Path.Combine(apps, "common", Text(InstallFolder().Match(File.ReadAllText(manifest))));
                if (Directory.Exists(game)) games.Add(game);
            }
        }
        return games.Count switch
        {
            1 => games.Single(),
            0 => throw new SetupException("Steam has no Slime Rancher here. If it is installed somewhere else, give its folder: in Steam, right-click the game > Manage > Browse local files."),
            _ => throw new SetupException("there is more than one Slime Rancher here. Give the folder of the one you play:\n  " + string.Join("\n  ", games)),
        };
    }

    private static string Text(Match match) => Regex.Unescape(match.Groups[1].Value);
}
