using Il2CppInterop.Runtime.InteropTypes.Arrays;
using StationeryPack.Core;
using StationeryPack.UI;
using GearNames = StationeryPack.Core.GearNames;

namespace StationeryPack.Patches
{
    /// <summary>
    /// Integrates <c>GEAR_Pencil</c> and <c>GEAR_PencilEraser</c> with TLD's charcoal map-surveying
    /// system so pencils appear in the Navigation radial and lose configurable durability per survey
    /// instead of being destroyed after a single use.
    /// </summary>
    internal static class CharcoalSurveyPatches
    {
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
                        // Pencil reached 0% condition — let vanilla ConsumeCharcoal destroy it cleanly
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
