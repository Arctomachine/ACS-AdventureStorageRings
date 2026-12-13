# Project Context — ACS Adventure Storage Rings

This file is the working context for coding agents. Read it before browsing the repository or making changes. Update it after every material change.

## 1. Project identity

- **Game:** Amazing Cultivation Simulator (ACS).
- **Mod name:** Adventure Storage Rings.
- **Repository:** https://github.com/Arctomachine/ACS-AdventureStorageRings
- **Current state:** Planning and technical research only; no mod implementation has been added.
- **Primary preference:** Native ACS XML/Lua where possible. Use ModLoaderLite or SpiritVein Loader only where native extension points are insufficient.

## 2. User requirement

Add craftable storage rings to ACS.

- Rings are crafted on the home/sect map.
- A character equips a ring in a dedicated special storage-ring slot.
- When that character enters an adventure/RPG map, their ring supplies additional inventory slots for items collected on that map.
- Capacity scales by ring tier from T1 to T12, following:

  y = 6 * (32 / 3)^((x - 1) / 11)

  where x is the integer tier (1–12).

- Endpoint values are exact: T1 = 6; T12 = 64.
- Proposed integer slot counts, rounded to the nearest whole slot:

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

**Important unresolved interpretation:** the user described these as "extra storage slots", but has not yet clarified whether the formula gives the ring's bonus slots (added on top of the vanilla six) or the total adventure inventory capacity. Do not bake either interpretation into code until confirmed.

## 3. Confirmed ACS modding facts

### Native mod structure and content

- ACS mods are installed as subdirectories under the game's Mods directory and have an Info.json.
- ACS loads XML definitions from the mod's matching Settings hierarchy and Lua scripts from Scripts. Follow the base game's directory structure and use unique names/IDs to reduce collisions.
- The ACS community guide documents item definitions through ThingDef, including Item data and an Equip data block.
- The same guide documents ProduceMode / ProduceBuildings for attaching item recipes to production buildings.
- This is enough to start with XML-defined ring items and recipe definitions, subject to validating the exact tags against in-game examples and the target game version.

### Adventure maps and bag capacity

- ACS adventure maps are handled through the RPG map/world system. The community map-making guide demonstrates registering RPG maps/worlds and entering a world using RPGMapMgr.
- Vanilla adventure-map bags are described as having 6 slots in the currently documented mod reference.
- The Nexus mod **Adventure Map - Extra** advertises 21 adventure-map bag slots instead of 6, with a SpiritVein Loader dependency. This is evidence that the bag-capacity behavior can be extended with code patches; it does not establish that the same hook supports per-character dynamic capacity.
- We have not yet identified the exact bag data structure, UI slot-count method, or inventory capacity method in the target ACS assemblies.

### Harmony and loader options

- The ACS Harmony guide describes patching game methods with Harmony and documents a ModLoaderLite integration path.
- **SpiritVein Loader** is a C# mod loader based on ModLoaderLite, distributed as a separate loader rather than a replacement. Its Nexus page (version 1.2, updated 21 Nov 2026) says it includes Harmony 2.2.1, applies patches from a manifest, provides per-save data storage, and reports patch conflicts. It can coexist with ModLoaderLite.
- SpiritVein is the leading candidate for new C# patches, but validate its current bundled README, manifest format, target runtime, and API before building against it.
- Do not assume ModLoaderLite and SpiritVein have identical APIs or patch semantics.
- Do not hard-code guessed ACS class or method names. Inspect Assembly-CSharp.dll, Assembly-CSharp-firstpass.dll, and relevant UI/managed assemblies from the actual installed game version (dnSpy or an equivalent decompiler is documented by the ACS guide).

## 4. Initial implementation hypothesis (not yet proven)

Keep data/content and hard-coded game behavior separate:

1. **XML content layer:** define T1–T12 ring items, names/descriptions, item categories/equipment metadata, and home-map crafting recipes.
2. **Native Lua layer:** use for initialization and integration where the public ACS Lua API provides stable access.
3. **Harmony layer:** likely needed to add a true dedicated equip slot, expose equip/unequip UI behavior, persist which ring is equipped by which character, and/or adjust adventure bag capacity dynamically.
4. **Capacity calculation:** resolve the character's equipped ring tier and calculate the effective slot count only while that character is in an adventure map. The final interpretation (bonus vs total capacity) remains pending.
5. **Persistence:** ring equipment must remain attached to the correct character across map transitions and save/load. Evaluate normal ACS character/save fields first; use loader per-save data only if that is the correct persistence layer.
6. **Inventory safety:** never delete, drop, or silently overwrite carried items when a ring is removed, downgraded, or replaced. Determine a safe overflow policy before implementing a dynamic capacity reduction.

These are design hypotheses, not confirmed implementation details. Confirm all hook points from actual game assemblies and runtime tests.

## 5. Open design decisions

Do not silently decide these on behalf of the project owner:

- Do 6–64 mean **extra slots** or **total bag slots**?
- Is one ring equipped per character, with exactly one dedicated slot?
- Does the ring need a new visible slot in the character equipment UI, or can an existing accessory slot be repurposed?
- How are tiers obtained: 12 independent recipes, crafting/upgrading from the previous tier, or both?
- Which materials, production buildings, costs, and unlock requirements should recipes use?
- What should happen if a character unequips a ring while carrying more items than the resulting capacity?
- What should happen to the ring while the character is on the home map (no capacity effect, as currently implied)?
- Which ACS game version/build is the release target?
- Which loader should be the official dependency: SpiritVein, ModLoaderLite, or a dual-compatible package?
- Which license should be used?

Use sensible temporary assumptions only for isolated prototypes and label them clearly.

## 6. Suggested validation cases

- All 12 ring tiers can be crafted through their intended home-map recipes.
- A ring can be equipped and unequipped in the intended special slot.
- Ring ownership/equipment follows the correct character, not the currently selected character or party leader.
- Capacity is correct for every tier and changes only in the intended adventure-map context.
- Characters with no ring retain the agreed baseline capacity.
- Party members can carry different ring tiers simultaneously.
- Save/load and home-map ↔ adventure-map transitions preserve ring state.
- Full-bag collection behaves safely and does not lose items.
- Unequipping, replacing, or downgrading a ring while the bag is above the new capacity follows the agreed overflow policy.
- Mod startup, loader diagnostics, and compatibility with common ModLoaderLite mods are checked.

Use a separate test save and back up saves before testing.

## 7. Reference material

- ACS modding guide: https://github.com/iguanacore/acs-modding-guide-iguana
- ThingDef/item reference: https://github.com/iguanacore/acs-modding-guide-iguana/blob/main/information/Things%28ThingDef%29.md
- Harmony patching guide: https://github.com/iguanacore/acs-modding-guide-iguana/blob/main/information/Harmony_Patching.md
- ACS map-making / RPG-world guide: https://github.com/iguanacore/acs-modding-guide-iguana/blob/main/information/translated_resources/Map_Making.md
- SpiritVein Loader: https://www.nexusmods.com/amazingcultivationsimulator/mods/46
- Adventure Map - Extra: https://www.nexusmods.com/amazingcultivationsimulator/mods/49

## 8. Agent workflow rules

- Read this file before exploring the repository.
- Prefer targeted inspection over whole-repository scans.
- Verify API and game-version assumptions against the actual installed assemblies and test environment.
- Keep XML/Lua as the default content layer; add C# patches only where required.
- Do not copy proprietary assets or another mod's source code without permission.
- After every material change, update this file with the new state, confirmed decisions, modified architecture, dependencies, tests run, and remaining risks.
- Keep README.md as the user-facing overview; keep detailed working context here.
- Do not create ROADMAP.md until the user confirms the iteration plan.
