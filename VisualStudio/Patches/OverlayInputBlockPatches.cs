namespace StationeryPack.Patches
{
    /// <summary>
    /// Blocks underlying NGUI mouse/touch events and TLD keyboard/controller hotkeys while the
    /// skeuomorphic notebook or torn-page overlay is open (including its brief post-close Esc cooldown).
    /// </summary>
    internal static class OverlayInputBlockPatches
    {
        private static bool ShouldBlockInput() =>
            ModMain.Overlay is { IsBlockingGameInput: true };

        [HarmonyPatch]
        internal static class MouseAndTouchBlock_Patch
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                MethodBase?[] candidates =
                {
                    AccessTools.Method(typeof(UICamera), nameof(UICamera.ProcessMouse)),
                    AccessTools.Method(typeof(UICamera), nameof(UICamera.ProcessTouches)),
                    AccessTools.Method(typeof(UIDragObject), nameof(UIDragObject.OnDrag), new[] { typeof(Vector2) }),
                    AccessTools.Method(typeof(UIDragObject), nameof(UIDragObject.OnPress), new[] { typeof(bool) })
                };

                foreach (MethodBase? method in candidates)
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
        internal static class KeyboardVoidDispatchBlock_Patch
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                MethodBase?[] candidates =
                {
                    AccessTools.Method(typeof(UICamera), nameof(UICamera.ProcessOthers)),
                    AccessTools.Method(typeof(InputManager), nameof(InputManager.ProcessInput), new[] { typeof(MonoBehaviour) }),
                    AccessTools.Method(typeof(InputManager), nameof(InputManager.MaybeClosePanelDueToHotkey)),
                    AccessTools.Method(typeof(Panel_Inventory), nameof(Panel_Inventory.OnBack)),
                    AccessTools.Method(typeof(Panel_Map), nameof(Panel_Map.OnCancel))
                };

                foreach (MethodBase? method in candidates)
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
                    MethodInfo? m = AccessTools.Method(typeof(InputManager), name, new[] { typeof(MonoBehaviour) });
                    if (m != null)
                    {
                        yield return m;
                    }
                }

                foreach (string name in parameterlessInputManagerBools)
                {
                    MethodInfo? m = AccessTools.Method(typeof(InputManager), name, Type.EmptyTypes);
                    if (m != null)
                    {
                        yield return m;
                    }
                }

                MethodInfo? keyDown = AccessTools.Method(
                    typeof(InputManager),
                    nameof(InputManager.GetKeyDown),
                    new[] { typeof(MonoBehaviour), typeof(KeyCode) });
                if (keyDown != null)
                {
                    yield return keyDown;
                }

                foreach (string name in rewiredBools)
                {
                    MethodInfo? m = AccessTools.Method(typeof(InputSystemRewired), name, Type.EmptyTypes);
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
        internal static class MenuNavigationVectorBlock_Patch
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                MethodBase?[] candidates =
                {
                    AccessTools.Method(typeof(InputManager), nameof(InputManager.GetMenuNavigationPrimary), new[] { typeof(MonoBehaviour) }),
                    AccessTools.Method(typeof(InputManager), nameof(InputManager.GetMenuNavigationSecondary), new[] { typeof(MonoBehaviour) }),
                    AccessTools.Method(typeof(InputSystemRewired), nameof(InputSystemRewired.GetMenuNavigationPrimary), Type.EmptyTypes),
                    AccessTools.Method(typeof(InputSystemRewired), nameof(InputSystemRewired.GetMenuNavigationSecondary), Type.EmptyTypes)
                };

                foreach (MethodBase? method in candidates)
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
