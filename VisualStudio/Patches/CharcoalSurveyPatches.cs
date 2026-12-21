using Il2CppInterop.Runtime.InteropTypes.Arrays;
using StationeryPack.Core;
using StationeryPack.UI;
using GearNames = StationeryPack.Core.GearNames;

namespace StationeryPack.Patches
{
    /// <summary>
    /// Integrates <c>GEAR_Pencil</c> and <c>GEAR_PencilEraser</c> with TLD's map-surveying system
    /// from both Inventory ("Use") and the Navigation radial menu (<c>Space</c>), launching a native
    /// progress bar and consuming configurable durability instead of destroying the pencil in one use.
    /// </summary>
    internal static class CharcoalSurveyPatches
    {
        private const float SurveyRealSeconds = 3.0f;
        private const float SurveyGameMinutes = 15.0f;
        private const float SurveyExtendedVisibilityHours = 1.0f;

        private static bool s_PencilSurveyInProgress;

        /// <summary>
        /// Validates environment/visibility and launches a native TLD survey progress bar for a pencil.
        /// Returns <c>true</c> if <paramref name="pencil"/> is a StationeryPack pencil and was handled.
        /// </summary>
        internal static bool TryStartPencilMapSurvey(GearItem? pencil)
        {
            if (pencil == null || !GearNames.IsPencil(pencil.name))
            {
                return false;
            }

            try
            {
                if (!Settings.Settings.Instance.allowPencilMapSurvey)
                {
                    NotebookInventoryBridge.PlayGuiError();
                    InventoryNotebookPatches.ShowLocalizedHudMessage(
                        "Зарисовка карты карандашом отключена в настройках мода.",
                        "Pencil map surveying is disabled in ModSettings.");
                    return true;
                }

                if (pencil.GetNormalizedCondition() <= 0.001f)
                {
                    NotebookInventoryBridge.PlayGuiError();
                    InventoryNotebookPatches.ShowLocalizedHudMessage(
                        "Карандаш полностью сточился.",
                        "This pencil is completely worn out.");
                    return true;
                }

                Weather? weather = GameManager.GetWeatherComponent();
                if (weather != null && weather.IsIndoorEnvironment())
                {
                    NotebookInventoryBridge.PlayGuiError();
                    InventoryNotebookPatches.ShowLocalizedHudMessage(
                        "Нельзя зарисовывать карту в помещении.",
                        "Cannot survey the map indoors.");
                    return true;
                }

                if (!InterfaceManager.TryGetPanel<Panel_Map>(out Panel_Map? mapPanel) || mapPanel == null)
                {
                    NotebookInventoryBridge.PlayGuiError();
                    return true;
                }

                string activeScene = GameManager.m_ActiveScene ?? string.Empty;
                if (!string.IsNullOrEmpty(activeScene) && !mapPanel.SceneCanBeMapped(activeScene))
                {
                    NotebookInventoryBridge.PlayGuiError();
                    InventoryNotebookPatches.ShowLocalizedHudMessage(
                        "Эту локацию нельзя зарисовать на карте.",
                        "This area cannot be mapped.");
                    return true;
                }

                if (!CharcoalItem.HasSurveyVisibility(SurveyExtendedVisibilityHours))
                {
                    NotebookInventoryBridge.PlayGuiError();
                    InventoryNotebookPatches.ShowLocalizedHudMessage(
                        "Слишком темно или плохая видимость для зарисовки карты.",
                        "Too dark or poor visibility to survey the map.");
                    return true;
                }

                if (!InterfaceManager.TryGetPanel<Panel_GenericProgressBar>(out Panel_GenericProgressBar? progressBar) ||
                    progressBar == null)
                {
                    NotebookInventoryBridge.PlayGuiError();
                    return true;
                }

                // Close inventory or radial menu cleanly before starting the world progress bar
                if (InterfaceManager.TryGetPanel<Panel_Inventory>(out Panel_Inventory? invPanel) &&
                    invPanel != null && invPanel.IsEnabled())
                {
                    invPanel.Enable(false);
                }

                if (InterfaceManager.TryGetPanel<Panel_ActionsRadial>(out Panel_ActionsRadial? radialPanel) &&
                    radialPanel != null && radialPanel.IsEnabled())
                {
                    radialPanel.Enable(false);
                }

                int pencilInstanceId = pencil.m_InstanceID;
                string label = InventoryNotebookPatches.IsRussianLanguage()
                    ? "Зарисовка карты..."
                    : "Surveying...";

                OnExitDelegate onExit = (Action<bool, bool, float>)((bool success, bool playerCancel, float _) =>
                {
                    s_PencilSurveyInProgress = false;
                    if (!success || playerCancel)
                    {
                        return;
                    }

                    CompletePencilSurvey(pencilInstanceId);
                });

                s_PencilSurveyInProgress = true;
                progressBar.Launch(
                    label,
                    SurveyRealSeconds,
                    SurveyGameMinutes,
                    0f,
                    "Play_MapCharcoalWriting",
                    string.Empty,
                    supressHeavyBreathing: true,
                    skipRestoreInHands: false,
                    onExit);

                ApplyCompassIconIfActive();
                return true;
            }
            catch (Exception ex)
            {
                s_PencilSurveyInProgress = false;
                MelonLogger.Error($"[{BuildInfo.Name}] Failed to start pencil map survey: {ex.Message}");
                NotebookInventoryBridge.PlayGuiError();
                return true;
            }
        }

        private static void ApplyCompassIconIfActive()
        {
            if (!s_PencilSurveyInProgress)
            {
                return;
            }

            try
            {
                if (InterfaceManager.TryGetPanel<Panel_HUD>(out Panel_HUD? hud) && hud?.m_AccelTimePopup != null)
                {
                    ApplyCompassIcon(hud.m_AccelTimePopup);
                }
            }
            catch
            {
                // Ignore transient HUD lookup errors
            }
        }

        private static void ApplyCompassIcon(AccelTimePopup popup)
        {
            string? compassSprite = popup.m_IconNameMappingLocalArea;
            UISprite? actionSprite = popup.m_Sprite_Action;
            if (actionSprite != null &&
                !string.IsNullOrEmpty(compassSprite) &&
                actionSprite.spriteName != compassSprite)
            {
                actionSprite.spriteName = compassSprite;
            }
        }

        private static void CompletePencilSurvey(int pencilInstanceId)
        {
            try
            {
                GearItem? pencil = ScissorsToolHelper.FindInventoryItemByInstanceId(pencilInstanceId);
                if (pencil != null)
                {
                    float currentPct = pencil.GetNormalizedCondition() * 100f;
                    float lossPct = Settings.Settings.Instance.pencilSurveyConditionLoss;
                    (_, bool isDepleted) = ScissorsLogic.ApplyPencilSurveyWear(currentPct, lossPct);

                    float maxHp = pencil.GearItemData != null && pencil.GearItemData.m_MaxHP > 0f
                        ? pencil.GearItemData.m_MaxHP
                        : 100f;

                    if (isDepleted)
                    {
                        pencil.Degrade(maxHp);
                        InventoryNotebookPatches.ShowLocalizedHudMessage(
                            "Карандаш полностью сточился.",
                            "Your pencil wore down completely.");
                    }
                    else
                    {
                        pencil.Degrade((Math.Clamp(lossPct, 0.5f, 100f) / 100f) * maxHp);
                    }
                }

                if (InterfaceManager.TryGetPanel<Panel_Map>(out Panel_Map? mapPanel) && mapPanel != null)
                {
                    mapPanel.DoDetailSurvey(SurveyType.Charcoal);
                    mapPanel.Enable(true, cameFromDetailSurvey: true);
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"[{BuildInfo.Name}] Failed to complete pencil map survey: {ex.Message}");
            }
        }

        [HarmonyPatch(typeof(AccelTimePopup), nameof(AccelTimePopup.SetActive))]
        internal static class AccelTimePopup_SetActive_PencilSurveyIcon_Patch
        {
            public static void Postfix(AccelTimePopup __instance, bool active)
            {
                if (!active)
                {
                    s_PencilSurveyInProgress = false;
                    return;
                }

                if (s_PencilSurveyInProgress && __instance != null)
                {
                    ApplyCompassIcon(__instance);
                }
            }
        }

        [HarmonyPatch(typeof(AccelTimePopup), nameof(AccelTimePopup.Update))]
        internal static class AccelTimePopup_Update_PencilSurveyIcon_Patch
        {
            public static void Postfix(AccelTimePopup __instance)
            {
                if (s_PencilSurveyInProgress && __instance != null && __instance.m_Active)
                {
                    ApplyCompassIcon(__instance);
                }
            }
        }

        [HarmonyPatch(typeof(CharcoalItem), nameof(CharcoalItem.StartDetailSurvey))]
        internal static class CharcoalItem_StartDetailSurvey_Patch
        {
            public static bool Prefix(CharcoalItem __instance)
            {
                if (__instance == null)
                {
                    return true;
                }

                try
                {
                    GearItem? gi = __instance.m_GearItem;
                    if (gi == null || !GearNames.IsPencil(gi.name))
                    {
                        return true;
                    }

                    if (!Settings.Settings.Instance.allowPencilMapSurvey)
                    {
                        NotebookInventoryBridge.PlayGuiError();
                        InventoryNotebookPatches.ShowLocalizedHudMessage(
                            "Зарисовка карты карандашом отключена в настройках мода.",
                            "Pencil map surveying is disabled in ModSettings.");
                        return false;
                    }

                    if (gi.GetNormalizedCondition() <= 0.001f)
                    {
                        NotebookInventoryBridge.PlayGuiError();
                        return false;
                    }
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[{BuildInfo.Name}] StartDetailSurvey hook error: {ex.Message}");
                }

                return true;
            }
        }

        [HarmonyPatch(typeof(CharcoalItem), nameof(CharcoalItem.ConsumeCharcoal))]
        internal static class CharcoalItem_ConsumeCharcoal_Patch
        {
            public static bool Prefix(CharcoalItem __instance)
            {
                if (__instance == null)
                {
                    return true;
                }

                try
                {
                    GearItem? gi = __instance.m_GearItem;
                    if (gi == null || !GearNames.IsPencil(gi.name))
                    {
                        return true;
                    }

                    float currentPct = gi.GetNormalizedCondition() * 100f;
                    float lossPct = Settings.Settings.Instance.pencilSurveyConditionLoss;
                    (_, bool isDepleted) = ScissorsLogic.ApplyPencilSurveyWear(currentPct, lossPct);

                    if (isDepleted)
                    {
                        return true;
                    }

                    float maxHp = gi.GearItemData != null && gi.GearItemData.m_MaxHP > 0f
                        ? gi.GearItemData.m_MaxHP
                        : 100f;
                    gi.Degrade((Math.Clamp(lossPct, 0.5f, 100f) / 100f) * maxHp);

                    __instance.StopSurveyAudio();
                    __instance.RestoreTimeOfDay();
                    return false;
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[{BuildInfo.Name}] ConsumeCharcoal hook error: {ex.Message}");
                    return true;
                }
            }
        }

        [HarmonyPatch(typeof(Panel_ActionsRadial), nameof(Panel_ActionsRadial.CanUseFromRadial))]
        internal static class Panel_ActionsRadial_CanUseFromRadial_Patch
        {
            public static void Postfix(GearItem gi, ref bool __result)
            {
                if (gi == null || !GearNames.IsPencil(gi.name))
                {
                    return;
                }

                __result = Settings.Settings.Instance.allowPencilMapSurvey &&
                           gi.GetNormalizedCondition() > 0.001f;
            }
        }

        [HarmonyPatch(typeof(Panel_ActionsRadial), nameof(Panel_ActionsRadial.UseItem))]
        internal static class Panel_ActionsRadial_UseItem_Patch
        {
            [HarmonyPriority(Priority.High)]
            public static bool Prefix(GearItem gi)
            {
                if (gi != null && GearNames.IsPencil(gi.name))
                {
                    return !TryStartPencilMapSurvey(gi);
                }

                return true;
            }
        }

        [HarmonyPatch(typeof(Panel_ActionsRadial), nameof(Panel_ActionsRadial.ShowNavigationRadial))]
        internal static class Panel_ActionsRadial_ShowNavigationRadial_Patch
        {
            public static void Prefix(Panel_ActionsRadial __instance)
            {
                if (__instance == null)
                {
                    return;
                }

                try
                {
                    Il2CppStringArray? currentOrder = __instance.m_NavigationRadialOrder;
                    if (currentOrder == null)
                    {
                        return;
                    }

                    bool allowPencils = Settings.Settings.Instance.allowPencilMapSurvey;
                    bool hasPencilEraser = false;
                    bool hasPencil = false;

                    for (int i = 0; i < currentOrder.Length; i++)
                    {
                        string? entry = currentOrder[i];
                        if (GearNames.EqualsGear(entry, GearNames.PencilEraser))
                        {
                            hasPencilEraser = true;
                        }
                        else if (GearNames.EqualsGear(entry, GearNames.Pencil))
                        {
                            hasPencil = true;
                        }
                    }

                    if (allowPencils && hasPencilEraser && hasPencil)
                    {
                        return;
                    }

                    if (!allowPencils && !hasPencilEraser && !hasPencil)
                    {
                        return;
                    }

                    var updated = new List<string>(currentOrder.Length + 2);
                    bool insertedAfterCharcoal = false;

                    for (int i = 0; i < currentOrder.Length; i++)
                    {
                        string? entry = currentOrder[i];
                        if (string.IsNullOrEmpty(entry))
                        {
                            continue;
                        }

                        if (!allowPencils && GearNames.IsPencil(entry))
                        {
                            continue;
                        }

                        updated.Add(entry);

                        if (allowPencils && !insertedAfterCharcoal &&
                            GearNames.EqualsGear(entry, GearNames.VanillaCharcoal))
                        {
                            if (!hasPencilEraser)
                            {
                                updated.Add(GearNames.PencilEraser);
                            }
                            if (!hasPencil)
                            {
                                updated.Add(GearNames.Pencil);
                            }
                            insertedAfterCharcoal = true;
                        }
                    }

                    if (allowPencils && !insertedAfterCharcoal)
                    {
                        if (!hasPencilEraser)
                        {
                            updated.Add(GearNames.PencilEraser);
                        }
                        if (!hasPencil)
                        {
                            updated.Add(GearNames.Pencil);
                        }
                    }

                    __instance.m_NavigationRadialOrder = new Il2CppStringArray(updated.ToArray());
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[{BuildInfo.Name}] ShowNavigationRadial hook error: {ex.Message}");
                }
            }
        }
    }
}
