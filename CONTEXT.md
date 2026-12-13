# Project Context — ACS Adventure Storage Rings

This is the working context for coding agents. Read it before browsing the repository or making changes. Update it after every material change.

## 1. Project identity and status

- **Game:** Amazing Cultivation Simulator (ACS).
- **Mod:** Adventure Storage Rings.
- **Repository:** https://github.com/Arctomachine/ACS-AdventureStorageRings
- **Status:** Research and planning. The empty repository has been initialized with this file and README.md. No implementation code or ROADMAP.md exists yet.
- **Implementation preference:** native ACS XML/Lua where possible; use Harmony through a supported loader only where native extension points are insufficient.
- **Important:** do not create ROADMAP.md until the project owner confirms the proposed iteration plan.

## 2. User requirement

Add craftable storage rings to ACS.

- Rings are crafted on the home/sect map.
- A character equips one ring in a dedicated special storage-ring slot.
- While that character is on an adventure/RPG map, the ring provides additional item slots for loot collected there.
- Tier capacity follows `y = 6 * (32 / 3)^((x - 1) / 11)`, where x is integer tier 1–12.
- Exact endpoints: T1 = 6 and T12 = 64.
- Proposed integer slot counts use nearest-whole-number rounding:

  | Tier | Formula result | Proposed capacity |
  |---:|---:|---:|
  | T1 | 6.00 | 6 |
  | T2 | 7.44 | 7 |
  | T3 | 9.23 | 9 |
  | T4 | 11.44 | 11 |
  | T5 | 14.19 | 14 |
  | T6 | 17.60 | 18 |
  | T7 | 21.82 | 22 |
  | T8 | 27.06 | 27 |
  | T9 | 33.56 | 34 |
  | T10 | 41.62 | 42 |
  | T11 | 51.61 | 52 |
  | T12 | 64.00 | 64 |

**Unresolved interpretation:** "extra storage slots" may mean the formula is the bonus added to vanilla capacity, or it may mean total capacity. Current vanilla bag capacity is documented as six. Do not choose one interpretation in code without confirmation.

## 3. Research findings (web research, 13 Dec 2026)

### Native modding

- The ACS modding guide describes the main install folders: game assemblies/assets under `Amazing Cultivation Simulator_Data`, local mods under `Mods`, Lua under `Scripts`, and definitions under `Settings`.
- XML `ThingDef` supports item definitions, an `Equip` data block, and production-related fields. `ProduceMode` includes `ProduceBuildings` for attaching products to buildings. Exact tags and crafting examples must still be validated against working in-game mod examples and the target game version.
- Adventure/RPG maps use the RPG map/world system. The map-making reference demonstrates map/world Lua registration and entry via `RPGMapMgr`.
- ACS mod documentation recommends targeted inspection of `Assembly-CSharp.dll` and `Assembly-CSharp-firstpass.dll` using dnSpy or an equivalent decompiler when APIs are not exposed in text resources.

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

- XML can likely define the ring items and home-map recipes, subject to confirming valid definitions.
- The dedicated special equipment slot and per-character capacity behavior have not been proven achievable through XML or Lua alone.
- Plan on a Harmony patch for the slot / UI integration and dynamic bag capacity unless assembly inspection reveals a native hook. Treat this as a hypothesis, not a confirmed implementation detail.
- Exact bag data structures, capacity methods, UI slot-count methods, character identity/persistence hooks and overflow behavior remain unknown.

## 4. Initial implementation hypothesis (not proven)

Keep data/content and runtime behavior separate:

1. **XML content:** define T1–T12 ring items, display names/descriptions, tier metadata and home-map crafting recipes.
2. **Lua integration:** use native Lua for initialization and integration where the public ACS API exposes stable hooks.
3. **Runtime patch:** use Harmony only for missing functionality, likely the dedicated slot/equip UI and per-character adventure inventory capacity.
4. **Capacity:** resolve the character's equipped ring tier and apply its capacity only in the intended adventure-map context. Do not conflate capacity with bonus slots until confirmed.
5. **Persistence:** keep ring equipment associated with the correct character across map transitions and save/load. Prefer native character/save fields; evaluate SpiritVein per-save storage only if needed.
6. **Inventory safety:** never delete, drop or silently overwrite carried items when the ring is removed, downgraded or replaced. Decide and test a safe overflow policy before implementing capacity reduction.

Confirm every hook against actual game assemblies and runtime tests before relying on it.

## 5. Open design decisions

Do not silently decide these for the owner:

- Do 6–64 mean **bonus slots** or **total bag capacity**?
- Is exactly one ring allowed per character?
- Must there be a new visible equip slot, or can an existing accessory slot be repurposed?
- Are tiers made via 12 independent recipes, sequential upgrades, or both?
- Which materials, buildings, costs and unlock requirements should recipes use?
- What happens when a ring is unequipped/replaced and the character has more items than the new capacity?
- Confirm that the ring has no effect outside adventure maps.
- Which ACS game build is the release target?
- Official dependency: SpiritVein only, ModLoaderLite only, or a dual-compatible package?
- Which license should be used?

Temporary assumptions may be used for isolated prototypes only when explicitly labelled.

## 6. Suggested validation cases

- All 12 ring tiers can be crafted through the agreed home-map recipes.
- Ring equips and unequips in the intended slot.
- Equipment follows the correct character, not the selected character or party leader.
- Capacity is correct for every tier and applies only in adventure maps.
- Characters without rings retain vanilla capacity.
- Party members can each have different ring tiers.
- Save/load and home-map ↔ adventure-map transitions preserve ring state.
- Full-bag collection works without losing items.
- Unequipping, replacing or downgrading a ring while above the new capacity follows the agreed overflow policy.
- Mod startup, loader diagnostics and compatibility with common ModLoaderLite mods are checked.

Use a separate test save and back up saves before testing.

## 7. Reference material

- ACS modding guide: https://github.com/iguanacore/acs-modding-guide-iguana
- Guide overview / mod folder layout: https://github.com/iguanacore/acs-modding-guide-iguana/blob/main/Readme.md
- ThingDef and item reference: https://github.com/iguanacore/acs-modding-guide-iguana/blob/main/information/Things%28ThingDef%29.md
- Harmony patching guide: https://github.com/iguanacore/acs-modding-guide-iguana/blob/main/information/Harmony_Patching.md
- ACS map-making / RPG-world guide: https://github.com/iguanacore/acs-modding-guide-iguana/blob/main/information/translated_resources/Map_Making.md
- SpiritVein Loader: https://www.nexusmods.com/amazingcultivationsimulator/mods/46
- Adventure Map - Extra: https://www.nexusmods.com/amazingcultivationsimulator/mods/49

## 8. Agent workflow rules

- Read this file before exploring the repository.
- Prefer targeted inspection over whole-repository scans.
- Verify API and game-version assumptions against installed assemblies and test environment.
- Keep XML/Lua as the default content layer; add C# patches only where required.
- Do not copy proprietary assets or another mod's source code without permission.
- After every material change, update this file with the current state, architecture, decisions, dependencies, tests and remaining risks.
- Keep README.md as the user-facing overview; keep detailed working context here.
- Do not create ROADMAP.md until the owner confirms the iteration plan.
