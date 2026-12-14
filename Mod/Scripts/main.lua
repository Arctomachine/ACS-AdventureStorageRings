-- Adventure Storage Rings entry point for ACS 1.268.
-- ACS executes Scripts/main.lua for a mod. Load the mod's bootstrap using
-- the same ModsMgr.FindMod + loadstring pattern used by the existing
-- SpiritMasterTraitFilter mod.

local MOD_NAME = "AdventureStorageRings"

local function findModPath()
    local modData = nil
    local ok, err = pcall(function()
        modData = CS.ModsMgr.Instance:FindMod(MOD_NAME, nil, true)
    end)

    if not ok or modData == nil then
        error("[AdventureStorageRings] ModsMgr.FindMod failed: " .. tostring(err))
    end

    local path = nil
    local pathOk, pathError = pcall(function()
        path = tostring(modData.Path)
    end)

    if not pathOk or path == nil or path == "" or path == "nil" then
        error("[AdventureStorageRings] Mod path is unavailable: " .. tostring(pathError))
    end

    return path
end

local function loadBootstrap(modPath)
    local bootstrapPath = CS.System.IO.Path.Combine(
        modPath, "Scripts/AdventureStorageRings/Bootstrap.lua")

    local source = nil
    local readOk, readError = pcall(function()
        source = CS.System.IO.File.ReadAllText(bootstrapPath)
    end)

    if not readOk or source == nil then
        error("[AdventureStorageRings] Could not read bootstrap "
            .. tostring(bootstrapPath) .. ": " .. tostring(readError))
    end

    local compile = loadstring or load
    if type(compile) ~= "function" then
        error("[AdventureStorageRings] This xLua runtime exposes neither loadstring nor load.")
    end

    local chunk, compileError = compile(source, "@" .. tostring(bootstrapPath))
    if type(chunk) ~= "function" then
        error("[AdventureStorageRings] Could not compile bootstrap: "
            .. tostring(compileError))
    end

    chunk()
end

local ok, err = pcall(function()
    loadBootstrap(findModPath())
end)

if not ok then
    local message = "[AdventureStorageRings] Startup failed: " .. tostring(err)
    pcall(function() CS.UnityEngine.Debug.LogError(message) end)
    error(message)
end
