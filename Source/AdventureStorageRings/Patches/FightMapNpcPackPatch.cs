using System;
using System.Collections;
using System.Reflection;
using HarmonyLib;

namespace AdventureStorageRings.Patches
{
    // FightMapMgr.GetNpcPack enumerates only named g_emEquipType values.
    // The Storage Ring uses numeric slot 9 and expanded personal inventory
    // uses numeric slots 2007+, so vanilla omits those items from
    // SL_NpcPack.Items. RPGMapMgr.MakeNpc duplicates/remaps only items in
    // that list, which would otherwise strip them from copied NPCs.
    [HarmonyPatch]
    internal static class FightMapNpcPackStorageRingPatch
    {
        private static MethodBase TargetMethod()
        {
            Type managerType = Runtime.FindType("XiaWorld.FightMapMgr");
            Type npcType = Runtime.FindType("XiaWorld.Npc");
            if (managerType == null || npcType == null)
                return null;

            return AccessTools.Method(
                managerType,
                "GetNpcPack",
                new Type[] { npcType, typeof(bool) });
        }

        private static bool Prepare()
        {
            try
            {
                return TargetMethod() != null;
            }
            catch (Exception exception)
            {
                Runtime.Log("Skipping adventure-map NPC pack patch: " + exception);
                return false;
            }
        }

        private static bool AddItemIfMissing(IList items, object item)
        {
            if (item == null)
                return false;

            int itemId = Runtime.ToInt(Runtime.GetMember(item, "ID"), -1);
            int i;
            for (i = 0; i < items.Count; i++)
            {
                object existing = items[i];
                if (Object.ReferenceEquals(existing, item))
                    return false;

                if (itemId > 0 &&
                    Runtime.ToInt(Runtime.GetMember(existing, "ID"), -1) == itemId)
                    return false;
            }

            items.Add(item);
            return true;
        }

        private static void Postfix(object __0, bool __1, object __result)
        {
            try
            {
                // GetNpcPackString calls GetNpcPack(npc, false). The true
                // branch has different semantics and does not build Items.
                if (__1 || __0 == null || __result == null)
                    return;

                IList items = Runtime.GetMember(__result, "Items") as IList;
                if (items == null)
                {
                    Runtime.Log("WARNING: FightMapMgr.GetNpcPack returned a pack without an accessible Items list.");
                    return;
                }

                object equip = Runtime.GetMember(__0, "Equip");
                IDictionary equipment = Runtime.GetMember(equip, "m_mapEquips") as IDictionary;
                if (equipment == null)
                {
                    Runtime.Log("WARNING: Could not read NPC equipment dictionary while building adventure-map pack.");
                    return;
                }

                int addedRing = 0;
                int addedOverflow = 0;
                string addedSlots = String.Empty;

                // Slot 9 is the custom Storage Ring equipment slot.
                object ring = equipment.Contains(Runtime.StorageRingSlot)
                    ? equipment[Runtime.StorageRingSlot]
                    : null;
                if (Runtime.IsStorageRing(ring) && AddItemIfMissing(items, ring))
                {
                    addedRing = 1;
                    addedSlots = "9";
                }

                // Preserve active and overflow inventory cells beyond the
                // six vanilla enum values. Include occupied cells even when
                // capacity has since decreased, so items remain recoverable.
                foreach (DictionaryEntry entry in equipment)
                {
                    int slot = Runtime.ToInt(entry.Key, -1);
                    if (slot < Runtime.FirstCharacterBagCell + Runtime.VanillaCharacterBagCells ||
                        slot >= Runtime.FirstCharacterBagCell + Runtime.MaxCharacterBagCells)
                        continue;

                    if (AddItemIfMissing(items, entry.Value))
                    {
                        addedOverflow++;
                        if (addedSlots.Length > 0)
                            addedSlots += ",";
                        addedSlots += slot;
                    }
                }

                if (addedRing > 0 || addedOverflow > 0)
                {
                    Runtime.Log(
                        "Added custom equipment to adventure-map NPC pack Items; npcId=" +
                        Runtime.ToInt(Runtime.GetMember(__0, "ID"), -1) +
                        ", ring=" + addedRing +
                        ", overflowCells=" + addedOverflow +
                        ", slots=[" + addedSlots + "].");
                }
            }
            catch (Exception exception)
            {
                Runtime.Log("Could not preserve custom equipment in adventure-map NPC pack: " + exception);
            }
        }
    }
}
