using Il2CppTLD.Gear;
using StationeryPack.Core;
using StationeryPack.UI;
using GearNames = StationeryPack.Core.GearNames;

namespace StationeryPack.Patches
{
    /// <summary>
    /// Applies the scissors speed bonus to clothing repairs (in both <c>Panel_Inventory_Examine</c>
    /// and legacy <c>Panel_Repair</c>) and simple cloth/leather/paper crafting, grants the bonus
    /// bandage per cloth, and applies material-specific blade wear.
    /// </summary>
    internal static class ScissorsCraftingRepairPatches
    {
        /// <summary>
        /// TLD Unity 6 renamed <c>BlueprintData.m_CraftedResult</c> to <c>m_CraftedResultGear</c>,
        /// so the crafted prefab is read through whichever property exists at runtime.
        /// </summary>
        private static readonly PropertyInfo? CraftedGearProperty =
            typeof(BlueprintData).GetProperty("m_CraftedResultGear", BindingFlags.Public | BindingFlags.Instance) ??
            typeof(BlueprintData).GetProperty("m_CraftedResult", BindingFlags.Public | BindingFlags.Instance);

        private static readonly MethodInfo? ExamineGetToolsListMethod =
            typeof(Panel_Inventory_Examine).GetMethod(
                "GetToolsList",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
                null,
                Type.EmptyTypes,
                null);

        private static readonly PropertyInfo? ExamineRepairToolsListProp =
            typeof(Panel_Inventory_Examine).GetProperty(
                "m_RepairToolsList",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);

        private static readonly MethodInfo? ExamineGetSelectedToolMethod =
            typeof(Panel_Inventory_Examine).GetMethod(
                "GetSelectedTool",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
                null,
                Type.EmptyTypes,
                null);

        private static MethodInfo? s_ToolsListGetSelectedToolMethod;

        private static int s_PendingRepairScissorsId;
        private static ScissorsMaterialKind s_PendingRepairMaterial;

        private static int s_PendingExamineRepairScissorsId;
        private static ScissorsMaterialKind s_PendingExamineRepairMaterial;

        [ThreadStatic]
        private static bool s_InCraftingDurationCalc;

        private static float SpeedBonusPercent => Settings.Settings.Instance.scissorsSpeedBonusPercent;

        private static void ClearExamineRepair()
        {
            s_PendingExamineRepairScissorsId = 0;
            s_PendingExamineRepairMaterial = ScissorsMaterialKind.Unsupported;
        }

        private static List<string> CollectRepairableMaterialNames(Repairable? repairable)
        {
            var materialNames = new List<string>();
            var requiredGear = repairable?.m_RequiredGear;
            if (requiredGear == null)
            {
                return materialNames;
            }

            for (int i = 0; i < requiredGear.Length; i++)
            {
                GearItem? gear = requiredGear[i];
                if (gear != null)
                {
                    materialNames.Add(gear.name);
                }
            }

            return materialNames;
        }

        /// <summary>
        /// Resolves the currently selected repair tool name on <c>Panel_Inventory_Examine</c> across
        /// both TLD 2.25 (<c>GetSelectedTool()</c>) and TLD Unity 6 (<c>GetToolsList().GetSelectedTool()</c>).
        /// </summary>
        private static string? ResolveExamineSelectedToolName(Panel_Inventory_Examine panel)
        {
            try
            {
                object? toolsList = ExamineGetToolsListMethod?.Invoke(panel, null)
                                    ?? ExamineRepairToolsListProp?.GetValue(panel);
                if (toolsList != null)
                {
                    s_ToolsListGetSelectedToolMethod ??= toolsList.GetType().GetMethod(
                        "GetSelectedTool",
                        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
                        null,
                        Type.EmptyTypes,
                        null);

                    object? toolObj = s_ToolsListGetSelectedToolMethod?.Invoke(toolsList, null);
                    if (toolObj is UnityEngine.Object unityObj && unityObj != null)
                    {
                        return unityObj.name;
                    }

                    return null;
                }

                if (ExamineGetSelectedToolMethod != null)
                {
                    object? toolObj = ExamineGetSelectedToolMethod.Invoke(panel, null);
                    if (toolObj is UnityEngine.Object unityObj && unityObj != null)
                    {
                        return unityObj.name;
                    }
                }
            }
            catch
            {
                // Ignore transient reflection failures when repair panel is uninitialized
            }

            return null;
        }

        private static bool TryEvaluateExamineRepair(Panel_Inventory_Examine? panel, out ScissorsMaterialKind material)
        {
            material = ScissorsMaterialKind.Unsupported;
            Repairable? repairable = panel?.m_GearItem?.m_Repairable;
            if (panel == null || repairable == null)
            {
                return false;
            }

            string? toolName = ResolveExamineSelectedToolName(panel);
            return ScissorsLogic.TryEvaluateClothingRepairBonus(
                toolName,
                CollectRepairableMaterialNames(repairable),
                out material);
        }

        private static bool TryEvaluateBlueprint(
            BlueprintData? blueprint,
            out ScissorsMaterialKind material,
            out int extraBandagesPerCraft)
        {
            material = ScissorsMaterialKind.Unsupported;
            extraBandagesPerCraft = 0;
            if (blueprint == null)
            {
                return false;
            }

            string resultName = (CraftedGearProperty?.GetValue(blueprint) as GearItem)?.name ?? string.Empty;
            var requiredNames = new List<string>();
            var required = blueprint.m_RequiredGear;
            if (required != null)
            {
                for (int i = 0; i < required.Length; i++)
                {
                    GearItem? item = required[i]?.m_Item;
                    if (item != null)
                    {
                        requiredNames.Add(item.name);
                    }
                }
            }

            return ScissorsLogic.TryEvaluateBlueprintBonus(
                resultName,
                blueprint.m_CraftedResultCount,
                requiredNames,
                Settings.Settings.Instance.bandageBonusMode,
                out material,
                out extraBandagesPerCraft);
        }

        private static bool TryEvaluateRepair(Panel_Repair panel, Repairable? repairable, out ScissorsMaterialKind material)
        {
            material = ScissorsMaterialKind.Unsupported;
            if (repairable == null)
            {
                return false;
            }

            GameObject? tool = panel.GetSelectedTool();
            return ScissorsLogic.TryEvaluateClothingRepairBonus(
                tool != null ? tool.name : null,
                CollectRepairableMaterialNames(repairable),
                out material);
        }

        [HarmonyPatch(typeof(Panel_Crafting), nameof(Panel_Crafting.GetModifiedCraftingDuration))]
        internal static class Panel_Crafting_GetModifiedCraftingDuration_Patch
        {
            public static void Prefix(out bool __state)
            {
                __state = !s_InCraftingDurationCalc;
                if (__state)
                {
                    s_InCraftingDurationCalc = true;
                }
            }

            public static void Postfix(Panel_Crafting __instance, ref int __result, bool __state)
            {
                try
                {
                    if (!__state || __instance == null || __result <= 1)
                    {
                        return;
                    }

                    if (TryEvaluateBlueprint(__instance.SelectedBPI, out _, out _) &&
                        ScissorsToolHelper.FindBestUsableScissors() != null)
                    {
                        __result = ScissorsLogic.ComputeAcceleratedMinutes(__result, SpeedBonusPercent);
                    }
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[{BuildInfo.Name}] Crafting duration hook error: {ex.Message}");
                }
                finally
                {
                    if (__state)
                    {
                        s_InCraftingDurationCalc = false;
                    }
                }
            }
        }

        [HarmonyPatch(typeof(CraftingOperation), nameof(CraftingOperation.GetModifiedCraftingDuration))]
        internal static class CraftingOperation_GetModifiedCraftingDuration_Patch
        {
            public static void Prefix(out bool __state)
            {
                __state = !s_InCraftingDurationCalc;
                if (__state)
                {
                    s_InCraftingDurationCalc = true;
                }
            }

            public static void Postfix(CraftingOperation __instance, ref int __result, bool __state)
            {
                try
                {
                    if (!__state || __instance == null || __result <= 1)
                    {
                        return;
                    }

                    if (TryEvaluateBlueprint(__instance.Blueprint, out _, out _) &&
                        ScissorsToolHelper.FindBestUsableScissors() != null)
                    {
                        __result = ScissorsLogic.ComputeAcceleratedMinutes(__result, SpeedBonusPercent);
                    }
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[{BuildInfo.Name}] CraftingOperation duration hook error: {ex.Message}");
                }
                finally
                {
                    if (__state)
                    {
                        s_InCraftingDurationCalc = false;
                    }
                }
            }
        }

        [HarmonyPatch(typeof(Panel_Crafting), nameof(Panel_Crafting.OnCraftingSuccess))]
        internal static class Panel_Crafting_OnCraftingSuccess_Patch
        {
            public static void Prefix(Panel_Crafting __instance, out (ScissorsMaterialKind Material, int ExtraBandages) __state)
            {
                __state = (ScissorsMaterialKind.Unsupported, 0);
                if (__instance == null)
                {
                    return;
                }

                try
                {
                    CraftingOperation? op = __instance.m_CraftingOperation;
                    BlueprintData? blueprint = op?.Blueprint ?? __instance.SelectedBPI;
                    if (!TryEvaluateBlueprint(blueprint, out ScissorsMaterialKind material, out int extra))
                    {
                        return;
                    }

                    __state = (material, extra);
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[{BuildInfo.Name}] Crafting success capture error: {ex.Message}");
                }
            }

            public static void Postfix((ScissorsMaterialKind Material, int ExtraBandages) __state)
            {
                if (__state.Material == ScissorsMaterialKind.Unsupported)
                {
                    return;
                }

                try
                {
                    GearItem? scissors = ScissorsToolHelper.FindBestUsableScissors();
                    if (scissors == null)
                    {
                        return;
                    }

                    // OnCraftingSuccess fires once per completed craft unit
                    ScissorsWearProfile wearProfile = ScissorsWearProfile.FromSettings(Settings.Settings.Instance);
                    ScissorsToolHelper.ApplyPercentWear(
                        scissors,
                        ScissorsLogic.GetWearForMaterial(__state.Material, units: 1, wearProfile));

                    PlayerManager? pm = GameManager.GetPlayerManagerComponent();
                    if (__state.ExtraBandages > 0 && pm != null)
                    {
                        NotebookInventoryBridge.InstantiateGearInInventorySafe(pm, GearNames.VanillaHeavyBandage, __state.ExtraBandages);
                        InventoryNotebookPatches.ShowLocalizedHudMessage(
                            $"Ножницы: +{__state.ExtraBandages} бинт(а) из той же ткани.",
                            $"Scissors: +{__state.ExtraBandages} bandage(s) from the same cloth.");
                    }
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[{BuildInfo.Name}] Crafting success bonus error: {ex.Message}");
                }
            }
        }

        /// <summary>
        /// Version-safe hook for <c>Panel_Inventory_Examine.GetModifiedRepairDuration</c>, matching
        /// both TLD 2.25 (<c>(Repairable, int)</c>) and TLD Unity 6 (<c>(GearItem, int, float)</c>).
        /// </summary>
        [HarmonyPatch]
        internal static class Panel_Inventory_Examine_GetModifiedRepairDuration_Patch
        {
            public static IEnumerable<MethodBase> TargetMethods()
            {
                foreach (MethodInfo m in typeof(Panel_Inventory_Examine).GetMethods(
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                {
                    if (m.Name == "GetModifiedRepairDuration" && m.ReturnType == typeof(int))
                    {
                        yield return m;
                    }
                }
            }

            public static void Postfix(Panel_Inventory_Examine __instance, ref int __result)
            {
                if (__instance == null || __result <= 1)
                {
                    return;
                }

                try
                {
                    if (TryEvaluateExamineRepair(__instance, out _) &&
                        ScissorsToolHelper.FindBestUsableScissors() != null)
                    {
                        __result = ScissorsLogic.ComputeAcceleratedMinutes(__result, SpeedBonusPercent);
                    }
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[{BuildInfo.Name}] Examine repair duration hook error: {ex.Message}");
                }
            }
        }

        [HarmonyPatch(typeof(Panel_Inventory_Examine), nameof(Panel_Inventory_Examine.RefreshRepairPanel))]
        internal static class Panel_Inventory_Examine_RefreshRepairPanel_Patch
        {
            public static void Postfix(Panel_Inventory_Examine __instance)
            {
                if (__instance == null)
                {
                    return;
                }

                try
                {
                    if (!TryEvaluateExamineRepair(__instance, out _) ||
                        ScissorsToolHelper.FindBestUsableScissors() == null)
                    {
                        return;
                    }

                    UILabel? timeLabel = __instance.m_Repair_TimeLabel;
                    if (timeLabel != null && !string.IsNullOrWhiteSpace(timeLabel.text))
                    {
                        string suffix = InventoryNotebookPatches.IsRussianLanguage() ? " (Ножницы)" : " (Scissors)";
                        if (!timeLabel.text.Contains(suffix, StringComparison.OrdinalIgnoreCase))
                        {
                            timeLabel.text += suffix;
                        }
                    }
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[{BuildInfo.Name}] Examine repair panel indicator error: {ex.Message}");
                }
            }
        }

        [HarmonyPatch(typeof(Panel_Inventory_Examine), nameof(Panel_Inventory_Examine.StartRepair))]
        internal static class Panel_Inventory_Examine_StartRepair_Patch
        {
            public static void Prefix(Panel_Inventory_Examine __instance)
            {
                ClearExamineRepair();
                if (__instance == null)
                {
                    return;
                }

                try
                {
                    GearItem? scissors = ScissorsToolHelper.FindBestUsableScissors();
                    if (scissors != null && TryEvaluateExamineRepair(__instance, out ScissorsMaterialKind material))
                    {
                        s_PendingExamineRepairScissorsId = scissors.m_InstanceID;
                        s_PendingExamineRepairMaterial = material;
                    }
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[{BuildInfo.Name}] Examine repair start hook error: {ex.Message}");
                }
            }
        }

        [HarmonyPatch(typeof(Panel_Inventory_Examine), nameof(Panel_Inventory_Examine.RepairFinished))]
        internal static class Panel_Inventory_Examine_RepairFinished_Patch
        {
            public static void Prefix(out (int ScissorsId, ScissorsMaterialKind Material) __state)
            {
                __state = (s_PendingExamineRepairScissorsId, s_PendingExamineRepairMaterial);
                ClearExamineRepair();
            }

            public static void Postfix((int ScissorsId, ScissorsMaterialKind Material) __state)
            {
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
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[{BuildInfo.Name}] Examine repair wear hook error: {ex.Message}");
                }
            }
        }

        [HarmonyPatch(typeof(Panel_Inventory_Examine), nameof(Panel_Inventory_Examine.OnProgressBarCancel))]
        internal static class Panel_Inventory_Examine_RepairCancel_Patch
        {
            public static void Postfix() => ClearExamineRepair();
        }

        [HarmonyPatch(typeof(Panel_Repair), nameof(Panel_Repair.GetModifiedRepairDuration))]
        internal static class Panel_Repair_GetModifiedRepairDuration_Patch
        {
            public static void Postfix(Panel_Repair __instance, Repairable r, ref int __result)
            {
                if (__instance == null || __result <= 1)
                {
                    return;
                }

                try
                {
                    if (TryEvaluateRepair(__instance, r, out _) && ScissorsToolHelper.FindBestUsableScissors() != null)
                    {
                        __result = ScissorsLogic.ComputeAcceleratedMinutes(__result, SpeedBonusPercent);
                    }
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[{BuildInfo.Name}] Repair duration hook error: {ex.Message}");
                }
            }
        }

        [HarmonyPatch(typeof(Panel_Repair), nameof(Panel_Repair.StartRepair))]
        internal static class Panel_Repair_StartRepair_Patch
        {
            public static void Prefix(Panel_Repair __instance)
            {
                s_PendingRepairScissorsId = 0;
                s_PendingRepairMaterial = ScissorsMaterialKind.Unsupported;
                if (__instance == null)
                {
                    return;
                }

                try
                {
                    GameObject? target = __instance.GetSelectedRepairableItem();
                    Repairable? repairable = target != null ? target.GetComponent<Repairable>() : null;
                    GearItem? scissors = ScissorsToolHelper.FindBestUsableScissors();
                    if (scissors != null && TryEvaluateRepair(__instance, repairable, out ScissorsMaterialKind material))
                    {
                        s_PendingRepairScissorsId = scissors.m_InstanceID;
                        s_PendingRepairMaterial = material;
                    }
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[{BuildInfo.Name}] Repair start hook error: {ex.Message}");
                }
            }
        }

        [HarmonyPatch(typeof(Panel_Repair), nameof(Panel_Repair.RepairFinished))]
        internal static class Panel_Repair_RepairFinished_Patch
        {
            public static void Postfix()
            {
                if (s_PendingRepairScissorsId == 0)
                {
                    return;
                }

                try
                {
                    ScissorsWearProfile wearProfile = ScissorsWearProfile.FromSettings(Settings.Settings.Instance);
                    ScissorsToolHelper.ApplyPercentWear(
                        ScissorsToolHelper.FindInventoryItemByInstanceId(s_PendingRepairScissorsId),
                        ScissorsLogic.GetWearForMaterial(s_PendingRepairMaterial, units: 1, wearProfile));
                }
                finally
                {
                    s_PendingRepairScissorsId = 0;
                    s_PendingRepairMaterial = ScissorsMaterialKind.Unsupported;
                }
            }
        }

        [HarmonyPatch(typeof(Panel_Repair), nameof(Panel_Repair.OnCancel))]
        internal static class Panel_Repair_OnCancel_Patch
        {
            public static void Postfix()
            {
                s_PendingRepairScissorsId = 0;
                s_PendingRepairMaterial = ScissorsMaterialKind.Unsupported;
            }
        }
    }
}
