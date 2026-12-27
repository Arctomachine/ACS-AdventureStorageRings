# Project Context — ACS Adventure Storage Rings

> Read this file before exploring or changing the repository. It is the concise working context for coding agents. Update it after every material change.

## 1. Project identity and status

- **Game:** Amazing Cultivation Simulator (ACS), version **1.268**.
- **Repository:** https://github.com/Arctomachine/ACS-AdventureStorageRings
- **Branch:** `master`
- **Current status:** first source implementation and a GitHub Actions source-validation workflow are committed. The Lua capacity tests and metadata/XML validation are automated; the C# project is **not yet compiled** and the mod is **not yet validated in-game**.
- **Owner-approved design:** two-stage crafting; bonus-capacity curve; one ring per character; each ring expands only the wearer's own six-cell inventory.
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
- ACS 1.268 character inventory baseline is **6 cells per character**.
- Total character capacity is 6 + the bonus from that character's equipped ring; party members do not pool capacity.
- Quality is preserved through artifact crafting but does not affect capacity.

| Final tier | Bonus slots | Total with one ring (baseline 15) |
|---:|---:|---:|
| T1 | 2 | 8 |
| T2 | 3 | 9 |
| T3 | 4 | 10 |
| T4 | 5 | 11 |
| T5 | 7 | 13 |
| T6 | 10 | 16 |
| T7 | 13 | 19 |
| T8 | 18 | 24 |
| T9 | 25 | 31 |
| T10 | 34 | 40 |
| T11 | 47 | 53 |
| T12 | 64 | 70 |

Example: a character wearing a T3 ring has 6 + 4 = **10 cells**; another character wearing T8 has 6 + 18 = **24 cells**.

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

### Character inventory cells

- `XiaWorld.Npc.GetBagCellFree()` and `XiaWorld.Npc.GetBagCell()` iterate the character's equipment dictionary using cell IDs starting at **2001** and an exclusive upper bound of **2007**. This confirms six individual inventory cells per character.
- These cells are held in `NpcEquipData.m_mapEquips`, the same native dictionary used for equipment and save/load. They are not entries in `RPGMapMgr.bags`.
- The character equipment UI contains `UI_WindowEquip.m_bagcell`, a FairyGUI `GList`. Its `numItems` setter creates or removes children through the configured item renderer/provider.
- The implementation calculates `6 + bonus(tier)` independently for each character, expands the current character's UI list, and patches the free-cell and lookup loops to use that character's active cell bound.
- The current patch also attempts to extend click/drop ranges and preserves occupied overflow entries when capacity decreases. Exact UI method boundaries and all transpiler matches still require confirmation against the complete IL report and runtime testing.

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


### Character inventory panel UI — 27 Dec 2026

- The separate personal storage panel is a FairyGUI `GComponent` parented to `UI_WindowEquip`; its child list is the original `m_bagcell` GList. The Storage Ring remains on the normal equipment page and right-click toggles the panel only on adventure maps.
- The original inventory-header background is the ACS 1.268 prefab image n130 at approximately x=307, y=-40, width=169, height=39. Header cleanup scans only `UI_WindowEquip` descendants, excluding the bag list and mod-owned panel; it hides the n130 image and text field(s) occupying the old header strip. The `Panel_Equpt.UpdateDate` postfix must keep those elements hidden on adventure maps and restore them on home/sect maps. Captured references are scoped per `UI_WindowEquip` instance. Do not scan/remove arbitrary `UI_WindowFrame` children from `UI_NpcInfo`; those can be the character-window background.
- Legacy-frame cleanup must only dispose the mod-owned child named `ASR_PersonalStoragePanel`.
- Preserve the prefab `m_bagcell` GList scale. Do not force list or cell scale to 1. Added pooled cells copy the first vanilla cell's exact width, height, scaleX and scaleY, rather than using hard-coded 50x66 dimensions. Keep the vanilla -12 line gap.
- The separate FairyGUI panel has explicit `GGraph` background and title-strip rectangles, ordered behind the inventory list/title. The panel is initially right-aligned above the character page with an 8-pixel right inset and its bottom edge 8 pixels above the page top; user-dragged position is retained across refreshes.
- Dragging is restricted to the header using FairyGUI alternative drag: the header is draggable, its `onDragStart` prevents dragging the header itself and calls `StartDrag(touchPointId)` on the parent panel. The panel itself is not generally draggable; its background intercepts non-header presses and the inventory list remains interactive.
- Panel refresh must not force its visibility back to true. The child panel should inherit the equipment page's visibility, and manual open/close state is controlled by right-clicking the equipped Storage Ring.
- The global FairyGUI `GObject.set_visible(bool)` diagnostic hook was removed because it added work to every UI visibility change. The hot-path cache and lightweight postfix remain. The visual cleanup, native scale matching, top placement and header-only drag are source changes awaiting in-game verification.


### Inventory UI performance regression mitigation — 27 Dec 2026

- `Panel_Equpt.UpdateDate` still receives a Harmony prefix/postfix, but the prefix now compares panel/NPC/list/ring/map references, ring tier, adventure state, required display-cell count, list parent and slot-9 button validity before running layout work. If the state is unchanged, it returns immediately; vanilla remains responsible for refreshing item contents.
- Full list creation, button registration, FairyGUI bounds calculation, frame setup, and verbose layout diagnostics run only after a real UI/capacity state change. The equipped ring key is cached.
- The postfix no longer redraws panel GGraphs on each update. It restores the scoped original inventory header references if vanilla makes them visible again; when the original title is not yet found, the scan retries only within `UI_WindowEquip` and skips the inventory list/personal panel.
- Panel background and title-strip GGraphs are redrawn during full layout setup, not on ordinary item refreshes.
- Removed the global Harmony postfix on `FairyGUI.GObject.set_visible(bool)`. That hook ran for every FairyGUI visibility change across the game and performed equipment-page checks; it was diagnostic only and is not retained.
- Ring equip/unequip's explicit UI refresh invalidates the setup cache, ensuring the new capacity is applied once. Ordinary item pickups with unchanged capacity should use the fast path.
- These changes target the reported stalls on character-window open/tab switch and on item pickup with the inventory open. They are code-level mitigations and still need in-game timing verification.

## 9. Agent workflow rules

- Read this file before repository exploration or code changes.
- Use targeted assembly and source inspection; do not recursively parse unrelated files.
- Keep XML/Lua as the content/default layer; use Harmony where the assembly shows native hooks are insufficient.
- Target ACS 1.268 unless the owner chooses a different build.
- Do not copy another mod's source or assets without permission.
- Never modify installed ACS files.
- Test on a copied save.
- After every material change, update this file and the checklist in ROADMAP.md.


### Personal storage panel close control and adventure UI discovery — 27 Dec 2026

- The personal storage panel's initial horizontal position now adds a rightward offset equal to 60% of its own width after the existing right-edge alignment. This is intentionally a substantial overlap/extension to the right; the panel's initial vertical position is unchanged.
- The header now creates a compact `X` close control at its upper-right corner. Its click handler hides the panel and stores the manual-hidden state for the currently selected NPC; right-clicking the Storage Ring remains the way to reopen it. The panel remains draggable only from the header outside the close button.
- `Panel_Equpt.UpdateDate` now performs a one-time-per-NPC/map FairyGUI hierarchy scan on adventure maps, logging candidate `GList` controls and children of equipment-item type. This is discovery instrumentation only; it does not change or resize the shared adventure bag or any unverified UI list.
- The bottom six-slot inventory on the adventure character panel is not yet identified in source. The existing six-cell `UI_WindowEquip.m_bagcell` belongs to the equipment page and is already the personal inventory list. Do not assume the separate bottom UI is `RPGMapMgr.bags` or modify the shared 15-slot bag. Use the new hierarchy-scan log to identify the exact bottom-list owner and data source before implementing a second panel there.
- The proportional shift, close button rendering/click event, and hierarchy scan are source changes only; compile and in-game verification are still pending.


### Fixed adventure-character storage panel — 27 Dec 2026

- The separate bottom inventory on the adventure character HUD was identified from the FairyGUI hierarchy as `GRoot/Wnd_GameMain/UI_WindowGameMain/MainList/thinginfo/bagcell`. It is a `FairyGUI.GList` with six native `UI_Bnt_EquipItem` cells bound to `g_emEquipType.Cell1..Cell6` (numeric cell keys 2001..2006). This is a per-character equipment-cell view, not `RPGMapMgr.bags`.
- The source now creates a separate fixed `GComponent` named `ASR_AdventureCharacterStoragePanel` under the `thinginfo` container, with the same dark backing panel, gold header strip and `Personal Storage` title as the equipment-window panel. The existing native `bagcell` list remains a direct child of `thinginfo` as a sibling layered above the frame, so game code that resolves `thinginfo.GetChild("bagcell")` retains the same parent relationship.
- The fixed panel is initially aligned to the right and bottom edges of `thinginfo`, with an 8-pixel inset. It has no close button and no drag behavior. The list is placed in the panel's content area; native pooled cells are added as needed, assigned numeric enum keys 2001+, and matched to the vanilla cell dimensions/scale. Occupied overflow cells remain visible when capacity falls. Mouse-wheel scrolling is routed through the existing scroll-pane suppression so it does not rotate the character preview.
- On leaving adventure maps, the native HUD list is restored to its original position and height, overflow buttons are hidden, and the mod panel is removed. The list is not moved into the panel component; only the panel's background/header are added as siblings to preserve the game's direct-child lookup.
- This source implementation, including the previous equipment-window 60%-width rightward offset and header close button, still requires a local C# rebuild and in-game validation. Verify panel placement, cell contents, click/drag/drop interactions, scroll behavior, map transitions, and item persistence. If the HUD panel's item renderer does not automatically refresh added buttons after collection, inspect its renderer/event callback before adding a separate refresh hook.


### Adventure HUD inventory lookup correction — 27 Dec 2026

- First in-game attempt reported `WARNING: Could not locate MainList/thinginfo/bagcell`, despite the earlier diagnostic traversal logging that exact hierarchy. The original resolver incorrectly assumed each intermediate UI node would be found by a direct-child-only lookup.
- `FindAdventureCharacterBagList` now resolves each named path segment recursively beneath its expected parent, logs the exact missing segment and parent path, and caches the resolved `thinginfo`/`bagcell` references while the GList remains attached to that host. This replaces the earlier assumption; rebuild and re-test before considering the fixed adventure panel verified.
