using System;
using System.Collections;
using System.Reflection;
using HarmonyLib;

namespace AdventureStorageRings.Patches
{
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
                Runtime.Log("Skipping patch because its ACS 1.268 target could not be resolved: " + exception);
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
                Runtime.Log("Skipping patch because its ACS 1.268 target could not be resolved: " + exception);
                return false;
            }
        }

        private static bool Prefix(object __instance, object[] __args, ref bool __result)
        {
            if (__args == null || __args.Length < 2)
                return true;

            object item = __args[0];
            if (!Runtime.IsStorageRing(item))
                return true;

            object slot = Runtime.GetStorageRingSlotKey();
            object equip = Runtime.GetMember(__instance, "Equip");
            if (slot == null || equip == null)
            {
                Runtime.Log("ERROR: Could not resolve custom equipment slot.");
                __result = false;
                return false;
            }

            // Match Npc.EquipItem's bag bookkeeping before calling its underlying
            // dictionary-backed equipment operation.
            object bag = Runtime.GetMember(__instance, "Bag");
            object inBag = Runtime.Call(bag, "ItemInBag", item);
            if (!(inBag is bool) || !(bool)inBag)
                Runtime.Call(bag, "AddItem", item, null);

            Runtime.Call(equip, "EquipItem", item, slot, false);
            Runtime.RefreshFromCurrentExpedition();
            Runtime.RefreshEquipmentPanel(__instance);
            __result = true;
            return false;
        }
    }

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
                Runtime.Log("Skipping patch because its ACS 1.268 target could not be resolved: " + exception);
                return false;
            }
        }

        private static void Postfix(object __instance, object[] __args)
        {
            try
            {
                if (__args == null || __args.Length == 0)
                    return;

                IDictionary buttons = Runtime.GetMember(__instance, "bnts") as IDictionary;
                object slot = Runtime.GetStorageRingSlotKey();
                if (buttons == null || slot == null || buttons.Contains(slot))
                    return;

                object window = __args[0];
                Type buttonType = Runtime.FindType("XiaWorld.UI.InGame.UI_Bnt_EquipItem");
                MethodInfo create = AccessTools.Method(buttonType, "CreateInstance");
                if (create == null)
                {
                    Runtime.Log("ERROR: UI_Bnt_EquipItem.CreateInstance was not found.");
                    return;
                }

                object button = create.Invoke(null, null);
                if (button == null)
                    return;

                Runtime.SetMember(button, "data", slot);

                // Add a new button below the horse slot. Position is a first-pass
                // layout and must be checked against the live 1.268 UI dimensions.
                object anchor = Runtime.GetMember(window, "m_horse");
                float x = Runtime.ToFloat(Runtime.GetMember(anchor, "x"), 0f);
                float y = Runtime.ToFloat(Runtime.GetMember(anchor, "y"), 0f);
                float width = Runtime.ToFloat(Runtime.GetMember(anchor, "width"), 48f);
                float height = Runtime.ToFloat(Runtime.GetMember(anchor, "height"), 48f);

                Runtime.Call(button, "SetXY", x, y + height + 6f);
                Runtime.Call(button, "SetSize", width, height);

                object title = Runtime.GetMember(button, "m_title");
                Runtime.SetMember(title, "text", "Storage Ring");

                MethodInfo addChild = FindAddChild(window.GetType(), button.GetType());
                if (addChild == null)
                {
                    Runtime.Log("ERROR: Could not find FairyGUI AddChild for equipment button.");
                    return;
                }

                addChild.Invoke(window, new object[] { button });

                MethodInfo clickMethod = AccessTools.Method(__instance.GetType(), "OnClick");
                object listener = Runtime.GetMember(button, "onClick");
                if (clickMethod != null && listener != null)
                    AttachClickHandler(listener, __instance, clickMethod);

                // Panel_Equpt.UpdateDate reads this enum-keyed dictionary and
                // handles both icon binding and normal unequip clicks.
                buttons.Add(slot, button);
            }
            catch (Exception exception)
            {
                Runtime.Log("Could not add equipment UI slot: " + exception);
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
                if (parameters.Length < 1 || !typeof(Delegate).IsAssignableFrom(parameters[0].ParameterType))
                    continue;

                Delegate callback = Delegate.CreateDelegate(parameters[0].ParameterType, target, handler);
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

        private static MethodInfo FindAddChild(Type parentType, Type childType)
        {
            MethodInfo[] methods = parentType.GetMethods(BindingFlags.Public | BindingFlags.NonPublic |
                BindingFlags.Instance);
            int i;
            for (i = 0; i < methods.Length; i++)
            {
                if (methods[i].Name != "AddChild")
                    continue;

                ParameterInfo[] parameters = methods[i].GetParameters();
                if (parameters.Length == 1 && parameters[0].ParameterType.IsAssignableFrom(childType))
                    return methods[i];
            }

            return null;
        }
    }
}
