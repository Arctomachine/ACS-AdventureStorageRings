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
                Runtime.Log("Skipping PickBagThing capacity patch: " + exception);
                return false;
            }
        }

        // PickBagThing uses RPGMapMgr.bags.Length as its loop bound. Temporarily
        // expose only the active prefix of the array to the vanilla method. This
        // avoids a brittle IL transpiler and ensures that a previously expanded
        // backing array cannot increase collection capacity after a ring is
        // removed. Finalizer copies any changes back and restores the full array,
        // leaving occupied overflow slots intact and removable.
        private static void Prefix(object __instance, out Array __state)
        {
            __state = null;
            Runtime.EnsureBagAllocated(Runtime.ActiveCapacity);

            Array original = Runtime.GetMember(__instance, "bags") as Array;
            if (original == null || original.Length <= Runtime.ActiveCapacity)
                return;

            Type elementType = original.GetType().GetElementType();
            Array activeView = Array.CreateInstance(elementType, Runtime.ActiveCapacity);
            Array.Copy(original, activeView, Runtime.ActiveCapacity);

            if (Runtime.SetMember(__instance, "bags", activeView))
                __state = original;
            else
                Runtime.Log("ERROR: Could not install active adventure-bag view.");
        }

        private static Exception Finalizer(object __instance, Array __state, Exception __exception)
        {
            if (__state != null)
            {
                Array activeView = Runtime.GetMember(__instance, "bags") as Array;
                Array restored = __state;

                // A capacity change may have expanded the array while the
                // temporary view was installed. Preserve the larger length and
                // all entries in both arrays in that unusual re-entrant case.
                if (activeView != null && activeView.Length > restored.Length)
                {
                    restored = Array.CreateInstance(
                        restored.GetType().GetElementType(), activeView.Length);
                    Array.Copy(__state, restored, __state.Length);
                }

                if (activeView != null)
                {
                    int copyCount = Math.Min(activeView.Length, restored.Length);
                    Array.Copy(activeView, restored, copyCount);
                }

                if (!Runtime.SetMember(__instance, "bags", restored))
                    Runtime.Log("ERROR: Could not restore the full adventure-bag array.");

                Runtime.EnsureBagAllocated(Runtime.ActiveCapacity);

                // Refresh after restoring the backing array so occupied overflow
                // slots remain visible even if a game event refreshed the UI while
                // PickBagThing was running against the temporary active view.
                Runtime.RefreshAdventureBagUi();
            }

            return __exception;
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
                    CodeInstruction replacement = new CodeInstruction(OpCodes.Call, getLength);
                    replacement.labels.AddRange(instruction.labels);
                    replacement.blocks.AddRange(instruction.blocks);
                    yield return replacement;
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
