# DoW4 Hook Fix

A BepInEx 6 patcher that makes standard BepInEx work with Dawn of War 4. It is one DLL and does not replace any BepInEx files.

## Why it is needed

Without it, mods do not load at all, and once that is fixed the game crashes when a mod adds its own components or when Unity logging is on.

### Mods do not load

BepInEx uses Cpp2IL to read the game's code. Cpp2IL rejects any game with a table of more than 786,432 entries, and Dawn of War 4 has one with 870,022. It stops with "Failed to find code registration or metadata registration".

BepInEx logs that error and carries on to load patchers. This patcher then raises the limit and runs the same step again. That only happens when BepInEx's own attempt failed, so normally on the first launch and after a game update.

### The game crashes

Il2CppInterop, the library BepInEx uses to connect mods to the game, intercepts some of Unity's internal functions. They have no names in the game's files, so it guesses their addresses. In Dawn of War 4 it gets two wrong:

| Function | Why the guess is wrong |
|---|---|
| `Class::GetDefaultFieldValue` | It searches for a byte pattern, which matches unrelated game code first. This is the one that crashes the game. |
| `MetadataCache::GetTypeInfoFromTypeDefinitionIndex` | It picks from a list of calls by position. The game's list has the same two calls twice, so it picks the wrong one. |

The patcher corrects both before they are used. It finds the functions on each launch by following calls from named ones, so there are no fixed addresses. If the code is not laid out as expected, it logs a warning and leaves Il2CppInterop's choice alone.

### Settings windows do not draw, or crash the game

Mods such as Configuration Manager draw their windows with IMGUI, Unity's old built-in UI. Dawn of War 4 was built without parts of it. Il2CppInterop restores what it can, but 14 functions that settings windows use, or close relatives of them, still fail. Six of those crash the game.

On each launch, the patcher makes a repaired copy of `UnityEngine.IMGUIModule.dll` in `BepInEx\cache\DoW4HookFix` and loads that instead. The original is not changed. `GUI.DrawTexture` cannot draw borders, rounded corners or cropped images this way.

It does nothing in other games.

## Requirements

- [BepInEx 6 build 794](https://builds.bepinex.dev/projects/bepinex_be) (`BepInEx-Unity.IL2CPP-win-x64`), unmodified. Other versions are untested.

The [DoW4 BepInEx Pack](https://www.nexusmods.com/warhammer40000dawnofwariv/mods/2) (version 2) has its own fixes for these problems and does not need this patcher.

## Install

With the game closed:

```powershell
dotnet build -c Release -t:Deploy
```

This builds against the BepInEx in the game folder and copies the DLL to `BepInEx\patchers\DoW4HookFix`. It must be in `patchers`, not `plugins`. If the game is not in the default Steam folder, add `-p:GameDir="D:\...\DawnOfWar4\DawnOfWar4"`.

If you have not started the game with this patcher before, start it once, close it and run the command again. The first build leaves out the settings window repair, because it needs files that BepInEx creates on that launch.

## Check that it worked

The first launch takes about a minute longer. `BepInEx\LogOutput.log` will show the Cpp2IL error, then:

```
[Message:DoW4 Hook Fix] Interop assemblies were not generated, trying again with a higher Cpp2IL limit. The error above is expected
[Message:DoW4 Hook Fix] Interop assemblies generated
```

Every launch should have these lines. The addresses change between game versions:

```
[Info   :DoW4 Hook Fix] Repaired 14 IMGUI functions
[Info   :DoW4 Hook Fix] GetTypeInfoFromTypeDefinitionIndex: corrected GameAssembly+0x3E9540 (.text) to GameAssembly+0x3E9580 (.text)
[Info   :DoW4 Hook Fix] GetDefaultFieldValue: corrected GameAssembly+0x29C6AB0 (il2cpp) to GameAssembly+0x3E9830 (.text)
```

"Already correct" means Il2CppInterop found the right function by itself. If both lines say that and the first launch has no Cpp2IL error, the patcher is no longer needed.

Tested on Patch 2 (Unity 6000.3.23f1) with build 794 and Unity logging on: first launch, later launches and a skirmish. Configuration Manager 19.1 was tested in the menu and in a skirmish.

## Related

- [Il2CppInterop #302](https://github.com/BepInEx/Il2CppInterop/pull/302), an open fix for the first function in all games
- [Cpp2IL `26f58a8`](https://github.com/SamboyCoding/Cpp2IL/commit/26f58a89e28deae2d225ebab0f18d8604d020996), the fix for the registration error
