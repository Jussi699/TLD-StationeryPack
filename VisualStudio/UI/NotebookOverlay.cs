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

        private bool _isOpen;
        private bool _isTornPageMode;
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
        private string _statusMessage = string.Empty;
        private float _statusExpireTime;

        public NotebookOverlay(StationerySaveManager saveManager)
        {
            _saveManager = saveManager;
        }

        public bool IsOpen => _isOpen;

        public bool IsTornPageMode => _isTornPageMode;

        public NotebookPageContent? ActivePage =>
            _isTornPageMode ? _activeTornPage : _activeNotebook?.CurrentPage;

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
            if (!string.IsNullOrEmpty(selected.GearName) &&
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

        public void Close()
        {
            if (!_isOpen)
            {
                return;
            }

            NotebookInventoryBridge.StopAudioLoop(ref _tearAudioId);
            ResetCanvasDragPartial();
            OnOverlayClosedPartial();

            _saveManager.FlushDirtyToDisk(purgeDestroyedFiles: false);
            _isOpen = false;
            _tearConfirmDeadline = 0f;
            _isTearingPage = false;
            _activeNotebook = null;
            _activeTornPage = null;
            _activeItemGuid = string.Empty;
            _activeGearInstanceId = 0;

            ReleaseInputLockOnClose();
            NotebookInventoryBridge.PlayNotebookCloseSound();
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
            _inventoryTools.Clear();
            _inventoryTools.AddRange(NotebookInventoryBridge.CaptureInventoryTools(out _hasPaperStackInInv, out _hasSewingKitInInv));

            // Keep current writing tool if still valid; otherwise pick the first usable writing instrument
            bool hasCurrentWriter = _inventoryTools.Any(t =>
                t.InstanceId == _selectedWritingToolInstanceId &&
                t.IsUsable &&
                GearNames.IsWritingInstrument(t.GearName));

            if (!hasCurrentWriter)
            {
                InventoryToolItem firstWriter = _inventoryTools.FirstOrDefault(static t =>
                    t.IsUsable && GearNames.IsWritingInstrument(t.GearName));
                _selectedWritingToolInstanceId = firstWriter.InstanceId;
                if (!string.IsNullOrEmpty(firstWriter.GearName) &&
                    GearNames.TryGetDefaultInkColor(firstWriter.GearName, out InkColor defCol))
                {
                    _activeInkColor = defCol;
                }
            }
            else
            {
                InventoryToolItem writer = GetSelectedWritingTool();
                IReadOnlyList<InkColor> supported = WritingToolResolver.GetSupportedInkColors(writer.GearName);
                if (supported.Count > 0 && !supported.Contains(_activeInkColor))
                {
                    _activeInkColor = supported[0];
                }
            }

            bool hasCurrentEraser = _inventoryTools.Any(t =>
                t.InstanceId == _selectedEraserInstanceId &&
                t.IsUsable &&
                GearNames.IsAnyEraserTool(t.GearName));

            if (!hasCurrentEraser)
            {
                ErasePermission defErase = WritingToolResolver.ResolveErasePermission(
                    Settings.Settings.Instance.stationeryMode,
                    Settings.Settings.Instance.allowErasingPenInSimplified,
                    _inventoryTools);
                _selectedEraserInstanceId = defErase.UsedToolInstanceId;
            }
        }

        private InventoryToolItem GetSelectedWritingTool() =>
            _inventoryTools.FirstOrDefault(t =>
                t.InstanceId == _selectedWritingToolInstanceId &&
                t.IsUsable &&
                GearNames.IsWritingInstrument(t.GearName));

        private ErasePermission GetCurrentErasePermission() =>
            WritingToolResolver.ResolveErasePermission(
                Settings.Settings.Instance.stationeryMode,
                Settings.Settings.Instance.allowErasingPenInSimplified,
                _inventoryTools,
                _selectedEraserInstanceId);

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

        private void MarkActiveContentDirty()
        {
            if (_isTornPageMode && _activeTornPage != null)
            {
                _saveManager.MarkTornPageDirty(_activeItemGuid, _activeGearInstanceId, _activeTornPage);
            }
            else if (!_isTornPageMode && _activeNotebook != null)
            {
                _saveManager.MarkNotebookDirty(_activeItemGuid, _activeGearInstanceId, _activeNotebook);
            }
        }

        private void TurnPage(int delta)
        {
            if (_isTornPageMode || _activeNotebook == null)
            {
                return;
            }

            ResetCanvasDragPartial();
            if (_activeNotebook.GoToPage(_activeNotebook.CurrentPageIndex + delta))
            {
                _tearConfirmDeadline = 0f;
                MarkActiveContentDirty();
                OnPageChangedPartial();
                NotebookInventoryBridge.PlayPaperTurnSound();
            }
        }

        private void HandleAddPaperStackClicked()
        {
            if (_isTornPageMode || _activeNotebook == null)
            {
                return;
            }

            if (NotebookInventoryBridge.TrySewExtraPaperStack(_activeNotebook, out string msg))
            {
                MarkActiveContentDirty();
                RefreshAvailableTools(force: true);
            }
            ShowStatus(msg);
        }

        private void HandleTearPageClicked()
        {
            if (_isTornPageMode || _activeNotebook == null || !_activeNotebook.HasPages || _isTearingPage)
            {
                return;
            }

            if (Time.realtimeSinceStartup > _tearConfirmDeadline)
            {
                _tearConfirmDeadline = Time.realtimeSinceStartup + 3.5f;
                NotebookInventoryBridge.PlayGuiClick();
                ShowStatus("Нажми «Точно вырвать?» ещё раз для подтверждения.");
                return;
            }

            _tearConfirmDeadline = 0f;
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
            ShowStatus("Вырывание страницы отменено.", 2.2f);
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

            if (_activeNotebook.TryTearOutCurrentPage(out NotebookPageContent? detached))
            {
                MarkActiveContentDirty();
                NotebookInventoryBridge.TrySpawnTornPageToInventory(detached, _saveManager, out string msg);
                OnPageChangedPartial();
                ShowStatus(msg);
            }
        }

        private void ShowStatus(string message, float durationSeconds = 3.5f)
        {
            _statusMessage = message;
            _statusExpireTime = Time.realtimeSinceStartup + durationSeconds;
        }

        partial void OnPageChangedPartial();
        partial void OnOverlayClosedPartial();
        partial void ResetCanvasDragPartial();
        partial void UpdateTextAndInkInputPartial();
        partial void RenderPageCanvasAndTextPartial(Rect pageRect);
        partial void DisposeCanvasPartial();
    }
}
