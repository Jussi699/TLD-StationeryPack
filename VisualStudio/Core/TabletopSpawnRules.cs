namespace StationeryPack.Core
{
    /// <summary>
    /// Difficulty buckets used for tabletop stationery spawn expectations.
    /// </summary>
    public enum SpawnDifficultyTier
    {
        Pilgrim = 0,
        Voyager = 1,
        Stalker = 2,
        Interloper = 3
    }

    /// <summary>
    /// Pure rules for one-time tabletop stationery placement in key indoor scenes:
    /// scene whitelist, difficulty chance mapping, weighted item picks, and desk-surface name filters.
    /// </summary>
    public static class TabletopSpawnRules
    {
        private static readonly (string Prefix, int MaxItems)[] SceneRules =
        {
            ("CampOffice", 2),
            ("DamTrailer", 1),
            ("Dam", 2),
            ("RadioControlHut", 1),
            ("LakeCabin", 1),
            ("TrapperCabin", 1),
            ("BankA", 2),
            ("PostOffice", 2),
            ("MiltonHouse", 1),
            ("GreyMothersHouse", 1),
            ("QuonsetGasStation", 2),
            ("CoastalHouse", 1),
            ("FishingCabin", 1),
            ("FarmHouse", 1),
            ("CommunityHall", 2),
            ("Airfield", 2),
            ("MaintenanceShed", 1)
        };

        private static readonly (string Gear, int Weight)[] ItemWeights =
        {
            (GearNames.PenBlue, 16),
            (GearNames.PenBlack, 16),
            (GearNames.PenRed, 8),
            (GearNames.PenGreen, 6),
            (GearNames.PenMulti, 2),
            (GearNames.PencilEraser, 14),
            (GearNames.Pencil, 14),
            (GearNames.EraserDual, 9),
            (GearNames.EraserSand, 6),
            (GearNames.Scissors, 9)
        };

        private static readonly string[] DeskKeywords = { "desk", "table", "counter", "workbench" };

        private static readonly string[] ExcludedKeywords =
        {
            "chair", "lamp", "leg", "cloth", "drawer", "stool", "bench_seat", "picnic", "trigger", "collider_floor"
        };

        private static readonly string[] AdditiveSubSceneSuffixes =
        {
            "_SANDBOX",
            "_WILDLIFE",
            "_DLC01",
            "_VFX",
            "_AUDIO",
            "_LIGHTING",
            "_SHADOW",
            "_TRIGGERS",
            "_NAV",
            "_STREAM",
            "_TERRAIN",
            "_PROPS",
            "_STORY"
        };

        public static int GetMaxItemsForScene(string? sceneName)
        {
            if (string.IsNullOrWhiteSpace(sceneName) || IsAdditiveSubScene(sceneName))
            {
                return 0;
            }

            foreach ((string prefix, int maxItems) in SceneRules)
            {
                if (sceneName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    return maxItems;
                }
            }

            return 0;
        }

        public static bool IsTabletopScene(string? sceneName) => GetMaxItemsForScene(sceneName) > 0;

        public static bool IsAdditiveSubScene(string? sceneName)
        {
            if (string.IsNullOrWhiteSpace(sceneName))
            {
                return false;
            }

            string trimmed = sceneName.Trim();
            if (trimmed.Contains("_STREAM", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            foreach (string suffix in AdditiveSubSceneSuffixes)
            {
                if (trimmed.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        public static bool IsMainMenuScene(string? sceneName) =>
            !string.IsNullOrWhiteSpace(sceneName) &&
            sceneName.Contains("MainMenu", StringComparison.OrdinalIgnoreCase);

        public static bool IsBootstrapOrTransitScene(string? sceneName)
        {
            if (string.IsNullOrWhiteSpace(sceneName))
            {
                return true;
            }

            string trimmed = sceneName.Trim();
            return trimmed.Equals("Empty", StringComparison.OrdinalIgnoreCase) ||
                   trimmed.Equals("Boot", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Determines whether unloading <paramref name="unloadedSceneName"/> represents leaving the primary
        /// gameplay scene (requiring <c>IsSceneTransitioning = true</c> and closing the notebook overlay),
        /// rather than an additive or streaming sub-scene unloading mid-gameplay while the master scene stays loaded.
        /// </summary>
        public static bool ShouldBeginPrimarySceneTransitionOnUnload(
            string? unloadedSceneName,
            string? currentActiveSceneName,
            bool isCurrentActiveSceneStillLoaded,
            bool isLoadingTransitionActive = false)
        {
            if (string.IsNullOrWhiteSpace(unloadedSceneName) ||
                IsMainMenuScene(unloadedSceneName) ||
                IsBootstrapOrTransitScene(unloadedSceneName) ||
                IsAdditiveSubScene(unloadedSceneName))
            {
                return false;
            }

            if (!string.IsNullOrWhiteSpace(currentActiveSceneName) &&
                !IsMainMenuScene(currentActiveSceneName) &&
                !IsBootstrapOrTransitScene(currentActiveSceneName) &&
                !string.Equals(unloadedSceneName, currentActiveSceneName, StringComparison.OrdinalIgnoreCase))
            {
                if (unloadedSceneName.StartsWith(currentActiveSceneName + "_", StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                if (isCurrentActiveSceneStillLoaded && !isLoadingTransitionActive)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Determines whether initializing <paramref name="initializedSceneName"/> completes a primary scene
        /// transition (ignoring intermediate <c>Boot</c>/<c>Empty</c> transit scenes and additive sub-scenes).
        /// </summary>
        public static bool ShouldClearSceneTransitionOnInitialize(string? initializedSceneName)
        {
            if (string.IsNullOrWhiteSpace(initializedSceneName) ||
                IsBootstrapOrTransitScene(initializedSceneName) ||
                IsAdditiveSubScene(initializedSceneName))
            {
                return false;
            }

            return true;
        }

        /// <summary>
        /// Maps a TLD <c>ExperienceModeType</c> name to a spawn tier; custom and story modes use Voyager,
        /// harsh challenges and Misery share Interloper odds.
        /// </summary>
        public static SpawnDifficultyTier MapExperienceMode(string? modeName)
        {
            string mode = modeName ?? string.Empty;
            if (mode.Equals("Pilgrim", StringComparison.OrdinalIgnoreCase))
            {
                return SpawnDifficultyTier.Pilgrim;
            }
            if (mode.Equals("Stalker", StringComparison.OrdinalIgnoreCase))
            {
                return SpawnDifficultyTier.Stalker;
            }
            if (mode.Equals("Interloper", StringComparison.OrdinalIgnoreCase) ||
                mode.Equals("Misery", StringComparison.OrdinalIgnoreCase) ||
                mode.Equals("ChallengeDeadManWalking", StringComparison.OrdinalIgnoreCase) ||
                mode.Equals("ChallengeNowhereToHide", StringComparison.OrdinalIgnoreCase))
            {
                return SpawnDifficultyTier.Interloper;
            }

            return SpawnDifficultyTier.Voyager;
        }

        public static float GetSpawnChancePercent(
            SpawnDifficultyTier tier,
            float pilgrim,
            float voyager,
            float stalker,
            float interloper)
        {
            float value = tier switch
            {
                SpawnDifficultyTier.Pilgrim => pilgrim,
                SpawnDifficultyTier.Stalker => stalker,
                SpawnDifficultyTier.Interloper => interloper,
                _ => voyager
            };
            return Math.Clamp(value, 0f, 100f);
        }

        public static bool RollChance(float chancePercent, double roll01) =>
            chancePercent > 0f && roll01 * 100.0 < chancePercent;

        /// <summary>
        /// Picks a stationery prefab name from the weighted table using a uniform roll in [0, 1).
        /// </summary>
        public static string PickWeightedItem(double roll01)
        {
            int total = 0;
            foreach ((_, int weight) in ItemWeights)
            {
                total += weight;
            }

            double target = Math.Clamp(roll01, 0.0, 0.999999) * total;
            int cumulative = 0;
            foreach ((string gear, int weight) in ItemWeights)
            {
                cumulative += weight;
                if (target < cumulative)
                {
                    return gear;
                }
            }

            return ItemWeights[^1].Gear;
        }

        public static bool IsDeskSurfaceName(string? objectName)
        {
            if (string.IsNullOrWhiteSpace(objectName))
            {
                return false;
            }

            string lower = objectName.ToLowerInvariant();
            foreach (string excluded in ExcludedKeywords)
            {
                if (lower.Contains(excluded, StringComparison.Ordinal))
                {
                    return false;
                }
            }

            foreach (string keyword in DeskKeywords)
            {
                if (lower.Contains(keyword, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Accepts surfaces with a realistic desk/table footprint (0.4–3.5 m wide/deep) and top height (0.5–1.3 m above floor).
        /// </summary>
        public static bool IsPlausibleDeskFootprint(float width, float depth, float heightAboveFloor)
        {
            return width is >= 0.4f and <= 3.5f &&
                   depth is >= 0.4f and <= 3.5f &&
                   heightAboveFloor is >= 0.5f and <= 1.3f;
        }
    }
}
