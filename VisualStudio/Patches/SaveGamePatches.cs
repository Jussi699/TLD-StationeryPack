namespace StationeryPack.Patches
{
    /// <summary>
    /// Synchronizes <see cref="Data.StationerySaveManager"/> lifecycle with TLD save-slot creation,
    /// Main Menu save loading, disk save commits (<c>WriteSlotToDisk</c> / <c>SaveGame</c>),
    /// Main Menu exit rollbacks, and slot deletion — without wiping in-memory state during door or
    /// region scene transitions.
    /// </summary>
    internal static class SaveGamePatches
    {
        internal static bool IsTransientSlotName(string? slotName)
        {
            if (string.IsNullOrWhiteSpace(slotName))
            {
                return true;
            }

            try
            {
                string? autosave = SaveGameSlots.AUTOSAVE_SLOT_NAME;
                if (!string.IsNullOrEmpty(autosave) &&
                    string.Equals(slotName, autosave, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                string? quicksavePrefix = SaveGameSlots.QUICKSAVE_SLOT_PREFIX;
                if (!string.IsNullOrEmpty(quicksavePrefix) &&
                    slotName.StartsWith(quicksavePrefix, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            catch
            {
                if (string.Equals(slotName, "autosave", StringComparison.OrdinalIgnoreCase) ||
                    slotName.StartsWith("quicksave", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        internal static void SyncActiveSlotIfAvailable()
        {
            if (ModMain.SaveMgr == null || ModMain.SaveMgr.HasBoundSaveSlot)
            {
                return;
            }

            try
            {
                string? current = SaveGameSystem.m_CurrentSaveName;
                if (!IsTransientSlotName(current))
                {
                    ModMain.SaveMgr.EnsureActiveSlotForSave(current);
                }
            }
            catch
            {
                // Ignore before SaveGameSystem static initialization
            }
        }

        private static void HandleExplicitSlotLoadFromDisk(string? slotName)
        {
            if (IsTransientSlotName(slotName) || ModMain.SaveMgr == null)
            {
                return;
            }

            try
            {
                if (ModMain.Overlay is { IsOpen: true })
                {
                    ModMain.Overlay.Close();
                }

                ModMain.SaveMgr.LoadSlotFromDisk(slotName);
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"[{BuildInfo.Name}] LoadSaveGameSlot hook error: {ex.Message}");
            }
        }

        private static MethodInfo? FindStaticStringMethod(Type type, string methodName) =>
            type.GetMethod(
                methodName,
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static,
                binder: null,
                types: new[] { typeof(string) },
                modifiers: null);

        [HarmonyPatch(typeof(SaveGameSlots), nameof(SaveGameSlots.CreateSlot),
            new[] { typeof(string), typeof(SaveSlotType), typeof(uint), typeof(Episode) })]
        internal static class SaveGameSlots_CreateSlot_Patch
        {
            public static void Prefix(string __0)
            {
                if (IsTransientSlotName(__0) || ModMain.SaveMgr == null)
                {
                    return;
                }

                try
                {
                    if (ModMain.Overlay is { IsOpen: true })
                    {
                        ModMain.Overlay.Close();
                    }

                    string sanitized = Data.StationerySaveManager.SanitizeSlotName(__0);
                    if (!ModMain.SaveMgr.HasBoundSaveSlot ||
                        string.Equals(ModMain.SaveMgr.ActiveSlot, sanitized, StringComparison.Ordinal))
                    {
                        ModMain.SaveMgr.EnsureActiveSlotForSave(__0);
                    }
                    else
                    {
                        ModMain.SaveMgr.LoadSlotFromDisk(__0);
                    }
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[{BuildInfo.Name}] CreateSlot hook error: {ex.Message}");
                }
            }
        }

        [HarmonyPatch(typeof(SaveGameSystem), nameof(SaveGameSystem.GenerateNewSaveName))]
        internal static class SaveGameSystem_GenerateNewSaveName_Patch
        {
            public static void Postfix() => SyncActiveSlotIfAvailable();
        }

        [HarmonyPatch(typeof(GameManager), nameof(GameManager.LoadSaveGameSlot),
            new[] { typeof(string), typeof(int) })]
        internal static class GameManager_LoadSaveGameSlot_ByName_Patch
        {
            public static void Prefix(string __0) => HandleExplicitSlotLoadFromDisk(__0);
        }

        [HarmonyPatch(typeof(GameManager), nameof(GameManager.LoadSaveGameSlot),
            new[] { typeof(SaveSlotInfo) })]
        internal static class GameManager_LoadSaveGameSlot_ByInfo_Patch
        {
            public static void Prefix(SaveSlotInfo? __0) =>
                HandleExplicitSlotLoadFromDisk(__0?.m_SaveSlotName);
        }

        [HarmonyPatch]
        internal static class SaveGameSlots_WriteSlotToDisk_Patch
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                foreach (MethodInfo m in typeof(SaveGameSlots).GetMethods(
                             BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static))
                {
                    if (m.Name == nameof(SaveGameSlots.WriteSlotToDisk))
                    {
                        yield return m;
                    }
                }
            }

            public static void Postfix()
            {
                if (ModMain.SaveMgr == null)
                {
                    return;
                }

                try
                {
                    if (!ModMain.SaveMgr.HasBoundSaveSlot)
                    {
                        SyncActiveSlotIfAvailable();
                    }

                    if (ModMain.SaveMgr.HasBoundSaveSlot)
                    {
                        ModMain.SaveMgr.CommitActiveSlot();
                    }
                }
                catch (Exception ex)
                {
                    MelonLogger.Error($"[{BuildInfo.Name}] WriteSlotToDisk commit hook error: {ex.Message}");
                }
            }
        }

        [HarmonyPatch]
        internal static class SaveGameSystem_SaveGame_Patch
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                foreach (MethodInfo m in typeof(SaveGameSystem).GetMethods(BindingFlags.Public | BindingFlags.Static))
                {
                    if (m.Name != nameof(SaveGameSystem.SaveGame))
                    {
                        continue;
                    }

                    ParameterInfo[] ps = m.GetParameters();
                    if (ps.Length == 0 || ps[0].ParameterType == typeof(string))
                    {
                        yield return m;
                    }
                }
            }

            public static void Postfix(object?[]? __args)
            {
                if (ModMain.SaveMgr == null)
                {
                    return;
                }

                try
                {
                    string? slotName = null;
                    if (__args is { Length: > 0 } && __args[0] is string argSlot && !string.IsNullOrWhiteSpace(argSlot))
                    {
                        slotName = argSlot;
                    }
                    else
                    {
                        slotName = SaveGameSystem.m_CurrentSaveName;
                    }

                    if (!IsTransientSlotName(slotName))
                    {
                        ModMain.SaveMgr.EnsureActiveSlotForSave(slotName);
                    }

                    if (ModMain.SaveMgr.HasBoundSaveSlot)
                    {
                        ModMain.SaveMgr.CommitActiveSlot();
                    }
                }
                catch (Exception ex)
                {
                    MelonLogger.Error($"[{BuildInfo.Name}] SaveGame commit hook error: {ex.Message}");
                }
            }
        }

        [HarmonyPatch]
        internal static class GameManager_ExitToMainMenu_Patch
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                string[] menuMethodNames =
                {
                    nameof(GameManager.DoExitToMainMenu),
                    nameof(GameManager.LoadMainMenu),
                    "AsyncLoadMainMenu"
                };

                foreach (string methodName in menuMethodNames)
                {
                    MethodInfo? method = typeof(GameManager).GetMethod(
                        methodName,
                        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static,
                        binder: null,
                        types: Type.EmptyTypes,
                        modifiers: null);
                    if (method != null)
                    {
                        yield return method;
                    }
                }
            }

            public static void Postfix()
            {
                try
                {
                    if (ModMain.Overlay is { IsOpen: true })
                    {
                        ModMain.Overlay.Close();
                    }

                    ModMain.SaveMgr?.CloseActiveSlot();
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[{BuildInfo.Name}] ExitToMainMenu hook error: {ex.Message}");
                }
            }
        }

        [HarmonyPatch]
        internal static class SaveGameSystem_DeleteSlot_Patch
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                MethodBase?[] candidates =
                {
                    FindStaticStringMethod(typeof(SaveGameSystem), nameof(SaveGameSystem.DeleteSaveFiles)),
                    FindStaticStringMethod(typeof(SaveGameSlots), nameof(SaveGameSlots.DeleteSlot))
                };

                foreach (MethodBase? method in candidates)
                {
                    if (method != null)
                    {
                        yield return method;
                    }
                }
            }

            public static void Postfix(string __0)
            {
                if (IsTransientSlotName(__0) || ModMain.SaveMgr == null)
                {
                    return;
                }

                try
                {
                    ModMain.SaveMgr.DeleteSaveSlotData(__0);
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[{BuildInfo.Name}] DeleteSlot hook error: {ex.Message}");
                }
            }
        }
    }
}
