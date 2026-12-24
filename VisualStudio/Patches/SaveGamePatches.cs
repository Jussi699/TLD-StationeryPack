namespace StationeryPack.Patches
{
    /// <summary>
    /// Synchronizes <see cref="Data.StationerySaveManager"/> lifecycle with TLD save-slot selection,
    /// reload/restore rollback, atomic save commits, and slot deletion.
    /// </summary>
    internal static class SaveGamePatches
    {
        internal static void SyncActiveSlotIfAvailable()
        {
            if (ModMain.SaveMgr == null)
            {
                return;
            }

            try
            {
                string? current = SaveGameSystem.m_CurrentSaveName;
                if (!string.IsNullOrWhiteSpace(current))
                {
                    ModMain.SaveMgr.EnsureActiveSlotForSave(current);
                }
            }
            catch
            {
                // Ignore before SaveGameSystem static initialization
            }
        }

        [HarmonyPatch]
        internal static class SaveGameSystem_SetCurrentSaveInfo_Patch
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                foreach (MethodInfo m in typeof(SaveGameSystem).GetMethods(BindingFlags.Public | BindingFlags.Static))
                {
                    if (m.Name == nameof(SaveGameSystem.SetCurrentSaveInfo))
                    {
                        yield return m;
                    }
                }
            }

            public static void Postfix()
            {
                try
                {
                    string? current = SaveGameSystem.m_CurrentSaveName;
                    if (!string.IsNullOrWhiteSpace(current))
                    {
                        ModMain.SaveMgr?.SwitchSaveSlot(current);
                    }
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[{BuildInfo.Name}] SetCurrentSaveInfo hook error: {ex.Message}");
                }
            }
        }

        [HarmonyPatch(typeof(SaveGameSystem), nameof(SaveGameSystem.GenerateNewSaveName))]
        internal static class SaveGameSystem_GenerateNewSaveName_Patch
        {
            public static void Postfix() => SyncActiveSlotIfAvailable();
        }

        private static MethodInfo? FindStaticStringMethod(Type type, string methodName) =>
            type.GetMethod(
                methodName,
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static,
                binder: null,
                types: new[] { typeof(string) },
                modifiers: null);

        [HarmonyPatch]
        internal static class SaveGameSystem_RestoreSlot_Patch
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                MethodBase?[] candidates =
                {
                    FindStaticStringMethod(typeof(SaveGameSystem), "RestoreGlobalData"),
                    FindStaticStringMethod(typeof(SaveGameSystem), nameof(SaveGameSystem.RestoreGame)),
                    FindStaticStringMethod(typeof(SaveGameSystem), "ConfigureRestoreFromSlot")
                };

                foreach (MethodBase? method in candidates)
                {
                    if (method != null)
                    {
                        yield return method;
                    }
                }
            }

            public static void Prefix(string __0)
            {
                if (string.IsNullOrWhiteSpace(__0) || ModMain.SaveMgr == null)
                {
                    return;
                }

                try
                {
                    if (ModMain.Overlay is { IsOpen: true })
                    {
                        ModMain.Overlay.Close();
                    }

                    // Discard uncommitted session edits and reload committed index.json from disk
                    ModMain.SaveMgr.SwitchSaveSlot(__0);
                    ModMain.SaveMgr.ReloadActiveSlotFromDisk();
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[{BuildInfo.Name}] RestoreSlot hook error: {ex.Message}");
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

            public static void Postfix(MethodBase __originalMethod, object?[]? __args)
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

                    if (!string.IsNullOrWhiteSpace(slotName))
                    {
                        ModMain.SaveMgr.EnsureActiveSlotForSave(slotName);
                    }

                    _ = __originalMethod;
                    ModMain.SaveMgr.CommitActiveSlot();
                }
                catch (Exception ex)
                {
                    MelonLogger.Error($"[{BuildInfo.Name}] SaveGame commit hook error: {ex.Message}");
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
                if (string.IsNullOrWhiteSpace(__0) || ModMain.SaveMgr == null)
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
