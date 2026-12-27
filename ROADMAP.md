# Roadmap — Adventure Storage Rings

This is the approved implementation plan and live checklist. Work through the iterations in order unless a technical discovery requires a documented change. **Before inspecting or changing source, read [CONTEXT.md](CONTEXT.md).** After every material change, update CONTEXT.md and this checklist.

**Current status (14 Dec 2026):** Initial source implementation and GitHub Actions source validation exist for the two item definitions, Lua capacity calculation, artifact conversion, slot-9 equipment integration, and per-character inventory expansion/overflow handling. The ACS 1.268 assembly was inspected. The C# project has **not been compiled**, the XML has **not been loaded by ACS**, and no patch has been exercised in-game. The current work is therefore an implementation prototype, not a playable release. See [BUILDING.md](BUILDING.md) and [DEVELOPMENT_SETUP.md](DEVELOPMENT_SETUP.md).

## Product specification

### Player flow

1. Craft a **Storage Ring Base** on the home/sect map through the ordinary item-crafting workflow. It is inert and cannot be equipped.
2. Put the base through the vanilla Sect Crafting Table **Craft → Artifact** flow. Vanilla artifact success/failure, tier and quality calculations must remain authoritative.
3. On success, only this item's output becomes the custom non-combat **Storage Ring**. Unrelated artifact crafting remains vanilla.
4. Equip one finished ring per character in the dedicated Storage Ring slot.
5. A finished ring adds capacity only to the inventory of the character wearing it.

### Capacity

`bonus = round_half_up(2 * 32^((tier - 1) / 11))`

- Tier is the final artifact tier, integer 1–12.
- Quality is preserved but does not affect capacity.
- ACS 1.268 character inventory baseline: **6 cells per character**.
- Total character capacity = 6 + the bonus from that character's equipped ring. No party-wide aggregation.
- Do not shrink the backing array when active capacity falls. Existing overflow items must remain visible and removable; new collection must obey current active capacity.

| Tier | Bonus | Total with one ring |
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

---

## Iteration 0 — Technical investigation and feasibility

**Goal:** verify actual game extension points and loader compatibility before implementation.

### 0.1 Environment
- [x] Record target game version: ACS 1.268.
- [x] Inspect the owner-supplied ACS 1.268 Assembly-CSharp.dll for artifact, equipment and adventure-bag APIs.
- [ ] Create a separate test profile/save and back up test saves.
- [ ] Record the installed loader stack and versions.
- [ ] Obtain local ModLoaderLite 4.1 `0Harmony.dll` for compilation; do not commit it.

### 0.2 Ordinary item crafting
- [ ] Validate the ThingDef structure and XML schema against ACS 1.268.
- [ ] Verify `BeMade` / `ProduceMode` recipe fields and the production building Def name.
- [ ] Verify normal material selection, tier/quality assignment and output quantity.
- [ ] Confirm the base item can enter vanilla Artifact Crafting and cannot be equipped.
- [ ] Verify the chosen single base Def supports the desired material/quality behavior.

### 0.3 Artifact crafting
- [x] Locate `ToilRefining.MakeFaBao(bool)` and `ThingMgr.AddFaBao(ItemThing, g_emItemLable, float, float, float, bool)`.
- [x] Trace the output creation and later naming, special-flag, God-artifact and special-ability steps in the supplied assembly.
- [ ] Verify input consumption and success/failure behavior in-game.
- [ ] Confirm the base item is accepted by the vanilla artifact UI.
- [ ] Verify all tier, quality, material/provenance and display data needed by the final item.
- [ ] Build and test a minimal successful conversion.
- [ ] Verify failure creates no functional ring.
- [ ] Verify unrelated artifact crafting is unchanged.

### 0.4 Equipment and adventure inventory
- [x] Identify `Npc.EquipItem`, `NpcEquipData.m_mapEquips`, equipment UI construction/click flow and native save/load methods.
- [x] Identify `Npc.GetBagCellFree`, `Npc.GetBagCell`, character equipment dictionary cell IDs and character inventory UI methods.
- [x] Confirm ACS 1.268 has six individual inventory cells per character.
- [ ] Validate free equipment enum value 9 and the UI component in-game.
- [ ] Confirm bag collection and deletion bookkeeping for expanded slots.
- [ ] Confirm behavior when active capacity falls with occupied overflow slots.

### 0.5 Loader choice
- [x] Select ModLoaderLite 4.1 as the current Harmony provider and use the ACS Lua assembly-loading route.
- [ ] Build and load a minimal Harmony smoke test in ACS.
- [ ] Revisit SpiritVein only if ModLoaderLite compatibility testing fails.

**Deliverable:** a proven API map and a running smoke test for the chosen loader. The source API map exists; runtime proof remains pending.

---

## Iteration 1 — Mod foundation and Stage-1 Storage Ring Base

**Goal:** establish the package and craftable inert base.

- [x] Create mod metadata and directory structure.
- [x] Add root `Scripts/main.lua` and nested Lua bootstrap.
- [x] Add the .NET Framework 3.5 Harmony project and local dependency path.
- [x] Add a first-pass Storage Ring Base ThingDef.
- [x] Add a provisional `BeMade` / `ProduceMode` Stage-1 recipe.
- [ ] Validate Info.json and all XML in ACS 1.268.
- [ ] Confirm `HandWorkTable` is the correct 1.268 building Def.
- [ ] Confirm the recipe appears in the intended home-map crafting UI.
- [ ] Confirm normal material, tier and quality behavior.
- [ ] Confirm the base is inert, non-equippable and accepted by Artifact Crafting.
- [ ] Finalize ingredients, work cost and output quantity with the owner.

**Deliverable:** loadable mod with a verified normal-craft Storage Ring Base.

---

## Iteration 2 — Stage-2 Artifact Crafting and non-combat output

**Goal:** preserve vanilla Artifact Crafting while replacing only the output for the custom base.

- [x] Add a first-pass finished Storage Ring ThingDef.
- [x] Add a narrowly targeted postfix to the inspected `ThingMgr.AddFaBao(...)` method.
- [x] Add source logic to change the output Def and preserve the calculated tier/quality.
- [x] Add source patches to suppress selected combat-artifact flags, God-artifact registration and special ability generation.
- [ ] Compile and confirm every patch target resolves on ACS 1.268.
- [ ] Confirm the finished Def is loaded and output conversion succeeds.
- [ ] Verify conversion does not interfere with the remainder of `MakeFaBao` (naming, drop, cleanup and item state).
- [ ] Verify success/failure semantics and input consumption.
- [ ] Verify low/high tier and quality transfer.
- [ ] Verify non-combat behavior and no assignment to combat artifact slots.
- [ ] Verify unrelated artifact crafts are unchanged.

**Deliverable:** successful and failed Stage-2 attempts behave correctly, and successful output is a non-combat Storage Ring.

---

## Iteration 3 — Dedicated equipment slot and persistence

**Goal:** equip one finished ring on each character using native equipment bookkeeping.

- [x] Select unused equipment enum numeric value 9 based on the inspected 1.268 enum layout.
- [x] Add source patch to route finished rings through native `Npc.EquipItem`.
- [x] Add source patch to allow the finished ring through item-use validation.
- [x] Reuse the currently unregistered `UI_WindowEquip.m_treasure1` component and native `Panel_Equpt.OnClick` handler.
- [x] Use native `NpcEquipData.m_mapEquips` persistence rather than a separate save schema.
- [x] Add capacity refresh hooks for equip and item-/slot-based unequip.
- [ ] Compile and verify the Harmony method targets.
- [ ] Verify the button appears in the correct location and does not overlap other controls.
- [ ] Verify equip, replace, unequip and item transfer behavior.
- [ ] Verify only finished rings can occupy slot 9.
- [ ] Verify one ring per character.
- [ ] Verify save/load and character/party/map transitions.

**Deliverable:** stable character-specific ring equipment, visible in the native UI and persistent across saves.

---

## Iteration 4 — Per-character adventure inventory capacity

**Goal:** expand each character's own six-cell inventory according to that character's equipped ring.

- [x] Add the tier formula and round-half-up logic in Lua and C#.
- [x] Calculate each wearer's capacity independently from their equipped ring.
- [x] Patch `Npc.GetBagCellFree` and `Npc.GetBagCell` to use the wearer's active cell bound.
- [x] Expand the native `UI_WindowEquip.m_bagcell` FairyGUI list for the current character.
- [x] Extend character inventory click/drop ranges to include added and occupied overflow cells.
- [x] Preserve existing equipped dictionary entries when capacity decreases.
- [ ] Compile and verify every patch target resolves.
- [ ] Verify inventory assignment and removal for character cell IDs above 2006.
- [ ] Verify UI display and drag/drop behavior for expanded slots.
- [ ] Verify save/load with occupied overflow slots.
- [ ] Verify capacity reduction never hides, overwrites or deletes existing items.
- [ ] Verify characters without rings remain at 6 cells.
- [ ] Verify different ring tiers produce independent cell counts on different characters.
- [x] Add a cached fast path to `Panel_Equpt.UpdateDate` so unchanged inventory UI state skips the full setup/layout work.
- [x] Remove the global FairyGUI visibility diagnostic hook and avoid redrawing panel GGraphs during ordinary refreshes.
- [x] Preserve the native inventory-list transform and copy the first vanilla cell's dimensions/scale to added pooled cells.
- [x] Restrict old inventory-header cleanup to descendants of `UI_WindowEquip`, excluding the list and mod-owned panel.
- [x] Add an explicit panel background and title strip; place the panel centered above the character page with its bottom edge above the page.
- [x] Restrict panel dragging to the header using a header drag callback; background and item list do not initiate panel dragging.
- [x] Identify the adventure HUD's separate six-cell list at `UI_WindowGameMain/MainList/thinginfo/bagcell`; confirm it uses the per-character `Cell1..Cell6` equipment slots rather than the shared adventure bag.
- [x] Add a fixed right/bottom-aligned storage-panel frame around the adventure HUD list without reparenting the native GList; keep its header non-draggable and omit the close button.
- [ ] Verify the adventure HUD panel, button refresh/binding for added cells, cell click/drag/drop, scrolling, map transitions and overflow persistence in-game.
- [ ] Verify the recursive HUD lookup resolves `MainList/thinginfo/bagcell`; confirm log line `Fixed adventure character storage panel configured` appears after reopening the character panel.
- [ ] Verify in-game that the old inventory title/background disappear without affecting the character screen background.
- [ ] Verify the panel's new 60%-of-width rightward initial offset and header close/reopen behavior.
- [ ] Identify the adventure character panel's bottom six-slot inventory from the new FairyGUI hierarchy-scan log; confirm it is character-owned and not the shared 15-slot adventure bag before replacing it with the fixed, non-dismissible storage panel.
- [ ] Verify added cell size matches the six native prefab cells at all ring tiers.
- [ ] Verify the panel opens above the main character page, with its bottom edge clear of the page.
- [ ] Verify header dragging moves the whole panel and clicks/scrolling on the background/list do not drag it.
- [ ] Measure character-window open/tab-switch time and item-pick responsiveness with the equipped Storage Ring UI open.

**Deliverable:** each character's inventory follows only their own equipped ring and preserves occupied overflow cells, without doing repeated layout work on ordinary item updates.

---

## Iteration 5 — Build, integration testing and hardening

**Goal:** turn the source prototype into a stable playable build.

### 5.1 Build and load
- [x] Add GitHub Actions validation for Lua capacity tests, mod metadata JSON and item XML parsing.
- [ ] Confirm the GitHub Actions validation workflow passes on the default branch.
- [ ] Build Release with .NET Framework 3.5 targeting pack and local ModLoaderLite Harmony DLL.
- [ ] Confirm output assembly is placed at `Mod/Assemblies/AdventureStorageRings.dll`.
- [ ] Install the contents of `Mod/` into a clean ACS mod directory.
- [ ] Confirm load order and successful Lua bootstrap.
- [ ] Confirm all Harmony targets patch and no target is silently skipped.
- [ ] Confirm deletion transpiler reports exactly one expected replacement.
- [ ] Resolve XML, Lua, loader and C# errors.

### 5.2 Functional test matrix
- [ ] Stage-1 craft: recipe visibility, ingredients, time, output and item properties.
- [ ] Stage-2 craft: success, failure, tier, quality, material/provenance and combat-artifact suppression.
- [ ] Unrelated artifact craft regression test.
- [ ] Equip/replace/unequip on home map.
- [ ] Multiple characters with different ring tiers and independent inventories.
- [ ] Adventure entry and exit with/without rings.
- [ ] Character inventory pickup at capacity and after capacity reduction.
- [ ] Overflow item visibility, removal, save and reload.
- [ ] UI refresh after equip/unequip and map transitions.
- [ ] Test copied saves only; record reproducible bugs and logs.

### 5.3 Hardening
- [ ] Add defensive handling for missing Defs, failed reflection calls and incompatible method signatures.
- [ ] Ensure failed patch installation is visible in logs and does not corrupt vanilla gameplay.
- [ ] Review re-entrant bag operations and exceptions during temporary array substitution.
- [ ] Check memory/performance impact of array resizing and UI refresh.
- [ ] Confirm compatibility with the intended loader stack.

**Deliverable:** a compiled, installed and tested playable build with a completed regression checklist.

---

## Iteration 6 — Polish, release and maintenance

**Goal:** finish presentation and prepare distribution.

- [ ] Add ring/base icons and any required textures.
- [ ] Add localization and polished item descriptions/tooltips.
- [ ] Finalize Stage-1 material/work balance with the owner.
- [ ] Set a release version and update mod metadata.
- [ ] Add installation and compatibility notes.
- [ ] Choose and add a license only with owner approval.
- [ ] Create a tagged release with the built mod package.
- [ ] Document known incompatibilities and supported ACS/loader versions.
- [ ] Maintain CONTEXT.md and this roadmap for future agents.

**Deliverable:** release-ready Adventure Storage Rings mod.

---

## Current blockers and next actions

1. **Build environment:** obtain MSBuild/.NET Framework 3.5 targeting pack and ModLoaderLite 4.1 `0Harmony.dll`; then compile.
2. **Game validation:** test on ACS 1.268 using a copied save.
3. **XML recipe:** validate `HandWorkTable`, material selection and the provisional `MetalBlock` cost.
4. **Patch correctness:** especially confirm expanded `AddBagThing` bookkeeping, artifact conversion lifecycle, equipment UI binding, and the deletion transpiler against runtime behavior.
5. **Balance and visuals:** owner decisions and custom assets remain open.

Do not mark an item complete solely because source code exists. Mark runtime acceptance criteria complete only after the corresponding in-game test has passed.
