using System;
using System.Reflection;
using HarmonyLib;

namespace AdventureStorageRings.Patches
{
    [HarmonyPatch]
    internal static class AddFaBaoPatch
    {
        private static MethodBase TargetMethod()
        {
            Type type = Runtime.FindType("XiaWorld.ThingMgr");
            return AccessTools.Method(type, "AddFaBao");
        }

        private static void Postfix(object[] __args, ref object __result)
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
            // The base game's random combat-artifact abilities are not applicable
            // to the finished storage ring.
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
