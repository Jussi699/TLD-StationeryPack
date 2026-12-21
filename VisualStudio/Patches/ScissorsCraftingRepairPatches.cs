using Il2CppTLD.Gear;
using StationeryPack.Core;
using StationeryPack.UI;
using GearNames = StationeryPack.Core.GearNames;

namespace StationeryPack.Patches
{
    /// <summary>
    /// Applies the scissors speed bonus to clothing repairs and simple cloth/leather/paper crafting,
    /// grants the bonus bandage per cloth, and applies material-specific blade wear.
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

        private static int s_PendingRepairScissorsId;
        private static ScissorsMaterialKind s_PendingRepairMaterial;

        [ThreadStatic]
        private static bool s_InCraftingDurationCalc;

        private static float SpeedBonusPercent => Settings.Settings.Instance.scissorsSpeedBonusPercent;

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

            var materialNames = new List<string>();
            var requiredGear = repairable.m_RequiredGear;
            if (requiredGear != null)
            {
                for (int i = 0; i < requiredGear.Length; i++)
                {
                    GearItem? gear = requiredGear[i];
                    if (gear != null)
                    {
                        materialNames.Add(gear.name);
                    }
                }
            }

            GameObject? tool = panel.GetSelectedTool();
            return ScissorsLogic.TryEvaluateClothingRepairBonus(tool != null ? tool.name : null, materialNames, out material);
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
                    ScissorsToolHelper.ApplyPercentWear(scissors, ScissorsLogic.GetWearForMaterial(__state.Material, units: 1));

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
                    ScissorsToolHelper.ApplyPercentWear(
                        ScissorsToolHelper.FindInventoryItemByInstanceId(s_PendingRepairScissorsId),
                        ScissorsLogic.GetWearForMaterial(s_PendingRepairMaterial));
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
