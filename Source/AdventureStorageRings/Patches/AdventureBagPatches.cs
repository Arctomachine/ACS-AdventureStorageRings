using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace AdventureStorageRings.Patches
{
    internal static class CharacterBagCellTranspiler
    {
        internal static IEnumerable<CodeInstruction> ReplaceCellEnd(
            IEnumerable<CodeInstruction> instructions,
            MethodInfo replacement,
            string patchName)
        {
            int replacements = 0;

            foreach (CodeInstruction instruction in instructions)
            {
                if (replacements == 0 &&
                    instruction.opcode == OpCodes.Ldc_I4 &&
                    instruction.operand is int &&
                    (int)instruction.operand == 2007)
                {
                    CodeInstruction loadThis = new CodeInstruction(OpCodes.Ldarg_0);
                    loadThis.labels.AddRange(instruction.labels);
                    loadThis.blocks.AddRange(instruction.blocks);
                    yield return loadThis;
                    yield return new CodeInstruction(OpCodes.Call, replacement);
                    replacements++;
                }
                else
                {
                    yield return instruction;
                }
            }

            if (replacements != 1)
                Runtime.Log("WARNING: " + patchName + " expected one 2007 cell bound, replaced " + replacements + ".");
            else
                Runtime.Log("Patched " + patchName + " with character-specific cell bounds.");
        }
    }

    [HarmonyPatch]
    internal static class NpcGetBagCellFreePatch
    {
        private static MethodBase TargetMethod()
        {
            Type type = Runtime.FindType("XiaWorld.Npc");
            return AccessTools.Method(type, "GetBagCellFree", Type.EmptyTypes);
        }

        private static bool Prepare()
        {
            return TargetMethod() != null;
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return CharacterBagCellTranspiler.ReplaceCellEnd(
                instructions,
                AccessTools.Method(typeof(Runtime), "GetNpcBagCellEnd"),
                "Npc.GetBagCellFree");
        }
    }

    [HarmonyPatch]
    internal static class NpcGetBagCellPatch
    {
        private static MethodBase TargetMethod()
        {
            Type type = Runtime.FindType("XiaWorld.Npc");
            return AccessTools.Method(type, "GetBagCell", Type.EmptyTypes);
        }

        private static bool Prepare()
        {
            return TargetMethod() != null;
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return CharacterBagCellTranspiler.ReplaceCellEnd(
                instructions,
                AccessTools.Method(typeof(Runtime), "GetNpcBagCellEnd"),
                "Npc.GetBagCell");
        }
    }

    [HarmonyPatch]
    internal static class NpcDropBagCellPatch
    {
        private static MethodBase TargetMethod()
        {
            Type type = Runtime.FindType("XiaWorld.Npc");
            return AccessTools.Method(type, "DropBagCell", Type.EmptyTypes);
        }

        private static bool Prepare()
        {
            return TargetMethod() != null;
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return CharacterBagCellTranspiler.ReplaceCellEnd(
                instructions,
                AccessTools.Method(typeof(Runtime), "GetNpcBagCellDropEnd"),
                "Npc.DropBagCell");
        }
    }

    // m_bagcell is a native FairyGUI.GList. Increasing numItems uses its
    // configured default item, so Panel_Equpt.UpdateDate can register the new
    // children in bnts and attach its normal tooltip/click handlers.
    [HarmonyPatch]
    internal static class CharacterBagCellUiPatch
    {
        private static MethodBase TargetMethod()
        {
            Type type = Runtime.FindType("Panel_Equpt");
            return AccessTools.Method(type, "UpdateDate", Type.EmptyTypes);
        }

        private static bool Prepare()
        {
            return TargetMethod() != null;
        }

        private static void Prefix(object __instance)
        {
            try
            {
                Runtime.PrepareCharacterBagCellUi(__instance);
            }
            catch (Exception exception)
            {
                Runtime.Log("Could not prepare expanded character inventory UI: " + exception);
            }
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return CharacterBagCellTranspiler.ReplaceCellEnd(
                instructions,
                AccessTools.Method(typeof(Runtime), "GetPanelBagCellDisplayEnd"),
                "Panel_Equpt.UpdateDate tooltip range");
        }
    }

    [HarmonyPatch]
    internal static class CharacterBagCellClickPatch
    {
        private static MethodBase TargetMethod()
        {
            Type type = Runtime.FindType("Panel_Equpt");
            Type eventType = Runtime.FindType("FairyGUI.EventContext");
            if (type == null || eventType == null)
                return null;

            return AccessTools.Method(type, "OnClick", new Type[] { eventType });
        }

        private static bool Prepare()
        {
            return TargetMethod() != null;
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return CharacterBagCellTranspiler.ReplaceCellEnd(
                instructions,
                AccessTools.Method(typeof(Runtime), "GetPanelBagCellClickMax"),
                "Panel_Equpt.OnClick cell range");
        }
    }
}