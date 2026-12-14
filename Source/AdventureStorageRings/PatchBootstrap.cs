using System;
using System.Reflection;
using HarmonyLib;

namespace AdventureStorageRings
{
    public static class PatchBootstrap
    {
        private static bool applied;
        private static Harmony harmony;

        public static void Apply()
        {
            if (applied)
                return;

            harmony = new Harmony("Arctomachine.ACS.AdventureStorageRings");
            harmony.PatchAll(Assembly.GetExecutingAssembly());
            applied = true;
            Runtime.Log("Harmony patches installed for ACS 1.268.");
        }
    }
}
