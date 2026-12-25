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

    // Slot 9 is a non-consumable equipment slot. Do not let the generic
    // right-click item-use handler open a use confirmation for the ring.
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

        private static bool Prefix(object[] __args)
        {
            if (__args == null || __args.Length == 0 || __args[0] == null)
                return true;

            object sender = Runtime.GetMember(__args[0], "sender");
            object data = Runtime.GetMember(sender, "data");
            if (Runtime.ToInt(data, -1) == Runtime.StorageRingSlot)
                return false;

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

    // Add a dedicated Storage Ring button without taking over any vanilla
    // equipment component. A native UI_Bnt_EquipItem is pooled from the personal
    // item-cell list, then reparented into the open space above the character.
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
            object button = null;
            object list = null;
            object window = null;

            try
            {
                IDictionary buttons = Runtime.GetMember(__instance, "bnts") as IDictionary;
                object slot = Runtime.GetStorageRingSlotKey();
                window = Runtime.GetMember(__instance, "UIInfo");
                if (buttons == null || slot == null || window == null || buttons.Contains(slot))
                    return;

                list = Runtime.GetMember(window, "m_bagcell");
                Type buttonType = Runtime.FindType("XiaWorld.UI.InGame.UI_Bnt_EquipItem");
                if (list == null || buttonType == null)
                {
                    Runtime.Log("ERROR: Could not resolve the native inventory cell list or button type.");
                    return;
                }

                object virtualValue = Runtime.GetMember(list, "_virtual");
                if (virtualValue != null && Convert.ToBoolean(virtualValue))
                {
                    Runtime.Log("ERROR: Cannot create the dedicated Storage Ring button from a virtual inventory list.");
                    return;
                }

                string defaultItem = Convert.ToString(Runtime.GetMember(list, "defaultItem"));
                if (String.IsNullOrEmpty(defaultItem))
                {
                    Runtime.Log("ERROR: Personal inventory list has no defaultItem for the Storage Ring button.");
                    return;
                }

                // Reuse the game's native button template, but move the new
                // instance out of m_bagcell so it does not consume an inventory cell.
                button = Runtime.Call(list, "AddItemFromPool");
                if (button == null || !buttonType.IsInstanceOfType(button))
                {
                    Runtime.Log("ERROR: AddItemFromPool did not create UI_Bnt_EquipItem for the Storage Ring.");
                    if (button != null)
                        Runtime.Call(list, "RemoveChildToPool", button);
                    return;
                }

                Runtime.Call(window, "AddChild", button);
                object parent = Runtime.GetMember(button, "parent");
                if (!Object.ReferenceEquals(parent, window))
                {
                    Runtime.Log("ERROR: Could not reparent the Storage Ring button into UI_WindowEquip.");
                    Runtime.Call(list, "RemoveChildToPool", button);
                    return;
                }

                float windowWidth = ToSingle(Runtime.GetMember(window, "width"), 563f);
                float buttonWidth = ToSingle(Runtime.GetMember(button, "width"), 64f);
                float x = Math.Max(0f, (windowWidth - buttonWidth) / 2f);

                // The screenshot's clear area is directly below the nameplate
                // and above the character portrait. Keep the native button size.
                Runtime.SetMember(button, "x", x);
                Runtime.SetMember(button, "y", 62f);
                Runtime.SetMember(button, "visible", true);
                Runtime.SetMember(button, "data", slot);

                object title = Runtime.GetMember(button, "m_title");
                if (title != null)
                    Runtime.SetMember(title, "text", "Storage Ring");

                buttons.Add(slot, button);
                Runtime.Log("Added a dedicated Storage Ring slot above the character; artifact slots were left unchanged.");
            }
            catch (Exception exception)
            {
                if (button != null && list != null)
                {
                    try
                    {
                        Runtime.Call(list, "RemoveChildToPool", button);
                    }
                    catch
                    {
                    }
                }

                Runtime.Log("Could not create dedicated Storage Ring equipment UI: " + exception);
            }
        }

        private static float ToSingle(object value, float fallback)
        {
            if (value == null)
                return fallback;

            try
            {
                return Convert.ToSingle(value);
            }
            catch
            {
                return fallback;
            }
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

}
