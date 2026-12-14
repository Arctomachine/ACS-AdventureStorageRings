# Roadmap — Adventure Storage Rings

This is the approved implementation plan. Work through the iterations in order unless a dependency or technical discovery requires a documented change. Before coding, read [CONTEXT.md](CONTEXT.md). After each material change, update CONTEXT.md and keep the status/checklists in this file current.

**Implementation update (14 Dec 2026):** The user supplied ACS 1.268's `Assembly-CSharp.dll`. The main artifact-crafting, equipment and adventure-bag methods have been inspected. The repository now contains the ACS mod skeleton, two item definitions, a provisional normal-crafting recipe, Lua capacity tests, a .NET Framework 3.5 Harmony project, and source patches for artifact output conversion, a persistent custom equipment slot, shared party capacity and safe overflow visibility. The source has **not** been compiled or run inside ACS in this environment. See CONTEXT.md and BUILDING.md for exact findings, known uncertainties and local validation steps.

## Product specification

### Player-facing flow

1. On the home/sect map, craft a **Storage Ring Base** at the normal crafting table, using the ordinary item-crafting workflow. It is an unfinished, non-functional item. Its tier, quality, material and other applicable properties follow the game's normal item-crafting rules.
2. At the Sect Crafting Table, use the normal **Craft → Artifact** operation on the base. The mod must reuse the game's artifact crafting success, tier and quality calculations, including the relevant crafter properties and bonuses.
3. On success, the game produces the mod's finished **Storage Ring**, not a normal combat artifact. Only this finished result is equippable and grants storage.
4. Equip one finished ring on a character in the dedicated storage-ring slot. On adventure/RPG maps only, that character receives bonus bag slots according to the final ring tier.

The mod must not change artifact crafting for unrelated items. A failed stage-2 attempt should follow vanilla artifact-crafting failure semantics unless investigation establishes that a narrowly scoped alternative is essential.

### Capacity curve

The ring grants bonus slots using:

`y = 2 * 32^((x - 1) / 11)`

- `x` = final ring/artifact tier, integer 1–12.
- Round to nearest integer, with .5 rounded upward: `floor(y + 0.5)`.
- Baseline adventure inventory is expected to be 6 slots; verify this in the target game version. Total capacity is baseline plus the ring's bonus.
- Capacity is tier-based. Preserve final quality, but do not use quality as a capacity multiplier unless the product owner changes the specification.

| Final tier | Formula result | Bonus slots | Total if baseline is 6 |
|---:|---:|---:|---:|
| T1 | 2.00 | 2 | 8 |
| T2 | 2.74 | 3 | 9 |
| T3 | 3.76 | 4 | 10 |
| T4 | 5.15 | 5 | 11 |
| T5 | 7.05 | 7 | 13 |
| T6 | 9.66 | 10 | 16 |
| T7 | 13.24 | 13 | 19 |
| T8 | 18.15 | 18 | 24 |
| T9 | 24.87 | 25 | 31 |
| T10 | 34.08 | 34 | 40 |
| T11 | 46.70 | 47 | 53 |
| T12 | 64.00 | 64 | 70 |

---

## Iteration 0 — Technical investigation and proof of feasibility

**Goal:** verify the actual extension points before choosing an architecture or implementing the crafting/equipment pipeline.

### 0.1 Establish the test environment
- [x] Record the exact ACS game version/build: ACS 1.268 (owner-provided).
- [x] Identify the relevant ACS mod structure and managed assembly location from the ACS guide and supplied 1.268 assembly. Actual local installation paths still need to be set in BUILDING.md.
- [ ] Create a separate test profile/save and back up any save used during development.
- [ ] Record the existing loader environment (ModLoaderLite, SpiritVein, Mod Menu, and other Harmony mods).
- [ ] Obtain the local ModLoaderLite 4.1 `0Harmony.dll` for the build environment; it must remain local and should not be committed.

### 0.2 Verify ordinary item crafting
- [ ] Inspect existing vanilla and modded XML definitions for normal craftable items.
- [ ] Identify the minimal valid `ThingDef` structure for an ordinary item.
- [ ] Identify how normal crafting recipes select the building, ingredients, material and output.
- [ ] Identify how the game assigns/derives item tier, quality and material-dependent properties during ordinary crafting.
- [ ] Determine whether one Storage Ring Base definition can use the normal material-selection workflow or whether multiple base definitions are required.
- [ ] Prototype a temporary test item and verify it appears in the intended crafting UI and receives normal item properties.

### 0.3 Trace the Artifact Crafting pipeline
- [x] Inspect the `Craft → Artifact` pipeline in the supplied assembly; the exact input method and completion flow were identified. In-game input eligibility still needs validation.
- [ ] Inspect the artifact-crafting job/recipe creation path, including input consumption and success/failure handling.
- [x] Locate the vanilla artifact calculation flow in `ToilRefining.MakeFaBao(bool)` before `ThingMgr.AddFaBao(...)`.
- [x] Identify `ThingMgr.AddFaBao(...)` output creation and the subsequent naming, flag, ability and map-drop steps in `MakeFaBao`.
- [ ] Determine which properties are stored on the finished item and which are stored in artifact-specific data.
- [ ] Verify whether the Storage Ring Base can enter this workflow without being classified as a combat artifact beforehand.
- [ ] Identify a narrow Harmony interception point that can distinguish the mod's input item, preserve vanilla calculations, and substitute the custom non-combat Storage Ring output.
- [ ] Verify that unrelated artifact crafts can remain completely unchanged.
- [ ] Build a minimal proof of concept: craft one base item, artifact-craft it, and obtain a custom non-combat item carrying the calculated final tier and quality.
- [ ] Verify the vanilla failure path remains intact and does not accidentally create a ring.

**Important design constraint:** do not assume that XML `FabaoItemData` creates a non-combat artifact type. Inspect actual item/artifact classes and the output-generation pipeline. Do not copy source or assets from other mods.

### 0.4 Verify equipment and adventure inventory
- [ ] Inspect character equipment slots, UI construction, equip validation and unequip behavior.
- [ ] Determine whether ACS supports registering an extra equipment slot through XML/Lua or whether code/UI patching is required.
- [x] Trace `RPGMapMgr.bags`, `PickBagThing`, `AddBagThing`, `DeleBagThing`, `SerializeBag`, `DeserializeBag`, `BagUpdate`, and `Wnd_RPGMapBags.Uplist` in the supplied assembly.
- [ ] Identify how the current adventure map and the owning character are resolved.
- [x] Identify `NpcEquipData.GetSaveData` / `AfterLoad` serialization of the complete equipment dictionary, including custom keys.
- [ ] Determine how the game behaves when capacity decreases while slots are occupied.
- [ ] Confirm the vanilla adventure-bag baseline in the actual target build.

### 0.5 Select the loader and architecture
- [ ] Inspect SpiritVein Loader's installed documentation, manifest schema, Harmony version and target runtime.
- [ ] Compare the required patch functionality with the documented ModLoaderLite integration path.
- [x] Select ModLoaderLite 4.1 as the current Harmony provider, matching the documented ACS Lua assembly-loading path. Revisit only if local compatibility testing identifies a blocker.
- [ ] Record patch targets, data ownership, save-persistence strategy and known risks in CONTEXT.md.

**Deliverable:** a written API map and a working spike proving that the artifact-crafting output can become a non-combat ring without changing unrelated artifact crafts. If this exact design is impossible, document the closest compatible alternative and seek owner approval before changing the player-facing workflow.

**Acceptance criteria:**
- [ ] Every required game method/class is identified from the actual target assemblies; no guessed patch target remains in the proposed design.
- [ ] Stage-1 ordinary crafting works in a test item.
- [ ] Stage-2 custom output is proven, or a concrete blocker and alternative are documented.
- [ ] Dedicated equipment slot and adventure-capacity implementation paths are understood.
- [ ] Loader choice and target game build are documented.

---

## Iteration 1 — Mod foundation and Stage-1 Storage Ring Base

**Goal:** create a clean mod project and add the unfinished base item using normal item crafting.

### 1.1 Create the mod skeleton
- [x] Add the initial ACS `Info.json` with a unique internal mod ID, display name, author metadata and version (GameVersion still provisional).
- [x] Create the initial `Settings/ThingDef` and `Scripts/AdventureStorageRings` paths, following the game's directory conventions.
- [ ] Create the source project for Harmony patches only if Iteration 0 confirms they are required.
- [ ] Add the selected loader manifest/configuration and dependency metadata.
- [x] Add the root `Scripts/main.lua` entry point; it uses the same `ModsMgr.FindMod` and `loadstring or load` pattern as the owner's existing working ACS Lua mod.
- [ ] Keep source, generated assemblies and game-install files separate; never modify installed game files.
- [ ] Document local build and test setup.

### 1.2 Define the base item
- [x] Add a first-pass ordinary, non-functional Storage Ring Base ThingDef using documented `ThingDef` / `Item` fields. ACS load validation remains pending.
- [ ] Give it a unique internal name, display name, description, icon placeholder and appropriate item category.
- [ ] Ensure it is not equipable and has no storage effect.
- [ ] Ensure it can be selected as an input to normal Artifact Crafting.
- [ ] Preserve normal material, tier, quality and other supported item properties.
- [ ] Add localization entries using the project's chosen language structure.

### 1.3 Add the Stage-1 recipe
- [x] Add a provisional `BeMade` / `ProduceMode` recipe for the handcraft station. The internal building Def name and balance values remain provisional pending local 1.268 XML validation.
- [ ] Select an initial ingredient list and cost for testing; keep balance values clearly marked as provisional until approved.
- [ ] Verify normal material selection and crafting-quality behavior.
- [ ] Verify the output quantity and that the base item can be moved, stored and selected as a crafting input.
- [ ] Confirm the base item grants no inventory slots and cannot be equipped.

**Deliverable:** a loadable mod containing one craftable Storage Ring Base and a verified Stage-1 recipe.

**Acceptance criteria:**
- [ ] Mod loads without errors.
- [ ] Base item can be crafted at the intended table.
- [ ] Its tier/quality/material behavior matches the ordinary crafting system.
- [ ] It is inert: no equipment slot and no storage effect.

---

## Iteration 2 — Stage-2 Artifact Crafting and custom non-combat output

**Goal:** reuse the vanilla Artifact Crafting experience and calculations but produce the mod's own finished Storage Ring.

### 2.1 Define the finished item
- [x] Add a first-pass finished Storage Ring ThingDef as an equipment-category item with no combat-artifact data. ACS load validation remains pending.
- [ ] Choose its final item category and metadata so it cannot be selected, equipped or used as a combat artifact.
- [ ] Add the ring's finished icon, name and description.
- [ ] Add metadata needed to identify the final tier and quality reliably.
- [ ] Keep unfinished base and finished ring definitions distinct.

### 2.2 Integrate with vanilla Artifact Crafting
- [ ] Register/allow the Storage Ring Base in the existing `Craft → Artifact` workflow using the least invasive supported method.
- [ ] Verify the game applies its normal artifact-crafting success chance, failure behavior, tier calculations and quality calculations.
- [x] Add a Harmony postfix to the exact `ThingMgr.AddFaBao(ItemThing, g_emItemLable, float, float, float, bool)` signature; it only converts output whose input Def is `ASR_StorageRingBase`. Compilation and in-game validation pending.
- [ ] Detect only the Storage Ring Base input.
- [ ] Allow the vanilla calculation to complete; do not reproduce the game's formulas in a separate implementation unless the verified hook makes this unavoidable.
- [ ] Substitute the custom Storage Ring for the normal combat-artifact output.
- [ ] Transfer the final artifact tier and quality to the Storage Ring, plus any relevant material/element/provenance fields required for display or persistence.
- [ ] Preserve normal ingredient consumption and output spawning semantics.
- [ ] Ensure failure produces no functional Storage Ring and follows vanilla failure behavior.
- [ ] Ensure all unrelated items still produce their normal vanilla artifacts.

### 2.3 Validate the transformation
- [ ] Test low-tier and high-tier base items.
- [ ] Test low and high base quality.
- [ ] Test different artifact-crafting skill/bonus and mental-state conditions.
- [ ] Test successful and failed artifact-crafting outcomes.
- [ ] Compare the custom output tier/quality with a normal artifact crafted from equivalent inputs and crafter conditions.
- [ ] Confirm final Storage Ring cannot attack, be assigned to a combat artifact slot or receive unintended combat behavior.

**Deliverable:** a working two-stage pipeline that creates a finished non-combat Storage Ring using vanilla Artifact Crafting calculations.

**Acceptance criteria:**
- [ ] A base ring crafted in Stage 1 can be artifact-crafted in Stage 2.
- [ ] The output is a finished Storage Ring, not a combat artifact.
- [ ] Final tier/quality match the normal artifact-crafting result.
- [ ] Vanilla success/failure behavior is preserved.
- [ ] Other artifact crafting is unchanged.

---

## Iteration 3 — Dedicated equipment slot and character persistence

**Goal:** let each character equip one finished Storage Ring independently.

### 3.1 Implement the dedicated slot
- [x] Add a Harmony patch that creates a Storage Ring UI button in `Panel_Equpt`, using the native event handler and enum slot value 3001. UI placement testing pending.
- [ ] Restrict the slot to finished Storage Ring items only.
- [ ] Prevent unfinished bases and ordinary combat artifacts from being equipped there.
- [ ] Enforce one ring per character.
- [ ] Implement equip, replace and unequip behavior.
- [ ] Show the equipped ring's tier and quality in its tooltip/details.

### 3.2 Associate the ring with the correct character
- [x] Use the native `NpcEquipData.m_mapEquips` dictionary and its existing `GetSaveData` / `AfterLoad` serialization. Save/load runtime tests pending.
- [ ] Avoid relying on currently selected character, party leader or transient UI state.
- [ ] Ensure multiple party members may equip different ring tiers.
- [ ] Restore the relationship on save/load and after party/map transitions.
- [ ] If external per-save storage is required, use the selected loader's documented API and validate it with a test save.

### 3.3 Test equipment lifecycle
- [ ] Equip and unequip on the home map.
- [ ] Replace one ring with another.
- [ ] Transfer a ring between characters.
- [ ] Test rings owned by different party members.
- [ ] Save/load with rings equipped.
- [ ] Test mod disable/re-enable behavior and document any persistence limitations.

**Deliverable:** one dedicated storage-ring slot per character with reliable persistence.

**Acceptance criteria:**
- [ ] Only finished rings fit the slot.
- [ ] At most one ring is equipped per character.
- [ ] Ring ownership remains attached to the correct character through save/load and map transitions.
- [ ] Party members can equip different rings simultaneously.

---

## Iteration 4 — Adventure inventory capacity integration

**Goal:** apply the finished ring's bonus slots to its owner in adventure maps only.

### 4.1 Centralize the capacity model
- [x] Implement one Lua function that maps final ring tier 1–12 to the rounded bonus-slot table in this roadmap (calculation helper only; not connected to game inventory yet).
- [x] Use integer rounding equivalent to `floor(y + 0.5)`.
- [ ] Read the tier from the finished Storage Ring, not the Stage-1 base.
- [x] Determine and document the ACS 1.268 baseline as 15 slots.
- [ ] Calculate total capacity as vanilla baseline plus ring bonus.
- [ ] Define safe behavior for missing/invalid ring tier metadata (fall back to vanilla capacity and log a diagnostic).

### 4.2 Patch the inventory system
- [x] Add source patches for expedition entry capacity, `PickBagThing` active bounds and `AddBagThing` extra indexes. Runtime testing pending.
- [x] Add a `Wnd_RPGMapBags.Uplist()` postfix that updates the list count and shows occupied overflow indexes. Runtime testing pending.
- [ ] Patch full-inventory and item-collection checks so visible capacity and collection limits agree.
- [ ] Apply the bonus only when the character is in the adventure/RPG-map context.
- [ ] Do not change home-map storage, normal inventory or other characters.
- [ ] Verify a party may contain characters with different capacities at the same time.
- [ ] Ensure ring replacement/equip/unequip refreshes the UI and capacity without losing data.

### 4.3 Handle full and reduced capacity safely
- [ ] Test collection while below capacity, exactly at capacity and above capacity.
- [x] Implement source behavior that keeps the bag array from shrinking, allows occupied overflow slots to remain visible/removable, and restricts new collection to active capacity. Runtime testing pending.
- [ ] Preferred policy: preserve every existing item and keep it accessible; block further collection into excess slots until the inventory returns within the active capacity. Do not delete, drop or silently overwrite items.
- [ ] Test ring removal, ring replacement with a lower-tier ring, and character returning to a map where ring capacity is inactive.
- [ ] Ensure no item is lost when a capacity patch refreshes or rebuilds inventory UI.

**Deliverable:** per-character adventure inventory capacity driven by the equipped ring.

**Acceptance criteria:**
- [ ] All T1–T12 bonus values match the table.
- [ ] The bonus applies only to the ring owner in adventure maps.
- [ ] No ring means vanilla capacity.
- [ ] UI, collection and data-layer capacity agree.
- [ ] Existing items remain safe when capacity shrinks.

---

## Iteration 5 — Progression, balance and end-to-end testing

**Goal:** refine crafting balance and test the complete loop.

### 5.1 Finalize crafting progression
- [ ] Decide whether the base uses material choices, multiple base recipes or another normal item-crafting pattern to express tier progression.
- [ ] Finalize Stage-1 ingredients, production building, work/craft cost, output count and unlock requirements.
- [ ] Finalize whether additional ring-base variants are needed; do not create 12 separate base items unless the vanilla item system or balance design requires them.
- [ ] Confirm Stage-2 artifact-crafting inputs/costs remain consistent with vanilla unless an approved balance change is requested.
- [ ] Confirm final ring tier is determined by the vanilla artifact-crafting result and capacity follows that final tier.
- [ ] Review names, descriptions, icons and localization for base and finished items.
- [ ] Document any intentional restrictions (for example, minimum base tier or item eligibility).

### 5.2 Regression and save testing
- [ ] Test the complete two-stage workflow from raw ingredients to equipped ring.
- [ ] Test low/high material tiers and low/high item quality.
- [ ] Test artifact crafting with different skill, quality bonus, grade bonus and mental states.
- [ ] Test failure chance and ingredient/result behavior.
- [ ] Test all final ring tiers or a deterministic test harness for all 12 capacity values.
- [ ] Test multiple party members with distinct rings.
- [ ] Test entering/exiting adventure maps repeatedly.
- [ ] Test save/load in each state: base crafted, artifact crafting completed, ring equipped, ring removed, party in adventure map.
- [ ] Test full bags, excess carried items and collection overflow.
- [ ] Verify unrelated crafting, artifact crafting, combat artifacts and ordinary equipment remain unchanged.

### 5.3 Compatibility and diagnostics
- [ ] Test with the chosen loader on a clean mod profile.
- [ ] Test compatibility with ModLoaderLite where supported.
- [ ] Test coexistence with common mods that patch artifact crafting, equipment UI or adventure maps.
- [ ] Add clear startup diagnostics and graceful handling when a patch target is missing.
- [ ] Ensure a failed patch does not corrupt saves or prevent the base game from loading.
- [ ] Record known incompatibilities.

**Deliverable:** balanced, regression-tested feature complete mod.

**Acceptance criteria:**
- [ ] Full workflow works from crafting table to functional adventure storage ring.
- [ ] Save/load and map transitions pass.
- [ ] No reproducible inventory loss, corrupted saves or unrelated artifact-crafting changes.
- [ ] Loader/compatibility limitations are documented.

---

## Iteration 6 — Release preparation

**Goal:** produce a clean installable release and maintainable documentation.

### 6.1 Prepare distribution
- [ ] Set the release version and mod metadata.
- [ ] Compile release assemblies using the verified target framework/runtime.
- [ ] Include only required mod files and dependencies.
- [ ] Exclude local paths, debug builds, temporary test content and unrelated source files.
- [ ] Add a changelog and installation/uninstallation instructions.
- [ ] Document required loader(s), load order and restart requirements.

### 6.2 Clean-install verification
- [ ] Install the packaged mod into a clean ACS Mods directory.
- [ ] Install/enable its documented loader dependencies.
- [ ] Start the game and verify no startup errors.
- [ ] Craft a base, artifact-craft a finished ring, equip it and verify adventure capacity.
- [ ] Verify disable/uninstall behavior on a copied test save.
- [ ] Capture screenshots/GIFs only if useful for the release page.

### 6.3 Publish and maintain
- [ ] Update README.md with final features, installation and dependencies.
- [ ] Update CONTEXT.md with final architecture, verified APIs, known limitations and maintenance notes.
- [ ] Update ROADMAP.md with completed status and any deferred work.
- [ ] Tag a GitHub release and attach the package.
- [ ] Publish to the selected distribution platform, if desired by the owner.

**Deliverable:** a versioned, installable release with documentation.

**Acceptance criteria:**
- [ ] Clean installation succeeds.
- [ ] All core acceptance tests pass.
- [ ] Release artifacts and dependencies are documented.
- [ ] Repository documentation reflects the shipped implementation.

---

## Cross-iteration engineering rules

- Read CONTEXT.md before repository exploration or code changes.
- Keep XML/Lua as the default content layer; add C# / Harmony only for proven missing extension points.
- Use targeted assembly and repository inspection. Do not infer game method signatures from names alone.
- Keep the Stage-2 Harmony patch narrowly scoped to the Storage Ring Base input.
- Never alter ordinary artifact crafting output for unrelated items.
- Never edit installed ACS game files.
- Preserve carried items under all capacity changes.
- Test on copied saves; do not use the only copy of a live save.
- Update CONTEXT.md and this roadmap after material work.
- Do not copy other mods' source or assets without permission.

## Current status

- [x] Iteration plan approved by project owner.
- [x] ACS 1.268 Assembly-CSharp.dll inspected and key artifact/equipment/bag methods identified.
- [x] Mod metadata and source project scaffold committed.
- [x] Base and final ring ThingDefs added; in-game XML load validation pending.
- [x] Provisional Stage-1 crafting recipe added; internal building Def name and costs pending local validation.
- [x] Lua and C# capacity calculations added and independently checked against all 12 tier values.
- [x] Harmony source patches added for artifact output, dedicated equipment slot, save/load through native dictionary serialization, shared party bag capacity, and overflow handling.
- [ ] Compile the source project against the .NET Framework 3.5 targeting pack and local ModLoaderLite 0Harmony.dll (no ACS compile-time references are required).
- [ ] Test mod load, crafting, artifact output conversion, equipment UI, save/load and adventure bag behavior in ACS.
- [ ] Iteration 5 — Finalize balance and complete regression/compatibility testing.
- [ ] Iteration 6 — Release preparation.

**Current milestone:** first source implementation committed. This is not yet a playable/release build; compile and in-game verification are required.
