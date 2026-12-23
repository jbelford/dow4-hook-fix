using System.Runtime.InteropServices;
using Il2CppInterop.Common.XrefScans;
using Il2CppInterop.Runtime;

namespace DoW4HookFix;

/// <summary>
///     Finds unnamed functions in GameAssembly.dll by following calls from named exports. Each lookup returns zero
///     unless the code has exactly the layout seen in Dawn of War 4.
/// </summary>
internal static class GameFunctions
{
    private static readonly nint Module = NativeLibrary.Load("GameAssembly", typeof(IL2CPP).Assembly, null);

    /// <summary>
    ///     Image::GetType has two branches that both call A (pointer to index) and then B (index to class). We want B.
    /// </summary>
    public static nint FindTypeInfoLookup()
    {
        var getType = SingleCall(NativeLibrary.GetExport(Module, "il2cpp_image_get_class"));
        if (getType == 0)
            return 0;

        var calls = Calls(getType);
        if (calls.Length != 4 || calls[0] != calls[2] || calls[1] != calls[3] || calls[0] == calls[1])
            return 0;

        // A is plain arithmetic and calls nothing. B takes a lock and creates the class if needed.
        var (toIndex, toClass) = (calls[0], calls[1]);
        return Calls(toIndex).Length == 0 && Calls(toClass).Length > 0 && IsRuntimeCode(toClass)
            ? toClass
            : 0;
    }

    /// <summary>
    ///     Field::StaticGetValue calls Class::GetDefaultFieldValue and then reads the constant it points to.
    /// </summary>
    public static nint FindFieldDefaultValue()
    {
        var staticGetValue = SingleCall(NativeLibrary.GetExport(Module, "il2cpp_field_static_get_value"));
        if (staticGetValue == 0)
            return 0;

        var calls = Calls(staticGetValue);
        return calls.Length == 2 && calls[0] != calls[1] && IsRuntimeCode(calls[0]) ? calls[0] : 0;
    }

    public static string Describe(nint address) =>
        address == 0 ? "nothing" : $"GameAssembly+0x{address - Module:X} ({SectionOf(address) ?? "?"})";

    private static nint[] Calls(nint function) => XrefScannerLowLevel.JumpTargets(function).ToArray();

    private static nint SingleCall(nint function)
    {
        var calls = Calls(function);
        return calls.Length == 1 ? calls[0] : 0;
    }

    // Unity's runtime is in .text. Code generated from the game's C# is in a section named il2cpp.
    private static bool IsRuntimeCode(nint address) => SectionOf(address) == ".text";

    private static string SectionOf(nint address)
    {
        var pe = Marshal.ReadInt32(Module, 0x3C);
        var count = Marshal.ReadInt16(Module, pe + 6);
        var first = pe + 24 + Marshal.ReadInt16(Module, pe + 20);
        var offset = address - Module;
        for (var header = first; header < first + count * 40; header += 40)
        {
            var size = Marshal.ReadInt32(Module, header + 8);
            var start = Marshal.ReadInt32(Module, header + 12);
            if (offset >= start && offset < start + size)
                return Marshal.PtrToStringAnsi(Module + header, 8).TrimEnd('\0');
        }

        return null;
    }
}
