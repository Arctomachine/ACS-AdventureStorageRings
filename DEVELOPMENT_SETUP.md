# Development setup and integration requirements

## Current implementation state

The repository now has an initial ACS package skeleton, XML item definitions, and a standalone Lua capacity module with a tier test script.

The mod is **not yet feature-complete**. The public ACS modding documentation is not sufficient to safely name the artifact-crafting completion method, add a dedicated character equipment slot, or change adventure inventory capacity per character. Those operations must be verified against the target game's installed assemblies and working example definitions before a Harmony patch is written.

## Required local files for the next implementation pass

Provide these files from the same ACS installation that will be used for testing:

1. `Amazing Cultivation Simulator_Data/Managed/Assembly-CSharp.dll`
2. `Amazing Cultivation Simulator_Data/Managed/Assembly-CSharp-firstpass.dll`
3. Relevant Unity/XLua assemblies from `Amazing Cultivation Simulator_Data/Managed` if they are referenced by the decompiled target types.
4. The installed `Mods/Example` folder, or at minimum:
   - `Mods/Example/Info.json`
   - representative craftable item ThingDefs
   - normal crafting recipe definitions
   - artifact-crafting related XML/configuration if present
5. SpiritVein Loader 1.2's installed mod folder, especially its README, `SpiritVein.json` examples, and sample source project.

Do not upload an entire game installation. The files above are sufficient for targeted API inspection. If binaries cannot be shared, provide the exact game build and decompiler screenshots/text for the identified classes and methods.

## How to run the capacity tests

With Lua 5.1 or later installed, run from the repository root:

```sh
lua Tests/CapacityTest.lua
```

The test validates all 12 tier bonuses, total capacity with the documented six-slot baseline, invalid tier handling, and custom baseline handling.

## Current limitations

- The XML item definitions are a minimal first-pass schema and still require in-game load validation.
- Stage-1 crafting recipe is not yet defined because the exact production recipe structure has not been confirmed.
- Stage-2 artifact output conversion is not yet implemented.
- The dedicated storage-ring equipment slot and per-character persistence are not yet implemented.
- Adventure-map inventory capacity is not yet connected to the game. The Lua module currently provides the calculation only.
- No loader manifest or DLL is included until the correct SpiritVein manifest/API and game method signatures are known.
