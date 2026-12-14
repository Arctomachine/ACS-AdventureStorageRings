# Building Adventure Storage Rings

## Target environment

- Amazing Cultivation Simulator **1.268**
- Windows development machine
- MSBuild / Visual Studio supporting a .NET Framework 3.5 class library
- ModLoaderLite **4.1** enabled in ACS
- Harmony assembly 0Harmony.dll supplied by the local ModLoaderLite installation

The ACS and Harmony assemblies are references only and are not distributed with this repository.

## Build

Open a Visual Studio Developer PowerShell / Developer Command Prompt and adjust the paths:

    $acsManaged = "D:\Games\Amazing Cultivation Simulator\Amazing Cultivation Simulator_Data\Managed"
    $mllFolder = "D:\Games\Amazing Cultivation Simulator\Mods\ModLoaderLite"
    msbuild .\Source\AdventureStorageRings\AdventureStorageRings.csproj /p:Configuration=Release /p:ACSManagedPath="$acsManaged" /p:ModLoaderLitePath="$mllFolder"

The project writes the output to:

    Mod/Assemblies/AdventureStorageRings.dll

The Mod/Assemblies directory is retained by .gitkeep. The generated DLL is ignored by Git.

## Install for testing

1. Copy the complete repository Mod directory into the game's Mods directory.
2. Enable ModLoaderLite 4.1 and Adventure Storage Rings in the mod manager.
3. Ensure ModLoaderLite loads before Adventure Storage Rings.
4. Restart ACS after rebuilding/replacing the assembly.
5. Use a separate test save or a copy of an existing save.

## What the preview implements in source

- ACS 1.268 metadata and two item ThingDefs: unfinished Storage Ring Base and finished Storage Ring.
- Provisional normal Stage-1 BeMade / ProduceMode recipe.
- Root `Scripts/main.lua` loader entry plus nested Lua bootstrap that loads the C# patch assembly.
- A Harmony postfix on vanilla ThingMgr.AddFaBao(...) that converts only output created from ASR_StorageRingBase.
- Suppression of combat special abilities and God-artifact registration for the finished ring.
- A dedicated equipment slot (enum value 3001) exposed through the native Panel_Equpt equipment UI.
- Equipment persistence through ACS's existing NpcEquipData equipment dictionary serialization.
- Shared adventure bag capacity: 15 vanilla slots plus the sum of ring bonuses from the entering characters.
- Bag array expansion, active collection bounds, visible overflow slots, and deletion support for already-occupied overflow entries.

## Required in-game validation

This source has **not yet been compiled or tested in ACS**. Verify at least:

1. Mod loading and Harmony patch application on ACS 1.268.
2. Stage-1 recipe appears at the correct crafting table and produces the base.
3. Base item is accepted by normal Artifact Crafting.
4. The finished output has the artifact tier and quality produced by vanilla calculations and is not a combat artifact.
5. Ordinary artifact crafting for other items remains unchanged.
6. The custom equipment button is visible, correctly positioned, and supports equip/unequip.
7. Equipment survives save/load and map transitions.
8. Party ring bonuses sum correctly and the active bag capacity/UI/collection limits agree.
9. Existing items remain visible and removable if capacity shrinks.

## Known provisional details

- **Production building ID:** Building_HandcraftStation is a provisional Def name in the Stage-1 item XML. Confirm it against the local 1.268 Settings/ThingDef/Building XML and change it if necessary.
- **Recipe balance:** current work time and material cost are placeholders.
- **Equipment UI layout:** the button is positioned below the horse slot and needs live layout review.
- **Harmony transpilers:** they target IL patterns observed in ACS 1.268. Check logs to confirm expected replacements; update the patch if the local build differs.
- **Local build dependencies:** the current environment lacks MSBuild, the .NET Framework 3.5 targeting pack, the local Assembly-CSharp-firstpass.dll, UnityEngine.dll, and ModLoaderLite's 0Harmony.dll. The project must be built on a local ACS development machine.
