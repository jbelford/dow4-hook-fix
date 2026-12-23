# DoW4 Hook Fix

A BepInEx 6 patcher that stops Dawn of War 4 crashing when mods add their own components, or when Unity logging is on.

## Why it is needed

Il2CppInterop, the library BepInEx uses to connect mods to the game, intercepts some of Unity's internal functions. They have no names in the game's files, so it guesses their addresses. In Dawn of War 4 it gets two wrong:

| Function | Why the guess is wrong |
|---|---|
| `Class::GetDefaultFieldValue` | It searches for a byte pattern, which matches unrelated game code first. This is the one that crashes the game. |
| `MetadataCache::GetTypeInfoFromTypeDefinitionIndex` | It picks from a list of calls by position. The game's list has the same two calls twice, so it picks the wrong one. |

This patcher corrects both before they are used. It finds the functions on each launch by following calls from named ones, so there are no fixed addresses. If the code is not laid out as expected, it logs a warning and leaves Il2CppInterop's choice alone.

It does nothing in other games.

## Requirements

- BepInEx 6 (IL2CPP, Windows x64) with Il2CppInterop 1.6.0-ci.1191. Other versions are untested.
- Cpp2IL `2022.1.0-development.1782` or later in that BepInEx build. Earlier versions stop with "Failed to find code registration or metadata registration" before patchers load, so this patcher cannot help. BepInEx had not picked this up as of December 2026.

The [DoW4 BepInEx Pack](https://www.nexusmods.com/warhammer40000dawnofwariv/mods/2) (version 2) has its own fixes for these problems and does not need this patcher.

## Install

With the game closed:

```powershell
dotnet build -c Release -t:Deploy
```

This builds against the BepInEx in the game folder and copies the DLL to `BepInEx\patchers\DoW4HookFix`. It must be in `patchers`, not `plugins`. If the game is not in the default Steam folder, add `-p:GameDir="D:\...\DawnOfWar4\DawnOfWar4"`.

## Check that it worked

`BepInEx\LogOutput.log` should have one line for each function. The addresses change between game versions:

```
[Info   :DoW4 Hook Fix] GetTypeInfoFromTypeDefinitionIndex: corrected GameAssembly+0x3E9540 (.text) to GameAssembly+0x3E9580 (.text)
[Info   :DoW4 Hook Fix] GetDefaultFieldValue: corrected GameAssembly+0x29C6AB0 (il2cpp) to GameAssembly+0x3E9830 (.text)
```

"Already correct" means Il2CppInterop found the right function by itself. If both lines say that, the patcher is no longer needed.

Tested on Patch 2 (Unity 6000.3.23f1) with a full skirmish match, Unity logging on.

## Related

- [Il2CppInterop #302](https://github.com/BepInEx/Il2CppInterop/pull/302), an open fix for the first function in all games
- [Cpp2IL `26f58a8`](https://github.com/SamboyCoding/Cpp2IL/commit/26f58a89e28deae2d225ebab0f18d8604d020996), the fix for the registration error
