using System.Linq.Expressions;
using StationeryPack.Core;
using StationeryPack.UI;
using GearNames = StationeryPack.Core.GearNames;

namespace StationeryPack.Patches
{
    /// <summary>
    /// Connects <c>GEAR_Notebook</c>, <c>GEAR_TornPage</c>, and <c>GEAR_Pen*</c> items to inventory
    /// actions, dynamic page-count weights, enriched tooltips, and burned-page tracking.
    /// </summary>
    internal static class InventoryNotebookPatches
    {
        internal static bool IsRussianLanguage()
        {
            try
            {
                string? lang = Localization.Language;
                return !string.IsNullOrEmpty(lang) &&
                       lang.StartsWith("Rus", StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return true;
            }
        }

        internal static void ShowLocalizedHudMessage(string ruText, string enText)
        {
            try
            {
                HUDMessage.AddMessage(IsRussianLanguage() ? ruText : enText, false, true);
            }
            catch
            {
                // Ignore HUDMessage calls when HUD panel is not initialized yet
            }
        }

        private static bool TryHandleStationeryUse(GearItem? gi)
        {
            if (gi == null || ModMain.Overlay == null)
            {
                return false;
            }

            string name = GearNames.Normalize(gi.name);
            if (string.IsNullOrEmpty(name))
            {
                return false;
            }

            if (GearNames.IsNotebook(name))
            {
                SaveGamePatches.SyncActiveSlotIfAvailable();
                string guid = NotebookInventoryBridge.GetOrAssignPersistentItemGuid(gi);
                ModMain.Overlay.OpenNotebook(gi.m_InstanceID, guid);
                return true;
            }

            if (GearNames.IsTornPage(name))
            {
                SaveGamePatches.SyncActiveSlotIfAvailable();
                string guid = NotebookInventoryBridge.GetOrAssignPersistentItemGuid(gi);
                ModMain.Overlay.OpenTornPage(gi.m_InstanceID, guid);
                return true;
            }

            if (GearNames.IsPencil(name))
            {
                return CharcoalSurveyPatches.TryStartPencilMapSurvey(gi);
            }

            if (GearNames.IsPen(name))
            {
                if (gi.GetNormalizedCondition() <= 0.001f)
                {
                    NotebookInventoryBridge.PlayGuiError();
                    ShowLocalizedHudMessage("В этой ручке закончились чернила.", "This pen is out of ink.");
                    return true;
                }

                GearItem? notebook = NotebookInventoryBridge.FindFirstNotebookGearItem();
                if (notebook != null)
                {
                    SaveGamePatches.SyncActiveSlotIfAvailable();
                    string nbGuid = NotebookInventoryBridge.GetOrAssignPersistentItemGuid(notebook);
                    ModMain.Overlay.OpenNotebookWithTool(notebook.m_InstanceID, gi.m_InstanceID, nbGuid);
                    return true;
                }

                NotebookInventoryBridge.PlayGuiError();
                ShowLocalizedHudMessage(
                    "В инвентаре нет кожаного блокнота для записи.",
                    "You need a survival notebook in your inventory to write.");
                return true;
            }

            return false;
        }

        /// <summary>
        /// Compiled zero-allocation delegate setting <c>GearItem.WeightKG</c> across both TLD 2.25 (<c>float</c>)
        /// and TLD Unity 6 (<c>Il2CppTLD.IntBackedUnit.ItemWeight.FromKilograms(float)</c>).
        /// </summary>
        private static class GearWeightSetter
        {
            private static readonly Action<GearItem, float>? FastSetter = BuildFastSetter();

            public static void TrySetWeightKg(GearItem item, float kilograms)
            {
                if (FastSetter == null)
                {
                    return;
                }

                try
                {
                    FastSetter(item, kilograms);
                }
                catch
                {
                    // Ignore transient IL2CPP setter failures
                }
            }

            private static Action<GearItem, float>? BuildFastSetter()
            {
                try
                {
                    PropertyInfo? weightProp = typeof(GearItem).GetProperty(
                        "WeightKG",
                        BindingFlags.Public | BindingFlags.Instance);
                    MethodInfo? setMethod = weightProp?.SetMethod;
                    if (weightProp == null || setMethod == null)
                    {
                        return null;
                    }

                    Type propType = weightProp.PropertyType;
                    ParameterExpression giParam = Expression.Parameter(typeof(GearItem), "gi");
                    ParameterExpression kgParam = Expression.Parameter(typeof(float), "kg");

                    if (propType == typeof(float))
                    {
                        return Expression.Lambda<Action<GearItem, float>>(
                            Expression.Call(giParam, setMethod, kgParam),
                            giParam,
                            kgParam).Compile();
                    }

                    MethodInfo? fromKilograms = propType.GetMethod(
                        "FromKilograms",
                        BindingFlags.Public | BindingFlags.Static,
                        binder: null,
                        types: new[] { typeof(float) },
                        modifiers: null);

                    if (fromKilograms != null)
                    {
                        try
                        {
                            return Expression.Lambda<Action<GearItem, float>>(
                                Expression.Call(giParam, setMethod, Expression.Call(fromKilograms, kgParam)),
                                giParam,
                                kgParam).Compile();
                        }
                        catch
                        {
                            // Reflection fallback if dynamic IL compilation of value-type interop is restricted
                            return (gi, kg) =>
                            {
                                object? unitVal = fromKilograms.Invoke(null, new object[] { kg });
                                if (unitVal != null)
                                {
                                    setMethod.Invoke(gi, new[] { unitVal });
                                }
                            };
                        }
                    }
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[{BuildInfo.Name}] Failed to initialize dynamic weight setter: {ex.Message}");
                }

                return null;
            }
        }

        /// <summary>
        /// Updates per-instance <c>GearItem.WeightKG</c> before weight queries without binding <c>__result</c>,
        /// ensuring full binary compatibility with both <c>float</c> and <c>ItemWeight</c> return types.
        /// </summary>
        [HarmonyPatch]
        internal static class GearItem_DynamicNotebookWeight_Patch
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                foreach (MethodInfo m in typeof(GearItem).GetMethods(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (m.Name is "GetItemWeightKG" or "GetSingleItemWeightKG")
                    {
                        yield return m;
                    }
                }
            }

            public static void Prefix(GearItem __instance)
            {
                if (__instance == null || ModMain.SaveMgr == null)
                {
                    return;
                }

                if (GearNames.IsNotebook(__instance.name))
                {
                    string guid = NotebookInventoryBridge.GetExistingItemGuid(__instance);
                    float kg = ModMain.SaveMgr.GetNotebookWeightKgFast(guid, __instance.m_InstanceID);
                    GearWeightSetter.TrySetWeightKg(__instance, kg);
                }
            }
        }

        [HarmonyPatch(typeof(Panel_Inventory), nameof(Panel_Inventory.OnEquip))]
        internal static class Panel_Inventory_OnEquip_Patch
        {
            private static readonly MethodInfo? GetSelectedGearItemLegacy =
                typeof(Panel_Inventory).GetMethod("GetCurrentlySelectedGearItem", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, null, Type.EmptyTypes, null);

            private static readonly MethodInfo? GetSelectedDataItemModern =
                typeof(Panel_Inventory).GetMethod("GetCurrentlySelectedItem", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, null, Type.EmptyTypes, null);

            private static readonly PropertyInfo? DataItemGearProp =
                GetSelectedDataItemModern?.ReturnType.GetProperty("m_GearItem", BindingFlags.Public | BindingFlags.Instance);

            private static GearItem? ResolveSelectedInventoryItem(Panel_Inventory panel)
            {
                if (GetSelectedGearItemLegacy != null)
                {
                    return GetSelectedGearItemLegacy.Invoke(panel, null) as GearItem;
                }

                if (GetSelectedDataItemModern != null && DataItemGearProp != null)
                {
                    object? dataItem = GetSelectedDataItemModern.Invoke(panel, null);
                    if (dataItem != null)
                    {
                        return DataItemGearProp.GetValue(dataItem) as GearItem;
                    }
                }

                return null;
            }

            [HarmonyPriority(Priority.High)]
            public static bool Prefix(Panel_Inventory __instance)
            {
                if (__instance == null)
                {
                    return true;
                }

                try
                {
                    GearItem? selected = ResolveSelectedInventoryItem(__instance);
                    if (TryHandleStationeryUse(selected))
                    {
                        return false;
                    }
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[{BuildInfo.Name}] Panel_Inventory.OnEquip hook error: {ex.Message}");
                }

                return true;
            }
        }

        [HarmonyPatch]
        internal static class PlayerManager_UseInventoryItem_Patch
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                foreach (MethodInfo m in typeof(PlayerManager).GetMethods(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (m.Name == nameof(PlayerManager.UseInventoryItem))
                    {
                        ParameterInfo[] ps = m.GetParameters();
                        if (ps.Length >= 1 && ps[0].ParameterType == typeof(GearItem))
                        {
                            yield return m;
                        }
                    }
                }
            }

            [HarmonyPriority(Priority.High)]
            public static bool Prefix(GearItem gi, ref bool __result)
            {
                try
                {
                    if (TryHandleStationeryUse(gi))
                    {
                        __result = true;
                        return false;
                    }
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[{BuildInfo.Name}] UseInventoryItem hook error: {ex.Message}");
                }

                return true;
            }
        }

        private static string FormatInlineNotePreview(string preview, int maxChars)
        {
            string trimmed = preview.Trim();
            if (trimmed.Length <= maxChars)
            {
                return trimmed;
            }

            return trimmed[..maxChars].TrimEnd() + "...";
        }

        private static string FormatInventoryInfoBadge(GearItem gi)
        {
            if (ModMain.SaveMgr == null)
            {
                return string.Empty;
            }

            bool ru = IsRussianLanguage();
            string guid = NotebookInventoryBridge.GetExistingItemGuid(gi);

            if (GearNames.IsNotebook(gi.name))
            {
                int pages = ModMain.SaveMgr.GetNotebookPageCountFast(guid, gi.m_InstanceID);
                string baseText = ru
                    ? $"Страниц: {pages} / {NotebookDocument.MaxPageCount}"
                    : $"Pages: {pages} / {NotebookDocument.MaxPageCount}";

                string customTitle = ModMain.SaveMgr.GetNotebookTitleFast(guid, gi.m_InstanceID);
                if (!string.IsNullOrWhiteSpace(customTitle))
                {
                    string shortTitle = FormatInlineNotePreview(customTitle, maxChars: 34);
                    return ru
                        ? $"{baseText}    Название: «{shortTitle}»"
                        : $"{baseText}    Title: \"{shortTitle}\"";
                }

                string rawPreview = ModMain.SaveMgr.GetItemPreviewFast(guid, gi.m_InstanceID, isNotebook: true);
                string preview = NotebookDocument.ResolveLocalizedPreviewText(rawPreview, ru);
                if (string.IsNullOrWhiteSpace(preview))
                {
                    return baseText;
                }

                string shortPreview = FormatInlineNotePreview(preview, maxChars: 24);
                return ru
                    ? $"{baseText}    Заметка: «{shortPreview}»"
                    : $"{baseText}    Note: \"{shortPreview}\"";
            }

            if (GearNames.IsTornPage(gi.name))
            {
                string rawPreview = ModMain.SaveMgr.GetItemPreviewFast(guid, gi.m_InstanceID, isNotebook: false);
                string preview = NotebookDocument.ResolveLocalizedPreviewText(rawPreview, ru);
                if (string.IsNullOrWhiteSpace(preview))
                {
                    return string.Empty;
                }

                string shortPreview = FormatInlineNotePreview(preview, maxChars: 36);
                return ru
                    ? $"Запись: «{shortPreview}»"
                    : $"Written: \"{shortPreview}\"";
            }

            return string.Empty;
        }

        [HarmonyPatch]
        internal static class ItemDescriptionPage_GetItemInfoString_Patch
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                MethodInfo? m = typeof(ItemDescriptionPage).GetMethod(
                    "GetItemInfoString",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
                    binder: null,
                    types: new[] { typeof(GearItem) },
                    modifiers: null);
                if (m != null)
                {
                    yield return m;
                }
            }

            public static void Postfix(GearItem gi, ref string __result)
            {
                if (gi == null || ModMain.SaveMgr == null)
                {
                    return;
                }

                if (!GearNames.IsNotebook(gi.name) && !GearNames.IsTornPage(gi.name))
                {
                    return;
                }

                try
                {
                    string badge = FormatInventoryInfoBadge(gi);
                    if (!string.IsNullOrEmpty(badge))
                    {
                        __result = badge;
                    }
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[{BuildInfo.Name}] GetItemInfoString hook error: {ex.Message}");
                }
            }
        }

        [HarmonyPatch]
        internal static class ItemDescriptionPage_UpdateGearItemDescription_Patch
        {
            private static readonly Dictionary<IntPtr, string> s_LastInjectedNotesByLabel = new();

            private static IEnumerable<MethodBase> TargetMethods()
            {
                foreach (MethodInfo m in typeof(ItemDescriptionPage).GetMethods(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (m.Name == nameof(ItemDescriptionPage.UpdateGearItemDescription))
                    {
                        yield return m;
                    }
                }
            }

            public static void Postfix(ItemDescriptionPage __instance, GearItem gi)
            {
                if (__instance == null)
                {
                    return;
                }

                try
                {
                    UILabel? notesLabel = __instance.m_ItemNotesLabel;
                    if (notesLabel == null)
                    {
                        return;
                    }

                    IntPtr labelKey = notesLabel.Pointer;
                    bool isStationeryNoteItem = gi != null &&
                                                ModMain.SaveMgr != null &&
                                                (GearNames.IsNotebook(gi.name) || GearNames.IsTornPage(gi.name));

                    if (!isStationeryNoteItem)
                    {
                        // Clear stale stationery badge on this specific ItemDescriptionPage without disturbing
                        // sibling panels (e.g. dual container + inventory pages) or genuine vanilla item notes.
                        if (s_LastInjectedNotesByLabel.TryGetValue(labelKey, out string? lastInjected) &&
                            !string.IsNullOrEmpty(lastInjected))
                        {
                            if (string.Equals(notesLabel.text, lastInjected, StringComparison.Ordinal))
                            {
                                notesLabel.text = string.Empty;
                                notesLabel.gameObject.SetActive(false);
                            }
                            s_LastInjectedNotesByLabel.Remove(labelKey);
                        }
                        return;
                    }

                    string badge = FormatInventoryInfoBadge(gi!);
                    if (!string.IsNullOrEmpty(badge))
                    {
                        if (s_LastInjectedNotesByLabel.Count > 32 && !s_LastInjectedNotesByLabel.ContainsKey(labelKey))
                        {
                            s_LastInjectedNotesByLabel.Clear();
                        }

                        notesLabel.text = badge;
                        notesLabel.gameObject.SetActive(true);
                        s_LastInjectedNotesByLabel[labelKey] = badge;
                    }
                    else
                    {
                        // Blank torn page: explicitly clear and hide m_ItemNotesLabel so previous badge never bleeds
                        notesLabel.text = string.Empty;
                        notesLabel.gameObject.SetActive(false);
                        s_LastInjectedNotesByLabel.Remove(labelKey);
                    }
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[{BuildInfo.Name}] UpdateGearItemDescription notes hook error: {ex.Message}");
                }
            }
        }

        [HarmonyPatch(typeof(PlayerManager), nameof(PlayerManager.InitInspectGearMode))]
        internal static class PlayerManager_InitInspectGearMode_Patch
        {
            public static void Postfix(PlayerManager __instance, Panel_HUD hud)
            {
                if (__instance == null || hud == null || ModMain.SaveMgr == null)
                {
                    return;
                }

                try
                {
                    GearItem? gi = __instance.GearItemBeingInspected();
                    if (gi == null || (!GearNames.IsTornPage(gi.name) && !GearNames.IsNotebook(gi.name)))
                    {
                        return;
                    }

                    string badge = FormatInventoryInfoBadge(gi);
                    UILabel? descLabel = hud.m_InspectMode_Description;
                    if (descLabel == null || string.IsNullOrEmpty(badge))
                    {
                        return;
                    }

                    string current = descLabel.text ?? string.Empty;
                    if (!current.Contains(badge, StringComparison.Ordinal))
                    {
                        descLabel.text = string.IsNullOrWhiteSpace(current)
                            ? badge
                            : $"{current}\n\n{badge}";
                    }
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[{BuildInfo.Name}] InitInspectGearMode hook error: {ex.Message}");
                }
            }
        }

        [ThreadStatic]
        private static int s_BulkInventoryTeardownDepth;

        private static bool IsNonGameplayInventoryTeardownActive()
        {
            if (s_BulkInventoryTeardownDepth > 0 || ModMain.IsSceneTransitioning)
            {
                return true;
            }

            try
            {
                if (SaveGameSystem.IsRestoreInProgress() ||
                    SaveGameSystem.IsSceneRestoreInProgress() ||
                    GameManager.IsMainMenuActive())
                {
                    return true;
                }
            }
            catch
            {
                // Ignore if SaveGameSystem/GameManager static state is not ready
            }

            return false;
        }

        private static void HandleDestroyedStationeryGear(GearItem? gi)
        {
            if (gi == null || ModMain.SaveMgr == null || IsNonGameplayInventoryTeardownActive())
            {
                return;
            }

            bool isTorn = GearNames.IsTornPage(gi.name);
            bool isNotebook = !isTorn && GearNames.IsNotebook(gi.name);
            if (!isTorn && !isNotebook)
            {
                return;
            }

            string guid = NotebookInventoryBridge.GetExistingItemGuid(gi);
            ModMain.Overlay?.CloseIfShowingItem(guid, gi.m_InstanceID);

            if (isTorn)
            {
                ModMain.SaveMgr.MarkTornPageDestroyed(guid, gi.m_InstanceID);
            }
            else
            {
                ModMain.SaveMgr.MarkNotebookDestroyed(guid, gi.m_InstanceID);
            }
        }

        [HarmonyPatch]
        internal static class Inventory_BulkTeardownGuard_Patch
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                MethodInfo? destroyAll = typeof(Inventory).GetMethod(
                    nameof(Inventory.DestroyAllGear),
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
                    binder: null,
                    types: Type.EmptyTypes,
                    modifiers: null);
                if (destroyAll != null)
                {
                    yield return destroyAll;
                }

                MethodInfo? deserialize = typeof(Inventory).GetMethod(
                    nameof(Inventory.Deserialize),
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
                    binder: null,
                    types: new[] { typeof(string) },
                    modifiers: null);
                if (deserialize != null)
                {
                    yield return deserialize;
                }
            }

            public static void Prefix() => s_BulkInventoryTeardownDepth++;

            public static Exception? Finalizer(Exception? __exception)
            {
                if (s_BulkInventoryTeardownDepth > 0)
                {
                    s_BulkInventoryTeardownDepth--;
                }
                return __exception;
            }
        }

        [HarmonyPatch(typeof(Inventory), nameof(Inventory.DestroyGear), new[] { typeof(GearItem) })]
        internal static class Inventory_DestroyGearItem_Patch
        {
            public static void Prefix(GearItem gi) => HandleDestroyedStationeryGear(gi);
        }

        [HarmonyPatch(typeof(Inventory), nameof(Inventory.DestroyGear), new[] { typeof(GameObject) })]
        internal static class Inventory_DestroyGearObject_Patch
        {
            public static void Prefix(GameObject go)
            {
                if (go == null || ModMain.SaveMgr == null)
                {
                    return;
                }

                try
                {
                    HandleDestroyedStationeryGear(go.GetComponent<GearItem>());
                }
                catch
                {
                    // Ignore already-destroyed GameObject state
                }
            }
        }
    }
}
