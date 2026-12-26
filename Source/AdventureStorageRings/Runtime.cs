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
        private static object currentEquipmentPanel;
        private static bool bagCellSiblingDiagnosticsLogged;
        private static object currentCharacterBagCellList;
        private const int MaxVisibleCharacterBagRows = 3;
        private const float VanillaBagCellListHeight = 72f;
        private const int InventoryRowGap = -12;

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
                object buttonParent = GetMember(button, "parent");
                bool buttonInStoragePanel = IsStoragePanelForWindow(buttonParent, window);
                bool slotWasValid = button != null &&
                    buttonType.IsInstanceOfType(button) &&
                    (Object.ReferenceEquals(buttonParent, window) || buttonInStoragePanel);
                if (button != null && !buttonType.IsInstanceOfType(button))
                {
                    Log("WARNING: Slot 9 dictionary entry is not a UI_Bnt_EquipItem; replacing it.");
                    button = null;
                }

                bool needsRepair = !slotWasValid;

                // Recover the button from the dedicated storage frame or the
                // equipment window if the bnts dictionary was rebuilt.
                if (button == null)
                {
                    object storagePanel = FindDirectChildByName(window, "ASR_PersonalStoragePanel");
                    Array panelChildren = storagePanel == null ? null :
                        Call(storagePanel, "GetChildren") as Array;
                    if (panelChildren != null)
                    {
                        int panelIndex;
                        for (panelIndex = 0; panelIndex < panelChildren.Length; panelIndex++)
                        {
                            object candidate = panelChildren.GetValue(panelIndex);
                            if (candidate != null && buttonType.IsInstanceOfType(candidate) &&
                                ToInt(GetMember(candidate, "data"), -1) == StorageRingSlot)
                            {
                                button = candidate;
                                break;
                            }
                        }
                    }
                }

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
                buttonInStoragePanel = IsStoragePanelForWindow(parent, window);
                if (!Object.ReferenceEquals(parent, window) && !buttonInStoragePanel)
                {
                    Call(window, "AddChild", button);
                    parent = GetMember(button, "parent");
                }

                buttonInStoragePanel = IsStoragePanelForWindow(parent, window);
                if (!Object.ReferenceEquals(parent, window) && !buttonInStoragePanel)
                {
                    Log("ERROR: Could not attach the Storage Ring button to its equipment UI.");
                    return false;
                }

                if (buttonInStoragePanel)
                {
                    SetMember(button, "x", 12f);
                    SetMember(button, "y", 32f);
                }
                else
                {
                    float windowWidth = 563f;
                    float buttonWidth = 64f;
                    object widthValue = GetMember(window, "width");
                    object buttonWidthValue = GetMember(button, "width");
                    if (widthValue != null)
                        windowWidth = Convert.ToSingle(widthValue);
                    if (buttonWidthValue != null)
                        buttonWidth = Convert.ToSingle(buttonWidthValue);

                    SetMember(button, "x", Math.Max(0f, (windowWidth - buttonWidth) / 2f));
                    SetMember(button, "y", 62f);
                }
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

        internal static void PrepareCharacterBagCellUi(object panel)
        {
            if (panel == null)
                return;

            currentEquipmentPanel = panel;
            EnsureStorageRingEquipmentButton(panel);
            object npc = GetMember(panel, "npc");
            if (npc == null)
                return;

            object ringInSlot = GetEquippedRing(npc);
            object equip = GetMember(npc, "Equip");
            IDictionary equipmentMap = GetMember(equip, "m_mapEquips") as IDictionary;
            object npcName = GetMember(npc, "Name");
            object npcId = GetMember(npc, "ID");
            string slot9Description = ringInSlot == null
                ? "<empty>"
                : GetDefName(ringInSlot) + " T" + ToInt(GetMember(ringInSlot, "Rate"), 0);
            string keySummary = String.Empty;
            if (equipmentMap != null)
            {
                foreach (DictionaryEntry entry in equipmentMap)
                {
                    if (keySummary.Length > 0)
                        keySummary += ",";
                    keySummary += ToInt(entry.Key, -1) + "=" +
                        (entry.Value == null ? "<null>" : GetDefName(entry.Value));
                }
            }

            Log("Equipment UI context: panelHash=" + panel.GetHashCode() +
                ", npcHash=" + npc.GetHashCode() +
                ", npcName=" + Convert.ToString(npcName) +
                ", npcId=" + Convert.ToString(npcId) +
                ", slot9=" + slot9Description +
                ", equipmentKeys=[" + keySummary + "].");

            object ui = GetMember(panel, "UIInfo");
            object list = GetMember(ui, "m_bagcell");
            currentCharacterBagCellList = list;
            if (list == null)
            {
                Log("WARNING: UI_WindowEquip.m_bagcell was not found.");
                return;
            }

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
            int requiredCount = GetNpcBagCellDisplayCount(npc);
            if (requiredCount > MaxCharacterBagCells)
                requiredCount = MaxCharacterBagCells;

            // m_bagcell is a regular GList in the 1.268 generated equipment
            // window. GList.numItems only creates items for virtual lists;
            // create additional regular-list children from the list's own
            // default item so they retain the game's native button component.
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

            // Panel_Equpt's constructor registers the six prefab children once.
            // Any cells created after construction must be registered here
            // before the original UpdateDate iterates bnts and binds handlers.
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

                SetMember(child, "data", slot);
                SetMember(child, "visible", i < requiredCount);
            }

            // Preserve a contiguous layout when empty overflow cells are hidden.
            SetMember(list, "foldInvisibleItems", true);

            // Expand the list inside its own scroll viewport, then assemble
            // the ring slot and personal cells into a separate framed panel.
            ExpandBagCellListToFit(list, children, requiredCount);

            object ringSlot = GetStorageRingSlotKey();
            object ringButton = ringSlot != null && buttons.Contains(ringSlot)
                ? buttons[ringSlot]
                : null;
            if (ringButton == null)
            {
                Log("WARNING: Storage Ring button is not registered; cannot assemble the separate panel yet.");
                return;
            }

            EnsurePersonalStoragePanel(ui, list, ringButton);

            children = Call(list, "GetChildren") as Array;
            LogBagCellUiLayout(list, children);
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
                // The separate UI_WindowFrame contains the ring slot and list;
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
            if (scrollPane == null || currentCharacterBagCellList == null)
                return false;

            return Object.ReferenceEquals(
                GetMember(scrollPane, "owner"),
                currentCharacterBagCellList);
        }

        internal static void StopCharacterPreviewWheelRotation(object scrollPane, object context)
        {
            if (!IsCharacterBagCellScrollPane(scrollPane) || context == null)
                return;

            // Preserve the ScrollPane's own mouse-wheel handler but prevent
            // the event from bubbling to the character-preview rotator.
            Call(context, "StopPropagation");
        }

        private static bool IsStoragePanelForWindow(object candidate, object window)
        {
            return candidate != null &&
                Object.ReferenceEquals(GetMember(candidate, "parent"), window) &&
                Convert.ToString(GetMember(candidate, "name")) == "ASR_PersonalStoragePanel";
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

        private static object CreateVector2(float x, float y)
        {
            Type vectorType = FindType("UnityEngine.Vector2");
            if (vectorType == null)
                return null;

            return Activator.CreateInstance(vectorType, new object[] { x, y });
        }

        private static float VectorComponent(object vector, string component, float fallback)
        {
            return ToFloat(GetMember(vector, component), fallback);
        }

        private static bool EnsurePersonalStoragePanel(object window, object list, object ringButton)
        {
            if (window == null || list == null || ringButton == null)
                return false;

            try
            {
                Type frameType = FindType("XiaWorld.UI.InGame.UI_WindowFrame");
                Type packageType = FindType("FairyGUI.UIPackage");
                const string frameUrl = "ui://0xrxw6g7hdhl1j";

                object frame = FindDirectChildByName(window, "ASR_PersonalStoragePanel");
                if (frame == null)
                {
                    object created = CallStatic(packageType, "CreateObjectFromURL", frameUrl);
                    if (created == null || frameType == null || !frameType.IsInstanceOfType(created))
                    {
                        Log("ERROR: Could not create a native UI_WindowFrame for the personal Storage Ring panel.");
                        return false;
                    }

                    frame = created;
                    SetMember(frame, "name", "ASR_PersonalStoragePanel");

                    // Keep the frame behind the existing equipment controls.
                    // It remains a child of UI_WindowEquip and follows tab visibility.
                    Call(window, "AddChildAt", frame, 1);
                    if (!Object.ReferenceEquals(GetMember(frame, "parent"), window))
                    {
                        Log("ERROR: Could not attach the personal Storage Ring frame to UI_WindowEquip.");
                        return false;
                    }

                    Log("Created separate personal Storage Ring panel from " + frameUrl + ".");
                }

                float listWidth = ToFloat(GetMember(list, "width"), 322f);
                float listHeight = ToFloat(GetMember(list, "height"), VanillaBagCellListHeight);
                const float padding = 12f;
                const float listTop = 112f;
                float panelWidth = listWidth + padding * 2f;
                float panelHeight = listTop + listHeight + 14f;

                // Find the right edge of all existing UI_NpcInfo contents.
                // The new panel is moved outside that region rather than
                // stretching or translating the vanilla equipment layout.
                object infoParent = GetMember(window, "parent");
                object root = GetStaticMember(FindType("FairyGUI.GRoot"), "inst");
                float infoMaxRight = 0f;
                if (infoParent != null)
                {
                    Array infoChildren = Call(infoParent, "GetChildren") as Array;
                    if (infoChildren != null)
                    {
                        int i;
                        for (i = 0; i < infoChildren.Length; i++)
                        {
                            object sibling = infoChildren.GetValue(i);
                            if (sibling == null || Object.ReferenceEquals(sibling, window))
                                continue;

                            object visibleValue = GetMember(sibling, "visible");
                            if (visibleValue != null && !Convert.ToBoolean(visibleValue))
                                continue;

                            float right = ToFloat(GetMember(sibling, "x"), 0f) +
                                ToFloat(GetMember(sibling, "width"), 0f);
                            if (right > infoMaxRight)
                                infoMaxRight = right;
                        }
                    }
                }

                object positionGlobal = infoParent == null ? null :
                    Call(infoParent, "LocalToGlobal",
                        CreateVector2(infoMaxRight + 18f, ToFloat(GetMember(window, "y"), 0f)));
                object positionRoot = root == null || positionGlobal == null ? null :
                    Call(root, "GlobalToLocal", positionGlobal);

                if (positionRoot != null)
                {
                    float rootX = VectorComponent(positionRoot, "x", 0f);
                    float rootY = VectorComponent(positionRoot, "y", 0f);
                    float rootWidth = ToFloat(GetMember(root, "width"), 1920f);
                    float rootHeight = ToFloat(GetMember(root, "height"), 1080f);

                    if (rootX + panelWidth > rootWidth - 12f)
                    {
                        // If there is no horizontal room, place the panel below
                        // the character information window instead.
                        object belowGlobal = infoParent == null ? null :
                            Call(infoParent, "LocalToGlobal",
                                CreateVector2(12f, ToFloat(GetMember(infoParent, "height"), 437f) + 14f));
                        object belowRoot = belowGlobal == null ? null : Call(root, "GlobalToLocal", belowGlobal);
                        float belowY = VectorComponent(belowRoot, "y", rootHeight - panelHeight - 12f);
                        if (belowY + panelHeight <= rootHeight - 12f)
                        {
                            rootX = VectorComponent(belowRoot, "x", 12f);
                            rootY = belowY;
                        }
                        else
                        {
                            rootX = Math.Max(12f, rootWidth - panelWidth - 12f);
                            rootY = Math.Max(12f, Math.Min(rootY, rootHeight - panelHeight - 12f));
                            Log("WARNING: Limited screen space for separate personal storage panel; using rightmost available position.");
                        }
                    }

                    object globalPosition = Call(root, "LocalToGlobal", CreateVector2(rootX, rootY));
                    object windowPosition = Call(window, "GlobalToLocal", globalPosition);
                    SetMember(frame, "x", VectorComponent(windowPosition, "x", infoMaxRight + 18f));
                    SetMember(frame, "y", VectorComponent(windowPosition, "y", ToFloat(GetMember(window, "y"), 0f)));
                }
                else
                {
                    float windowX = ToFloat(GetMember(window, "x"), 0f);
                    SetMember(frame, "x", Math.Max(0f, infoMaxRight + 18f - windowX));
                    SetMember(frame, "y", 0f);
                    Log("WARNING: GRoot coordinate conversion unavailable; using local fallback position for personal storage panel.");
                }

                SetMember(frame, "width", panelWidth);
                SetMember(frame, "height", panelHeight);
                SetMember(frame, "visible", true);

                object frameTitle = GetMember(frame, "m_title");
                if (frameTitle != null)
                    SetMember(frameTitle, "text", "Personal Storage");

                // Hide the old one-row header decoration; the new frame is the
                // complete backing for both the ring slot and personal cells.
                object oldHeader = FindDirectChildByName(window, "n130");
                if (oldHeader != null)
                    SetMember(oldHeader, "visible", false);
                object oldTitle = FindDirectChildByName(window, "n133");
                if (oldTitle != null)
                    SetMember(oldTitle, "visible", false);

                // The old n131 FairyGUI group described the original
                // one-row decoration. Detach these objects from that group
                // before placing them in the standalone frame.
                SetMember(ringButton, "group", null);
                SetMember(list, "group", null);

                if (!Object.ReferenceEquals(GetMember(ringButton, "parent"), frame))
                    Call(frame, "AddChild", ringButton);
                if (!Object.ReferenceEquals(GetMember(list, "parent"), frame))
                    Call(frame, "AddChild", list);

                if (!Object.ReferenceEquals(GetMember(ringButton, "parent"), frame) ||
                    !Object.ReferenceEquals(GetMember(list, "parent"), frame))
                {
                    Log("ERROR: Could not move the Storage Ring button and personal inventory list into the new frame.");
                    return false;
                }

                SetMember(ringButton, "x", padding);
                SetMember(ringButton, "y", 32f);
                SetMember(ringButton, "visible", true);
                SetMember(list, "x", padding);
                SetMember(list, "y", listTop);

                Array frameChildren = Call(frame, "GetChildren") as Array;
                if (frameChildren != null)
                {
                    int i;
                    for (i = 0; i < frameChildren.Length; i++)
                    {
                        object child = frameChildren.GetValue(i);
                        if (child == null || Object.ReferenceEquals(child, list) ||
                            Object.ReferenceEquals(child, ringButton))
                            continue;

                        string name = Convert.ToString(GetMember(child, "name"));
                        if (!String.IsNullOrEmpty(name) &&
                            name.IndexOf("close", StringComparison.OrdinalIgnoreCase) >= 0)
                            SetMember(child, "visible", false);
                    }
                }

                Log("Personal Storage panel layout: x=" + FormatUiMember(frame, "x") +
                    ", y=" + FormatUiMember(frame, "y") +
                    ", width=" + FormatUiMember(frame, "width") +
                    ", height=" + FormatUiMember(frame, "height") +
                    ", ringButtonX=" + FormatUiMember(ringButton, "x") +
                    ", ringButtonY=" + FormatUiMember(ringButton, "y") +
                    ", listX=" + FormatUiMember(list, "x") +
                    ", listY=" + FormatUiMember(list, "y") +
                    ", listHeight=" + FormatUiMember(list, "height") +
                    ", infoMaxRight=" + infoMaxRight + ".");
                return true;
            }
            catch (Exception exception)
            {
                Log("Could not assemble separate personal Storage panel: " + exception);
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