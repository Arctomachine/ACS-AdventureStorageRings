# ACS — Adventure Storage Rings

A mod for **Amazing Cultivation Simulator 1.268**. It adds two-stage craftable storage rings that increase the shared adventure-map bag capacity according to the rings equipped by the entering party members.

## Player workflow

1. **Craft a Storage Ring Base** at the normal home-map crafting table. This is an ordinary item, not equipable and with no storage effect. Its item properties should follow ACS normal crafting.
2. **Artifact-craft the base** at the Sect Crafting Table using the normal **Craft → Artifact** operation. The mod hooks the game's artifact-output method after its normal calculation and converts only the output created from `ASR_StorageRingBase` into a finished Storage Ring.
3. **Equip the finished ring** in the added Storage Ring equipment slot. The unfinished base cannot be equipped.
4. **Enter an adventure map.** Bonus capacity is the sum of the finished rings equipped by the characters entering the expedition.

Artifact crafting for unrelated items is intended to remain vanilla. The finished ring is intended to be a non-combat item, not a regular combat artifact.

## Storage capacity

The number of bonus slots is based on the final artifact tier:

[
y = 2 	imes 32^{rac{x-1}{11}}
]

where (x) is the final tier (1–12). Round to nearest integer, with .5 rounded upward.

| Final tier | Bonus slots | Total capacity with ACS 1.268 baseline |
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

ACS 1.268's adventure bag baseline is **15 slots**. The bag is shared by the expedition, so each entering character's equipped ring contributes to the same capacity.

## Current implementation status

**Development preview — not yet compiled or validated in-game.**

The repository contains:
- ACS 1.268 mod metadata and a two-item XML definition.
- A provisional Stage-1 crafting definition using ACS `BeMade` / `ProduceMode` fields.
- A Lua capacity module and tests for all twelve tiers and party aggregation.
- A .NET Framework 3.5 Harmony project with patches targeting methods inspected in the supplied ACS 1.268 `Assembly-CSharp.dll`.
- Lua bootstrap code to load the patch assembly through ModLoaderLite.
- Build and local testing instructions.

The Harmony source covers artifact output conversion, the additional equipment slot, shared party capacity, array expansion, UI slot count and safe access to over-capacity items. It still needs to be built on a machine with the ACS managed assemblies and ModLoaderLite, then tested in ACS. The Stage-1 production-building Def name and crafting balance values are provisional.

See [BUILDING.md](BUILDING.md) to compile, [CONTEXT.md](CONTEXT.md) for assembly findings and limitations, and [ROADMAP.md](ROADMAP.md) for remaining implementation work.

## Repository workflow for agents

1. **Read `CONTEXT.md` before inspecting or changing the project.** Do not begin by recursively parsing the entire repository.
2. Inspect only the files and game APIs required for the task. Confirm method names and signatures against the target ACS assemblies.
3. **After every material change, update `CONTEXT.md`** with the current architecture, implementation state, dependencies, tests and remaining risks.
4. Use `ROADMAP.md` as the implementation plan and update its checkboxes as work progresses.
5. Never edit installed game files. Test as a normal mod with a copied save.

## Key references

- [ACS modding guide](https://github.com/iguanacore/acs-modding-guide-iguana) — XML, Lua, mod structure and Harmony patching.
- [ThingDef reference](https://github.com/iguanacore/acs-modding-guide-iguana/blob/main/information/Things%28ThingDef%29.md) — item and equipment definitions.
- [Harmony patching guide](https://github.com/iguanacore/acs-modding-guide-iguana/blob/main/information/Harmony_Patching.md).
- [Artifact Crafting mechanics](https://amazing-cultivation-simulator.fandom.com/wiki/Artifact_Crafting).
- [ModLoaderLite](https://steamcommunity.com/sharedfiles/filedetails/?id=1997170546).

## License

Not decided yet. Do not add a license until the project owner chooses one.
