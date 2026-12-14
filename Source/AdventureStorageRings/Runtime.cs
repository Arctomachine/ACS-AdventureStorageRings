using System;
using System.Collections;
using System.Reflection;
using HarmonyLib;

namespace AdventureStorageRings
{
    internal static class Runtime
    {
        internal const string BaseDefName = "ASR_StorageRingBase";
        internal const string RingDefName = "ASR_StorageRing";
        internal const int StorageRingSlot = 9;
        internal const int VanillaAdventureSlots = 15;
        internal const int MinTier = 1;
        internal const int MaxTier = 12;
        internal const int MaxPartyMembers = 12;

        private static int activeCapacity = VanillaAdventureSlots;
        private static bool convertingStorageRingArtifact;

        internal static bool IsConvertingStorageRingArtifact
        {
            get { return convertingStorageRingArtifact; }
        }

        internal static void EndArtifactConversion()
        {
            convertingStorageRingArtifact = false;
        }

        internal static int ActiveCapacity
        {
            get
            {
                return activeCapacity < VanillaAdventureSlots
                    ? VanillaAdventureSlots
                    : activeCapacity;
            }
        }

        internal static Type FindType(string fullName)
        {
            return AccessTools.TypeByName(fullName);
        }

        internal static object GetMember(object target, string name)
        {
            if (target == null)
                return null;

            Type type = target.GetType();
            PropertyInfo property = AccessTools.Property(type, name);
            if (property != null)
                return property.GetValue(target, null);

            FieldInfo field = AccessTools.Field(type, name);
            if (field != null)
                return field.GetValue(target);

            MethodInfo getter = AccessTools.Method(type, "get_" + name);
            if (getter != null && getter.GetParameters().Length == 0)
                return getter.Invoke(target, null);

            return null;
        }

        internal static object GetStaticMember(Type type, string name)
        {
            if (type == null)
                return null;

            PropertyInfo property = AccessTools.Property(type, name);
            if (property != null)
                return property.GetValue(null, null);

            FieldInfo field = AccessTools.Field(type, name);
            if (field != null && field.IsStatic)
                return field.GetValue(null);

            MethodInfo getter = AccessTools.Method(type, "get_" + name);
            if (getter != null && getter.IsStatic && getter.GetParameters().Length == 0)
                return getter.Invoke(null, null);

            return null;
        }

        internal static bool SetMember(object target, string name, object value)
        {
            if (target == null)
                return false;

            Type type = target.GetType();
            PropertyInfo property = AccessTools.Property(type, name);
            if (property != null && property.CanWrite)
            {
                property.SetValue(target, value, null);
                return true;
            }

            FieldInfo field = AccessTools.Field(type, name);
            if (field != null)
            {
                field.SetValue(target, value);
                return true;
            }

            return false;
        }

        internal static object Call(object target, string name, params object[] args)
        {
            if (target == null)
                return null;

            MethodInfo method = FindMethod(target.GetType(), name, args);
            if (method == null)
                return null;

            return method.Invoke(target, args);
        }

        internal static object CallStatic(Type type, string name, params object[] args)
        {
            if (type == null)
                return null;

            MethodInfo method = FindMethod(type, name, args);
            if (method == null || !method.IsStatic)
                return null;

            return method.Invoke(null, args);
        }

        private static MethodInfo FindMethod(Type type, string name, object[] args)
        {
            if (type == null)
                return null;

            MethodInfo[] methods = type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic |
                BindingFlags.Instance | BindingFlags.Static);
            int i;
            for (i = 0; i < methods.Length; i++)
            {
                if (methods[i].Name != name)
                    continue;

                ParameterInfo[] parameters = methods[i].GetParameters();
                if (parameters.Length != (args == null ? 0 : args.Length))
                    continue;

                bool compatible = true;
                int p;
                for (p = 0; p < parameters.Length; p++)
                {
                    if (args[p] == null)
                    {
                        if (parameters[p].ParameterType.IsValueType &&
                            Nullable.GetUnderlyingType(parameters[p].ParameterType) == null)
                        {
                            compatible = false;
                            break;
                        }
                    }
                    else if (!parameters[p].ParameterType.IsInstanceOfType(args[p]))
                    {
                        compatible = false;
                        break;
                    }
                }

                if (compatible)
                    return methods[i];
            }

            return null;
        }

        internal static int ToInt(object value, int fallback)
        {
            if (value == null)
                return fallback;

            try
            {
                return Convert.ToInt32(value);
            }
            catch
            {
                return fallback;
            }
        }

        internal static float ToFloat(object value, float fallback)
        {
            if (value == null)
                return fallback;

            try
            {
                return Convert.ToSingle(value);
            }
            catch
            {
                return fallback;
            }
        }

        internal static string GetDefName(object thing)
        {
            object def = GetMember(thing, "def");
            object name = GetMember(def, "Name");
            return name == null ? String.Empty : Convert.ToString(name);
        }

        internal static bool IsStorageRingBase(object thing)
        {
            return GetDefName(thing) == BaseDefName;
        }

        internal static bool IsStorageRing(object thing)
        {
            return GetDefName(thing) == RingDefName;
        }

        internal static int GetRingTier(object item)
        {
            if (!IsStorageRing(item))
                return 0;

            int tier = ToInt(GetMember(item, "Rate"), 0);
            if (tier < MinTier || tier > MaxTier)
                return 0;

            return tier;
        }

        internal static int GetBonusSlots(int tier)
        {
            if (tier < MinTier || tier > MaxTier)
                return 0;

            double raw = 2.0 * Math.Pow(32.0, (tier - 1) / 11.0);
            return (int)Math.Floor(raw + 0.5);
        }

        internal static object GetStorageRingSlotKey()
        {
            Type slotType = FindType("XiaWorld.g_emEquipType");
            if (slotType == null || !slotType.IsEnum)
                return null;

            return Enum.ToObject(slotType, StorageRingSlot);
        }

        internal static object GetEquippedRing(object npc)
        {
            object equip = GetMember(npc, "Equip");
            object map = GetMember(equip, "m_mapEquips");
            IDictionary dictionary = map as IDictionary;

            // NpcEquipData.m_mapEquips is Dictionary<int, ItemThing> in ACS 1.268.
            // Slot 9 is unused by vanilla (Horse is 8; extra artifact slots begin at 80).
            if (dictionary == null || !dictionary.Contains(StorageRingSlot))
                return null;

            return dictionary[StorageRingSlot];
        }

        internal static int GetNpcRingBonus(object npc)
        {
            return GetBonusSlots(GetRingTier(GetEquippedRing(npc)));
        }

        internal static int GetPartyBonus(IEnumerable npcs)
        {
            if (npcs == null)
                return 0;

            int total = 0;
            int members = 0;
            foreach (object npc in npcs)
            {
                if (members >= MaxPartyMembers)
                    break;

                total += GetNpcRingBonus(npc);
                members++;
            }

            return total;
        }

        internal static object GetRpgManager()
        {
            Type type = FindType("XiaWorld.RPGMapMgr");
            return GetStaticMember(type, "Instance");
        }

        internal static Array GetBagArray()
        {
            object manager = GetRpgManager();
            return GetMember(manager, "bags") as Array;
        }

        internal static int GetAllocatedBagLength()
        {
            Array bags = GetBagArray();
            return bags == null ? VanillaAdventureSlots : bags.Length;
        }

        internal static int GetActiveBagCapacity()
        {
            return ActiveCapacity;
        }

        internal static void SetActiveCapacityFromNpcs(IEnumerable npcs)
        {
            activeCapacity = VanillaAdventureSlots + GetPartyBonus(npcs);
            EnsureBagAllocated(activeCapacity);
            RefreshAdventureBagUi();
        }

        internal static void ResetActiveCapacity()
        {
            // Intentionally do not shrink bags. Existing over-capacity items must
            // remain visible and removable after a ring is removed or a trip ends.
            activeCapacity = VanillaAdventureSlots;
            RefreshAdventureBagUi();
        }

        internal static void RefreshAdventureBagUi()
        {
            try
            {
                Type windowType = FindType("Wnd_RPGMapBags");
                object window = GetStaticMember(windowType, "Instance");
                Call(window, "Uplist");
            }
            catch (Exception exception)
            {
                Log("Could not refresh adventure bag UI: " + exception);
            }
        }

        internal static void EnsureBagAllocated(int required)
        {
            int maximum = VanillaAdventureSlots + MaxPartyMembers * 64;
            if (required < VanillaAdventureSlots)
                required = VanillaAdventureSlots;
            if (required > maximum)
                required = maximum;

            object manager = GetRpgManager();
            if (manager == null)
                return;

            Array oldArray = GetMember(manager, "bags") as Array;
            if (oldArray == null || oldArray.Length >= required)
                return;

            Type elementType = oldArray.GetType().GetElementType();
            Array newArray = Array.CreateInstance(elementType, required);
            Array.Copy(oldArray, newArray, oldArray.Length);

            if (!SetMember(manager, "bags", newArray))
                Log("ERROR: Could not replace RPGMapMgr.bags with expanded array.");
        }

        internal static void EnsureBagCanLoadSavedItems()
        {
            RefreshFromCurrentExpedition();

            Type mapType = FindType("XiaWorld.RPGMapMgr");
            object rpgNow = GetStaticMember(mapType, "RPGNow");
            object packs = GetMember(rpgNow, "itemPacks");
            IEnumerable entries = packs as IEnumerable;
            if (entries == null)
            {
                EnsureBagAllocated(ActiveCapacity);
                return;
            }

            int highestIndex = -1;
            foreach (object entry in entries)
            {
                int index = ToInt(GetMember(entry, "Key"), -1);
                if (index > highestIndex)
                    highestIndex = index;
            }

            EnsureBagAllocated(Math.Max(ActiveCapacity, highestIndex + 1));
        }

        internal static void RefreshFromCurrentExpedition()
        {
            Type mapType = FindType("XiaWorld.RPGMapMgr");
            object rpgNow = GetStaticMember(mapType, "RPGNow");
            object baseNpcs = GetMember(rpgNow, "BaseEnterNpcs");
            IEnumerable entries = baseNpcs as IEnumerable;

            if (entries == null)
            {
                ResetActiveCapacity();
                return;
            }

            Type managerType = FindType("XiaWorld.ThingMgr");
            object thingManager = GetStaticMember(managerType, "Instance");
            int bonus = 0;
            int members = 0;

            foreach (object entry in entries)
            {
                if (members >= MaxPartyMembers)
                    break;

                int npcId = ToInt(GetMember(entry, "Key"), 0);
                if (npcId == 0)
                    continue;

                object npc = Call(thingManager, "FindThingByID", npcId);
                bonus += GetNpcRingBonus(npc);
                members++;
            }

            activeCapacity = VanillaAdventureSlots + bonus;
            EnsureBagAllocated(activeCapacity);
            RefreshAdventureBagUi();
        }

        internal static int GetBagDisplayCount()
        {
            EnsureBagAllocated(ActiveCapacity);
            Array bags = GetBagArray();
            if (bags == null)
                return ActiveCapacity;

            int displayCount = ActiveCapacity;
            int i;
            for (i = bags.Length - 1; i >= 0; i--)
            {
                if (bags.GetValue(i) != null)
                {
                    if (i + 1 > displayCount)
                        displayCount = i + 1;
                    break;
                }
            }

            return displayCount;
        }

        internal static void SetStorageRingDisplayName(object item)
        {
            if (!IsStorageRing(item))
                return;

            int tier = GetRingTier(item);
            Call(item, "SetName", "Storage Ring T" + tier);
        }

        internal static void ConvertArtifactIntoStorageRing(object item)
        {
            if (item == null)
                return;

            try
            {
                int tier = ToInt(GetMember(item, "Rate"), 1);
                if (tier < MinTier || tier > MaxTier)
                    tier = 1;

                object quality = Call(item, "GetQuality");
                object stuff = GetMember(item, "StuffDef");

                Type managerType = FindType("XiaWorld.ThingMgr");
                object manager = GetStaticMember(managerType, "Instance");
                Type thingTypeEnum = FindType("XiaWorld.g_emThingType");

                if (manager == null || thingTypeEnum == null || !thingTypeEnum.IsEnum)
                {
                    Log("ERROR: Could not resolve ThingMgr or g_emThingType.");
                    return;
                }

                object itemThingType = Enum.Parse(thingTypeEnum, "Item");
                object finalDef = Call(manager, "GetDef", itemThingType, RingDefName, true);

                if (finalDef == null)
                {
                    Log("ERROR: ThingDef " + RingDefName + " was not found. Artifact output remains vanilla.");
                    return;
                }

                // Use the same change-definition sequence as ACS ItemThing.SetArtData.
                // MakeFaBao places the returned item after AddFaBao returns.
                Call(item, "PickUp");
                Call(item, "ChangeDef", finalDef);
                Call(item, "OnInheritFromStuff", stuff, 0, null, false);

                // OnInheritFromStuff can affect normal equipment values. Restore the
                // final tier/quality calculated by vanilla Artifact Crafting.
                SetMember(item, "Rate", tier);
                if (quality != null)
                    Call(item, "SetQuality", quality);

                SetMember(item, "Fabao", null);
                SetMember(item, "FabaoAcriveData", null);
                Call(item, "ClearFabaoAbilityData");
                SetMember(item, "SArt", false);
                SetMember(item, "NeedClick", true);
                SetStorageRingDisplayName(item);

                if (!IsStorageRing(item))
                {
                    Log("ERROR: Artifact conversion did not change the output ThingDef.");
                    return;
                }

                convertingStorageRingArtifact = true;
                Log("Converted artifact output into Storage Ring T" + tier + ".");
            }
            catch (Exception exception)
            {
                Log("ERROR: Artifact output conversion failed: " + exception);
            }
        }

        internal static void Log(string message)
        {
            try
            {
                Type logType = FindType("KLog");
                CallStatic(logType, "Dbg", "[AdventureStorageRings] " + message);
            }
            catch
            {
                // Logging must never prevent the game from loading.
            }
        }
    }
}
