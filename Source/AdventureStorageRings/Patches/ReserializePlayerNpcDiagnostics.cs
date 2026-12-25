using System;
using System.Collections;
using System.Reflection;
using HarmonyLib;

namespace AdventureStorageRings.Patches
{
    // Diagnostic only: determine whether the adventure-map NPC serializer is
    // called after expedition inventory changes, and what cells it sees.
    [HarmonyPatch]
    internal static class ReserializePlayerNpcDiagnostics
    {
        private static MethodBase TargetMethod()
        {
            Type managerType = Runtime.FindType("XiaWorld.RPGMapMgr");
            if (managerType == null)
                return null;

            return AccessTools.Method(managerType, "ReserializePlayerNpc", Type.EmptyTypes);
        }

        private static bool Prepare()
        {
            try
            {
                return TargetMethod() != null;
            }
            catch (Exception exception)
            {
                Runtime.Log("Skipping ReserializePlayerNpc diagnostics patch: " + exception);
                return false;
            }
        }

        private static void Prefix(object __instance)
        {
            try
            {
                Type rpgType = Runtime.FindType("XiaWorld.SL_RPG");
                object rpgNow = Runtime.GetStaticMember(rpgType, "RPGNow");
                object baseEnterNpcs = Runtime.GetMember(rpgNow, "BaseEnterNpcs");
                IDictionary npcIds = baseEnterNpcs as IDictionary;
                bool forbid = Convert.ToBoolean(Runtime.GetMember(__instance, "ForbidSerialize"));

                Runtime.Log(
                    "ReserializePlayerNpc invoked; ForbidSerialize=" + forbid +
                    ", BaseEnterNpcsCount=" + (npcIds == null ? -1 : npcIds.Count) + ".");

                if (rpgNow == null || forbid || npcIds == null)
                    return;

                Type thingMgrType = Runtime.FindType("XiaWorld.ThingMgr");
                object thingMgr = Runtime.GetStaticMember(thingMgrType, "Instance");
                foreach (DictionaryEntry npcEntry in npcIds)
                {
                    int npcId = Runtime.ToInt(npcEntry.Key, -1);
                    object npc = Runtime.Call(thingMgr, "FindThingByID", npcId);
                    if (npc == null)
                    {
                        Runtime.Log("ReserializePlayerNpc NPC lookup failed for id=" + npcId + ".");
                        continue;
                    }

                    object equip = Runtime.GetMember(npc, "Equip");
                    IDictionary equipment = Runtime.GetMember(equip, "m_mapEquips") as IDictionary;
                    if (equipment == null)
                    {
                        Runtime.Log("ReserializePlayerNpc NPC id=" + npcId + " has no readable equipment map.");
                        continue;
                    }

                    string cells = String.Empty;
                    foreach (DictionaryEntry entry in equipment)
                    {
                        int slot = Runtime.ToInt(entry.Key, -1);
                        if (slot != Runtime.StorageRingSlot &&
                            (slot < Runtime.FirstCharacterBagCell ||
                             slot >= Runtime.FirstCharacterBagCell + Runtime.MaxCharacterBagCells))
                            continue;

                        if (cells.Length > 0)
                            cells += ",";
                        cells += slot + "=" +
                            (entry.Value == null ? "<null>" : Runtime.GetDefName(entry.Value));
                    }

                    Runtime.Log(
                        "ReserializePlayerNpc source NPC id=" + npcId +
                        ", objectHash=" + npc.GetHashCode() +
                        ", storedCells=[" + cells + "].");
                }
            }
            catch (Exception exception)
            {
                Runtime.Log("ReserializePlayerNpc diagnostics failed: " + exception);
            }
        }

        private static void Postfix()
        {
            Runtime.Log("ReserializePlayerNpc completed.");
        }
    }
}
