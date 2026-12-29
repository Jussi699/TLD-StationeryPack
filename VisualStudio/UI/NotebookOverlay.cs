using StationeryPack.Core;
using StationeryPack.Data;
using StationeryPack.Settings;
using GearNames = StationeryPack.Core.GearNames;

namespace StationeryPack.UI
{
    /// <summary>
    /// Active interaction tool inside the notebook or torn-page overlay.
    /// </summary>
    public enum NotebookEditTool
    {
        WriteText = 0,
        FreehandDraw = 1,
        StrikeThrough = 2,
        Erase = 3
    }

    /// <summary>
    /// Interactive skeuomorphic overlay for reading, writing, sketching, erasing, flipping, expanding,
    /// and tearing out pages in <c>GEAR_Notebook</c> and <c>GEAR_TornPage</c>.
    /// </summary>
    public sealed partial class NotebookOverlay
    {
        private readonly StationerySaveManager _saveManager;
        private readonly List<InventoryToolItem> _inventoryTools = new();
        private readonly List<InventoryToolItem> _usableWriters = new();
        private readonly List<string> _usableWriterLabels = new();
        private readonly List<InventoryToolItem> _usableErasers = new();
        private readonly List<string> _usableEraserLabels = new();

        private bool _isOpen;
        private bool _isRussianUi = true;
        private bool _isTornPageMode;
        private bool _isTwoPageSpread;
        private const string TwoPageSpreadPrefKey = "StationeryPack_TwoPageSpread";
        private string _activeItemGuid = string.Empty;
        private int _activeGearInstanceId;
        private NotebookDocument? _activeNotebook;
        private NotebookPageContent? _activeTornPage;

        private NotebookEditTool _activeTool = NotebookEditTool.WriteText;
        private int _selectedWritingToolInstanceId;
        private int _selectedEraserInstanceId;
        private InkColor _activeInkColor = InkColor.Graphite;
        public float BrushThickness { get; set; } = 2.5f;

        private bool _hasPaperStackInInv;
        private bool _hasSewingKitInInv;
        private float _nextInventoryScanTime;
        private float _tearConfirmDeadline;
        private bool _isTearingPage;
        private float _tearStartTime;
        private uint _tearAudioId;
        private const float TearDurationSeconds = 1.35f;
        private bool _isSewingPages;
        private bool _pendingNativeSewStart;
        private float _sewStartTime;
        private float _sewDurationSeconds = 2.0f;
        private uint _sewAudioId;
        private const float DefaultSewDurationSeconds = 2.0f;
        private const float ScissorsSewDurationSeconds = 1.4f;
        private string _statusMessage = string.Empty;
        private float _statusExpireTime;
        private int _cachedSurvivalDay = 1;
        private string _cachedDayStampButtonLabel = string.Empty;
        private bool _pendingSurvivalStampInsert;

        private bool IsActionInProgress => _isTearingPage || _isSewingPages;

        public NotebookOverlay(StationerySaveManager saveManager)
        {
            _saveManager = saveManager;
            _isTwoPageSpread = LoadSpreadPreference();
        }

        public bool IsOpen => _isOpen;

        public bool IsTornPageMode => _isTornPageMode;

        private bool IsTwoPageSpreadActive => _isTwoPageSpread && !_isTornPageMode;

        public NotebookPageContent? ActivePage =>
            _isTornPageMode ? _activeTornPage : _activeNotebook?.CurrentPage;

        private static bool LoadSpreadPreference()
        {
            try
            {
                return PlayerPrefs.GetInt(TwoPageSpreadPrefKey, 0) == 1;
            }
            catch
            {
                return false;
            }
        }

        private static void SaveSpreadPreference(bool enabled)
        {
            try
            {
                PlayerPrefs.SetInt(TwoPageSpreadPrefKey, enabled ? 1 : 0);
                PlayerPrefs.Save();
            }
            catch
            {
                // Ignore PlayerPrefs write errors outside active player context
            }
        }

        public void OpenNotebook(int gearInstanceId, string? itemGuid = null)
        {
            if (_isOpen)
            {
                Close();
            }

            _activeItemGuid = itemGuid ?? string.Empty;
            _activeGearInstanceId = gearInstanceId;
            _isTornPageMode = false;
            _activeNotebook = _saveManager.GetOrCreateNotebook(_activeItemGuid, gearInstanceId);
            _activeTornPage = null;
            ActivateOverlayCommon();
        }

        public void OpenNotebookWithTool(int notebookInstanceId, int preferredToolInstanceId, string? notebookGuid = null)
        {
            _selectedWritingToolInstanceId = preferredToolInstanceId;
            _activeTool = NotebookEditTool.WriteText;
            OpenNotebook(notebookInstanceId, notebookGuid);

            InventoryToolItem selected = GetSelectedWritingTool();
            if (GearNames.IsMulticolorPen(selected.GearName))
            {
                _activeInkColor = _multiPenInkColor;
            }
            else if (!string.IsNullOrEmpty(selected.GearName) &&
                     GearNames.TryGetDefaultInkColor(selected.GearName, out InkColor col))
            {
                _activeInkColor = col;
            }
        }

        public void OpenTornPage(int gearInstanceId, string? itemGuid = null)
        {
            if (_isOpen)
            {
                Close();
            }

            _activeItemGuid = itemGuid ?? string.Empty;
            _activeGearInstanceId = gearInstanceId;
            _isTornPageMode = true;
            _activeTornPage = _saveManager.GetOrCreateTornPage(_activeItemGuid, gearInstanceId);
            _activeNotebook = null;
            ActivateOverlayCommon();
        }

        public bool TryQuickOpenFromHotkey()
        {
            if (_isOpen)
            {
                Close();
                return true;
            }

            GearItem? notebook = NotebookInventoryBridge.FindFirstNotebookGearItem();
            if (notebook == null)
            {
                return false;
            }

            string guid = NotebookInventoryBridge.GetOrAssignPersistentItemGuid(notebook);
            OpenNotebook(notebook.m_InstanceID, guid);
            _suppressTypingUntil = Time.realtimeSinceStartup + 0.14f;
            return true;
        }

        public void Close() => CloseInternal(playCloseSound: true, applyCloseCooldown: true);

        /// <summary>
        /// Closes the overlay immediately if the specified item GUID or runtime instance ID is currently open.
        /// </summary>
        public void CloseIfShowingItem(string? itemGuid, int gearInstanceId)
        {
            if (!_isOpen)
            {
                return;
            }

            bool matchesGuid = !string.IsNullOrWhiteSpace(itemGuid) &&
                               string.Equals(_activeItemGuid, itemGuid, StringComparison.Ordinal);
            bool matchesInstance = gearInstanceId != 0 && _activeGearInstanceId == gearInstanceId;
            if (matchesGuid || matchesInstance)
            {
                Close();
            }
        }

        private void CloseInternal(bool playCloseSound, bool applyCloseCooldown)
        {
            if (!_isOpen)
            {
                return;
            }

            NotebookInventoryBridge.StopAudioLoop(ref _tearAudioId);
            NotebookInventoryBridge.StopAudioLoop(ref _sewAudioId);
            CancelTitleEdit(silent: true);
            ResetSearchAndJumpStateOnOverlayReset();
            CloseActiveDropdown();
            SetPointerHandCursor(false);
            ResetCanvasDragPartial();
            OnOverlayClosedPartial();

            // Keep uncommitted edits strictly in memory until TLD commits SaveGame so Quit/Death rollbacks stay 1:1
            _isOpen = false;
            _tearConfirmDeadline = 0f;
            _isTearingPage = false;
            _isSewingPages = false;
            _pendingNativeSewStart = false;
            _pendingSurvivalStampInsert = false;
            _activeNotebook = null;
            _activeTornPage = null;
            _activeItemGuid = string.Empty;
            _activeGearInstanceId = 0;

            ReleaseInputLockOnClose(applyCloseCooldown);
            if (playCloseSound)
            {
                NotebookInventoryBridge.PlayNotebookCloseSound();
            }
        }

        public void OnSceneUnloaded()
        {
            if (_isOpen)
            {
                Close();
            }
            DisposeRenderTextures();
        }

        public void SyncFromSettings(bool fontChanged)
        {
            if (fontChanged)
            {
                InvalidateCachedStyles();
            }
        }

        private void ActivateOverlayCommon()
        {
            _isOpen = true;
            _tearConfirmDeadline = 0f;
            _isTearingPage = false;
            _isSewingPages = false;
            _pendingNativeSewStart = false;
            _pendingSurvivalStampInsert = false;
            CancelTitleEdit(silent: true);
            ResetSearchAndJumpStateOnOverlayReset();
            CloseActiveDropdown();
            _statusMessage = string.Empty;
            CaptureInputLockOnOpen();
            RefreshAvailableTools(force: true);
            OnPageChangedPartial();
            NotebookInventoryBridge.PlayNotebookOpenSound();
        }

        private void RefreshAvailableTools(bool force = false)
        {
            if (!force && Time.realtimeSinceStartup < _nextInventoryScanTime)
            {
                return;
            }

            _nextInventoryScanTime = Time.realtimeSinceStartup + 0.5f;
            _isRussianUi = Patches.InventoryNotebookPatches.IsRussianLanguage();
            _cachedSurvivalDay = NotebookInventoryBridge.GetCurrentSurvivalDayNumber();
            _cachedDayStampButtonLabel = NotebookLocalization.DayStampButtonLabel(_cachedSurvivalDay, _isRussianUi);
            _inventoryTools.Clear();
            _inventoryTools.AddRange(NotebookInventoryBridge.CaptureInventoryTools(out _hasPaperStackInInv, out _hasSewingKitInInv));
            RebuildCachedToolLists();

            // Keep current writing tool if still valid; otherwise pick the first usable writing instrument
            InventoryToolItem currentWriter = FindUsableWriterById(_selectedWritingToolInstanceId);
            if (string.IsNullOrEmpty(currentWriter.GearName))
            {
                InventoryToolItem firstWriter = _usableWriters.Count > 0 ? _usableWriters[0] : default;
                _selectedWritingToolInstanceId = firstWriter.InstanceId;
                if (GearNames.IsMulticolorPen(firstWriter.GearName))
                {
                    _activeInkColor = _multiPenInkColor;
                }
                else if (!string.IsNullOrEmpty(firstWriter.GearName) &&
                         GearNames.TryGetDefaultInkColor(firstWriter.GearName, out InkColor defCol))
                {
                    _activeInkColor = defCol;
                }
            }
            else
            {
                if (GearNames.IsMulticolorPen(currentWriter.GearName))
                {
                    _activeInkColor = _multiPenInkColor;
                }
                else
                {
                    IReadOnlyList<InkColor> supported = WritingToolResolver.GetSupportedInkColors(currentWriter.GearName);
                    if (supported.Count > 0 && !supported.Contains(_activeInkColor))
                    {
                        _activeInkColor = supported[0];
                    }
                }
            }

            if (!IsEraserUsableById(_selectedEraserInstanceId))
            {
                WritingWearProfile wearProfile = GetCurrentWritingWearProfile();
                ErasePermission defErase = WritingToolResolver.ResolveErasePermission(
                    Settings.Settings.Instance.stationeryMode,
                    Settings.Settings.Instance.allowErasingPenInSimplified,
                    _inventoryTools,
                    preferredEraserInstanceId: 0,
                    wearProfile);
                _selectedEraserInstanceId = defErase.UsedToolInstanceId;
            }
        }

        private void RebuildCachedToolLists()
        {
            _usableWriters.Clear();
            _usableWriterLabels.Clear();
            _usableErasers.Clear();
            _usableEraserLabels.Clear();

            for (int i = 0; i < _inventoryTools.Count; i++)
            {
                InventoryToolItem item = _inventoryTools[i];
                if (!item.IsUsable)
                {
                    continue;
                }

                if (GearNames.IsWritingInstrument(item.GearName))
                {
                    _usableWriters.Add(item);
                    _usableWriterLabels.Add(BuildWriterButtonLabel(item, _isRussianUi));
                }

                if (GearNames.IsAnyEraserTool(item.GearName))
                {
                    _usableErasers.Add(item);
                    _usableEraserLabels.Add(BuildEraserButtonLabel(item, _isRussianUi));
                }
            }
        }

        private InventoryToolItem FindUsableWriterById(int instanceId)
        {
            if (instanceId == 0)
            {
                return default;
            }

            for (int i = 0; i < _usableWriters.Count; i++)
            {
                if (_usableWriters[i].InstanceId == instanceId)
                {
                    return _usableWriters[i];
                }
            }

            return default;
        }

        private bool IsEraserUsableById(int instanceId)
        {
            if (instanceId == 0)
            {
                return false;
            }

            for (int i = 0; i < _usableErasers.Count; i++)
            {
                if (_usableErasers[i].InstanceId == instanceId)
                {
                    return true;
                }
            }

            return false;
        }

        private bool IsToolUsableInInventory(int instanceId)
        {
            if (instanceId == 0)
            {
                return false;
            }

            for (int i = 0; i < _inventoryTools.Count; i++)
            {
                InventoryToolItem item = _inventoryTools[i];
                if (item.InstanceId == instanceId && item.IsUsable)
                {
                    return true;
                }
            }

            return false;
        }

        private static WritingWearProfile GetCurrentWritingWearProfile() =>
            WritingWearProfile.FromSettings(Settings.Settings.Instance);

        private InventoryToolItem GetSelectedWritingTool() =>
            FindUsableWriterById(_selectedWritingToolInstanceId);

        private ErasePermission GetCurrentErasePermission()
        {
            WritingWearProfile wearProfile = GetCurrentWritingWearProfile();
            return WritingToolResolver.ResolveErasePermission(
                Settings.Settings.Instance.stationeryMode,
                Settings.Settings.Instance.allowErasingPenInSimplified,
                _inventoryTools,
                _selectedEraserInstanceId,
                wearProfile);
        }

        private bool TryResolveActiveWriter(out InventoryToolItem writer, out WritingInstrumentKind instrumentKind)
        {
            writer = GetSelectedWritingTool();
            if (!string.IsNullOrEmpty(writer.GearName) && writer.IsUsable)
            {
                instrumentKind = GearNames.IsPen(writer.GearName)
                    ? WritingInstrumentKind.Pen
                    : WritingInstrumentKind.Pencil;
                return true;
            }

            if (Settings.Settings.Instance.stationeryMode == StationeryMode.Simplified)
            {
                instrumentKind = _activeInkColor == InkColor.Graphite
                    ? WritingInstrumentKind.Pencil
                    : WritingInstrumentKind.Pen;
                return true;
            }

            instrumentKind = WritingInstrumentKind.Pencil;
            return false;
        }

        private void MarkActiveContentDirty(bool refreshSearchMatches = true)
        {
            if (_isTornPageMode && _activeTornPage != null)
            {
                _saveManager.MarkTornPageDirty(_activeItemGuid, _activeGearInstanceId, _activeTornPage);
            }
            else if (!_isTornPageMode && _activeNotebook != null)
            {
                _saveManager.MarkNotebookDirty(_activeItemGuid, _activeGearInstanceId, _activeNotebook);
                if (refreshSearchMatches)
                {
                    RefreshSearchMatchesAfterDocumentEdit();
                }
            }
        }

        private void RequestSurvivalStampInsert()
        {
            if (IsActionInProgress || ActivePage == null)
            {
                return;
            }

            CancelTitleEdit(silent: true);
            CancelTransientNavigationEditorsOnAction();
            CloseActiveDropdown();
            ResetCanvasDragPartial();
            _tearConfirmDeadline = 0f;
            _pendingSurvivalStampInsert = true;
        }

        private void ToggleTwoPageSpread()
        {
            if (_isTornPageMode || IsActionInProgress)
            {
                return;
            }

            CloseActiveDropdown();
            CancelTransientNavigationEditorsOnAction();
            TrimUncommittedClickPaddingPartial();
            ResetCanvasDragPartial();
            _tearConfirmDeadline = 0f;

            _isTwoPageSpread = !_isTwoPageSpread;
            SaveSpreadPreference(_isTwoPageSpread);
            OnPageChangedPartial();
            NotebookInventoryBridge.PlayPaperTurnSound();
            ShowStatus(NotebookLocalization.SpreadModeStatus(_isTwoPageSpread, _isRussianUi), 2.0f);
        }

        private bool FocusVisibleSpreadPage(int targetPageIndex)
        {
            if (_isTornPageMode ||
                _activeNotebook == null ||
                targetPageIndex < 0 ||
                targetPageIndex >= _activeNotebook.PageCount ||
                _activeNotebook.CurrentPageIndex == targetPageIndex)
            {
                return false;
            }

            TrimUncommittedClickPaddingPartial();
            _tearConfirmDeadline = 0f;
            if (_activeNotebook.GoToPage(targetPageIndex))
            {
                MarkActiveContentDirty(refreshSearchMatches: false);
                OnSpreadFocusChangedPartial();
                return true;
            }

            return false;
        }

        private void TurnPage(int delta)
        {
            if (_isTornPageMode || _activeNotebook == null || IsActionInProgress)
            {
                return;
            }

            CloseActiveDropdown();
            CancelTransientNavigationEditorsOnAction();
            TrimUncommittedClickPaddingPartial();
            ResetCanvasDragPartial();

            int targetPage = NotebookSpreadLayout.ResolveTurnTargetPage(
                _activeNotebook.PageCount,
                _activeNotebook.CurrentPageIndex,
                delta,
                IsTwoPageSpreadActive);

            if (targetPage >= 0 && _activeNotebook.GoToPage(targetPage))
            {
                _tearConfirmDeadline = 0f;
                MarkActiveContentDirty(refreshSearchMatches: false);
                OnPageChangedPartial();
                NotebookInventoryBridge.PlayPaperTurnSound();
            }
        }

        private void HandleBookmarkRibbonLeftClick()
        {
            if (_isTornPageMode || _activeNotebook is not { HasPages: true } || IsActionInProgress)
            {
                return;
            }

            CloseActiveDropdown();
            CancelTransientNavigationEditorsOnAction();
            TrimUncommittedClickPaddingPartial();
            ResetCanvasDragPartial();
            _tearConfirmDeadline = 0f;

            if (!_activeNotebook.HasValidBookmark)
            {
                if (_activeNotebook.ToggleOrMoveBookmarkToCurrentPage(out int placedPage, out _))
                {
                    MarkActiveContentDirty(refreshSearchMatches: false);
                    NotebookInventoryBridge.PlayGuiClick();
                    ShowStatus(NotebookLocalization.BookmarkPlacedStatus(placedPage, _isRussianUi), 2.2f);
                }
                return;
            }

            int targetIdx = _activeNotebook.BookmarkedPageIndex;
            if (targetIdx == _activeNotebook.CurrentPageIndex)
            {
                _activeNotebook.ClearBookmark();
                MarkActiveContentDirty(refreshSearchMatches: false);
                NotebookInventoryBridge.PlayGuiClick();
                ShowStatus(NotebookLocalization.BookmarkRemovedStatus(_isRussianUi), 2.0f);
                return;
            }

            bool wasAlreadyVisibleInSpread = false;
            if (IsTwoPageSpreadActive)
            {
                SpreadVisiblePages visBefore = NotebookSpreadLayout.ResolveVisiblePages(
                    _activeNotebook.PageCount,
                    _activeNotebook.CurrentPageIndex,
                    isTwoPageSpread: true);
                wasAlreadyVisibleInSpread = targetIdx == visBefore.LeftPageIndex || targetIdx == visBefore.RightPageIndex;
            }

            if (_activeNotebook.GoToPage(targetIdx))
            {
                MarkActiveContentDirty(refreshSearchMatches: false);
                if (wasAlreadyVisibleInSpread)
                {
                    OnSpreadFocusChangedPartial();
                    NotebookInventoryBridge.PlayGuiClick();
                }
                else
                {
                    OnPageChangedPartial();
                    NotebookInventoryBridge.PlayPaperTurnSound();
                }

                ShowStatus(NotebookLocalization.BookmarkJumpedStatus(targetIdx + 1, _isRussianUi), 2.2f);
            }
        }

        private void HandleToggleOrMoveBookmarkOnCurrentPage()
        {
            if (_isTornPageMode || _activeNotebook is not { HasPages: true } || IsActionInProgress)
            {
                return;
            }

            CloseActiveDropdown();
            _tearConfirmDeadline = 0f;

            if (_activeNotebook.ToggleOrMoveBookmarkToCurrentPage(out int pageNum, out bool isNowBookmarked))
            {
                MarkActiveContentDirty(refreshSearchMatches: false);
                NotebookInventoryBridge.PlayGuiClick();
                ShowStatus(
                    isNowBookmarked
                        ? NotebookLocalization.BookmarkPlacedStatus(pageNum, _isRussianUi)
                        : NotebookLocalization.BookmarkRemovedStatus(_isRussianUi),
                    2.2f);
            }
        }

        private void HandleAddPaperStackClicked()
        {
            if (_isTornPageMode || _activeNotebook == null || IsActionInProgress || _pendingNativeSewStart)
            {
                return;
            }

            if (!NotebookInventoryBridge.CanStartSewingPaperStack(_activeNotebook, out string err))
            {
                ShowStatus(err);
                return;
            }

            _tearConfirmDeadline = 0f;
            CancelTitleEdit(silent: true);
            CancelTransientNavigationEditorsOnAction();
            CloseActiveDropdown();
            ResetCanvasDragPartial();
            _pendingNativeSewStart = true;
        }

        private void ProcessPendingNativeSewingStart()
        {
            if (!_pendingNativeSewStart)
            {
                return;
            }

            _pendingNativeSewStart = false;
            if (!_isOpen || _isTornPageMode || _activeNotebook == null || IsActionInProgress)
            {
                return;
            }

            if (TryLaunchNativeSewingProgressBar())
            {
                return;
            }

            // Fallback modal progress bar if Panel_GenericProgressBar is unavailable
            NotebookInventoryBridge.StopAudioLoop(ref _sewAudioId);
            _sewDurationSeconds = NotebookInventoryBridge.HasUsableScissors()
                ? ScissorsSewDurationSeconds
                : DefaultSewDurationSeconds;
            _isSewingPages = true;
            _sewStartTime = Time.realtimeSinceStartup;
            _sewAudioId = NotebookInventoryBridge.StartSewingLoop();
        }

        /// <summary>
        /// Uses TLD's native cancellable <c>Panel_GenericProgressBar</c> so game-time acceleration
        /// (20 min, or reduced with scissors) and <c>Play_RepairingCloth</c> audio automatically stop
        /// on completion or cancellation, then reopens the notebook.
        /// </summary>
        private bool TryLaunchNativeSewingProgressBar()
        {
            try
            {
                if (!InterfaceManager.TryGetPanel<Panel_GenericProgressBar>(out Panel_GenericProgressBar? progressBar) ||
                    progressBar == null)
                {
                    return false;
                }

                int notebookInstanceId = _activeGearInstanceId;
                string notebookGuid = _activeItemGuid;
                bool hasScissors = NotebookInventoryBridge.HasUsableScissors();
                int gameMinutes = hasScissors
                    ? ScissorsLogic.ComputeAcceleratedMinutes(20, Settings.Settings.Instance.scissorsSpeedBonusPercent, 5)
                    : 20;
                float realSeconds = hasScissors ? ScissorsSewDurationSeconds : DefaultSewDurationSeconds;
                bool ru = Patches.InventoryNotebookPatches.IsRussianLanguage();
                string label = NotebookLocalization.SewingPagesModalTitle(ru);

                // Close notebook and inventory so TimeOfDay is unpaused and progress bar runs cleanly
                CloseInternal(playCloseSound: false, applyCloseCooldown: false);
                if (InterfaceManager.TryGetPanel<Panel_Inventory>(out Panel_Inventory? invPanel) &&
                    invPanel != null && invPanel.IsEnabled())
                {
                    invPanel.Enable(false);
                }

                OnExitDelegate onExit = (Action<bool, bool, float>)((bool success, bool playerCancel, float _) =>
                {
                    try
                    {
                        if (!success || playerCancel)
                        {
                            if (CanSafelyReopenAfterWorldAction())
                            {
                                OpenNotebook(notebookInstanceId, notebookGuid);
                                ShowStatus(NotebookLocalization.SewingCancelledStatus(_isRussianUi), 2.5f);
                            }
                            return;
                        }

                        NotebookDocument doc = _saveManager.GetOrCreateNotebook(notebookGuid, notebookInstanceId);
                        bool sewed = NotebookInventoryBridge.TrySewExtraPaperStack(doc, out string msg);
                        if (sewed)
                        {
                            _saveManager.MarkNotebookDirty(notebookGuid, notebookInstanceId, doc);
                        }

                        if (CanSafelyReopenAfterWorldAction())
                        {
                            OpenNotebook(notebookInstanceId, notebookGuid);
                            ShowStatus(msg, 4.0f);
                        }
                    }
                    catch (Exception ex)
                    {
                        MelonLogger.Error($"[{BuildInfo.Name}] Sewing completion callback error: {ex.Message}");
                    }
                });

                progressBar.Launch(
                    label,
                    realSeconds,
                    gameMinutes,
                    0f,
                    "Play_RepairingCloth",
                    string.Empty,
                    supressHeavyBreathing: true,
                    skipRestoreInHands: false,
                    onExit);

                return true;
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"[{BuildInfo.Name}] Failed to launch native sewing progress bar: {ex.Message}");
                return false;
            }
        }

        private static bool CanSafelyReopenAfterWorldAction()
        {
            try
            {
                if (GameManager.IsMainMenuActive())
                {
                    return false;
                }

                if (GameManager.GetPlayerStruggleComponent()?.InStruggle() == true)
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

        private float GetSewProgress01() =>
            _isSewingPages
                ? Mathf.Clamp01((Time.realtimeSinceStartup - _sewStartTime) / Mathf.Max(0.1f, _sewDurationSeconds))
                : 0f;

        private void CancelSewPagesProgress()
        {
            if (!_isSewingPages)
            {
                return;
            }

            _isSewingPages = false;
            NotebookInventoryBridge.StopAudioLoop(ref _sewAudioId);
            NotebookInventoryBridge.PlayGuiClick();
            ShowStatus(NotebookLocalization.SewingCancelledStatus(_isRussianUi), 2.2f);
        }

        private void UpdateSewPagesProgress()
        {
            if (!_isSewingPages)
            {
                return;
            }

            if (_isTornPageMode || _activeNotebook == null)
            {
                _isSewingPages = false;
                NotebookInventoryBridge.StopAudioLoop(ref _sewAudioId);
                return;
            }

            if (Time.realtimeSinceStartup - _sewStartTime < _sewDurationSeconds)
            {
                return;
            }

            _isSewingPages = false;
            NotebookInventoryBridge.StopAudioLoop(ref _sewAudioId);

            if (NotebookInventoryBridge.TrySewExtraPaperStack(_activeNotebook, out string msg))
            {
                MarkActiveContentDirty();
                RefreshAvailableTools(force: true);
            }
            ShowStatus(msg);
        }

        private void HandleTearPageClicked()
        {
            if (_isTornPageMode || _activeNotebook == null || !_activeNotebook.HasPages || IsActionInProgress)
            {
                return;
            }

            if (Time.realtimeSinceStartup > _tearConfirmDeadline)
            {
                _tearConfirmDeadline = Time.realtimeSinceStartup + 3.5f;
                NotebookInventoryBridge.PlayGuiClick();
                ShowStatus(
                    NotebookLocalization.ConfirmTearStatus(
                        IsTwoPageSpreadActive,
                        _activeNotebook.CurrentPageIndex + 1,
                        _isRussianUi));
                return;
            }

            _tearConfirmDeadline = 0f;
            CancelTitleEdit(silent: true);
            CancelTransientNavigationEditorsOnAction();
            CloseActiveDropdown();
            TrimUncommittedClickPaddingPartial();
            ResetCanvasDragPartial();
            NotebookInventoryBridge.StopAudioLoop(ref _tearAudioId);
            _isTearingPage = true;
            _tearStartTime = Time.realtimeSinceStartup;
            _tearAudioId = NotebookInventoryBridge.StartPaperTearLoop();
        }

        private float GetTearProgress01() =>
            _isTearingPage
                ? Mathf.Clamp01((Time.realtimeSinceStartup - _tearStartTime) / TearDurationSeconds)
                : 0f;

        private void CancelTearPageProgress()
        {
            if (!_isTearingPage)
            {
                return;
            }

            _isTearingPage = false;
            NotebookInventoryBridge.StopAudioLoop(ref _tearAudioId);
            NotebookInventoryBridge.PlayGuiClick();
            ShowStatus(NotebookLocalization.TearingCancelledStatus(_isRussianUi), 2.2f);
        }

        private void UpdateTearPageProgress()
        {
            if (!_isTearingPage)
            {
                return;
            }

            if (_isTornPageMode || _activeNotebook == null || !_activeNotebook.HasPages)
            {
                _isTearingPage = false;
                NotebookInventoryBridge.StopAudioLoop(ref _tearAudioId);
                return;
            }

            if (Time.realtimeSinceStartup - _tearStartTime < TearDurationSeconds)
            {
                return;
            }

            _isTearingPage = false;
            NotebookInventoryBridge.StopAudioLoop(ref _tearAudioId);
            TrimUncommittedClickPaddingPartial();

            string msg = string.Empty;
            bool torn = _activeNotebook.TryTearOutCurrentPageAtomic(
                candidate => NotebookInventoryBridge.TrySpawnTornPageToInventory(candidate, _saveManager, out msg),
                out _);

            if (torn)
            {
                if (!_activeNotebook.HasPages)
                {
                    CloseSearchBar(silent: true);
                    CancelPageJumpEdit(silent: true);
                }

                MarkActiveContentDirty();
                OnPageChangedPartial();
            }

            if (!string.IsNullOrEmpty(msg))
            {
                ShowStatus(msg);
            }
        }

        private void ShowStatus(string message, float durationSeconds = 3.5f)
        {
            _statusMessage = message;
            _statusExpireTime = Time.realtimeSinceStartup + durationSeconds;
        }

        partial void OnPageChangedPartial();
        partial void OnSpreadFocusChangedPartial();
        partial void OnOverlayClosedPartial();
        partial void TrimUncommittedClickPaddingPartial();
        partial void ResetCanvasDragPartial();
        partial void UpdateTextAndInkInputPartial();
        partial void RenderPageCanvasAndTextPartial(Rect pageRect);
        partial void RenderSpreadPagesPartial(
            Rect leftPageRect,
            NotebookPageContent leftPage,
            int leftPageIndex,
            Rect rightPageRect,
            NotebookPageContent? rightPage,
            int rightPageIndex,
            int activePageIndex);
        partial void DisposeCanvasPartial();
    }
}
