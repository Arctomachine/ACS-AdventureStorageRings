# ACS — Adventure Storage Rings

A mod for **Amazing Cultivation Simulator** that adds craftable storage rings. A character can equip a ring in a dedicated storage-ring slot; while that character is on an adventure map, the ring increases the number of item slots available in that character's adventure inventory.

Storage capacity scales by ring tier from 6 slots at T1 to 64 slots at T12:

y = 6 * (32 / 3)^((x - 1) / 11)

The intended implementation is a minimal, compatibility-conscious ACS mod. Prefer native XML and Lua for content and scripting; use a supported loader and Harmony patching only for behavior that the native mod API cannot provide.

## Project status

**Planning / research.** No implementation code has been added yet. See [CONTEXT.md](CONTEXT.md) for the current technical findings, constraints, open decisions, and instructions for coding agents.

## Agent and contributor instructions

1. **Read CONTEXT.md before inspecting or changing the project.** It contains the concise project brief and current technical findings. Do not start by recursively parsing the entire repository.
2. Inspect only the files and game APIs required for the task at hand. Confirm game method names and signatures against the target ACS assemblies rather than guessing.
3. **After every material change, update CONTEXT.md** so it accurately describes the current architecture, implementation state, decisions, dependencies, tests, and remaining work. Keep it concise and actionable.
4. Do not create or revise ROADMAP.md until the user has reviewed and confirmed the proposed iteration plan.
5. Never edit the user's installed game files. Develop as a normal mod under the game's Mods directory and test with a backed-up test save.

## Technical direction

- Use ACS XML definitions for ring items and crafting recipes wherever the base game supports them.
- Use Lua for integration and glue where the game API exposes the required hooks.
- Expect a Harmony-based patch for the dedicated equipment slot and/or dynamic per-character adventure inventory capacity unless assembly inspection proves a native route exists.
- Evaluate **SpiritVein Loader** as the preferred current loader candidate; retain **ModLoaderLite** as a compatibility/alternative path.
- Do not copy code or assets from other mods without explicit permission. Existing mods may be used as behavioral references only.

## Research references

- [ACS modding guide by iguana](https://github.com/iguanacore/acs-modding-guide-iguana) — XML, Lua, game directory structure, examples, and Harmony patching.
- [ThingDef reference](https://github.com/iguanacore/acs-modding-guide-iguana/blob/main/information/Things%28ThingDef%29.md) — item and equipment definition fields.
- [Harmony patching guide](https://github.com/iguanacore/acs-modding-guide-iguana/blob/main/information/Harmony_Patching.md) — ModLoaderLite-based patching patterns.
- [Spirit Vein Loader](https://www.nexusmods.com/amazingcultivationsimulator/mods/46) — loader documentation and releases.
- [Adventure Map - Extra](https://www.nexusmods.com/amazingcultivationsimulator/mods/49) — demonstrates an adventure-map bag-capacity change; it is not the implementation source for this project.

## License

Not decided yet. Do not add a license until the project owner chooses one.
