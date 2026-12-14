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
            Type manager = Runtime.FindType("XiaWorld.ThingMgr");
            Type item = Runtime.FindType("XiaWorld.ItemThing");
            Type label = Runtime.FindType("XiaWorld.g_emItemLable");
            if (manager == null || item == null || label == null)
                return null;

            return AccessTools.Method(manager, "AddFaBao",
                new Type[] { item, label, typeof(float), typeof(float), typeof(float), typeof(bool) });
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
            if (__args != null && __args.Length > 0 && Runtime.IsStorageRingBase(__args[0]))
                Runtime.BeginArtifactConversion();
        }

        private static void Postfix(object[] __args, object __result)
        {
            if (__args == null || __args.Length == 0)
                return;
            if (!Runtime.IsStorageRingBase(__args[0]))
                return;
            if (__result == null)
            {
                Runtime.Log("ERROR: Vanilla AddFaBao returned null for the Storage Ring Base.");
                return;
            }

            Runtime.ConvertArtifactIntoStorageRing(__result);
        }
    }

    [HarmonyPatch]
    internal static class AddSpecialAbilitiesPatch
    {
        private static MethodBase TargetMethod()
        {
            Type type = Runtime.FindType("XiaWorld.ToilRefining");
            Type item = Runtime.FindType("XiaWorld.ItemThing");
            if (type == null || item == null)
                return null;

            return AccessTools.Method(type, "AddSpecialAbilities", new Type[] { item });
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

        private static bool Prefix(object __0, ref bool __result)
        {
            if (!Runtime.IsStorageRing(__0))
                return true;

            // MakeFaBao assigns a random combat-artifact name after AddFaBao.
            // Replace it and suppress combat-only ability generation. Report
            // the operation as handled so callers do not treat the ring as a
            // failed artifact creation.
            Runtime.SetStorageRingDisplayName(__0);
            __result = true;
            return false;
        }
    }

    [HarmonyPatch]
    internal static class GodArtifactRegistrationPatch
    {
        private static MethodBase TargetMethod()
        {
            Type type = Runtime.FindType("XiaWorld.GodPractice");
            if (type == null)
                return null;

            // ACS 1.268 method is parameterless and uses the active god artifact
            // state. The conversion flag scopes suppression to our current craft.
            return AccessTools.Method(type, "UpdateGodFabaoData", Type.EmptyTypes);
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

        private static bool Prefix()
        {
            return !Runtime.IsConvertingStorageRingArtifact;
        }
    }

    [HarmonyPatch]
    internal static class FinishArtifactConversionPatch
    {
        private static MethodBase TargetMethod()
        {
            Type type = Runtime.FindType("XiaWorld.ToilRefining");
            if (type == null)
                return null;

            return AccessTools.Method(type, "MakeFaBao", new Type[] { typeof(bool) });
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

        private static Exception Finalizer(Exception __exception)
        {
            // Clear the scoped flag even if the vanilla artifact job throws.
            Runtime.EndArtifactConversion();
            return __exception;
        }
    }

    [HarmonyPatch]
    internal static class StorageRingSpecialFlagsPatch
    {
        private static MethodBase TargetMethod()
        {
            Type type = Runtime.FindType("XiaWorld.Thing");
            if (type == null)
                return null;

            return AccessTools.Method(type, "SetSpecialFlag", new Type[] { typeof(int), typeof(int) });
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

        private static bool Prefix(object __instance, int __0)
        {
            if ((Runtime.IsConvertingStorageRingArtifact || Runtime.IsStorageRing(__instance)) &&
                (__0 == 10028 || __0 == 10027))
                return false;

            return true;
        }
    }
}
