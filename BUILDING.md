# Building and installing Adventure Storage Rings

## Target environment

- Amazing Cultivation Simulator **1.268**
- Windows development machine
- MSBuild / Visual Studio with the **.NET Framework 3.5 targeting pack**
- **ModLoaderLite 4.1** enabled in ACS
- The `0Harmony.dll` shipped with the local ModLoaderLite installation

The C# project uses reflection for ACS types. It does **not** need compile-time references to `Assembly-CSharp.dll`, `Assembly-CSharp-firstpass.dll` or Unity assemblies. The only non-framework compile reference is ModLoaderLite's Harmony assembly.

## Build

Open a Visual Studio Developer PowerShell / Developer Command Prompt and adjust the local paths:

```powershell
$mllFolder = "D:\Games\Amazing Cultivation Simulator\Mods\ModLoaderLite"
msbuild .\Source\AdventureStorageRings\AdventureStorageRings.csproj /p:Configuration=Release /p:ModLoaderLitePath="$mllFolder"
```

The project writes the assembly to:

```text
Mod/Assemblies/AdventureStorageRings.dll
```

The output directory is retained by `.gitkeep`. Generated DLLs and local game binaries are ignored by Git.

## Install into ACS

The repository stores the distributable mod contents under the `Mod/` directory. Copy the **contents** of that directory into a game mod folder named exactly:

```text
Amazing Cultivation Simulator/Mods/AdventureStorageRings/
```

That folder must contain `Info.json`, `Scripts/`, `Settings/` and the built `Assemblies/AdventureStorageRings.dll`. Do not copy the repository root as the installed mod folder and do not name the installed folder `Mod`.

1. Enable ModLoaderLite 4.1 and Adventure Storage Rings in the ACS mod manager.
2. Ensure ModLoaderLite loads before Adventure Storage Rings.
3. Restart ACS after rebuilding or replacing the assembly.
4. Use a separate test save or a copy of an existing save.

## What the current source implements

- ACS 1.268 metadata and two item ThingDefs:
  - `ASR_StorageRingBase`: ordinary unfinished item with a provisional `BeMade` / `ProduceMode` recipe.
  - `ASR_StorageRing`: finished equipment item.
- Stage-1 crafting is configured for the ACS `HandWorkTable` production identifier. The ID is based on the community building reference and still needs in-game/local-XML validation.
- Root `Scripts/main.lua` entry point and nested xLua bootstrap that loads the C# patch assembly.
- A narrowly scoped Harmony postfix on `ThingMgr.AddFaBao(...)` that converts only output created from `ASR_StorageRingBase`, preserving the artifact tier and quality calculated by vanilla.
- Suppression of combat special abilities and God-artifact registration for the finished ring.
- Dedicated equipment slot using the currently unused `g_emEquipType` numeric value **9**, exposed through the native `Panel_Equpt` equipment UI.
- Native `NpcEquipData` dictionary persistence for the additional slot.
- Shared adventure bag capacity: 15 vanilla slots plus the sum of bonus slots from rings equipped by the entering party members.
- Backing-array expansion, active collection bounds, retained/visible overflow items, and deletion support for occupied overflow entries.

## Required in-game validation

**This source has not yet been compiled or run inside ACS.** After building, verify:

1. Mod loading and Harmony patch application on ACS 1.268.
2. Stage-1 recipe appears at the correct crafting table and produces the base.
3. Base item is accepted by normal Artifact Crafting.
4. The finished output has the artifact tier and quality produced by vanilla calculations and is not a combat artifact.
5. Ordinary artifact crafting for all unrelated items remains unchanged.
6. The Storage Ring equipment button is visible, correctly positioned and supports equip, replace and unequip.
7. Equipment survives save/load and map transitions.
8. Party ring bonuses sum correctly and the active bag capacity, UI and collection limits agree.
9. Existing items remain visible and removable if capacity shrinks.
10. A party with no rings retains the 15-slot vanilla bag.

## Known provisional details

- **Production Def:** `HandWorkTable` is used in the Stage-1 recipe based on the community building reference; confirm against the installed ACS 1.268 `Settings/ThingDef/Building` definitions or by loading the recipe in-game.
- **Recipe balance:** `WorkToMake=200`, MetalBlock material category and cost count 2 are development placeholders, not approved balance values.
- **Visual assets:** no custom ring icon/texture is included yet. Add one after the item and equipment paths are proven.
- **Equipment UI layout:** the patch reuses the existing `UI_WindowEquip.m_treasure1` component, which is not registered by the vanilla `Panel_Equpt` constructor. Check placement and visibility in-game.
- **Harmony transpiler:** `DeleBagThing` has a single 15-slot guard in the supplied 1.268 IL; the transpiler replaces it with the allocated array length and preserves instruction labels/blocks. Confirm the Harmony log reports one replacement.
- **Bag collection bound:** `PickBagThing` uses a temporary array view limited to the active capacity. Its finalizer copies changes back and restores the full backing array so over-capacity items remain preserved.
- **Local build dependencies:** this environment does not contain MSBuild, the .NET Framework 3.5 targeting pack or ModLoaderLite's `0Harmony.dll`; a build could not be produced here.

## Test scripts

With Lua 5.1+ available, run from the repository root:

```sh
lua Tests/CapacityTest.lua
```

The script checks all 12 tier bonuses, the 15-slot baseline, totals, party aggregation and invalid inputs. The Lua interpreter was not available in the development environment, so direct Lua execution remains pending.
