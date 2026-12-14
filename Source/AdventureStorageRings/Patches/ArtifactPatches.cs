using System;
using System.Reflection;
using HarmonyLib;

namespace AdventureStorageRings.Patches
{
    // ThingMgr.AddFaBao runs after vanilla artifact tier/quality calculations.
    // Only the ASR base item is converted; all other artifact output is untouched.
    [HarmonyPatch]
    internal static class AddFaBaoPatch
    {
        private static MethodBase TargetMethod()
        {
            Type type = Runtime.FindType("XiaWorld.ThingMgr");
            return AccessTools.Method(type, "AddFaBao");
        }

        private static void Postfix(object[] __args, object __result)
        {
            if (__args == null || __args.Length == 0)
                return;
            if (!Runtime.IsStorageRingBase(__args[0]))
                return;
            if (__result == null)
                return;

            Runtime.ConvertArtifactIntoStorageRing(__result);
        }
    }

    [HarmonyPatch]
    internal static class AddSpecialAbilitiesPatch
    {
        private static MethodBase TargetMethod()
        {
            Type type = Runtime.FindType("XiaWorld.ToilRefining");
            return AccessTools.Method(type, "AddSpecialAbilities");
        }

        private static bool Prefix(object __0)
        {
            if (!Runtime.IsStorageRing(__0))
                return true;

            // MakeFaBao assigns a random combat-artifact name after AddFaBao.
            // Replace it here, after the vanilla name assignment, and suppress
            // combat-specific random abilities for the non-combat ring.
            Runtime.SetStorageRingDisplayName(__0);
            return false;
        }
    }

    [HarmonyPatch]
    internal static class GodArtifactRegistrationPatch
    {
        private static MethodBase TargetMethod()
        {
            Type type = Runtime.FindType("XiaWorld.GodPractice");
            return AccessTools.Method(type, "UpdateGodFabaoData");
        }

        private static bool Prefix(object __0)
        {
            // Storage rings are not God combat artifacts and must not enter the
            // GodPractice artifact registry.
            return !Runtime.IsStorageRing(__0);
        }
    }

    [HarmonyPatch]
    internal static class StorageRingSpecialFlagsPatch
    {
        private static MethodBase TargetMethod()
        {
            Type type = Runtime.FindType("XiaWorld.Thing");
            return AccessTools.Method(type, "SetSpecialFlag", new Type[] { typeof(int), typeof(int) });
        }

        private static bool Prefix(object __instance, int __0)
        {
            if (Runtime.IsStorageRing(__instance) && (__0 == 10028 || __0 == 10027))
                return false;

            return true;
        }
    }
}
