# Development setup — ACS 1.268

## Current state

The owner supplied the ACS game version (**1.268**) and its `Assembly-CSharp.dll`. That assembly was inspected directly to identify the artifact-crafting output path, character equipment storage/UI, and adventure-bag methods.

The repository now contains an initial mod package, XML item definitions, Lua capacity logic and C# Harmony patches. **No additional game files need to be uploaded for the current source review.** The next step is a local build and in-game validation.

The implementation has not yet been compiled or run inside ACS because this environment does not contain MSBuild, the .NET Framework 3.5 targeting pack, ModLoaderLite's Harmony assembly, or a full ACS test installation.

## Local build dependencies

The supplied `Assembly-CSharp.dll` was sufficient for API inspection. The C# project uses reflection for ACS types, so it does not need game assemblies as compile-time references.

For a local compile, the following are sufficient:

1. .NET Framework 3.5 targeting pack / compatible MSBuild.
2. `0Harmony.dll` from the installed ModLoaderLite 4.1 folder.

Keep local game binaries and `0Harmony.dll` out of Git. See [BUILDING.md](BUILDING.md) for the build command and installation steps.

## Current implementation paths

- Mod metadata: `Mod/Info.json`
- Item definitions and provisional Stage-1 crafting recipe: `Mod/Settings/ThingDef/Item/ASR_StorageRings.xml`
- ACS Lua entry point: `Mod/Scripts/main.lua`
- Nested Lua bootstrap: `Mod/Scripts/AdventureStorageRings/Bootstrap.lua`
- Pure Lua capacity helper: `Mod/Scripts/AdventureStorageRings/Capacity.lua`
- Harmony source project: `Source/AdventureStorageRings/`
- Capacity assertions: `Tests/CapacityTest.lua`

## ACS 1.268 assembly findings

### Artifact crafting

- `XiaWorld.ToilRefining.MakeFaBao(bool)` calls `XiaWorld.ThingMgr.AddFaBao(ItemThing, g_emItemLable, float, float, float, bool)` after the vanilla artifact result calculation.
- The output `ItemThing.Rate` contains the final calculated artifact tier, and its quality is available through `GetQuality()`.
- The current patch intercepts the `AddFaBao` result only when the source item's Def name is `ASR_StorageRingBase`.
- It changes the output Def to `ASR_StorageRing`, keeps the calculated Rate and quality, and clears combat-artifact state.
- Later calls in `MakeFaBao` assign a random artifact name, special flags, God-artifact registration and special abilities. The patch suppresses the combat-specific parts for the converted ring and restores its storage-ring display name.
- This is verified against the supplied assembly's signatures/IL, but the complete output conversion must still be verified in-game.

### Character equipment

- `XiaWorld.Npc.EquipItem(ItemThing, g_emEquipType)` performs the regular equip flow and delegates storage to `NpcEquipData`.
- The current implementation routes finished storage rings to unused `g_emEquipType` numeric value **9**.
- `NpcEquipData.m_mapEquips` is a `Dictionary<int, ItemThing>`. The existing `GetSaveData` / `AfterLoad` serialization stores/restores all dictionary entries, so no separate save schema is needed.
- The equipment UI uses `Panel_Equpt.bnts`, a dictionary keyed by `g_emEquipType`. Its constructor leaves `UI_WindowEquip.m_treasure1` unregistered; the patch reuses that existing component, inserts slot 9 in the button map, and connects it to the native `Panel_Equpt.OnClick` callback.
- Equip and both item/slot-based unequip paths refresh the current expedition capacity.
- The UI layout and actual equip/unequip behavior still need live testing.

### Character inventory cells

- `Npc.GetBagCellFree()` and `Npc.GetBagCell()` iterate the character's equipment dictionary using cell IDs starting at **2001** and an exclusive upper bound of **2007**. This confirms six independent native inventory cells per character.
- The inventory cells are stored in the character's `NpcEquipData.m_mapEquips` dictionary, the same native structure used by equipment and save/load. They are not entries in `RPGMapMgr.bags`.
- The character equipment UI contains `UI_WindowEquip.m_bagcell`, a FairyGUI `GList`. Its `numItems` setter creates or removes child cells using the configured item renderer/provider; the existing `Panel_Equpt.UpdateDate` logic can then bind those children to the character's equipment dictionary.
- The source now calculates `6 + bonus(tier)` independently for each character, expands the current character's UI list, and patches the free-cell and lookup loops to use that character's capacity.
- UI click/drop bounds are also extended. Occupied overflow cells are included in display/removal ranges after a ring is removed; new free-cell lookup uses only the active ring-derived range.

These findings are based on the supplied IL excerpts and earlier assembly inspection. The exact `Panel_Equpt` method boundaries, transpiler matches, UI renderer behavior, and runtime inventory behavior still require confirmation in-game.

## First local validation pass

1. Build using [BUILDING.md](BUILDING.md).
2. Copy the contents of the repository's `Mod/` directory into `Mods/AdventureStorageRings/`.
3. Enable ModLoaderLite and Adventure Storage Rings, with ModLoaderLite loaded first.
4. Start ACS and inspect logs for missing patch targets or XML errors. Confirm the deletion transpiler reports exactly one replacement.
5. On a copied save, craft one base, artifact-craft it, equip the result and enter an adventure map.
6. Test a party with different ring tiers; verify total capacity is 15 plus their summed bonuses.
7. Unequip/replace a ring during an adventure and verify new collection respects the reduced capacity while old overflow items stay visible and removable.
8. Test save/load with a ring equipped and with occupied overflow slots.

## Current provisional details

- Stage-1 production uses `HandWorkTable` based on the published ACS building reference. Confirm against the local ACS 1.268 building definitions or by loading the recipe.
- Work time (200) and MetalBlock cost (2) are provisional.
- No custom ring icon or texture has been added.
- The C# source has not yet been compiled; see BUILDING.md for build dependencies.
