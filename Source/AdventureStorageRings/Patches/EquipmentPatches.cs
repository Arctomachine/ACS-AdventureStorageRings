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
            if (__args == null || __args.Length < 2)
                return;

            if (!Runtime.IsStorageRing(__args[0]))
                return;

            object slot = Runtime.GetStorageRingSlotKey();
            if (slot == null)
            {
                Runtime.Log("ERROR: Could not resolve g_emEquipType value 9.");
                return;
            }

            // Do not skip the original method: it performs all ordinary
            // validation, inventory transfer, events and dictionary writes.
            __args[1] = slot;
        }

        private static void Postfix(object __instance, object[] __args, bool __result)
        {
            if (__args != null && __args.Length > 0 &&
                Runtime.IsStorageRing(__args[0]) && __result)
            {
                Runtime.RefreshCharacterEquipmentUi(__instance);
            }
        }
    }

    // The generated equipment window already contains an unused m_treasure1
    // UI_Bnt_EquipItem component. Reuse it instead of constructing a new
    // FairyGUI component, so the button stays inside the original layout.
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
            try
            {
                IDictionary buttons = Runtime.GetMember(__instance, "bnts") as IDictionary;
                object slot = Runtime.GetStorageRingSlotKey();
                object window = Runtime.GetMember(__instance, "UIInfo");
                if (buttons == null || slot == null || window == null || buttons.Contains(slot))
                    return;

                object button = Runtime.GetMember(window, "m_treasure1");
                if (button == null)
                {
                    Runtime.Log("ERROR: UI_WindowEquip.m_treasure1 is unavailable.");
                    return;
                }

                Runtime.SetMember(button, "data", slot);
                Runtime.SetMember(button, "visible", true);

                object title = Runtime.GetMember(button, "m_title");
                if (title != null)
                    Runtime.SetMember(title, "text", "Storage Ring");

                MethodInfo clickMethod = AccessTools.Method(__instance.GetType(), "OnClick");
                object listener = Runtime.GetMember(button, "onClick");
                if (clickMethod == null || listener == null)
                {
                    Runtime.Log("ERROR: Could not resolve equipment button click handler.");
                    return;
                }

                AttachClickHandler(listener, __instance, clickMethod);
                buttons.Add(slot, button);
                Runtime.Log("Registered the Storage Ring equipment slot using the unused treasure1 UI component.");
            }
            catch (Exception exception)
            {
                Runtime.Log("Could not register Storage Ring equipment UI: " + exception);
            }
        }

        private static void AttachClickHandler(object listener, object target, MethodInfo handler)
        {
            MethodInfo[] methods = listener.GetType().GetMethods(
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            int i;
            for (i = 0; i < methods.Length; i++)
            {
                if (methods[i].Name != "Add")
                    continue;

                ParameterInfo[] parameters = methods[i].GetParameters();
                if (parameters.Length < 1 ||
                    !typeof(Delegate).IsAssignableFrom(parameters[0].ParameterType))
                    continue;

                Delegate callback = Delegate.CreateDelegate(
                    parameters[0].ParameterType, target, handler);
                object[] arguments = new object[parameters.Length];
                arguments[0] = callback;

                int p;
                for (p = 1; p < parameters.Length; p++)
                {
                    if (parameters[p].ParameterType.IsValueType)
                        arguments[p] = Activator.CreateInstance(parameters[p].ParameterType);
                    else
                        arguments[p] = null;
                }

                methods[i].Invoke(listener, arguments);
                return;
            }

            Runtime.Log("WARNING: No compatible FairyGUI event Add(delegate, ...) overload was found.");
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
                Runtime.RefreshCurrentCharacterEquipmentUi();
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
                Runtime.RefreshCurrentCharacterEquipmentUi();
        }
    }

}
