# Development setup — ACS 1.268

## Current state

The owner also has an existing ACS Lua mod, `ACS-SpiritMasterTraitFilter`, whose `Scripts/main.lua` entry point demonstrates the working pattern for finding the installed mod path and loading nested modules. Adventure Storage Rings now follows that pattern.

The owner supplied:
- ACS game version **1.268**.
- Assembly-CSharp.dll from that game version.

That assembly was inspected to identify the artifact-crafting output path, character equipment storage/UI, and adventure-bag methods. The current repository includes the first Harmony source implementation. **No additional game files need to be uploaded for this source review.**

This is still a development preview. It has not been compiled or run inside ACS because this environment does not contain the user's full local Managed folder, ModLoaderLite's Harmony assembly, MSBuild or an ACS test installation.

## Local build dependencies

The owner-supplied Assembly-CSharp.dll was used for API inspection. The C# project uses reflection for game types, so it does not need ACS assemblies at compile time.

For a local compile, only these build dependencies are required:
1. .NET Framework 3.5 targeting pack / compatible MSBuild.
2. 0Harmony.dll from the installed ModLoaderLite 4.1 folder.

Keep 0Harmony.dll local; do not commit it to GitHub. See BUILDING.md for the exact build command.

## Current implementation paths

- Mod metadata: Mod/Info.json
- Item definitions and provisional Stage-1 crafting recipe: Mod/Settings/ThingDef/Item/ASR_StorageRings.xml
- ACS entry point: Mod/Scripts/main.lua
- Nested Lua bootstrap: Mod/Scripts/AdventureStorageRings/Bootstrap.lua
- Capacity helper: Mod/Scripts/AdventureStorageRings/Capacity.lua
- Harmony source project: Source/AdventureStorageRings/
- Capacity assertions: Tests/CapacityTest.lua

## Technical findings

### Artifact crafting

ACS 1.268's ToilRefining.MakeFaBao(bool) calls ThingMgr.AddFaBao(ItemThing, g_emItemLable, float, float, float, bool) after its normal artifact calculations. The source patch intercepts the output and changes the Def only when the consumed input is ASR_StorageRingBase. The output tier/quality are copied after the item definition change. The subsequent combat-name/ability/God-artifact steps are also scoped so the ring remains non-combat.

### Equipment

The ring uses custom g_emEquipType value 3001. ACS stores equipment in NpcEquipData.m_mapEquips and serializes all entries via its existing save/load routines. The equipment panel's button dictionary is keyed by the enum. The source patch adds the new button and routes clicks through the native panel callback.

### Adventure bag

ACS 1.268 has a 15-slot bag array. The RPG bag is shared by the entering party, so the active capacity is 15 plus the sum of party ring bonuses. The source patches expand the array, alter active collection bounds, keep overflow entries visible/removable, and update the UI list count.

These mechanisms are verified from the supplied assembly's structure/IL, but source correctness and runtime behavior still require a local build and in-game test.

## Current known provisional details

- Building_HandcraftStation is the proposed Stage-1 production building ID. Confirm it against the local 1.268 Settings/ThingDef/Building definitions; only this exact Def name requires local XML lookup.
- Stage-1 crafting work/material cost are temporary development values.
- Equipment button position is placed below the horse slot; check for clipping/overlap.
- The Harmony transpilers are based on the observed ACS 1.268 IL. Confirm patch application in logs.
- Lua test runner and ACS itself were unavailable in this environment.

## Capacity tests

Run from the repository root with Lua 5.1+:

    lua Tests/CapacityTest.lua

This checks all 12 tier bonuses, the 15-slot vanilla baseline, totals, party aggregation and invalid inputs.

## First local validation pass

1. Build using BUILDING.md.
2. Copy the complete Mod folder into the game's Mods directory.
3. Enable ModLoaderLite and Adventure Storage Rings, with ModLoaderLite loaded first.
4. Start ACS and inspect logs for missing patch targets or XML errors.
5. On a copied save, craft one base, artifact-craft it, equip the result and enter an adventure map.
6. Test an entering party with different ring tiers, then remove/replace a ring and verify that existing bag items remain accessible.
7. Test save/load while the ring is equipped and while adventure-map bag overflow slots are occupied.
