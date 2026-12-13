# Project Context — ACS Adventure Storage Rings

This is the working context for coding agents. Read it before browsing the repository or making changes. Update it after every material change.

## 1. Project identity and status

- **Game:** Amazing Cultivation Simulator (ACS).
- **Mod:** Adventure Storage Rings.
- **Repository:** https://github.com/Arctomachine/ACS-AdventureStorageRings
- **Status:** Initial implementation scaffold committed. ACS runtime behavior is not yet integrated or game-tested.
- **Committed implementation:** `Mod/Info.json`, draft item ThingDefs, Lua capacity helper, tier test script, and DEVELOPMENT_SETUP.md.
- **Validation so far:** capacity values independently checked against the 12 expected results; XML parsed as well-formed. No Lua interpreter or ACS installation is available in this environment, so Lua execution, game XML loading, and in-game behavior remain unverified.
- **Approved plan:** seven iterations, detailed in ROADMAP.md. Keep its task checkboxes/status current as work proceeds.
- **Implementation preference:** native ACS XML/Lua where possible; use Harmony through a supported loader only where native extension points are insufficient.
- **Agent rule:** read this file before exploring the repository; update it after each material change.

## 2. Functional specification

### Ring concept

- A character equips one finished storage ring in a dedicated special storage-ring slot.
- The ring grants additional storage slots to that character's adventure/RPG-map inventory only. It has no storage effect outside adventure maps.
- The ring is a non-combat item. It must not be a normal combat artifact and must not occupy a combat artifact slot.
- The equipped ring and capacity belong to the individual character, not the selected character, party leader or shared party.

### Two-stage crafting (owner-approved)

1. **Stage 1 — Storage Ring Base:** craft an ordinary item at the normal home/sect crafting table. It has normal item properties: tier, quality, material and other modifiers are governed by the base game's ordinary item-crafting system. It is not yet a functional storage ring and grants no storage.
2. **Stage 2 — Artifact crafting:** use the game's existing **Craft → Artifact** workflow at the Sect Crafting Table with the ring base as input. Reuse normal artifact-crafting success, tier and quality calculations, including relevant crafter properties and bonuses.
3. **Custom output:** instead of a normal combat-artifact result, produce a finished, non-combat Storage Ring. The final ring should retain the tier and quality achieved by the normal artifact-crafting process. The output conversion must only affect this mod's ring-base input; all unrelated artifact crafts must remain vanilla.
4. **Activation:** only the finished Storage Ring has the dedicated equip behavior and adventure storage effect. The unfinished base item is just a crafting ingredient.

**Implementation hypothesis:** a narrow Harmony patch around artifact-crafting completion/output is likely needed to substitute the custom non-combat Storage Ring for the normal artifact result, while preserving the game-calculated result and normal failure/success behavior. Exact hook and data transfer are unverified until inspected in the target assemblies. Do not invent method names or patch points.

### Storage capacity

The updated owner-specified formula is:

`y = 2 * 32^((x - 1) / 11)`

- `x` is the final ring's artifact tier, integer 1–12.
- `y` is the number of **bonus** storage slots.
- Interpret the result by nearest-integer rounding, with .5 rounded upward (`floor(y + 0.5)`).
- The documented vanilla adventure bag baseline is 6 slots. Total available slots should be vanilla capacity plus ring bonus, after confirming the baseline in the actual game build.
- The final artifact/ring tier controls capacity. Stage-1 base-item tier is an input to normal artifact crafting, not the direct capacity key.
- Quality is inherited from / calculated through normal crafting and should be retained on the final ring. Quality does not currently change storage capacity; capacity is tier-based unless the owner changes this requirement.

| Final tier | Formula result | Bonus slots | Total if vanilla baseline is 6 |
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

## 3. Research findings (web research, 13 Dec 2026)

### Native modding

- The ACS modding guide describes the main install folders: game assemblies/assets under `Amazing Cultivation Simulator_Data`, local mods under `Mods`, Lua under `Scripts`, and definitions under `Settings`.
- XML `ThingDef` supports item definitions, an `Equip` data block, and production-related fields. `ProduceMode` includes `ProduceBuildings` for attaching products to buildings. Exact tags and crafting examples must still be validated against working in-game mod examples and the target game version.
- Adventure/RPG maps use the RPG map/world system. The map-making reference demonstrates map/world Lua registration and entry via `RPGMapMgr`.
- ACS mod documentation recommends targeted inspection of `Assembly-CSharp.dll` and `Assembly-CSharp-firstpass.dll` using dnSpy or an equivalent decompiler when APIs are not exposed in text resources.

### Ordinary item crafting and artifact crafting

- The community Artifact Crafting reference describes the existing Sect Crafting Table `Craft → Artifact` workflow. It accepts a broad range of ordinary items as the base, infuses the item with the cultivator's Qi, and has normal success/failure behavior.
- Normal artifact tier depends on base-item properties / Qi and artifact-crafting tier bonus, including mental state and randomness. Regular crafted artifacts are capped at Tier 12.
- Artifact quality may inherit the base item's quality and can receive an additional quality bonus from the artifact crafter's relevant properties and product-quality calculation.
- The wiki identifies game methods such as `XiaoWorld.Thing.InheritDataFromMade()` and `XiaoWorld.ItemThing.SetArtData()` in the tier/crafting references. Treat these as search leads only; verify their presence/signatures in the installed game assemblies.
- Existing XML documentation distinguishes `FabaoItemData` for Legacy Artifact activation conditions/special abilities from normal item `Equip` data. Do not assume defining `FabaoItemData` automatically creates a non-combat product from ordinary artifact crafting.
- These documented mechanics make the requested two-stage design conceptually compatible with ACS. The critical unverified piece is substituting a finished custom non-combat ring for the vanilla combat-artifact output without bypassing the game's calculation or altering unrelated crafts.

### Adventure bag behavior

- The community reference and a current Nexus mod describe vanilla adventure-map bag capacity as 6 slots.
- Nexus mod **Adventure Map - Extra** (uploaded/updated 31 Oct 2026) advertises 21 adventure-map bag slots instead of 6, alongside other adventure-map changes. It requires SpiritVein Loader and Mod Menu.
- This demonstrates that bag capacity can be extended in a released mod, but does **not** establish that the same hook supports per-character dynamic capacity. Do not copy its source or assets; use it only as a behavioral reference.

### Harmony and loader options

- The ACS Harmony guide describes game patching with Harmony and documents both ModLoaderLite integration and custom Lua-driven assembly loading. Its documented example targets .NET Framework 3.5 / Unity 3.5; verify the target game runtime before creating a project.
- **SpiritVein Loader 1.2** (Nexus page last updated 21 Nov 2026) is based on ModLoaderLite but runs alongside it as a separate loader. Its published description says it provides a `SpiritVein.json` manifest, load-order rules, bundled Harmony 2.2.1, per-save data storage, patch diagnostics, and independent patch failure handling.
- SpiritVein is the leading candidate for new C# patches, subject to inspecting its installed README, manifest format, API and runtime. Existing ModLoaderLite mods should remain usable with both loaders enabled, according to its published description.
- Do not assume ModLoaderLite and SpiritVein have identical APIs or patch semantics.

### Current technical assessment

- XML can likely define the stage-1 ordinary ring-base item and its home-map recipe. Validate the exact definition and production syntax against working examples in the target game.
- Native artifact crafting may already accept the base item because it is an ordinary item. Verify filters / eligibility in the installed game.
- The custom non-combat final output is not demonstrated by XML/Lua documentation. Plan on a narrow Harmony patch that identifies our base item and substitutes the final ring while copying the artifact-crafting result (tier, quality, and any relevant properties). This is a hypothesis pending assembly inspection.
- A dedicated character equipment slot and dynamic per-character adventure inventory capacity also appear to require code-level integration unless native hooks are found.
- Exact bag data structures, capacity methods, UI slot-count methods, character identity/persistence hooks, artifact completion hooks and overflow behavior remain unknown.
- The current minimal ThingDefs use the documented `ThingDef Type="Item"`, `Item/Kind`, `Item/Lable`, and `Item/NotRandom` fields. They are draft definitions and have not yet been parsed by the game. No production recipe has been added because the public guide does not provide a complete, validated `BeMade`/craft-recipe example.
- The initial `Info.json` uses `GameVersion: 1.177` from the community guide's sample; verify or replace this value for the actual target game build before release.
- The pure Lua capacity module is implemented at `Mod/Scripts/AdventureStorageRings/Capacity.lua`. Its tier outputs are independently validated, but the game has not yet been used to load or execute it.

## 4. Architecture hypothesis (not proven)

Keep data/content and runtime behavior separate:

1. **XML content:** define a normal stage-1 Storage Ring Base, its ordinary crafting recipe, and the final non-combat Storage Ring item definition if supported.
2. **Native Lua:** use for initialization and glue where public ACS Lua APIs expose stable hooks.
3. **Artifact output patch:** narrowly detect artifact crafting with Storage Ring Base as input, let vanilla calculations run, then convert the result into the custom Storage Ring while retaining final tier/quality. Do not alter unrelated artifacts.
4. **Equipment patch:** add the dedicated special ring slot and equip/unequip behavior, or use an existing item/equipment registration pathway if one is proven to provide the required dedicated slot.
5. **Adventure inventory patch:** resolve the character's equipped ring and calculate bonus slots using the final ring tier; apply only in the adventure-map context.
6. **Persistence:** keep ring equipment associated with the correct character across map transitions and save/load. Prefer native character/save fields; evaluate SpiritVein per-save storage only if needed.
7. **Inventory safety:** never delete, drop or silently overwrite carried items when the ring is removed, downgraded or replaced. Decide and test a safe overflow policy before implementing capacity reduction.

Confirm every hook against actual game assemblies and runtime tests before relying on it.

## 5. Decisions and remaining owner input

Owner-approved decisions:
- Use the revised 2-to-64 bonus-slot curve.
- Slots are bonuses on top of vanilla adventure bag capacity (documented baseline six; verify in-game).
- Use a two-stage craft: normal item crafting creates a non-functional base; standard Artifact Crafting creates a functional non-combat ring.
- Preserve normal item-crafting tier/quality on the base, and normal artifact-crafting tier/quality/success calculations on the final ring.
- Only finished rings provide storage and can be equipped.
- Use seven implementation iterations from ROADMAP.md.
- The first-pass capacity helper and the draft item ThingDefs have been committed; this is scaffolding, not a feature-complete mod.

Still open:
- Final material costs, recipes, and which production building makes the base ring.
- Exact source/API version and supported ACS build.
- Overflow behavior if storage capacity is reduced while items are present. Safe default proposal: existing items remain accessible; block further collection into the excess area until the bag returns within capacity, without deleting items.
- Official loader dependency: SpiritVein only, ModLoaderLite only, or a dual-compatible package. SpiritVein is the current leading candidate pending technical validation.
- Whether final ring quality has any cosmetic/UI meaning beyond preserving standard quality; it does not currently alter capacity.
- License.

Use sensible temporary assumptions only for isolated prototypes and label them.

## 6. Suggested validation cases

### Stage 1 — ordinary base crafting
- Base item appears in the normal crafting UI and can be crafted at the intended home-map table.
- Base item receives normal tier, quality, material and maker-dependent properties.
- Base item has no equip/storage functionality.
- Ingredients, output count and production building are correct.

### Stage 2 — artifact crafting
- Base item is accepted by the normal `Craft → Artifact` workflow.
- Normal artifact crafting success/failure behavior is preserved.
- Final ring tier and quality match the game's calculation result for the input and crafter.
- Result is the custom non-combat Storage Ring, not an ordinary fighting artifact.
- Result cannot be used as a combat artifact and does not occupy a combat artifact slot.
- Artifact crafting for every unrelated input remains unchanged.
- Failed crafting handles the base item exactly as the vanilla process does.

### Equipment and storage
- Ring equips and unequips in the intended dedicated slot.
- Equipment follows the correct character, not the selected character or party leader.
- Capacity uses final ring tier and follows the rounded table above.
- Bonus capacity applies only in adventure maps and stacks on the verified vanilla baseline.
- Characters without rings retain vanilla capacity.
- Party members can each have different ring tiers.
- Save/load and home-map ↔ adventure-map transitions preserve ring state.
- Full-bag collection works without losing items.
- Unequipping/replacing a ring while above the new capacity follows the agreed overflow policy.

### Compatibility and release
- Mod startup, loader diagnostics and compatibility with common ModLoaderLite mods are checked.
- Test against a clean installation and a backed-up test save.
- No installed game files are modified.

## 7. Reference material

- ACS modding guide: https://github.com/iguanacore/acs-modding-guide-iguana
- Guide overview / mod folder layout: https://github.com/iguanacore/acs-modding-guide-iguana/blob/main/Readme.md
- ThingDef and item reference: https://github.com/iguanacore/acs-modding-guide-iguana/blob/main/information/Things%28ThingDef%29.md
- Harmony patching guide: https://github.com/iguanacore/acs-modding-guide-iguana/blob/main/information/Harmony_Patching.md
- ACS map-making / RPG-world guide: https://github.com/iguanacore/acs-modding-guide-iguana/blob/main/information/translated_resources/Map_Making.md
- Artifact Crafting mechanics: https://amazing-cultivation-simulator.fandom.com/wiki/Artifact_Crafting
- Artifact tier reference: https://amazing-cultivation-simulator.fandom.com/wiki/Tier
- Item quality reference: https://amazing-cultivation-simulator.fandom.com/wiki/Quality
- SpiritVein Loader: https://www.nexusmods.com/amazingcultivationsimulator/mods/46
- Adventure Map - Extra: https://www.nexusmods.com/amazingcultivationsimulator/mods/49

## 8. Agent workflow rules

- Read this file before exploring the repository.
- Prefer targeted inspection over whole-repository scans.
- Verify API and game-version assumptions against installed assemblies and test environment.
- Keep XML/Lua as the default content layer; add C# patches only where required.
- Do not copy proprietary assets or another mod's source code without permission.
- After every material change, update this file with the current state, architecture, decisions, dependencies, tests and remaining risks.
- Keep README.md as the user-facing overview; keep ROADMAP.md as the approved executable project plan.
- Update ROADMAP.md checkboxes/status as iterations progress.
- Before implementing game hooks, obtain the exact target `Assembly-CSharp.dll`, `Assembly-CSharp-firstpass.dll`, relevant `Mods/Example` item/recipe XML, and SpiritVein Loader 1.2 documentation/source as described in DEVELOPMENT_SETUP.md.
