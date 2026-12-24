namespace AdventureStorageRings
{
    public static class PatchBootstrap
    {
        private static bool initialized;

        public static void Apply()
        {
            if (initialized)
                return;

            initialized = true;

            // ModLoaderLite 4.1 has already discovered and installed the
            // HarmonyPatch classes in this assembly under its assembly owner
            // ID (Arctomachine.AdventureStorageRings). Calling PatchAll here
            // would install every patch a second time under another owner.
            Runtime.Log("ModLoaderLite-installed Harmony patches are active; duplicate PatchAll skipped.");
        }
    }
}
