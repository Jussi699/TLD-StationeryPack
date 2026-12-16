using StationeryPack.Core;

namespace StationeryPack.Patches
{
    /// <summary>
    /// Speeds up inventory harvesting of clothing, books, and thin leather gear in <c>Panel_Harvest</c>
    /// when usable scissors are carried, applying material-specific blade wear on success.
    /// </summary>
    internal static class ScissorsHarvestPatches
    {
        private static int s_ActiveScissorsInstanceId;
        private static ScissorsMaterialKind s_ActiveMaterial;
        private static int s_ActiveUnits;

        private static GearItem? ResolveHarvestItem(Panel_Harvest panel)
        {
            GearItem? gi = panel.m_HarvestItem;
            return gi != null ? gi : panel.GetSelectedHarvestItem();
        }

        private static bool TryResolveScissorsHarvest(
            Panel_Harvest panel,
            out Harvest? harvest,
            out GearItem? scissors,
            out ScissorsMaterialKind material)
        {
            harvest = null;
            scissors = null;
            material = ScissorsMaterialKind.Unsupported;

            GearItem? target = ResolveHarvestItem(panel);
            harvest = target?.m_Harvest?.TryCast<Harvest>();
            if (target == null || harvest == null)
            {
                return false;
            }

            material = ScissorsLogic.ClassifyInventoryHarvestTarget(
                target.name,
                ScissorsToolHelper.CollectHarvestYieldNames(harvest));
            if (material == ScissorsMaterialKind.Unsupported)
            {
                return false;
            }

            scissors = ScissorsToolHelper.FindBestUsableScissors();
            return scissors != null;
        }

        private static void ClearActiveHarvest()
        {
            s_ActiveScissorsInstanceId = 0;
            s_ActiveMaterial = ScissorsMaterialKind.Unsupported;
            s_ActiveUnits = 0;
        }

        /// <summary>
        /// Temporarily shortens <c>Harvest.m_DurationMinutes</c> while vanilla refreshes the panel
        /// so the displayed duration reflects the scissors bonus, then restores the prefab value.
        /// </summary>
        [HarmonyPatch(typeof(Panel_Harvest), nameof(Panel_Harvest.Refresh))]
        internal static class Panel_Harvest_Refresh_Patch
        {
            public static void Prefix(Panel_Harvest __instance, out (Harvest? Harvest, int OriginalMinutes) __state)
            {
                __state = (null, 0);
                if (__instance == null)
                {
                    return;
                }

                try
                {
                    if (!TryResolveScissorsHarvest(__instance, out Harvest? harvest, out _, out _) || harvest == null)
                    {
                        return;
                    }

                    int original = harvest.m_DurationMinutes;
                    harvest.m_DurationMinutes = ScissorsLogic.ComputeAcceleratedMinutes(
                        original,
                        Settings.Settings.Instance.scissorsSpeedBonusPercent);
                    __state = (harvest, original);
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[{BuildInfo.Name}] Panel_Harvest.Refresh hook error: {ex.Message}");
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

        [HarmonyPatch(typeof(Panel_Harvest), nameof(Panel_Harvest.StartHarvest))]
        internal static class Panel_Harvest_StartHarvest_Patch
        {
            public static void Prefix(Panel_Harvest __instance, int numUnits, ref int durationMinutes)
            {
                ClearActiveHarvest();
                if (__instance == null)
                {
                    return;
                }

                try
                {
                    if (!TryResolveScissorsHarvest(__instance, out _, out GearItem? scissors, out ScissorsMaterialKind material) ||
                        scissors == null)
                    {
                        return;
                    }

                    durationMinutes = ScissorsLogic.ComputeAcceleratedMinutes(
                        durationMinutes,
                        Settings.Settings.Instance.scissorsSpeedBonusPercent);

                    s_ActiveScissorsInstanceId = scissors.m_InstanceID;
                    s_ActiveMaterial = material;
                    s_ActiveUnits = Math.Max(1, numUnits);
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
            public static void Postfix()
            {
                if (s_ActiveScissorsInstanceId == 0)
                {
                    return;
                }

                try
                {
                    ScissorsToolHelper.ApplyPercentWear(
                        ScissorsToolHelper.FindInventoryItemByInstanceId(s_ActiveScissorsInstanceId),
                        ScissorsLogic.GetWearForMaterial(s_ActiveMaterial, s_ActiveUnits));
                }
                finally
                {
                    ClearActiveHarvest();
                }
            }
        }

        [HarmonyPatch(typeof(Panel_Harvest), nameof(Panel_Harvest.OnCancel))]
        internal static class Panel_Harvest_OnCancel_Patch
        {
            public static void Postfix() => ClearActiveHarvest();
        }
    }
}
