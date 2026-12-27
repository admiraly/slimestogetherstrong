using System.Security.Cryptography;
using Mono.Cecil;

namespace SlimesTogetherStrong.Setup;

internal sealed class SetupException(string message) : Exception(message);

internal static class Program
{
    // SRML v0.2.1c, unmodified: https://github.com/SlimeRancherModding/SRML/releases/tag/v0.2.1
    private const string InstallerSha256 = "1FBFD4D0B365396FD3283647B56C8CF7C5AE40F6958978428176CA3088C74677";
    private const string ResourcePrefix = "SRMLInstaller.Libs.";

    private static int Main(string[] args)
    {
        if (args.Length != 2)
        {
            Console.Error.WriteLine("Usage: slimes-setup <copy of the Slime Rancher folder> <SRMLInstaller.exe>");
            return 2;
        }
        try
        {
            InstallSrml(Path.GetFullPath(args[0]), Path.GetFullPath(args[1]));
            return 0;
        }
        catch (Exception e) when (e is SetupException or IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine("Setup failed: " + e.Message);
            return 1;
        }
    }

    private static void InstallSrml(string gameDir, string installer)
    {
        var managed = Path.Combine(gameDir, "SlimeRancher_Data", "Managed");
        var assembly = Path.Combine(managed, "Assembly-CSharp.dll");
        var original = Path.Combine(managed, "Assembly-CSharp_old.dll");
        var libs = Path.Combine(gameDir, "SRML", "Libs");
        if (!File.Exists(assembly)) throw new SetupException("No Slime Rancher in " + gameDir);
        if (Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(installer))) != InstallerSha256)
            throw new SetupException(installer + " isn't the official SRML 0.2.1c installer.");

        Directory.CreateDirectory(libs);
        Directory.CreateDirectory(Path.Combine(gameDir, "SRML", "Mods"));
        using (var package = AssemblyDefinition.ReadAssembly(installer))
        {
            foreach (var resource in package.MainModule.Resources.OfType<EmbeddedResource>().Where(r => r.Name.StartsWith(ResourcePrefix)))
            {
                var name = resource.Name[ResourcePrefix.Length..];
                File.WriteAllBytes(Path.Combine(name.Contains("SRML") ? managed : libs, name), resource.GetResourceData());
                Console.WriteLine("  " + name);
            }
        }

        if (SrmlPatcher.IsPatched(assembly))
        {
            Console.WriteLine("The game is already patched for SRML.");
            return;
        }
        var patched = assembly + ".new";
        SrmlPatcher.Patch(assembly, Path.Combine(managed, "SRML.dll"), patched);
        File.Move(assembly, original, true);
        File.Move(patched, assembly);
        Console.WriteLine("SRML is installed in " + gameDir);
    }
}
