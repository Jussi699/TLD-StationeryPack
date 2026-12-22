using StationeryPack.Core;

namespace StationeryPack.Patches
{
    /// <summary>
    /// Applies weighted item- and difficulty-specific condition tiers whenever lootable
    /// StationeryPack items roll their initial spawn condition (containers, loot tables, and loose spawns).
    /// </summary>
    internal static class SpawnConditionPatches
    {
        private static readonly Dictionary<int, float> s_PreRolledTabletopConditions = new();

        internal static void RegisterPreRolledCondition(int instanceId, float normalizedCondition)
        {
            if (instanceId == 0)
            {
                return;
            }

            if (s_PreRolledTabletopConditions.Count > 128)
            {
                s_PreRolledTabletopConditions.Clear();
            }

            s_PreRolledTabletopConditions[instanceId] = normalizedCondition;
        }

        /// <summary>
        /// Version-safe hook for <c>GearItem.RollGearCondition</c>, matching both TLD 2.25 (<c>(bool)</c>)
        /// and TLD Unity 6 (<c>(GearStartCondition)</c>) without binding version-specific parameters.
        /// </summary>
        [HarmonyPatch]
        internal static class GearItem_RollGearCondition_Patch
        {
            public static IEnumerable<MethodBase> TargetMethods()
            {
                foreach (MethodInfo m in typeof(GearItem).GetMethods(
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                {
                    if (m.Name == "RollGearCondition")
                    {
                        yield return m;
                    }
                }
            }

            public static void Postfix(GearItem __instance)
            {
                if (__instance == null)
                {
                    return;
                }

                try
                {
                    if (s_PreRolledTabletopConditions.Remove(__instance.m_InstanceID, out float preRolled))
                    {
                        ApplyNormalizedSpawnCondition(__instance, preRolled);
                        return;
                    }

                    if (!StationeryConditionRoller.IsEligibleForSpawnConditionRoll(__instance.name))
                    {
                        return;
                    }

                    // Respect explicit Perfect spawns (e.g. crafted/scripted items)
                    if (__instance.m_StartCondition == GearStartCondition.Perfect)
                    {
                        return;
                    }

                    SpawnDifficultyTier difficulty = TabletopSpawnHelper.ResolveCurrentDifficultyTier();
                    float normalized = StationeryConditionRoller.RollNormalizedCondition(
                        __instance.name,
                        difficulty,
                        System.Random.Shared.NextDouble(),
                        System.Random.Shared.NextDouble(),
                        out _);

                    ApplyNormalizedSpawnCondition(__instance, normalized);
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[{BuildInfo.Name}] RollGearCondition wear-tier hook error: {ex.Message}");
                }
            }
        }

        internal static void ApplyNormalizedSpawnCondition(GearItem item, float normalizedCondition)
        {
            float clamped = Mathf.Clamp(normalizedCondition, 0.08f, 1f);
            try
            {
                item.SetNormalizedHP(clamped, roundToWholeNumber: true);
            }
            catch
            {
                float maxHp = item.GearItemData != null && item.GearItemData.m_MaxHP > 0f
                    ? item.GearItemData.m_MaxHP
                    : 100f;
                item.m_CurrentHP = Mathf.Round(clamped * 100f) / 100f * maxHp;
            }
        }
    }
}
