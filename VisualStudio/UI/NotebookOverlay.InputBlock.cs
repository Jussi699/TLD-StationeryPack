using Il2CppRewired;

namespace StationeryPack.UI
{
    public sealed partial class NotebookOverlay
    {
        private bool _hadSavedCursorState;
        private bool _prevCursorVisible;
        private CursorLockMode _prevCursorLockState;
        private float _blockInputCooldownUntil;
        private Vector2 _lastKnownGuiMouse;
        private bool _hasKnownGuiMouse;

        /// <summary>
        /// True while the overlay is open or during the brief post-close cooldown so the closing <c>Esc</c> press
        /// never leaks into TLD's pause menu or background panels.
        /// </summary>
        public bool IsBlockingGameInput =>
            _isOpen || Time.realtimeSinceStartup < _blockInputCooldownUntil;

        public void OnUpdate()
        {
            if (!_isOpen)
            {
                return;
            }

            if (!Application.isFocused)
            {
                ResetCanvasDragPartial();
                return;
            }

            EnsureCursorUnlocked();
            RefreshAvailableTools(force: false);
            UpdateTextAndInkInputPartial();
        }

        public Vector2 GetMouseGuiPosition()
        {
            Event? ev = Event.current;
            if (ev != null && (ev.isMouse || ev.type is EventType.Repaint or EventType.Layout))
            {
                _lastKnownGuiMouse = ev.mousePosition;
                _hasKnownGuiMouse = true;
                return ev.mousePosition;
            }

            try
            {
                Mouse? mouse = ReInput.controllers?.Mouse;
                if (mouse != null)
                {
                    Vector2 sp = mouse.screenPosition;
                    if (sp.x >= 0f && sp.y >= 0f && (sp.x > 0f || sp.y > 0f))
                    {
                        return new Vector2(sp.x, Screen.height - sp.y);
                    }
                }
            }
            catch
            {
                // Fall back to UnityEngine.Input if Rewired controller is unavailable
            }

            if (_hasKnownGuiMouse)
            {
                return _lastKnownGuiMouse;
            }

            Vector3 mp = Input.mousePosition;
            return new Vector2(mp.x, Screen.height - mp.y);
        }

        private void CaptureInputLockOnOpen()
        {
            try
            {
                _prevCursorVisible = Cursor.visible;
                _prevCursorLockState = Cursor.lockState;
                _hadSavedCursorState = true;
                EnsureCursorUnlocked();
            }
            catch
            {
                // Ignore cursor lock errors in headless test contexts
            }
        }

        private void ReleaseInputLockOnClose()
        {
            _blockInputCooldownUntil = Time.realtimeSinceStartup + 0.18f;

            if (!_hadSavedCursorState)
            {
                return;
            }

            try
            {
                bool anyMenuPanelOpen =
                    (InterfaceManager.TryGetPanel<Panel_Inventory>(out var inv) && inv != null && inv.IsEnabled()) ||
                    (InterfaceManager.TryGetPanel<Panel_Map>(out var map) && map != null && map.IsEnabled()) ||
                    (InterfaceManager.TryGetPanel<Panel_Crafting>(out var cr) && cr != null && cr.IsEnabled());

                if (anyMenuPanelOpen)
                {
                    Cursor.visible = true;
                    Cursor.lockState = CursorLockMode.None;
                }
                else
                {
                    Cursor.visible = _prevCursorVisible;
                    Cursor.lockState = _prevCursorLockState;
                }
            }
            catch
            {
                // Ignore cursor restore errors during scene teardown
            }

            _hadSavedCursorState = false;
        }

        private static void EnsureCursorUnlocked()
        {
            if (!Cursor.visible)
            {
                Cursor.visible = true;
            }
            if (Cursor.lockState != CursorLockMode.None)
            {
                Cursor.lockState = CursorLockMode.None;
            }
        }
    }
}
