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
        private Texture2D? _tornStubTex;
        private Texture2D? _toolbarBgTex;
        private Texture2D? _btnNormalTex;
        private Texture2D? _btnActiveTex;
        private Texture2D? _btnDangerTex;

        private GUIStyle? _titleStyle;
        private GUIStyle? _statusStyle;
        private GUIStyle? _btnStyle;
        private GUIStyle? _btnActiveStyle;
        private GUIStyle? _btnDangerStyle;
        private GUIStyle? _pageInfoStyle;
        private bool _stylesValid;

        public void OnGUI()
        {
            if (!_isOpen)
            {
                return;
            }

            EnsureRenderResources();

            Event? ev = Event.current;
            if (ev != null && ev.type == EventType.KeyDown)
            {
                GUIUtility.keyboardControl = 0;
                if (ev.keyCode == KeyCode.Escape)
                {
                    ev.Use();
                    Close();
                    return;
                }
            }

            float sw = Screen.width;
            float sh = Screen.height;
            GUI.DrawTexture(new Rect(0f, 0f, sw, sh), _backdropTex);

            float outerW = Mathf.Clamp(sw * 0.56f, 680f, 960f);
            float outerH = Mathf.Clamp(sh * 0.84f, 560f, 880f);
            Rect outerRect = new((sw - outerW) * 0.5f, (sh - outerH) * 0.5f, outerW, outerH);

            // Top & bottom toolbar bars + central leather/paper surface
            Rect topBarRect = new(outerRect.x, outerRect.y, outerRect.width, 76f);
            Rect bottomBarRect = new(outerRect.x, outerRect.yMax - 48f, outerRect.width, 48f);
            Rect bodyRect = new(outerRect.x, topBarRect.yMax + 6f, outerRect.width, bottomBarRect.y - topBarRect.yMax - 12f);

            RenderTopToolbar(topBarRect);
            RenderPaperBody(bodyRect);
            RenderBottomBar(bottomBarRect);

            if (!string.IsNullOrEmpty(_statusMessage) && Time.realtimeSinceStartup < _statusExpireTime)
            {
                Rect toastRect = new(outerRect.x + 16f, bottomBarRect.y - 30f, outerRect.width - 32f, 24f);
                GUI.Label(toastRect, _statusMessage, _statusStyle);
            }
        }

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

            // Second row: active writing instrument / 4-color pen switcher / eraser selector
            float row2Y = rect.y + 40f;
            float curX = rect.x + 14f;

            if (_activeTool == NotebookEditTool.Erase)
            {
                RenderEraserSelectorRow(curX, row2Y, rect.xMax - 14f);
            }
            else
            {
                RenderWritingToolRow(curX, row2Y, rect.xMax - 14f);
            }
        }

        private void RenderWritingToolRow(float startX, float y, float maxX)
        {
            var writers = _inventoryTools.Where(static t => t.IsUsable && GearNames.IsWritingInstrument(t.GearName)).ToList();
            float x = startX;

            if (writers.Count == 0)
            {
                if (Settings.Settings.Instance.stationeryMode == StationeryMode.Simplified)
                {
                    DrawColorChoices(x, y, new[] { InkColor.Graphite, InkColor.Black, InkColor.Blue, InkColor.Red, InkColor.Green });
                }
                else
                {
                    GUI.Label(new Rect(x, y + 3f, maxX - x, 24f), "В инвентаре нет ручки или карандаша (режим чтения)", _pageInfoStyle);
                }
                return;
            }

            foreach (InventoryToolItem tool in writers)
            {
                string label = $"{NotebookInventoryBridge.GetFriendlyToolLabel(tool.GearName)} ({Mathf.CeilToInt(tool.ConditionPercent)}%)";
                float w = Mathf.Min(156f, Mathf.Max(105f, label.Length * 7.8f));
                if (x + w > maxX - 180f && writers.Count > 3)
                {
                    w = 118f;
                }

                bool selected = tool.InstanceId == _selectedWritingToolInstanceId;
                if (GUI.Button(new Rect(x, y, w, 28f), label, selected ? _btnActiveStyle : _btnStyle))
                {
                    _selectedWritingToolInstanceId = tool.InstanceId;
                    IReadOnlyList<InkColor> cols = WritingToolResolver.GetSupportedInkColors(tool.GearName);
                    if (cols.Count > 0)
                    {
                        _activeInkColor = cols[0];
                    }
                    NotebookInventoryBridge.PlayGuiClick();
                }

                x += w + 5f;
                if (x > maxX - 175f)
                {
                    break;
                }
            }

            InventoryToolItem activeWriter = GetSelectedWritingTool();
            if (GearNames.IsMulticolorPen(activeWriter.GearName))
            {
                IReadOnlyList<InkColor> multiCols = WritingToolResolver.GetSupportedInkColors(activeWriter.GearName);
                DrawColorChoices(Mathf.Max(x + 8f, maxX - 240f), y, multiCols);
            }
        }

        private void DrawColorChoices(float x, float y, IReadOnlyList<InkColor> colors)
        {
            foreach (InkColor col in colors)
            {
                string name = col switch
                {
                    InkColor.Graphite => "Графит",
                    InkColor.Black => "Чёрн.",
                    InkColor.Blue => "Син.",
                    InkColor.Red => "Красн.",
                    InkColor.Green => "Зел.",
                    _ => col.ToString()
                };

                bool active = _activeInkColor == col;
                if (GUI.Button(new Rect(x, y, 54f, 28f), name, active ? _btnActiveStyle : _btnStyle))
                {
                    _activeInkColor = col;
                    NotebookInventoryBridge.PlayGuiClick();
                }
                x += 58f;
            }
        }

        private void RenderEraserSelectorRow(float startX, float y, float maxX)
        {
            if (Settings.Settings.Instance.stationeryMode == StationeryMode.Simplified)
            {
                string modeNote = Settings.Settings.Instance.allowErasingPenInSimplified
                    ? "Упрощённый режим: ластик стирает карандаш и ручку без предмета"
                    : "Упрощённый режим: ластик стирает карандаш без предмета (ручка не стирается)";
                GUI.Label(new Rect(startX, y + 3f, maxX - startX, 24f), modeNote, _pageInfoStyle);
                return;
            }

            var erasers = _inventoryTools.Where(static t => t.IsUsable && GearNames.IsAnyEraserTool(t.GearName)).ToList();
            if (erasers.Count == 0)
            {
                GUI.Label(new Rect(startX, y + 3f, maxX - startX, 24f), "Нет ластика или карандаша с ластиком в инвентаре", _pageInfoStyle);
                return;
            }

            float x = startX;
            foreach (InventoryToolItem er in erasers)
            {
                string suffix = GearNames.IsAbrasiveSandEraser(er.GearName) ? " [стирает ручку]" : "";
                string label = $"{NotebookInventoryBridge.GetFriendlyToolLabel(er.GearName)}{suffix} ({Mathf.CeilToInt(er.ConditionPercent)}%)";
                float w = Mathf.Clamp(label.Length * 7.6f, 130f, 245f);
                bool active = er.InstanceId == _selectedEraserInstanceId;
                if (GUI.Button(new Rect(x, y, w, 28f), label, active ? _btnActiveStyle : _btnStyle))
                {
                    _selectedEraserInstanceId = er.InstanceId;
                    NotebookInventoryBridge.PlayGuiClick();
                }
                x += w + 6f;
                if (x > maxX - 120f)
                {
                    break;
                }
            }
        }

        private void RenderPaperBody(Rect bodyRect)
        {
            Rect pageRect;

            if (_isTornPageMode)
            {
                // Single torn sheet without leather cover, showing ragged left spine edge
                pageRect = new Rect(bodyRect.x + 28f, bodyRect.y + 8f, bodyRect.width - 56f, bodyRect.height - 16f);
                GUI.DrawTexture(pageRect, _paperTex);
                GUI.DrawTexture(new Rect(pageRect.x - 10f, pageRect.y, 14f, pageRect.height), _tornStubTex);
            }
            else
            {
                // Stitched cured-leather cover + dark binding spine + torn-page ragged stubs
                GUI.DrawTexture(bodyRect, _leatherTex);
                Rect spineRect = new(bodyRect.x + 14f, bodyRect.y + 10f, 22f, bodyRect.height - 20f);
                GUI.DrawTexture(spineRect, _spineTex);

                pageRect = new Rect(spineRect.xMax + 4f, bodyRect.y + 14f, bodyRect.width - 56f, bodyRect.height - 28f);
                if (_activeNotebook is { HasPages: true })
                {
                    GUI.DrawTexture(pageRect, _paperTex);

                    // Render visual ragged stubs along the left binding where prior pages were ripped out!
                    foreach (float offset in _activeNotebook.TornSpineStubOffsets)
                    {
                        float stubH = Mathf.Min(76f, pageRect.height * 0.16f);
                        float sy = Mathf.Clamp(pageRect.y + offset * pageRect.height - stubH * 0.5f, pageRect.y + 4f, pageRect.yMax - stubH - 4f);
                        GUI.DrawTexture(new Rect(spineRect.xMax - 2f, sy, 12f, stubH), _tornStubTex);
                    }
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

            if (!_isTornPageMode && _activeNotebook != null)
            {
                bool canPrev = _activeNotebook.CurrentPageIndex > 0;
                bool canNext = _activeNotebook.CurrentPageIndex + 1 < _activeNotebook.PageCount;

                GUI.enabled = canPrev;
                if (GUI.Button(new Rect(rect.x + 12f, rect.y + 9f, 82f, 30f), "◀ Пред.", _btnStyle))
                {
                    TurnPage(-1);
                }

                GUI.enabled = canNext;
                if (GUI.Button(new Rect(rect.x + 100f, rect.y + 9f, 82f, 30f), "След. ▶", _btnStyle))
                {
                    TurnPage(1);
                }
                GUI.enabled = true;

                string pageText = _activeNotebook.HasPages
                    ? $"Стр. {_activeNotebook.CurrentPageIndex + 1} / {_activeNotebook.PageCount}  ({ _activeNotebook.CalculateWeightKg():0.00} кг)"
                    : $"0 / {NotebookDocument.MaxPageCount} стр.  ({_activeNotebook.CalculateWeightKg():0.00} кг)";
                GUI.Label(new Rect(rect.x + 190f, rect.y + 12f, 215f, 24f), pageText, _pageInfoStyle);

                bool canSew = _activeNotebook.CanAddPaperStack(out int toAdd) && _hasPaperStackInInv && _hasSewingKitInInv;
                GUI.enabled = _activeNotebook.PageCount < NotebookDocument.MaxPageCount;
                string sewLabel = _activeNotebook.PageCount >= NotebookDocument.MaxPageCount
                    ? "Макс. 60 стр."
                    : $"+{Math.Max(1, toAdd)} стр. (Шитьё)";
                if (GUI.Button(new Rect(rect.xMax - 376f, rect.y + 9f, 128f, 30f), sewLabel, canSew ? _btnActiveStyle : _btnStyle))
                {
                    HandleAddPaperStackClicked();
                }

                GUI.enabled = _activeNotebook.HasPages;
                bool confirmingTear = Time.realtimeSinceStartup <= _tearConfirmDeadline;
                string tearLabel = confirmingTear ? "Точно вырвать?" : "Вырвать лист";
                if (GUI.Button(new Rect(rect.xMax - 242f, rect.y + 9f, 126f, 30f), tearLabel, confirmingTear ? _btnDangerStyle : _btnStyle))
                {
                    HandleTearPageClicked();
                }
                GUI.enabled = true;
            }
            else
            {
                GUI.Label(new Rect(rect.x + 16f, rect.y + 12f, 360f, 24f), "Отдельный лист (можно дописать, выложить или сжечь)", _pageInfoStyle);
            }

            if (GUI.Button(new Rect(rect.xMax - 110f, rect.y + 9f, 98f, 30f), "Закрыть [Esc]", _btnStyle))
            {
                Close();
            }
        }

        private void DrawModeTab(Rect rect, string label, NotebookEditTool tool)
        {
            bool active = _activeTool == tool;
            if (GUI.Button(rect, label, active ? _btnActiveStyle : _btnStyle))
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
            _btnNormalTex ??= MakeSolidTex(new Color(0.22f, 0.23f, 0.26f, 1f));
            _btnActiveTex ??= MakeSolidTex(new Color(0.25f, 0.44f, 0.34f, 1f));
            _btnDangerTex ??= MakeSolidTex(new Color(0.58f, 0.18f, 0.18f, 1f));
            _paperTex ??= MakeRuledPaperTexture(512, 640);
            _tornStubTex ??= MakeTornStubTexture(16, 128);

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
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _statusStyle.normal.textColor = new Color(0.96f, 0.84f, 0.48f);

            _btnStyle = MakeButtonStyle(_btnNormalTex, new Color(0.90f, 0.90f, 0.92f));
            _btnActiveStyle = MakeButtonStyle(_btnActiveTex, Color.white);
            _btnDangerStyle = MakeButtonStyle(_btnDangerTex, Color.white);
            _stylesValid = true;
        }

        private static GUIStyle MakeButtonStyle(Texture2D bg, Color textCol)
        {
            var st = new GUIStyle(GUI.skin.button)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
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

        private static Texture2D MakeRuledPaperTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp
            };

            var pixels = new Color[w * h];
            Color cream = new(0.91f, 0.88f, 0.80f, 1f);
            Color ruleCol = new(0.73f, 0.77f, 0.80f, 1f);
            Color marginCol = new(0.82f, 0.56f, 0.54f, 1f);
            int marginX = (int)(w * 0.085f);

            for (int y = 0; y < h; y++)
            {
                bool isRule = y < h - 42 && y > 24 && (y % 28 == 0);
                for (int x = 0; x < w; x++)
                {
                    Color col = cream;
                    if (isRule)
                    {
                        col = ruleCol;
                    }
                    if (Math.Abs(x - marginX) <= 1)
                    {
                        col = marginCol;
                    }
                    pixels[y * w + x] = col;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            return tex;
        }

        private static Texture2D MakeTornStubTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp
            };

            var pixels = new Color[w * h];
            Color stubPaper = new(0.85f, 0.81f, 0.72f, 1f);
            Color shadowEdge = new(0.62f, 0.58f, 0.50f, 0.9f);
            Color clear = new(0f, 0f, 0f, 0f);

            for (int y = 0; y < h; y++)
            {
                // Deterministic jagged torn-paper profile
                int jagWidth = 5 + ((y * 7 + (y / 5) * 11) % (w - 6));
                for (int x = 0; x < w; x++)
                {
                    if (x < jagWidth - 1)
                    {
                        pixels[y * w + x] = stubPaper;
                    }
                    else if (x == jagWidth - 1)
                    {
                        pixels[y * w + x] = shadowEdge;
                    }
                    else
                    {
                        pixels[y * w + x] = clear;
                    }
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            return tex;
        }

        private void DisposeRenderTextures()
        {
            DestroyTex(ref _backdropTex);
            DestroyTex(ref _leatherTex);
            DestroyTex(ref _spineTex);
            DestroyTex(ref _paperTex);
            DestroyTex(ref _tornStubTex);
            DestroyTex(ref _toolbarBgTex);
            DestroyTex(ref _btnNormalTex);
            DestroyTex(ref _btnActiveTex);
            DestroyTex(ref _btnDangerTex);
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
