using System;
using System.Collections;
using System.Reflection;
using HarmonyLib;

namespace AdventureStorageRings.Patches
{
    // FightMapMgr.GetNpcPack enumerates only named g_emEquipType values.
    // The Storage Ring uses numeric slot 9, so vanilla omits it from
    // SL_NpcPack.Items. RPGMapMgr.MakeNpc duplicates/remaps only items in
    // that list, leaving the copied NPC's saved slot 9 without its item.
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

        private static void Postfix(object __0, bool __1, object __result)
        {
            try
            {
                // GetNpcPackString calls GetNpcPack(npc, false). The true
                // branch has different semantics and does not build Items.
                if (__1 || __0 == null || __result == null)
                    return;

                object ring = Runtime.GetEquippedRing(__0);
                if (!Runtime.IsStorageRing(ring))
                    return;

                IList items = Runtime.GetMember(__result, "Items") as IList;
                if (items == null)
                {
                    Runtime.Log("WARNING: FightMapMgr.GetNpcPack returned a pack without an accessible Items list.");
                    return;
                }

                int ringId = Runtime.ToInt(Runtime.GetMember(ring, "ID"), -1);
                int i;
                for (i = 0; i < items.Count; i++)
                {
                    object existing = items[i];
                    if (Object.ReferenceEquals(existing, ring))
                        return;

                    if (ringId > 0 &&
                        Runtime.ToInt(Runtime.GetMember(existing, "ID"), -1) == ringId)
                        return;
                }

                items.Add(ring);
                Runtime.Log(
                    "Added Storage Ring to adventure-map NPC pack Items; npcId=" +
                    Runtime.ToInt(Runtime.GetMember(__0, "ID"), -1) +
                    ", ringId=" + ringId + ".");
            }
            catch (Exception exception)
            {
                Runtime.Log("Could not add Storage Ring to adventure-map NPC pack: " + exception);
            }
        }
    }
}
