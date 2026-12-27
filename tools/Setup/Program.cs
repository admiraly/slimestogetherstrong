using System.IO.Compression;
using System.Security.Cryptography;
using Mono.Cecil;

namespace SlimesTogetherStrong.Setup;

internal sealed class SetupException(string message) : Exception(message);

internal static class Program
{
    // SRML v0.2.1c, unmodified: https://github.com/SlimeRancherModding/SRML/releases/tag/v0.2.1
    private const string InstallerUrl = "https://github.com/SlimeRancherModding/SRML/releases/download/v0.2.1/SRMLInstaller_0.2.1c.zip";
    private const string InstallerName = "SRMLInstaller.exe";
    private const string InstallerSha256 = "1FBFD4D0B365396FD3283647B56C8CF7C5AE40F6958978428176CA3088C74677";
    private const string SrmlSha256 = "456D0B3F24A3E965BCEA3B98F17BB68363B2EF2B0BA4D54704352F116479F130";
    private const string ResourcePrefix = "SRMLInstaller.Libs.";
    private const string ModName = "SlimesTogetherStrong.dll";

    private static int Main(string[] args)
    {
        if (args.Length > 2 || args.Any(a => a.StartsWith('-')))
        {
            Console.Error.WriteLine($"Usage: {Path.GetFileName(Environment.ProcessPath)} [<Slime Rancher folder> [<{InstallerName}>]]");
            Console.Error.WriteLine("Without a folder it looks for the game in Steam. Without SRML's installer it downloads it.");
            return 2;
        }
        try
        {
            var game = args.Length > 0 ? Path.GetFullPath(args[0]) : SteamGame.Find();
            Console.WriteLine("Slime Rancher is in " + game);
            InstallSrml(game, args.Length > 1 ? args[1] : null);
            InstallMod(game);
            return 0;
        }
        catch (Exception e) when (e is SetupException or IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine("That didn't work: " + e.Message);
            return 1;
        }
    }

    private static void InstallSrml(string gameDir, string? installerPath)
    {
        var managed = Path.Combine(gameDir, "SlimeRancher_Data", "Managed");
        var assembly = Path.Combine(managed, "Assembly-CSharp.dll");
        var srml = Path.Combine(managed, "SRML.dll");
        var libs = Path.Combine(gameDir, "SRML", "Libs");
        if (!File.Exists(assembly)) throw new SetupException("there is no Slime Rancher in " + gameDir);
        if (!File.Exists(Path.Combine(gameDir, "SlimeRancher.x86_64")))
            throw new SetupException("this is the Windows version of the game. In Steam, open its Properties > Compatibility, untick the compatibility tool, let Steam download the Linux version and try again.");

        var isPatched = SrmlPatcher.IsPatched(assembly);
        if (isPatched && File.Exists(srml) && Sha256(File.ReadAllBytes(srml)) == SrmlSha256)
        {
            Console.WriteLine("The mod loader SRML 0.2.1c is already there.");
            return;
        }

        var installer = installerPath == null ? Download() : File.ReadAllBytes(installerPath);
        if (Sha256(installer) != InstallerSha256) throw new SetupException($"{installerPath ?? InstallerUrl} isn't the official SRML 0.2.1c installer.");
        Directory.CreateDirectory(libs);
        using (var package = AssemblyDefinition.ReadAssembly(new MemoryStream(installer)))
        {
            foreach (var resource in package.MainModule.Resources.OfType<EmbeddedResource>().Where(r => r.Name.StartsWith(ResourcePrefix)))
            {
                var name = resource.Name[ResourcePrefix.Length..];
                Replace(Path.Combine(name.Contains("SRML") ? managed : libs, name), resource.GetResourceData());
            }
        }
        if (!isPatched)
        {
            var patched = assembly + ".new";
            SrmlPatcher.Patch(assembly, srml, patched);
            File.Move(assembly, Path.Combine(managed, "Assembly-CSharp_old.dll"), true);
            File.Move(patched, assembly);
        }
        Console.WriteLine("The mod loader SRML 0.2.1c is installed.");
    }

    /// <summary>Puts the mod that came with this program into the game. When built from the source there is none next to it.</summary>
    private static void InstallMod(string gameDir)
    {
        var mods = Path.Combine(gameDir, "SRML", "Mods");
        Directory.CreateDirectory(mods);
        var mod = Path.Combine(AppContext.BaseDirectory, ModName);
        if (!File.Exists(mod)) return;
        Replace(Path.Combine(mods, ModName), File.ReadAllBytes(mod));
        Console.WriteLine("Slimes Together Strong is installed. Start the game from Steam as always.");
    }

    private static byte[] Download()
    {
        Console.WriteLine("Downloading the mod loader from " + InstallerUrl);
        try
        {
            using var http = new HttpClient();
            using var zip = new ZipArchive(new MemoryStream(http.GetByteArrayAsync(InstallerUrl).GetAwaiter().GetResult()));
            var entry = zip.Entries.FirstOrDefault(e => e.Name == InstallerName) ?? throw new SetupException($"there is no {InstallerName} in the download.");
            using var from = entry.Open();
            var to = new MemoryStream();
            from.CopyTo(to);
            return to.ToArray();
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or InvalidDataException)
        {
            throw new SetupException("the download failed. " + e.Message);
        }
    }

    /// <summary>Writes a file in one step, so an interrupted run never leaves half of one in the game.</summary>
    private static void Replace(string path, byte[] content)
    {
        File.WriteAllBytes(path + ".new", content);
        File.Move(path + ".new", path, true);
    }

    private static string Sha256(byte[] content) => Convert.ToHexString(SHA256.HashData(content));
}
