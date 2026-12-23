using StationeryPack.Settings;

namespace StationeryPack.Core
{
    /// <summary>
    /// Classifies materials processed by scissors to determine eligibility and blade dulling rates.
    /// </summary>
    public enum ScissorsMaterialKind
    {
        Unsupported = 0,
        SoftCloth = 1,
        PaperOrCardboard = 2,
        ToughLeather = 3
    }

    /// <summary>
    /// Configurable wear rates for Household Scissors across materials and emergency carcass harvesting.
    /// </summary>
    public readonly record struct ScissorsWearProfile(
        float ClothWearPercent,
        float PaperWearPercent,
        float LeatherWearPercent,
        float CarcassWearPerHourPercent)
    {
        /// <summary>Factory default scissors wear values.</summary>
        public static ScissorsWearProfile Default { get; } = new(
            ClothWearPercent: ScissorsLogic.ClothWearPercent,
            PaperWearPercent: ScissorsLogic.CardboardOrPaperWearPercent,
            LeatherWearPercent: ScissorsLogic.LeatherWearPercent,
            CarcassWearPerHourPercent: ScissorsLogic.CarcassHarvestWearPerHourPercent);

        /// <summary>
        /// Builds a clamped wear profile from the active <see cref="Settings.Settings"/> instance.
        /// </summary>
        public static ScissorsWearProfile FromSettings(Settings.Settings? settings)
        {
            if (settings == null)
            {
                return Default;
            }

            return new ScissorsWearProfile(
                ClothWearPercent: Math.Clamp(settings.scissorsClothWearPercent, 0.1f, 25f),
                PaperWearPercent: Math.Clamp(settings.scissorsPaperWearPercent, 0.1f, 35f),
                LeatherWearPercent: Math.Clamp(settings.scissorsLeatherWearPercent, 0.1f, 50f),
                CarcassWearPerHourPercent: Math.Clamp(settings.scissorsCarcassWearPerHourPercent, 1f, 150f));
        }
    }

    /// <summary>
    /// Pure domain balance calculations for Household Scissors, Improvised Scissor Knife,
    /// and Pencil map-surveying durability wear.
    /// </summary>
    public static class ScissorsLogic
    {
        public const float ClothWearPercent = 1.0f;
        public const float CardboardOrPaperWearPercent = 2.5f;
        public const float LeatherWearPercent = 4.0f;

        /// <summary>Time multiplier penalty when attempting to harvest a carcass with household scissors.</summary>
        public const float CarcassHarvestTimePenaltyMultiplier = 3.0f;

        /// <summary>Condition loss per hour when attempting to harvest a carcass with household scissors.</summary>
        public const float CarcassHarvestWearPerHourPercent = 40.0f;

        /// <summary>Struggle damage multiplier of the improvised scissor knife (weaker than all vanilla knives).</summary>
        public const float ScissorKnifeStruggleDamageMultiplier = 0.75f;

        /// <summary>
        /// Determines whether a world <c>BreakDown</c> object (e.g. curtains, pillows, towels) can be cut with scissors
        /// based on its yielded prefab names. Rejects any object yielding wood or metal.
        /// </summary>
        public static bool CanBreakDownWorldObject(IReadOnlyList<string> yieldGearNames)
        {
            if (yieldGearNames == null || yieldGearNames.Count == 0)
            {
                return false;
            }

            bool hasCloth = false;
            foreach (string raw in yieldGearNames)
            {
                string name = GearNames.Normalize(raw);
                if (string.IsNullOrEmpty(name))
                {
                    continue;
                }

                if (IsWoodOrMetalMaterial(name))
                {
                    return false;
                }

                if (GearNames.EqualsGear(name, GearNames.VanillaCloth))
                {
                    hasCloth = true;
                }
            }

            return hasCloth;
        }

        /// <summary>
        /// Classifies an inventory item being harvested (<c>Panel_Harvest</c>) by its item name and harvest yields.
        /// Scissors never accelerate disassembling themselves, blades, or metal/wood gear.
        /// </summary>
        public static ScissorsMaterialKind ClassifyInventoryHarvestTarget(
            string? targetGearName,
            IReadOnlyList<string> yieldGearNames)
        {
            string target = GearNames.Normalize(targetGearName);
            if (string.IsNullOrEmpty(target) ||
                GearNames.IsScissors(target) ||
                GearNames.EqualsGear(target, GearNames.ScissorBlade) ||
                GearNames.IsScissorKnife(target))
            {
                return ScissorsMaterialKind.Unsupported;
            }

            if (yieldGearNames == null || yieldGearNames.Count == 0)
            {
                return ScissorsMaterialKind.Unsupported;
            }

            bool hasLeather = false;
            bool hasPaper = false;
            bool hasCloth = false;

            foreach (string raw in yieldGearNames)
            {
                string y = GearNames.Normalize(raw);
                if (string.IsNullOrEmpty(y))
                {
                    continue;
                }

                if (IsWoodOrMetalMaterial(y))
                {
                    return ScissorsMaterialKind.Unsupported;
                }

                if (GearNames.EqualsGear(y, GearNames.VanillaLeatherDried) ||
                    y.Contains("Leather", StringComparison.OrdinalIgnoreCase) ||
                    y.Contains("Hide", StringComparison.OrdinalIgnoreCase) ||
                    y.Contains("Pelt", StringComparison.OrdinalIgnoreCase))
                {
                    hasLeather = true;
                }
                else if (GearNames.EqualsGear(y, GearNames.VanillaPaperStack) ||
                         y.Contains("Newsprint", StringComparison.OrdinalIgnoreCase) ||
                         y.Contains("Paper", StringComparison.OrdinalIgnoreCase))
                {
                    hasPaper = true;
                }
                else if (GearNames.EqualsGear(y, GearNames.VanillaCloth) ||
                         GearNames.EqualsGear(y, GearNames.VanillaHeavyBandage))
                {
                    hasCloth = true;
                }
            }

            if (hasLeather)
            {
                return ScissorsMaterialKind.ToughLeather;
            }
            if (hasPaper || target.Contains("Book", StringComparison.OrdinalIgnoreCase))
            {
                return ScissorsMaterialKind.PaperOrCardboard;
            }
            if (hasCloth)
            {
                return ScissorsMaterialKind.SoftCloth;
            }

            return ScissorsMaterialKind.Unsupported;
        }

        /// <summary>
        /// Evaluates whether harvesting an inventory item (such as <c>GEAR_Cloth</c> into
        /// <c>GEAR_HeavyBandage</c> inside <c>Panel_Inventory_Examine</c>) grants extra bonus
        /// bandages when usable scissors are carried.
        /// </summary>
        public static bool TryEvaluateClothBandageHarvestBonus(
            string? targetGearName,
            IReadOnlyList<string> yieldGearNames,
            int baseBandageYieldCount,
            ScissorsBandageMode bandageMode,
            out int extraBandageCount)
        {
            extraBandageCount = 0;
            if (!GearNames.EqualsGear(targetGearName, GearNames.VanillaCloth) ||
                yieldGearNames == null ||
                yieldGearNames.Count == 0)
            {
                return false;
            }

            bool yieldsBandages = false;
            for (int i = 0; i < yieldGearNames.Count; i++)
            {
                if (GearNames.EqualsGear(yieldGearNames[i], GearNames.VanillaHeavyBandage))
                {
                    yieldsBandages = true;
                    break;
                }
            }

            if (!yieldsBandages)
            {
                return false;
            }

            if (bandageMode == ScissorsBandageMode.ThreeBandagesAndFast && baseBandageYieldCount == 2)
            {
                extraBandageCount = 1;
            }

            return true;
        }

        /// <summary>
        /// Computes accelerated duration in minutes after applying the configured scissors speed bonus percentage.
        /// </summary>
        public static int ComputeAcceleratedMinutes(int baseMinutes, float speedBonusPercent, int minMinutes = 1)
        {
            if (baseMinutes <= minMinutes)
            {
                return Math.Max(1, baseMinutes);
            }

            float clampedBonus = Math.Clamp(speedBonusPercent, 0f, 80f) / 100f;
            int reduced = (int)MathF.Round(baseMinutes * (1f - clampedBonus));
            return Math.Max(minMinutes, reduced);
        }

        /// <summary>
        /// Computes accelerated world <c>BreakDown</c> duration in hours when cutting curtains, pillows, or towels.
        /// </summary>
        public static float ComputeAcceleratedBreakDownHours(float baseHours, float speedBonusPercent)
        {
            if (baseHours <= 0f)
            {
                return 0f;
            }

            float clampedBonus = Math.Clamp(speedBonusPercent, 0f, 80f) / 100f;
            return MathF.Max(0.02f, baseHours * (1f - clampedBonus));
        }

        /// <summary>
        /// Returns durability wear percentage inflicted on scissors for a given material kind and unit count
        /// using factory defaults.
        /// </summary>
        public static float GetWearForMaterial(ScissorsMaterialKind material, int units = 1) =>
            GetWearForMaterial(material, units, ScissorsWearProfile.Default);

        /// <summary>
        /// Returns durability wear percentage inflicted on scissors for a given material kind and unit count
        /// using the configured <see cref="ScissorsWearProfile"/>.
        /// </summary>
        public static float GetWearForMaterial(
            ScissorsMaterialKind material,
            int units,
            in ScissorsWearProfile wearProfile)
        {
            int count = Math.Max(1, units);
            float perUnit = material switch
            {
                ScissorsMaterialKind.SoftCloth => wearProfile.ClothWearPercent,
                ScissorsMaterialKind.PaperOrCardboard => wearProfile.PaperWearPercent,
                ScissorsMaterialKind.ToughLeather => wearProfile.LeatherWearPercent,
                _ => 0f
            };
            return perUnit * count;
        }

        /// <summary>
        /// Checks whether a clothing repair action uses sewing tools (<c>GEAR_SewingKit</c> or <c>GEAR_HookAndLine</c>)
        /// and resolves the highest-wear material involved in the repair.
        /// </summary>
        public static bool TryEvaluateClothingRepairBonus(
            string? selectedRepairToolName,
            IReadOnlyList<string> requiredMaterialNames,
            out ScissorsMaterialKind dominantMaterial)
        {
            dominantMaterial = ScissorsMaterialKind.Unsupported;
            string tool = GearNames.Normalize(selectedRepairToolName);

            bool isSewingTool =
                GearNames.EqualsGear(tool, GearNames.VanillaSewingKit) ||
                GearNames.EqualsGear(tool, GearNames.VanillaHookAndLine);

            if (!isSewingTool)
            {
                return false;
            }

            dominantMaterial = ScissorsMaterialKind.SoftCloth;
            if (requiredMaterialNames != null)
            {
                foreach (string mat in requiredMaterialNames)
                {
                    string n = GearNames.Normalize(mat);
                    if (GearNames.EqualsGear(n, GearNames.VanillaLeatherDried) ||
                        n.Contains("Leather", StringComparison.OrdinalIgnoreCase))
                    {
                        dominantMaterial = ScissorsMaterialKind.ToughLeather;
                        break;
                    }
                }
            }

            return true;
        }

        /// <summary>
        /// Evaluates whether a crafting blueprint qualifies for the scissors speed bonus (and optional 3-bandage yield).
        /// </summary>
        public static bool TryEvaluateBlueprintBonus(
            string? craftedResultGearName,
            int baseCraftedCount,
            IReadOnlyList<string> requiredGearNames,
            ScissorsBandageMode bandageMode,
            out ScissorsMaterialKind dominantMaterial,
            out int extraBandageCount)
        {
            dominantMaterial = ScissorsMaterialKind.Unsupported;
            extraBandageCount = 0;

            string result = GearNames.Normalize(craftedResultGearName);
            if (string.IsNullOrEmpty(result) || IsWoodOrMetalMaterial(result) || GearNames.IsScissorKnife(result))
            {
                return false;
            }

            // Bandage crafting from Cloth: faster cutting + optional 3 bandages instead of 2!
            if (GearNames.EqualsGear(result, GearNames.VanillaHeavyBandage))
            {
                bool usesCloth = requiredGearNames != null &&
                                 requiredGearNames.Any(static g => GearNames.EqualsGear(g, GearNames.VanillaCloth));
                if (usesCloth)
                {
                    dominantMaterial = ScissorsMaterialKind.SoftCloth;
                    if (bandageMode == ScissorsBandageMode.ThreeBandagesAndFast && baseCraftedCount == 2)
                    {
                        extraBandageCount = 1; // 2 vanilla + 1 bonus = 3 bandages per cloth
                    }
                    return true;
                }
            }

            if (requiredGearNames == null || requiredGearNames.Count == 0)
            {
                return false;
            }

            bool hasCloth = false;
            bool hasThinLeather = false;
            bool hasPaper = false;

            foreach (string req in requiredGearNames)
            {
                string n = GearNames.Normalize(req);
                if (string.IsNullOrEmpty(n))
                {
                    continue;
                }

                // Exclude heavy animal pelts/hides (bear/moose/wolf/deer coats) and metal/woodsmithing
                if (IsWoodOrMetalMaterial(n) ||
                    n.Contains("Pelt", StringComparison.OrdinalIgnoreCase) ||
                    n.Contains("Hide", StringComparison.OrdinalIgnoreCase) ||
                    n.Contains("Gut", StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                if (GearNames.EqualsGear(n, GearNames.VanillaLeatherDried))
                {
                    hasThinLeather = true;
                }
                else if (GearNames.EqualsGear(n, GearNames.VanillaPaperStack))
                {
                    hasPaper = true;
                }
                else if (GearNames.EqualsGear(n, GearNames.VanillaCloth))
                {
                    hasCloth = true;
                }
            }

            if (hasThinLeather)
            {
                dominantMaterial = ScissorsMaterialKind.ToughLeather;
                return true;
            }
            if (hasPaper)
            {
                dominantMaterial = ScissorsMaterialKind.PaperOrCardboard;
                return true;
            }
            if (hasCloth)
            {
                dominantMaterial = ScissorsMaterialKind.SoftCloth;
                return true;
            }

            return false;
        }

        /// <summary>
        /// Computes penalized carcass-harvesting duration and durability loss when using household scissors.
        /// </summary>
        public static (float PenalizedMinutes, float ConditionLossPercent) ComputeCarcassHarvestPenalty(
            float baseMinutes,
            float wearPerHourPercent = CarcassHarvestWearPerHourPercent)
        {
            float mins = MathF.Max(1f, baseMinutes) * CarcassHarvestTimePenaltyMultiplier;
            float wearRate = Math.Clamp(wearPerHourPercent, 1f, 150f);
            float wear = (mins / 60f) * wearRate;
            return (MathF.Round(mins, 1), MathF.Round(wear, 2));
        }

        /// <summary>
        /// Scales an Improvised Scissor Knife HP degradation step by the configured wear multiplier percentage.
        /// </summary>
        public static float ScaleScissorKnifeWear(float baseHpLoss, float wearMultiplierPercent)
        {
            if (baseHpLoss <= 0f)
            {
                return 0f;
            }

            float scale = Math.Clamp(wearMultiplierPercent, 5f, 500f) / 100f;
            return baseHpLoss * scale;
        }

        /// <summary>
        /// Computes remaining condition percentage after using a pencil to survey the local map.
        /// </summary>
        public static (float RemainingPercent, bool IsDepleted) ApplyPencilSurveyWear(
            float currentConditionPercent,
            float lossPerSurveyPercent)
        {
            float loss = Math.Clamp(lossPerSurveyPercent, 0.5f, 100f);
            float remaining = MathF.Max(0f, currentConditionPercent - loss);
            return (MathF.Round(remaining, 2), remaining <= 0.01f);
        }

        private static bool IsWoodOrMetalMaterial(string normalizedGearName)
        {
            return normalizedGearName.Contains("Wood", StringComparison.OrdinalIgnoreCase)
                || normalizedGearName.Contains("Stick", StringComparison.OrdinalIgnoreCase)
                || normalizedGearName.Contains("ScrapMetal", StringComparison.OrdinalIgnoreCase)
                || normalizedGearName.Contains("ScrapLead", StringComparison.OrdinalIgnoreCase)
                || normalizedGearName.Contains("Metal", StringComparison.OrdinalIgnoreCase)
                || normalizedGearName.Contains("Cedar", StringComparison.OrdinalIgnoreCase)
                || normalizedGearName.Contains("Fir", StringComparison.OrdinalIgnoreCase)
                || normalizedGearName.Contains("Coal", StringComparison.OrdinalIgnoreCase);
        }
    }
}
