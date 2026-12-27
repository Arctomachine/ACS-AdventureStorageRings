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

        // Replace vanilla's restricted-mode test (2000..2007) with an
        // explicit allow check for the Storage Ring slot plus this character's
        // visible personal inventory cells. Other equipment slots stay blocked.
        internal static IEnumerable<CodeInstruction> ReplaceRestrictedClickRange(
            IEnumerable<CodeInstruction> instructions,
            MethodInfo replacement,
            string patchName)
        {
            List<CodeInstruction> source = new List<CodeInstruction>(instructions);
            int upperIndex = -1;
            int lowerIndex = -1;
            int i;

            for (i = 2; i + 1 < source.Count; i++)
            {
                if (source[i].opcode == OpCodes.Ldc_I4 &&
                    source[i].operand is int &&
                    (int)source[i].operand == 2007 &&
                    source[i - 2].opcode == OpCodes.Ldloc_0 &&
                    source[i - 1].opcode == OpCodes.Ldfld &&
                    (source[i + 1].opcode == OpCodes.Bgt || source[i + 1].opcode == OpCodes.Bgt_S))
                {
                    upperIndex = i;
                    break;
                }
            }

            if (upperIndex >= 0)
            {
                for (i = upperIndex + 1; i + 1 < source.Count; i++)
                {
                    if (source[i].opcode == OpCodes.Ldc_I4 &&
                        source[i].operand is int &&
                        (int)source[i].operand == 2000 &&
                        source[i - 2].opcode == OpCodes.Ldloc_0 &&
                        source[i - 1].opcode == OpCodes.Ldfld &&
                        (source[i + 1].opcode == OpCodes.Blt || source[i + 1].opcode == OpCodes.Blt_S))
                    {
                        lowerIndex = i;
                        break;
                    }
                }
            }

            if (upperIndex < 0 || lowerIndex < 0 || replacement == null)
            {
                Runtime.Log("WARNING: " + patchName + " could not locate the expected restricted-mode slot range.");
                foreach (CodeInstruction instruction in source)
                    yield return instruction;
                yield break;
            }

            int start = upperIndex - 2;
            int end = lowerIndex + 1;
            object rejectTarget = source[upperIndex + 1].operand;

            // A branch may enter this range only at its first instruction in
            // the ACS 1.268 method. Refuse to rewrite if the matched interior
            // contains another branch target or exception boundary.
            for (i = start + 1; i <= end; i++)
            {
                if (source[i].labels.Count > 0 || source[i].blocks.Count > 0)
                {
                    Runtime.Log("WARNING: " + patchName + " found an interior control-flow boundary; leaving the original method unchanged.");
                    foreach (CodeInstruction instruction in source)
                        yield return instruction;
                    yield break;
                }
            }

            CodeInstruction loadPanel = new CodeInstruction(OpCodes.Ldarg_0);
            loadPanel.labels.AddRange(source[start].labels);
            loadPanel.blocks.AddRange(source[start].blocks);

            List<CodeInstruction> replacementBlock = new List<CodeInstruction>();
            replacementBlock.Add(loadPanel);
            replacementBlock.Add(new CodeInstruction(OpCodes.Ldloc_0));
            replacementBlock.Add(new CodeInstruction(OpCodes.Ldfld, source[upperIndex - 1].operand));
            replacementBlock.Add(new CodeInstruction(OpCodes.Conv_I4));
            replacementBlock.Add(new CodeInstruction(OpCodes.Call, replacement));
            replacementBlock.Add(new CodeInstruction(OpCodes.Brfalse, rejectTarget));

            for (i = 0; i < start; i++)
                yield return source[i];

            for (i = 0; i < replacementBlock.Count; i++)
                yield return replacementBlock[i];

            for (i = end + 1; i < source.Count; i++)
                yield return source[i];

            Runtime.Log("Patched " + patchName + " to allow Storage Ring slot 9 and active/overflow personal bag cells.");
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

    // RPGMapMgr.MarkCarryOutItem calls GetEquipAll(false, false).
    // Vanilla GetEquipAll scans only 2001..2006 because its exclusive bound
    // is hard-coded to 2007. Extend that scan to the owner's active capacity
    // and any occupied overflow cells so those items are tracked for return.
    [HarmonyPatch]
    internal static class NpcEquipGetEquipAllPatch
    {
        private static MethodBase TargetMethod()
        {
            Type type = Runtime.FindType("XiaWorld.NpcEquipData");
            if (type == null)
                return null;

            return AccessTools.Method(
                type,
                "GetEquipAll",
                new Type[] { typeof(bool), typeof(bool) });
        }

        private static bool Prepare()
        {
            return TargetMethod() != null;
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return CharacterBagCellTranspiler.ReplaceCellEnd(
                instructions,
                AccessTools.Method(typeof(Runtime), "GetEquipDataBagCellDisplayEnd"),
                "NpcEquipData.GetEquipAll carry-out scan");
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

    // Scroll only the character's expanded inventory when its own list is
    // under the pointer. Stop bubbling so the character preview does not rotate
    // from the same mouse-wheel event.
    [HarmonyPatch]
    internal static class CharacterBagCellMouseWheelPatch
    {
        private static MethodBase TargetMethod()
        {
            Type paneType = Runtime.FindType("FairyGUI.ScrollPane");
            Type eventType = Runtime.FindType("FairyGUI.EventContext");
            if (paneType == null || eventType == null)
                return null;

            return AccessTools.Method(paneType, "__mouseWheel", new Type[] { eventType });
        }

        private static bool Prepare()
        {
            try
            {
                MethodBase method = TargetMethod();
                if (method == null)
                    Runtime.Log("WARNING: Could not resolve FairyGUI.ScrollPane.__mouseWheel; inventory mouse-wheel scrolling is unavailable.");
                return method != null;
            }
            catch (Exception exception)
            {
                Runtime.Log("Skipping character bag mouse-wheel patch: " + exception);
                return false;
            }
        }

        private static void Prefix(object __instance, object __0)
        {
            Runtime.StopCharacterPreviewWheelRotation(__instance, __0);
        }
    }

    // m_bagcell is a regular FairyGUI.GList. The prefix creates native pooled
    // default-item children before UpdateDate registers and binds them.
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

        private static void Postfix(object __instance)
        {
            try
            {
                Runtime.FinalizeCharacterBagCellUi(__instance);
            }
            catch (Exception exception)
            {
                Runtime.Log("Could not finalize expanded character inventory UI: " + exception);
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
            return CharacterBagCellTranspiler.ReplaceRestrictedClickRange(
                instructions,
                AccessTools.Method(typeof(Runtime), "IsPanelEquipmentClickAllowed"),
                "Panel_Equpt.OnClick restricted slot range");
        }
    }
}