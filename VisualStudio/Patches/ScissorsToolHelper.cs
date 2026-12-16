using StationeryPack.Core;
using GearNames = StationeryPack.Core.GearNames;

namespace StationeryPack.Patches
{
    /// <summary>
    /// Shared IL2CPP helpers for scissors patches: locating usable scissors, reading yield names,
    /// syncing the breakdown speed modifier from ModSettings, and applying percentage-based wear.
    /// </summary>
    internal static class ScissorsToolHelper
    {
        public static GearItem? FindBestUsableScissors()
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
                    if (gi == null || !GearNames.IsScissors(gi.name))
                    {
                        continue;
                    }

                    float condition = gi.GetNormalizedCondition();
                    if (condition > 0.001f && condition > bestCondition)
                    {
                        best = gi;
                        bestCondition = condition;
                    }
                }

                return best;
            }
            catch
            {
                return null;
            }
        }

        public static GearItem? FindInventoryItemByInstanceId(int instanceId)
        {
            if (instanceId == 0)
            {
                return null;
            }

            try
            {
                Inventory? inv = GameManager.GetInventoryComponent();
                if (inv?.m_Items == null)
                {
                    return null;
                }

                for (int i = 0; i < inv.m_Items.Count; i++)
                {
                    GearItem? gi = inv.m_Items[i]?.m_GearItem;
                    if (gi != null && gi.m_InstanceID == instanceId)
                    {
                        return gi;
                    }
                }
            }
            catch
            {
                // Ignore transient IL2CPP inventory access failures
            }

            return null;
        }

        public static List<string> CollectBreakDownYieldNames(BreakDown? breakDown)
        {
            var names = new List<string>();
            if (breakDown?.m_YieldObject == null)
            {
                return names;
            }

            for (int i = 0; i < breakDown.m_YieldObject.Length; i++)
            {
                GameObject? yield = breakDown.m_YieldObject[i];
                if (yield != null)
                {
                    names.Add(yield.name);
                }
            }

            return names;
        }

        public static List<string> CollectHarvestYieldNames(Harvest? harvest)
        {
            var names = new List<string>();
            if (harvest == null)
            {
                return names;
            }

            int count = harvest.YieldCount;
            for (int i = 0; i < count; i++)
            {
                GearItem? prefab = harvest.GetPrefab(i);
                if (prefab != null)
                {
                    names.Add(prefab.name);
                }
            }

            return names;
        }

        public static bool IsClothBreakDown(BreakDown? breakDown) =>
            breakDown != null && ScissorsLogic.CanBreakDownWorldObject(CollectBreakDownYieldNames(breakDown));

        /// <summary>
        /// Writes the configured speed bonus into the scissors' <c>BreakDownItem</c> so vanilla
        /// <c>Panel_BreakDown</c> computes duration and duration label consistently.
        /// </summary>
        public static void SyncBreakDownSpeedModifier(GearItem scissors)
        {
            try
            {
                BreakDownItem? item = scissors.GetComponent<BreakDownItem>();
                if (item == null)
                {
                    item = scissors.gameObject.AddComponent<BreakDownItem>();
                }

                float bonus = Math.Clamp(Settings.Settings.Instance.scissorsSpeedBonusPercent, 0f, 80f) / 100f;
                item.m_BreakDownTimeModifier = 1f - bonus;
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"[{BuildInfo.Name}] Failed to sync scissors breakdown modifier: {ex.Message}");
            }
        }

        public static void ApplyPercentWear(GearItem? tool, float conditionLossPercent)
        {
            if (tool == null || conditionLossPercent <= 0f)
            {
                return;
            }

            try
            {
                float maxHp = tool.GearItemData != null && tool.GearItemData.m_MaxHP > 0f
                    ? tool.GearItemData.m_MaxHP
                    : 100f;
                tool.Degrade((conditionLossPercent / 100f) * maxHp);
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"[{BuildInfo.Name}] Failed to degrade scissors: {ex.Message}");
            }
        }
    }
}
