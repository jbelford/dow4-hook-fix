using BepInEx;
using BepInEx.Logging;
using BepInEx.Preloader.Core.Patching;
using HarmonyLib;
using Il2CppInterop.Runtime.Injection;

namespace DoW4HookFix;

/// <summary>
///     Il2CppInterop hooks two unnamed Unity functions and finds the wrong address for both in Dawn of War 4.
///     This corrects the addresses before the hooks are installed.
/// </summary>
[PatcherPluginInfo(Id, "DoW4 Hook Fix", "0.1.0")]
public sealed class Patcher : BasePatcher
{
    public const string Id = "jbelford.dow4.hookfix";

    private const string GameProcess = "DawnOfWar4";
    private const string HooksNamespace = "Il2CppInterop.Runtime.Injection.Hooks.";

    private static ManualLogSource _log;

    private static bool IsDawnOfWar4 => string.Equals(Paths.ProcessName, GameProcess, StringComparison.OrdinalIgnoreCase);

    // BepInEx reads the interop assemblies after creating patchers but before Initialize, so they must exist by then.
    public Patcher()
    {
        _log = Log;
        if (IsDawnOfWar4)
            InteropGeneration.RetryIfFailed(Log);
    }

    public override void Initialize()
    {
        if (!IsDawnOfWar4)
        {
            Log.LogWarning($"Only for {GameProcess}, doing nothing in {Paths.ProcessName}");
            return;
        }

        var harmony = new Harmony(Id);
        Override(harmony, "MetadataCache_GetTypeInfoFromTypeDefinitionIndex_Hook", nameof(FixTypeInfoLookup));
        Override(harmony, "Class_GetFieldDefaultValue_Hook", nameof(FixFieldDefaultValue));
#if IMGUI
        ImguiRepair.Apply(Log);
#endif
    }

    private void Override(Harmony harmony, string hookName, string postfix)
    {
        var findTarget = typeof(ClassInjector).Assembly.GetType(HooksNamespace + hookName)
                                              ?.GetMethod("FindTargetMethod", Type.EmptyTypes);
        if (findTarget == null)
        {
            Log.LogError($"{hookName}.FindTargetMethod not found, this Il2CppInterop version is not supported");
            return;
        }

        harmony.Patch(findTarget, postfix: new HarmonyMethod(typeof(Patcher), postfix));
    }

    private static void FixTypeInfoLookup(ref IntPtr __result) =>
        Replace("GetTypeInfoFromTypeDefinitionIndex", GameFunctions.FindTypeInfoLookup, ref __result);

    private static void FixFieldDefaultValue(ref IntPtr __result) =>
        Replace("GetDefaultFieldValue", GameFunctions.FindFieldDefaultValue, ref __result);

    private static void Replace(string name, Func<IntPtr> find, ref IntPtr result)
    {
        IntPtr correct;
        try
        {
            correct = find();
        }
        catch (Exception e)
        {
            _log.LogError($"{name}: lookup failed, keeping {GameFunctions.Describe(result)}: {e}");
            return;
        }

        if (correct == IntPtr.Zero)
            _log.LogWarning($"{name}: the game's code is not laid out as expected, keeping {GameFunctions.Describe(result)}");
        else if (correct == result)
            _log.LogInfo($"{name}: already correct at {GameFunctions.Describe(result)}");
        else
        {
            _log.LogInfo($"{name}: corrected {GameFunctions.Describe(result)} to {GameFunctions.Describe(correct)}");
            result = correct;
        }
    }
}
