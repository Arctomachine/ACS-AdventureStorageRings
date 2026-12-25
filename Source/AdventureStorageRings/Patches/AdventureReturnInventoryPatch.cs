using System;
using System.Collections;
using System.Reflection;
using HarmonyLib;

namespace AdventureStorageRings.Patches
{
    // DoOverrideNpc restores the expedition NPCs from RPGNow.BaseEnterNpcs.
    // Refresh only packs whose live NPC has occupied overflow cells, so the
    // restore phase consumes the current inventory rather than the entry-time
    // pack captured before those items were collected.
    [HarmonyPatch]
    internal static class AdventureReturnInventoryPatch
    {
        private static MethodBase TargetMethod()
        {
            Type managerType = Runtime.FindType("XiaWorld.RPGMapMgr");
            if (managerType == null)
                return null;

            return AccessTools.Method(
                managerType,
                "DoOverrideNpc",
                new Type[] { typeof(bool), typeof(bool) });
        }

        private static bool Prepare()
        {
            try
            {
                MethodBase method = TargetMethod();
                if (method != null)
                    Runtime.Log("Registered DoOverrideNpc overflow inventory return patch.");
                return method != null;
            }
            catch (Exception exception)
            {
                Runtime.Log("Skipping DoOverrideNpc overflow inventory patch: " + exception);
                return false;
            }
        }

        private static void Prefix(object __instance, bool __0, bool __1)
        {
            try
            {
                Type rpgType = Runtime.FindType("XiaWorld.SL_RPG");
                object rpgNow = Runtime.GetStaticMember(rpgType, "RPGNow");
                if (rpgNow == null || !__1)
                    return;

                int serializeVersion = Runtime.ToInt(
                    Runtime.GetMember(rpgNow, "SerializeDataV"), 0);
                if (serializeVersion <= 0)
                    return;

                IDictionary npcPacks = Runtime.GetMember(rpgNow, "BaseEnterNpcs") as IDictionary;
                if (npcPacks == null || npcPacks.Count == 0)
                    return;

                Type thingMgrType = Runtime.FindType("XiaWorld.ThingMgr");
                object thingMgr = Runtime.GetStaticMember(thingMgrType, "Instance");
                if (thingMgr == null)
                    return;

                ArrayList npcIds = new ArrayList();
                foreach (DictionaryEntry entry in npcPacks)
                    npcIds.Add(entry.Key);

                int refreshed = 0;
                foreach (object npcIdValue in npcIds)
                {
                    int npcId = Runtime.ToInt(npcIdValue, -1);
                    if (npcId <= 0)
                        continue;

                    object npc = Runtime.Call(thingMgr, "FindThingByID", npcId);
                    if (npc == null)
                        continue;

                    object equip = Runtime.GetMember(npc, "Equip");
                    IDictionary equipment = Runtime.GetMember(equip, "m_mapEquips") as IDictionary;
                    if (equipment == null)
                        continue;

                    int overflowCount = 0;
                    string overflowSlots = String.Empty;
                    foreach (DictionaryEntry entry in equipment)
                    {
                        int slot = Runtime.ToInt(entry.Key, -1);
                        if (entry.Value == null ||
                            slot < Runtime.FirstCharacterBagCell + Runtime.VanillaCharacterBagCells ||
                            slot >= Runtime.FirstCharacterBagCell + Runtime.MaxCharacterBagCells)
                            continue;

                        overflowCount++;
                        if (overflowSlots.Length > 0)
                            overflowSlots += ",";
                        overflowSlots += slot;
                    }

                    if (overflowCount == 0)
                        continue;

                    object packValue = Runtime.Call(__instance, "GetNpcPackString", npc);
                    string packString = packValue == null ? null : Convert.ToString(packValue);
                    if (String.IsNullOrEmpty(packString))
                    {
                        Runtime.Log(
                            "DoOverrideNpc could not rebuild overflow pack; npcId=" +
                            npcId + ", slots=[" + overflowSlots + "].");
                        continue;
                    }

                    npcPacks[npcId] = packString;
                    Runtime.Call(__instance, "MarkCarryOutItem", npc);
                    refreshed++;

                    Runtime.Log(
                        "DoOverrideNpc refreshed return pack from live NPC; npcId=" +
                        npcId + ", overflowCells=" + overflowCount +
                        ", slots=[" + overflowSlots + "].");
                }

                Runtime.Log(
                    "DoOverrideNpc overflow pack refresh completed; refreshedNPCs=" +
                    refreshed + ", serializeVersion=" + serializeVersion + ".");
            }
            catch (Exception exception)
            {
                Runtime.Log("DoOverrideNpc overflow pack refresh failed: " + exception);
            }
        }
    }
}
