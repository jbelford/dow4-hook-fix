using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace DoW4HookFix;

/// <summary>
///     Dawn of War 4 was built without parts of Unity's IMGUI, and Il2CppInterop could not restore every function that
///     was removed. This loads a copy of the interop assembly where those functions call <see cref="ImguiFixes" />.
///     Harmony cannot do this, because some of them do not compile.
/// </summary>
internal static class ImguiRepair
{
    private const string FileName = "UnityEngine.IMGUIModule.dll";

    // Do not touch ImguiFixes itself here. That would load the original assembly.
    private static readonly (string Type, string Method, int Parameters)[] Broken =
    {
        ("UnityEngine.GUILayout", nameof(ImguiFixes.ExpandWidth), 1),
        ("UnityEngine.GUILayout", nameof(ImguiFixes.ExpandHeight), 1),
        ("UnityEngine.GUILayout", nameof(ImguiFixes.MinWidth), 1),
        ("UnityEngine.GUILayout", nameof(ImguiFixes.MaxWidth), 1),
        ("UnityEngine.GUILayout", nameof(ImguiFixes.MinHeight), 1),
        ("UnityEngine.GUILayout", nameof(ImguiFixes.MaxHeight), 1),
        ("UnityEngine.GUILayout", nameof(ImguiFixes.Space), 1),
        ("UnityEngine.GUILayout", nameof(ImguiFixes.FlexibleSpace), 0),
        ("UnityEngine.GUILayout", nameof(ImguiFixes.DoWindow), 6),
        ("UnityEngine.GUILayoutGroup", nameof(ImguiFixes.GetLast), 0),
        ("UnityEngine.GUI", nameof(ImguiFixes.DrawTexture), 12),
        ("UnityEngine.GUI", nameof(ImguiFixes.DoButtonGrid), 11),
        ("UnityEngine.GUI", nameof(ImguiFixes.SetNextControlName), 1),
        ("UnityEngine.GUI", nameof(ImguiFixes.FocusControl), 1)
    };

    public static void Apply(ManualLogSource log)
    {
        try
        {
            var interop = Path.Combine(Paths.BepInExRootPath, "interop");
            using var resolver = new DefaultAssemblyResolver();
            resolver.AddSearchDirectory(interop);
            resolver.AddSearchDirectory(Paths.BepInExAssemblyDirectory);
            using var assembly = AssemblyDefinition.ReadAssembly(Path.Combine(interop, FileName),
                                                                 new ReaderParameters { AssemblyResolver = resolver });

            var self = Assembly.GetExecutingAssembly().GetName();
            var fixes = new TypeReference(nameof(DoW4HookFix), nameof(ImguiFixes), assembly.MainModule,
                                          new AssemblyNameReference(self.Name, self.Version));
            assembly.MainModule.AssemblyReferences.Add((AssemblyNameReference)fixes.Scope);

            foreach (var (type, method, parameters) in Broken)
                Redirect(assembly.MainModule.GetType(type).Methods.Single(m => m.Name == method && m.Parameters.Count == parameters),
                         fixes);

            var repaired = Path.Combine(Paths.CachePath, nameof(DoW4HookFix), FileName);
            Directory.CreateDirectory(Path.GetDirectoryName(repaired)!);
            assembly.Write(repaired);
            Assembly.LoadFrom(repaired);
            log.LogInfo($"Repaired {Broken.Length} IMGUI functions");
        }
        catch (Exception e)
        {
            log.LogError($"Could not repair IMGUI, windows that use it will not work: {e}");
        }
    }

    private static void Redirect(MethodDefinition method, TypeReference fixes)
    {
        var replacement = new MethodReference(method.Name, method.ReturnType, fixes);
        if (method.HasThis)
            replacement.Parameters.Add(new ParameterDefinition(method.DeclaringType));
        foreach (var parameter in method.Parameters)
            replacement.Parameters.Add(new ParameterDefinition(parameter.ParameterType));

        method.Body = new Mono.Cecil.Cil.MethodBody(method);
        var il = method.Body.GetILProcessor();
        for (var i = 0; i < replacement.Parameters.Count; i++)
            il.Emit(OpCodes.Ldarg, i);
        il.Emit(OpCodes.Call, replacement);
        il.Emit(OpCodes.Ret);
    }
}
