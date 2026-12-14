# Project Context — ACS Adventure Storage Rings

> Read this file before exploring or changing the repository. It is the concise working context for coding agents. Update it after every material change.

## 1. Project identity and status

- **Game:** Amazing Cultivation Simulator (ACS), version **1.268**.
- **Repository:** https://github.com/Arctomachine/ACS-AdventureStorageRings
- **Branch:** `master`
- **Current status:** implementation preview committed; not yet compiled or validated in-game.
- **Owner-approved design:** two-stage crafting; bonus-capacity curve; shared expedition bag receives the sum of bonus slots from rings equipped by entering characters.
- **Current loader choice:** ModLoaderLite 4.1, used as the Harmony provider for the Lua-loaded C# assembly.
- **Working source assembly:** user-supplied ACS 1.268 `Assembly-CSharp.dll` was inspected directly. The C# source uses reflection and does not need ACS assemblies as compile-time references. No game installation or test save is available in this environment.

## 2. Functional specification

### Two-stage crafting

1. **Stage 1 — Storage Ring Base:** normal item crafted at the home/sect crafting table. It has no storage effect and cannot be equipped. Its item properties should follow ordinary ACS crafting.
2. **Stage 2 — Artifact Crafting:** use the vanilla Sect Crafting Table `Craft → Artifact` flow. ACS performs its normal success, tier and quality calculations.
3. On success, the output from this specific base item becomes the finished **Storage Ring**, a non-combat item. All unrelated artifact crafting must remain vanilla.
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

## 3. ACS 1.268 assembly findings

These findings are from the supplied `Assembly-CSharp.dll`; they are not guesses based on older documentation.

### Artifact crafting

- `XiaWorld.ToilRefining.MakeFaBao(bool)` calculates the vanilla crafting outcome and calls `XiaWorld.ThingMgr.AddFaBao(ItemThing, g_emItemLable, float, float, float, bool)`.
- `ThingMgr.AddFaBao(...)` returns the created `ItemThing` after the vanilla artifact result has been created and its artifact data initialized.
- `MakeFaBao` continues after `AddFaBao`: it copies Feng Shui item data, applies a random artifact name, sets click/author data, conditionally sets God-artifact flags and updates GodPractice data, drops the item, then calls `ToilRefining.AddSpecialAbilities(ItemThing)`.
- The implementation patches `ThingMgr.AddFaBao` after the vanilla calculation, and converts the result only when the original input's Def name is `ASR_StorageRingBase`.
- The implementation suppresses combat special abilities and God-artifact registration for the converted ring, and restores the ring display name after vanilla assigns a random artifact name.
- This is narrowly scoped in source but remains unbuilt and untested in the game. Confirm that final tier, quality, success and failure behavior match vanilla.

### Character equipment

- `XiaWorld.Npc.EquipItem(ItemThing, g_emEquipType)` performs the built-in slot validation and then delegates to `NpcEquipData.EquipItem(ItemThing, g_emEquipType, bool)`.
- The implementation intercepts that path only for finished Storage Rings, mirrors the native bag bookkeeping, then delegates to `NpcEquipData.EquipItem` using unused enum value **3001**.
- `NpcEquipData.m_mapEquips` is a `Dictionary<int, ItemThing>`; the custom numeric slot value is persisted by the existing `GetSaveData` / `AfterLoad` routines, which serialize all dictionary entries.
- `Panel_Equpt.bnts` is a dictionary keyed by `g_emEquipType`. `Panel_Equpt.UpdateDate()` iterates the dictionary and calls `NpcEquipData.GetEquipReal` for each key. `Panel_Equpt.OnClick(EventContext)` reads the enum from the button's `data` field and uses the native unequip path.
- The implementation adds a UI button for slot 3001 in the equipment panel and uses the native click handler. Its position/icon/interaction still need live UI testing.
- `ItemThing.CheckCanUse(Npc)` is patched to allow finished Storage Rings.

### Adventure bag

- `XiaWorld.RPGMapMgr.BAG_COUNT` is 15 in ACS 1.268.
- `RPGMapMgr.bags` is an `ItemThing[]` initially allocated to the vanilla length.
- `RPGMapMgr.EnterRPGWorld(List<Npc>, string, string)` receives the entering party. The implementation sums their ring bonuses and expands the array before entry.
- `RPGMapMgr.PickBagThing(ItemThing)` loops against `bags.Length`; a transpiler replaces the final array-length bound with the active capacity.
- `RPGMapMgr.AddBagThing(ItemThing, int)` rejects indexes at or above 15; a prefix allows additional indexes only below active capacity, after array expansion, and only if the slot is empty.
- `RPGMapMgr.DeleBagThing(int, bool, bool)` rejects indexes at or above 15; a transpiler changes that check to the allocated array length so overflow items remain removable.
- `RPGMapMgr.SerializeBag()` already loops over the array length and serializes occupied slots.
- `RPGMapMgr.DeserializeBag()` restores saved indexed entries; a prefix expands the array before restoring them.
- `RPGMapMgr.BagUpdate()` merges the entering NPCs' carried items; the implementation recalculates shared capacity after it runs.
- `Wnd_RPGMapBags.Uplist()` sets the UI list item count. The implementation updates it to at least active capacity and extends it as needed to show the highest occupied overflow index.
- `LeaveRPGWorld()` resets active capacity to 15 but deliberately does not shrink the backing array.

## 4. Repository implementation

### Mod files

- `Mod/Info.json` — ModLoaderLite 4.1 dependency, GameVersion 1.268, current preview version 0.2.
- `Mod/Settings/ThingDef/Item/ASR_StorageRings.xml` — unfinished base and finished ring ThingDefs. Contains a provisional Stage-1 `BeMade` / `ProduceMode` recipe.
- `Mod/Scripts/main.lua` — ACS auto-loaded Lua entry point; locates the mod using `ModsMgr.FindMod` and loads the nested bootstrap using xLua's source compiler, following the user's existing SpiritMasterTraitFilter mod pattern.
- `Mod/Scripts/AdventureStorageRings/Bootstrap.lua` — registers `OnBeforeInit`, loads `Assemblies/AdventureStorageRings.dll` through the ACS Lua environment and calls `PatchBootstrap.Apply()`.
- `Mod/Scripts/AdventureStorageRings/Capacity.lua` — standalone pure-Lua tier and party capacity calculation.
- `Mod/Assemblies/.gitkeep` — keeps the local DLL output directory in the repository; generated DLLs are ignored.

### C# source

- `Source/AdventureStorageRings/AdventureStorageRings.csproj` — .NET Framework 3.5 library with references provided by the local ACS / ModLoaderLite install.
- `PatchBootstrap.cs` — Harmony patch installer.
- `Runtime.cs` — reflection helpers, equipment lookup, tier calculation, array expansion, artifact output conversion.
- `Patches/ArtifactPatches.cs` — artifact conversion and non-combat behavior.
- `Patches/EquipmentPatches.cs` — custom slot, equip validation and UI button.
- `Patches/AdventureBagPatches.cs` — shared bag capacity and overflow handling.

### Tests and docs

- `Tests/CapacityTest.lua` — asserts all 12 tier values, ACS 1.268 baseline 15, totals, party aggregation and invalid inputs.
- `BUILDING.md` — local build/install instructions and known tests.
- `DEVELOPMENT_SETUP.md` — concise technical state and build prerequisites.
- `README.md` and `ROADMAP.md` — user/project overview and implementation checklist.

## 5. Known provisional details and limitations

1. **Not compiled:** this environment lacks MSBuild / C# compiler, the .NET Framework 3.5 targeting pack and the installed ModLoaderLite Harmony assembly. The project no longer requires compile-time references to ACS DLLs. Build locally as documented.
2. **Not game-tested:** no ACS installation or test save is available here. Do not treat this preview as a finished playable release.
3. **Stage-1 building Def:** `Building_HandcraftStation` is provisional. Compare with the exact production-building Def name in the 1.268 installation's `Settings/ThingDef/Building` definitions.
4. **Recipe balance:** current work cost and metal cost are development placeholders, not approved balance.
5. **UI layout:** the Storage Ring button is positioned below the horse slot; check for clipping/overlap and assign a proper icon.
6. **Harmony transpilers:** they have been authored against the observed 1.268 IL patterns but must be verified by building and starting the game. If an expected IL pattern is missing, fail safely and log it.
7. **Quality/tier transfer:** source copies the calculated output tier and quality after changing the item Def; verify it in game with low/high tiers and quality values.
8. **Overflow:** array length is not reduced; occupied overflow entries remain visible/removable. Test collection and save/load after ring capacity shrinks.

## 6. Build requirements

Use a Windows development environment with:
- ModLoaderLite 4.1's `0Harmony.dll`.
- MSBuild / Visual Studio and the .NET Framework 3.5 targeting pack.

The supplied `Assembly-CSharp.dll` was sufficient for API inspection; it is not required by the reflection-based source project at compile time.

See [BUILDING.md](BUILDING.md). The game binaries and Harmony DLL must remain local and must not be committed.

## 7. Owner decisions

Confirmed:
- Two-stage crafting: ordinary Storage Ring Base → vanilla Artifact Crafting → custom non-combat Storage Ring.
- Finished ring tier controls the 2–64 bonus curve.
- Bonuses are additive per entering party member because the RPG bag is shared.
- ACS 1.268 baseline is 15 slots.
- One finished ring per character, in a dedicated equipment slot.
- Ring effect applies to adventure maps only.

Still open:
- Final Stage-1 materials, work cost, output count and production-building Def.
- Whether to add a custom ring icon/visuals.
- License.
- Release distribution platform.

## 8. Agent workflow rules

- Read this file before repository exploration or code changes.
- Use targeted assembly and source inspection; do not recursively parse unrelated files.
- Keep XML/Lua as the content/default layer; use Harmony where the assembly shows native hooks are insufficient.
- Target ACS 1.268 unless the owner chooses a different build.
- Do not copy another mod's source or assets without permission.
- Never modify installed ACS files.
- Test on a copied save.
- After every material change, update this file and the checklist in ROADMAP.md.
