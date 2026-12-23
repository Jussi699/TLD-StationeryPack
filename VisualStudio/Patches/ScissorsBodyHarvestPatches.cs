using Il2CppTLD.Gear;
using StationeryPack.Core;
using GearNames = StationeryPack.Core.GearNames;

namespace StationeryPack.Patches
{
    /// <summary>
    /// Enforces last-resort carcass harvesting penalties on Household Scissors (3x time, 40%/hr wear)
    /// and ensures the Improvised Scissor Knife acts as a full <see cref="ToolsItem.CuttingToolType.Knife"/>
    /// across carcass harvesting, world breakdowns, and crafting blueprints.
    /// </summary>
    internal static class ScissorsBodyHarvestPatches
    {
        private const float ScissorsMeatMinutesPerKg = 45f;
        private const float ScissorsFrozenMeatMinutesPerKg = 90f;
        private const float ScissorsHideMinutesPerUnit = 75f;
        private const float ScissorsGutMinutesPerUnit = 45f;

        private static GearItem? FindBestUsableScissorKnife()
        {
            try
            {
                Inventory? inv = GameManager.GetInventoryComponent();
                if (inv?.m_Items == null)
                {
                    return null;
                }

                GearItem? best = null;
                float bestCondition = 0f;
                for (int i = 0; i < inv.m_Items.Count; i++)
                {
                    GearItem? gi = inv.m_Items[i]?.m_GearItem;
                    if (gi == null || !GearNames.IsScissorKnife(gi.name))
                    {
                        continue;
                    }

                    float cond = gi.GetNormalizedCondition();
                    if (cond > 0.001f && cond > bestCondition)
                    {
                        best = gi;
                        bestCondition = cond;
                    }
                }

                return best;
            }
            catch
            {
                return null;
            }
        }

        private static void SyncScissorsBodyHarvestProfile(GearItem scissors)
        {
            try
            {
                BodyHarvestItem? bhi = scissors.m_BodyHarvestItem ?? scissors.GetComponent<BodyHarvestItem>();
                if (bhi == null)
                {
                    bhi = scissors.gameObject.AddComponent<BodyHarvestItem>();
                    scissors.m_BodyHarvestItem = bhi;
                }

                bhi.m_HarvestMeatMinutesPerKG = MathF.Max(bhi.m_HarvestMeatMinutesPerKG, ScissorsMeatMinutesPerKg);
                bhi.m_HarvestFrozenMeatMinutesPerKG = MathF.Max(bhi.m_HarvestFrozenMeatMinutesPerKG, ScissorsFrozenMeatMinutesPerKg);
                bhi.m_HarvestHideMinutesPerUnit = MathF.Max(bhi.m_HarvestHideMinutesPerUnit, ScissorsHideMinutesPerUnit);
                bhi.m_HarvestGutMinutesPerUnit = MathF.Max(bhi.m_HarvestGutMinutesPerUnit, ScissorsGutMinutesPerUnit);
                ScissorsWearProfile wearProfile = ScissorsWearProfile.FromSettings(Settings.Settings.Instance);
                bhi.m_HPDecreasePerHourUse = wearProfile.CarcassWearPerHourPercent;
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"[{BuildInfo.Name}] Failed to sync scissors BodyHarvestItem: {ex.Message}");
            }
        }

        private static void EnsureScissorKnifeToolType(GearItem knife)
        {
            try
            {
                ToolsItem? toolsItem = knife.m_ToolsItem ?? knife.GetComponent<ToolsItem>();
                if (toolsItem != null)
                {
                    toolsItem.m_CuttingToolType = ToolsItem.CuttingToolType.Knife;
                    toolsItem.m_ToolType = ToolsItem.ToolType.All;
                }
            }
            catch
            {
                // Ignore transient IL2CPP property errors
            }
        }

        private static bool BreakDownAcceptsKnife(BreakDown? breakDown)
        {
            if (breakDown?.m_UsableTools == null)
            {
                return false;
            }

            for (int i = 0; i < breakDown.m_UsableTools.Length; i++)
            {
                GameObject? toolObj = breakDown.m_UsableTools[i];
                if (toolObj == null)
                {
                    continue;
                }

                if (toolObj.name.Contains("Knife", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                ToolsItem? ti = toolObj.GetComponent<ToolsItem>();
                if (ti != null && ti.m_CuttingToolType == ToolsItem.CuttingToolType.Knife)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool BlueprintAcceptsKnife(BlueprintData? blueprint)
        {
            if (blueprint == null)
            {
                return false;
            }

            if (blueprint.m_RequiredTool != null &&
                blueprint.m_RequiredTool.m_CuttingToolType == ToolsItem.CuttingToolType.Knife)
            {
                return true;
            }

            var optional = blueprint.m_OptionalTools;
            if (optional != null)
            {
                for (int i = 0; i < optional.Length; i++)
                {
                    ToolsItem? opt = optional[i];
                    if (opt != null && opt.m_CuttingToolType == ToolsItem.CuttingToolType.Knife)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static void AppendScissorKnifeIfMissing(Il2CppSystem.Collections.Generic.List<GearItem>? list)
        {
            if (list == null)
            {
                return;
            }

            for (int i = 0; i < list.Count; i++)
            {
                GearItem? existing = list[i];
                if (existing != null && GearNames.IsScissorKnife(existing.name))
                {
                    EnsureScissorKnifeToolType(existing);
                    return;
                }
            }

            GearItem? knife = FindBestUsableScissorKnife();
            if (knife != null)
            {
                EnsureScissorKnifeToolType(knife);
                list.Add(knife);
            }
        }

        [HarmonyPatch(typeof(Panel_BodyHarvest), nameof(Panel_BodyHarvest.RefreshTools))]
        internal static class Panel_BodyHarvest_RefreshTools_Patch
        {
            public static void Postfix(Panel_BodyHarvest __instance)
            {
                if (__instance?.m_Tools == null)
                {
                    return;
                }

                try
                {
                    var tools = __instance.m_Tools;
                    bool hasScissors = false;
                    bool hasScissorKnife = false;

                    for (int i = 0; i < tools.Count; i++)
                    {
                        GearItem? item = tools[i];
                        if (item == null)
                        {
                            continue;
                        }

                        if (GearNames.IsScissors(item.name))
                        {
                            hasScissors = true;
                            SyncScissorsBodyHarvestProfile(item);
                        }
                        else if (GearNames.IsScissorKnife(item.name))
                        {
                            hasScissorKnife = true;
                            EnsureScissorKnifeToolType(item);
                        }
                    }

                    if (!hasScissorKnife)
                    {
                        GearItem? knife = FindBestUsableScissorKnife();
                        if (knife != null)
                        {
                            EnsureScissorKnifeToolType(knife);
                            tools.Add(knife);
                        }
                    }

                    if (!hasScissors)
                    {
                        GearItem? scissors = ScissorsToolHelper.FindBestUsableScissors();
                        if (scissors != null)
                        {
                            SyncScissorsBodyHarvestProfile(scissors);
                            // Append at the end so actual knives/hatchets remain selected by default
                            tools.Add(scissors);
                        }
                    }
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[{BuildInfo.Name}] Panel_BodyHarvest.RefreshTools hook error: {ex.Message}");
                }
            }
        }

        [HarmonyPatch(typeof(Panel_BodyHarvest), nameof(Panel_BodyHarvest.GetQuarterDurationMinutes))]
        internal static class Panel_BodyHarvest_GetQuarterDurationMinutes_Patch
        {
            public static void Postfix(Panel_BodyHarvest __instance, ref float __result)
            {
                if (__instance == null || __result <= 0f)
                {
                    return;
                }

                try
                {
                    GearItem? selected = __instance.GetSelectedTool();
                    if (selected != null && GearNames.IsScissors(selected.name))
                    {
                        (__result, _) = ScissorsLogic.ComputeCarcassHarvestPenalty(__result);
                    }
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[{BuildInfo.Name}] Quarter duration penalty hook error: {ex.Message}");
                }
            }
        }

        [HarmonyPatch(typeof(Panel_BodyHarvest), nameof(Panel_BodyHarvest.ApplyWearToTool))]
        internal static class Panel_BodyHarvest_ApplyWearToTool_Patch
        {
            public static bool Prefix(Panel_BodyHarvest __instance)
            {
                if (__instance == null)
                {
                    return true;
                }

                try
                {
                    GearItem? selected = __instance.GetSelectedTool();
                    if (selected == null || !GearNames.IsScissors(selected.name))
                    {
                        return true;
                    }

                    float minutes = __instance.m_MinutesSpentOnMostRecentHarvest > 0f
                        ? __instance.m_MinutesSpentOnMostRecentHarvest
                        : __instance.m_HarvestTimeMinutes;
                    ScissorsWearProfile wearProfile = ScissorsWearProfile.FromSettings(Settings.Settings.Instance);
                    float wearPercent = (MathF.Max(1f, minutes) / 60f) * wearProfile.CarcassWearPerHourPercent;

                    ScissorsToolHelper.ApplyPercentWear(selected, wearPercent);
                    return false;
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[{BuildInfo.Name}] BodyHarvest wear penalty hook error: {ex.Message}");
                    return true;
                }
            }
        }

        [HarmonyPatch(typeof(Panel_BreakDown), nameof(Panel_BreakDown.RefreshTools))]
        internal static class Panel_BreakDown_ScissorKnife_Patch
        {
            public static void Postfix(Panel_BreakDown __instance)
            {
                if (__instance?.m_Tools == null || !BreakDownAcceptsKnife(__instance.m_BreakDown))
                {
                    return;
                }

                try
                {
                    AppendScissorKnifeIfMissing(__instance.m_Tools);
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[{BuildInfo.Name}] ScissorKnife breakdown tool hook error: {ex.Message}");
                }
            }
        }

        [HarmonyPatch(typeof(Panel_BreakDown), nameof(Panel_BreakDown.ToolIsUsable))]
        internal static class Panel_BreakDown_ToolIsUsable_ScissorKnife_Patch
        {
            public static void Postfix(Panel_BreakDown __instance, GameObject tool, ref bool __result)
            {
                if (__result || __instance == null || tool == null || !GearNames.IsScissorKnife(tool.name))
                {
                    return;
                }

                try
                {
                    GearItem? gi = tool.GetComponent<GearItem>();
                    if (gi != null && gi.GetNormalizedCondition() > 0.001f && BreakDownAcceptsKnife(__instance.m_BreakDown))
                    {
                        EnsureScissorKnifeToolType(gi);
                        __result = true;
                    }
                }
                catch
                {
                    // Keep vanilla result on error
                }
            }
        }

        [HarmonyPatch(typeof(BlueprintData), nameof(BlueprintData.HasRequiredTool))]
        internal static class BlueprintData_HasRequiredTool_ScissorKnife_Patch
        {
            public static void Postfix(BlueprintData __instance, ref bool __result)
            {
                if (__result || __instance?.m_RequiredTool == null)
                {
                    return;
                }

                try
                {
                    if (__instance.m_RequiredTool.m_CuttingToolType == ToolsItem.CuttingToolType.Knife &&
                        FindBestUsableScissorKnife() != null)
                    {
                        __result = true;
                    }
                }
                catch
                {
                    // Keep vanilla result on error
                }
            }
        }

        [HarmonyPatch]
        internal static class BlueprintData_GetToolsAvailable_Void_Patch
        {
            private static MethodInfo? FindTarget()
            {
                foreach (MethodInfo m in typeof(BlueprintData).GetMethods(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (m.Name == nameof(BlueprintData.GetToolsAvailableToCraft) &&
                        m.ReturnType == typeof(void) &&
                        m.GetParameters().Length == 2)
                    {
                        return m;
                    }
                }
                return null;
            }

            private static bool Prepare() => FindTarget() != null;

            private static IEnumerable<MethodBase> TargetMethods()
            {
                MethodInfo? target = FindTarget();
                if (target != null)
                {
                    yield return target;
                }
            }

            public static void Postfix(BlueprintData __instance, Il2CppSystem.Collections.Generic.List<GearItem> __1)
            {
                if (BlueprintAcceptsKnife(__instance))
                {
                    AppendScissorKnifeIfMissing(__1);
                }
            }
        }

        [HarmonyPatch]
        internal static class BlueprintData_GetToolsAvailable_List_Patch
        {
            private static MethodInfo? FindTarget()
            {
                foreach (MethodInfo m in typeof(BlueprintData).GetMethods(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (m.Name == nameof(BlueprintData.GetToolsAvailableToCraft) &&
                        m.ReturnType != typeof(void) &&
                        m.GetParameters().Length == 1)
                    {
                        return m;
                    }
                }
                return null;
            }

            private static bool Prepare() => FindTarget() != null;

            private static IEnumerable<MethodBase> TargetMethods()
            {
                MethodInfo? target = FindTarget();
                if (target != null)
                {
                    yield return target;
                }
            }

            public static void Postfix(BlueprintData __instance, Il2CppSystem.Collections.Generic.List<GearItem> __result)
            {
                if (BlueprintAcceptsKnife(__instance))
                {
                    AppendScissorKnifeIfMissing(__result);
                }
            }
        }

        [HarmonyPatch(typeof(GearItem), nameof(GearItem.Degrade), new[] { typeof(float) })]
        internal static class GearItem_Degrade_ScissorKnifeWear_Patch
        {
            public static void Prefix(GearItem __instance, ref float __0)
            {
                if (__instance == null || __0 <= 0f || !GearNames.IsScissorKnife(__instance.name))
                {
                    return;
                }

                __0 = ScissorsLogic.ScaleScissorKnifeWear(
                    __0,
                    Settings.Settings.Instance.scissorKnifeWearMultiplierPercent);
            }
        }
    }
}
