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
            return AccessTools.Method(type, "CheckCanUse");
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
            return AccessTools.Method(type, "EquipItem");
        }

        private static bool Prefix(object __instance, object[] __args, ref bool __result)
        {
            if (__args == null || __args.Length < 2)
                return true;

            object item = __args[0];
            if (!Runtime.IsStorageRing(item))
                return true;

            object equip = Runtime.GetMember(__instance, "Equip");
            Type slotType = Runtime.FindType("XiaWorld.g_emEquipType");
            object slot = Enum.ToObject(slotType, Runtime.StorageRingSlot);

            // Npc.EquipItem validates built-in slot ranges. Calling the underlying
            // dictionary-backed equipment method bypasses only that range check;
            // it still performs the game's normal equip bookkeeping and save path.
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
            return AccessTools.Constructor(panelType, new Type[] { windowType });
        }

        private static void Postfix(object __instance, object[] __args)
        {
            try
            {
                if (__args == null || __args.Length == 0)
                    return;

                IDictionary buttons = Runtime.GetMember(__instance, "bnts") as IDictionary;
                if (buttons == null || buttons.Contains(Runtime.StorageRingSlot))
                    return;

                object window = __args[0];
                Type buttonType = Runtime.FindType("XiaWorld.UI.InGame.UI_Bnt_EquipItem");
                MethodInfo create = AccessTools.Method(buttonType, "CreateInstance");
                if (create == null)
                    return;

                object button = create.Invoke(null, null);
                if (button == null)
                    return;

                Type enumType = Runtime.FindType("XiaWorld.g_emEquipType");
                object slot = Enum.ToObject(enumType, Runtime.StorageRingSlot);
                Runtime.SetMember(button, "data", slot);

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
                if (addChild != null)
                    addChild.Invoke(window, new object[] { button });

                Type callbackType = Runtime.FindType("FairyGUI.EventCallback1");
                Type panelType = __instance.GetType();
                MethodInfo clickMethod = AccessTools.Method(panelType, "OnClick");
                object listener = Runtime.GetMember(button, "onClick");
                if (callbackType != null && clickMethod != null && listener != null)
                {
                    Delegate click = Delegate.CreateDelegate(callbackType, __instance, clickMethod);
                    MethodInfo add = AccessTools.Method(listener.GetType(), "Add");
                    if (add != null)
                        add.Invoke(listener, new object[] { click });
                }

                buttons.Add(Runtime.StorageRingSlot, button);
            }
            catch (Exception exception)
            {
                Runtime.Log("Could not add equipment UI slot: " + exception);
            }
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
