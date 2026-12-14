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
            Type npcType = Runtime.FindType("XiaWorld.Npc");
            if (type == null || npcType == null)
                return null;

            Type npcListType = typeof(List<>).MakeGenericType(npcType);
            return AccessTools.Method(type, "EnterRPGWorld",
                new Type[] { npcListType, typeof(string), typeof(string) });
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

        private static void Prefix()
        {
            // Expand before vanilla restores saved itemPacks[index] entries.
            Runtime.EnsureBagCanLoadSavedItems();
        }
    }

    [HarmonyPatch]
    internal static class AddBagThingPatch
    {
        private static MethodBase TargetMethod()
        {
            Type type = Runtime.FindType("XiaWorld.RPGMapMgr");
            Type itemType = Runtime.FindType("XiaWorld.ItemThing");
            if (type == null || itemType == null)
                return null;

            return AccessTools.Method(type, "AddBagThing", new Type[] { itemType, typeof(int) });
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

        private static bool Prefix(object __instance, object[] __args)
        {
            if (__args == null || __args.Length < 2)
                return true;

            int index = Runtime.ToInt(__args[1], -1);
            if (index < Runtime.VanillaAdventureSlots)
                return true;

            Runtime.EnsureBagAllocated(Runtime.ActiveCapacity);
            Array bags = Runtime.GetMember(__instance, "bags") as Array;
            if (index < 0 || index >= Runtime.ActiveCapacity || bags == null || index >= bags.Length)
                return false;

            // Do not overwrite an occupied slot; the source item remains with its
            // caller and can be retried/collected elsewhere.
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
            Type itemType = Runtime.FindType("XiaWorld.ItemThing");
            if (type == null || itemType == null)
                return null;

            return AccessTools.Method(type, "PickBagThing", new Type[] { itemType });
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

        private static void Prefix()
        {
            Runtime.EnsureBagAllocated(Runtime.ActiveCapacity);
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> source = new List<CodeInstruction>(instructions);
            Type mapType = Runtime.FindType("XiaWorld.RPGMapMgr");
            MethodInfo instanceGetter = AccessTools.PropertyGetter(mapType, "Instance");
            FieldInfo bagsField = AccessTools.Field(mapType, "bags");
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

            if (replacements != 1)
                Runtime.Log("WARNING: PickBagThing transpiler expected one array-length check, replaced " +
                    replacements + ".");
            else
                Runtime.Log("Patched PickBagThing to use active expedition capacity.");
        }
    }

    [HarmonyPatch]
    internal static class DeleteBagThingAllocatedLengthPatch
    {
        private static MethodBase TargetMethod()
        {
            Type type = Runtime.FindType("XiaWorld.RPGMapMgr");
            return AccessTools.Method(type, "DeleBagThing",
                new Type[] { typeof(int), typeof(bool), typeof(bool) });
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

            if (replacements != 1)
                Runtime.Log("WARNING: DeleBagThing transpiler expected one 15-slot guard, replaced " +
                    replacements + ".");
            else
                Runtime.Log("Patched DeleBagThing to keep allocated overflow slots removable.");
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

        private static void Postfix(object __instance)
        {
            object list = Runtime.GetMember(__instance, "BagsList");
            if (list != null)
                Runtime.SetMember(list, "numItems", Runtime.GetBagDisplayCount());
        }
    }
}
