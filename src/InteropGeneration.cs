using System.Reflection;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using LibCpp2IL;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using MonoMod.RuntimeDetour;

namespace DoW4HookFix;

/// <summary>
///     Cpp2IL rejects Dawn of War 4 because one table has 870,022 entries and it allows 786,432. BepInEx logs that
///     failure and still loads patchers, so this raises the limit and runs the generation again.
/// </summary>
internal static class InteropGeneration
{
    private const int OldLimit = 0xC_0000;
    private const int NewLimit = 0x40_0000;

    public static void RetryIfFailed(ManualLogSource log)
    {
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Static;
        var manager = typeof(BasePlugin).Assembly.GetType("BepInEx.Unity.IL2CPP.Il2CppInteropManager");
        var isRequired = manager?.GetMethod("CheckIfGenerationRequired", flags, Type.EmptyTypes);
        var generate = manager?.GetMethod("GenerateInteropAssemblies", flags, Type.EmptyTypes);
        if (isRequired == null || generate == null)
        {
            log.LogError("Il2CppInteropManager has changed, this BepInEx version is not supported");
            return;
        }

        if (!(bool)isRequired.Invoke(null, null))
            return;

        log.LogMessage("Interop assemblies were not generated, trying again with a higher Cpp2IL limit. The error above is expected");

        // Not Harmony: Il2CppInterop's Harmony support needs the interop assemblies we are about to generate.
        var findRegistration = typeof(BinarySearcher).GetMethod(nameof(BinarySearcher.FindMetadataRegistrationPost24_5));
        using (new ILHook(findRegistration, RaiseLimit))
            generate.Invoke(null, null);

        if ((bool)isRequired.Invoke(null, null))
            log.LogError("Interop assemblies could still not be generated, mods will not load");
        else
            log.LogMessage("Interop assemblies generated");
    }

    private static void RaiseLimit(ILContext il)
    {
        foreach (var instruction in il.Instrs)
            if (instruction.OpCode == OpCodes.Ldc_I4 && (int)instruction.Operand == OldLimit)
                instruction.Operand = NewLimit;
    }
}
