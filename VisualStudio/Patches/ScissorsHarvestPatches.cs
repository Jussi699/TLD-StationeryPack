using StationeryPack.Core;
using StationeryPack.UI;
using GearNames = StationeryPack.Core.GearNames;

namespace StationeryPack.Patches
{
    /// <summary>
    /// Speeds up inventory harvesting of clothing, cloth (including cloth-to-bandages with optional
    /// +1 bonus bandage), books, and thin leather gear in both <c>Panel_Inventory_Examine</c> and
    /// legacy <c>Panel_Harvest</c> when usable scissors are carried, applying material-specific blade wear.
    /// </summary>
    internal static class ScissorsHarvestPatches
    {
        private static readonly Color ScissorsBonusLabelColor = new(0.74f, 0.92f, 0.72f, 1f);

        private static int s_ActiveScissorsInstanceId;
        private static ScissorsMaterialKind s_ActiveMaterial;
        private static int s_ActiveUnits;
        private static int s_ActiveBandageYieldIndex = -1;
        private static int s_ActiveExtraBandages;

        private static int s_ExamineScissorsInstanceId;
        private static ScissorsMaterialKind s_ExamineMaterial;
        private static int s_ExamineBandageYieldIndex = -1;
        private static int s_ExamineExtraBandages;

        private static bool s_InExamineHarvestSuccessful;
        private static Harvest? s_ActiveYieldOverrideHarvest;
        private static int s_ActiveYieldOverrideIndex = -1;
        private static int s_ActiveYieldOverrideOriginalUnits;

        private static bool s_ExamineLabelColorCaptured;
        private static Color s_DefaultExamineToolLabelColor = Color.white;
        private static bool s_ExamineHarvestLabelModified;

        private static GearItem? ResolveLegacyHarvestItem(Panel_Harvest panel)
        {
            GearItem? gi = panel.m_HarvestItem;
            return gi != null ? gi : panel.GetSelectedHarvestItem();
        }

        private static bool IsYieldCurrentlyOverridden(Harvest harvest, int yieldIndex)
        {
            return s_InExamineHarvestSuccessful &&
                   s_ActiveYieldOverrideHarvest != null &&
                   s_ActiveYieldOverrideHarvest.Pointer == harvest.Pointer &&
                   s_ActiveYieldOverrideIndex == yieldIndex;
        }

        private static bool TryResolveScissorsHarvestTarget(
            GearItem? target,
            out Harvest? harvest,
            out GearItem? scissors,
            out ScissorsMaterialKind material,
            out int bandageYieldIndex,
            out int extraBandages)
        {
            harvest = null;
            scissors = null;
            material = ScissorsMaterialKind.Unsupported;
            bandageYieldIndex = -1;
            extraBandages = 0;

            harvest = target?.m_Harvest?.TryCast<Harvest>();
            if (target == null || harvest == null)
            {
                return false;
            }

            List<string> yieldNames = ScissorsToolHelper.CollectHarvestYieldNames(harvest);
            material = ScissorsLogic.ClassifyInventoryHarvestTarget(target.name, yieldNames);
            if (material == ScissorsMaterialKind.Unsupported)
            {
                return false;
            }

            scissors = ScissorsToolHelper.FindBestUsableScissors();
            if (scissors == null)
            {
                return false;
            }

            int count = harvest.YieldCount;
            for (int i = 0; i < count; i++)
            {
                GearItem? prefab = harvest.GetPrefab(i);
                if (prefab != null && GearNames.EqualsGear(prefab.name, GearNames.VanillaHeavyBandage))
                {
                    bandageYieldIndex = i;
                    int baseBandageCount = IsYieldCurrentlyOverridden(harvest, i)
                        ? s_ActiveYieldOverrideOriginalUnits
                        : harvest.GetAmount(i);

                    ScissorsLogic.TryEvaluateClothBandageHarvestBonus(
                        target.name,
                        yieldNames,
                        baseBandageCount,
                        Settings.Settings.Instance.bandageBonusMode,
                        out extraBandages);
                    break;
                }
            }

            return true;
        }

        private static void ClearLegacyHarvest()
        {
            s_ActiveScissorsInstanceId = 0;
            s_ActiveMaterial = ScissorsMaterialKind.Unsupported;
            s_ActiveUnits = 0;
            s_ActiveBandageYieldIndex = -1;
            s_ActiveExtraBandages = 0;
        }

        private static void ClearExamineHarvest()
        {
            s_ExamineScissorsInstanceId = 0;
            s_ExamineMaterial = ScissorsMaterialKind.Unsupported;
            s_ExamineBandageYieldIndex = -1;
            s_ExamineExtraBandages = 0;
        }

        private static void ShowBonusBandageHudNotice(int extraBandages, int totalBandages)
        {
            if (extraBandages <= 0)
            {
                return;
            }

            InventoryNotebookPatches.ShowLocalizedHudMessage(
                $"Ножницы: +{extraBandages} доп. бинт из той же ткани (всего {totalBandages}).",
                $"Scissors: +{extraBandages} bonus bandage from the same cloth ({totalBandages} total).");
        }

        private static void GrantBonusBandagesFallback(int extraBandages)
        {
            if (extraBandages <= 0)
            {
                return;
            }

            PlayerManager? pm = GameManager.GetPlayerManagerComponent();
            if (pm == null)
            {
                return;
            }

            NotebookInventoryBridge.InstantiateGearInInventorySafe(pm, GearNames.VanillaHeavyBandage, extraBandages);
            ShowBonusBandageHudNotice(extraBandages, 2 + extraBandages);
        }

        private static string FormatScissorsBonusText(int extraBandages)
        {
            int bonusPct = (int)MathF.Round(Math.Clamp(Settings.Settings.Instance.scissorsSpeedBonusPercent, 0f, 80f));
            bool ru = InventoryNotebookPatches.IsRussianLanguage();
            if (extraBandages > 0)
            {
                return ru
                    ? $"Ножницы: -{bonusPct}% времени, +{extraBandages} бинт"
                    : $"Scissors: -{bonusPct}% time, +{extraBandages} bandage";
            }

            return ru
                ? $"Ножницы: -{bonusPct}% времени"
                : $"Scissors: -{bonusPct}% time";
        }

        private static void ResetExamineToolLabelIfModified(Panel_Inventory_Examine panel)
        {
            if (!s_ExamineHarvestLabelModified)
            {
                return;
            }

            UILabel? toolLabel = panel.m_HarvestRequiresToolLabel;
            if (toolLabel != null)
            {
                if (s_ExamineLabelColorCaptured)
                {
                    toolLabel.color = s_DefaultExamineToolLabelColor;
                }

                toolLabel.text = string.Empty;
                toolLabel.gameObject.SetActive(false);
            }

            s_ExamineHarvestLabelModified = false;
        }

        private static void ApplyExamineBonusIndicator(Panel_Inventory_Examine panel, int extraBandages)
        {
            string bonusText = FormatScissorsBonusText(extraBandages);
            UILabel? toolLabel = panel.m_HarvestRequiresToolLabel;

            if (toolLabel != null && (!toolLabel.gameObject.activeSelf || string.IsNullOrWhiteSpace(toolLabel.text)))
            {
                if (!s_ExamineLabelColorCaptured)
                {
                    s_DefaultExamineToolLabelColor = toolLabel.color;
                    s_ExamineLabelColorCaptured = true;
                }

                toolLabel.gameObject.SetActive(true);
                if (toolLabel.gameObject.activeInHierarchy)
                {
                    toolLabel.color = ScissorsBonusLabelColor;
                    toolLabel.text = bonusText;
                    s_ExamineHarvestLabelModified = true;
                    return;
                }

                toolLabel.gameObject.SetActive(false);
            }

            // Fallback if the tool label is inside an inactive container or occupied by a tool requirement
            UILabel? timeLabel = panel.m_HarvestTime_Label;
            if (timeLabel != null && !string.IsNullOrWhiteSpace(timeLabel.text))
            {
                string suffix = InventoryNotebookPatches.IsRussianLanguage() ? " (Ножницы)" : " (Scissors)";
                if (!timeLabel.text.Contains(suffix, StringComparison.OrdinalIgnoreCase))
                {
                    timeLabel.text += suffix;
                }
            }
        }

        internal struct HarvestRefreshState
        {
            public Harvest? Harvest;
            public int OriginalMinutes;
            public int YieldIndex;
            public int OriginalYieldUnits;
            public int ExtraBandages;
            public bool AppliedBonus;
        }

        internal struct HarvestSuccessState
        {
            public int ScissorsId;
            public ScissorsMaterialKind Material;
            public int Units;
            public int ExtraBandages;
            public Harvest? Harvest;
            public int YieldIndex;
            public int OriginalYieldUnits;
            public bool BumpedNativeYield;
        }

        /// <summary>
        /// Temporarily adjusts duration and bandage yield in <c>Panel_Inventory_Examine.RefreshHarvest</c>
        /// so the examine UI displays the accelerated harvest time, 3 bandages per cloth, and scissors notice.
        /// </summary>
        [HarmonyPatch(typeof(Panel_Inventory_Examine), nameof(Panel_Inventory_Examine.RefreshHarvest))]
        internal static class Panel_Inventory_Examine_RefreshHarvest_Patch
        {
            public static void Prefix(Panel_Inventory_Examine __instance, out HarvestRefreshState __state)
            {
                __state = new HarvestRefreshState { YieldIndex = -1 };
                if (__instance == null)
                {
                    return;
                }

                try
                {
                    ResetExamineToolLabelIfModified(__instance);

                    if (!TryResolveScissorsHarvestTarget(
                            __instance.m_GearItem,
                            out Harvest? harvest,
                            out _,
                            out _,
                            out int bandageIdx,
                            out int extraBandages) || harvest == null)
                    {
                        return;
                    }

                    int originalMinutes = harvest.m_DurationMinutes;
                    harvest.m_DurationMinutes = ScissorsLogic.ComputeAcceleratedMinutes(
                        originalMinutes,
                        Settings.Settings.Instance.scissorsSpeedBonusPercent);

                    int modifiedYieldIdx = -1;
                    int originalYieldUnits = 0;
                    if (extraBandages > 0 &&
                        bandageIdx >= 0 &&
                        !IsYieldCurrentlyOverridden(harvest, bandageIdx) &&
                        harvest.m_YieldGearUnits != null &&
                        bandageIdx < harvest.m_YieldGearUnits.Length)
                    {
                        originalYieldUnits = harvest.m_YieldGearUnits[bandageIdx];
                        harvest.m_YieldGearUnits[bandageIdx] = originalYieldUnits + extraBandages;
                        modifiedYieldIdx = bandageIdx;
                    }

                    __state = new HarvestRefreshState
                    {
                        Harvest = harvest,
                        OriginalMinutes = originalMinutes,
                        YieldIndex = modifiedYieldIdx,
                        OriginalYieldUnits = originalYieldUnits,
                        ExtraBandages = extraBandages,
                        AppliedBonus = true
                    };
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[{BuildInfo.Name}] Panel_Inventory_Examine.RefreshHarvest hook error: {ex.Message}");
                }
            }

            public static void Postfix(Panel_Inventory_Examine __instance, HarvestRefreshState __state)
            {
                try
                {
                    if (__state.Harvest != null)
                    {
                        __state.Harvest.m_DurationMinutes = __state.OriginalMinutes;
                        if (__state.YieldIndex >= 0 &&
                            __state.Harvest.m_YieldGearUnits != null &&
                            __state.YieldIndex < __state.Harvest.m_YieldGearUnits.Length)
                        {
                            __state.Harvest.m_YieldGearUnits[__state.YieldIndex] = __state.OriginalYieldUnits;
                        }
                    }

                    if (__state.AppliedBonus && __instance != null)
                    {
                        ApplyExamineBonusIndicator(__instance, __state.ExtraBandages);
                    }
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[{BuildInfo.Name}] Panel_Inventory_Examine.RefreshHarvest restore error: {ex.Message}");
                }
            }
        }

        [HarmonyPatch(typeof(Panel_Inventory_Examine), nameof(Panel_Inventory_Examine.StartHarvest))]
        internal static class Panel_Inventory_Examine_StartHarvest_Patch
        {
            public static void Prefix(Panel_Inventory_Examine __instance, out (Harvest? Harvest, int OriginalMinutes) __state)
            {
                __state = (null, 0);
                ClearExamineHarvest();
                if (__instance == null)
                {
                    return;
                }

                try
                {
                    if (!TryResolveScissorsHarvestTarget(
                            __instance.m_GearItem,
                            out Harvest? harvest,
                            out GearItem? scissors,
                            out ScissorsMaterialKind material,
                            out int bandageIdx,
                            out int extraBandages) || harvest == null || scissors == null)
                    {
                        return;
                    }

                    int originalMinutes = harvest.m_DurationMinutes;
                    harvest.m_DurationMinutes = ScissorsLogic.ComputeAcceleratedMinutes(
                        originalMinutes,
                        Settings.Settings.Instance.scissorsSpeedBonusPercent);
                    __state = (harvest, originalMinutes);

                    s_ExamineScissorsInstanceId = scissors.m_InstanceID;
                    s_ExamineMaterial = material;
                    s_ExamineBandageYieldIndex = bandageIdx;
                    s_ExamineExtraBandages = extraBandages;
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[{BuildInfo.Name}] Panel_Inventory_Examine.StartHarvest hook error: {ex.Message}");
                }
            }

            public static void Postfix((Harvest? Harvest, int OriginalMinutes) __state)
            {
                if (__state.Harvest != null)
                {
                    __state.Harvest.m_DurationMinutes = __state.OriginalMinutes;
                }
            }
        }

        /// <summary>
        /// Temporarily bumps <c>Harvest.m_YieldGearUnits</c> during <c>HarvestSuccessful</c> so vanilla
        /// spawns all 3 bandages natively and displays <c>(3)</c> in the top-right harvest notification banner.
        /// </summary>
        [HarmonyPatch(typeof(Panel_Inventory_Examine), nameof(Panel_Inventory_Examine.HarvestSuccessful))]
        internal static class Panel_Inventory_Examine_HarvestSuccessful_Patch
        {
            public static void Prefix(Panel_Inventory_Examine __instance, out HarvestSuccessState __state)
            {
                __state = new HarvestSuccessState
                {
                    ScissorsId = s_ExamineScissorsInstanceId,
                    Material = s_ExamineMaterial,
                    Units = 1,
                    ExtraBandages = s_ExamineExtraBandages,
                    YieldIndex = s_ExamineBandageYieldIndex
                };
                ClearExamineHarvest();

                if (__state.ExtraBandages <= 0 || __state.YieldIndex < 0 || __instance == null)
                {
                    return;
                }

                try
                {
                    Harvest? harvest = __instance.m_GearItem?.m_Harvest?.TryCast<Harvest>();
                    if (harvest != null &&
                        harvest.m_YieldGearUnits != null &&
                        __state.YieldIndex < harvest.m_YieldGearUnits.Length)
                    {
                        int originalUnits = harvest.m_YieldGearUnits[__state.YieldIndex];
                        harvest.m_YieldGearUnits[__state.YieldIndex] = originalUnits + __state.ExtraBandages;

                        __state.Harvest = harvest;
                        __state.OriginalYieldUnits = originalUnits;
                        __state.BumpedNativeYield = true;

                        s_InExamineHarvestSuccessful = true;
                        s_ActiveYieldOverrideHarvest = harvest;
                        s_ActiveYieldOverrideIndex = __state.YieldIndex;
                        s_ActiveYieldOverrideOriginalUnits = originalUnits;
                    }
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[{BuildInfo.Name}] Panel_Inventory_Examine.HarvestSuccessful prefix error: {ex.Message}");
                }
            }

            public static void Postfix(HarvestSuccessState __state)
            {
                try
                {
                    if (__state.BumpedNativeYield && __state.Harvest != null)
                    {
                        try
                        {
                            if (__state.Harvest.m_YieldGearUnits != null &&
                                __state.YieldIndex >= 0 &&
                                __state.YieldIndex < __state.Harvest.m_YieldGearUnits.Length)
                            {
                                __state.Harvest.m_YieldGearUnits[__state.YieldIndex] = __state.OriginalYieldUnits;
                            }
                        }
                        catch
                        {
                            // Ignore if the harvested GearItem was already torn down after spawning yields
                        }
                    }
                }
                finally
                {
                    s_InExamineHarvestSuccessful = false;
                    s_ActiveYieldOverrideHarvest = null;
                    s_ActiveYieldOverrideIndex = -1;
                    s_ActiveYieldOverrideOriginalUnits = 0;
                }

                if (__state.ScissorsId == 0)
                {
                    return;
                }

                try
                {
                    ScissorsWearProfile wearProfile = ScissorsWearProfile.FromSettings(Settings.Settings.Instance);
                    ScissorsToolHelper.ApplyPercentWear(
                        ScissorsToolHelper.FindInventoryItemByInstanceId(__state.ScissorsId),
                        ScissorsLogic.GetWearForMaterial(__state.Material, units: 1, wearProfile));

                    if (__state.ExtraBandages > 0)
                    {
                        if (__state.BumpedNativeYield)
                        {
                            ShowBonusBandageHudNotice(
                                __state.ExtraBandages,
                                __state.OriginalYieldUnits + __state.ExtraBandages);
                        }
                        else
                        {
                            GrantBonusBandagesFallback(__state.ExtraBandages);
                        }
                    }
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[{BuildInfo.Name}] Panel_Inventory_Examine.HarvestSuccessful hook error: {ex.Message}");
                }
            }
        }

        [HarmonyPatch(typeof(Panel_Inventory_Examine), nameof(Panel_Inventory_Examine.OnProgressBarCancel))]
        internal static class Panel_Inventory_Examine_OnProgressBarCancel_Patch
        {
            public static void Postfix() => ClearExamineHarvest();
        }

        /// <summary>
        /// Temporarily shortens <c>Harvest.m_DurationMinutes</c> and adjusts bandage yield while legacy
        /// <c>Panel_Harvest</c> refreshes, then restores the prefab values.
        /// </summary>
        [HarmonyPatch(typeof(Panel_Harvest), nameof(Panel_Harvest.Refresh))]
        internal static class Panel_Harvest_Refresh_Patch
        {
            public static void Prefix(Panel_Harvest __instance, out HarvestRefreshState __state)
            {
                __state = new HarvestRefreshState { YieldIndex = -1 };
                if (__instance == null)
                {
                    return;
                }

                try
                {
                    if (!TryResolveScissorsHarvestTarget(
                            ResolveLegacyHarvestItem(__instance),
                            out Harvest? harvest,
                            out _,
                            out _,
                            out int bandageIdx,
                            out int extraBandages) || harvest == null)
                    {
                        return;
                    }

                    int original = harvest.m_DurationMinutes;
                    harvest.m_DurationMinutes = ScissorsLogic.ComputeAcceleratedMinutes(
                        original,
                        Settings.Settings.Instance.scissorsSpeedBonusPercent);

                    int modifiedYieldIdx = -1;
                    int originalYieldUnits = 0;
                    if (extraBandages > 0 &&
                        bandageIdx >= 0 &&
                        harvest.m_YieldGearUnits != null &&
                        bandageIdx < harvest.m_YieldGearUnits.Length)
                    {
                        originalYieldUnits = harvest.m_YieldGearUnits[bandageIdx];
                        harvest.m_YieldGearUnits[bandageIdx] = originalYieldUnits + extraBandages;
                        modifiedYieldIdx = bandageIdx;
                    }

                    __state = new HarvestRefreshState
                    {
                        Harvest = harvest,
                        OriginalMinutes = original,
                        YieldIndex = modifiedYieldIdx,
                        OriginalYieldUnits = originalYieldUnits,
                        ExtraBandages = extraBandages,
                        AppliedBonus = true
                    };
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[{BuildInfo.Name}] Panel_Harvest.Refresh hook error: {ex.Message}");
                }
            }

            public static void Postfix(HarvestRefreshState __state)
            {
                if (__state.Harvest != null)
                {
                    __state.Harvest.m_DurationMinutes = __state.OriginalMinutes;
                    if (__state.YieldIndex >= 0 &&
                        __state.Harvest.m_YieldGearUnits != null &&
                        __state.YieldIndex < __state.Harvest.m_YieldGearUnits.Length)
                    {
                        __state.Harvest.m_YieldGearUnits[__state.YieldIndex] = __state.OriginalYieldUnits;
                    }
                }
            }
        }

        [HarmonyPatch(typeof(Panel_Harvest), nameof(Panel_Harvest.StartHarvest))]
        internal static class Panel_Harvest_StartHarvest_Patch
        {
            public static void Prefix(Panel_Harvest __instance, int numUnits, ref int durationMinutes)
            {
                ClearLegacyHarvest();
                if (__instance == null)
                {
                    return;
                }

                try
                {
                    if (!TryResolveScissorsHarvestTarget(
                            ResolveLegacyHarvestItem(__instance),
                            out _,
                            out GearItem? scissors,
                            out ScissorsMaterialKind material,
                            out int bandageIdx,
                            out int extraBandages) || scissors == null)
                    {
                        return;
                    }

                    durationMinutes = ScissorsLogic.ComputeAcceleratedMinutes(
                        durationMinutes,
                        Settings.Settings.Instance.scissorsSpeedBonusPercent);

                    s_ActiveScissorsInstanceId = scissors.m_InstanceID;
                    s_ActiveMaterial = material;
                    s_ActiveUnits = Math.Max(1, numUnits);
                    s_ActiveBandageYieldIndex = bandageIdx;
                    s_ActiveExtraBandages = extraBandages;
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[{BuildInfo.Name}] Panel_Harvest.StartHarvest hook error: {ex.Message}");
                }
            }
        }

        [HarmonyPatch(typeof(Panel_Harvest), nameof(Panel_Harvest.HarvestSuccessful))]
        internal static class Panel_Harvest_HarvestSuccessful_Patch
        {
            public static void Prefix(Panel_Harvest __instance, out HarvestSuccessState __state)
            {
                int units = Math.Max(1, s_ActiveUnits);
                __state = new HarvestSuccessState
                {
                    ScissorsId = s_ActiveScissorsInstanceId,
                    Material = s_ActiveMaterial,
                    Units = units,
                    ExtraBandages = s_ActiveExtraBandages,
                    YieldIndex = s_ActiveBandageYieldIndex
                };
                ClearLegacyHarvest();

                if (__state.ExtraBandages <= 0 || __state.YieldIndex < 0 || __instance == null)
                {
                    __state.ExtraBandages *= units;
                    return;
                }

                try
                {
                    Harvest? harvest = ResolveLegacyHarvestItem(__instance)?.m_Harvest?.TryCast<Harvest>();
                    if (harvest != null &&
                        harvest.m_YieldGearUnits != null &&
                        __state.YieldIndex < harvest.m_YieldGearUnits.Length)
                    {
                        int originalUnits = harvest.m_YieldGearUnits[__state.YieldIndex];
                        harvest.m_YieldGearUnits[__state.YieldIndex] = originalUnits + __state.ExtraBandages;
                        __state.Harvest = harvest;
                        __state.OriginalYieldUnits = originalUnits;
                        __state.BumpedNativeYield = true;
                    }
                    else
                    {
                        __state.ExtraBandages *= units;
                    }
                }
                catch
                {
                    __state.ExtraBandages *= units;
                }
            }

            public static void Postfix(HarvestSuccessState __state)
            {
                if (__state.BumpedNativeYield && __state.Harvest != null)
                {
                    try
                    {
                        if (__state.Harvest.m_YieldGearUnits != null &&
                            __state.YieldIndex >= 0 &&
                            __state.YieldIndex < __state.Harvest.m_YieldGearUnits.Length)
                        {
                            __state.Harvest.m_YieldGearUnits[__state.YieldIndex] = __state.OriginalYieldUnits;
                        }
                    }
                    catch
                    {
                        // Ignore destroyed harvest component
                    }
                }

                if (__state.ScissorsId == 0)
                {
                    return;
                }

                try
                {
                    ScissorsWearProfile wearProfile = ScissorsWearProfile.FromSettings(Settings.Settings.Instance);
                    ScissorsToolHelper.ApplyPercentWear(
                        ScissorsToolHelper.FindInventoryItemByInstanceId(__state.ScissorsId),
                        ScissorsLogic.GetWearForMaterial(__state.Material, Math.Max(1, __state.Units), wearProfile));

                    if (__state.ExtraBandages > 0)
                    {
                        if (__state.BumpedNativeYield)
                        {
                            ShowBonusBandageHudNotice(
                                __state.ExtraBandages,
                                __state.OriginalYieldUnits + __state.ExtraBandages);
                        }
                        else
                        {
                            GrantBonusBandagesFallback(__state.ExtraBandages);
                        }
                    }
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[{BuildInfo.Name}] Panel_Harvest.HarvestSuccessful hook error: {ex.Message}");
                }
            }
        }

        [HarmonyPatch(typeof(Panel_Harvest), nameof(Panel_Harvest.OnCancel))]
        internal static class Panel_Harvest_OnCancel_Patch
        {
            public static void Postfix() => ClearLegacyHarvest();
        }
    }
}
