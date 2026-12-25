using StationeryPack.Data;
using StationeryPack.Patches;

namespace StationeryPack.Core
{
    /// <summary>
    /// Places loose stationery and scissors onto desk and table surfaces once per indoor scene
    /// per save slot, respecting configured difficulty spawn chances and raycasting to prevent clipping.
    /// </summary>
    internal static class TabletopSpawnHelper
    {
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
            "_NAV"
        };

        public static void TrySpawnInScene(string? sceneName, StationerySaveManager? saveManager)
        {
            if (string.IsNullOrWhiteSpace(sceneName) || saveManager == null || IsAdditiveSubScene(sceneName))
            {
                return;
            }

            int maxItems = TabletopSpawnRules.GetMaxItemsForScene(sceneName);
            if (maxItems <= 0)
            {
                return;
            }

            try
            {
                if (GameManager.IsMainMenuActive() || GameManager.IsOutDoorsScene(sceneName))
                {
                    return;
                }

                SaveGamePatches.SyncActiveSlotIfAvailable();
                if (string.IsNullOrWhiteSpace(SaveGameSystem.m_CurrentSaveName))
                {
                    return;
                }

                // Check spawn chance and visited status BEFORE scanning scene colliders or marking the scene spawned,
                // so a temporary 0% setting never permanently locks out future visits and revisits skip collider scans.
                float spawnChance = ResolveCurrentSpawnChancePercent();
                if (spawnChance <= 0f || saveManager.IsSceneTabletopSpawned(sceneName))
                {
                    return;
                }

                List<Collider> candidateDesks = FindDeskColliders();
                if (candidateDesks.Count == 0)
                {
                    return;
                }

                if (!saveManager.TryMarkSceneTabletopSpawned(sceneName))
                {
                    return;
                }

                var rng = new System.Random(ComputeDeterministicSeed(saveManager.ActiveSlot, sceneName));
                Shuffle(candidateDesks, rng);

                int spawnedCount = 0;
                for (int i = 0; i < candidateDesks.Count && spawnedCount < maxItems; i++)
                {
                    if (!TabletopSpawnRules.RollChance(spawnChance, rng.NextDouble()))
                    {
                        continue;
                    }

                    if (!TryFindClearSurfacePoint(candidateDesks[i], rng, out Vector3 point, out Vector3 normal))
                    {
                        continue;
                    }

                    string gearName = TabletopSpawnRules.PickWeightedItem(rng.NextDouble());
                    if (TryInstantiateOnSurface(gearName, point, normal, rng))
                    {
                        spawnedCount++;
                    }
                }

                if (spawnedCount > 0)
                {
                    ModMain.Log?.Msg($"Placed {spawnedCount} tabletop stationery item(s) in '{sceneName}' ({spawnChance:0}% chance).");
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"[{BuildInfo.Name}] Tabletop spawn failed in '{sceneName}': {ex.Message}");
            }
        }

        private static bool IsAdditiveSubScene(string sceneName)
        {
            foreach (string suffix in AdditiveSubSceneSuffixes)
            {
                if (sceneName.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        internal static SpawnDifficultyTier ResolveCurrentDifficultyTier()
        {
            string modeName = "Voyageur";
            try
            {
                modeName = ExperienceModeManager.GetCurrentExperienceModeType().ToString();
            }
            catch
            {
                // Default to Voyager expectation if mode manager is unavailable
            }

            return TabletopSpawnRules.MapExperienceMode(modeName);
        }

        private static float ResolveCurrentSpawnChancePercent()
        {
            SpawnDifficultyTier tier = ResolveCurrentDifficultyTier();
            Settings.Settings cfg = Settings.Settings.Instance;
            return TabletopSpawnRules.GetSpawnChancePercent(
                tier,
                cfg.pilgrimSpawnExpectation,
                cfg.voyagerSpawnExpectation,
                cfg.stalkerSpawnExpectation,
                cfg.interloperSpawnExpectation);
        }

        private static List<Collider> FindDeskColliders()
        {
            var desks = new List<Collider>();
            Collider[]? allColliders = UnityEngine.Object.FindObjectsOfType<Collider>();
            if (allColliders == null)
            {
                return desks;
            }

            for (int i = 0; i < allColliders.Length; i++)
            {
                Collider? col = allColliders[i];
                if (col == null || !col.enabled || col.isTrigger || !col.gameObject.activeInHierarchy)
                {
                    continue;
                }

                string objName = col.gameObject.name;
                string? parentName = col.transform.parent != null ? col.transform.parent.name : null;
                if (!TabletopSpawnRules.IsDeskSurfaceName(objName) &&
                    !TabletopSpawnRules.IsDeskSurfaceName(parentName))
                {
                    continue;
                }

                Bounds bounds = col.bounds;
                float heightAboveFloor = MeasureHeightAboveFloor(bounds);
                if (TabletopSpawnRules.IsPlausibleDeskFootprint(bounds.size.x, bounds.size.z, heightAboveFloor))
                {
                    desks.Add(col);
                }
            }

            return desks;
        }

        private static float MeasureHeightAboveFloor(Bounds bounds)
        {
            Vector3 probeOrigin = new(bounds.center.x, bounds.min.y + 0.05f, bounds.center.z);
            if (Physics.Raycast(probeOrigin, Vector3.down, out RaycastHit floorHit, 2.5f))
            {
                return bounds.max.y - floorHit.point.y;
            }

            // Fallback to collider vertical height when floor sits directly under bounds.min.y
            return bounds.size.y;
        }

        private static bool TryFindClearSurfacePoint(Collider desk, System.Random rng, out Vector3 point, out Vector3 normal)
        {
            Bounds bounds = desk.bounds;
            float spanX = bounds.size.x * 0.30f;
            float spanZ = bounds.size.z * 0.30f;

            for (int attempt = 0; attempt < 5; attempt++)
            {
                float x = bounds.center.x + (float)(rng.NextDouble() * 2.0 - 1.0) * spanX;
                float z = bounds.center.z + (float)(rng.NextDouble() * 2.0 - 1.0) * spanZ;
                Vector3 rayStart = new(x, bounds.max.y + 0.35f, z);

                if (!Physics.Raycast(rayStart, Vector3.down, out RaycastHit hit, 0.65f))
                {
                    continue;
                }

                if (hit.collider != desk || hit.normal.y < 0.90f)
                {
                    continue;
                }

                // Avoid clipping into lamps, computers, papers, or other props resting on the surface
                if (Physics.CheckSphere(hit.point + Vector3.up * 0.08f, 0.055f))
                {
                    continue;
                }

                point = hit.point;
                normal = hit.normal;
                return true;
            }

            point = Vector3.zero;
            normal = Vector3.up;
            return false;
        }

        private static bool TryInstantiateOnSurface(string gearName, Vector3 surfacePoint, Vector3 surfaceNormal, System.Random rng)
        {
            GearItem? spawned = GearItem.InstantiateGearItem(gearName);
            if (spawned == null)
            {
                return false;
            }

            float yaw = (float)(rng.NextDouble() * 360.0);
            Quaternion alignToSurface = Quaternion.FromToRotation(Vector3.up, surfaceNormal);
            spawned.transform.position = surfacePoint + surfaceNormal * 0.008f;
            spawned.transform.rotation = alignToSurface * Quaternion.Euler(0f, yaw, 0f);

            SpawnDifficultyTier difficulty = ResolveCurrentDifficultyTier();
            float normalizedCondition = StationeryConditionRoller.RollNormalizedCondition(
                gearName,
                difficulty,
                rng.NextDouble(),
                rng.NextDouble(),
                out _);
            SpawnConditionPatches.RegisterPreRolledCondition(spawned.m_InstanceID, normalizedCondition);
            SpawnConditionPatches.ApplyNormalizedSpawnCondition(spawned, normalizedCondition);
            return true;
        }

        private static int ComputeDeterministicSeed(string saveSlot, string sceneName)
        {
            unchecked
            {
                int hash = 17;
                foreach (char ch in saveSlot)
                {
                    hash = hash * 31 + char.ToUpperInvariant(ch);
                }
                foreach (char ch in sceneName)
                {
                    hash = hash * 31 + char.ToUpperInvariant(ch);
                }
                return hash;
            }
        }

        private static void Shuffle<T>(List<T> items, System.Random rng)
        {
            for (int i = items.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (items[i], items[j]) = (items[j], items[i]);
            }
        }
    }
}
