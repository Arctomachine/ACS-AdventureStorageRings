-- ACS 1.268 Harmony bootstrap.
-- ModLoaderLite is declared as a parent dependency in Info.json.

local mod = GameMain:GetMod("AdventureStorageRings")

function mod:OnBeforeInit()
    xlua.private_accessible(CS.XLua.LuaEnv)
    xlua.private_accessible(CS.XLua.ObjectTranslator)

    local modData = CS.ModsMgr.Instance:FindMod("AdventureStorageRings", nil, true)
    if modData == nil then
        print("[AdventureStorageRings] Could not locate mod data.")
        return
    end

    local assemblyPath = CS.System.IO.Path.Combine(modData.Path, "Assemblies/AdventureStorageRings.dll")
    if not CS.System.IO.File.Exists(assemblyPath) then
        print("[AdventureStorageRings] Missing Assemblies/AdventureStorageRings.dll. Build the source project first.")
        return
    end

    local assembly = CS.System.Reflection.Assembly.LoadFrom(assemblyPath)
    CS.XiaWorld.LuaMgr.Instance.Env.translator.assemblies:Add(assembly)
    CS.AdventureStorageRings.PatchBootstrap.Apply()
end
