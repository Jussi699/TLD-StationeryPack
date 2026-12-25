using StationeryPack.Core;
using StationeryPack.Settings;
using GearNames = StationeryPack.Core.GearNames;

namespace StationeryPack.UI
{
    public sealed partial class NotebookOverlay
    {
        private enum ActiveToolbarDropdown
        {
            None = 0,
            OverflowTools = 1,
            MultiPenColor = 2
        }

        private const float FixedTopBarHeight = 78f;
        private const float ToolbarItemGap = 6f;
        private const float CompactOverflowMinWidth = 42f;

        private ActiveToolbarDropdown _openDropdown;
        private Rect _dropdownTriggerRect;
        private int _multiPenDropdownToolId;
        private InkColor _multiPenInkColor = InkColor.Black;

        private readonly List<InventoryToolItem> _overflowWritersCache = new();
        private readonly List<InventoryToolItem> _overflowErasersCache = new();
        private readonly List<float> _rowItemWidthsBuffer = new();

        private bool IsAnyDropdownOpen => _openDropdown != ActiveToolbarDropdown.None;

        private void CloseActiveDropdown()
        {
            _openDropdown = ActiveToolbarDropdown.None;
            _multiPenDropdownToolId = 0;
        }

        private static string BuildWriterButtonLabel(InventoryToolItem tool)
        {
            int pct = Mathf.CeilToInt(tool.ConditionPercent);
            if (GearNames.IsMulticolorPen(tool.GearName))
            {
                return $"4-цветная ({pct}%) ▾";
            }

            return $"{NotebookInventoryBridge.GetFriendlyToolLabel(tool.GearName)} ({pct}%)";
        }

        private static string BuildEraserButtonLabel(InventoryToolItem tool)
        {
            string suffix = GearNames.IsAbrasiveSandEraser(tool.GearName) ? " [ручка]" : string.Empty;
            return $"{NotebookInventoryBridge.GetFriendlyToolLabel(tool.GearName)}{suffix} ({Mathf.CeilToInt(tool.ConditionPercent)}%)";
        }

        private static string GetFullInkLabel(InkColor col) => col switch
        {
            InkColor.Graphite => "Графит",
            InkColor.Black => "Чёрный",
            InkColor.Blue => "Синий",
            InkColor.Red => "Красный",
            InkColor.Green => "Зелёный",
            _ => col.ToString()
        };

        private static string GetShortInkLabel(InkColor col) => col switch
        {
            InkColor.Graphite => "Графит",
            InkColor.Black => "Чёрн.",
            InkColor.Blue => "Син.",
            InkColor.Red => "Красн.",
            InkColor.Green => "Зел.",
            _ => col.ToString()
        };

        private GUIStyle? GetInkColorButtonStyle(InkColor color) => color switch
        {
            InkColor.Black => _btnInkBlackStyle,
            InkColor.Blue => _btnInkBlueStyle,
            InkColor.Red => _btnInkRedStyle,
            InkColor.Green => _btnInkGreenStyle,
            _ => _btnActiveStyle
        };

        private void SelectWritingTool(InventoryToolItem tool, bool toggleMultiPenDropdown, Rect anchorRect)
        {
            bool wasAlreadySelected = tool.InstanceId == _selectedWritingToolInstanceId;
            _selectedWritingToolInstanceId = tool.InstanceId;

            if (GearNames.IsMulticolorPen(tool.GearName))
            {
                _activeInkColor = _multiPenInkColor;
                if (toggleMultiPenDropdown)
                {
                    if (_openDropdown == ActiveToolbarDropdown.MultiPenColor &&
                        _multiPenDropdownToolId == tool.InstanceId &&
                        wasAlreadySelected)
                    {
                        CloseActiveDropdown();
                    }
                    else
                    {
                        _openDropdown = ActiveToolbarDropdown.MultiPenColor;
                        _multiPenDropdownToolId = tool.InstanceId;
                        _dropdownTriggerRect = anchorRect;
                    }
                }
            }
            else
            {
                IReadOnlyList<InkColor> cols = WritingToolResolver.GetSupportedInkColors(tool.GearName);
                if (cols.Count > 0)
                {
                    _activeInkColor = cols[0];
                }
                CloseActiveDropdown();
            }

            NotebookInventoryBridge.PlayGuiClick();
        }

        private void SelectMultiPenColor(int toolInstanceId, InkColor color)
        {
            _selectedWritingToolInstanceId = toolInstanceId;
            _multiPenInkColor = color;
            _activeInkColor = color;
            CloseActiveDropdown();
            NotebookInventoryBridge.PlayGuiClick();
        }

        private void RenderTopToolbar(Rect rect)
        {
            DrawFramedPanel(rect);

            string header = _isTornPageMode
                ? "ВЫРВАННЫЙ ЛИСТ ИЗ БЛОКНОТА"
                : "ПОХОДНЫЙ КОЖАНЫЙ БЛОКНОТ";
            GUI.Label(new Rect(rect.x + 14f, rect.y + 7f, 290f, 24f), header, _titleStyle);

            // Mode buttons (Top-Right) measured dynamically with mini-icons so labels never clip
            float wText = MeasureButtonWidth("Текст", 82f, hasIcon: true);
            float wDraw = MeasureButtonWidth("Рисунок", 94f, hasIcon: true);
            float wStrike = MeasureButtonWidth("Зачеркнуть", 110f, hasIcon: true);
            float wErase = MeasureButtonWidth("Ластик", 86f, hasIcon: true);
            const float modeGap = 5f;

            float mx = rect.xMax - 12f - (wText + wDraw + wStrike + wErase + modeGap * 3f);
            DrawModeTab(new Rect(mx, rect.y + 6f, wText, 27f), "Текст", NotebookEditTool.WriteText);
            mx += wText + modeGap;
            DrawModeTab(new Rect(mx, rect.y + 6f, wDraw, 27f), "Рисунок", NotebookEditTool.FreehandDraw);
            mx += wDraw + modeGap;
            DrawModeTab(new Rect(mx, rect.y + 6f, wStrike, 27f), "Зачеркнуть", NotebookEditTool.StrikeThrough);
            mx += wStrike + modeGap;
            DrawModeTab(new Rect(mx, rect.y + 6f, wErase, 27f), "Ластик", NotebookEditTool.Erase);

            if (_toolbarDividerTex != null)
            {
                GUI.DrawTexture(new Rect(rect.x + 12f, rect.y + 37f, rect.width - 24f, 1f), _toolbarDividerTex);
            }

            float row2Y = rect.y + 42f;
            float startX = rect.x + 14f;
            float availableWidth = rect.width - 28f;

            _overflowWritersCache.Clear();
            _overflowErasersCache.Clear();

            if (_activeTool == NotebookEditTool.Erase)
            {
                RenderEraserSelectorRow(startX, row2Y, availableWidth);
            }
            else
            {
                RenderWritingToolRow(startX, row2Y, availableWidth);
            }
        }

        private void RenderWritingToolRow(float startX, float startY, float availableWidth)
        {
            List<InventoryToolItem> writers = _usableWriters;

            if (writers.Count == 0)
            {
                if (Settings.Settings.Instance.stationeryMode == StationeryMode.Simplified)
                {
                    DrawSimplifiedColorRow(startX, startY, availableWidth);
                }
                else
                {
                    GUI.Label(
                        new Rect(startX, startY + 3f, availableWidth, 24f),
                        "В инвентаре нет ручки или карандаша (режим чтения)",
                        _pageInfoStyle);
                }
                return;
            }

            _rowItemWidthsBuffer.Clear();
            for (int i = 0; i < writers.Count; i++)
            {
                string label = i < _usableWriterLabels.Count ? _usableWriterLabels[i] : BuildWriterButtonLabel(writers[i]);
                bool hasIcon = GetToolMiniIcon(writers[i].GearName) != null;
                _rowItemWidthsBuffer.Add(MeasureButtonWidth(label, 96f, hasIcon));
            }

            float fullOverflowW = MeasureButtonWidth("Остальное... ▾", 112f);
            float compactOverflowW = MeasureButtonWidth("...", CompactOverflowMinWidth);

            ToolbarOverflowLayout layout = ToolbarOverflowLayout.Compute(
                _rowItemWidthsBuffer,
                availableWidth,
                ToolbarItemGap,
                fullOverflowW,
                compactOverflowW);

            float x = startX;
            for (int i = 0; i < layout.VisibleCount; i++)
            {
                InventoryToolItem tool = writers[i];
                string label = i < _usableWriterLabels.Count ? _usableWriterLabels[i] : BuildWriterButtonLabel(tool);
                float w = _rowItemWidthsBuffer[i];
                Rect btnRect = new(x, startY, w, 28f);

                bool selected = tool.InstanceId == _selectedWritingToolInstanceId;
                bool isMulti = GearNames.IsMulticolorPen(tool.GearName);
                GUIStyle? style = isMulti
                    ? GetInkColorButtonStyle(_multiPenInkColor)
                    : (selected ? _btnActiveStyle : _btnStyle);

                if (DrawNotebookButton(btnRect, label, style, GetToolMiniIcon(tool.GearName)))
                {
                    SelectWritingTool(tool, toggleMultiPenDropdown: isMulti, btnRect);
                }

                // Draw subtle crisp highlight outline on the selected 4-color pen so selection is unmistakable
                if (selected && isMulti)
                {
                    DrawButtonSelectionOutline(btnRect);
                }

                // Keep open multi-pen dropdown aligned if window resizes
                if (isMulti &&
                    _openDropdown == ActiveToolbarDropdown.MultiPenColor &&
                    _multiPenDropdownToolId == tool.InstanceId)
                {
                    _dropdownTriggerRect = btnRect;
                }

                x += w + ToolbarItemGap;
            }

            if (layout.HasOverflow)
            {
                bool selectedInOverflow = false;
                bool multiSelectedInOverflow = false;
                for (int i = layout.VisibleCount; i < writers.Count; i++)
                {
                    InventoryToolItem hidden = writers[i];
                    _overflowWritersCache.Add(hidden);
                    if (hidden.InstanceId == _selectedWritingToolInstanceId)
                    {
                        selectedInOverflow = true;
                        if (GearNames.IsMulticolorPen(hidden.GearName))
                        {
                            multiSelectedInOverflow = true;
                        }
                    }
                }

                string overflowLabel = layout.UseCompactOverflowLabel ? "..." : "Остальное... ▾";
                Rect overflowRect = new(startX + availableWidth - layout.OverflowButtonWidth, startY, layout.OverflowButtonWidth, 28f);
                bool dropdownOpen = _openDropdown == ActiveToolbarDropdown.OverflowTools;

                GUIStyle? overflowStyle = multiSelectedInOverflow
                    ? GetInkColorButtonStyle(_multiPenInkColor)
                    : ((dropdownOpen || selectedInOverflow) ? _btnActiveStyle : _btnStyle);

                if (DrawNotebookButton(overflowRect, overflowLabel, overflowStyle))
                {
                    if (dropdownOpen)
                    {
                        CloseActiveDropdown();
                    }
                    else
                    {
                        _openDropdown = ActiveToolbarDropdown.OverflowTools;
                        _multiPenDropdownToolId = 0;
                        _dropdownTriggerRect = overflowRect;
                    }
                    NotebookInventoryBridge.PlayGuiClick();
                }

                if (multiSelectedInOverflow || dropdownOpen)
                {
                    DrawButtonSelectionOutline(overflowRect);
                }

                if (dropdownOpen)
                {
                    _dropdownTriggerRect = overflowRect;
                }
            }
            else if (_openDropdown == ActiveToolbarDropdown.OverflowTools)
            {
                CloseActiveDropdown();
            }
        }

        private void DrawSimplifiedColorRow(float startX, float startY, float availableWidth)
        {
            InkColor[] colors = { InkColor.Graphite, InkColor.Black, InkColor.Blue, InkColor.Red, InkColor.Green };
            float x = startX;
            float maxX = startX + availableWidth;

            foreach (InkColor col in colors)
            {
                string name = GetShortInkLabel(col);
                float w = MeasureButtonWidth(name, 58f);
                if (x + w > maxX)
                {
                    break;
                }

                bool active = _activeInkColor == col;
                Rect btnRect = new(x, startY, w, 28f);
                GUIStyle? style = col == InkColor.Graphite
                    ? (active ? _btnActiveStyle : _btnStyle)
                    : GetInkColorButtonStyle(col);

                if (DrawNotebookButton(btnRect, name, style))
                {
                    _activeInkColor = col;
                    NotebookInventoryBridge.PlayGuiClick();
                }

                if (active)
                {
                    DrawButtonSelectionOutline(btnRect);
                }

                x += w + ToolbarItemGap;
            }
        }

        private void RenderEraserSelectorRow(float startX, float startY, float availableWidth)
        {
            if (Settings.Settings.Instance.stationeryMode == StationeryMode.Simplified)
            {
                string modeNote = Settings.Settings.Instance.allowErasingPenInSimplified
                    ? "Упрощённый режим: ластик стирает карандаш и ручку без предмета (колёсико — размер)"
                    : "Упрощённый режим: ластик стирает карандаш без предмета (колёсико — размер)";
                GUI.Label(new Rect(startX, startY + 3f, availableWidth, 24f), modeNote, _pageInfoStyle);
                return;
            }

            List<InventoryToolItem> erasers = _usableErasers;
            if (erasers.Count == 0)
            {
                GUI.Label(new Rect(startX, startY + 3f, availableWidth, 24f), "Нет ластика или карандаша с ластиком в инвентаре", _pageInfoStyle);
                return;
            }

            _rowItemWidthsBuffer.Clear();
            for (int i = 0; i < erasers.Count; i++)
            {
                string label = i < _usableEraserLabels.Count ? _usableEraserLabels[i] : BuildEraserButtonLabel(erasers[i]);
                bool hasIcon = GetToolMiniIcon(erasers[i].GearName) != null;
                _rowItemWidthsBuffer.Add(MeasureButtonWidth(label, 120f, hasIcon));
            }

            float fullOverflowW = MeasureButtonWidth("Остальное... ▾", 112f);
            float compactOverflowW = MeasureButtonWidth("...", CompactOverflowMinWidth);

            ToolbarOverflowLayout layout = ToolbarOverflowLayout.Compute(
                _rowItemWidthsBuffer,
                availableWidth,
                ToolbarItemGap,
                fullOverflowW,
                compactOverflowW);

            float x = startX;
            for (int i = 0; i < layout.VisibleCount; i++)
            {
                InventoryToolItem er = erasers[i];
                string label = i < _usableEraserLabels.Count ? _usableEraserLabels[i] : BuildEraserButtonLabel(er);
                float w = _rowItemWidthsBuffer[i];
                bool active = er.InstanceId == _selectedEraserInstanceId;
                if (DrawNotebookButton(new Rect(x, startY, w, 28f), label, active ? _btnActiveStyle : _btnStyle, GetToolMiniIcon(er.GearName)))
                {
                    _selectedEraserInstanceId = er.InstanceId;
                    CloseActiveDropdown();
                    NotebookInventoryBridge.PlayGuiClick();
                }
                x += w + ToolbarItemGap;
            }

            if (layout.HasOverflow)
            {
                bool selectedInOverflow = false;
                for (int i = layout.VisibleCount; i < erasers.Count; i++)
                {
                    InventoryToolItem hidden = erasers[i];
                    _overflowErasersCache.Add(hidden);
                    if (hidden.InstanceId == _selectedEraserInstanceId)
                    {
                        selectedInOverflow = true;
                    }
                }

                string overflowLabel = layout.UseCompactOverflowLabel ? "..." : "Остальное... ▾";
                Rect overflowRect = new(startX + availableWidth - layout.OverflowButtonWidth, startY, layout.OverflowButtonWidth, 28f);
                bool dropdownOpen = _openDropdown == ActiveToolbarDropdown.OverflowTools;

                if (DrawNotebookButton(overflowRect, overflowLabel, (dropdownOpen || selectedInOverflow) ? _btnActiveStyle : _btnStyle))
                {
                    if (dropdownOpen)
                    {
                        CloseActiveDropdown();
                    }
                    else
                    {
                        _openDropdown = ActiveToolbarDropdown.OverflowTools;
                        _multiPenDropdownToolId = 0;
                        _dropdownTriggerRect = overflowRect;
                    }
                    NotebookInventoryBridge.PlayGuiClick();
                }

                if (dropdownOpen)
                {
                    _dropdownTriggerRect = overflowRect;
                }
            }
            else if (_openDropdown == ActiveToolbarDropdown.OverflowTools)
            {
                CloseActiveDropdown();
            }
        }

        private void RenderOpenDropdownPopup(Rect outerRect)
        {
            if (_openDropdown == ActiveToolbarDropdown.None || IsActionInProgress)
            {
                return;
            }

            Rect popupRect = _openDropdown == ActiveToolbarDropdown.MultiPenColor
                ? RenderMultiPenColorPopup(outerRect)
                : RenderOverflowToolsPopup(outerRect);

            if (popupRect.width <= 0f)
            {
                CloseActiveDropdown();
                return;
            }

            // Dismiss dropdown cleanly when clicking anywhere outside both the popup and its trigger button
            Event? ev = Event.current;
            if (ev != null && ev.type == EventType.MouseDown)
            {
                if (!popupRect.Contains(ev.mousePosition) && !_dropdownTriggerRect.Contains(ev.mousePosition))
                {
                    CloseActiveDropdown();
                    ev.Use();
                }
            }
        }

        private Rect RenderMultiPenColorPopup(Rect outerRect)
        {
            InkColor[] colors = { InkColor.Black, InkColor.Blue, InkColor.Red, InkColor.Green };
            const float rowH = 28f;
            const float pad = 6f;
            const float gap = 4f;

            float popupW = Mathf.Max(_dropdownTriggerRect.width, 136f);
            float popupH = pad * 2f + colors.Length * rowH + (colors.Length - 1) * gap;
            float popupX = Mathf.Clamp(_dropdownTriggerRect.x, outerRect.x + 8f, outerRect.xMax - popupW - 8f);
            float popupY = _dropdownTriggerRect.yMax + 4f;

            Rect popupRect = new(popupX, popupY, popupW, popupH);
            DrawDropdownFrame(popupRect);

            float y = popupY + pad;
            for (int i = 0; i < colors.Length; i++)
            {
                InkColor col = colors[i];
                Rect rowRect = new(popupX + pad, y, popupW - pad * 2f, rowH);
                bool active = _multiPenInkColor == col;
                string label = active ? $"● {GetFullInkLabel(col)}" : GetFullInkLabel(col);

                if (DrawNotebookButton(rowRect, label, GetInkColorButtonStyle(col)))
                {
                    SelectMultiPenColor(_multiPenDropdownToolId, col);
                }

                if (active)
                {
                    DrawButtonSelectionOutline(rowRect);
                }

                y += rowH + gap;
            }

            return popupRect;
        }

        private Rect RenderOverflowToolsPopup(Rect outerRect)
        {
            bool isEraseMode = _activeTool == NotebookEditTool.Erase;
            List<InventoryToolItem> items = isEraseMode ? _overflowErasersCache : _overflowWritersCache;
            if (items.Count == 0)
            {
                return Rect.zero;
            }

            const float rowH = 28f;
            const float swatchRowH = 24f;
            const float pad = 7f;
            const float gap = 5f;

            float maxLabelW = 200f;
            float contentH = pad * 2f;

            for (int i = 0; i < items.Count; i++)
            {
                string lbl = isEraseMode ? BuildEraserButtonLabel(items[i]) : BuildWriterButtonLabel(items[i]);
                bool hasIcon = GetToolMiniIcon(items[i].GearName) != null;
                maxLabelW = Mathf.Max(maxLabelW, MeasureButtonWidth(lbl, 190f, hasIcon));
                contentH += rowH;
                if (i > 0)
                {
                    contentH += gap;
                }

                // Multi-color pen in overflow gets an inline 4-color swatch bar directly beneath it
                if (!isEraseMode && GearNames.IsMulticolorPen(items[i].GearName))
                {
                    contentH += 3f + swatchRowH;
                    maxLabelW = Mathf.Max(maxLabelW, 240f);
                }
            }

            float popupW = Mathf.Min(outerRect.width - 28f, maxLabelW + pad * 2f);
            float popupX = Mathf.Clamp(_dropdownTriggerRect.xMax - popupW, outerRect.x + 8f, outerRect.xMax - popupW - 8f);
            float popupY = _dropdownTriggerRect.yMax + 4f;

            Rect popupRect = new(popupX, popupY, popupW, contentH);
            DrawDropdownFrame(popupRect);

            float y = popupY + pad;
            float itemW = popupW - pad * 2f;

            for (int i = 0; i < items.Count; i++)
            {
                InventoryToolItem tool = items[i];
                string lbl = isEraseMode ? BuildEraserButtonLabel(tool) : BuildWriterButtonLabel(tool);
                Rect rowRect = new(popupX + pad, y, itemW, rowH);

                Texture2D? itemIcon = GetToolMiniIcon(tool.GearName);
                if (isEraseMode)
                {
                    bool active = tool.InstanceId == _selectedEraserInstanceId;
                    if (DrawNotebookButton(rowRect, lbl, active ? _btnActiveStyle : _btnStyle, itemIcon))
                    {
                        _selectedEraserInstanceId = tool.InstanceId;
                        CloseActiveDropdown();
                        NotebookInventoryBridge.PlayGuiClick();
                    }
                    y += rowH + gap;
                }
                else
                {
                    bool selected = tool.InstanceId == _selectedWritingToolInstanceId;
                    bool isMulti = GearNames.IsMulticolorPen(tool.GearName);
                    GUIStyle? style = isMulti
                        ? GetInkColorButtonStyle(_multiPenInkColor)
                        : (selected ? _btnActiveStyle : _btnStyle);

                    if (DrawNotebookButton(rowRect, lbl, style, itemIcon))
                    {
                        SelectWritingTool(tool, toggleMultiPenDropdown: false, rowRect);
                        CloseActiveDropdown();
                    }

                    if (selected && isMulti)
                    {
                        DrawButtonSelectionOutline(rowRect);
                    }

                    y += rowH;

                    if (isMulti)
                    {
                        y += 3f;
                        InkColor[] cols = { InkColor.Black, InkColor.Blue, InkColor.Red, InkColor.Green };
                        float swGap = 4f;
                        float swW = (itemW - swGap * (cols.Length - 1)) / cols.Length;
                        for (int c = 0; c < cols.Length; c++)
                        {
                            Rect swRect = new(popupX + pad + c * (swW + swGap), y, swW, swatchRowH);
                            if (DrawNotebookButton(swRect, GetShortInkLabel(cols[c]), GetInkColorButtonStyle(cols[c])))
                            {
                                SelectMultiPenColor(tool.InstanceId, cols[c]);
                            }
                            if (_multiPenInkColor == cols[c])
                            {
                                DrawButtonSelectionOutline(swRect);
                            }
                        }
                        y += swatchRowH + gap;
                    }
                    else
                    {
                        y += gap;
                    }
                }
            }

            return popupRect;
        }

        private void DrawDropdownFrame(Rect rect)
        {
            if (_dropdownBorderTex != null)
            {
                GUI.DrawTexture(new Rect(rect.x - 1f, rect.y - 1f, rect.width + 2f, rect.height + 2f), _dropdownBorderTex);
            }
            DrawFramedPanel(rect);
        }

        private void DrawButtonSelectionOutline(Rect rect)
        {
            if (_selectionOutlineTex == null)
            {
                return;
            }

            const float t = 2f;
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, t), _selectionOutlineTex);
            GUI.DrawTexture(new Rect(rect.x, rect.yMax - t, rect.width, t), _selectionOutlineTex);
            GUI.DrawTexture(new Rect(rect.x, rect.y, t, rect.height), _selectionOutlineTex);
            GUI.DrawTexture(new Rect(rect.xMax - t, rect.y, t, rect.height), _selectionOutlineTex);
        }
    }
}
