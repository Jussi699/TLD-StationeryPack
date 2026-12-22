using StationeryPack.Core;
using StationeryPack.Settings;
using GearNames = StationeryPack.Core.GearNames;

namespace StationeryPack.UI
{
    public sealed partial class NotebookOverlay
    {
        private Texture2D? _backdropTex;
        private Texture2D? _leatherTex;
        private Texture2D? _spineTex;
        private Texture2D? _paperTex;
        private Texture2D? _paperRuleTex;
        private Texture2D? _paperMarginTex;
        private Texture2D? _eraserRingTex;
        private Texture2D? _toolbarBgTex;
        private Texture2D? _progressTrackTex;
        private Texture2D? _progressFillTex;
        private Texture2D? _btnNormalTex;
        private Texture2D? _btnActiveTex;
        private Texture2D? _btnDangerTex;
        private Texture2D? _btnDangerConfirmTex;
        private Texture2D? _handCursorTex;
        private bool _hoveringAnyButtonThisFrame;
        private bool _isHandCursorActive;

        private GUIStyle? _titleStyle;
        private GUIStyle? _statusStyle;
        private GUIStyle? _btnStyle;
        private GUIStyle? _btnActiveStyle;
        private GUIStyle? _btnDangerStyle;
        private GUIStyle? _btnDangerConfirmStyle;
        private GUIStyle? _pageInfoStyle;
        private GUIStyle? _progressLabelStyle;
        private bool _stylesValid;

        public void OnGUI()
        {
            if (!_isOpen)
            {
                return;
            }

            EnsureRenderResources();

            Event? ev = Event.current;
            bool isRepaint = ev != null && ev.type == EventType.Repaint;
            if (isRepaint)
            {
                _hoveringAnyButtonThisFrame = false;
            }

            if (ev != null && ev.type == EventType.KeyDown)
            {
                GUIUtility.keyboardControl = 0;
                if (ev.keyCode == KeyCode.Escape)
                {
                    ev.Use();
                    if (_isTearingPage)
                    {
                        CancelTearPageProgress();
                    }
                    else if (_isSewingPages)
                    {
                        CancelSewPagesProgress();
                    }
                    else
                    {
                        Close();
                    }
                    return;
                }
            }

            float sw = Screen.width;
            float sh = Screen.height;
            GUI.DrawTexture(new Rect(0f, 0f, sw, sh), _backdropTex);

            float outerW = Mathf.Clamp(sw * 0.58f, 740f, 980f);
            float outerH = Mathf.Clamp(sh * 0.86f, 590f, 900f);
            Rect outerRect = new((sw - outerW) * 0.5f, (sh - outerH) * 0.5f, outerW, outerH);

            int toolRows = MeasureToolRowCount(outerRect.width - 28f);
            float topBarH = toolRows > 1 ? 110f : 78f;
            const float statusBarH = 28f;
            const float bottomBarH = 48f;

            Rect topBarRect = new(outerRect.x, outerRect.y, outerRect.width, topBarH);
            Rect statusFooterRect = new(outerRect.x, outerRect.yMax - statusBarH, outerRect.width, statusBarH);
            Rect bottomBarRect = new(outerRect.x, statusFooterRect.y - bottomBarH - 4f, outerRect.width, bottomBarH);
            Rect bodyRect = new(outerRect.x, topBarRect.yMax + 6f, outerRect.width, bottomBarRect.y - topBarRect.yMax - 12f);

            bool prevEnabled = GUI.enabled;
            if (IsActionInProgress)
            {
                GUI.enabled = false;
            }

            RenderTopToolbar(topBarRect);
            RenderPaperBody(bodyRect);
            RenderBottomBar(bottomBarRect);

            GUI.enabled = prevEnabled;

            RenderStatusFooter(statusFooterRect);

            if (_isTearingPage)
            {
                RenderActionProgressModal(bodyRect, "Вырывание страницы...", GetTearProgress01());
            }
            else if (_isSewingPages)
            {
                RenderActionProgressModal(bodyRect, "Подшивка страниц...", GetSewProgress01());
            }

            if (isRepaint)
            {
                SetPointerHandCursor(_hoveringAnyButtonThisFrame && !IsActionInProgress);
            }
        }

        private int MeasureToolRowCount(float availableWidth)
        {
            if (_activeTool == NotebookEditTool.Erase)
            {
                if (Settings.Settings.Instance.stationeryMode == StationeryMode.Simplified)
                {
                    return 1;
                }

                var erasers = _inventoryTools.Where(static t => t.IsUsable && GearNames.IsAnyEraserTool(t.GearName)).ToList();
                return CountWrappedRows(erasers.Select(BuildEraserButtonLabel), availableWidth);
            }

            var writers = _inventoryTools.Where(static t => t.IsUsable && GearNames.IsWritingInstrument(t.GearName)).ToList();
            if (writers.Count == 0)
            {
                return 1;
            }

            var labels = writers.Select(BuildWriterButtonLabel).ToList();
            InventoryToolItem activeWriter = GetSelectedWritingTool();
            if (GearNames.IsMulticolorPen(activeWriter.GearName))
            {
                foreach (InkColor col in WritingToolResolver.GetSupportedInkColors(activeWriter.GearName))
                {
                    labels.Add(GetShortInkLabel(col));
                }
            }

            return CountWrappedRows(labels, availableWidth);
        }

        private int CountWrappedRows(IEnumerable<string> labels, float availableWidth)
        {
            float x = 0f;
            int rows = 1;
            foreach (string label in labels)
            {
                float w = MeasureButtonWidth(label);
                if (x > 0f && x + w > availableWidth)
                {
                    rows++;
                    x = 0f;
                    if (rows >= 2)
                    {
                        return 2;
                    }
                }
                x += w + 6f;
            }
            return rows;
        }

        private float MeasureButtonWidth(string label, float minWidth = 54f)
        {
            if (_btnStyle == null)
            {
                return Mathf.Max(minWidth, label.Length * 8.5f + 18f);
            }

            Vector2 size = _btnStyle.CalcSize(new GUIContent(label));
            return Mathf.Max(minWidth, Mathf.Ceil(size.x) + 14f);
        }

        private static string BuildWriterButtonLabel(InventoryToolItem tool) =>
            $"{NotebookInventoryBridge.GetFriendlyToolLabel(tool.GearName)} ({Mathf.CeilToInt(tool.ConditionPercent)}%)";

        private static string BuildEraserButtonLabel(InventoryToolItem tool)
        {
            string suffix = GearNames.IsAbrasiveSandEraser(tool.GearName) ? " [ручка]" : string.Empty;
            return $"{NotebookInventoryBridge.GetFriendlyToolLabel(tool.GearName)}{suffix} ({Mathf.CeilToInt(tool.ConditionPercent)}%)";
        }

        private static string GetShortInkLabel(InkColor col) => col switch
        {
            InkColor.Graphite => "Графит",
            InkColor.Black => "Чёрн.",
            InkColor.Blue => "Син.",
            InkColor.Red => "Красн.",
            InkColor.Green => "Зел.",
            _ => col.ToString()
        };

        private void RenderTopToolbar(Rect rect)
        {
            GUI.DrawTexture(rect, _toolbarBgTex);

            string header = _isTornPageMode
                ? "ВЫРВАННЫЙ ЛИСТ ИЗ БЛОКНОТА"
                : "ПОХОДНЫЙ КОЖАНЫЙ БЛОКНОТ";
            GUI.Label(new Rect(rect.x + 14f, rect.y + 6f, 290f, 24f), header, _titleStyle);

            // Mode buttons (Top-Right)
            float modeBtnW = 98f;
            float mx = rect.xMax - (modeBtnW * 4f + 26f);
            DrawModeTab(new Rect(mx, rect.y + 6f, modeBtnW, 26f), "Текст", NotebookEditTool.WriteText);
            DrawModeTab(new Rect(mx + modeBtnW + 4f, rect.y + 6f, modeBtnW, 26f), "Рисунок", NotebookEditTool.FreehandDraw);
            DrawModeTab(new Rect(mx + (modeBtnW + 4f) * 2f, rect.y + 6f, modeBtnW, 26f), "Зачеркнуть", NotebookEditTool.StrikeThrough);
            DrawModeTab(new Rect(mx + (modeBtnW + 4f) * 3f, rect.y + 6f, modeBtnW, 26f), "Ластик", NotebookEditTool.Erase);

            float row2Y = rect.y + 40f;
            float startX = rect.x + 14f;
            float maxX = rect.xMax - 14f;

            if (_activeTool == NotebookEditTool.Erase)
            {
                RenderEraserSelectorRow(startX, row2Y, maxX, rect.yMax - 6f);
            }
            else
            {
                RenderWritingToolRow(startX, row2Y, maxX, rect.yMax - 6f);
            }
        }

        private void RenderWritingToolRow(float startX, float startY, float maxX, float maxY)
        {
            var writers = _inventoryTools.Where(static t => t.IsUsable && GearNames.IsWritingInstrument(t.GearName)).ToList();
            float x = startX;
            float y = startY;

            if (writers.Count == 0)
            {
                if (Settings.Settings.Instance.stationeryMode == StationeryMode.Simplified)
                {
                    DrawColorChoicesWrapped(ref x, ref y, startX, maxX, maxY,
                        new[] { InkColor.Graphite, InkColor.Black, InkColor.Blue, InkColor.Red, InkColor.Green });
                }
                else
                {
                    GUI.Label(new Rect(x, y + 3f, maxX - x, 24f), "В инвентаре нет ручки или карандаша (режим чтения)", _pageInfoStyle);
                }
                return;
            }

            foreach (InventoryToolItem tool in writers)
            {
                string label = BuildWriterButtonLabel(tool);
                float w = MeasureButtonWidth(label, 84f);
                if (x > startX && x + w > maxX)
                {
                    x = startX;
                    y += 32f;
                    if (y + 28f > maxY)
                    {
                        break;
                    }
                }

                bool selected = tool.InstanceId == _selectedWritingToolInstanceId;
                if (DrawNotebookButton(new Rect(x, y, w, 28f), label, selected ? _btnActiveStyle : _btnStyle))
                {
                    _selectedWritingToolInstanceId = tool.InstanceId;
                    IReadOnlyList<InkColor> cols = WritingToolResolver.GetSupportedInkColors(tool.GearName);
                    if (cols.Count > 0)
                    {
                        _activeInkColor = cols[0];
                    }
                    NotebookInventoryBridge.PlayGuiClick();
                }

                x += w + 6f;
            }

            InventoryToolItem activeWriter = GetSelectedWritingTool();
            if (GearNames.IsMulticolorPen(activeWriter.GearName))
            {
                x += 6f;
                IReadOnlyList<InkColor> multiCols = WritingToolResolver.GetSupportedInkColors(activeWriter.GearName);
                DrawColorChoicesWrapped(ref x, ref y, startX, maxX, maxY, multiCols);
            }
        }

        private void DrawColorChoicesWrapped(
            ref float x,
            ref float y,
            float startX,
            float maxX,
            float maxY,
            IReadOnlyList<InkColor> colors)
        {
            foreach (InkColor col in colors)
            {
                string name = GetShortInkLabel(col);
                float w = MeasureButtonWidth(name, 56f);
                if (x > startX && x + w > maxX)
                {
                    x = startX;
                    y += 32f;
                    if (y + 28f > maxY)
                    {
                        break;
                    }
                }

                bool active = _activeInkColor == col;
                if (DrawNotebookButton(new Rect(x, y, w, 28f), name, active ? _btnActiveStyle : _btnStyle))
                {
                    _activeInkColor = col;
                    NotebookInventoryBridge.PlayGuiClick();
                }
                x += w + 5f;
            }
        }

        private void RenderEraserSelectorRow(float startX, float startY, float maxX, float maxY)
        {
            if (Settings.Settings.Instance.stationeryMode == StationeryMode.Simplified)
            {
                string modeNote = Settings.Settings.Instance.allowErasingPenInSimplified
                    ? "Упрощённый режим: ластик стирает карандаш и ручку без предмета (колёсико — размер)"
                    : "Упрощённый режим: ластик стирает карандаш без предмета (колёсико — размер)";
                GUI.Label(new Rect(startX, startY + 3f, maxX - startX, 24f), modeNote, _pageInfoStyle);
                return;
            }

            var erasers = _inventoryTools.Where(static t => t.IsUsable && GearNames.IsAnyEraserTool(t.GearName)).ToList();
            if (erasers.Count == 0)
            {
                GUI.Label(new Rect(startX, startY + 3f, maxX - startX, 24f), "Нет ластика или карандаша с ластиком в инвентаре", _pageInfoStyle);
                return;
            }

            float x = startX;
            float y = startY;
            foreach (InventoryToolItem er in erasers)
            {
                string label = BuildEraserButtonLabel(er);
                float w = MeasureButtonWidth(label, 110f);
                if (x > startX && x + w > maxX)
                {
                    x = startX;
                    y += 32f;
                    if (y + 28f > maxY)
                    {
                        break;
                    }
                }

                bool active = er.InstanceId == _selectedEraserInstanceId;
                if (DrawNotebookButton(new Rect(x, y, w, 28f), label, active ? _btnActiveStyle : _btnStyle))
                {
                    _selectedEraserInstanceId = er.InstanceId;
                    NotebookInventoryBridge.PlayGuiClick();
                }
                x += w + 6f;
            }
        }

        private void RenderPaperBody(Rect bodyRect)
        {
            Rect pageRect;

            if (_isTornPageMode)
            {
                pageRect = new Rect(bodyRect.x + 24f, bodyRect.y + 8f, bodyRect.width - 48f, bodyRect.height - 16f);
                GUI.DrawTexture(pageRect, _paperTex);
            }
            else
            {
                // Stitched cured-leather cover + dark binding spine + crisp ruled page
                GUI.DrawTexture(bodyRect, _leatherTex);
                Rect spineRect = new(bodyRect.x + 14f, bodyRect.y + 10f, 22f, bodyRect.height - 20f);
                GUI.DrawTexture(spineRect, _spineTex);

                pageRect = new Rect(spineRect.xMax + 4f, bodyRect.y + 14f, bodyRect.width - 56f, bodyRect.height - 28f);
                if (_activeNotebook is { HasPages: true })
                {
                    GUI.DrawTexture(pageRect, _paperTex);
                }
                else
                {
                    GUI.Label(
                        pageRect,
                        "Все листы вырваны — осталась кожаная обложка.\nПодшей новую стопку бумаги кнопкой снизу!",
                        _titleStyle);
                    return;
                }
            }

            RenderPageCanvasAndTextPartial(pageRect);
        }

        private void RenderBottomBar(Rect rect)
        {
            GUI.DrawTexture(rect, _toolbarBgTex);

            float closeW = MeasureButtonWidth("Закрыть [Esc]", 104f);
            float rightX = rect.xMax - 12f - closeW;
            if (DrawNotebookButton(new Rect(rightX, rect.y + 9f, closeW, 30f), "Закрыть [Esc]", _btnStyle))
            {
                Close();
            }

            if (!_isTornPageMode && _activeNotebook != null)
            {
                bool prevEnabled = GUI.enabled;
                bool canPrev = _activeNotebook.CurrentPageIndex > 0;
                bool canNext = _activeNotebook.CurrentPageIndex + 1 < _activeNotebook.PageCount;

                float prevW = MeasureButtonWidth("◀ Пред.", 80f);
                float nextW = MeasureButtonWidth("След. ▶", 80f);

                GUI.enabled = prevEnabled && canPrev;
                if (DrawNotebookButton(new Rect(rect.x + 12f, rect.y + 9f, prevW, 30f), "◀ Пред.", _btnStyle))
                {
                    TurnPage(-1);
                }

                GUI.enabled = prevEnabled && canNext;
                if (DrawNotebookButton(new Rect(rect.x + 18f + prevW, rect.y + 9f, nextW, 30f), "След. ▶", _btnStyle))
                {
                    TurnPage(1);
                }

                bool confirmingTear = Time.realtimeSinceStartup <= _tearConfirmDeadline;
                string tearLabel = confirmingTear ? "Точно вырвать?" : "Вырвать лист";
                float tearW = MeasureButtonWidth(tearLabel, 118f);
                rightX -= tearW + 8f;

                GUI.enabled = prevEnabled && _activeNotebook.HasPages;
                if (DrawNotebookButton(new Rect(rightX, rect.y + 9f, tearW, 30f), tearLabel, confirmingTear ? _btnDangerConfirmStyle : _btnDangerStyle))
                {
                    HandleTearPageClicked();
                }

                bool canSew = _activeNotebook.CanAddPaperStack(out int toAdd) && _hasPaperStackInInv && _hasSewingKitInInv;
                string sewLabel = _activeNotebook.PageCount >= NotebookDocument.MaxPageCount
                    ? "Макс. 60 стр."
                    : $"+{Math.Max(1, toAdd)} стр. (Шитьё)";
                float sewW = MeasureButtonWidth(sewLabel, 124f);
                rightX -= sewW + 8f;

                GUI.enabled = prevEnabled && _activeNotebook.PageCount < NotebookDocument.MaxPageCount;
                if (DrawNotebookButton(new Rect(rightX, rect.y + 9f, sewW, 30f), sewLabel, canSew ? _btnActiveStyle : _btnStyle))
                {
                    HandleAddPaperStackClicked();
                }

                GUI.enabled = prevEnabled;

                float infoX = rect.x + 26f + prevW + nextW;
                float infoW = Mathf.Max(80f, rightX - infoX - 8f);
                string pageText = _activeNotebook.HasPages
                    ? $"Стр. {_activeNotebook.CurrentPageIndex + 1} / {_activeNotebook.PageCount}  ({_activeNotebook.CalculateWeightKg():0.00} кг)"
                    : $"0 / {NotebookDocument.MaxPageCount} стр.  ({_activeNotebook.CalculateWeightKg():0.00} кг)";
                GUI.Label(new Rect(infoX, rect.y + 12f, infoW, 24f), pageText, _pageInfoStyle);
            }
            else
            {
                float infoW = Mathf.Max(120f, rightX - (rect.x + 24f));
                GUI.Label(new Rect(rect.x + 16f, rect.y + 12f, infoW, 24f), "Отдельный лист (можно дописать, выложить или сжечь)", _pageInfoStyle);
            }
        }

        private void RenderStatusFooter(Rect rect)
        {
            if (string.IsNullOrEmpty(_statusMessage) || Time.realtimeSinceStartup >= _statusExpireTime)
            {
                return;
            }

            GUI.DrawTexture(rect, _toolbarBgTex);
            GUI.Label(new Rect(rect.x + 12f, rect.y + 2f, rect.width - 24f, rect.height - 4f), _statusMessage, _statusStyle);
        }

        private void RenderActionProgressModal(Rect bodyRect, string title, float progress)
        {
            const float modalW = 340f;
            const float modalH = 92f;
            Rect box = new(
                bodyRect.x + (bodyRect.width - modalW) * 0.5f,
                bodyRect.y + (bodyRect.height - modalH) * 0.5f,
                modalW,
                modalH);

            GUI.DrawTexture(box, _toolbarBgTex);

            GUI.Label(new Rect(box.x + 14f, box.y + 10f, box.width - 28f, 24f), title, _progressLabelStyle);

            Rect track = new(box.x + 18f, box.y + 42f, box.width - 36f, 16f);
            GUI.DrawTexture(track, _progressTrackTex);

            Rect fill = new(track.x + 2f, track.y + 2f, Mathf.Max(0f, (track.width - 4f) * Mathf.Clamp01(progress)), track.height - 4f);
            GUI.DrawTexture(fill, _progressFillTex);

            GUI.Label(new Rect(box.x + 14f, box.y + 64f, box.width - 28f, 20f), "Нажми [Esc] для отмены", _statusStyle);
        }

        private bool DrawNotebookButton(Rect rect, string label, GUIStyle? style)
        {
            if (GUI.enabled && rect.Contains(GetMouseGuiPosition()))
            {
                _hoveringAnyButtonThisFrame = true;
            }

            return GUI.Button(rect, label, style);
        }

        private void SetPointerHandCursor(bool useHand)
        {
            if (useHand == _isHandCursorActive)
            {
                return;
            }

            _isHandCursorActive = useHand;
            try
            {
                if (useHand && _handCursorTex != null)
                {
                    Cursor.SetCursor(_handCursorTex, new Vector2(6f, 1f), CursorMode.Auto);
                }
                else
                {
                    Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
                }
            }
            catch
            {
                // Ignore cursor swap failures outside active graphics context
            }
        }

        private void DrawModeTab(Rect rect, string label, NotebookEditTool tool)
        {
            bool active = _activeTool == tool;
            if (DrawNotebookButton(rect, label, active ? _btnActiveStyle : _btnStyle))
            {
                ResetCanvasDragPartial();
                _activeTool = tool;
                NotebookInventoryBridge.PlayGuiClick();
            }
        }

        private void InvalidateCachedStyles() => _stylesValid = false;

        private void EnsureRenderResources()
        {
            _backdropTex ??= MakeSolidTex(new Color(0.05f, 0.05f, 0.06f, 0.72f));
            _leatherTex ??= MakeSolidTex(new Color(0.27f, 0.15f, 0.08f, 1f));
            _spineTex ??= MakeSolidTex(new Color(0.16f, 0.09f, 0.05f, 1f));
            _toolbarBgTex ??= MakeSolidTex(new Color(0.13f, 0.13f, 0.15f, 0.96f));
            _progressTrackTex ??= MakeSolidTex(new Color(0.07f, 0.07f, 0.09f, 1f));
            _progressFillTex ??= MakeSolidTex(new Color(0.84f, 0.74f, 0.46f, 1f));
            _btnNormalTex ??= MakeSolidTex(new Color(0.22f, 0.23f, 0.26f, 1f));
            _btnActiveTex ??= MakeSolidTex(new Color(0.25f, 0.44f, 0.34f, 1f));
            _btnDangerTex ??= MakeSolidTex(new Color(0.50f, 0.17f, 0.17f, 1f));
            _btnDangerConfirmTex ??= MakeSolidTex(new Color(0.72f, 0.19f, 0.19f, 1f));
            _paperTex ??= MakePaperBaseTexture(128, 128);
            _paperRuleTex ??= MakeSolidTex(new Color(0.72f, 0.77f, 0.81f, 0.92f));
            _paperMarginTex ??= MakeSolidTex(new Color(0.82f, 0.55f, 0.53f, 0.94f));
            _eraserRingTex ??= MakeEraserRingTexture(128);
            _handCursorTex ??= MakeHandCursorTexture();

            if (_stylesValid && _titleStyle != null)
            {
                return;
            }

            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            _titleStyle.normal.textColor = new Color(0.92f, 0.88f, 0.78f);

            _pageInfoStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                alignment = TextAnchor.MiddleLeft
            };
            _pageInfoStyle.normal.textColor = new Color(0.84f, 0.84f, 0.86f);

            _statusStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _statusStyle.normal.textColor = new Color(0.96f, 0.84f, 0.48f);

            _progressLabelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _progressLabelStyle.normal.textColor = new Color(0.94f, 0.92f, 0.86f);

            _btnStyle = MakeButtonStyle(_btnNormalTex, new Color(0.90f, 0.90f, 0.92f));
            _btnActiveStyle = MakeButtonStyle(_btnActiveTex, Color.white);
            _btnDangerStyle = MakeButtonStyle(_btnDangerTex, new Color(0.96f, 0.92f, 0.92f));
            _btnDangerConfirmStyle = MakeButtonStyle(_btnDangerConfirmTex, Color.white);
            _stylesValid = true;
        }

        private static GUIStyle MakeButtonStyle(Texture2D bg, Color textCol)
        {
            var st = new GUIStyle(GUI.skin.button)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                padding = new RectOffset(8, 8, 3, 3)
            };
            st.normal.background = bg;
            st.hover.background = bg;
            st.active.background = bg;
            st.normal.textColor = textCol;
            st.hover.textColor = Color.white;
            st.active.textColor = Color.white;
            return st;
        }

        private static Texture2D MakeSolidTex(Color c)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, mipChain: false)
            {
                hideFlags = HideFlags.HideAndDontSave
            };
            tex.SetPixels(new[] { c, c, c, c });
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            return tex;
        }

        private static Texture2D MakePaperBaseTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp
            };

            var pixels = new Color[w * h];
            Color cream = new(0.91f, 0.88f, 0.80f, 1f);
            for (int y = 0; y < h; y++)
            {
                // Subtle warm handmade-paper shading without baked horizontal rules
                float vShade = 1f - 0.015f * Mathf.Abs((y / (float)(h - 1)) - 0.5f);
                for (int x = 0; x < w; x++)
                {
                    int hash = ((x * 73856093) ^ (y * 19349663)) & 0xFF;
                    float grain = ((hash / 255f) - 0.5f) * 0.012f;
                    pixels[y * w + x] = new Color(
                        Mathf.Clamp01(cream.r * vShade + grain),
                        Mathf.Clamp01(cream.g * vShade + grain),
                        Mathf.Clamp01(cream.b * vShade + grain),
                        1f);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            return tex;
        }

        private void RenderPaperRuleGrid(Rect pageRect, in RuledPaperLayout layout)
        {
            if (_paperRuleTex != null)
            {
                float maxRuleY = pageRect.yMax - 8f;
                for (int i = 0; i < layout.VisibleLineCount; i++)
                {
                    float y = pageRect.y + layout.GetRuleOffsetY(i);
                    if (y > maxRuleY)
                    {
                        break;
                    }

                    GUI.DrawTexture(new Rect(pageRect.x, y, pageRect.width, 1f), _paperRuleTex);
                }
            }

            if (_paperMarginTex != null)
            {
                float mx = Mathf.Round(pageRect.x + layout.MarginLineOffsetX);
                GUI.DrawTexture(new Rect(mx, pageRect.y, 2f, pageRect.height), _paperMarginTex);
            }
        }

        private static Texture2D MakeEraserRingTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color[size * size];
            float center = (size - 1) * 0.5f;
            float outerRadius = center - 1.5f;
            float innerRadius = outerRadius - 3.2f;

            for (int y = 0; y < size; y++)
            {
                float dy = y - center;
                for (int x = 0; x < size; x++)
                {
                    float dx = x - center;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    Color c;
                    if (dist <= innerRadius)
                    {
                        c = new Color(1f, 1f, 1f, 0.14f);
                    }
                    else if (dist <= outerRadius)
                    {
                        float edgeDist = Mathf.Min(dist - innerRadius, outerRadius - dist);
                        float alpha = Mathf.Clamp01(edgeDist * 1.4f + 0.35f);
                        c = new Color(1f, 1f, 1f, alpha);
                    }
                    else
                    {
                        c = new Color(1f, 1f, 1f, 0f);
                    }

                    pixels[y * size + x] = c;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            return tex;
        }

        private static Texture2D MakeHandCursorTexture()
        {
            // 24x24 classic pointing-hand cursor (hotspot at fingertip x=6, y=1)
            string[] rows =
            {
                "     ##                 ",
                "    #..#                ",
                "    #..#                ",
                "    #..#                ",
                "    #..#                ",
                "    #..#                ",
                "    #..###              ",
                "    #..#..###           ",
                "    #..#..#..##         ",
                "  ###..#..#..#.#        ",
                " #..#..........#        ",
                " #...#.........#        ",
                "  #..#.........#        ",
                "  #............#        ",
                "   #...........#        ",
                "   #..........#         ",
                "    #.........#         ",
                "    #........#          ",
                "     #.......#          ",
                "     #sssssss#          ",
                "     #########          ",
                "                        ",
                "                        ",
                "                        "
            };

            const int size = 24;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Point
            };

            var pixels = new Color[size * size];
            Color outline = new(0.10f, 0.11f, 0.13f, 1f);
            Color fill = Color.white;
            Color shade = new(0.85f, 0.87f, 0.90f, 1f);

            for (int r = 0; r < size; r++)
            {
                string row = rows[r];
                int texY = size - 1 - r;
                for (int x = 0; x < size; x++)
                {
                    char ch = x < row.Length ? row[x] : ' ';
                    pixels[texY * size + x] = ch switch
                    {
                        '#' => outline,
                        '.' => fill,
                        's' => shade,
                        _ => Color.clear
                    };
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            return tex;
        }

        private void DisposeRenderTextures()
        {
            SetPointerHandCursor(false);
            DestroyTex(ref _backdropTex);
            DestroyTex(ref _leatherTex);
            DestroyTex(ref _spineTex);
            DestroyTex(ref _paperTex);
            DestroyTex(ref _paperRuleTex);
            DestroyTex(ref _paperMarginTex);
            DestroyTex(ref _eraserRingTex);
            DestroyTex(ref _toolbarBgTex);
            DestroyTex(ref _progressTrackTex);
            DestroyTex(ref _progressFillTex);
            DestroyTex(ref _btnNormalTex);
            DestroyTex(ref _btnActiveTex);
            DestroyTex(ref _btnDangerTex);
            DestroyTex(ref _btnDangerConfirmTex);
            DestroyTex(ref _handCursorTex);
            DisposeCanvasPartial();
            _stylesValid = false;
        }

        private static void DestroyTex(ref Texture2D? tex)
        {
            if (tex != null)
            {
                UnityEngine.Object.Destroy(tex);
                tex = null;
            }
        }
    }
}
