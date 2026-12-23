# Project Context — ACS Adventure Storage Rings

> Read this file before exploring or changing the repository. It is the concise working context for coding agents. Update it after every material change.

## 1. Project identity and status

- **Game:** Amazing Cultivation Simulator (ACS), version **1.268**.
- **Repository:** https://github.com/Arctomachine/ACS-AdventureStorageRings
- **Branch:** `master`
- **Current status:** first source implementation and a GitHub Actions source-validation workflow are committed. The Lua capacity tests and metadata/XML validation are automated; the C# project is **not yet compiled** and the mod is **not yet validated in-game**.
- **Owner-approved design:** two-stage crafting; bonus-capacity curve; one ring per character; the shared adventure bag receives the sum of bonuses from rings equipped by entering party members.
- **Loader:** ModLoaderLite 4.1 provides Harmony. The mod loads its C# assembly from Lua during `OnBeforeInit`.
- **Inspected game file:** owner-supplied ACS 1.268 `Assembly-CSharp.dll`. The C# project uses reflection for game types and does not need ACS assemblies as compile-time references.
- **Environment limitation:** no ACS installation/test save, MSBuild/.NET Framework 3.5 targeting pack, Lua interpreter or local ModLoaderLite `0Harmony.dll` is available in this development environment.

## 2. Functional specification

### Two-stage crafting

1. **Stage 1 — Storage Ring Base:** normal item crafted at the home/sect crafting table. It cannot be equipped and has no storage effect. Its tier, quality, material and other supported properties should follow ordinary ACS item crafting.
2. **Stage 2 — Artifact Crafting:** use the vanilla Sect Crafting Table `Craft → Artifact` flow on the base. ACS performs its normal success, tier and quality calculations.
3. On success, the output created from this specific base item becomes the finished **Storage Ring**, a non-combat item. All unrelated artifact crafting must remain vanilla.
4. Only the finished Storage Ring can be equipped.
5. The finished ring is equipped on an individual character. When characters enter an adventure map, each equipped ring contributes its bonus to the expedition's shared bag.

### Capacity formula

`bonus = 2 * 32^((tier - 1) / 11)`

- Tier is the final artifact tier, integer 1–12.
- Round to nearest integer, with .5 upward (`floor(value + 0.5)`).
- ACS 1.268 adventure bag baseline is **15 slots** (`RPGMapMgr.BAG_COUNT`).
- Total expedition bag capacity is 15 + sum of all entering characters' ring bonuses.
- Quality is preserved through artifact crafting but does not affect capacity.

| Final tier | Bonus slots | Total with one ring (baseline 15) |
|---:|---:|---:|
| T1 | 2 | 17 |
| T2 | 3 | 18 |
| T3 | 4 | 19 |
| T4 | 5 | 20 |
| T5 | 7 | 22 |
| T6 | 10 | 25 |
| T7 | 13 | 28 |
| T8 | 18 | 33 |
| T9 | 25 | 40 |
| T10 | 34 | 49 |
| T11 | 47 | 62 |
| T12 | 64 | 79 |

Example: a party entering with T3 and T8 rings receives 15 + 4 + 18 = **37 slots**.

### Inventory safety

- Do not shrink the bag array when capacity falls.
- Existing items in now-inactive slots must remain visible and removable.
- New loot collection is limited to the currently active capacity.
- Never overwrite an occupied slot or delete an item as a side effect of capacity changes.
- The backing array can contain more slots than the current active capacity; the UI exposes active slots plus enough slots to show the highest occupied overflow index.

## 3. ACS 1.268 assembly findings

These findings are from the supplied `Assembly-CSharp.dll`, not guesses from older documentation. They establish method names/signatures and observed IL, but not runtime behavior after patching.

### Artifact crafting

- `XiaWorld.ToilRefining.MakeFaBao(bool)` calculates the vanilla crafting outcome and calls `XiaWorld.ThingMgr.AddFaBao(ItemThing, g_emItemLable, float, float, float, bool)`.
- `ThingMgr.AddFaBao(...)` returns the created `ItemThing` after vanilla artifact data has been initialized.
- The final calculated artifact tier is stored in the output `ItemThing.Rate`; quality is available through `GetQuality()`.
- `MakeFaBao` continues after `AddFaBao`: it copies Feng Shui item data, applies a random artifact name, sets click/author data, conditionally sets God-artifact flags and updates GodPractice data, drops the item, then calls `ToilRefining.AddSpecialAbilities(ItemThing)`.
- The source patches `ThingMgr.AddFaBao` after the vanilla calculation, and converts the result only when the original input Def name is `ASR_StorageRingBase`.
- It changes the output Def to `ASR_StorageRing`, preserves the calculated Rate and quality after item inheritance, clears combat-artifact state, and sets a storage-ring name.
- Later combat-specific special-ability and God-artifact steps are suppressed for the converted ring. The ring name is restored after vanilla assigns a random artifact name.
- This is narrowly scoped in source but remains unbuilt and untested in the game. Confirm final tier, quality, success and failure behavior against vanilla.

### Character equipment

- `XiaWorld.Npc.EquipItem(ItemThing, g_emEquipType)` performs the built-in equip flow and delegates storage to `NpcEquipData.EquipItem(ItemThing, g_emEquipType, bool)`.
- The implementation intercepts that path only for finished Storage Rings and routes them to unused enum numeric value **9**. Values 1–8 are vanilla equipment slots; extra combat artifact slots begin at 80.
- `NpcEquipData.m_mapEquips` is a `Dictionary<int, ItemThing>`; its existing `GetSaveData` / `AfterLoad` routines serialize/restore dictionary entries, so no additional save schema is required.
- `Panel_Equpt.bnts` is keyed by `g_emEquipType`. `Panel_Equpt.UpdateDate()` iterates the dictionary and displays the item for each key. `Panel_Equpt.OnClick(EventContext)` reads the enum from the button's `data` field and uses the native equip/unequip flow.
- The constructor does not register `UI_WindowEquip.m_treasure1`; the patch reuses that existing component, inserts slot 9 in the button map, and connects it to `Panel_Equpt.OnClick`.
- The patch allows the finished ring through `ItemThing.CheckCanUse(Npc)`, and refreshes expedition capacity after equip and both item-/slot-based unequip overloads.
- Save/load behavior, UI placement and actual equip/unequip behavior still need live testing.

### Adventure bag

- `XiaWorld.RPGMapMgr.BAG_COUNT` is **15** in ACS 1.268.
- `RPGMapMgr.bags` is an `ItemThing[]` shared by the expedition, not a separate bag per character.
- `RPGMapMgr.EnterRPGWorld(List<Npc>, string, string)` receives the entering party. The implementation sums each entering character's ring bonus and expands the backing array before entry.
- `RPGMapMgr.PickBagThing(ItemThing)` uses `bags.Length` for its loop bound. The source temporarily exposes only the active prefix of the array while the vanilla method runs, then copies changes back and restores the full backing array. This prevents a retained, expanded array from allowing extra loot collection after capacity decreases; the finalizer also refreshes the UI after the full array is restored.
- `RPGMapMgr.AddBagThing(ItemThing, int)` rejects indexes at or above the vanilla 15-slot limit. A prefix allows additional indexes only below active capacity, after allocation, and only if the slot is empty.
- `RPGMapMgr.DeleBagThing(int, bool, bool)` has a hard-coded 15-slot guard. A Harmony transpiler replaces that guard with the allocated array length, allowing occupied overflow slots to remain removable. It preserves IL labels and exception blocks.
- `SerializeBag()` serializes occupied array entries. `DeserializeBag()` restores them by index; a prefix allocates enough array space before restoration.
- `RPGMapMgr.BagUpdate()` updates the expedition's carried items; the implementation recalculates shared capacity afterward.
- `Wnd_RPGMapBags.Uplist()` updates the visible item count. The patch displays active slots and extends the list far enough to show the highest occupied overflow index.
- `LeaveRPGWorld()` resets active capacity to 15 but intentionally does not shrink the backing array.

## 4. Repository implementation

### Mod files

- `Mod/Info.json` — ModLoaderLite 4.1 dependency, GameVersion 1.268, current preview version 0.2.
- `Mod/Settings/ThingDef/Item/ASR_StorageRings.xml` — unfinished base and finished ring ThingDefs. Contains a provisional Stage-1 `BeMade` / `ProduceMode` recipe.
- `Mod/Scripts/main.lua` — ACS auto-loaded Lua entry point; locates the mod using `ModsMgr.FindMod` and loads the nested bootstrap using xLua's source compiler, following the pattern in the owner's existing `ACS-SpiritMasterTraitFilter` mod.
- `Mod/Scripts/AdventureStorageRings/Bootstrap.lua` — registers `OnBeforeInit`, loads `Assemblies/AdventureStorageRings.dll` through the ACS Lua environment and calls `PatchBootstrap.Apply()`.
- `Mod/Scripts/AdventureStorageRings/Capacity.lua` — pure-Lua tier and party capacity calculation.
- `Mod/Assemblies/.gitkeep` — retains local DLL output directory; generated DLLs are ignored.

### Stage-1 recipe configuration

- Current production building Def name: `HandWorkTable` (based on the published ACS building reference; must be checked against the installed 1.268 definitions or in-game load).
- Current material category: `MetalBlock`.
- Current recipe work time: `200`.
- Current material cost count: `2`.
- These are provisional development values, not final balance.

### C# source

- `Source/AdventureStorageRings/AdventureStorageRings.csproj` — .NET Framework 3.5 library referencing the local ModLoaderLite Harmony assembly. ACS game types are resolved at runtime via reflection.
- `PatchBootstrap.cs` — Harmony patch installer.
- `Runtime.cs` — reflection helpers, equipment lookup, tier calculation, array expansion, artifact output conversion and bag UI refresh.
- `Patches/ArtifactPatches.cs` — artifact conversion and non-combat behavior.
- `Patches/EquipmentPatches.cs` — slot 9, equip validation, native UI button and equip/unequip refresh.
- `Patches/AdventureBagPatches.cs` — party capacity, array view/expansion, collection, deletion, serialization and UI overflow handling.

### Tests and docs

- `Tests/CapacityTest.lua` — asserts all 12 tier values, ACS 1.268 baseline 15, totals, per-character ring calculation and invalid inputs.
- `.github/workflows/validate.yml` — runs the Lua 5.1 capacity test and parses `Mod/Info.json` plus the item XML on pushes, pull requests and manual dispatch.
- `BUILDING.md` — local build/install instructions and in-game validation checklist.
- `DEVELOPMENT_SETUP.md` — concise technical state and build prerequisites.
- `README.md` and `ROADMAP.md` — user/project overview and implementation checklist.

## 5. Known provisional details and limitations

1. **Not compiled:** this environment lacks MSBuild / C# compiler, the .NET Framework 3.5 targeting pack and the installed ModLoaderLite Harmony assembly. The project does not require ACS DLLs as compile-time references. Build locally as documented. GitHub Actions currently validates Lua, JSON and XML only; it does not compile the C# assembly.
2. **Not game-tested:** no ACS installation or test save is available here. Do not treat this preview as a finished playable release.
3. **Stage-1 building Def:** `HandWorkTable` is based on the community building reference. Confirm it against the exact 1.268 `Settings/ThingDef/Building` definitions or by loading the recipe in-game.
4. **Recipe balance:** current work time and MetalBlock cost are development placeholders, not approved balance.
5. **UI layout and visuals:** the button reuses `m_treasure1`; check for clipping/overlap and add a proper ring icon/texture.
6. **Harmony transpiler:** `DeleBagThing` is patched against the single 15-slot guard observed in the supplied 1.268 IL. Confirm the runtime log reports exactly one replacement. If the expected pattern is absent, update the patch rather than assuming success.
7. **Tier/quality transfer:** source copies the calculated output tier and quality after changing the item Def; verify low/high tiers and qualities in-game.
8. **Overflow:** backing array is not reduced; occupied overflow entries remain visible/removable. Test collection, UI refresh and save/load after capacity shrinks.

## 6. Build requirements

Use a Windows development environment with:
- ModLoaderLite 4.1's `0Harmony.dll`.
- MSBuild / Visual Studio and the .NET Framework 3.5 targeting pack.

The supplied `Assembly-CSharp.dll` was sufficient for API inspection; it is not required by the reflection-based source project at compile time.

See [BUILDING.md](BUILDING.md). Game binaries and Harmony DLL must remain local and must not be committed.

## 7. Owner decisions

Confirmed:
- Two-stage crafting: ordinary Storage Ring Base → vanilla Artifact Crafting → custom non-combat Storage Ring.
- Finished ring tier controls the 2–64 bonus curve.
- Bonuses are additive per entering party member because the RPG bag is shared.
- ACS 1.268 baseline is 15 slots.
- One finished ring per character, in a dedicated equipment slot.
- Ring effect applies to adventure maps only.

Still open:
- Final Stage-1 ingredients, work cost, output count and production-building Def.
- Custom ring icon/visuals.
- License.
- Release distribution platform.

## 8. Recent review notes

- The approved capacity curve and baseline are now consistent across README, CONTEXT, Lua and the rewritten roadmap: bonuses are 2, 3, 4, 5, 7, 10, 13, 18, 25, 34, 47, 64 and the ACS 1.268 baseline is 15.
- The roadmap was reconciled with the source: source implementation checkboxes are marked separately from runtime acceptance criteria. Do not treat an authored patch as tested behavior.
- A CI workflow now runs the pure-Lua capacity tests and checks that the mod metadata JSON and item XML are well-formed.
- Important runtime risks remain: verify that the direct expanded-index `AddBagThing` path preserves all vanilla bookkeeping; verify the artifact output conversion's item lifecycle; verify the equipment button's FairyGUI event delegate signature; and verify the `DeleBagThing` transpiler replacement count on the live 1.268 runtime.

## 9. Agent workflow rules

- Read this file before repository exploration or code changes.
- Use targeted assembly and source inspection; do not recursively parse unrelated files.
- Keep XML/Lua as the content/default layer; use Harmony where the assembly shows native hooks are insufficient.
- Target ACS 1.268 unless the owner chooses a different build.
- Do not copy another mod's source or assets without permission.
- Never modify installed ACS files.
- Test on a copied save.
- After every material change, update this file and the checklist in ROADMAP.md.
