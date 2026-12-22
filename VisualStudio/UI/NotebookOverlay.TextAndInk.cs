using System.Text;
using StationeryPack.Core;
using StationeryPack.Settings;
using GearNames = StationeryPack.Core.GearNames;

namespace StationeryPack.UI
{
    public sealed partial class NotebookOverlay
    {
        private const int CharsPerWearTick = 40;

        private readonly NotebookTextCursor _textCursor = new();
        private readonly NotebookCanvasBuffer _canvasBuffer = new();

        private GUIStyle? _richPageTextStyle;
        private int _cachedFontSize;
        private string _cachedRichMarkup = string.Empty;
        private bool _markupDirty = true;
        private bool _lastCaretBlinkState;

        private InkStroke? _activeStroke;
        private PagePoint _strikeStartPoint;
        private bool _isDraggingCanvas;
        private int _typedCharsSinceWear;
        private bool _erasedDuringCurrentDrag;
        private bool _erasedPenDuringCurrentDrag;

        partial void OnPageChangedPartial()
        {
            NotebookPageContent? page = ActivePage;
            _textCursor.ResetToEnd(page);
            _canvasBuffer.RebuildFromPage(page);
            _markupDirty = true;
        }

        partial void OnOverlayClosedPartial()
        {
            FlushPendingTypingWear();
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
        }

        partial void UpdateTextAndInkInputPartial()
        {
            bool blink = ((int)(Time.realtimeSinceStartup * 2f) & 1) == 0 && _activeTool == NotebookEditTool.WriteText;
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
        }

        partial void RenderPageCanvasAndTextPartial(Rect pageRect)
        {
            NotebookPageContent? page = ActivePage;
            if (page == null)
            {
                return;
            }

            EnsurePageTextStyle();
            if (!IsActionInProgress)
            {
                HandlePageKeyboardEvents(page);
                HandlePageMouseEvents(page, pageRect);
            }

            if (_markupDirty)
            {
                bool showCaret = _activeTool == NotebookEditTool.WriteText && !IsActionInProgress && _lastCaretBlinkState;
                _cachedRichMarkup = _textCursor.BuildRichTextMarkup(page, showCaret);
                _markupDirty = false;
            }

            // Inner ruled margin area for typed journal notes
            float leftMargin = pageRect.width * 0.105f;
            Rect textRect = new(
                pageRect.x + leftMargin,
                pageRect.y + 18f,
                pageRect.width - leftMargin - 18f,
                pageRect.height - 32f);

            GUI.Label(textRect, _cachedRichMarkup, _richPageTextStyle);

            // Overlay freehand ink sketches, manual pen strikethrough lines, and abrasive paper scuffs
            GUI.DrawTexture(pageRect, _canvasBuffer.Texture);

            if (!IsActionInProgress)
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

        private void HandlePageKeyboardEvents(NotebookPageContent page)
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

            // Cursor navigation keys
            switch (ev.keyCode)
            {
                case KeyCode.LeftArrow:
                    _textCursor.MoveHorizontal(page, -1);
                    _markupDirty = true;
                    ev.Use();
                    return;
                case KeyCode.RightArrow:
                    _textCursor.MoveHorizontal(page, 1);
                    _markupDirty = true;
                    ev.Use();
                    return;
                case KeyCode.UpArrow:
                    _textCursor.MoveVertical(page, -1);
                    _markupDirty = true;
                    ev.Use();
                    return;
                case KeyCode.DownArrow:
                    _textCursor.MoveVertical(page, 1);
                    _markupDirty = true;
                    ev.Use();
                    return;
                case KeyCode.Home:
                    _textCursor.MoveToLineStart(page);
                    _markupDirty = true;
                    ev.Use();
                    return;
                case KeyCode.End:
                    _textCursor.MoveToLineEnd(page);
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
                bool ok = ev.keyCode == KeyCode.Backspace
                    ? _textCursor.TryBackspace(
                        page, perm.CanErasePencil, perm.CanErasePen, perm.LeavesPaperScuffOnPen,
                        out bool erasedPen, out bool blockedPen)
                    : _textCursor.TryDeleteForward(
                        page, perm.CanErasePencil, perm.CanErasePen, perm.LeavesPaperScuffOnPen,
                        out erasedPen, out blockedPen);

                if (ok)
                {
                    if (perm.RequiresInventoryItem && perm.UsedToolInstanceId != 0)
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
                    TryInsertTypedString(page, clip);
                }
                ev.Use();
                return;
            }

            if (ev.keyCode is KeyCode.Return or KeyCode.KeypadEnter)
            {
                TryInsertTypedString(page, "\n");
                ev.Use();
                return;
            }

            if (ev.keyCode == KeyCode.Tab)
            {
                TryInsertTypedString(page, "    ");
                ev.Use();
                return;
            }

            if (!ctrl && !ev.alt && ev.character != '\0' && !char.IsControl(ev.character))
            {
                TryInsertTypedString(page, ev.character.ToString());
                ev.Use();
                return;
            }

            if (ev.keyCode != KeyCode.None)
            {
                ev.Use();
            }
        }

        private void HandlePageMouseEvents(NotebookPageContent page, Rect pageRect)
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
                    ApplyCanvasEraseAt(page, normPt);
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
                    ApplyCanvasEraseAt(page, normPt);
                    ev.Use();
                }
            }
        }

        private void TryInsertTypedString(NotebookPageContent page, string text)
        {
            if (!TryResolveActiveWriter(out InventoryToolItem writer, out WritingInstrumentKind instKind))
            {
                ShowStatus("Возьми в инвентарь ручку или карандаш, чтобы писать в блокноте.");
                return;
            }

            _textCursor.InsertAtCaret(page, text, _activeInkColor, instKind);
            RegisterTypedCharactersWear(writer, text.Length);
            MarkActiveContentDirty();
            _markupDirty = true;
        }

        private void ApplyCanvasEraseAt(NotebookPageContent page, PagePoint normPt)
        {
            ErasePermission perm = GetCurrentErasePermission();
            if (!perm.CanEraseAnything)
            {
                ShowStatus("Нет ластика в инвентаре!");
                return;
            }

            float normRadius = ComputeNormalizedEraseRadius();
            int removed = page.EraseStrokesAt(
                normPt,
                normRadius,
                perm.CanErasePencil,
                perm.CanErasePen,
                perm.LeavesPaperScuffOnPen,
                out bool hitPen);

            if (removed > 0)
            {
                _erasedDuringCurrentDrag = true;
                if (hitPen)
                {
                    _erasedPenDuringCurrentDrag = true;
                }
                _canvasBuffer.RebuildFromPage(page);
                MarkActiveContentDirty();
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
                    float wear = WritingToolResolver.GetWriteWearPercent(writer.GearName);
                    NotebookInventoryBridge.ApplyToolWear(writer.InstanceId, wear);
                }
            }
            _activeStroke = null;
        }

        private void CommitDragEraseWear()
        {
            ErasePermission perm = GetCurrentErasePermission();
            if (perm.RequiresInventoryItem && perm.UsedToolInstanceId != 0)
            {
                float cost = _erasedPenDuringCurrentDrag ? perm.ConditionCostOnPen : perm.ConditionCostOnPencil;
                NotebookInventoryBridge.ApplyToolWear(perm.UsedToolInstanceId, cost);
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
                float wear = WritingToolResolver.GetWriteWearPercent(writer.GearName) * ticks;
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
                float wear = WritingToolResolver.GetWriteWearPercent(writer.GearName) * Mathf.Max(0.25f, fraction);
                NotebookInventoryBridge.ApplyToolWear(writer.InstanceId, wear);
            }
            _typedCharsSinceWear = 0;
        }

        private void EnsurePageTextStyle()
        {
            int targetSize = Mathf.Clamp(Mathf.RoundToInt(Settings.Settings.Instance.notebookFontSize), 14, 28);
            if (_richPageTextStyle != null && _cachedFontSize == targetSize)
            {
                return;
            }

            _cachedFontSize = targetSize;
            _richPageTextStyle = new GUIStyle(GUI.skin.label)
            {
                richText = true,
                wordWrap = true,
                fontSize = targetSize,
                alignment = TextAnchor.UpperLeft
            };
            _richPageTextStyle.normal.textColor = new Color(0.15f, 0.15f, 0.16f, 1f);
            _markupDirty = true;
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
