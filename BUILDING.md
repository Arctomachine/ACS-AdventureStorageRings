# Building Adventure Storage Rings

## Target environment

- Amazing Cultivation Simulator **1.268**
- Windows / .NET Framework 3.5-compatible MSBuild environment
- ModLoaderLite 4.1 (declared as the current bootstrap dependency)
- Harmony assembly `0Harmony.dll` supplied by the installed ModLoaderLite

The project references the game assemblies but does not distribute them.

## Build

Open a Developer PowerShell / Visual Studio Developer Command Prompt and run:

```powershell
$acsManaged = "D:\Games\Amazing Cultivation Simulator\Amazing Cultivation Simulator_Data\Managed"
$mllFolder = "D:\Games\Amazing Cultivation Simulator\Mods\ModLoaderLite"
msbuild .\Source\AdventureStorageRings\AdventureStorageRings.csproj /p:Configuration=Release /p:ACSManagedPath="$acsManaged" /p:ModLoaderLitePath="$mllFolder"
```

The build output is configured to go to `Mod/Assemblies/AdventureStorageRings.dll`.

If your installation keeps ModLoaderLite's Harmony assembly in a different location, set `ModLoaderLitePath` to the directory containing `0Harmony.dll`.

## Install for testing

Copy the complete `Mod` directory into the game's `Mods` directory. Enable ModLoaderLite and Adventure Storage Rings in the mod manager, with ModLoaderLite loaded first. Restart the game after changing or rebuilding the assembly.

Use a separate test save. Do not test this development build on the only copy of a live save.

## What is implemented in this preview

- Target metadata for ACS 1.268.
- Stage-1 / Stage-2 item definitions.
- Harmony conversion after vanilla `ThingMgr.AddFaBao()` completes. Only the `ASR_StorageRingBase` input is converted.
- Special-artifact ability and god-artifact marker suppression for the finished ring.
- A persistent custom equipment dictionary key (3001), with an equipment-panel button.
- Shared adventure bag capacity equal to 15 vanilla slots plus the sum of bonus slots from entering party members' finished rings.
- Bag array expansion and serialization compatibility.
- Active-capacity collection checks, UI slot count updates, and deletion support for already-occupied slots above the current active capacity.

## Known limitations / testing gates

1. **Production building ID:** `Building_HandcraftStation` in the base item definition is provisional until compared with the target 1.268 `Settings/ThingDef/Building` definitions. Replace it with the exact installed Def name if different.
2. **Recipe balance:** base-item work and material costs are placeholders. They have not been balance-approved.
3. **Equipment UI placement:** the new button is positioned below the horse slot. Verify fit, labels and click behavior in-game.
4. **Artifact conversion:** test successful and failed normal artifact crafts, final tier/quality, and unrelated artifact crafting. The patch changes only the item produced from `ASR_StorageRingBase`.
5. **Over-capacity items:** shrinking capacity does not shrink the bag array; items in now-inactive slots stay visible and deletable. Test this carefully in-game.
6. **Lua and ACS loading:** the source bootstrap and mod XML have not yet been executed by the game in this environment.
7. **Build:** this environment does not contain MSBuild, the .NET Framework 3.5 targeting pack, or the user's full Managed folder. The source project must be compiled on the ACS development machine.

## Capacity tests

Run with Lua 5.1+ from the repository root:

```sh
lua Tests/CapacityTest.lua
```
