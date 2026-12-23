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

        private GUIStyle? _richPageTextStyle;
        private GUIStyle? _measureLineStyle;
        private int _cachedFontSize;
        private float _cachedSingleLineHeight;
        private float _cachedLinePitch;
        private float _cachedCaretReserveWidth = 8f;
        private float _cachedCaretGlyphWidth = 4f;
        private bool _lineMetricsMeasured;
        private string _cachedRichMarkup = string.Empty;
        private bool _markupDirty = true;
        private bool _lastCaretBlinkState;
        private float _caretBlinkPhaseOrigin;
        private bool _hasUncommittedClickPadding;

        private InkStroke? _activeStroke;
        private PagePoint _strikeStartPoint;
        private bool _isDraggingCanvas;
        private int _typedCharsSinceWear;
        private bool _erasedDuringCurrentDrag;
        private bool _erasedPenDuringCurrentDrag;
        private int _erasedStrokesInDrag;
        private int _erasedPencilTextCharsInDrag;
        private int _erasedPenTextCharsInDrag;

        partial void OnPageChangedPartial()
        {
            _hasUncommittedClickPadding = false;
            NotebookPageContent? page = ActivePage;
            _textCursor.ResetToEnd(page);
            _canvasBuffer.RebuildFromPage(page);
            _markupDirty = true;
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
                CommitDragEraseWear();
            }

            _isDraggingCanvas = false;
            _erasedDuringCurrentDrag = false;
            _erasedPenDuringCurrentDrag = false;
            _erasedStrokesInDrag = 0;
            _erasedPencilTextCharsInDrag = 0;
            _erasedPenTextCharsInDrag = 0;
        }

        private void ResetCaretBlinkVisible()
        {
            _caretBlinkPhaseOrigin = Time.realtimeSinceStartup;
            if (!_lastCaretBlinkState)
            {
                _lastCaretBlinkState = true;
                _markupDirty = true;
            }
        }

        partial void UpdateTextAndInkInputPartial()
        {
            float elapsed = Mathf.Max(0f, Time.realtimeSinceStartup - _caretBlinkPhaseOrigin);
            bool blink = ((int)(elapsed * 2f) & 1) == 0 && _activeTool == NotebookEditTool.WriteText;
            if (blink != _lastCaretBlinkState)
            {
                _lastCaretBlinkState = blink;
                _markupDirty = true;
            }
        }

        partial void DisposeCanvasPartial()
        {
            _canvasBuffer.Dispose();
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
            RuledPaperLayout paperLayout = RuledPaperLayout.Compute(
                pageRect.width,
                pageRect.height,
                _cachedSingleLineHeight,
                _cachedLinePitch);

            // Draw pixel-sharp horizontal rules and vertical margin aligned with the active font's exact line pitch
            RenderPaperRuleGrid(pageRect, paperLayout);

            // Inner ruled margin area aligned 1:1 with the rendered horizontal paper lines
            Rect textRect = new(
                Mathf.Round(pageRect.x + paperLayout.TextLeftOffset),
                Mathf.Round(pageRect.y + paperLayout.TextTopOffset),
                paperLayout.TextWidth,
                paperLayout.TextHeight);

            int prevCaret = _textCursor.CaretIndex;
            _textCursor.ClampToVisibleLines(page, paperLayout.VisibleLineCount);
            if (_textCursor.CaretIndex != prevCaret)
            {
                _markupDirty = true;
            }

            if (!IsActionInProgress && !IsAnyDropdownOpen)
            {
                HandlePageKeyboardEvents(page, paperLayout);
                HandlePageMouseEvents(page, pageRect, textRect, paperLayout);
            }

            if (_markupDirty)
            {
                bool showCaret = _activeTool == NotebookEditTool.WriteText && !IsActionInProgress && _lastCaretBlinkState;
                _cachedRichMarkup = _textCursor.BuildRichTextMarkup(page, showCaret);
                _markupDirty = false;
            }

            GUI.Label(textRect, _cachedRichMarkup, _richPageTextStyle);

            // Overlay freehand ink sketches, manual pen strikethrough lines, and abrasive paper scuffs
            GUI.DrawTexture(pageRect, _canvasBuffer.Texture);

            if (!IsActionInProgress && !IsAnyDropdownOpen)
            {
                // Live preview line while dragging a straight horizontal/angled strikethrough stroke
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
        }

        private void HandlePageKeyboardEvents(NotebookPageContent page, in RuledPaperLayout paperLayout)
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
                ShowStatus("Текст страницы скопирован в буфер обмена.");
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
                        ShowStatus("Нужна ручка или карандаш в инвентаре для зачёркивания.");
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
                    ShowStatus("Строка выше заполнена до правого края.", 1.5f);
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
                        _canvasBuffer.RebuildFromPage(page);
                    }
                    MarkActiveContentDirty();
                    _markupDirty = true;
                }
                else if (blockedPen)
                {
                    ShowStatus("Чернила ручки нельзя стереть обычным ластиком! Используй «Зачеркнуть», песчаный ластик или вырви лист.");
                }
                else if (!perm.CanEraseAnything)
                {
                    ShowStatus("В инвентаре нет ластика или карандаша с ластиком.");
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
            in RuledPaperLayout paperLayout)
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
                        _canvasBuffer.DrawSegmentIncremental(_strikeStartPoint, endPt, _activeStroke.Color, _activeStroke.Thickness);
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
                ShowStatus($"Толщина линии/ластика: {BrushThickness:0.0}", 1.5f);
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
                        ShowStatus("В инвентаре нет ручки или карандаша.");
                        ev.Use();
                        return;
                    }

                    _isDraggingCanvas = true;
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
                        _canvasBuffer.DrawSegmentIncremental(normPt, normPt, _activeInkColor, BrushThickness);
                    }
                    ev.Use();
                }
                else if (_activeTool == NotebookEditTool.Erase)
                {
                    _isDraggingCanvas = true;
                    _erasedDuringCurrentDrag = false;
                    _erasedPenDuringCurrentDrag = false;
                    _erasedStrokesInDrag = 0;
                    _erasedPencilTextCharsInDrag = 0;
                    _erasedPenTextCharsInDrag = 0;
                    ApplyCanvasEraseAt(page, normPt, pageRect, textRect, paperLayout, ev.mousePosition);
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
                        _canvasBuffer.DrawSegmentIncremental(prev, normPt, _activeStroke.Color, _activeStroke.Thickness);
                    }
                    ev.Use();
                }
                else if (_activeTool == NotebookEditTool.Erase)
                {
                    ApplyCanvasEraseAt(page, normPt, pageRect, textRect, paperLayout, ev.mousePosition);
                    ev.Use();
                }
            }
        }

        private void TryInsertTypedString(NotebookPageContent page, string text, in RuledPaperLayout paperLayout)
        {
            if (!TryResolveActiveWriter(out InventoryToolItem writer, out WritingInstrumentKind instKind))
            {
                ShowStatus("Возьми в инвентарь ручку или карандаш, чтобы писать в блокноте.");
                return;
            }

            float maxLineWidth = Mathf.Max(20f, paperLayout.TextWidth - _cachedCaretReserveWidth);
            string filtered = NotebookPageBounds.FilterInsertionToPageBounds(
                page.GetLayoutText(),
                _textCursor.CaretIndex,
                text,
                paperLayout.VisibleLineCount,
                maxLineWidth,
                MeasurePlainLineWidth,
                out TextInsertLimitReason limitReason);

            if (!string.IsNullOrEmpty(filtered))
            {
                _hasUncommittedClickPadding = false;
                _textCursor.InsertAtCaret(page, filtered, _activeInkColor, instKind);
                _textCursor.ClampToVisibleLines(page, paperLayout.VisibleLineCount);
                RegisterTypedCharactersWear(writer, filtered.Length);
                MarkActiveContentDirty();
                ResetCaretBlinkVisible();
                _markupDirty = true;
            }

            if (limitReason == TextInsertLimitReason.PageBottomReached)
            {
                ShowStatus(
                    _isTornPageMode
                        ? "Достигнут низ листа."
                        : "Достигнут низ страницы — перелистни на следующую.",
                    1.8f);
            }
            else if (limitReason == TextInsertLimitReason.LineWidthReached && string.IsNullOrEmpty(filtered))
            {
                ShowStatus("Достигнут правый край строки (Enter — новая строка).", 1.5f);
            }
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

            // Compensate for the inline blinking '|' width when clicking right of the visible caret on the same line
            if (_lastCaretBlinkState && layoutText.Length > 0 && _cachedCaretGlyphWidth > 0.5f)
            {
                int currentLine = NotebookPageBounds.GetLineIndexAt(layoutText, _textCursor.CaretIndex);
                if (clickedLine == currentLine)
                {
                    NotebookPageBounds.GetLineBoundsAt(layoutText, _textCursor.CaretIndex, out int lineStart, out _);
                    int prefixLen = Math.Clamp(_textCursor.CaretIndex - lineStart, 0, layoutText.Length - lineStart);
                    float caretX = prefixLen > 0 ? MeasurePlainLineWidth(layoutText.Substring(lineStart, prefixLen)) : 0f;
                    if (localX > caretX + _cachedCaretGlyphWidth * 0.5f)
                    {
                        localX -= _cachedCaretGlyphWidth;
                    }
                }
            }

            int targetIndex = NotebookPageBounds.ResolveCaretIndexAtPoint(
                layoutText,
                localX,
                localY,
                paperLayout,
                MeasurePlainLineWidth);

            _textCursor.SetCaretIndex(page, targetIndex, maxVisibleLines);
            ResetCaretBlinkVisible();
            _markupDirty = true;
        }

        private float MeasurePlainLineWidth(string lineText)
        {
            if (string.IsNullOrEmpty(lineText))
            {
                return 0f;
            }

            if (_measureLineStyle != null)
            {
                return _measureLineStyle.CalcSize(new GUIContent(lineText)).x;
            }

            return lineText.Length * (_cachedFontSize * 0.6f);
        }

        private void ApplyCanvasEraseAt(
            NotebookPageContent page,
            PagePoint normPt,
            Rect pageRect,
            Rect textRect,
            in RuledPaperLayout paperLayout,
            Vector2 mousePos)
        {
            ErasePermission perm = GetCurrentErasePermission();
            if (!perm.CanEraseAnything)
            {
                ShowStatus("Нет ластика в инвентаре!");
                return;
            }

            float normRadius = ComputeNormalizedEraseRadius();
            int removedStrokes = page.EraseStrokesAt(
                normPt,
                normRadius,
                perm.CanErasePencil,
                perm.CanErasePen,
                perm.LeavesPaperScuffOnPen,
                out bool hitPenStroke);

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
                _erasedStrokesInDrag += removedStrokes;
                _erasedPencilTextCharsInDrag += erasedPencilChars;
                _erasedPenTextCharsInDrag += erasedPenChars;

                if (hitPenStroke || erasedPenChars > 0)
                {
                    _erasedPenDuringCurrentDrag = true;
                }

                if (removedText > 0)
                {
                    _hasUncommittedClickPadding = false;
                    _textCursor.ClampToVisibleLines(page, paperLayout.VisibleLineCount);
                    _markupDirty = true;
                }

                if (removedStrokes > 0 || (erasedPenChars > 0 && perm.LeavesPaperScuffOnPen))
                {
                    _canvasBuffer.RebuildFromPage(page);
                }

                MarkActiveContentDirty();
            }
            else if (blockedPenText)
            {
                ShowStatus("Чернила ручки нельзя стереть обычным ластиком! Используй «Зачеркнуть», песчаный ластик или вырви лист.");
            }
        }

        private void FinishActiveStroke()
        {
            NotebookPageContent? page = ActivePage;
            if (page != null && _activeStroke is { Points.Count: > 0 })
            {
                page.Strokes.Add(_activeStroke);
                _canvasBuffer.RebuildFromPage(page);
                MarkActiveContentDirty();

                if (TryResolveActiveWriter(out InventoryToolItem writer, out _) && writer.InstanceId != 0)
                {
                    WritingWearProfile wearProfile = GetCurrentWritingWearProfile();
                    float wear = WritingToolResolver.GetWriteWearPercent(writer.GearName, wearProfile);
                    NotebookInventoryBridge.ApplyToolWear(writer.InstanceId, wear);
                }
            }
            _activeStroke = null;
        }

        private void CommitDragEraseWear()
        {
            ErasePermission perm = GetCurrentErasePermission();
            if (!perm.RequiresInventoryItem || perm.UsedToolInstanceId == 0)
            {
                return;
            }

            float totalWear = 0f;
            if (_erasedStrokesInDrag > 0)
            {
                totalWear += _erasedPenDuringCurrentDrag ? perm.ConditionCostOnPen : perm.ConditionCostOnPencil;
            }

            if (_erasedPencilTextCharsInDrag > 0)
            {
                totalWear += _erasedPencilTextCharsInDrag * perm.ConditionCostOnPencil;
            }

            if (_erasedPenTextCharsInDrag > 0)
            {
                // Charge 1 abrasive wear tick per up to 3 scraped pen letters during a continuous drag
                int penTicks = Math.Max(1, (_erasedPenTextCharsInDrag + 2) / 3);
                totalWear += penTicks * perm.ConditionCostOnPen;
            }

            if (totalWear > 0f)
            {
                NotebookInventoryBridge.ApplyToolWear(perm.UsedToolInstanceId, totalWear);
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
                float h1 = _measureLineStyle.CalcSize(new GUIContent("Ау")).y;
                float hSample = _measureLineStyle.CalcSize(new GUIContent(MultiLinePitchProbe)).y;
                _cachedLinePitch = RuledPaperLayout.ComputeExactLinePitch(
                    h1,
                    hSample,
                    RuledPaperLayout.SampleLineCount,
                    targetSize);
                _cachedSingleLineHeight = h1 >= 10f ? h1 : _cachedLinePitch;

                float caretW = _measureLineStyle.CalcSize(new GUIContent("|")).x;
                _cachedCaretGlyphWidth = Mathf.Max(2f, caretW);
                _cachedCaretReserveWidth = Mathf.Max(6f, Mathf.Ceil(caretW) + 4f);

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
