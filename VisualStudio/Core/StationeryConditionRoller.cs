namespace StationeryPack.Core
{
    /// <summary>
    /// Wear quality tiers rolled when lootable stationery items or scissors spawn in containers or on desks.
    /// </summary>
    public enum StationeryConditionTier
    {
        Pristine = 0,
        LightlyUsed = 1,
        Worn = 2,
        NearlyDepleted = 3
    }

    /// <summary>
    /// Normalized probability weights across the four wear tiers for a specific item category and difficulty.
    /// </summary>
    public readonly struct ConditionTierWeights
    {
        public ConditionTierWeights(float pristine, float lightlyUsed, float worn, float nearlyDepleted)
        {
            Pristine = pristine;
            LightlyUsed = lightlyUsed;
            Worn = worn;
            NearlyDepleted = nearlyDepleted;
        }

        public float Pristine { get; }
        public float LightlyUsed { get; }
        public float Worn { get; }
        public float NearlyDepleted { get; }

        public float Total => Pristine + LightlyUsed + Worn + NearlyDepleted;
    }

    /// <summary>
    /// Pure weighted wear-tier generator for lootable StationeryPack items (pens, pencils, erasers, scissors),
    /// differentiating probabilities by item category and survival difficulty while preventing dead 0% spawns.
    /// </summary>
    public static class StationeryConditionRoller
    {
        public const int PristineMinPercent = 82;
        public const int PristineMaxPercent = 100;

        public const int LightlyUsedMinPercent = 55;
        public const int LightlyUsedMaxPercent = 81;

        public const int WornMinPercent = 28;
        public const int WornMaxPercent = 54;

        public const int NearlyDepletedMinPercent = 8;
        public const int NearlyDepletedMaxPercent = 27;

        /// <summary>
        /// Returns <c>true</c> for world-lootable stationery items and scissors; crafted and torn items
        /// (<c>GEAR_Notebook</c>, <c>GEAR_TornPage</c>, <c>GEAR_ScissorBlade</c>, <c>GEAR_ScissorKnife</c>)
        /// are excluded so crafting/tearing always keeps full condition.
        /// </summary>
        public static bool IsEligibleForSpawnConditionRoll(string? gearName)
        {
            string normalized = GearNames.Normalize(gearName);
            if (string.IsNullOrEmpty(normalized))
            {
                return false;
            }

            return GearNames.IsPen(normalized)
                || GearNames.IsPencil(normalized)
                || GearNames.IsStandaloneEraser(normalized)
                || GearNames.IsScissors(normalized);
        }

        /// <summary>
        /// Returns item-specific base tier weights adjusted by survival difficulty tier.
        /// </summary>
        public static ConditionTierWeights GetTierWeights(string? gearName, SpawnDifficultyTier difficulty)
        {
            ConditionTierWeights baseWeights = GetBaseWeightsForItem(gearName);
            (float mPristine, float mLight, float mWorn, float mDepleted) = difficulty switch
            {
                SpawnDifficultyTier.Pilgrim => (1.55f, 1.15f, 0.65f, 0.35f),
                SpawnDifficultyTier.Stalker => (0.60f, 0.95f, 1.35f, 1.45f),
                SpawnDifficultyTier.Interloper => (0.30f, 0.70f, 1.55f, 2.10f),
                _ => (1.00f, 1.00f, 1.00f, 1.00f)
            };

            return new ConditionTierWeights(
                baseWeights.Pristine * mPristine,
                baseWeights.LightlyUsed * mLight,
                baseWeights.Worn * mWorn,
                baseWeights.NearlyDepleted * mDepleted);
        }

        /// <summary>
        /// Returns the inclusive percentage range <c>(MinPercent, MaxPercent)</c> for a wear tier.
        /// </summary>
        public static (int MinPercent, int MaxPercent) GetPercentRange(StationeryConditionTier tier) => tier switch
        {
            StationeryConditionTier.Pristine => (PristineMinPercent, PristineMaxPercent),
            StationeryConditionTier.LightlyUsed => (LightlyUsedMinPercent, LightlyUsedMaxPercent),
            StationeryConditionTier.Worn => (WornMinPercent, WornMaxPercent),
            _ => (NearlyDepletedMinPercent, NearlyDepletedMaxPercent)
        };

        /// <summary>
        /// Rolls a wear tier and integer condition percentage, returning a normalized value in <c>[0.08, 1.0]</c>.
        /// </summary>
        public static float RollNormalizedCondition(
            string? gearName,
            SpawnDifficultyTier difficulty,
            double tierRoll01,
            double withinTierRoll01,
            out StationeryConditionTier rolledTier)
        {
            ConditionTierWeights w = GetTierWeights(gearName, difficulty);
            double total = w.Total;
            double pick = Math.Clamp(tierRoll01, 0.0, 0.999999) * total;

            if (pick < w.Pristine)
            {
                rolledTier = StationeryConditionTier.Pristine;
            }
            else if (pick < w.Pristine + w.LightlyUsed)
            {
                rolledTier = StationeryConditionTier.LightlyUsed;
            }
            else if (pick < w.Pristine + w.LightlyUsed + w.Worn)
            {
                rolledTier = StationeryConditionTier.Worn;
            }
            else
            {
                rolledTier = StationeryConditionTier.NearlyDepleted;
            }

            (int minPct, int maxPct) = GetPercentRange(rolledTier);
            double frac = Math.Clamp(withinTierRoll01, 0.0, 0.999999);
            int percent = minPct + (int)Math.Floor(frac * (maxPct - minPct + 1));
            percent = Math.Clamp(percent, NearlyDepletedMinPercent, PristineMaxPercent);
            return percent / 100f;
        }

        private static ConditionTierWeights GetBaseWeightsForItem(string? gearName)
        {
            string n = GearNames.Normalize(gearName);

            // Rare 4-color pen: more often kept safely in briefcases/safes
            if (GearNames.IsMulticolorPen(n))
            {
                return new ConditionTierWeights(pristine: 30f, lightlyUsed: 42f, worn: 20f, nearlyDepleted: 8f);
            }

            // Household steel scissors: durable tool, dulled over time
            if (GearNames.IsScissors(n))
            {
                return new ConditionTierWeights(pristine: 24f, lightlyUsed: 44f, worn: 24f, nearlyDepleted: 8f);
            }

            // Standard ballpoint pens: sealed ink cartridges hold up moderately well
            if (GearNames.IsPen(n))
            {
                return new ConditionTierWeights(pristine: 22f, lightlyUsed: 43f, worn: 25f, nearlyDepleted: 10f);
            }

            // Erasers: frequently partially worn down in offices and homes
            if (GearNames.IsStandaloneEraser(n))
            {
                return new ConditionTierWeights(pristine: 18f, lightlyUsed: 38f, worn: 30f, nearlyDepleted: 14f);
            }

            // Graphite pencils: commonly sharpened down to shorter stubs
            if (GearNames.IsPencil(n))
            {
                return new ConditionTierWeights(pristine: 16f, lightlyUsed: 36f, worn: 32f, nearlyDepleted: 16f);
            }

            return new ConditionTierWeights(pristine: 20f, lightlyUsed: 40f, worn: 28f, nearlyDepleted: 12f);
        }
    }
}
