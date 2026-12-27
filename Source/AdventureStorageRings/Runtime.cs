using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace AdventureStorageRings
{
    internal static class Runtime
    {
        internal const string BaseDefName = "ASR_StorageRingBase";
        internal const string RingDefName = "ASR_StorageRing";
        internal const int StorageRingSlot = 9;
        internal const int VanillaCharacterBagCells = 6;
        internal const int FirstCharacterBagCell = 2001;
        internal const int MaxCharacterBagCells = VanillaCharacterBagCells + 64;
        internal const int MinTier = 1;
        internal const int MaxTier = 12;

        private static bool convertingStorageRingArtifact;
        private static object cachedStorageRingSlotKey;
        private static object currentEquipmentPanel;
        private static bool bagCellSiblingDiagnosticsLogged;
        private static object currentCharacterBagCellList;
        private static bool personalStoragePanelManuallyHidden;
        private static int personalStoragePanelManuallyHiddenNpcId = -1;
        private static int personalStoragePanelCurrentNpcId = -1;
        private static readonly List<object> originalBagCellHeaderDecorations =
            new List<object>();
        private static readonly List<bool> originalBagCellHeaderDecorationVisibility =
            new List<bool>();
        private static bool originalBagCellHeaderBackgroundCaptured;
        private static object lastCapturedBagHeaderWindow;
        private static bool capturedBagHeaderImage;
        private static bool capturedBagHeaderTitle;
        private static object originalBagCellListScaleSource;
        private static float originalBagCellListScaleX = 1f;
        private static float originalBagCellListScaleY = 1f;
        private static bool originalBagCellListScaleCaptured;
        private static object personalStorageHeaderDragBound;
        private static object personalStorageCloseButtonClickBound;
        private static object adventureStoragePanelHost;
        private static object adventureStoragePanelFrame;
        private static object adventureStorageBagList;
        private static object adventureStorageNpc;
        private static int adventureStorageRequiredCount = -1;
        private static int adventureStorageChildCount;
        private static float adventureStorageHostWidth = -1f;
        private static float adventureStorageHostHeight = -1f;
        private static float adventureStorageOriginalListX;
        private static float adventureStorageOriginalListY;
        private static float adventureStorageOriginalListHeight;
        private static bool adventureStorageOriginalListPositionCaptured;
        private static object lastPreparedUiPanel;
        private static object lastPreparedUiNpc;
        private static object lastPreparedUiList;
        private static object lastPreparedUiRing;
        private static object lastPreparedUiMap;
        private static int lastPreparedUiRingTier;
        private static int lastPreparedUiDisplayCount = -1;
        private static int lastPreparedUiChildCount;
        private static bool lastPreparedUiAdventureMap;
        private static bool lastPreparedUiStateValid;
        private const int MaxVisibleCharacterBagRows = 3;
        private const float VanillaBagCellListHeight = 72f;
        private const int InventoryRowGap = -12;
        private const float PersonalStorageListTop = 30f;
        private const float PersonalStoragePadding = 4f;
        private const float PersonalStorageHorizontalShiftFraction = 0.6f;
        private const string PersonalStorageFrameName = "ASR_PersonalStoragePanel";
        private const string PersonalStorageToggleName = "ASR_PersonalStorageToggle";
        private const string AdventureStorageFrameName = "ASR_AdventureCharacterStoragePanel";
        private const float AdventureStorageEdgeInset = 8f;

        internal static bool IsConvertingStorageRingArtifact
        {
            get { return convertingStorageRingArtifact; }
        }

        internal static void EndArtifactConversion()
        {
            convertingStorageRingArtifact = false;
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
            if (cachedStorageRingSlotKey != null)
                return cachedStorageRingSlotKey;

            Type slotType = FindType("XiaWorld.g_emEquipType");
            if (slotType == null || !slotType.IsEnum)
                return null;

            cachedStorageRingSlotKey = Enum.ToObject(slotType, StorageRingSlot);
            return cachedStorageRingSlotKey;
        }

        internal static object GetEquippedRing(object npc)
        {
            object equip = GetMember(npc, "Equip");
            object map = GetMember(equip, "m_mapEquips");
            IDictionary dictionary = map as IDictionary;

            // ACS 1.268 stores equipment in Dictionary<int, ItemThing>.
            if (dictionary == null || !dictionary.Contains(StorageRingSlot))
                return null;

            return dictionary[StorageRingSlot];
        }

        // Npc.EquipItem can report success for a custom slot without retaining
        // the item in NpcEquipData on some ACS 1.268 builds. Keep the ring in
        // the same per-character dictionary that vanilla serializes and reads.
        internal static bool EnsureStorageRingInEquipmentSlot(object npc, object item)
        {
            if (npc == null || !IsStorageRing(item))
                return false;

            object equip = GetMember(npc, "Equip");
            IDictionary dictionary = GetMember(equip, "m_mapEquips") as IDictionary;
            if (dictionary == null)
            {
                Log("ERROR: Could not access the character's equipment dictionary for Storage Ring fallback.");
                return false;
            }

            object current = dictionary.Contains(StorageRingSlot)
                ? dictionary[StorageRingSlot]
                : null;
            if (Object.ReferenceEquals(current, item))
                return true;

            if (current != null)
            {
                Log("ERROR: Cannot place Storage Ring: slot 9 already contains " +
                    GetDefName(current) + ".");
                return false;
            }

            object previousKey = null;
            bool foundAtOtherSlot = false;
            foreach (DictionaryEntry entry in dictionary)
            {
                if (Object.ReferenceEquals(entry.Value, item))
                {
                    previousKey = entry.Key;
                    foundAtOtherSlot = true;
                    break;
                }
            }

            if (foundAtOtherSlot)
            {
                dictionary.Remove(previousKey);
                Log("Storage Ring was present at equipment key " +
                    ToInt(previousKey, -1) + "; moving it to dedicated slot 9.");
            }

            dictionary[StorageRingSlot] = item;
            Log("Stored Storage Ring directly in this character's NpcEquipData.m_mapEquips[9].");
            return Object.ReferenceEquals(dictionary[StorageRingSlot], item);
        }

        internal static int GetNpcRingBonus(object npc)
        {
            return GetBonusSlots(GetRingTier(GetEquippedRing(npc)));
        }

        // Every Npc owns an independent equipment dictionary. A ring only
        // changes the cell range of the character wearing that ring.
        internal static int GetNpcBagCellCount(object npc)
        {
            int count = VanillaCharacterBagCells + GetNpcRingBonus(npc);
            if (count < VanillaCharacterBagCells)
                count = VanillaCharacterBagCells;
            if (count > MaxCharacterBagCells)
                count = MaxCharacterBagCells;
            return count;
        }

        // Exclusive upper bound: vanilla's six cells are 2001..2006, so 2007
        // remains the original loop terminator.
        internal static int GetNpcBagCellEnd(object npc)
        {
            return FirstCharacterBagCell + GetNpcBagCellCount(npc);
        }

        // NpcEquipData.GetEquipAll uses this instance's owner to determine
        // how far it should scan personal inventory cells. Include occupied
        // overflow cells so carry-out tracking can see every stored item.
        internal static int GetEquipDataBagCellDisplayEnd(object equipData)
        {
            object npc = GetMember(equipData, "me");
            return GetNpcBagCellDisplayEnd(npc);
        }


        private static int GetHighestOccupiedBagCellCount(object npc)
        {
            object equip = GetMember(npc, "Equip");
            object map = GetMember(equip, "m_mapEquips");
            IDictionary dictionary = map as IDictionary;
            if (dictionary == null)
                return 0;

            int highestCount = 0;
            foreach (DictionaryEntry entry in dictionary)
            {
                int cell = ToInt(entry.Key, 0);
                if (entry.Value == null ||
                    cell < FirstCharacterBagCell ||
                    cell >= FirstCharacterBagCell + MaxCharacterBagCells)
                    continue;

                int count = cell - 2000;
                if (count > highestCount)
                    highestCount = count;
            }

            return highestCount;
        }

        // UI and destructive drop operations include occupied overflow cells,
        // even after a ring is removed and active capacity becomes smaller.
        internal static int GetNpcBagCellDisplayCount(object npc)
        {
            return Math.Max(GetNpcBagCellCount(npc), GetHighestOccupiedBagCellCount(npc));
        }

        internal static int GetNpcBagCellDisplayEnd(object npc)
        {
            return FirstCharacterBagCell + GetNpcBagCellDisplayCount(npc);
        }

        internal static int GetNpcBagCellDropEnd(object npc)
        {
            return GetNpcBagCellDisplayEnd(npc);
        }

        internal static int GetPanelBagCellDisplayEnd(object panel)
        {
            return GetNpcBagCellDisplayEnd(GetMember(panel, "npc"));
        }

        internal static int GetPanelBagCellClickMax(object panel)
        {
            // OnClick uses an inclusive greater-than guard. The highest actual
            // cell ID is 2000 + displayed cell count.
            return 2000 + GetNpcBagCellDisplayCount(GetMember(panel, "npc"));
        }

        internal static bool IsPanelEquipmentClickAllowed(object panel, int slot)
        {
            // Vanilla's restricted-mode path allows only its bag-cell range.
            // Preserve that behavior for personal cells, including occupied
            // overflow cells, and explicitly permit the custom ring slot.
            if (slot == StorageRingSlot)
                return true;

            return slot >= 2000 && slot <= GetPanelBagCellClickMax(panel);
        }

        // The equipment panel can be rebuilt/reused across map transitions.
        // Revalidate the custom slot every time UpdateDate runs instead of
        // relying exclusively on the constructor postfix.
        internal static bool EnsureStorageRingEquipmentButton(object panel)
        {
            if (panel == null)
                return false;

            try
            {
                IDictionary buttons = GetMember(panel, "bnts") as IDictionary;
                object slot = GetStorageRingSlotKey();
                object window = GetMember(panel, "UIInfo");
                Type buttonType = FindType("XiaWorld.UI.InGame.UI_Bnt_EquipItem");
                if (buttons == null || slot == null || window == null || buttonType == null)
                {
                    Log("WARNING: Cannot validate Storage Ring button: panel controls are not ready.");
                    return false;
                }

                object button = buttons.Contains(slot) ? buttons[slot] : null;
                bool slotWasValid = button != null &&
                    buttonType.IsInstanceOfType(button) &&
                    Object.ReferenceEquals(GetMember(button, "parent"), window);
                if (button != null && !buttonType.IsInstanceOfType(button))
                {
                    Log("WARNING: Slot 9 dictionary entry is not a UI_Bnt_EquipItem; replacing it.");
                    button = null;
                }

                bool needsRepair = !slotWasValid;
                if (button == null)
                {
                    Array windowChildren = Call(window, "GetChildren") as Array;
                    if (windowChildren != null)
                    {
                        int childIndex;
                        for (childIndex = 0; childIndex < windowChildren.Length; childIndex++)
                        {
                            object candidate = windowChildren.GetValue(childIndex);
                            if (candidate == null || !buttonType.IsInstanceOfType(candidate))
                                continue;

                            if (ToInt(GetMember(candidate, "data"), -1) == StorageRingSlot)
                            {
                                button = candidate;
                                break;
                            }
                        }
                    }
                }

                object list = GetMember(window, "m_bagcell");
                if (button == null)
                {
                    if (list == null)
                    {
                        Log("WARNING: Cannot create Storage Ring button: m_bagcell is missing.");
                        return false;
                    }

                    object virtualValue = GetMember(list, "_virtual");
                    if (virtualValue != null && Convert.ToBoolean(virtualValue))
                    {
                        Log("WARNING: Cannot create Storage Ring button from a virtual inventory list.");
                        return false;
                    }

                    string defaultItem = Convert.ToString(GetMember(list, "defaultItem"));
                    if (String.IsNullOrEmpty(defaultItem))
                    {
                        Log("WARNING: Cannot create Storage Ring button: inventory list has no defaultItem.");
                        return false;
                    }

                    button = Call(list, "AddItemFromPool");
                    if (button == null || !buttonType.IsInstanceOfType(button))
                    {
                        if (button != null)
                            Call(list, "RemoveChildToPool", button);

                        Log("ERROR: AddItemFromPool did not create UI_Bnt_EquipItem for the Storage Ring.");
                        return false;
                    }
                }

                object parent = GetMember(button, "parent");
                if (!Object.ReferenceEquals(parent, window))
                {
                    Call(window, "AddChild", button);
                    parent = GetMember(button, "parent");
                }

                if (!Object.ReferenceEquals(parent, window))
                {
                    Log("ERROR: Could not attach the Storage Ring button to UI_WindowEquip.");
                    return false;
                }

                float windowWidth = ToFloat(GetMember(window, "width"), 563f);
                float buttonWidth = ToFloat(GetMember(button, "width"), 64f);
                SetMember(button, "x", Math.Max(0f, (windowWidth - buttonWidth) / 2f));
                SetMember(button, "y", 62f);
                SetMember(button, "visible", true);
                SetMember(button, "data", slot);

                object title = GetMember(button, "m_title");
                if (title != null)
                    SetMember(title, "text", "Storage Ring");

                if (buttons.Contains(slot))
                    buttons[slot] = button;
                else
                    buttons.Add(slot, button);

                if (needsRepair)
                {
                    Log("Validated/recovered dedicated Storage Ring equipment slot 9.");
                    Log("Storage Ring button UI geometry: windowType=" + window.GetType().FullName +
                        ", windowX=" + FormatUiMember(window, "x") +
                        ", windowY=" + FormatUiMember(window, "y") +
                        ", windowWidth=" + FormatUiMember(window, "width") +
                        ", windowHeight=" + FormatUiMember(window, "height") +
                        ", buttonX=" + FormatUiMember(button, "x") +
                        ", buttonY=" + FormatUiMember(button, "y") +
                        ", buttonWidth=" + FormatUiMember(button, "width") +
                        ", buttonHeight=" + FormatUiMember(button, "height") +
                        ", buttonVisible=" + FormatUiMember(button, "visible") +
                        ", buttonData=" + FormatUiMember(button, "data") +
                        ", parentIsWindow=" + Object.ReferenceEquals(GetMember(button, "parent"), window) + ".");
                }
                return true;
            }
            catch (Exception exception)
            {
                Log("Could not validate Storage Ring equipment UI: " + exception);
                return false;
            }
        }

        private static bool HasValidStorageRingEquipmentButton(object panel, object window)
        {
            IDictionary buttons = GetMember(panel, "bnts") as IDictionary;
            object slot = GetStorageRingSlotKey();
            if (buttons == null || slot == null || !buttons.Contains(slot))
                return false;

            object button = buttons[slot];
            Type buttonType = FindType("XiaWorld.UI.InGame.UI_Bnt_EquipItem");
            return button != null && buttonType != null &&
                buttonType.IsInstanceOfType(button) &&
                Object.ReferenceEquals(GetMember(button, "parent"), window);
        }

        internal static void PrepareCharacterBagCellUi(object panel)
        {
            if (panel == null)
                return;

            object npc = GetMember(panel, "npc");
            object ui = GetMember(panel, "UIInfo");
            object list = GetMember(ui, "m_bagcell");
            if (npc == null || ui == null || list == null)
                return;

            object ring = GetEquippedRing(npc);
            int ringTier = ring == null ? 0 : ToInt(GetMember(ring, "Rate"), 0);
            object npcMap = GetMember(npc, "map");
            bool adventureMap = IsAdventureMapFromMap(npcMap);
            int occupiedCells = GetHighestOccupiedBagCellCount(npc);
            int requiredCount = Math.Max(GetNpcBagCellCount(npc), occupiedCells);
            if (requiredCount > MaxCharacterBagCells)
                requiredCount = MaxCharacterBagCells;

            object listParent = GetMember(list, "parent");
            string listParentName = Convert.ToString(GetMember(listParent, "name"));
            bool correctListParent = adventureMap
                ? listParentName == PersonalStorageFrameName
                : Object.ReferenceEquals(listParent, ui);
            bool slotButtonValid = HasValidStorageRingEquipmentButton(panel, ui);

            bool cacheMatches = lastPreparedUiStateValid &&
                Object.ReferenceEquals(lastPreparedUiPanel, panel) &&
                Object.ReferenceEquals(lastPreparedUiNpc, npc) &&
                Object.ReferenceEquals(lastPreparedUiList, list) &&
                Object.ReferenceEquals(lastPreparedUiRing, ring) &&
                Object.ReferenceEquals(lastPreparedUiMap, npcMap) &&
                lastPreparedUiRingTier == ringTier &&
                lastPreparedUiDisplayCount == requiredCount &&
                lastPreparedUiAdventureMap == adventureMap &&
                lastPreparedUiChildCount >= requiredCount &&
                correctListParent &&
                slotButtonValid;

            currentEquipmentPanel = panel;
            currentCharacterBagCellList = list;

            if (cacheMatches)
                return;

            // Full layout work is only done when the panel/NPC/list changes,
            // ring or adventure map changes, slot capacity changes, or a
            // required native UI component is missing.
            EnsureStorageRingEquipmentButton(panel);
            PrepareCharacterBagCellUiCore(panel, npc, ui, list, requiredCount,
                occupiedCells, adventureMap, ring, ringTier);

            Array children = Call(list, "GetChildren") as Array;
            lastPreparedUiPanel = panel;
            lastPreparedUiNpc = npc;
            lastPreparedUiList = list;
            lastPreparedUiRing = ring;
            lastPreparedUiMap = npcMap;
            lastPreparedUiRingTier = ringTier;
            lastPreparedUiDisplayCount = requiredCount;
            lastPreparedUiChildCount = children == null ? 0 : children.Length;
            lastPreparedUiAdventureMap = adventureMap;
            lastPreparedUiStateValid = children != null &&
                children.Length >= requiredCount &&
                HasValidStorageRingEquipmentButton(panel, ui);
        }

        private static void PrepareCharacterBagCellUiCore(
            object panel,
            object npc,
            object ui,
            object list,
            int requiredCount,
            int occupiedCells,
            bool adventureMap,
            object ringInSlot,
            int ringTier)
        {
            IDictionary equipmentMap = GetMember(GetMember(npc, "Equip"), "m_mapEquips") as IDictionary;

            NormalizePersonalStoragePanelHost(ui, list);

            Type buttonType = FindType("XiaWorld.UI.InGame.UI_Bnt_EquipItem");
            Type slotType = FindType("XiaWorld.g_emEquipType");
            IDictionary buttons = GetMember(panel, "bnts") as IDictionary;
            if (buttonType == null || slotType == null || !slotType.IsEnum || buttons == null)
            {
                Log("ERROR: Could not resolve Panel_Equpt.bnts, equipment enum or bag-cell button type.");
                return;
            }

            Array children = Call(list, "GetChildren") as Array;
            if (children == null)
            {
                Log("ERROR: m_bagcell.GetChildren() did not return an array.");
                return;
            }

            int currentCount = children.Length;
            object virtualValue = GetMember(list, "_virtual");
            bool isVirtual = virtualValue != null && Convert.ToBoolean(virtualValue);
            if (requiredCount > currentCount && isVirtual)
            {
                Log("ERROR: m_bagcell is virtual; refusing an unverified virtual-list expansion.");
                return;
            }

            string defaultItem = Convert.ToString(GetMember(list, "defaultItem"));
            if (requiredCount > currentCount && String.IsNullOrEmpty(defaultItem))
            {
                Log("ERROR: m_bagcell has no defaultItem; cannot create native inventory cells safely.");
                return;
            }

            int i;
            for (i = currentCount; i < requiredCount; i++)
            {
                object child = Call(list, "AddItemFromPool");
                if (child == null || !buttonType.IsInstanceOfType(child))
                {
                    if (child != null)
                        Call(list, "RemoveChildToPool", child);

                    Log("ERROR: m_bagcell default item did not create UI_Bnt_EquipItem at cell index " + i + ".");
                    return;
                }
            }

            children = Call(list, "GetChildren") as Array;
            if (children == null)
            {
                Log("ERROR: m_bagcell.GetChildren() failed after adding inventory cells.");
                return;
            }

            object nativeCell = children.Length > 0 ? children.GetValue(0) : null;
            float nativeCellWidth = ToFloat(GetMember(nativeCell, "width"), 50f);
            float nativeCellHeight = ToFloat(GetMember(nativeCell, "height"), 66f);
            float nativeCellScaleX = ToFloat(GetMember(nativeCell, "scaleX"), 1f);
            float nativeCellScaleY = ToFloat(GetMember(nativeCell, "scaleY"), 1f);

            int childCount = Math.Min(children.Length, MaxCharacterBagCells);
            for (i = 0; i < childCount; i++)
            {
                object child = children.GetValue(i);
                if (child == null || !buttonType.IsInstanceOfType(child))
                {
                    if (i >= VanillaCharacterBagCells)
                        Log("ERROR: m_bagcell child " + i + " is not a UI_Bnt_EquipItem.");
                    continue;
                }

                object slot = Enum.ToObject(slotType, FirstCharacterBagCell + i);
                if (!buttons.Contains(slot))
                {
                    buttons.Add(slot, child);
                    Log("Registered character bag UI cell " + (FirstCharacterBagCell + i) + ".");
                }

                // AddItemFromPool can return a pooled item whose transform
                // differs from the six prefab cells. Match the prefab's first
                // cell rather than assuming an absolute 1x scale or fixed size.
                if (i >= VanillaCharacterBagCells)
                {
                    if (Math.Abs(ToFloat(GetMember(child, "width"), nativeCellWidth) - nativeCellWidth) > 0.5f ||
                        Math.Abs(ToFloat(GetMember(child, "height"), nativeCellHeight) - nativeCellHeight) > 0.5f)
                        Call(child, "SetSize", nativeCellWidth, nativeCellHeight);

                    SetMember(child, "scaleX", nativeCellScaleX);
                    SetMember(child, "scaleY", nativeCellScaleY);
                }

                SetMember(child, "data", slot);
                SetMember(child, "visible", i < requiredCount);
            }

            SetMember(list, "foldInvisibleItems", true);
            ExpandBagCellListToFit(list, children, requiredCount);
            EnsurePersonalStoragePanel(ui, list, npc, occupiedCells, adventureMap);

            children = Call(list, "GetChildren") as Array;
            LogBagCellUiLayout(list, children);

            Log("Prepared personal inventory UI: npcId=" +
                ToInt(GetMember(npc, "ID"), -1) +
                ", ring=" + (ringInSlot == null ? "<none>" : GetDefName(ringInSlot)) +
                ", ringTier=" + ringTier +
                ", occupiedCells=" + occupiedCells +
                ", requiredCells=" + requiredCount +
                ", equipEntryCount=" + (equipmentMap == null ? -1 : equipmentMap.Count) + ".");
        }

        private static void ExpandBagCellListToFit(object list, Array children, int requiredCount)
        {
            if (list == null || children == null || children.Length == 0 || requiredCount <= 0)
                return;

            try
            {
                object firstChild = children.GetValue(0);
                float itemWidth = ToFloat(GetMember(firstChild, "width"), 50f);
                float itemHeight = ToFloat(GetMember(firstChild, "height"), 66f);

                // Preserve the actual prefab cell size. Explicitly resizing
                // each UI_Bnt_EquipItem to an assumed 50x66 doubled the smaller
                // configured slot artwork in the current ACS UI.
                SetMember(list, "autoResizeItem", false);
                SetMember(list, "_autoResizeItem", false);

                float listWidth = ToFloat(GetMember(list, "width"), 322f);
                float columnGap = ToFloat(GetMember(list, "columnGap"), 2f);
                float columnPitch = itemWidth + columnGap;
                int columns = columnPitch > 0f
                    ? (int)Math.Floor((listWidth + columnGap) / columnPitch)
                    : 1;
                if (columns < 1)
                    columns = 1;

                int totalRows = (requiredCount + columns - 1) / columns;
                int visibleRows = Math.Min(MaxVisibleCharacterBagRows, totalRows);

                // Preserve ACS's original -12px overlap; each 66px-tall slot
                // is laid out on a 54px row pitch in the vanilla prefab.
                SetMember(list, "lineGap", InventoryRowGap);
                Call(list, "SetBoundsChangedFlag");
                Call(list, "EnsureBoundsCorrect");

                float rowPitch = itemHeight + InventoryRowGap;
                if (children.Length > columns)
                {
                    object secondRowFirstChild = children.GetValue(columns);
                    float firstY = ToFloat(GetMember(firstChild, "y"), 0f);
                    float secondY = ToFloat(GetMember(secondRowFirstChild, "y"), firstY + rowPitch);
                    if (secondY > firstY)
                        rowPitch = secondY - firstY;
                }
                if (rowPitch <= 0f)
                    rowPitch = itemHeight + InventoryRowGap;

                // Show the upper half of row four only when at least four
                // cells occupy that row. This is a 3.5-row viewport.
                int fourthRowCells = requiredCount - columns * MaxVisibleCharacterBagRows;
                bool showHalfFourthRow = totalRows >= 4 && fourthRowCells >= 4;
                float targetHeight = itemHeight + (visibleRows - 1) * rowPitch;
                if (showHalfFourthRow)
                    targetHeight += itemHeight * 0.5f;

                SetMember(list, "height", targetHeight);
                // The compact FairyGUI panel contains only the inventory list;
                // no vanilla equipment/talisman controls are moved.

                Call(list, "SetBoundsChangedFlag");
                Call(list, "EnsureBoundsCorrect");

                object scrollPane = GetMember(list, "scrollPane");
                if (scrollPane != null)
                {
                    if (totalRows > MaxVisibleCharacterBagRows)
                        EnsureInventoryVerticalScrollBar(list, scrollPane);

                    SetMember(scrollPane, "mouseWheelEnabled", true);
                    Call(scrollPane, "SetSize",
                        ToFloat(GetMember(list, "width"), listWidth),
                        targetHeight);
                    Call(list, "SetBoundsChangedFlag");
                    Call(list, "EnsureBoundsCorrect");
                    SetMember(list, "height", targetHeight);
                    Call(scrollPane, "SetSize",
                        ToFloat(GetMember(list, "width"), listWidth),
                        targetHeight);
                    Call(scrollPane, "UpdateScrollBarVisible");
                }

                float contentHeight = ToFloat(GetMember(scrollPane, "contentHeight"), 0f);
                float viewHeight = ToFloat(GetMember(scrollPane, "viewHeight"), 0f);
                object verticalScrollBar = GetMember(scrollPane, "vtScrollBar");
                object scrollType = GetMember(scrollPane, "_scrollType");
                object wheelEnabled = GetMember(scrollPane, "mouseWheelEnabled");

                Log("Personal inventory viewport configured: cells=" + requiredCount +
                    ", columns=" + columns +
                    ", totalRows=" + totalRows +
                    ", fourthRowCells=" + fourthRowCells +
                    ", halfFourthRow=" + showHalfFourthRow +
                    ", rowPitch=" + rowPitch +
                    ", autoResizeItem=" + FormatUiMember(list, "autoResizeItem") +
                    ", firstCellWidth=" + (children.Length > 0
                        ? FormatUiMember(children.GetValue(0), "width") : "<none>") +
                    ", firstCellHeight=" + (children.Length > 0
                        ? FormatUiMember(children.GetValue(0), "height") : "<none>") +
                    ", firstCellScaleX=" + (children.Length > 0
                        ? FormatUiMember(children.GetValue(0), "scaleX") : "<none>") +
                    ", firstCellScaleY=" + (children.Length > 0
                        ? FormatUiMember(children.GetValue(0), "scaleY") : "<none>") +
                    ", viewportHeight=" + ToFloat(GetMember(list, "height"), 0f) +
                    ", separatePanel=true" +
                    ", contentHeight=" + contentHeight +
                    ", viewHeight=" + viewHeight +
                    ", verticalScrollBar=" + (verticalScrollBar == null ? "<none>" : verticalScrollBar.GetType().FullName) +
                    ", scrollbarVisible=" + (verticalScrollBar == null ? false :
                        Convert.ToBoolean(GetMember(GetMember(verticalScrollBar, "displayObject"), "visible"))) +
                    ", scrollType=" + (scrollType == null ? "<unavailable>" : Convert.ToString(scrollType)) +
                    ", mouseWheelEnabled=" + (wheelEnabled == null ? "<unavailable>" : Convert.ToString(wheelEnabled)) + ".");

                LogBagCellBackgroundSiblings(list, ToFloat(GetMember(list, "height"), 0f));
            }
            catch (Exception exception)
            {
                Log("Could not configure personal inventory scrolling: " + exception);
            }
        }

        internal static bool IsCharacterBagCellScrollPane(object scrollPane)
        {
            if (scrollPane == null ||
                (currentCharacterBagCellList == null && adventureStorageBagList == null))
                return false;

            object owner = GetMember(scrollPane, "owner");
            return Object.ReferenceEquals(owner, currentCharacterBagCellList) ||
                Object.ReferenceEquals(owner, adventureStorageBagList);
        }

        internal static void StopCharacterPreviewWheelRotation(object scrollPane, object context)
        {
            if (!IsCharacterBagCellScrollPane(scrollPane) || context == null)
                return;

            // Preserve the ScrollPane's own mouse-wheel handler but prevent
            // the event from bubbling to the character-preview rotator.
            Call(context, "StopPropagation");
        }

        private static bool IsAdventureMapFromMap(object npcMap)
        {
            object ardSaveLifeArea = GetMember(npcMap, "ArdSaveLifeArea");
            return ardSaveLifeArea != null && !Convert.ToBoolean(ardSaveLifeArea);
        }

        internal static bool IsAdventureMapActive(object currentNpc)
        {
            try
            {
                return IsAdventureMapFromMap(GetMember(currentNpc, "map"));
            }
            catch (Exception exception)
            {
                Log("Could not read the selected NPC map's adventure flag: " + exception);
                return false;
            }
        }

        private static object FindDirectChildByName(object parent, string name)
        {
            if (parent == null)
                return null;

            Array children = Call(parent, "GetChildren") as Array;
            if (children == null)
                return null;

            int i;
            for (i = 0; i < children.Length; i++)
            {
                object child = children.GetValue(i);
                if (child != null && Convert.ToString(GetMember(child, "name")) == name)
                    return child;
            }

            return null;
        }

        private static object CreateUnityColor(float red, float green, float blue, float alpha)
        {
            Type colorType = FindType("UnityEngine.Color");
            if (colorType == null)
                return null;

            object color = Activator.CreateInstance(colorType);
            SetMember(color, "r", red);
            SetMember(color, "g", green);
            SetMember(color, "b", blue);
            SetMember(color, "a", alpha);
            return color;
        }

        private static bool IsTrackedOriginalHeaderElement(object target)
        {
            int i;
            for (i = 0; i < originalBagCellHeaderDecorations.Count; i++)
            {
                if (Object.ReferenceEquals(originalBagCellHeaderDecorations[i], target))
                    return true;
            }
            return false;
        }

        private static void ScanOriginalBagHeaderChildren(
            object parent, object list, float parentX, float parentY, int depth)
        {
            if (parent == null || depth > 3)
                return;

            Array children = Call(parent, "GetChildren") as Array;
            if (children == null)
                return;

            int i;
            for (i = 0; i < children.Length; i++)
            {
                object child = children.GetValue(i);
                if (child == null || Object.ReferenceEquals(child, list))
                    continue;

                string childName = Convert.ToString(GetMember(child, "name"));
                if (childName == PersonalStorageFrameName)
                    continue;

                float x = parentX + ToFloat(GetMember(child, "x"), 0f);
                float y = parentY + ToFloat(GetMember(child, "y"), 0f);
                float width = ToFloat(GetMember(child, "width"), 0f);
                float height = ToFloat(GetMember(child, "height"), 0f);
                string typeName = child.GetType().FullName ?? String.Empty;
                bool isImage = typeName.IndexOf("GImage", StringComparison.OrdinalIgnoreCase) >= 0;
                bool isText = typeName.IndexOf("GTextField", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    typeName.IndexOf("GTextInput", StringComparison.OrdinalIgnoreCase) >= 0;

                bool inOriginalHeaderRect = x < 484f && x + width > 299f &&
                    y < 5f && y + height > -54f;
                bool isOriginalHeaderImage = isImage &&
                    (childName == "n130" ||
                     (Math.Abs(x - 307f) <= 12f &&
                      Math.Abs(y + 40f) <= 12f &&
                      Math.Abs(width - 169f) <= 20f &&
                      Math.Abs(height - 39f) <= 12f));
                bool isOriginalHeaderTitle = isText && inOriginalHeaderRect &&
                    width >= 24f && width <= 220f &&
                    height >= 10f && height <= 52f;

                if (isOriginalHeaderImage || isOriginalHeaderTitle)
                {
                    if (!IsTrackedOriginalHeaderElement(child))
                    {
                        originalBagCellHeaderDecorations.Add(child);
                        originalBagCellHeaderDecorationVisibility.Add(
                            Convert.ToBoolean(GetMember(child, "visible")));
                    }

                    SetMember(child, "visible", false);

                    if (isOriginalHeaderImage)
                        capturedBagHeaderImage = true;
                    if (isOriginalHeaderTitle)
                        capturedBagHeaderTitle = true;

                    Log("Hidden original inventory header object: name=" + childName +
                        ", type=" + typeName + ", text=" +
                        Convert.ToString(GetMember(child, "text")) +
                        ", x=" + x + ", y=" + y + ", width=" + width +
                        ", height=" + height + ".");
                    continue;
                }

                if (typeName.IndexOf("GComponent", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    typeName.IndexOf("GList", StringComparison.OrdinalIgnoreCase) < 0)
                    ScanOriginalBagHeaderChildren(child, list, x, y, depth + 1);
            }
        }

        private static void CaptureOriginalBagCellHeaderBackground(object window, object list)
        {
            if (window == null || list == null)
                return;

            if (!Object.ReferenceEquals(lastCapturedBagHeaderWindow, window))
            {
                lastCapturedBagHeaderWindow = window;
                capturedBagHeaderImage = false;
                capturedBagHeaderTitle = false;
                originalBagCellHeaderDecorations.Clear();
                originalBagCellHeaderDecorationVisibility.Clear();
                originalBagCellHeaderBackgroundCaptured = false;
            }

            if (capturedBagHeaderImage && capturedBagHeaderTitle)
                return;

            // Only inspect UI_WindowEquip descendants and exclude its bag list
            // and the mod-owned panel. Never hide character-page artwork.
            ScanOriginalBagHeaderChildren(window, list, 0f, 0f, 0);
            originalBagCellHeaderBackgroundCaptured =
                capturedBagHeaderImage && capturedBagHeaderTitle;

            if (!capturedBagHeaderImage)
                Log("WARNING: Original inventory header image n130 was not found in UI_WindowEquip.");
            if (!capturedBagHeaderTitle)
                Log("WARNING: Original inventory title text was not found in the old header strip.");
        }

        internal static void FinalizeCharacterBagCellUi(object panel)
        {
            if (panel == null || !Object.ReferenceEquals(panel, lastPreparedUiPanel))
                return;

            object window = GetMember(panel, "UIInfo");
            object list = GetMember(window, "m_bagcell");
            if (window == null || list == null)
                return;

            // Cache prefab references once. Vanilla can re-show these two
            // objects during UpdateDate, so only restore visibility if needed.
            if (!originalBagCellHeaderBackgroundCaptured)
                CaptureOriginalBagCellHeaderBackground(window, list);

            // The original inventory header is hidden on adventure maps,
            // and restored on the home/sect map. The previous condition was
            // inverted, so UpdateDate's postfix re-showed the old title/image.
            SetOriginalBagCellHeaderBackgroundVisible(!lastPreparedUiAdventureMap);
            if (lastPreparedUiAdventureMap)
            {
                object npc = GetMember(panel, "npc");
                object npcMap = GetMember(npc, "map");
                EnsureAdventureCharacterStoragePanel(npc, GetNpcBagCellDisplayCount(npc));
            }
            else
            {
                RestoreAdventureCharacterStorageList();
            }
        }

        private static object FindDescendantByName(
            object parent, string name, int depth, ArrayList visited)
        {
            if (parent == null || depth > 12 || visited == null || visited.Count >= 1800)
                return null;

            for (int i = 0; i < visited.Count; i++)
            {
                if (Object.ReferenceEquals(visited[i], parent))
                    return null;
            }
            visited.Add(parent);

            Array children = Call(parent, "GetChildren") as Array;
            if (children == null)
                return null;

            for (int i = 0; i < children.Length; i++)
            {
                object child = children.GetValue(i);
                if (child == null)
                    continue;

                if (Convert.ToString(GetMember(child, "name")) == name)
                    return child;
            }

            for (int i = 0; i < children.Length; i++)
            {
                object child = children.GetValue(i);
                if (child == null)
                    continue;

                object found = FindDescendantByName(child, name, depth + 1, visited);
                if (found != null)
                    return found;
            }

            return null;
        }

        private static object FindNamedUiObject(object root, string name)
        {
            object found = FindDirectChildByName(root, name);
            if (found != null)
                return found;

            return FindDescendantByName(root, name, 0, new ArrayList());
        }

        private static object FindAdventureCharacterBagList(out object thingInfo)
        {
            thingInfo = null;
            if (adventureStorageBagList != null && adventureStoragePanelHost != null &&
                Object.ReferenceEquals(GetMember(adventureStorageBagList, "parent"), adventureStoragePanelHost))
            {
                thingInfo = adventureStoragePanelHost;
                return adventureStorageBagList;
            }

            Type rootType = FindType("FairyGUI.GRoot");
            object root = GetStaticMember(rootType, "inst");
            if (root == null)
            {
                Log("Adventure inventory lookup: FairyGUI.GRoot.inst is null; rootType=" +
                    (rootType == null ? "<null>" : rootType.FullName) + ".");
                return null;
            }

            object gameWindow = FindNamedUiObject(root, "Wnd_GameMain");
            if (gameWindow == null)
            {
                Log("Adventure inventory lookup: Wnd_GameMain not found below GRoot.");
                return null;
            }

            object gameUi = FindNamedUiObject(gameWindow, "UI_WindowGameMain");
            if (gameUi == null)
            {
                Log("Adventure inventory lookup: UI_WindowGameMain not found below Wnd_GameMain; path=" +
                    GetUiParentPath(gameWindow) + ".");
                return null;
            }

            object mainList = FindNamedUiObject(gameUi, "MainList");
            if (mainList == null)
            {
                Log("Adventure inventory lookup: MainList not found below UI_WindowGameMain; path=" +
                    GetUiParentPath(gameUi) + ".");
                return null;
            }

            thingInfo = FindNamedUiObject(mainList, "thinginfo");
            if (thingInfo == null)
            {
                Log("Adventure inventory lookup: thinginfo not found below MainList; path=" +
                    GetUiParentPath(mainList) + ".");
                return null;
            }

            object list = FindNamedUiObject(thingInfo, "bagcell");
            Type listType = FindType("FairyGUI.GList");
            if (list == null)
            {
                Log("Adventure inventory lookup: bagcell not found below thinginfo; path=" +
                    GetUiParentPath(thingInfo) + ".");
                return null;
            }

            if (listType == null || !listType.IsInstanceOfType(list))
            {
                Log("Adventure inventory lookup: bagcell found but is not FairyGUI.GList; type=" +
                    list.GetType().FullName + ".");
                return null;
            }

            return list;
        }

        private static object CreateAdventureCharacterStoragePanel(object host, float width, float height)
        {
            Type componentType = FindType("FairyGUI.GComponent");
            Type graphType = FindType("FairyGUI.GGraph");
            Type textType = FindType("FairyGUI.GTextField");
            if (componentType == null || graphType == null || textType == null)
            {
                Log("ERROR: FairyGUI components unavailable; adventure storage panel cannot be created.");
                return null;
            }

            object frame = Activator.CreateInstance(componentType);
            SetMember(frame, "name", AdventureStorageFrameName);
            SetMember(frame, "touchable", false);
            SetMember(frame, "draggable", false);
            Call(frame, "SetSize", width, height);

            object background = Activator.CreateInstance(graphType);
            SetMember(background, "name", "ASR_AdventureStorageBackground");
            SetMember(background, "x", 0f);
            SetMember(background, "y", 0f);
            SetMember(background, "touchable", true);
            SetMember(background, "draggable", false);
            object lineColor = CreateUnityColor(0.65f, 0.55f, 0.37f, 0.98f);
            object fillColor = CreateUnityColor(0.12f, 0.095f, 0.065f, 0.98f);
            DrawPersonalStorageRect(background, width, height, lineColor, fillColor);
            Call(frame, "AddChild", background);
            Call(frame, "SetChildIndex", background, 0);

            object header = Activator.CreateInstance(graphType);
            SetMember(header, "name", "ASR_AdventureStorageHeader");
            SetMember(header, "x", 0f);
            SetMember(header, "y", 0f);
            SetMember(header, "touchable", false);
            SetMember(header, "draggable", false);
            object headerLine = CreateUnityColor(0.65f, 0.55f, 0.37f, 0.98f);
            object headerFill = CreateUnityColor(0.24f, 0.18f, 0.10f, 0.99f);
            DrawPersonalStorageRect(header, width, 30f, headerLine, headerFill);
            Call(frame, "AddChild", header);
            Call(frame, "SetChildIndex", header, 1);

            object title = Activator.CreateInstance(textType);
            SetMember(title, "name", "ASR_AdventureStorageTitle");
            SetMember(title, "text", "Personal Storage");
            SetMember(title, "fontSize", 16);
            SetMember(title, "bold", true);
            SetMember(title, "touchable", false);
            object titleColor = CreateUnityColor(0.93f, 0.84f, 0.64f, 1f);
            if (titleColor != null)
                SetMember(title, "color", titleColor);
            SetMember(title, "x", 8f);
            SetMember(title, "y", 4f);
            Call(title, "SetSize", width - 16f, 22f);
            Call(frame, "AddChild", title);
            Call(frame, "SetChildIndex", title, 2);

            Call(host, "AddChild", frame);
            if (!Object.ReferenceEquals(GetMember(frame, "parent"), host))
            {
                Log("ERROR: Could not attach the fixed adventure storage panel to thinginfo.");
                return null;
            }

            Log("Created fixed adventure character storage panel; width=" +
                width + ", height=" + height + ", no drag/close controls.");
            return frame;
        }

        private static void EnsureAdventureCharacterStoragePanel(object npc, int requiredCount)
        {
            if (npc == null || !IsAdventureMapActive(npc))
                return;

            try
            {
                object host;
                object list = FindAdventureCharacterBagList(out host);
                if (list == null || host == null)
                {
                    Log("WARNING: Could not locate MainList/thinginfo/bagcell for the adventure character inventory.");
                    return;
                }

                Type buttonType = FindType("XiaWorld.UI.InGame.UI_Bnt_EquipItem");
                Type slotType = FindType("XiaWorld.g_emEquipType");
                if (buttonType == null || slotType == null || !slotType.IsEnum)
                {
                    Log("ERROR: Adventure inventory UI button or equipment slot enum is unavailable.");
                    return;
                }

                object existingFrame = FindDirectChildByName(host, AdventureStorageFrameName);
                if (existingFrame != null &&
                    !Object.ReferenceEquals(GetMember(existingFrame, "parent"), host))
                    existingFrame = null;

                Array children = Call(list, "GetChildren") as Array;
                if (children == null)
                {
                    Log("ERROR: Adventure character bagcell.GetChildren() did not return an array.");
                    return;
                }

                int currentCount = children.Length;
                if (requiredCount < VanillaCharacterBagCells)
                    requiredCount = VanillaCharacterBagCells;
                if (requiredCount > MaxCharacterBagCells)
                    requiredCount = MaxCharacterBagCells;

                bool listChanged = !Object.ReferenceEquals(adventureStorageBagList, list);
                if (listChanged)
                {
                    adventureStorageBagList = list;
                    adventureStoragePanelHost = host;
                    adventureStoragePanelFrame = existingFrame;
                    adventureStorageNpc = null;
                    adventureStorageRequiredCount = -1;
                    adventureStorageChildCount = 0;
                    adventureStorageOriginalListPositionCaptured = false;
                }

                bool frameCreated = false;
                if (existingFrame == null)
                {
                    if (!adventureStorageOriginalListPositionCaptured)
                    {
                        adventureStorageOriginalListX = ToFloat(GetMember(list, "x"), 0f);
                        adventureStorageOriginalListY = ToFloat(GetMember(list, "y"), 0f);
                        adventureStorageOriginalListHeight = ToFloat(GetMember(list, "height"), 182f);
                        adventureStorageOriginalListPositionCaptured = true;
                    }

                    float initialListWidth = ToFloat(GetMember(list, "width"), 127f);
                    float initialListHeight = ToFloat(GetMember(list, "height"), 182f);
                    float scaleX = Math.Abs(ToFloat(GetMember(list, "scaleX"), 1f));
                    float scaleY = Math.Abs(ToFloat(GetMember(list, "scaleY"), 1f));
                    if (scaleX <= 0.01f) scaleX = 1f;
                    if (scaleY <= 0.01f) scaleY = 1f;
                    float initialWidth = initialListWidth * scaleX + PersonalStoragePadding * 2f;
                    float initialHeight = initialListHeight * scaleY +
                        PersonalStorageListTop + PersonalStoragePadding;
                    existingFrame = CreateAdventureCharacterStoragePanel(host, initialWidth, initialHeight);
                    if (existingFrame == null)
                        return;
                    frameCreated = true;
                }

                // Recreate missing pooled cells and retain every occupied cell,
                // even if the wearer has since lost capacity.
                int targetCount = Math.Max(requiredCount, GetHighestOccupiedBagCellCount(npc));
                if (targetCount > MaxCharacterBagCells)
                    targetCount = MaxCharacterBagCells;

                float hostWidthBeforeLayout = ToFloat(GetMember(host, "width"), 0f);
                float hostHeightBeforeLayout = ToFloat(GetMember(host, "height"), 0f);
                bool cachedAdventurePanel =
                    !frameCreated &&
                    Object.ReferenceEquals(adventureStorageBagList, list) &&
                    Object.ReferenceEquals(adventureStoragePanelHost, host) &&
                    Object.ReferenceEquals(adventureStoragePanelFrame, existingFrame) &&
                    Object.ReferenceEquals(adventureStorageNpc, npc) &&
                    adventureStorageRequiredCount == targetCount &&
                    adventureStorageChildCount == children.Length &&
                    Math.Abs(adventureStorageHostWidth - hostWidthBeforeLayout) <= 0.5f &&
                    Math.Abs(adventureStorageHostHeight - hostHeightBeforeLayout) <= 0.5f &&
                    Object.ReferenceEquals(GetMember(list, "parent"), host);
                if (cachedAdventurePanel)
                {
                    float cachedPanelWidth = ToFloat(GetMember(existingFrame, "width"), 0f);
                    float cachedPanelHeight = ToFloat(GetMember(existingFrame, "height"), 0f);
                    float cachedFrameX = hostWidthBeforeLayout - cachedPanelWidth - AdventureStorageEdgeInset;
                    float cachedFrameY = hostHeightBeforeLayout - cachedPanelHeight - AdventureStorageEdgeInset;
                    SetMember(existingFrame, "x", cachedFrameX);
                    SetMember(existingFrame, "y", cachedFrameY);
                    SetMember(list, "x", cachedFrameX + PersonalStoragePadding);
                    SetMember(list, "y", cachedFrameY + PersonalStorageListTop);
                    return;
                }

                for (int i = currentCount; i < targetCount; i++)
                {
                    object newChild = Call(list, "AddItemFromPool");
                    if (newChild == null || !buttonType.IsInstanceOfType(newChild))
                    {
                        if (newChild != null)
                            Call(list, "RemoveChildToPool", newChild);
                        Log("ERROR: Adventure bagcell pool did not create UI_Bnt_EquipItem for slot index " + i + ".");
                        return;
                    }
                }

                children = Call(list, "GetChildren") as Array;
                if (children == null)
                    return;

                object nativeCell = children.Length > 0 ? children.GetValue(0) : null;
                float nativeCellWidth = ToFloat(GetMember(nativeCell, "width"), 50f);
                float nativeCellHeight = ToFloat(GetMember(nativeCell, "height"), 66f);
                float nativeCellScaleX = ToFloat(GetMember(nativeCell, "scaleX"), 1f);
                float nativeCellScaleY = ToFloat(GetMember(nativeCell, "scaleY"), 1f);

                int displayCount = Math.Min(children.Length, MaxCharacterBagCells);
                for (int i = 0; i < displayCount; i++)
                {
                    object child = children.GetValue(i);
                    if (child == null || !buttonType.IsInstanceOfType(child))
                    {
                        Log("ERROR: Adventure bagcell child " + i + " is not UI_Bnt_EquipItem.");
                        continue;
                    }

                    object slot = Enum.ToObject(slotType, FirstCharacterBagCell + i);
                    SetMember(child, "data", slot);
                    SetMember(child, "visible", i < targetCount);
                    if (i >= VanillaCharacterBagCells)
                    {
                        if (Math.Abs(ToFloat(GetMember(child, "width"), nativeCellWidth) - nativeCellWidth) > 0.5f ||
                            Math.Abs(ToFloat(GetMember(child, "height"), nativeCellHeight) - nativeCellHeight) > 0.5f)
                            Call(child, "SetSize", nativeCellWidth, nativeCellHeight);
                        SetMember(child, "scaleX", nativeCellScaleX);
                        SetMember(child, "scaleY", nativeCellScaleY);
                    }
                }

                SetMember(list, "foldInvisibleItems", true);
                ExpandBagCellListToFit(list, children, targetCount);

                float listWidth = ToFloat(GetMember(list, "width"), 127f);
                float listHeight = ToFloat(GetMember(list, "height"), 182f);
                float listScaleX = Math.Abs(ToFloat(GetMember(list, "scaleX"), 1f));
                float listScaleY = Math.Abs(ToFloat(GetMember(list, "scaleY"), 1f));
                if (listScaleX <= 0.01f) listScaleX = 1f;
                if (listScaleY <= 0.01f) listScaleY = 1f;
                float panelWidth = listWidth * listScaleX + PersonalStoragePadding * 2f;
                float panelHeight = listHeight * listScaleY +
                    PersonalStorageListTop + PersonalStoragePadding;

                if (frameCreated ||
                    Math.Abs(ToFloat(GetMember(existingFrame, "width"), 0f) - panelWidth) > 0.5f ||
                    Math.Abs(ToFloat(GetMember(existingFrame, "height"), 0f) - panelHeight) > 0.5f)
                {
                    Call(existingFrame, "SetSize", panelWidth, panelHeight);
                    object background = FindDirectChildByName(existingFrame, "ASR_AdventureStorageBackground");
                    if (background != null)
                        DrawPersonalStorageRect(background, panelWidth, panelHeight,
                            CreateUnityColor(0.65f, 0.55f, 0.37f, 0.98f),
                            CreateUnityColor(0.12f, 0.095f, 0.065f, 0.98f));
                    object header = FindDirectChildByName(existingFrame, "ASR_AdventureStorageHeader");
                    if (header != null)
                        DrawPersonalStorageRect(header, panelWidth, 30f,
                            CreateUnityColor(0.65f, 0.55f, 0.37f, 0.98f),
                            CreateUnityColor(0.24f, 0.18f, 0.10f, 0.99f));
                    object title = FindDirectChildByName(existingFrame, "ASR_AdventureStorageTitle");
                    if (title != null)
                        Call(title, "SetSize", panelWidth - 16f, 22f);
                }

                // Keep the native GList as a direct child of thinginfo. The
                // game may resolve it by child name, so the new panel is a
                // decorative sibling rather than a replacement parent.
                if (!Object.ReferenceEquals(GetMember(list, "parent"), host))
                    Call(host, "AddChild", list);
                if (!Object.ReferenceEquals(GetMember(list, "parent"), host))
                {
                    Log("ERROR: Could not keep the adventure bagcell list attached to thinginfo.");
                    return;
                }

                SetMember(existingFrame, "touchable", false);
                SetMember(existingFrame, "draggable", false);
                SetMember(existingFrame, "visible", true);
                object backgroundObject = FindDirectChildByName(existingFrame, "ASR_AdventureStorageBackground");
                object headerObject = FindDirectChildByName(existingFrame, "ASR_AdventureStorageHeader");
                if (backgroundObject != null)
                {
                    SetMember(backgroundObject, "touchable", true);
                    SetMember(backgroundObject, "draggable", false);
                    Call(existingFrame, "SetChildIndex", backgroundObject, 0);
                }
                if (headerObject != null)
                {
                    SetMember(headerObject, "touchable", false);
                    SetMember(headerObject, "draggable", false);
                    Call(existingFrame, "SetChildIndex", headerObject, 1);
                }
                object titleObject = FindDirectChildByName(existingFrame, "ASR_AdventureStorageTitle");
                if (titleObject != null)
                    Call(existingFrame, "SetChildIndex", titleObject, 2);

                float hostWidth = ToFloat(GetMember(host, "width"), 0f);
                float hostHeight = ToFloat(GetMember(host, "height"), 0f);
                float frameX = hostWidth - panelWidth - AdventureStorageEdgeInset;
                float frameY = hostHeight - panelHeight - AdventureStorageEdgeInset;
                SetMember(existingFrame, "x", frameX);
                SetMember(existingFrame, "y", frameY);

                SetMember(list, "x", frameX + PersonalStoragePadding);
                SetMember(list, "y", frameY + PersonalStorageListTop);
                SetMember(list, "touchable", true);
                SetMember(list, "draggable", false);

                // Layer the backing frame immediately below the native list.
                int listIndex = ToInt(Call(host, "GetChildIndex", list), -1);
                if (listIndex >= 0)
                {
                    Call(host, "SetChildIndex", existingFrame, listIndex);
                    int frameIndex = ToInt(Call(host, "GetChildIndex", existingFrame), listIndex);
                    Call(host, "SetChildIndex", list, frameIndex + 1);
                }
                object scrollPane = GetMember(list, "scrollPane");
                if (scrollPane != null)
                {
                    SetMember(scrollPane, "mouseWheelEnabled", true);
                    Call(scrollPane, "SetSize", listWidth, listHeight);
                    Call(scrollPane, "UpdateScrollBarVisible");
                }

                adventureStoragePanelHost = host;
                adventureStoragePanelFrame = existingFrame;
                adventureStorageNpc = npc;
                adventureStorageRequiredCount = targetCount;
                adventureStorageChildCount = children.Length;
                adventureStorageHostWidth = hostWidth;
                adventureStorageHostHeight = hostHeight;

                Log("Fixed adventure character storage panel configured: npcId=" +
                    ToInt(GetMember(npc, "ID"), -1) +
                    ", cells=" + targetCount +
                    ", childCount=" + children.Length +
                    ", host=" + FormatUiMember(host, "name") +
                    ", hostWidth=" + hostWidth +
                    ", hostHeight=" + hostHeight +
                    ", frameX=" + FormatUiMember(existingFrame, "x") +
                    ", frameY=" + FormatUiMember(existingFrame, "y") +
                    ", frameWidth=" + panelWidth +
                    ", frameHeight=" + panelHeight +
                    ", listX=" + FormatUiMember(list, "x") +
                    ", listY=" + FormatUiMember(list, "y") +
                    ", noDrag=true, noClose=true.");
            }
            catch (Exception exception)
            {
                Log("Could not assemble fixed adventure character storage panel: " + exception);
            }
        }

        private static void RestoreAdventureCharacterStorageList()
        {
            try
            {
                if (adventureStorageBagList == null || adventureStoragePanelHost == null)
                    return;

                if (Object.ReferenceEquals(GetMember(adventureStorageBagList, "parent"), adventureStoragePanelFrame))
                    Call(adventureStoragePanelHost, "AddChild", adventureStorageBagList);

                if (adventureStorageOriginalListPositionCaptured)
                {
                    SetMember(adventureStorageBagList, "x", adventureStorageOriginalListX);
                    SetMember(adventureStorageBagList, "y", adventureStorageOriginalListY);
                    SetMember(adventureStorageBagList, "height", adventureStorageOriginalListHeight);
                }

                Array restoredChildren = Call(adventureStorageBagList, "GetChildren") as Array;
                if (restoredChildren != null)
                {
                    for (int i = 0; i < restoredChildren.Length; i++)
                    {
                        object child = restoredChildren.GetValue(i);
                        if (child != null)
                            SetMember(child, "visible", i < VanillaCharacterBagCells);
                    }
                }

                object restoredScrollPane = GetMember(adventureStorageBagList, "scrollPane");
                if (restoredScrollPane != null && adventureStorageOriginalListPositionCaptured)
                {
                    SetMember(restoredScrollPane, "mouseWheelEnabled", true);
                    Call(restoredScrollPane, "SetSize",
                        ToFloat(GetMember(adventureStorageBagList, "width"), 127f),
                        adventureStorageOriginalListHeight);
                    Call(restoredScrollPane, "UpdateScrollBarVisible");
                }

                if (adventureStoragePanelFrame != null &&
                    Object.ReferenceEquals(GetMember(adventureStoragePanelFrame, "parent"), adventureStoragePanelHost))
                {
                    Call(adventureStoragePanelHost, "RemoveChild", adventureStoragePanelFrame);
                    Call(adventureStoragePanelFrame, "Dispose");
                }

                adventureStoragePanelHost = null;
                adventureStoragePanelFrame = null;
                adventureStorageBagList = null;
                adventureStorageNpc = null;
                adventureStorageRequiredCount = -1;
                adventureStorageChildCount = 0;
                adventureStorageHostWidth = -1f;
                adventureStorageHostHeight = -1f;
                adventureStorageOriginalListPositionCaptured = false;
            }
            catch (Exception exception)
            {
                Log("Could not restore the adventure character inventory list: " + exception);
            }
        }

        private static void SetOriginalBagCellHeaderBackgroundVisible(bool visible)
        {
            int i;
            for (i = 0; i < originalBagCellHeaderDecorations.Count; i++)
            {
                object decoration = originalBagCellHeaderDecorations[i];
                if (decoration == null)
                    continue;

                bool wasVisible = i < originalBagCellHeaderDecorationVisibility.Count &&
                    originalBagCellHeaderDecorationVisibility[i];
                bool targetVisible = visible ? wasVisible : false;
                object currentVisible = GetMember(decoration, "visible");
                if (currentVisible == null ||
                    Convert.ToBoolean(currentVisible) != targetVisible)
                    SetMember(decoration, "visible", targetVisible);
            }
        }

        private static void RemoveLegacyNativeStorageFrames(object parent, object list, object preferredParent)
        {
            if (parent == null)
                return;

            Array children = Call(parent, "GetChildren") as Array;
            if (children == null)
                return;

            int removed = 0;
            int i;
            for (i = 0; i < children.Length; i++)
            {
                object child = children.GetValue(i);
                if (child == null || Object.ReferenceEquals(child, list))
                    continue;

                string typeName = child.GetType().FullName ?? String.Empty;
                string childName = Convert.ToString(GetMember(child, "name"));
                // Only remove the frame created by this mod. Other
                // UI_WindowFrame components belong to the character screen.
                bool isOldStorageFrame =
                    childName == PersonalStorageFrameName &&
                    typeName != "FairyGUI.GComponent";
                if (!isOldStorageFrame)
                    continue;

                object destination = preferredParent == null ? parent : preferredParent;
                if (Object.ReferenceEquals(GetMember(list, "parent"), child))
                    Call(destination, "AddChild", list);

                Call(parent, "RemoveChild", child);
                Call(child, "Dispose");
                removed++;
            }

            if (removed > 0)
                Log("Removed legacy native storage frame(s) by component type; count=" + removed + ".");
        }

        private static void NormalizePersonalStoragePanelHost(object window, object list)
        {
            if (window == null || list == null)
                return;

            RemoveLegacyNativeStorageFrames(window, list, window);
            // Do not scan UI_NpcInfo's other children: its UI_WindowFrame
            // is the character-window background, not the inventory panel.

            object listParent = GetMember(list, "parent");
            string listParentName = Convert.ToString(GetMember(listParent, "name"));
            if (!Object.ReferenceEquals(listParent, window) &&
                listParentName != PersonalStorageFrameName)
                Call(window, "AddChild", list);

            // Preserve the prefab's native GList transform. The prefab can
            // use a fractional scale for its small equipment cells; forcing
            // it to 1 makes the rendered cells roughly twice as large.
            if (!originalBagCellListScaleCaptured ||
                !Object.ReferenceEquals(originalBagCellListScaleSource, list))
            {
                originalBagCellListScaleSource = list;
                originalBagCellListScaleX = ToFloat(GetMember(list, "scaleX"), 1f);
                originalBagCellListScaleY = ToFloat(GetMember(list, "scaleY"), 1f);
                originalBagCellListScaleCaptured = true;
            }
            SetMember(list, "scaleX", originalBagCellListScaleX);
            SetMember(list, "scaleY", originalBagCellListScaleY);

            CaptureOriginalBagCellHeaderBackground(window, list);
            SetOriginalBagCellHeaderBackgroundVisible(false);
        }

        private static void RemoveLegacyPersonalStorageToggle(object window)
        {
            object toggle = FindDirectChildByName(window, PersonalStorageToggleName);
            if (toggle == null)
                return;

            Call(window, "RemoveChild", toggle);
            Call(toggle, "Dispose");
            Log("Removed the old standalone Hide/Show button; Storage Ring right-click now controls the panel.");
        }

        internal static bool TogglePersonalStorageFromRingUse(object panel, object context)
        {
            try
            {
                if (panel == null || context == null)
                    return false;

                object sender = GetMember(context, "sender");
                object data = GetMember(sender, "data");
                if (ToInt(data, -1) != StorageRingSlot)
                    return false;

                object npc = GetMember(panel, "npc");
                object ring = GetEquippedRing(npc);
                if (!IsStorageRing(ring))
                {
                    Log("Storage Ring right-click ignored because slot 9 does not contain a Storage Ring.");
                    return true;
                }

                if (!IsAdventureMapActive(npc))
                {
                    Log("Storage Ring use ignored outside an adventure map.");
                    return true;
                }

                object window = GetMember(panel, "UIInfo");
                object frame = FindDirectChildByName(window, PersonalStorageFrameName);
                if (frame == null)
                {
                    Log("Storage Ring use found no personal storage panel. Reopen the equipment panel and try again.");
                    return true;
                }

                bool show = !Convert.ToBoolean(GetMember(frame, "visible"));
                personalStoragePanelManuallyHidden = !show;
                personalStoragePanelManuallyHiddenNpcId =
                    ToInt(GetMember(npc, "ID"), -1);
                SetMember(frame, "visible", show);
                Log("Storage Ring used; personal storage panel visible=" + show + ".");
                return true;
            }
            catch (Exception exception)
            {
                Log("Could not toggle personal storage from Storage Ring use: " + exception);
                return true;
            }
        }

        private static MethodInfo DrawPersonalStorageRect(
            object graph, float width, float height, object lineColor, object fillColor)
        {
            if (graph == null)
                return null;

            object[] arguments = new object[] { width, height, 1, lineColor, fillColor };
            MethodInfo method = FindMethod(graph.GetType(), "DrawRect", arguments);
            if (method == null)
            {
                Log("WARNING: GGraph.DrawRect(float,float,int,Color,Color) was not found.");
                return null;
            }

            method.Invoke(graph, arguments);
            Call(graph, "SetSize", width, height);
            return method;
        }

        private static object EnsurePersonalStoragePanelBackground(
            object frame, float width, float height)
        {
            if (frame == null)
                return null;

            Type graphType = FindType("FairyGUI.GGraph");
            if (graphType == null)
            {
                Log("ERROR: FairyGUI GGraph is unavailable; storage background cannot be created.");
                return null;
            }

            object background = FindDirectChildByName(frame, "ASR_PersonalStorageBackground");
            if (background == null)
            {
                background = Activator.CreateInstance(graphType);
                SetMember(background, "name", "ASR_PersonalStorageBackground");
                Call(frame, "AddChild", background);
            }

            SetMember(background, "x", 0f);
            SetMember(background, "y", 0f);
            SetMember(background, "touchable", true);
            SetMember(background, "draggable", false);

            object lineColor = CreateUnityColor(0.65f, 0.55f, 0.37f, 0.98f);
            object fillColor = CreateUnityColor(0.12f, 0.095f, 0.065f, 0.98f);
            MethodInfo drawMethod = DrawPersonalStorageRect(
                background, width, height, lineColor, fillColor);
            Call(frame, "SetChildIndex", background, 0);

            Log("Storage panel background ensured: drawRectFound=" +
                (drawMethod != null) + ", width=" + width + ", height=" + height + ".");
            return background;
        }

        private static void OnPersonalStorageHeaderDragStart(object context)
        {
            try
            {
                object header = GetMember(context, "sender");
                if (header == null)
                    return;

                object frame = GetMember(header, "parent");
                if (frame == null)
                    return;

                // FairyGUI alternative drag: the header is the drag handle,
                // but the parent panel is the object that actually moves.
                Call(context, "PreventDefault");
                int touchPointId = ToInt(GetMember(context, "data"), -1);
                Call(frame, "StartDrag", touchPointId);
            }
            catch (Exception exception)
            {
                Log("Could not start personal storage panel drag from header: " + exception);
            }
        }

        private static bool AttachPersonalStorageHeaderDragHandler(object header)
        {
            if (header == null)
                return false;
            if (Object.ReferenceEquals(personalStorageHeaderDragBound, header))
                return true;

            object dragListener = GetMember(header, "onDragStart");
            if (dragListener == null)
            {
                Log("WARNING: Header onDragStart listener is unavailable; header dragging is disabled.");
                return false;
            }

            MethodInfo handler = typeof(Runtime).GetMethod(
                "OnPersonalStorageHeaderDragStart",
                BindingFlags.Static | BindingFlags.NonPublic);
            if (handler == null)
                return false;

            MethodInfo[] methods = dragListener.GetType().GetMethods(
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            int i;
            for (i = 0; i < methods.Length; i++)
            {
                if (methods[i].Name != "Add")
                    continue;

                ParameterInfo[] parameters = methods[i].GetParameters();
                if (parameters.Length != 1 ||
                    !typeof(Delegate).IsAssignableFrom(parameters[0].ParameterType))
                    continue;

                try
                {
                    Delegate callback = Delegate.CreateDelegate(
                        parameters[0].ParameterType, handler);
                    methods[i].Invoke(dragListener, new object[] { callback });
                    personalStorageHeaderDragBound = header;
                    Log("Attached alternative drag handler to the Personal Storage header.");
                    return true;
                }
                catch
                {
                    // Try another compatible event-listener overload.
                }
            }

            Log("WARNING: Could not attach the Personal Storage header drag handler.");
            return false;
        }

        private static void EnsurePersonalStoragePanelHeader(object frame, float width)
        {
            if (frame == null)
                return;

            Type graphType = FindType("FairyGUI.GGraph");
            if (graphType == null)
            {
                Log("WARNING: FairyGUI GGraph is unavailable; title strip cannot be drawn.");
                return;
            }

            object header = FindDirectChildByName(frame, "ASR_PersonalStorageHeader");
            if (header == null)
            {
                header = Activator.CreateInstance(graphType);
                SetMember(header, "name", "ASR_PersonalStorageHeader");
                SetMember(header, "touchable", true);
                SetMember(header, "draggable", true);
                SetMember(header, "x", 0f);
                SetMember(header, "y", 0f);

                object lineColor = CreateUnityColor(0.65f, 0.55f, 0.37f, 0.95f);
                object headerFill = CreateUnityColor(0.24f, 0.18f, 0.10f, 0.98f);
                MethodInfo createdHeaderDrawMethod = DrawPersonalStorageRect(
                    header, width, 30f, lineColor, headerFill);

                Call(frame, "AddChild", header);
                Log("Created backing strip below Personal Storage title; drawRectFound=" +
                    (createdHeaderDrawMethod != null) + ".");
            }

            SetMember(header, "x", 0f);
            SetMember(header, "y", 0f);
            SetMember(header, "touchable", true);
            SetMember(header, "draggable", true);
            AttachPersonalStorageHeaderDragHandler(header);
            object lineColorForRepair = CreateUnityColor(0.65f, 0.55f, 0.37f, 0.98f);
            object headerFillForRepair = CreateUnityColor(0.24f, 0.18f, 0.10f, 0.99f);
            MethodInfo repairedHeaderDrawMethod = DrawPersonalStorageRect(header, width, 30f,
                lineColorForRepair, headerFillForRepair);
            Call(frame, "SetChildIndex", header, 1);
            EnsurePersonalStoragePanelCloseButton(frame, width);
        }

        private static void OnPersonalStorageCloseClick(object context)
        {
            try
            {
                object button = GetMember(context, "sender");
                object frame = GetMember(button, "parent");
                if (frame == null)
                    return;

                object npc = GetMember(currentEquipmentPanel, "npc");
                int npcId = ToInt(GetMember(npc, "ID"), -1);
                personalStoragePanelManuallyHidden = true;
                personalStoragePanelManuallyHiddenNpcId = npcId;
                SetMember(frame, "visible", false);
                Log("Personal Storage close button clicked; npcId=" + npcId + ".");
            }
            catch (Exception exception)
            {
                Log("Could not close the Personal Storage panel: " + exception);
            }
        }

        private static bool AttachPersonalStorageCloseClickHandler(object button)
        {
            if (button == null)
                return false;
            if (Object.ReferenceEquals(personalStorageCloseButtonClickBound, button))
                return true;

            object clickListener = GetMember(button, "onClick");
            if (clickListener == null)
            {
                Log("WARNING: Storage panel close-button onClick listener is unavailable.");
                return false;
            }

            MethodInfo handler = typeof(Runtime).GetMethod(
                "OnPersonalStorageCloseClick",
                BindingFlags.Static | BindingFlags.NonPublic);
            if (handler == null)
                return false;

            MethodInfo[] methods = clickListener.GetType().GetMethods(
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            int i;
            for (i = 0; i < methods.Length; i++)
            {
                if (methods[i].Name != "Add")
                    continue;

                ParameterInfo[] parameters = methods[i].GetParameters();
                if (parameters.Length != 1 ||
                    !typeof(Delegate).IsAssignableFrom(parameters[0].ParameterType))
                    continue;

                try
                {
                    Delegate callback = Delegate.CreateDelegate(
                        parameters[0].ParameterType, handler);
                    methods[i].Invoke(clickListener, new object[] { callback });
                    personalStorageCloseButtonClickBound = button;
                    Log("Attached close-button click handler to the Personal Storage header.");
                    return true;
                }
                catch
                {
                    // Try another compatible event-listener overload.
                }
            }

            Log("WARNING: Could not attach the Personal Storage close-button click handler.");
            return false;
        }

        private static void EnsurePersonalStoragePanelCloseButton(object frame, float width)
        {
            if (frame == null)
                return;

            Type graphType = FindType("FairyGUI.GGraph");
            Type textType = FindType("FairyGUI.GTextField");
            if (graphType == null || textType == null)
            {
                Log("WARNING: FairyGUI GGraph/GTextField unavailable; close button cannot be created.");
                return;
            }

            object button = FindDirectChildByName(frame, "ASR_PersonalStorageCloseButton");
            if (button == null)
            {
                button = Activator.CreateInstance(graphType);
                SetMember(button, "name", "ASR_PersonalStorageCloseButton");
                Call(frame, "AddChild", button);
            }

            SetMember(button, "x", Math.Max(0f, width - 27f));
            SetMember(button, "y", 4f);
            SetMember(button, "touchable", true);
            SetMember(button, "draggable", false);
            object lineColor = CreateUnityColor(0.75f, 0.58f, 0.39f, 1f);
            object fillColor = CreateUnityColor(0.16f, 0.10f, 0.07f, 1f);
            DrawPersonalStorageRect(button, 22f, 22f, lineColor, fillColor);

            object glyph = FindDirectChildByName(button, "ASR_PersonalStorageCloseGlyph");
            if (glyph == null)
            {
                glyph = Activator.CreateInstance(textType);
                SetMember(glyph, "name", "ASR_PersonalStorageCloseGlyph");
                Call(button, "AddChild", glyph);
            }

            SetMember(glyph, "text", "X");
            SetMember(glyph, "fontSize", 16);
            SetMember(glyph, "bold", true);
            SetMember(glyph, "touchable", false);
            object glyphColor = CreateUnityColor(0.96f, 0.88f, 0.72f, 1f);
            if (glyphColor != null)
                SetMember(glyph, "color", glyphColor);
            SetMember(glyph, "x", 5f);
            SetMember(glyph, "y", -1f);
            Call(glyph, "SetSize", 12f, 24f);
            Call(button, "SetChildIndex", glyph, 0);
            Call(frame, "SetChildIndex", button, 3);
            AttachPersonalStorageCloseClickHandler(button);
        }

        private static object CreatePersonalStoragePanel(object window, float width, float height)
        {
            Type componentType = FindType("FairyGUI.GComponent");
            Type graphType = FindType("FairyGUI.GGraph");
            Type textType = FindType("FairyGUI.GTextField");
            if (componentType == null || graphType == null || textType == null)
            {
                Log("ERROR: FairyGUI GComponent, GGraph or GTextField is unavailable.");
                return null;
            }

            object frame = Activator.CreateInstance(componentType);
            SetMember(frame, "name", PersonalStorageFrameName);
            SetMember(frame, "touchable", true);
            SetMember(frame, "draggable", true);
            Call(frame, "SetSize", width, height);

            EnsurePersonalStoragePanelBackground(frame, width, height);
            EnsurePersonalStoragePanelHeader(frame, width);

            object title = Activator.CreateInstance(textType);
            SetMember(title, "name", "ASR_PersonalStorageTitle");
            SetMember(title, "text", "Personal Storage");
            SetMember(title, "fontSize", 16);
            SetMember(title, "bold", true);
            SetMember(title, "touchable", false);
            object titleColor = CreateUnityColor(0.93f, 0.84f, 0.64f, 1f);
            if (titleColor != null)
                SetMember(title, "color", titleColor);
            SetMember(title, "x", 8f);
            SetMember(title, "y", 4f);
            SetMember(title, "touchable", false);
            Call(title, "SetSize", width - 44f, 22f);
            Call(frame, "AddChild", title);
            Call(frame, "SetChildIndex", title, 2);

            Log("Created compact FairyGUI storage panel; width=" +
                width + ", height=" + height + ".");
            return frame;
        }

        private static bool EnsurePersonalStoragePanel(
            object window, object list, object npc, int occupiedCells, bool adventureMap)
        {
            if (window == null || list == null)
                return false;

            try
            {
                object equipmentPage = GetMember(window, "parent");
                if (equipmentPage == null)
                {
                    Log("WARNING: Could not locate the character information page for the personal storage frame.");
                    return false;
                }

                int npcId = ToInt(GetMember(npc, "ID"), -1);
                if (npcId != personalStoragePanelCurrentNpcId)
                {
                    personalStoragePanelCurrentNpcId = npcId;
                    personalStoragePanelManuallyHidden = false;
                    personalStoragePanelManuallyHiddenNpcId = -1;
                }

                object frame = FindDirectChildByName(window, PersonalStorageFrameName);
                bool showPanel = adventureMap || occupiedCells > VanillaCharacterBagCells;

                RemoveLegacyPersonalStorageToggle(window);

                if (!showPanel)
                {
                    personalStoragePanelManuallyHidden = false;
                    personalStoragePanelManuallyHiddenNpcId = -1;
                    if (frame != null)
                    {
                        if (Object.ReferenceEquals(GetMember(list, "parent"), frame))
                            Call(window, "AddChild", list);
                        Call(window, "RemoveChild", frame);
                        Call(frame, "Dispose");
                    }

                    SetOriginalBagCellHeaderBackgroundVisible(true);
                    if (!Object.ReferenceEquals(GetMember(list, "parent"), window))
                        Call(window, "AddChild", list);

                    SetMember(list, "scaleX", originalBagCellListScaleX);
                    SetMember(list, "scaleY", originalBagCellListScaleY);
                    SetMember(list, "x", 311f);
                    SetMember(list, "y", -40f);
                    SetMember(list, "height", VanillaBagCellListHeight);
                    SetMember(list, "lineGap", InventoryRowGap);

                    object homeScrollPane = GetMember(list, "scrollPane");
                    if (homeScrollPane != null)
                    {
                        SetMember(homeScrollPane, "mouseWheelEnabled", true);
                        Call(homeScrollPane, "SetSize",
                            ToFloat(GetMember(list, "width"), 322f),
                            VanillaBagCellListHeight);
                        Call(homeScrollPane, "UpdateScrollBarVisible");
                    }

                    Log("Personal storage frame hidden: adventureMap=" + adventureMap +
                        ", occupiedCells=" + occupiedCells +
                        "; ring slot remains in the normal equipment panel.");
                    return true;
                }

                CaptureOriginalBagCellHeaderBackground(window, list);
                SetOriginalBagCellHeaderBackgroundVisible(false);

                float listWidth = ToFloat(GetMember(list, "width"), 322f);
                float listHeight = ToFloat(GetMember(list, "height"), VanillaBagCellListHeight);
                float listScaleX = Math.Abs(ToFloat(GetMember(list, "scaleX"), originalBagCellListScaleX));
                float listScaleY = Math.Abs(ToFloat(GetMember(list, "scaleY"), originalBagCellListScaleY));
                if (listScaleX <= 0.01f) listScaleX = 1f;
                if (listScaleY <= 0.01f) listScaleY = 1f;
                float panelWidth = listWidth * listScaleX + PersonalStoragePadding * 2f;
                float panelHeight = listHeight * listScaleY + PersonalStorageListTop + PersonalStoragePadding;

                if (frame != null && frame.GetType().FullName != "FairyGUI.GComponent")
                {
                    // Upgrade installations that still have the stretched
                    // native UI_WindowFrame without disposing the inventory list.
                    if (Object.ReferenceEquals(GetMember(list, "parent"), frame))
                        Call(window, "AddChild", list);
                    Call(window, "RemoveChild", frame);
                    Call(frame, "Dispose");
                    frame = null;
                }

                bool createdFrame = false;
                if (frame == null)
                {
                    frame = CreatePersonalStoragePanel(window, panelWidth, panelHeight);
                    if (frame == null)
                        return false;

                    Call(window, "AddChild", frame);
                    if (!Object.ReferenceEquals(GetMember(frame, "parent"), window))
                    {
                        Log("ERROR: Could not attach compact personal storage panel to UI_WindowEquip.");
                        return false;
                    }
                    createdFrame = true;
                }

                EnsurePersonalStoragePanelBackground(frame, panelWidth, panelHeight);
                EnsurePersonalStoragePanelHeader(frame, panelWidth);

                if (!createdFrame)
                {
                    float oldFrameWidth = ToFloat(GetMember(frame, "width"), 0f);
                    float oldFrameHeight = ToFloat(GetMember(frame, "height"), 0f);
                    bool frameSizeChanged = Math.Abs(oldFrameWidth - panelWidth) > 0.5f ||
                        Math.Abs(oldFrameHeight - panelHeight) > 0.5f;
                    if (frameSizeChanged)
                        Call(frame, "SetSize", panelWidth, panelHeight);

                    EnsurePersonalStoragePanelBackground(frame, panelWidth, panelHeight);
                    EnsurePersonalStoragePanelHeader(frame, panelWidth);

                    object titleRepair = FindDirectChildByName(frame, "ASR_PersonalStorageTitle");
                    if (titleRepair != null)
                    {
                        SetMember(titleRepair, "x", 8f);
                        SetMember(titleRepair, "y", 4f);
                        SetMember(titleRepair, "touchable", false);
                        Call(titleRepair, "SetSize", panelWidth - 44f, 22f);
                        Call(frame, "SetChildIndex", titleRepair, 2);
                    }
                }

                // Set the initial position once. The frame is a child of the
                // equipment window, so it follows that window while retaining
                // the user's dragged position between inventory refreshes.
                if (createdFrame)
                {
                    float equipmentPageX = ToFloat(GetMember(equipmentPage, "x"), 0f);
                    float equipmentPageY = ToFloat(GetMember(equipmentPage, "y"), 0f);
                    float equipmentPageWidth = ToFloat(GetMember(equipmentPage, "width"), 398f);
                    float windowX = ToFloat(GetMember(window, "x"), 0f);
                    float windowY = ToFloat(GetMember(window, "y"), 0f);

                    // Align the panel's right edge with the character page's
                    // right edge, leaving a small inset. This moves the panel
                    // away from the left side while keeping its full width above
                    // the main window.
                    // Convert the page-space position into UI_WindowEquip-local coordinates.
                    SetMember(frame, "x",
                        equipmentPageX + equipmentPageWidth - panelWidth - 8f - windowX +
                        panelWidth * PersonalStorageHorizontalShiftFraction);
                    SetMember(frame, "y",
                        equipmentPageY - windowY - panelHeight - 8f);
                }
                // The frame receives dragging only through the transparent
                // header hit region; the background and inventory list intercept
                // input so dragging elsewhere is disabled.
                SetMember(frame, "draggable", false);
                object panelBackground = FindDirectChildByName(frame, "ASR_PersonalStorageBackground");
                if (panelBackground != null)
                {
                    SetMember(panelBackground, "touchable", true);
                    SetMember(panelBackground, "draggable", false);
                }

                object panelHeader = FindDirectChildByName(frame, "ASR_PersonalStorageHeader");
                if (panelHeader != null)
                {
                    SetMember(panelHeader, "touchable", true);
                    SetMember(panelHeader, "draggable", true);
                    AttachPersonalStorageHeaderDragHandler(panelHeader);
                }
                // Only initialize visibility when creating the frame. Later
                // inventory refreshes must not reopen it or override the
                // equipment tab's own visibility state.
                if (createdFrame)
                {
                    SetMember(frame, "visible",
                        !(personalStoragePanelManuallyHidden &&
                          personalStoragePanelManuallyHiddenNpcId == npcId));
                }

                // Keep slots at their native dimensions and spacing. The
                // previous frame-scale compensation doubled every row.
                if (!Object.ReferenceEquals(GetMember(list, "parent"), frame))
                    Call(frame, "AddChild", list);
                if (!Object.ReferenceEquals(GetMember(list, "parent"), frame))
                {
                    Log("ERROR: Could not move the personal inventory list into its compact panel.");
                    return false;
                }

                SetMember(list, "x", PersonalStoragePadding);
                SetMember(list, "y", PersonalStorageListTop);
                SetMember(list, "lineGap", InventoryRowGap);
                SetMember(list, "scaleX", originalBagCellListScaleX);
                SetMember(list, "scaleY", originalBagCellListScaleY);
                SetMember(list, "touchable", true);
                SetMember(list, "draggable", false);

                object scrollPane = GetMember(list, "scrollPane");
                if (scrollPane != null)
                {
                    SetMember(scrollPane, "mouseWheelEnabled", true);
                    Call(scrollPane, "SetSize",
                        ToFloat(GetMember(list, "width"), listWidth),
                        listHeight);
                    Call(scrollPane, "UpdateScrollBarVisible");
                }

                IDictionary currentButtons = GetMember(currentEquipmentPanel, "bnts") as IDictionary;
                object ringSlot = GetStorageRingSlotKey();
                object ringButton = currentButtons != null && ringSlot != null &&
                    currentButtons.Contains(ringSlot) ? currentButtons[ringSlot] : null;

                Log("Personal Storage compact panel layout: adventureMap=" + adventureMap +
                    ", occupiedCells=" + occupiedCells +
                    ", frameType=" + frame.GetType().FullName +
                    ", frameX=" + FormatUiMember(frame, "x") +
                    ", frameY=" + FormatUiMember(frame, "y") +
                    ", frameWidth=" + FormatUiMember(frame, "width") +
                    ", frameHeight=" + FormatUiMember(frame, "height") +
                    ", listX=" + FormatUiMember(list, "x") +
                    ", listY=" + FormatUiMember(list, "y") +
                    ", listScaleX=" + FormatUiMember(list, "scaleX") +
                    ", listScaleY=" + FormatUiMember(list, "scaleY") +
                    ", listHeight=" + FormatUiMember(list, "height") +
                    ", ringButtonParentIsEquipmentWindow=" +
                    Object.ReferenceEquals(GetMember(ringButton, "parent"), window) + ".");
                return true;
            }
            catch (Exception exception)
            {
                Log("Could not assemble compact personal Storage panel: " + exception);
                return false;
            }
        }

        private static void EnsureInventoryVerticalScrollBar(object list, object scrollPane)
        {
            object existing = GetMember(scrollPane, "vtScrollBar");
            if (existing != null)
                return;

            Type configType = FindType("FairyGUI.UIConfig");
            string resourceUrl = Convert.ToString(GetStaticMember(configType, "verticalScrollBar"));
            if (String.IsNullOrEmpty(resourceUrl))
            {
                Log("WARNING: FairyGUI.UIConfig.verticalScrollBar is empty; cannot create a native inventory scrollbar.");
                return;
            }

            Type packageType = FindType("FairyGUI.UIPackage");
            Type scrollBarType = FindType("FairyGUI.GScrollBar");
            object scrollBar = CallStatic(packageType, "CreateObjectFromURL", resourceUrl);
            if (scrollBar == null || scrollBarType == null || !scrollBarType.IsInstanceOfType(scrollBar))
            {
                Log("WARNING: Could not create FairyGUI.GScrollBar from " + resourceUrl + ".");
                return;
            }

            if (!SetMember(scrollPane, "_vtScrollBar", scrollBar))
            {
                Log("WARNING: Could not assign the native scrollbar to ScrollPane._vtScrollBar.");
                return;
            }

            object owner = GetMember(scrollPane, "owner");
            object rootContainer = GetMember(owner, "rootContainer");
            object displayObject = GetMember(scrollBar, "displayObject");
            if (rootContainer == null || displayObject == null)
            {
                SetMember(scrollPane, "_vtScrollBar", null);
                Log("WARNING: Scrollbar created, but the ScrollPane root display container was unavailable.");
                return;
            }

            Call(scrollBar, "SetScrollPane", scrollPane, true);
            object added = Call(rootContainer, "AddChild", displayObject);
            if (added == null)
            {
                // Some FairyGUI builds return void from AddChild. Verify the
                // component was attached by checking its display object's
                // parent instead of treating a null return as failure.
                object displayParent = GetMember(displayObject, "parent");
                if (displayParent == null)
                {
                    SetMember(scrollPane, "_vtScrollBar", null);
                    Log("WARNING: Native inventory scrollbar could not be attached to the FairyGUI root.");
                    return;
                }
            }

            Call(scrollPane, "SetSize",
                ToFloat(GetMember(list, "width"), 322f),
                ToFloat(GetMember(list, "height"), 72f));
            Call(scrollPane, "UpdateScrollBarVisible");

            Log("Created native inventory vertical scrollbar from " + resourceUrl +
                "; width=" + ToFloat(GetMember(scrollBar, "width"), 0f) +
                ", height=" + ToFloat(GetMember(scrollBar, "height"), 0f) + ".");
        }

        private static void LogBagCellBackgroundSiblings(object list, float previousHeight)
        {
            if (bagCellSiblingDiagnosticsLogged || list == null)
                return;

            bagCellSiblingDiagnosticsLogged = true;
            object parent = GetMember(list, "parent");
            int depth;
            for (depth = 0; depth < 3 && parent != null; depth++)
            {
                Array siblings = Call(parent, "GetChildren") as Array;
                Log("Bag UI parent: depth=" + depth +
                    ", type=" + parent.GetType().FullName +
                    ", name=" + FormatUiMember(parent, "name") +
                    ", x=" + FormatUiMember(parent, "x") +
                    ", y=" + FormatUiMember(parent, "y") +
                    ", width=" + FormatUiMember(parent, "width") +
                    ", height=" + FormatUiMember(parent, "height") +
                    ", children=" + (siblings == null ? -1 : siblings.Length) + ".");

                if (siblings != null)
                {
                    int i;
                    for (i = 0; i < siblings.Length; i++)
                    {
                        object sibling = siblings.GetValue(i);
                        if (sibling == null)
                            continue;

                        Log("Bag UI sibling: depth=" + depth +
                            ", index=" + i +
                            ", isList=" + Object.ReferenceEquals(sibling, list) +
                            ", type=" + sibling.GetType().FullName +
                            ", name=" + FormatUiMember(sibling, "name") +
                            ", resourceURL=" + FormatUiMember(sibling, "resourceURL") +
                            ", x=" + FormatUiMember(sibling, "x") +
                            ", y=" + FormatUiMember(sibling, "y") +
                            ", width=" + FormatUiMember(sibling, "width") +
                            ", height=" + FormatUiMember(sibling, "height") +
                            ", visible=" + FormatUiMember(sibling, "visible") + ".");
                    }
                }

                parent = GetMember(parent, "parent");
            }
        }

        private static float ToFloat(object value, float fallback)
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

        private static void LogBagCellUiLayout(object list, Array children)
        {
            if (list == null || children == null)
                return;

            try
            {
                Log("Bag UI layout: listType=" + list.GetType().FullName +
                    ", childCount=" + children.Length +
                    ", numItems=" + FormatUiMember(list, "numItems") +
                    ", x=" + FormatUiMember(list, "x") +
                    ", y=" + FormatUiMember(list, "y") +
                    ", width=" + FormatUiMember(list, "width") +
                    ", height=" + FormatUiMember(list, "height") +
                    ", layout=" + FormatUiMember(list, "_layout") +
                    ", lineCount=" + FormatUiMember(list, "_lineCount") +
                    ", columnCount=" + FormatUiMember(list, "_columnCount") +
                    ", lineGap=" + FormatUiMember(list, "_lineGap") +
                    ", columnGap=" + FormatUiMember(list, "_columnGap") +
                    ", autoResizeItem=" + FormatUiMember(list, "_autoResizeItem") +
                    ", virtual=" + FormatUiMember(list, "_virtual") +
                    ", foldInvisibleItems=" + FormatUiMember(list, "foldInvisibleItems") +
                    ", scrollPane=" + FormatUiMember(list, "scrollPane") + ".");

                int i;
                int count = Math.Min(children.Length, VanillaCharacterBagCells + MaxTier * 6);
                for (i = 0; i < count; i++)
                {
                    object child = children.GetValue(i);
                    if (child == null)
                        continue;

                    Log("Bag UI child: index=" + i +
                        ", data=" + FormatUiMember(child, "data") +
                        ", x=" + FormatUiMember(child, "x") +
                        ", y=" + FormatUiMember(child, "y") +
                        ", width=" + FormatUiMember(child, "width") +
                        ", height=" + FormatUiMember(child, "height") +
                        ", scaleX=" + FormatUiMember(child, "scaleX") +
                        ", scaleY=" + FormatUiMember(child, "scaleY") +
                        ", visible=" + FormatUiMember(child, "visible") +
                        ", visibleInHierarchy=" + FormatUiMember(child, "visibleInHierarchy") +
                        ", parentIsList=" + Object.ReferenceEquals(GetMember(child, "parent"), list) + ".");
                }
            }
            catch (Exception exception)
            {
                Log("Bag UI layout diagnostics failed: " + exception);
            }
        }

        private static string FormatUiMember(object target, string name)
        {
            object value = GetMember(target, name);
            if (value == null)
                return "<null>";

            return Convert.ToString(value);
        }

        private static void InvalidateCharacterBagCellUiCache()
        {
            lastPreparedUiStateValid = false;
            lastPreparedUiPanel = null;
            lastPreparedUiNpc = null;
            lastPreparedUiList = null;
            lastPreparedUiRing = null;
            lastPreparedUiMap = null;
            lastPreparedUiDisplayCount = -1;
            lastPreparedUiChildCount = 0;
        }

        internal static void RefreshCharacterEquipmentUi(object npc)
        {
            object panel = currentEquipmentPanel;
            if (panel == null || !Object.ReferenceEquals(GetMember(panel, "npc"), npc))
                return;

            RefreshCurrentCharacterEquipmentUi();
        }

        internal static void RefreshCurrentCharacterEquipmentUi()
        {
            object panel = currentEquipmentPanel;
            if (panel == null)
                return;

            try
            {
                InvalidateCharacterBagCellUiCache();
                Call(panel, "UpdateDate");
            }
            catch (Exception exception)
            {
                Log("Could not refresh character inventory UI: " + exception);
            }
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
                // Storage Rings are passive equipment, not usable items.
                // This flag otherwise adds the generic right-click-to-use tooltip hint.
                SetMember(item, "NeedClick", false);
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
                if (logType == null)
                    return;

                // ACS 1.268 declares KLog.Dbg(string, object[]). Supply
                // the params array explicitly; FindMethod matches argument
                // count and types rather than expanding params automatically.
                CallStatic(logType, "Dbg",
                    "[AdventureStorageRings] " + message,
                    new object[0]);
            }
            catch
            {
                // Logging must never prevent the game from loading.
            }
        }
    }
}