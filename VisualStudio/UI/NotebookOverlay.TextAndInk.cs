using System.Text;
using StationeryPack.Core;
using StationeryPack.Settings;
using GearNames = StationeryPack.Core.GearNames;

namespace StationeryPack.UI
{
    public sealed partial class NotebookOverlay
    {
        private const int CharsPerWearTick = 40;
        private static readonly string MultiLinePitchProbe = BuildPitchProbe(RuledPaperLayout.SampleLineCount);

        private readonly NotebookTextCursor _textCursor = new();
        private readonly NotebookCanvasBuffer _canvasBuffer = new();
        private readonly NotebookCanvasBuffer _rightCanvasBuffer = new();
        private string _leftBufferPageId = string.Empty;
        private string _rightBufferPageId = string.Empty;

        private GUIStyle? _richPageTextStyle;
        private GUIStyle? _measureLineStyle;
        private int _cachedFontSize;
        private float _cachedSingleLineHeight;
        private float _cachedLinePitch;
        private float _cachedCaretReserveWidth = 4f;
        private bool _lineMetricsMeasured;
        private string _cachedRichMarkup = string.Empty;
        private string _cachedInactiveMarkup = string.Empty;
        private readonly List<NotebookRenderedChunk> _cachedActiveChunks = new();
        private readonly List<NotebookRenderedChunk> _cachedInactiveChunks = new();
        private bool _cachedActiveUsesChunks;
        private bool _cachedInactiveUsesChunks;
        private string _inactiveMarkupPageId = string.Empty;
        private bool _markupDirty = true;
        private bool _inactiveMarkupDirty = true;
        private bool _lastCaretBlinkState;
        private float _caretBlinkPhaseOrigin;
        private bool _hasUncommittedClickPadding;

        private InkStroke? _activeStroke;
        private PagePoint _strikeStartPoint;
        private bool _isDraggingCanvas;
        private NotebookPageContent? _dragTargetPage;
        private NotebookCanvasBuffer? _dragTargetCanvas;
        private Rect _dragTargetPageRect;
        private int _typedCharsSinceWear;
        private bool _erasedDuringCurrentDrag;
        private ErasePermission _dragErasePermission;
        private bool _dragEraserBroke;
        private float _appliedEraseWearInDrag;
        private float _erasedPencilStrokeLengthInDrag;
        private float _erasedPenStrokeLengthInDrag;
        private int _erasedPencilTextCharsInDrag;
        private int _erasedPenTextCharsInDrag;

        partial void OnPageChangedPartial()
        {
            _hasUncommittedClickPadding = false;
            NotebookPageContent? page = ActivePage;
            _textCursor.ResetToEnd(page);
            _leftBufferPageId = string.Empty;
            _rightBufferPageId = string.Empty;
            _inactiveMarkupPageId = string.Empty;
            _markupDirty = true;
            _inactiveMarkupDirty = true;

            if (!IsTwoPageSpreadActive)
            {
                EnsureBufferSynced(_canvasBuffer, ref _leftBufferPageId, page);
            }
            else if (_activeNotebook is { HasPages: true })
            {
                SpreadVisiblePages vis = NotebookSpreadLayout.ResolveVisiblePages(
                    _activeNotebook.PageCount,
                    _activeNotebook.CurrentPageIndex,
                    isTwoPageSpread: true);
                EnsureBufferSynced(_canvasBuffer, ref _leftBufferPageId, _activeNotebook.Pages[vis.LeftPageIndex]);
                NotebookPageContent? rightPage = vis.HasRightPage ? _activeNotebook.Pages[vis.RightPageIndex] : null;
                EnsureBufferSynced(_rightCanvasBuffer, ref _rightBufferPageId, rightPage);
            }
            else
            {
                EnsureBufferSynced(_canvasBuffer, ref _leftBufferPageId, null);
                EnsureBufferSynced(_rightCanvasBuffer, ref _rightBufferPageId, null);
            }
        }

        partial void OnSpreadFocusChangedPartial()
        {
            _hasUncommittedClickPadding = false;
            _textCursor.ResetToEnd(ActivePage);
            _markupDirty = true;
            _inactiveMarkupDirty = true;
            _inactiveMarkupPageId = string.Empty;
        }

        private static void EnsureBufferSynced(
            NotebookCanvasBuffer buffer,
            ref string cachedPageId,
            NotebookPageContent? page)
        {
            string targetId = page?.PageId ?? string.Empty;
            if (cachedPageId == targetId)
            {
                return;
            }

            buffer.RebuildFromPage(page);
            cachedPageId = targetId;
        }

        private NotebookCanvasBuffer GetCanvasBufferForPage(NotebookPageContent page)
        {
            if (IsTwoPageSpreadActive &&
                !string.IsNullOrEmpty(_rightBufferPageId) &&
                page.PageId == _rightBufferPageId)
            {
                return _rightCanvasBuffer;
            }

            return _canvasBuffer;
        }

        partial void OnOverlayClosedPartial()
        {
            TrimUncommittedClickPaddingIfAny(ActivePage, keepThroughLine: 0);
            FlushPendingTypingWear();
        }

        partial void TrimUncommittedClickPaddingPartial()
        {
            TrimUncommittedClickPaddingIfAny(ActivePage, keepThroughLine: 0);
        }

        private void TrimUncommittedClickPaddingIfAny(NotebookPageContent? page, int keepThroughLine)
        {
            if (!_hasUncommittedClickPadding || page == null)
            {
                return;
            }

            _textCursor.TrimTrailingEmptyLines(page, keepThroughLine);
            _hasUncommittedClickPadding = false;
            _markupDirty = true;
        }

        partial void ResetCanvasDragPartial()
        {
            if (_activeStroke != null)
            {
                FinishActiveStroke();
            }

            if (_erasedDuringCurrentDrag)
            {
                FlushIncrementalEraseWear(finalFlush: true);
            }

            _isDraggingCanvas = false;
            _dragTargetPage = null;
            _dragTargetCanvas = null;
            _dragTargetPageRect = Rect.zero;
            _erasedDuringCurrentDrag = false;
            _dragErasePermission = default;
            _dragEraserBroke = false;
            _appliedEraseWearInDrag = 0f;
            _erasedPencilStrokeLengthInDrag = 0f;
            _erasedPenStrokeLengthInDrag = 0f;
            _erasedPencilTextCharsInDrag = 0;
            _erasedPenTextCharsInDrag = 0;
        }

        private void ResetCaretBlinkVisible()
        {
            _caretBlinkPhaseOrigin = Time.realtimeSinceStartup;
            _lastCaretBlinkState = true;
        }

        partial void UpdateTextAndInkInputPartial()
        {
            float elapsed = Mathf.Max(0f, Time.realtimeSinceStartup - _caretBlinkPhaseOrigin);
            _lastCaretBlinkState = ((int)(elapsed * 2f) & 1) == 0 && _activeTool == NotebookEditTool.WriteText;
        }

        partial void DisposeCanvasPartial()
        {
            _canvasBuffer.Dispose();
            _rightCanvasBuffer.Dispose();
            _leftBufferPageId = string.Empty;
            _rightBufferPageId = string.Empty;
            _inactiveMarkupPageId = string.Empty;
            _richPageTextStyle = null;
            _measureLineStyle = null;
            _lineMetricsMeasured = false;
        }

        partial void RenderPageCanvasAndTextPartial(Rect pageRect)
        {
            NotebookPageContent? page = ActivePage;
            if (page == null)
            {
                return;
            }

            EnsurePageTextStyle();
            EnsureBufferSynced(_canvasBuffer, ref _leftBufferPageId, page);

            RuledPaperLayout paperLayout = RuledPaperLayout.Compute(
                pageRect.width,
                pageRect.height,
                _cachedSingleLineHeight,
                _cachedLinePitch);

            // Draw pixel-sharp horizontal rules and vertical margin aligned with the active font's exact line pitch
            RenderPaperRuleGrid(pageRect, paperLayout);

            Rect textRect = ComputeTextRect(pageRect, paperLayout);

            int prevCaret = _textCursor.CaretIndex;
            _textCursor.ClampToVisibleLines(page, paperLayout.VisibleLineCount);
            if (_textCursor.CaretIndex != prevCaret)
            {
                _markupDirty = true;
            }

            if (!IsActionInProgress && !IsAnyDropdownOpen)
            {
                if (_pendingSurvivalStampInsert)
                {
                    _pendingSurvivalStampInsert = false;
                    InsertSurvivalDayAndLocationStamp(page, paperLayout);
                }
                HandlePageKeyboardEvents(page, paperLayout, _canvasBuffer);
                HandlePageMouseEvents(page, pageRect, textRect, paperLayout, _canvasBuffer);
            }

            if (_markupDirty)
            {
                RebuildPageTextRenderCache(
                    page,
                    paperLayout.VisibleLineCount,
                    out _cachedRichMarkup,
                    _cachedActiveChunks,
                    out _cachedActiveUsesChunks);
                _markupDirty = false;
            }

            bool uploadNow = Event.current != null && Event.current.type == EventType.Repaint;
            if (!_isTornPageMode && _activeNotebook != null)
            {
                RenderPageSearchHighlights(page, _activeNotebook.CurrentPageIndex, textRect, paperLayout);
            }
            DrawCachedPageText(textRect, paperLayout, _cachedRichMarkup, _cachedActiveChunks, _cachedActiveUsesChunks);
            DrawTextCaretOverlay(page, textRect, paperLayout);
            GUI.DrawTexture(pageRect, _canvasBuffer.GetTexture(uploadIfDirty: uploadNow));

            RenderToolOverlayCursor(pageRect);
        }

        partial void RenderSpreadPagesPartial(
            Rect leftPageRect,
            NotebookPageContent leftPage,
            int leftPageIndex,
            Rect rightPageRect,
            NotebookPageContent? rightPage,
            int rightPageIndex,
            int activePageIndex)
        {
            EnsurePageTextStyle();
            EnsureBufferSynced(_canvasBuffer, ref _leftBufferPageId, leftPage);
            EnsureBufferSynced(_rightCanvasBuffer, ref _rightBufferPageId, rightPage);

            RuledPaperLayout leftLayout = RuledPaperLayout.Compute(
                leftPageRect.width,
                leftPageRect.height,
                _cachedSingleLineHeight,
                _cachedLinePitch);
            RuledPaperLayout rightLayout = RuledPaperLayout.Compute(
                rightPageRect.width,
                rightPageRect.height,
                _cachedSingleLineHeight,
                _cachedLinePitch);

            RenderPaperRuleGrid(leftPageRect, leftLayout);
            if (rightPage != null)
            {
                RenderPaperRuleGrid(rightPageRect, rightLayout);
            }

            Rect leftTextRect = ComputeTextRect(leftPageRect, leftLayout);
            Rect rightTextRect = ComputeTextRect(rightPageRect, rightLayout);

            bool rightIsActive = rightPage != null && activePageIndex == rightPageIndex;
            NotebookPageContent activePage = rightIsActive ? rightPage! : leftPage;
            NotebookCanvasBuffer activeBuffer = rightIsActive ? _rightCanvasBuffer : _canvasBuffer;
            RuledPaperLayout activeLayout = rightIsActive ? rightLayout : leftLayout;

            int prevCaret = _textCursor.CaretIndex;
            _textCursor.ClampToVisibleLines(activePage, activeLayout.VisibleLineCount);
            if (_textCursor.CaretIndex != prevCaret)
            {
                _markupDirty = true;
            }

            if (!IsActionInProgress && !IsAnyDropdownOpen)
            {
                if (_pendingSurvivalStampInsert)
                {
                    _pendingSurvivalStampInsert = false;
                    InsertSurvivalDayAndLocationStamp(activePage, activeLayout);
                }
                HandlePageKeyboardEvents(activePage, activeLayout, activeBuffer);
                HandleSpreadMouseEvents(
                    leftPage, leftPageIndex, leftPageRect, leftTextRect, leftLayout,
                    rightPage, rightPageIndex, rightPageRect, rightTextRect, rightLayout,
                    ref activePageIndex);
            }

            // Re-evaluate active side in case a MouseDown click switched focus between left and right sheets
            rightIsActive = rightPage != null && activePageIndex == rightPageIndex;
            activePage = rightIsActive ? rightPage! : leftPage;
            NotebookPageContent? inactivePage = rightIsActive ? leftPage : rightPage;

            if (_markupDirty)
            {
                RebuildPageTextRenderCache(
                    activePage,
                    activeLayout.VisibleLineCount,
                    out _cachedRichMarkup,
                    _cachedActiveChunks,
                    out _cachedActiveUsesChunks);
                _markupDirty = false;
            }

            if (inactivePage != null)
            {
                if (_inactiveMarkupDirty || _inactiveMarkupPageId != inactivePage.PageId)
                {
                    RuledPaperLayout inactiveLayout = rightIsActive ? leftLayout : rightLayout;
                    RebuildPageTextRenderCache(
                        inactivePage,
                        inactiveLayout.VisibleLineCount,
                        out _cachedInactiveMarkup,
                        _cachedInactiveChunks,
                        out _cachedInactiveUsesChunks);
                    _inactiveMarkupPageId = inactivePage.PageId;
                    _inactiveMarkupDirty = false;
                }
            }
            else
            {
                _cachedInactiveMarkup = string.Empty;
                _cachedInactiveChunks.Clear();
                _cachedInactiveUsesChunks = false;
                _inactiveMarkupPageId = string.Empty;
                _inactiveMarkupDirty = false;
            }

            bool uploadNow = Event.current != null && Event.current.type == EventType.Repaint;
            RenderPageSearchHighlights(leftPage, leftPageIndex, leftTextRect, leftLayout);
            if (rightIsActive)
            {
                DrawCachedPageText(leftTextRect, leftLayout, _cachedInactiveMarkup, _cachedInactiveChunks, _cachedInactiveUsesChunks);
            }
            else
            {
                DrawCachedPageText(leftTextRect, leftLayout, _cachedRichMarkup, _cachedActiveChunks, _cachedActiveUsesChunks);
                DrawTextCaretOverlay(leftPage, leftTextRect, leftLayout);
            }
            GUI.DrawTexture(leftPageRect, _canvasBuffer.GetTexture(uploadIfDirty: uploadNow));

            if (rightPage != null)
            {
                RenderPageSearchHighlights(rightPage, rightPageIndex, rightTextRect, rightLayout);
                if (rightIsActive)
                {
                    DrawCachedPageText(rightTextRect, rightLayout, _cachedRichMarkup, _cachedActiveChunks, _cachedActiveUsesChunks);
                    DrawTextCaretOverlay(rightPage, rightTextRect, rightLayout);
                }
                else
                {
                    DrawCachedPageText(rightTextRect, rightLayout, _cachedInactiveMarkup, _cachedInactiveChunks, _cachedInactiveUsesChunks);
                }
                GUI.DrawTexture(rightPageRect, _rightCanvasBuffer.GetTexture(uploadIfDirty: uploadNow));
            }

            // Render active stroke preview or eraser zone ring over whichever visible sheet is targeted
            if (!IsActionInProgress && !IsAnyDropdownOpen)
            {
                if (_isDraggingCanvas &&
                    _activeTool == NotebookEditTool.StrikeThrough &&
                    _activeStroke is { Points.Count: >= 1 } &&
                    _dragTargetPageRect.width > 1f)
                {
                    Vector2 mouseGui = GetMouseGuiPosition();
                    if (TryToNormalizedPagePoint(_dragTargetPageRect, mouseGui, out PagePoint curPt))
                    {
                        DrawPreviewStrikeCursor(_dragTargetPageRect, _strikeStartPoint, curPt);
                    }
                }
                else if (_activeTool == NotebookEditTool.Erase && _eraserRingTex != null)
                {
                    Vector2 mouseGui = GetMouseGuiPosition();
                    if (leftPageRect.Contains(mouseGui))
                    {
                        DrawEraserZoneCursor(leftPageRect);
                    }
                    else if (rightPage != null && rightPageRect.Contains(mouseGui))
                    {
                        DrawEraserZoneCursor(rightPageRect);
                    }
                }
            }
        }

        private static Rect ComputeTextRect(Rect pageRect, in RuledPaperLayout paperLayout) =>
            new(
                Mathf.Round(pageRect.x + paperLayout.TextLeftOffset),
                Mathf.Round(pageRect.y + paperLayout.TextTopOffset),
                paperLayout.TextWidth,
                paperLayout.TextHeight);

        private void RenderToolOverlayCursor(Rect pageRect)
        {
            if (IsActionInProgress || IsAnyDropdownOpen)
            {
                return;
            }

            if (_isDraggingCanvas && _activeTool == NotebookEditTool.StrikeThrough && _activeStroke is { Points.Count: >= 1 })
            {
                Vector2 mouseGui = GetMouseGuiPosition();
                if (TryToNormalizedPagePoint(pageRect, mouseGui, out PagePoint curPt))
                {
                    DrawPreviewStrikeCursor(pageRect, _strikeStartPoint, curPt);
                }
            }
            else if (_activeTool == NotebookEditTool.Erase && _eraserRingTex != null)
            {
                DrawEraserZoneCursor(pageRect);
            }
        }

        private void HandleSpreadMouseEvents(
            NotebookPageContent leftPage,
            int leftPageIndex,
            Rect leftPageRect,
            Rect leftTextRect,
            in RuledPaperLayout leftLayout,
            NotebookPageContent? rightPage,
            int rightPageIndex,
            Rect rightPageRect,
            Rect rightTextRect,
            in RuledPaperLayout rightLayout,
            ref int activePageIndex)
        {
            Event? ev = Event.current;
            if (ev == null)
            {
                return;
            }

            // Finish any in-progress stroke or erase on the exact sheet where the drag started
            if (ev.rawType == EventType.MouseUp && ev.button == 0 && _isDraggingCanvas)
            {
                if (_activeTool == NotebookEditTool.StrikeThrough &&
                    _activeStroke != null &&
                    _dragTargetCanvas != null &&
                    _dragTargetPageRect.width > 1f)
                {
                    if (TryToNormalizedPagePoint(_dragTargetPageRect, ev.mousePosition, out PagePoint endPt))
                    {
                        _activeStroke.Points.Add(endPt);
                        _dragTargetCanvas.DrawSegmentIncremental(_strikeStartPoint, endPt, _activeStroke.Color, _activeStroke.Thickness);
                    }
                }
                ResetCanvasDragPartial();
                ev.Use();
                return;
            }

            // Continue an active drag strictly against its originating sheet
            if (ev.type == EventType.MouseDrag && ev.button == 0 && _isDraggingCanvas && _dragTargetPage != null && _dragTargetCanvas != null)
            {
                bool draggingRight = rightPage != null && ReferenceEquals(_dragTargetPage, rightPage);
                Rect targetRect = draggingRight ? rightPageRect : leftPageRect;
                Rect targetTextRect = draggingRight ? rightTextRect : leftTextRect;
                RuledPaperLayout targetLayout = draggingRight ? rightLayout : leftLayout;
                HandlePageMouseEvents(_dragTargetPage, targetRect, targetTextRect, targetLayout, _dragTargetCanvas);
                return;
            }

            if (leftPageRect.Contains(ev.mousePosition))
            {
                if (ev.type == EventType.MouseDown && ev.button == 0 && activePageIndex != leftPageIndex)
                {
                    if (FocusVisibleSpreadPage(leftPageIndex))
                    {
                        activePageIndex = leftPageIndex;
                    }
                }

                HandlePageMouseEvents(
                    leftPage,
                    leftPageRect,
                    leftTextRect,
                    leftLayout,
                    _canvasBuffer);
                return;
            }

            if (rightPage != null && rightPageRect.Contains(ev.mousePosition))
            {
                if (ev.type == EventType.MouseDown && ev.button == 0 && activePageIndex != rightPageIndex)
                {
                    if (FocusVisibleSpreadPage(rightPageIndex))
                    {
                        activePageIndex = rightPageIndex;
                    }
                }

                HandlePageMouseEvents(
                    rightPage,
                    rightPageRect,
                    rightTextRect,
                    rightLayout,
                    _rightCanvasBuffer);
            }
        }

        private void HandlePageKeyboardEvents(
            NotebookPageContent page,
            in RuledPaperLayout paperLayout,
            NotebookCanvasBuffer activeCanvas)
        {
            Event? ev = Event.current;
            if (ev == null || ev.type != EventType.KeyDown)
            {
                return;
            }

            // Prevent IMGUI toolbar buttons from hijacking Space/Return keyboard focus
            GUIUtility.keyboardControl = 0;

            if (Time.realtimeSinceStartup < _suppressTypingUntil)
            {
                ev.Use();
                return;
            }

            // Page navigation shortcuts in Notebook mode
            if (!_isTornPageMode)
            {
                if (ev.keyCode == KeyCode.PageUp)
                {
                    TurnPage(-1);
                    ev.Use();
                    return;
                }
                if (ev.keyCode == KeyCode.PageDown)
                {
                    TurnPage(1);
                    ev.Use();
                    return;
                }
            }

            bool ctrl = ev.control || ev.command;

            // Clipboard Copy (Ctrl+C) works even in read-only mode
            if (ctrl && ev.keyCode == KeyCode.C)
            {
                GUIUtility.systemCopyBuffer = page.GetPlainText();
                ShowStatus(NotebookLocalization.PageCopiedToClipboard(_isRussianUi));
                ev.Use();
                return;
            }

            // Ribbon Bookmark toggle / move on current page (Ctrl+B) works in any tool or read-only mode
            if (!_isTornPageMode && ctrl && ev.keyCode == KeyCode.B)
            {
                HandleToggleOrMoveBookmarkOnCurrentPage();
                ev.Use();
                return;
            }

            if (_activeTool != NotebookEditTool.WriteText &&
                _activeTool != NotebookEditTool.StrikeThrough &&
                _activeTool != NotebookEditTool.Erase)
            {
                return;
            }

            int maxVisibleLines = paperLayout.VisibleLineCount;

            // Cursor navigation keys (clamped strictly inside visible ruled lines)
            switch (ev.keyCode)
            {
                case KeyCode.LeftArrow:
                    _textCursor.MoveHorizontal(page, -1);
                    _textCursor.ClampToVisibleLines(page, maxVisibleLines);
                    ResetCaretBlinkVisible();
                    _markupDirty = true;
                    ev.Use();
                    return;
                case KeyCode.RightArrow:
                    _textCursor.MoveHorizontal(page, 1);
                    _textCursor.ClampToVisibleLines(page, maxVisibleLines);
                    ResetCaretBlinkVisible();
                    _markupDirty = true;
                    ev.Use();
                    return;
                case KeyCode.UpArrow:
                    _textCursor.MoveVertical(page, -1);
                    _textCursor.ClampToVisibleLines(page, maxVisibleLines);
                    ResetCaretBlinkVisible();
                    _markupDirty = true;
                    ev.Use();
                    return;
                case KeyCode.DownArrow:
                    if (NotebookPageBounds.GetLineIndexAt(page.GetPlainText(), _textCursor.CaretIndex) + 1 < maxVisibleLines)
                    {
                        _textCursor.MoveVertical(page, 1);
                        _textCursor.ClampToVisibleLines(page, maxVisibleLines);
                        ResetCaretBlinkVisible();
                        _markupDirty = true;
                    }
                    ev.Use();
                    return;
                case KeyCode.Home:
                    _textCursor.MoveToLineStart(page);
                    _textCursor.ClampToVisibleLines(page, maxVisibleLines);
                    ResetCaretBlinkVisible();
                    _markupDirty = true;
                    ev.Use();
                    return;
                case KeyCode.End:
                    _textCursor.MoveToLineEnd(page);
                    _textCursor.ClampToVisibleLines(page, maxVisibleLines);
                    ResetCaretBlinkVisible();
                    _markupDirty = true;
                    ev.Use();
                    return;
            }

            // Backspace / Delete handling
            if (ev.keyCode is KeyCode.Backspace or KeyCode.Delete)
            {
                // In StrikeThrough mode (or Ctrl+Backspace), cross out permanent pen text instead of erasing
                if (_activeTool == NotebookEditTool.StrikeThrough || (ctrl && ev.keyCode == KeyCode.Backspace))
                {
                    if (!TryResolveActiveWriter(out InventoryToolItem strikeWriter, out _))
                    {
                        ShowStatus(NotebookLocalization.NeedWriterForStrikeThrough(_isRussianUi));
                        ev.Use();
                        return;
                    }

                    int struck = _textCursor.StrikeOutPreviousToken(page, wholeWord: ctrl);
                    if (struck > 0)
                    {
                        RegisterTypedCharactersWear(strikeWriter, struck);
                        MarkActiveContentDirty();
                        _markupDirty = true;
                    }
                    ev.Use();
                    return;
                }

                ErasePermission perm = GetCurrentErasePermission();
                string layoutBeforeDelete = page.GetLayoutText();
                string plainBeforeDelete = page.GetPlainText();
                int deleteTargetIdx = ev.keyCode == KeyCode.Backspace
                    ? _textCursor.CaretIndex - 1
                    : _textCursor.CaretIndex;
                int maxVisibleCaret = NotebookPageBounds.GetMaxCaretIndexForVisibleLines(layoutBeforeDelete, maxVisibleLines);
                float maxLineWidth = Mathf.Max(20f, paperLayout.TextWidth - _cachedCaretReserveWidth);

                if (ev.keyCode == KeyCode.Delete && deleteTargetIdx >= maxVisibleCaret)
                {
                    ev.Use();
                    return;
                }

                if (deleteTargetIdx >= 0 &&
                    deleteTargetIdx < layoutBeforeDelete.Length &&
                    layoutBeforeDelete[deleteTargetIdx] == '\n' &&
                    !NotebookPageBounds.CanRemoveNewlineWithinWidth(
                        layoutBeforeDelete,
                        deleteTargetIdx,
                        maxLineWidth,
                        MeasurePlainLineWidth))
                {
                    ShowStatus(NotebookLocalization.LineAboveFull(_isRussianUi), 1.5f);
                    ev.Use();
                    return;
                }

                bool targetIsVisibleInkOrGraphite = deleteTargetIdx >= 0 &&
                    deleteTargetIdx < plainBeforeDelete.Length &&
                    !char.IsWhiteSpace(plainBeforeDelete[deleteTargetIdx]);

                bool ok = ev.keyCode == KeyCode.Backspace
                    ? _textCursor.TryBackspace(
                        page, perm.CanErasePencil, perm.CanErasePen, perm.LeavesPaperScuffOnPen,
                        out bool erasedPen, out bool blockedPen)
                    : _textCursor.TryDeleteForward(
                        page, perm.CanErasePencil, perm.CanErasePen, perm.LeavesPaperScuffOnPen,
                        out erasedPen, out blockedPen);

                if (ok)
                {
                    _hasUncommittedClickPadding = false;
                    if (targetIsVisibleInkOrGraphite && perm.RequiresInventoryItem && perm.UsedToolInstanceId != 0)
                    {
                        float cost = erasedPen ? perm.ConditionCostOnPen : perm.ConditionCostOnPencil;
                        NotebookInventoryBridge.ApplyToolWear(perm.UsedToolInstanceId, cost);
                    }
                    if (erasedPen && perm.LeavesPaperScuffOnPen)
                    {
                        activeCanvas.RebuildFromPage(page);
                    }
                    MarkActiveContentDirty();
                    _markupDirty = true;
                }
                else if (blockedPen)
                {
                    ShowStatus(NotebookLocalization.PenInkRequiresSandEraser(_isRussianUi));
                }
                else if (!perm.CanEraseAnything)
                {
                    ShowStatus(NotebookLocalization.NoEraserInInventoryStatus(_isRussianUi));
                }

                ev.Use();
                return;
            }

            if (_activeTool != NotebookEditTool.WriteText)
            {
                return;
            }

            // Clipboard Paste (Ctrl+V)
            if (ctrl && ev.keyCode == KeyCode.V)
            {
                string clip = SanitizeClipboardText(GUIUtility.systemCopyBuffer);
                if (!string.IsNullOrEmpty(clip))
                {
                    TryInsertTypedString(page, clip, paperLayout);
                }
                ev.Use();
                return;
            }

            if (ev.keyCode is KeyCode.Return or KeyCode.KeypadEnter)
            {
                TryInsertTypedString(page, "\n", paperLayout);
                ev.Use();
                return;
            }

            if (ev.keyCode == KeyCode.Tab)
            {
                TryInsertTypedString(page, "    ", paperLayout);
                ev.Use();
                return;
            }

            if (!ctrl && !ev.alt && ev.character != '\0' && !char.IsControl(ev.character))
            {
                TryInsertTypedString(page, ev.character.ToString(), paperLayout);
                ev.Use();
                return;
            }

            if (ev.keyCode != KeyCode.None)
            {
                ev.Use();
            }
        }

        private void HandlePageMouseEvents(
            NotebookPageContent page,
            Rect pageRect,
            Rect textRect,
            in RuledPaperLayout paperLayout,
            NotebookCanvasBuffer targetCanvas)
        {
            Event? ev = Event.current;
            if (ev == null)
            {
                return;
            }

            if (ev.rawType == EventType.MouseUp && ev.button == 0 && _isDraggingCanvas)
            {
                if (_activeTool == NotebookEditTool.StrikeThrough && _activeStroke != null)
                {
                    if (TryToNormalizedPagePoint(pageRect, ev.mousePosition, out PagePoint endPt))
                    {
                        _activeStroke.Points.Add(endPt);
                        targetCanvas.DrawSegmentIncremental(_strikeStartPoint, endPt, _activeStroke.Color, _activeStroke.Thickness);
                    }
                }
                ResetCanvasDragPartial();
                ev.Use();
                return;
            }

            if (!pageRect.Contains(ev.mousePosition))
            {
                return;
            }

            // Scroll wheel adjusts brush thickness in drawing/erasing modes
            if (ev.type == EventType.ScrollWheel && _activeTool != NotebookEditTool.WriteText)
            {
                BrushThickness = Mathf.Clamp(BrushThickness - ev.delta.y * 0.35f, 1.5f, 8.0f);
                ShowStatus(NotebookLocalization.BrushThicknessStatus(BrushThickness, _isRussianUi), 1.5f);
                ev.Use();
                return;
            }

            if (ev.type == EventType.MouseDown && ev.button == 0 && _activeTool == NotebookEditTool.WriteText)
            {
                PlaceCaretAtMousePosition(page, textRect, paperLayout, ev.mousePosition);
                ev.Use();
                return;
            }

            if (!TryToNormalizedPagePoint(pageRect, ev.mousePosition, out PagePoint normPt))
            {
                return;
            }

            if (ev.type == EventType.MouseDown && ev.button == 0)
            {
                if (_activeTool is NotebookEditTool.FreehandDraw or NotebookEditTool.StrikeThrough)
                {
                    if (!TryResolveActiveWriter(out _, out WritingInstrumentKind instKind))
                    {
                        ShowStatus(NotebookLocalization.NoWriterShortStatus(_isRussianUi));
                        ev.Use();
                        return;
                    }

                    _isDraggingCanvas = true;
                    _dragTargetPage = page;
                    _dragTargetCanvas = targetCanvas;
                    _dragTargetPageRect = pageRect;
                    _strikeStartPoint = normPt;
                    _activeStroke = new InkStroke
                    {
                        Color = _activeInkColor,
                        Instrument = instKind,
                        Thickness = BrushThickness,
                        Points = new List<PagePoint> { normPt }
                    };

                    if (_activeTool == NotebookEditTool.FreehandDraw)
                    {
                        targetCanvas.DrawSegmentIncremental(normPt, normPt, _activeInkColor, BrushThickness);
                    }
                    ev.Use();
                }
                else if (_activeTool == NotebookEditTool.Erase)
                {
                    _isDraggingCanvas = true;
                    _dragTargetPage = page;
                    _dragTargetCanvas = targetCanvas;
                    _dragTargetPageRect = pageRect;
                    _erasedDuringCurrentDrag = false;
                    _dragErasePermission = GetCurrentErasePermission();
                    _dragEraserBroke = false;
                    _appliedEraseWearInDrag = 0f;
                    _erasedPencilStrokeLengthInDrag = 0f;
                    _erasedPenStrokeLengthInDrag = 0f;
                    _erasedPencilTextCharsInDrag = 0;
                    _erasedPenTextCharsInDrag = 0;
                    ApplyCanvasEraseAt(page, normPt, pageRect, textRect, paperLayout, ev.mousePosition, targetCanvas);
                    ev.Use();
                }
            }
            else if (ev.type == EventType.MouseDrag && ev.button == 0 && _isDraggingCanvas)
            {
                if (_activeTool == NotebookEditTool.FreehandDraw && _activeStroke != null)
                {
                    PagePoint prev = _activeStroke.Points[^1];
                    if (prev.DistanceSquaredTo(normPt) >= 0.000004f)
                    {
                        _activeStroke.Points.Add(normPt);
                        targetCanvas.DrawSegmentIncremental(prev, normPt, _activeStroke.Color, _activeStroke.Thickness);
                    }
                    ev.Use();
                }
                else if (_activeTool == NotebookEditTool.Erase)
                {
                    ApplyCanvasEraseAt(page, normPt, pageRect, textRect, paperLayout, ev.mousePosition, targetCanvas);
                    ev.Use();
                }
            }
        }

        private void TryInsertTypedString(NotebookPageContent page, string text, in RuledPaperLayout paperLayout)
        {
            if (!TryResolveActiveWriter(out InventoryToolItem writer, out WritingInstrumentKind instKind))
            {
                ShowStatus(NotebookLocalization.NeedWriterToTypeStatus(_isRussianUi));
                return;
            }

            bool cleanedTrailingErased = page.TrimTrailingErasedPlaceholders();
            float maxLineWidth = Mathf.Max(20f, paperLayout.TextWidth - _cachedCaretReserveWidth);
            int insertedCount = _textCursor.TryInsertBoundedAtCaret(
                page,
                text,
                _activeInkColor,
                instKind,
                paperLayout.VisibleLineCount,
                maxLineWidth,
                MeasurePlainLineWidth,
                out int visibleInsertedCount,
                out TextInsertLimitReason limitReason);

            if (insertedCount > 0 || cleanedTrailingErased)
            {
                if (insertedCount > 0)
                {
                    _hasUncommittedClickPadding = false;
                    if (visibleInsertedCount > 0)
                    {
                        RegisterTypedCharactersWear(writer, visibleInsertedCount);
                    }
                    ResetCaretBlinkVisible();
                }

                MarkActiveContentDirty();
                _markupDirty = true;
            }

            if (limitReason == TextInsertLimitReason.PageBottomReached)
            {
                ShowStatus(NotebookLocalization.PageBottomReachedStatus(_isTornPageMode, _isRussianUi), 1.8f);
            }
            else if (limitReason == TextInsertLimitReason.LineWidthReached && insertedCount == 0)
            {
                ShowStatus(NotebookLocalization.LineRightMarginReachedStatus(_isRussianUi), 1.5f);
            }
        }

        private void InsertSurvivalDayAndLocationStamp(NotebookPageContent page, in RuledPaperLayout paperLayout)
        {
            if (!TryResolveActiveWriter(out _, out _))
            {
                NotebookInventoryBridge.PlayGuiError();
                ShowStatus(NotebookLocalization.NeedWriterToTypeStatus(_isRussianUi));
                return;
            }

            if (_activeTool != NotebookEditTool.WriteText)
            {
                ResetCanvasDragPartial();
                _activeTool = NotebookEditTool.WriteText;
            }

            page.TrimTrailingErasedPlaceholders();
            _textCursor.ClampToVisibleLines(page, paperLayout.VisibleLineCount);

            NotebookInventoryBridge.GetCurrentSurvivalDayAndLocation(
                out int dayNumber,
                out string locationName,
                out string fallbackRegionName);
            _cachedSurvivalDay = dayNumber;
            _cachedDayStampButtonLabel = NotebookLocalization.DayStampButtonLabel(dayNumber, _isRussianUi);

            List<string> candidates = NotebookLocalization.BuildSurvivalStampCandidates(
                dayNumber,
                locationName,
                fallbackRegionName,
                _isRussianUi);

            string plain = page.GetPlainText();
            string layoutText = page.GetLayoutText();
            int safeCaret = Math.Clamp(_textCursor.CaretIndex, 0, plain.Length);
            NotebookPageBounds.GetLineBoundsAt(plain, safeCaret, out int lineStart, out int lineEnd);

            string linePrefixPlain = plain[lineStart..safeCaret];
            bool hasLetterOrDigitBeforeCaret = false;
            for (int i = 0; i < linePrefixPlain.Length; i++)
            {
                if (char.IsLetterOrDigit(linePrefixPlain[i]))
                {
                    hasLetterOrDigitBeforeCaret = true;
                    break;
                }
            }

            float maxLineWidth = Mathf.Max(20f, paperLayout.TextWidth - _cachedCaretReserveWidth);
            string chosenStamp = candidates[^1];

            if (hasLetterOrDigitBeforeCaret)
            {
                for (int i = 0; i < candidates.Count; i++)
                {
                    if (NotebookPageBounds.MeasureLayoutPrefixWidth(candidates[i], MeasurePlainLineWidth) <= maxLineWidth)
                    {
                        chosenStamp = candidates[i];
                        break;
                    }
                }

                NotebookInventoryBridge.PlayGuiClick();
                TryInsertTypedString(page, "\n" + chosenStamp, paperLayout);
                return;
            }

            int safeLayoutStart = Math.Min(lineStart, layoutText.Length);
            int safeLayoutCaret = Math.Min(safeCaret, layoutText.Length);
            string prefixLayout = layoutText[safeLayoutStart..safeLayoutCaret];
            string suffixPlain = plain[safeCaret..lineEnd];
            float suffixWidth = string.IsNullOrWhiteSpace(suffixPlain)
                ? 0f
                : NotebookPageBounds.MeasureLayoutPrefixWidth(suffixPlain, MeasurePlainLineWidth);

            for (int i = 0; i < candidates.Count; i++)
            {
                float candidateW = NotebookPageBounds.MeasureLayoutPrefixWidth(
                    prefixLayout + candidates[i],
                    MeasurePlainLineWidth) + suffixWidth;
                if (candidateW <= maxLineWidth)
                {
                    chosenStamp = candidates[i];
                    break;
                }
            }

            NotebookInventoryBridge.PlayGuiClick();
            TryInsertTypedString(page, chosenStamp, paperLayout);
        }

        private void PlaceCaretAtMousePosition(
            NotebookPageContent page,
            Rect textRect,
            in RuledPaperLayout paperLayout,
            Vector2 mousePos)
        {
            float localX = mousePos.x - textRect.x;
            float localY = mousePos.y - textRect.y;

            int maxVisibleLines = Math.Max(1, paperLayout.VisibleLineCount);
            int clickedLine = Math.Clamp(
                (int)MathF.Floor(localY / MathF.Max(1f, paperLayout.LinePitch)),
                0,
                maxVisibleLines - 1);

            // Clean up any previous click-added blank lines below the newly clicked row
            if (_hasUncommittedClickPadding)
            {
                _textCursor.TrimTrailingEmptyLines(page, clickedLine);
            }

            string layoutText = page.GetLayoutText();
            int existingLines = NotebookPageBounds.CountLines(layoutText);

            if (clickedLine >= existingLines)
            {
                int added = _textCursor.EnsureLineAndMoveCaret(page, clickedLine, maxVisibleLines, _activeInkColor);
                if (added > 0)
                {
                    _hasUncommittedClickPadding = true;
                }
                ResetCaretBlinkVisible();
                _markupDirty = true;
                return;
            }

            int targetIndex = NotebookPageBounds.ResolveCaretIndexAtPoint(
                layoutText,
                localX,
                localY,
                paperLayout,
                MeasurePlainLineWidth);

            _textCursor.SetCaretIndex(page, targetIndex, maxVisibleLines);
            ResetCaretBlinkVisible();
        }

        private void RebuildPageTextRenderCache(
            NotebookPageContent page,
            int maxVisibleLines,
            out string fullMarkup,
            List<NotebookRenderedChunk> chunks,
            out bool useChunks)
        {
            if (page.HasAnyErasedRuns())
            {
                fullMarkup = string.Empty;
                _textCursor.BuildSegmentedRenderChunks(page, maxVisibleLines, MeasurePlainLineWidth, chunks);
                useChunks = true;
            }
            else
            {
                chunks.Clear();
                fullMarkup = _textCursor.BuildRichTextMarkup(page, showCaret: false);
                useChunks = false;
            }
        }

        private void DrawCachedPageText(
            Rect textRect,
            in RuledPaperLayout paperLayout,
            string fullMarkup,
            List<NotebookRenderedChunk> chunks,
            bool useChunks)
        {
            if (!useChunks)
            {
                GUI.Label(textRect, fullMarkup, _richPageTextStyle);
                return;
            }

            float lineHeight = Mathf.Max(_cachedSingleLineHeight + 6f, paperLayout.LinePitch + 4f);
            for (int i = 0; i < chunks.Count; i++)
            {
                NotebookRenderedChunk chunk = chunks[i];
                float drawX = Mathf.Round(textRect.x + chunk.LocalX);
                float drawY = Mathf.Round(textRect.y + chunk.LineIndex * paperLayout.LinePitch);
                float drawW = textRect.xMax - drawX;
                if (drawW > 1f)
                {
                    GUI.Label(new Rect(drawX, drawY, drawW, lineHeight), chunk.RichMarkup, _richPageTextStyle);
                }
            }
        }

        private void DrawTextCaretOverlay(NotebookPageContent page, Rect textRect, in RuledPaperLayout paperLayout)
        {
            if (_caretTex == null ||
                _activeTool != NotebookEditTool.WriteText ||
                IsActionInProgress ||
                !_lastCaretBlinkState)
            {
                return;
            }

            (float localX, float localY) = NotebookPageBounds.ResolveCaretLocalPosition(
                page,
                _textCursor.CaretIndex,
                paperLayout,
                MeasurePlainLineWidth);

            float caretHeight = Mathf.Max(12f, Mathf.Round(_cachedSingleLineHeight * 0.90f));
            float caretX = Mathf.Min(Mathf.Round(textRect.x + localX), textRect.xMax - 2f);
            float caretY = Mathf.Round(textRect.y + localY + Mathf.Max(0f, (_cachedSingleLineHeight - caretHeight) * 0.45f));
            GUI.DrawTexture(new Rect(caretX, caretY, 2f, caretHeight), _caretTex);
        }

        private float MeasurePlainLineWidth(string lineText)
        {
            if (string.IsNullOrEmpty(lineText))
            {
                return 0f;
            }

            if (_measureLineStyle != null)
            {
                _measureGuiContent.text = lineText;
                float width = _measureLineStyle.CalcSize(_measureGuiContent).x;
                _measureGuiContent.text = string.Empty;
                return width;
            }

            return lineText.Length * (_cachedFontSize * 0.6f);
        }

        private void ApplyCanvasEraseAt(
            NotebookPageContent page,
            PagePoint normPt,
            Rect pageRect,
            Rect textRect,
            in RuledPaperLayout paperLayout,
            Vector2 mousePos,
            NotebookCanvasBuffer targetCanvas)
        {
            if (_dragEraserBroke)
            {
                return;
            }

            ErasePermission perm = _dragErasePermission.CanEraseAnything
                ? _dragErasePermission
                : GetCurrentErasePermission();

            if (!perm.CanEraseAnything)
            {
                ShowStatus(NotebookLocalization.NoEraserShortStatus(_isRussianUi));
                return;
            }

            if (perm.RequiresInventoryItem && perm.UsedToolInstanceId != 0)
            {
                if (!IsToolUsableInInventory(perm.UsedToolInstanceId))
                {
                    _dragEraserBroke = true;
                    ShowStatus(NotebookLocalization.EraserWornOutStatus(_isRussianUi));
                    return;
                }
            }

            _dragErasePermission = perm;

            float normRadius = ComputeNormalizedEraseRadius();
            int removedStrokes = page.EraseStrokesAt(
                normPt,
                normRadius,
                perm.CanErasePencil,
                perm.CanErasePen,
                perm.LeavesPaperScuffOnPen,
                out float erasedPencilStrokeLen,
                out float erasedPenStrokeLen,
                out bool blockedPenStroke);

            float rx = normRadius * pageRect.width;
            float ry = normRadius * pageRect.height;
            List<int> hitCharIndices = NotebookPageBounds.CollectCharacterIndicesInEraserZone(
                page.GetLayoutText(),
                page.GetPlainText(),
                mousePos.x - textRect.x,
                mousePos.y - textRect.y,
                rx,
                ry,
                paperLayout,
                MeasurePlainLineWidth);

            int removedText = page.EraseTextInPlaceAt(
                hitCharIndices,
                perm.CanErasePencil,
                perm.CanErasePen,
                perm.LeavesPaperScuffOnPen,
                normPt,
                normRadius,
                out int erasedPencilChars,
                out int erasedPenChars,
                out bool blockedPenText);

            if (removedStrokes > 0 || removedText > 0)
            {
                _erasedDuringCurrentDrag = true;
                _erasedPencilStrokeLengthInDrag += erasedPencilStrokeLen;
                _erasedPenStrokeLengthInDrag += erasedPenStrokeLen;
                _erasedPencilTextCharsInDrag += erasedPencilChars;
                _erasedPenTextCharsInDrag += erasedPenChars;

                if (removedText > 0)
                {
                    _hasUncommittedClickPadding = false;
                    _textCursor.ResetLineWidthAnchor();
                    _textCursor.ClampToVisibleLines(page, paperLayout.VisibleLineCount);
                    _markupDirty = true;
                }

                if (removedStrokes > 0 || (erasedPenChars > 0 && perm.LeavesPaperScuffOnPen))
                {
                    targetCanvas.RebuildFromPage(page);
                }

                MarkActiveContentDirty();
                FlushIncrementalEraseWear(finalFlush: false);
            }
            else if (blockedPenText || blockedPenStroke)
            {
                ShowStatus(NotebookLocalization.PenInkRequiresSandEraser(_isRussianUi));
            }
        }

        private void FinishActiveStroke()
        {
            NotebookPageContent? page = _dragTargetPage ?? ActivePage;
            if (page != null && _activeStroke is { Points.Count: > 0 })
            {
                page.Strokes.Add(_activeStroke);
                NotebookCanvasBuffer buffer = _dragTargetCanvas ?? GetCanvasBufferForPage(page);
                buffer.RebuildFromPage(page);
                MarkActiveContentDirty(refreshSearchMatches: false);

                if (TryResolveActiveWriter(out InventoryToolItem writer, out _) && writer.InstanceId != 0)
                {
                    WritingWearProfile wearProfile = GetCurrentWritingWearProfile();
                    float wear = WritingToolResolver.GetWriteWearPercent(writer.GearName, wearProfile);
                    NotebookInventoryBridge.ApplyToolWear(writer.InstanceId, wear);
                }
            }
            _activeStroke = null;
        }

        private void FlushIncrementalEraseWear(bool finalFlush)
        {
            if (!_dragErasePermission.RequiresInventoryItem || _dragErasePermission.UsedToolInstanceId == 0)
            {
                return;
            }

            float targetTotalWear = WritingToolResolver.ComputeEraseWearPercent(
                _dragErasePermission,
                _erasedPencilTextCharsInDrag,
                _erasedPencilStrokeLengthInDrag,
                _erasedPenTextCharsInDrag,
                _erasedPenStrokeLengthInDrag);

            float deltaWear = targetTotalWear - _appliedEraseWearInDrag;
            if (deltaWear <= 0.0001f)
            {
                return;
            }

            if (!finalFlush && deltaWear < 0.25f)
            {
                return;
            }

            NotebookInventoryBridge.ApplyToolWear(_dragErasePermission.UsedToolInstanceId, deltaWear);
            _appliedEraseWearInDrag = targetTotalWear;
            RefreshAvailableTools(force: true);

            if (!IsToolUsableInInventory(_dragErasePermission.UsedToolInstanceId))
            {
                _dragEraserBroke = true;
                if (!finalFlush)
                {
                    ShowStatus(NotebookLocalization.EraserWornOutStatus(_isRussianUi));
                }
            }
        }

        private void RegisterTypedCharactersWear(InventoryToolItem writer, int charCount)
        {
            if (writer.InstanceId == 0 || charCount <= 0)
            {
                return;
            }

            _typedCharsSinceWear += charCount;
            if (_typedCharsSinceWear >= CharsPerWearTick)
            {
                int ticks = _typedCharsSinceWear / CharsPerWearTick;
                _typedCharsSinceWear %= CharsPerWearTick;
                WritingWearProfile wearProfile = GetCurrentWritingWearProfile();
                float wear = WritingToolResolver.GetWriteWearPercent(writer.GearName, wearProfile) * ticks;
                NotebookInventoryBridge.ApplyToolWear(writer.InstanceId, wear);
            }
        }

        private void FlushPendingTypingWear()
        {
            if (_typedCharsSinceWear <= 0)
            {
                return;
            }

            InventoryToolItem writer = GetSelectedWritingTool();
            if (writer.InstanceId != 0)
            {
                float fraction = _typedCharsSinceWear / (float)CharsPerWearTick;
                WritingWearProfile wearProfile = GetCurrentWritingWearProfile();
                float wear = WritingToolResolver.GetWriteWearPercent(writer.GearName, wearProfile) * Mathf.Max(0.25f, fraction);
                NotebookInventoryBridge.ApplyToolWear(writer.InstanceId, wear);
            }
            _typedCharsSinceWear = 0;
        }

        private void EnsurePageTextStyle()
        {
            int targetSize = Mathf.Clamp(Mathf.RoundToInt(Settings.Settings.Instance.notebookFontSize), 14, 28);
            if (_richPageTextStyle == null || _measureLineStyle == null || _cachedFontSize != targetSize)
            {
                _cachedFontSize = targetSize;
                _richPageTextStyle = new GUIStyle(GUI.skin.label)
                {
                    richText = true,
                    wordWrap = false,
                    clipping = TextClipping.Clip,
                    fontSize = targetSize,
                    alignment = TextAnchor.UpperLeft,
                    padding = new RectOffset(0, 0, 0, 0),
                    margin = new RectOffset(0, 0, 0, 0),
                    border = new RectOffset(0, 0, 0, 0)
                };
                _richPageTextStyle.normal.textColor = new Color(0.15f, 0.15f, 0.16f, 1f);

                _measureLineStyle = new GUIStyle(_richPageTextStyle)
                {
                    richText = false,
                    wordWrap = false
                };

                _lineMetricsMeasured = false;
                _markupDirty = true;
            }

            if (!_lineMetricsMeasured && _richPageTextStyle != null && _measureLineStyle != null)
            {
                _measureGuiContent.text = "Ау";
                float h1 = _measureLineStyle.CalcSize(_measureGuiContent).y;
                _measureGuiContent.text = MultiLinePitchProbe;
                float hSample = _measureLineStyle.CalcSize(_measureGuiContent).y;
                _measureGuiContent.text = string.Empty;

                _cachedLinePitch = RuledPaperLayout.ComputeExactLinePitch(
                    h1,
                    hSample,
                    RuledPaperLayout.SampleLineCount,
                    targetSize);
                _cachedSingleLineHeight = h1 >= 10f ? h1 : _cachedLinePitch;
                _cachedCaretReserveWidth = 4f;

                _lineMetricsMeasured = h1 >= 10f && hSample > h1;
            }
        }

        private static string BuildPitchProbe(int lineCount)
        {
            var sb = new StringBuilder(lineCount * 3);
            for (int i = 0; i < lineCount; i++)
            {
                if (i > 0)
                {
                    sb.Append('\n');
                }
                sb.Append("Ау");
            }
            return sb.ToString();
        }

        private float ComputeNormalizedEraseRadius() =>
            Mathf.Clamp(BrushThickness * 0.008f, 0.015f, 0.08f);

        private void DrawEraserZoneCursor(Rect pageRect)
        {
            Vector2 mouseGui = GetMouseGuiPosition();
            if (!pageRect.Contains(mouseGui) || _eraserRingTex == null)
            {
                return;
            }

            float normRadius = ComputeNormalizedEraseRadius();
            float rx = normRadius * pageRect.width;
            float ry = normRadius * pageRect.height;

            ErasePermission perm = GetCurrentErasePermission();
            Color ringColor;
            if (!perm.CanEraseAnything)
            {
                ringColor = new Color(0.76f, 0.22f, 0.22f, 0.72f);
            }
            else if (perm.LeavesPaperScuffOnPen)
            {
                ringColor = new Color(0.84f, 0.42f, 0.18f, 0.92f);
            }
            else
            {
                ringColor = new Color(0.22f, 0.30f, 0.40f, 0.90f);
            }

            Color prevColor = GUI.color;
            GUI.color = ringColor;
            GUI.DrawTexture(new Rect(mouseGui.x - rx, mouseGui.y - ry, rx * 2f, ry * 2f), _eraserRingTex);
            GUI.color = prevColor;
        }

        private void DrawPreviewStrikeCursor(Rect pageRect, PagePoint start, PagePoint end)
        {
            Vector2 p0 = new(pageRect.x + start.X * pageRect.width, pageRect.y + start.Y * pageRect.height);
            Vector2 p1 = new(pageRect.x + end.X * pageRect.width, pageRect.y + end.Y * pageRect.height);
            int markers = 8;
            for (int i = 0; i <= markers; i++)
            {
                float t = i / (float)markers;
                Vector2 pt = Vector2.Lerp(p0, p1, t);
                GUI.DrawTexture(new Rect(pt.x - 2f, pt.y - 2f, 4f, 4f), _btnDangerTex);
            }
        }

        private static bool TryToNormalizedPagePoint(Rect pageRect, Vector2 guiPos, out PagePoint point)
        {
            if (pageRect.width <= 1f || pageRect.height <= 1f)
            {
                point = default;
                return false;
            }

            float nx = Mathf.Clamp01((guiPos.x - pageRect.x) / pageRect.width);
            float ny = Mathf.Clamp01((guiPos.y - pageRect.y) / pageRect.height);
            point = new PagePoint(nx, ny);
            return true;
        }

        private static string SanitizeClipboardText(string? raw)
        {
            if (string.IsNullOrEmpty(raw))
            {
                return string.Empty;
            }

            var sb = new StringBuilder(Math.Min(raw.Length, 2000));
            for (int i = 0; i < raw.Length && sb.Length < 2000; i++)
            {
                char ch = raw[i];
                if (ch == '\r')
                {
                    continue;
                }
                if (ch == '\n' || (ch >= ' ' && ch != '\u007F'))
                {
                    sb.Append(ch);
                }
            }
            return sb.ToString();
        }
    }
}
