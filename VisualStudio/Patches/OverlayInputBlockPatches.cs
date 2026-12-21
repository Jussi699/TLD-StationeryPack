namespace StationeryPack.Patches
{
    /// <summary>
    /// Blocks underlying NGUI mouse/touch events, TLD menu hotkeys, and first-person player movement,
    /// camera look, and gameplay actions while the notebook or torn-page overlay is open.
    /// Targets only large, non-inlined master methods to remain safe under IL2CPP native detouring.
    /// </summary>
    internal static class OverlayInputBlockPatches
    {
        private static bool ShouldBlockInput() =>
            ModMain.Overlay is { IsBlockingGameInput: true };

        private static bool IsOverlayCurrentlyOpen() =>
            ModMain.Overlay is { IsOpen: true };

        private static MethodInfo? FindMethodSafe(Type type, string name, Type[]? paramTypes = null)
        {
            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
            try
            {
                return paramTypes == null
                    ? type.GetMethod(name, flags)
                    : type.GetMethod(name, flags, binder: null, paramTypes, modifiers: null);
            }
            catch
            {
                return null;
            }
        }

        [HarmonyPatch]
        internal static class OverlayActiveAndFreeze_Patch
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                MethodInfo?[] candidates =
                {
                    FindMethodSafe(typeof(InterfaceManager), "DetermineIfOverlayIsActiveInternal", new[] { typeof(bool) }),
                    FindMethodSafe(typeof(vp_FPSController), "ShouldFreezeMovement", Type.EmptyTypes)
                };

                foreach (MethodInfo? method in candidates)
                {
                    if (method != null)
                    {
                        yield return method;
                    }
                }
            }

            public static bool Prefix(ref bool __result)
            {
                if (IsOverlayCurrentlyOpen())
                {
                    __result = true;
                    return false;
                }

                return true;
            }
        }

        [HarmonyPatch]
        internal static class MouseAndTouchBlock_Patch
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                MethodInfo?[] candidates =
                {
                    FindMethodSafe(typeof(UICamera), nameof(UICamera.ProcessMouse), Type.EmptyTypes),
                    FindMethodSafe(typeof(UICamera), nameof(UICamera.ProcessTouches), Type.EmptyTypes),
                    FindMethodSafe(typeof(UIDragObject), nameof(UIDragObject.OnDrag), new[] { typeof(Vector2) }),
                    FindMethodSafe(typeof(UIDragObject), nameof(UIDragObject.OnPress), new[] { typeof(bool) })
                };

                foreach (MethodInfo? method in candidates)
                {
                    if (method != null)
                    {
                        yield return method;
                    }
                }
            }

            public static bool Prefix() => !ShouldBlockInput();
        }

        [HarmonyPatch]
        internal static class GameplayAndMenuVoidBlock_Patch
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                MethodInfo?[] candidates =
                {
                    FindMethodSafe(typeof(UICamera), nameof(UICamera.ProcessOthers), Type.EmptyTypes),
                    FindMethodSafe(typeof(InputManager), nameof(InputManager.Process), new[] { typeof(MonoBehaviour) }),
                    FindMethodSafe(typeof(InputManager), nameof(InputManager.ProcessInput), new[] { typeof(MonoBehaviour) }),
                    FindMethodSafe(typeof(InputManager), nameof(InputManager.MaybeClosePanelDueToHotkey)),
                    FindMethodSafe(typeof(InputManager), "OpenRadialMenu", Type.EmptyTypes),
                    FindMethodSafe(typeof(vp_FPSPlayer), "Update", Type.EmptyTypes),
                    FindMethodSafe(typeof(Panel_Inventory), nameof(Panel_Inventory.OnBack), Type.EmptyTypes),
                    FindMethodSafe(typeof(Panel_Map), nameof(Panel_Map.OnCancel), Type.EmptyTypes)
                };

                foreach (MethodInfo? method in candidates)
                {
                    if (method != null)
                    {
                        yield return method;
                    }
                }
            }

            public static bool Prefix() => !ShouldBlockInput();
        }

        [HarmonyPatch]
        internal static class KeyboardBooleanQueryBlock_Patch
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                string[] contextBoolMethods =
                {
                    nameof(InputManager.GetEscapePressed),
                    nameof(InputManager.GetPauseMenuTogglePressed),
                    nameof(InputManager.GetOpenInventoryPressed),
                    nameof(InputManager.GetOpenMapPressed),
                    nameof(InputManager.GetOpenClothingPressed),
                    nameof(InputManager.GetOpenFirstAidPressed),
                    nameof(InputManager.GetOpenJournalPressed),
                    nameof(InputManager.GetCraftingPressed),
                    nameof(InputManager.GetTabLeftPressed),
                    nameof(InputManager.GetTabRightPressed),
                    nameof(InputManager.GetMenuToolSelectPressed),
                    nameof(InputManager.GetQuickSavePressed),
                    nameof(InputManager.GetQuickLoadPressed),
                    nameof(InputManager.GetDeletePressed),
                    nameof(InputManager.GetRenamePressed)
                };

                string[] parameterlessInputManagerBools =
                {
                    nameof(InputManager.CanInvokePauseMenu),
                    nameof(InputManager.AnyButtonsOrKeysPressed),
                    nameof(InputManager.AnyInput),
                    nameof(InputManager.HasPressedKey),
                    nameof(InputManager.GetDebugMenuTogglePressed)
                };

                string[] rewiredBools =
                {
                    nameof(InputSystemRewired.AnyButtonsOrKeysPressed),
                    nameof(InputSystemRewired.GetEscapePressed),
                    nameof(InputSystemRewired.GetPauseMenuTogglePressed),
                    nameof(InputSystemRewired.GetOpenInventoryPressed),
                    nameof(InputSystemRewired.GetOpenMapPressed),
                    nameof(InputSystemRewired.GetOpenClothingPressed),
                    nameof(InputSystemRewired.GetOpenFirstAidPressed),
                    nameof(InputSystemRewired.GetOpenJournalPressed),
                    nameof(InputSystemRewired.GetCraftingPressed),
                    nameof(InputSystemRewired.GetTabLeftPressed),
                    nameof(InputSystemRewired.GetTabRightPressed),
                    nameof(InputSystemRewired.GetMenuToolSelectPressed),
                    nameof(InputSystemRewired.GetQuickSavePressed),
                    nameof(InputSystemRewired.GetQuickLoadPressed),
                    nameof(InputSystemRewired.GetDebugMenuTogglePressed),
                    nameof(InputSystemRewired.GetDeletePressed),
                    nameof(InputSystemRewired.GetRenamePressed)
                };

                foreach (string name in contextBoolMethods)
                {
                    MethodInfo? m = FindMethodSafe(typeof(InputManager), name, new[] { typeof(MonoBehaviour) });
                    if (m != null)
                    {
                        yield return m;
                    }
                }

                foreach (string name in parameterlessInputManagerBools)
                {
                    MethodInfo? m = FindMethodSafe(typeof(InputManager), name, Type.EmptyTypes);
                    if (m != null)
                    {
                        yield return m;
                    }
                }

                MethodInfo? keyDown = FindMethodSafe(
                    typeof(InputManager),
                    nameof(InputManager.GetKeyDown),
                    new[] { typeof(MonoBehaviour), typeof(KeyCode) });
                if (keyDown != null)
                {
                    yield return keyDown;
                }

                foreach (string name in rewiredBools)
                {
                    MethodInfo? m = FindMethodSafe(typeof(InputSystemRewired), name, Type.EmptyTypes);
                    if (m != null)
                    {
                        yield return m;
                    }
                }
            }

            public static bool Prefix(ref bool __result)
            {
                if (ShouldBlockInput())
                {
                    __result = false;
                    return false;
                }

                return true;
            }
        }

        [HarmonyPatch]
        internal static class CameraAndNavigationVectorBlock_Patch
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                MethodInfo?[] candidates =
                {
                    FindMethodSafe(typeof(vp_FPSCamera), "GetMouseDelta", Type.EmptyTypes),
                    FindMethodSafe(typeof(InputManager), nameof(InputManager.GetMenuNavigationPrimary), new[] { typeof(MonoBehaviour) }),
                    FindMethodSafe(typeof(InputManager), nameof(InputManager.GetMenuNavigationSecondary), new[] { typeof(MonoBehaviour) }),
                    FindMethodSafe(typeof(InputSystemRewired), nameof(InputSystemRewired.GetMenuNavigationPrimary), Type.EmptyTypes),
                    FindMethodSafe(typeof(InputSystemRewired), nameof(InputSystemRewired.GetMenuNavigationSecondary), Type.EmptyTypes)
                };

                foreach (MethodInfo? method in candidates)
                {
                    if (method != null)
                    {
                        yield return method;
                    }
                }
            }

            public static bool Prefix(ref Vector2 __result)
            {
                if (ShouldBlockInput())
                {
                    __result = Vector2.zero;
                    return false;
                }

                return true;
            }
        }
    }
}
