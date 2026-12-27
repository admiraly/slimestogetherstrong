using Mono.Cecil;
using Mono.Cecil.Cil;

namespace SlimesTogetherStrong.Setup;

/// <summary>
/// Makes the same change to Assembly-CSharp.dll as SRML's own installer: GameContext.Awake first calls a new
/// LoadSRModLoader(), which loads SRML/Libs/*.dll and then SRML.Main.PreLoad().
/// SRML's installer imports the runtime it runs on, so it only works on .NET Framework. This one takes every
/// reference from the game's own mscorlib, so it can run anywhere.
/// </summary>
internal static class SrmlPatcher
{
    private const string LoaderName = "LoadSRModLoader";

    public static bool IsPatched(string assemblyPath)
    {
        using var game = Read(assemblyPath);
        return Awake(game).Body.Instructions[0] is { OpCode.Code: Code.Call, Operand: MethodReference { Name: LoaderName } };
    }

    /// <summary>Reads the unpatched assembly at <paramref name="source"/> and writes the patched one to <paramref name="target"/>.</summary>
    public static void Patch(string source, string srmlPath, string target)
    {
        using var game = Read(source);
        using var srml = Read(srmlPath);
        var module = game.MainModule;
        var awake = Awake(game);

        var entry = srml.MainModule.GetType("SRML.Main")?.Methods.FirstOrDefault(m => m.Name == "PreLoad" && m.IsStatic)
            ?? throw new SetupException("This SRML.dll has no SRML.Main.PreLoad.");
        var corlib = module.AssemblyResolver.Resolve((AssemblyNameReference)module.TypeSystem.CoreLibrary).MainModule;

        var loader = new MethodDefinition(LoaderName, MethodAttributes.Public | MethodAttributes.Static, module.TypeSystem.Void);
        loader.Body.InitLocals = true;
        loader.Body.Variables.Add(new VariableDefinition(new ArrayType(module.TypeSystem.String)));
        loader.Body.Variables.Add(new VariableDefinition(module.TypeSystem.Int32));

        var il = loader.Body.GetILProcessor();
        var condition = il.Create(OpCodes.Ldloc_1);
        var body = il.Create(OpCodes.Ldloc_0);
        var onError = il.Create(OpCodes.Call, Unity(module, "UnityEngine.Debug", "Log", module.TypeSystem.Object));
        var ret = il.Create(OpCodes.Ret);

        // try { foreach (dll in Directory.GetFiles("SRML/Libs", "*.dll", AllDirectories)) Assembly.LoadFrom(dll); SRML.Main.PreLoad(); }
        Instruction[] code =
        [
            il.Create(OpCodes.Ldstr, "SRML/Libs"),
            il.Create(OpCodes.Ldstr, "*.dll"),
            il.Create(OpCodes.Ldc_I4_1),
            il.Create(OpCodes.Call, Import(module, corlib, "System.IO.Directory", "GetFiles", "System.String", "System.String", "System.IO.SearchOption")),
            il.Create(OpCodes.Stloc_0),
            il.Create(OpCodes.Ldc_I4_0),
            il.Create(OpCodes.Stloc_1),
            il.Create(OpCodes.Br, condition),
            body,
            il.Create(OpCodes.Ldloc_1),
            il.Create(OpCodes.Ldelem_Ref),
            il.Create(OpCodes.Call, Import(module, corlib, "System.Reflection.Assembly", "LoadFrom", "System.String")),
            il.Create(OpCodes.Pop),
            il.Create(OpCodes.Ldloc_1),
            il.Create(OpCodes.Ldc_I4_1),
            il.Create(OpCodes.Add),
            il.Create(OpCodes.Stloc_1),
            condition,
            il.Create(OpCodes.Ldloc_0),
            il.Create(OpCodes.Ldlen),
            il.Create(OpCodes.Conv_I4),
            il.Create(OpCodes.Blt, body),
            il.Create(OpCodes.Call, module.ImportReference(entry)),
            il.Create(OpCodes.Leave, ret),
            // catch (Exception e) { Debug.Log(e); Application.Quit(); }
            onError,
            il.Create(OpCodes.Call, Unity(module, "UnityEngine.Application", "Quit")),
            il.Create(OpCodes.Leave, ret),
            ret,
        ];
        foreach (var instruction in code) il.Append(instruction);

        loader.Body.ExceptionHandlers.Add(new ExceptionHandler(ExceptionHandlerType.Catch)
        {
            TryStart = code[0],
            TryEnd = onError,
            HandlerStart = onError,
            HandlerEnd = ret,
            CatchType = module.ImportReference(corlib.GetType("System.Exception")),
        });

        awake.DeclaringType.Methods.Add(loader);
        var awakeIl = awake.Body.GetILProcessor();
        awakeIl.InsertBefore(awake.Body.Instructions[0], awakeIl.Create(OpCodes.Call, loader));
        game.Write(target);
    }

    private static AssemblyDefinition Read(string path)
    {
        var resolver = new DefaultAssemblyResolver();
        foreach (var dir in resolver.GetSearchDirectories()) resolver.RemoveSearchDirectory(dir);
        resolver.AddSearchDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
        return AssemblyDefinition.ReadAssembly(path, new ReaderParameters { AssemblyResolver = resolver, InMemory = true });
    }

    private static MethodDefinition Awake(AssemblyDefinition game) =>
        game.MainModule.GetType("GameContext")?.Methods.FirstOrDefault(m => m.Name == "Awake")
        ?? throw new SetupException("GameContext.Awake isn't in Assembly-CSharp.dll. Is this Slime Rancher 1?");

    private static MethodReference Import(ModuleDefinition module, ModuleDefinition corlib, string type, string name, params string[] parameters) =>
        module.ImportReference(corlib.GetType(type).Methods.First(m =>
            m.Name == name && m.Parameters.Select(p => p.ParameterType.FullName).SequenceEqual(parameters)));

    private static MethodReference Unity(ModuleDefinition module, string type, string name, params TypeReference[] parameters)
    {
        if (!module.TryGetTypeReference(type, out var declaring)) throw new SetupException("Assembly-CSharp.dll doesn't use " + type + ".");
        var method = new MethodReference(name, module.TypeSystem.Void, declaring);
        foreach (var parameter in parameters) method.Parameters.Add(new ParameterDefinition(parameter));
        return method;
    }
}
