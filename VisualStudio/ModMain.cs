using StationeryPack.Core;
using StationeryPack.Data;
using StationeryPack.Patches;
using StationeryPack.UI;

namespace StationeryPack
{
    /// <summary>
    /// MelonLoader entry point for StationeryPack, coordinating save storage, the skeuomorphic
    /// notebook/torn-page overlay, quick-open hotkey handling, and ModSettings synchronization.
    /// </summary>
    public sealed class ModMain : MelonMod
    {
        internal static MelonLogger.Instance? Log { get; private set; }

        internal static StationerySaveManager? SaveMgr { get; private set; }

        internal static NotebookOverlay? Overlay { get; private set; }

        internal static bool IsSceneTransitioning { get; private set; }

        /// <inheritdoc/>
        public override void OnInitializeMelon()
        {
            Log = LoggerInstance;
            Settings.Settings.OnLoad();

            SaveMgr = new StationerySaveManager();
            Overlay = new NotebookOverlay(SaveMgr);
            Settings.Settings.SettingsConfirmed += OnSettingsConfirmed;

            Log.Msg($"{BuildInfo.Name} v{BuildInfo.Version} by {BuildInfo.Author} initialized.");
        }

        /// <inheritdoc/>
        public override void OnUpdate()
        {
            if (IsSceneTransitioning && IsPrimarySceneSettledAfterTransition())
            {
                IsSceneTransitioning = false;
            }

            if (Overlay == null)
            {
                return;
            }

            Overlay.OnUpdate();

            KeyCode quickKey = Settings.Settings.Instance.quickOpenNotebookKey;
            if (quickKey != KeyCode.None &&
                !Overlay.IsOpen &&
                !Overlay.IsBlockingGameInput &&
                Input.GetKeyDown(quickKey) &&
                CanTriggerGameplayQuickOpen())
            {
                SaveGamePatches.SyncActiveSlotIfAvailable();
                if (!Overlay.TryQuickOpenFromHotkey())
                {
                    InventoryNotebookPatches.ShowLocalizedHudMessage(
                        "В инвентаре нет кожаного блокнота.",
                        "No survival notebook in inventory.");
                }
            }
        }

        /// <inheritdoc/>
        public override void OnGUI()
        {
            Overlay?.OnGUI();
        }

        /// <inheritdoc/>
        public override void OnSceneWasInitialized(int buildIndex, string sceneName)
        {
            if (TabletopSpawnRules.ShouldClearSceneTransitionOnInitialize(sceneName))
            {
                IsSceneTransitioning = false;
            }

            if (TabletopSpawnRules.IsMainMenuScene(sceneName))
            {
                Overlay?.Close();
                SaveMgr?.CloseActiveSlot();
                return;
            }

            TabletopSpawnHelper.TrySpawnInScene(sceneName, SaveMgr);
        }

        /// <inheritdoc/>
        public override void OnSceneWasUnloaded(int buildIndex, string sceneName)
        {
            string? activeScene = TryGetCurrentActiveSceneName();
            bool isActiveLoaded = IsUnitySceneLoaded(activeScene);
            bool isLoadingTransition = IsLoadingOrRestoreInProgress();

            if (!TabletopSpawnRules.ShouldBeginPrimarySceneTransitionOnUnload(
                    sceneName,
                    activeScene,
                    isActiveLoaded,
                    isLoadingTransition))
            {
                return;
            }

            IsSceneTransitioning = true;
            Overlay?.OnSceneUnloaded();
        }

        private static void OnSettingsConfirmed(bool fontChanged, bool spawnsChanged)
        {
            Overlay?.SyncFromSettings(fontChanged);
        }

        private static string? TryGetCurrentActiveSceneName()
        {
            try
            {
                return GameManager.m_ActiveScene;
            }
            catch
            {
                return null;
            }
        }

        private static bool IsUnitySceneLoaded(string? sceneName)
        {
            if (string.IsNullOrWhiteSpace(sceneName))
            {
                return false;
            }

            try
            {
                UnityEngine.SceneManagement.Scene scene =
                    UnityEngine.SceneManagement.SceneManager.GetSceneByName(sceneName);
                return scene.IsValid() && scene.isLoaded;
            }
            catch
            {
                return false;
            }
        }

        private static bool IsLoadingOrRestoreInProgress()
        {
            try
            {
                if (SaveGameSystem.IsRestoreInProgress() || SaveGameSystem.IsSceneRestoreInProgress())
                {
                    return true;
                }

                if (InterfaceManager.TryGetPanel<Panel_Loading>(out Panel_Loading? loadingPanel) &&
                    loadingPanel != null &&
                    loadingPanel.IsEnabled())
                {
                    return true;
                }
            }
            catch
            {
                // Ignore if static managers are not initialized yet
            }

            return false;
        }

        private static bool IsPrimarySceneSettledAfterTransition()
        {
            try
            {
                if (IsLoadingOrRestoreInProgress())
                {
                    return false;
                }

                if (GameManager.IsMainMenuActive())
                {
                    return true;
                }

                string? activeScene = GameManager.m_ActiveScene;
                if (string.IsNullOrWhiteSpace(activeScene) ||
                    TabletopSpawnRules.IsBootstrapOrTransitScene(activeScene) ||
                    !IsUnitySceneLoaded(activeScene))
                {
                    return false;
                }

                return GameManager.GetPlayerManagerComponent() != null;
            }
            catch
            {
                return false;
            }
        }

        private static bool CanTriggerGameplayQuickOpen()
        {
            try
            {
                if (!Application.isFocused || GameManager.IsMainMenuActive() || GameManager.m_IsPaused)
                {
                    return false;
                }

                // Never hijack keystrokes while typing into a vanilla NGUI input box (e.g. Rock Cache / Journal rename)
                if (UICamera.inputHasFocus)
                {
                    return false;
                }

                if (InterfaceManager.IsOverlayActiveCached())
                {
                    return false;
                }

                PlayerManager? pm = GameManager.GetPlayerManagerComponent();
                return pm != null;
            }
            catch
            {
                return false;
            }
        }
    }
}
