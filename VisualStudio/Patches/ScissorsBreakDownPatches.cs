using StationeryPack.Core;
using GearNames = StationeryPack.Core.GearNames;

namespace StationeryPack.Patches
{
    /// <summary>
    /// Lets Household Scissors cut world cloth objects (curtains, pillows, towels) in
    /// <c>Panel_BreakDown</c> while hiding them for wood or metal objects.
    /// </summary>
    internal static class ScissorsBreakDownPatches
    {
        private static bool IsScissorsTool(GearItem? tool) => tool != null && GearNames.IsScissors(tool.name);

        [HarmonyPatch(typeof(Panel_BreakDown), nameof(Panel_BreakDown.RefreshTools))]
        internal static class Panel_BreakDown_RefreshTools_Patch
        {
            public static void Postfix(Panel_BreakDown __instance)
            {
                if (__instance == null)
                {
                    return;
                }

                try
                {
                    var tools = __instance.m_Tools;
                    if (tools == null)
                    {
                        return;
                    }

                    bool isCloth = ScissorsToolHelper.IsClothBreakDown(__instance.m_BreakDown);
                    bool hasScissorsEntry = false;

                    for (int i = tools.Count - 1; i >= 0; i--)
                    {
                        GearItem? tool = tools[i];
                        if (!IsScissorsTool(tool))
                        {
                            continue;
                        }

                        if (isCloth)
                        {
                            hasScissorsEntry = true;
                            ScissorsToolHelper.SyncBreakDownSpeedModifier(tool!);
                        }
                        else
                        {
                            tools.RemoveAt(i);
                        }
                    }

                    if (isCloth && !hasScissorsEntry)
                    {
                        GearItem? scissors = ScissorsToolHelper.FindBestUsableScissors();
                        if (scissors != null)
                        {
                            ScissorsToolHelper.SyncBreakDownSpeedModifier(scissors);
                            tools.Add(scissors);
                        }
                    }

                    if (tools.Count == 0)
                    {
                        __instance.m_SelectedToolItemIndex = 0;
                    }
                    else if (__instance.m_SelectedToolItemIndex >= tools.Count)
                    {
                        __instance.m_SelectedToolItemIndex = tools.Count - 1;
                    }
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[{BuildInfo.Name}] Panel_BreakDown.RefreshTools hook error: {ex.Message}");
                }
            }
        }

        /// <summary>
        /// Accepts scissors as a valid tool for cloth objects even when ModComponent did not
        /// register them in <c>BreakDown.m_UsableTools</c>, and rejects them for everything else.
        /// </summary>
        [HarmonyPatch(typeof(Panel_BreakDown), nameof(Panel_BreakDown.ToolIsUsable))]
        internal static class Panel_BreakDown_ToolIsUsable_Patch
        {
            public static void Postfix(Panel_BreakDown __instance, GameObject tool, ref bool __result)
            {
                if (__instance == null || tool == null || !GearNames.IsScissors(tool.name))
                {
                    return;
                }

                try
                {
                    GearItem? gi = tool.GetComponent<GearItem>();
                    __result = gi != null &&
                               gi.GetNormalizedCondition() > 0.001f &&
                               ScissorsToolHelper.IsClothBreakDown(__instance.m_BreakDown);
                }
                catch
                {
                    __result = false;
                }
            }
        }

        [HarmonyPatch(typeof(Panel_BreakDown), nameof(Panel_BreakDown.DegradeToolUsed))]
        internal static class Panel_BreakDown_DegradeToolUsed_Patch
        {
            public static bool Prefix(Panel_BreakDown __instance)
            {
                if (__instance == null)
                {
                    return true;
                }

                try
                {
                    GearItem? selected = __instance.GetSelectedTool();
                    if (!IsScissorsTool(selected))
                    {
                        return true;
                    }

                    ScissorsWearProfile wearProfile = ScissorsWearProfile.FromSettings(Settings.Settings.Instance);
                    ScissorsToolHelper.ApplyPercentWear(
                        selected,
                        ScissorsLogic.GetWearForMaterial(ScissorsMaterialKind.SoftCloth, units: 1, wearProfile));
                    return false;
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[{BuildInfo.Name}] Panel_BreakDown.DegradeToolUsed hook error: {ex.Message}");
                    return true;
                }
            }
        }
    }
}
