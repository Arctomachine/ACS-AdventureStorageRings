using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace AdventureStorageRings.Patches
{
    [HarmonyPatch]
    internal static class EnterRpgWorldPatch
    {
        private static MethodBase TargetMethod()
        {
            Type type = Runtime.FindType("XiaWorld.RPGMapMgr");
            return AccessTools.Method(type, "EnterRPGWorld");
        }

        private static void Prefix(object[] __args)
        {
            if (__args != null && __args.Length > 0)
                Runtime.SetActiveCapacityFromNpcs(__args[0] as IEnumerable);
        }
    }

    [HarmonyPatch]
    internal static class LeaveRpgWorldPatch
    {
        private static MethodBase TargetMethod()
        {
            Type type = Runtime.FindType("XiaWorld.RPGMapMgr");
            return AccessTools.Method(type, "LeaveRPGWorld");
        }

        private static void Prefix()
        {
            Runtime.ResetActiveCapacity();
        }
    }

    [HarmonyPatch]
    internal static class BagUpdatePatch
    {
        private static MethodBase TargetMethod()
        {
            Type type = Runtime.FindType("XiaWorld.RPGMapMgr");
            return AccessTools.Method(type, "BagUpdate");
        }

        private static void Postfix()
        {
            Runtime.RefreshFromCurrentExpedition();
        }
    }

    [HarmonyPatch]
    internal static class DeserializeBagPatch
    {
        private static MethodBase TargetMethod()
        {
            Type type = Runtime.FindType("XiaWorld.RPGMapMgr");
            return AccessTools.Method(type, "DeserializeBag");
        }

        private static void Prefix()
        {
            Runtime.EnsureBagCanLoadSavedItems();
        }
    }

    [HarmonyPatch]
    internal static class AddBagThingPatch
    {
        private static MethodBase TargetMethod()
        {
            Type type = Runtime.FindType("XiaWorld.RPGMapMgr");
            return AccessTools.Method(type, "AddBagThing");
        }

        private static bool Prefix(object __instance, object[] __args)
        {
            if (__args == null || __args.Length < 2)
                return true;

            int index = Runtime.ToInt(__args[1], -1);
            if (index < Runtime.VanillaAdventureSlots)
                return true;

            Array bags = Runtime.GetMember(__instance, "bags") as Array;
            if (index < 0 || index >= Runtime.ActiveCapacity || bags == null || index >= bags.Length)
                return false;

            // Do not overwrite an occupied slot; the caller must keep or retry
            // the item rather than lose it.
            if (bags.GetValue(index) != null)
                return false;

            bags.SetValue(__args[0], index);
            return false;
        }
    }

    [HarmonyPatch]
    internal static class PickBagThingCapacityPatch
    {
        private static MethodBase TargetMethod()
        {
            Type type = Runtime.FindType("XiaWorld.RPGMapMgr");
            return AccessTools.Method(type, "PickBagThing");
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> source = new List<CodeInstruction>(instructions);
            MethodInfo instanceGetter = AccessTools.PropertyGetter(Runtime.FindType("XiaWorld.RPGMapMgr"), "Instance");
            FieldInfo bagsField = AccessTools.Field(Runtime.FindType("XiaWorld.RPGMapMgr"), "bags");
            MethodInfo getCapacity = AccessTools.Method(typeof(Runtime), "GetActiveBagCapacity");
            int replacements = 0;
            int i;

            for (i = 0; i < source.Count; i++)
            {
                if (i + 3 < source.Count &&
                    source[i].opcode == OpCodes.Call &&
                    source[i].operand == instanceGetter &&
                    source[i + 1].opcode == OpCodes.Ldfld &&
                    source[i + 1].operand == bagsField &&
                    source[i + 2].opcode == OpCodes.Ldlen &&
                    source[i + 3].opcode == OpCodes.Conv_I4)
                {
                    yield return new CodeInstruction(OpCodes.Call, getCapacity);
                    i += 3;
                    replacements++;
                }
                else
                {
                    yield return source[i];
                }
            }

            if (replacements == 0)
                Runtime.Log("WARNING: PickBagThing capacity transpiler found no matching array-length check.");
            else
                Runtime.Log("Patched PickBagThing active-capacity check.");
        }
    }

    [HarmonyPatch]
    internal static class DeleteBagThingAllocatedLengthPatch
    {
        private static MethodBase TargetMethod()
        {
            Type type = Runtime.FindType("XiaWorld.RPGMapMgr");
            return AccessTools.Method(type, "DeleBagThing");
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            int replacements = 0;
            MethodInfo getLength = AccessTools.Method(typeof(Runtime), "GetAllocatedBagLength");

            foreach (CodeInstruction instruction in instructions)
            {
                if (replacements == 0 &&
                    instruction.opcode == OpCodes.Ldc_I4_S &&
                    Convert.ToInt32(instruction.operand) == Runtime.VanillaAdventureSlots)
                {
                    yield return new CodeInstruction(OpCodes.Call, getLength);
                    replacements++;
                }
                else
                {
                    yield return instruction;
                }
            }

            if (replacements == 0)
                Runtime.Log("WARNING: DeleBagThing allocated-length transpiler found no 15-slot guard.");
            else
                Runtime.Log("Patched DeleBagThing so previously allocated overflow slots remain removable.");
        }
    }

    [HarmonyPatch]
    internal static class AdventureBagUiPatch
    {
        private static MethodBase TargetMethod()
        {
            Type type = Runtime.FindType("Wnd_RPGMapBags");
            return AccessTools.Method(type, "Uplist");
        }

        private static void Postfix(object __instance)
        {
            object list = Runtime.GetMember(__instance, "BagsList");
            if (list != null)
                Runtime.SetMember(list, "numItems", Runtime.GetBagDisplayCount());
        }
    }
}
