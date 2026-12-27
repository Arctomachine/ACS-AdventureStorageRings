using System;
using System.Collections;
using System.Reflection;
using HarmonyLib;

namespace AdventureStorageRings.Patches
{
    // Storage rings are accepted by the ordinary item-use validation, but
    // are routed to the dedicated unused g_emEquipType value 9.
    [HarmonyPatch]
    internal static class CheckStorageRingCanUsePatch
    {
        private static MethodBase TargetMethod()
        {
            Type type = Runtime.FindType("XiaWorld.ItemThing");
            Type npcType = Runtime.FindType("XiaWorld.Npc");
            if (type == null || npcType == null)
                return null;

            return AccessTools.Method(type, "CheckCanUse", new Type[] { npcType });
        }

        private static bool Prepare()
        {
            try
            {
                return TargetMethod() != null;
            }
            catch (Exception exception)
            {
                Runtime.Log("Skipping CheckCanUse patch: " + exception);
                return false;
            }
        }

        private static bool Prefix(object __instance, ref bool __result)
        {
            if (!Runtime.IsStorageRing(__instance))
                return true;

            __result = true;
            return false;
        }
    }

    // Slot 9 uses the normal right-click item-use gesture to toggle the
    // owner's personal storage panel during an adventure.
    [HarmonyPatch]
    internal static class StorageRingRightClickPatch
    {
        private static MethodBase TargetMethod()
        {
            Type panelType = Runtime.FindType("Panel_Equpt");
            Type eventType = Runtime.FindType("FairyGUI.EventContext");
            if (panelType == null || eventType == null)
                return null;

            return AccessTools.Method(panelType, "OnRightClick", new Type[] { eventType });
        }

        private static bool Prepare()
        {
            try
            {
                return TargetMethod() != null;
            }
            catch (Exception exception)
            {
                Runtime.Log("Skipping Storage Ring right-click patch: " + exception);
                return false;
            }
        }

        private static bool Prefix(object __instance, object __0)
        {
            if (__0 == null)
                return true;

            object sender = Runtime.GetMember(__0, "sender");
            object data = Runtime.GetMember(sender, "data");
            if (Runtime.ToInt(data, -1) == Runtime.StorageRingSlot)
            {
                // Storage Ring use is the normal right-click item action.
                // Runtime gates it to adventure maps and toggles the panel.
                Runtime.TogglePersonalStorageFromRingUse(__instance, __0);
                return false;
            }

            return true;
        }
    }

    // Let Npc.EquipItem perform its normal bag bookkeeping and NpcEquipData
    // persistence. We only replace the requested slot for our finished ring.
    [HarmonyPatch]
    internal static class EquipStorageRingPatch
    {
        private static MethodBase TargetMethod()
        {
            Type type = Runtime.FindType("XiaWorld.Npc");
            Type itemType = Runtime.FindType("XiaWorld.ItemThing");
            Type slotType = Runtime.FindType("XiaWorld.g_emEquipType");
            if (type == null || itemType == null || slotType == null)
                return null;

            return AccessTools.Method(type, "EquipItem", new Type[] { itemType, slotType });
        }

        private static bool Prepare()
        {
            try
            {
                return TargetMethod() != null;
            }
            catch (Exception exception)
            {
                Runtime.Log("Skipping Npc.EquipItem patch: " + exception);
                return false;
            }
        }

        private static void Prefix(object[] __args)
        {
            if (__args == null || __args.Length < 2 || __args[0] == null)
                return;

            string defName = Runtime.GetDefName(__args[0]);
            if (defName != Runtime.RingDefName)
                return;

            int requestedSlot = Runtime.ToInt(__args[1], -1);
            Runtime.Log("EquipItem Prefix: Storage Ring detected; requested slot=" + requestedSlot + ".");

            object slot = Runtime.GetStorageRingSlotKey();
            if (slot == null)
            {
                Runtime.Log("ERROR: Could not resolve g_emEquipType value 9.");
                return;
            }

            // Do not skip the original method: it performs all ordinary
            // validation, inventory transfer, events and dictionary writes.
            __args[1] = slot;
            Runtime.Log("EquipItem Prefix: redirected Storage Ring to slot " +
                Runtime.ToInt(slot, -1) + ".");
        }

        private static void Postfix(object __instance, object[] __args, bool __result)
        {
            if (__args == null || __args.Length == 0 || __args[0] == null ||
                Runtime.GetDefName(__args[0]) != Runtime.RingDefName)
                return;

            object item = __args[0];
            object stored = Runtime.GetEquippedRing(__instance);
            string storedDef = stored == null ? "<null>" : Runtime.GetDefName(stored);
            int storedTier = stored == null ? 0 : Runtime.ToInt(Runtime.GetMember(stored, "Rate"), 0);

            Runtime.Log("EquipItem Postfix: result=" + __result +
                ", effective argument slot=" + Runtime.ToInt(__args.Length > 1 ? __args[1] : null, -1) +
                ", slot9 item=" + storedDef + ", tier=" + storedTier +
                ", same object=" + Object.ReferenceEquals(stored, item) + ".");

            if (__result && !Object.ReferenceEquals(stored, item))
            {
                Runtime.Log("EquipItem Postfix: native equip did not retain the ring; applying per-character dictionary fallback.");
                Runtime.EnsureStorageRingInEquipmentSlot(__instance, item);
            }

            if (__result)
                Runtime.RefreshCharacterEquipmentUi(__instance);
        }
    }

    // Keep the dedicated slot valid on panel construction. Runtime also
    // revalidates it in every Panel_Equpt.UpdateDate call, allowing recovery
    // when the game reuses a panel or leaves a stale dictionary entry.
    [HarmonyPatch]
    internal static class StorageRingEquipmentButtonPatch
    {
        private static MethodBase TargetMethod()
        {
            Type panelType = Runtime.FindType("Panel_Equpt");
            Type windowType = Runtime.FindType("XiaWorld.UI.InGame.UI_WindowEquip");
            if (panelType == null || windowType == null)
                return null;

            return AccessTools.Constructor(panelType, new Type[] { windowType });
        }

        private static bool Prepare()
        {
            try
            {
                return TargetMethod() != null;
            }
            catch (Exception exception)
            {
                Runtime.Log("Skipping equipment-window patch: " + exception);
                return false;
            }
        }

        private static void Postfix(object __instance)
        {
            Runtime.EnsureStorageRingEquipmentButton(__instance);
        }
    }

    // The equipment dictionary has both item-based and slot-based unequip
    // overloads. Refresh the expedition bag after either path removes slot 9.
    [HarmonyPatch]
    internal static class UnEquipStorageRingByItemPatch
    {
        private static MethodBase TargetMethod()
        {
            Type type = Runtime.FindType("XiaWorld.NpcEquipData");
            Type itemType = Runtime.FindType("XiaWorld.ItemThing");
            if (type == null || itemType == null)
                return null;

            return AccessTools.Method(type, "UnEquipItem",
                new Type[] { itemType, typeof(bool), typeof(int) });
        }

        private static bool Prepare()
        {
            try
            {
                return TargetMethod() != null;
            }
            catch (Exception exception)
            {
                Runtime.Log("Skipping item-based unequip refresh patch: " + exception);
                return false;
            }
        }

        private static void Postfix(object[] __args)
        {
            if (__args != null && __args.Length > 0 && Runtime.IsStorageRing(__args[0]))
            {
                Runtime.Log("UnEquipItem(item): Storage Ring was removed from its equipment slot.");
                Runtime.RefreshCurrentCharacterEquipmentUi();
            }
        }
    }

    [HarmonyPatch]
    internal static class UnEquipStorageRingBySlotPatch
    {
        private static MethodBase TargetMethod()
        {
            Type type = Runtime.FindType("XiaWorld.NpcEquipData");
            Type slotType = Runtime.FindType("XiaWorld.g_emEquipType");
            if (type == null || slotType == null)
                return null;

            return AccessTools.Method(type, "UnEquipItem",
                new Type[] { slotType, typeof(bool), typeof(int) });
        }

        private static bool Prepare()
        {
            try
            {
                return TargetMethod() != null;
            }
            catch (Exception exception)
            {
                Runtime.Log("Skipping slot-based unequip refresh patch: " + exception);
                return false;
            }
        }

        private static void Postfix(object[] __args)
        {
            if (__args == null || __args.Length == 0)
                return;

            if (Runtime.ToInt(__args[0], -1) == Runtime.StorageRingSlot)
            {
                Runtime.Log("UnEquipItem(slot): Storage Ring slot 9 was cleared.");
                Runtime.RefreshCurrentCharacterEquipmentUi();
            }
        }
    }

    // Observe FairyGUI visibility changes around the character information
    // page. This is diagnostic only; child visibility should follow the
    // equipment page instead of being forced open by inventory refreshes.
    [HarmonyPatch]
    internal static class CharacterEquipmentPageVisibilityDiagnostics
    {
        private static MethodBase TargetMethod()
        {
            Type objectType = Runtime.FindType("FairyGUI.GObject");
            if (objectType == null)
                return null;

            return AccessTools.Method(
                objectType,
                "set_visible",
                new Type[] { typeof(bool) });
        }

        private static bool Prepare()
        {
            try
            {
                MethodBase method = TargetMethod();
                if (method == null)
                    Runtime.Log("WARNING: Could not resolve FairyGUI.GObject.set_visible; page visibility diagnostics are unavailable.");
                else
                    Runtime.Log("Registered character equipment page visibility diagnostics.");
                return method != null;
            }
            catch (Exception exception)
            {
                Runtime.Log("Skipping character equipment page visibility diagnostics: " + exception);
                return false;
            }
        }

        private static void Postfix(object __instance)
        {
            Runtime.LogEquipmentPageVisibilityChange(__instance);
        }
    }

}
