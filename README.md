# ACS — Adventure Storage Rings

A mod for **Amazing Cultivation Simulator** that adds craftable storage rings. A character can equip one finished ring in a dedicated storage-ring slot. While that character is on an adventure map, the ring grants additional item slots to that character's adventure inventory.

## Two-stage crafting

1. **Craft a Storage Ring Base** at the normal crafting table. It is an ordinary item: its tier, quality, material and other applicable properties are determined by the normal item-crafting system. It has no storage effect.
2. **Artifact-craft the base** using the game's normal **Craft → Artifact** workflow at the Sect Crafting Table. The mod should reuse the game's artifact tier, quality, success and relevant crafter calculations, but replace the normal combat-artifact result with a finished, non-combat Storage Ring.
3. **Equip the finished Storage Ring** in the dedicated storage-ring slot. Its storage effect applies on adventure maps only.

The artifact-crafting output conversion is expected to require a narrowly scoped Harmony patch. It must not change the result of artifact crafting for unrelated items.

## Storage capacity

The ring grants bonus slots according to its **final artifact tier**:

\[
y = 2 \times 32^{\frac{x-1}{11}}
\]

where \(x\) is the final ring tier from 1 to 12. Slot counts use nearest-integer rounding, with half values rounded upward.

| Final ring tier | Bonus slots |
|---:|---:|
| T1 | 2 |
| T2 | 3 |
| T3 | 4 |
| T4 | 5 |
| T5 | 7 |
| T6 | 10 |
| T7 | 13 |
| T8 | 18 |
| T9 | 25 |
| T10 | 34 |
| T11 | 47 |
| T12 | 64 |

These are **additional** slots on top of the documented vanilla adventure-bag capacity of six. Total capacity is therefore vanilla capacity plus the ring's bonus, subject to verification against the target game version.

## Project status

**Planning and technical investigation.** The repository contains the project documentation and approved implementation roadmap. No mod implementation code has been added yet. See [CONTEXT.md](CONTEXT.md) for the current technical findings and [ROADMAP.md](ROADMAP.md) for the implementation breakdown.

## Agent and contributor instructions

1. **Read CONTEXT.md before inspecting or changing the project.** It contains the concise project brief and current technical findings. Do not start by recursively parsing the entire repository.
2. Inspect only the files and game APIs required for the task at hand. Confirm game method names and signatures against the target ACS assemblies rather than guessing.
3. **After every material change, update CONTEXT.md** so it accurately describes the current architecture, implementation state, decisions, dependencies, tests, and remaining work. Keep it concise and actionable.
4. Use ROADMAP.md as the approved iteration plan. Update its checkboxes and status as work progresses.
5. Never edit the user's installed game files. Develop as a normal mod under the game's Mods directory and test with a backed-up test save.

## Technical direction

- Use ACS XML definitions for ring-base items and crafting recipes wherever the base game supports them.
- Use native Lua for integration and glue where the game API exposes the required hooks.
- Expect narrowly scoped Harmony patches for artifact-crafting output conversion, the dedicated equipment slot, persistence if needed, and per-character adventure inventory capacity unless assembly inspection proves a native route exists.
- Evaluate **SpiritVein Loader** as the preferred current loader candidate; retain **ModLoaderLite** as a compatibility/alternative path.
- Do not copy code or assets from other mods without explicit permission. Existing mods may be used as behavioral references only.

## Research references

- [ACS modding guide by iguana](https://github.com/iguanacore/acs-modding-guide-iguana) — XML, Lua, game directory structure, examples, and Harmony patching.
- [ThingDef reference](https://github.com/iguanacore/acs-modding-guide-iguana/blob/main/information/Things%28ThingDef%29.md) — item and equipment definition fields.
- [Artifact Crafting mechanics](https://amazing-cultivation-simulator.fandom.com/wiki/Artifact_Crafting) — base-item properties, artifact tier and quality, and crafting success mechanics.
- [Harmony patching guide](https://github.com/iguanacore/acs-modding-guide-iguana/blob/main/information/Harmony_Patching.md) — Harmony integration patterns.
- [SpiritVein Loader](https://www.nexusmods.com/amazingcultivationsimulator/mods/46) — loader documentation and releases.
- [Adventure Map - Extra](https://www.nexusmods.com/amazingcultivationsimulator/mods/49) — demonstrates an adventure-map bag-capacity change; it is not the implementation source for this project.

## License

Not decided yet. Do not add a license until the project owner chooses one.
