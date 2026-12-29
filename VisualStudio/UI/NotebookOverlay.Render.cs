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
        private Texture2D? _centerSeamTex;
        private Texture2D? _creaseShadowLeftTex;
        private Texture2D? _creaseShadowRightTex;
        private Texture2D? _activePageAccentTex;
        private Texture2D? _emptyCoverInsetTex;
        private Texture2D? _paperTex;
        private Texture2D? _paperRuleTex;
        private Texture2D? _paperMarginTex;
        private Texture2D? _caretTex;
        private Texture2D? _eraserRingTex;
        private Texture2D? _toolbarBgTex;
        private Texture2D? _progressTrackTex;
        private Texture2D? _progressFillTex;
        private Texture2D? _btnNormalTex;
        private Texture2D? _btnActiveTex;
        private Texture2D? _btnDangerTex;
        private Texture2D? _btnDangerConfirmTex;
        private Texture2D? _btnInkBlackTex;
        private Texture2D? _btnInkBlueTex;
        private Texture2D? _btnInkRedTex;
        private Texture2D? _btnInkGreenTex;
        private Texture2D? _dropdownBorderTex;
        private Texture2D? _selectionOutlineTex;
        private Texture2D? _handCursorTex;
        private bool _hoveringAnyButtonThisFrame;
        private bool _isHandCursorActive;

        private readonly GUIContent _measureGuiContent = new();
        private GUIStyle? _titleStyle;
        private GUIStyle? _statusStyle;
        private GUIStyle? _btnStyle;
        private GUIStyle? _btnActiveStyle;
        private GUIStyle? _btnDangerStyle;
        private GUIStyle? _btnDangerConfirmStyle;
        private GUIStyle? _btnInkBlackStyle;
        private GUIStyle? _btnInkBlueStyle;
        private GUIStyle? _btnInkRedStyle;
        private GUIStyle? _btnInkGreenStyle;
        private GUIStyle? _pageInfoStyle;
        private GUIStyle? _pageNumberStyle;
        private GUIStyle? _pageNumberActiveStyle;
        private GUIStyle? _progressLabelStyle;
        private GUIStyle? _ribbonBadgeStyle;
        private GUIStyle? _titleInputTextStyle;
        private GUIStyle? _titlePlaceholderStyle;
        private int _cachedRibbonBadgeNumber = -1;
        private string _cachedRibbonBadgeString = string.Empty;
        private int _cachedRibbonHintPage = -2;
        private bool _cachedRibbonHintActive;
        private bool _cachedRibbonHintRu;
        private string _cachedRibbonHintText = string.Empty;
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
                    else if (_isEditingTitle)
                    {
                        CancelTitleEdit(silent: false);
                    }
                    else if (_isEditingPageJump)
                    {
                        CancelPageJumpEdit(silent: false);
                    }
                    else if (IsAnyDropdownOpen)
                    {
                        CloseActiveDropdown();
                    }
                    else if (_isSearchBarOpen)
                    {
                        CloseSearchBar(silent: false);
                    }
                    else
                    {
                        Close();
                    }
                    return;
                }

                if (!IsActionInProgress)
                {
                    bool ctrl = ev.control || ev.command;
                    if (!_isTornPageMode)
                    {
                        if (ev.keyCode == KeyCode.F2)
                        {
                            BeginTitleEdit();
                            ev.Use();
                            return;
                        }

                        if (ctrl && ev.keyCode == KeyCode.G)
                        {
                            BeginPageJumpEdit();
                            ev.Use();
                            return;
                        }

                        if (ctrl && ev.keyCode == KeyCode.F)
                        {
                            OpenOrFocusSearchBar();
                            ev.Use();
                            return;
                        }

                        if (_isSearchBarOpen && ev.keyCode == KeyCode.F3)
                        {
                            StepSearchMatch(ev.shift ? -1 : 1);
                            ev.Use();
                            return;
                        }
                    }

                    if (_isEditingTitle)
                    {
                        HandleTitleEditKeyDown(ev);
                        return;
                    }

                    if (_isEditingPageJump)
                    {
                        HandlePageJumpKeyDown(ev);
                        return;
                    }

                    if (_isSearchBarOpen && _isSearchInputFocused)
                    {
                        HandleSearchKeyDown(ev);
                        return;
                    }

                    if (ctrl && ev.keyCode == KeyCode.D)
                    {
                        RequestSurvivalStampInsert();
                        ev.Use();
                        return;
                    }
                }
            }

            float sw = Screen.width;
            float sh = Screen.height;
            GUI.DrawTexture(new Rect(0f, 0f, sw, sh), _backdropTex);

            NotebookWindowMetrics metrics = NotebookSpreadLayout.ComputeWindowMetrics(
                sw,
                sh,
                _isTwoPageSpread,
                _isTornPageMode);
            float outerW = metrics.OuterWidth;
            float outerH = metrics.OuterHeight;
            Rect outerRect = new((sw - outerW) * 0.5f, (sh - outerH) * 0.5f, outerW, outerH);

            // Fixed single-row top bar height so the paper sheet never shrinks when many tools are carried
            const float topBarH = FixedTopBarHeight;
            const float statusBarH = 28f;
            const float bottomBarH = 48f;
            const float searchBarH = 34f;

            Rect topBarRect = new(outerRect.x, outerRect.y, outerRect.width, topBarH);
            Rect reservedFooterSlot = new(outerRect.x, outerRect.yMax - statusBarH, outerRect.width, statusBarH);
            Rect bottomBarRect = new(outerRect.x, reservedFooterSlot.y - bottomBarH - 4f, outerRect.width, bottomBarH);
            Rect bodyRect = new(outerRect.x, topBarRect.yMax + 6f, outerRect.width, bottomBarRect.y - topBarRect.yMax - 12f);

            bool showSearchBar = _isSearchBarOpen && !_isTornPageMode && _activeNotebook is { HasPages: true };
            Rect searchBarRect = showSearchBar
                ? new Rect(outerRect.x, bottomBarRect.yMax + 4f, outerRect.width, searchBarH)
                : Rect.zero;
            Rect statusFooterRect = showSearchBar
                ? new Rect(outerRect.x, Mathf.Min(sh - statusBarH - 2f, searchBarRect.yMax + 3f), outerRect.width, statusBarH)
                : reservedFooterSlot;

            bool prevEnabled = GUI.enabled;
            if (IsActionInProgress)
            {
                GUI.enabled = false;
            }

            if (!IsActionInProgress && !IsAnyDropdownOpen)
            {
                HandleBookmarkRibbonInput(bodyRect, IsTwoPageSpreadActive);
            }

            HandleOutsidePageJumpClick(ev);
            HandleOutsideSearchFocusClick(ev, searchBarRect);

            RenderTopToolbar(topBarRect);
            HandleOutsideTitleEditClick(ev);
            RenderPaperBody(bodyRect);
            RenderBottomBar(bottomBarRect);
            if (showSearchBar)
            {
                RenderSearchBar(searchBarRect, _isRussianUi);
            }
            RenderBookmarkRibbonTail(bodyRect, IsTwoPageSpreadActive);
            RenderOpenDropdownPopup(outerRect);

            GUI.enabled = prevEnabled;

            RenderStatusFooter(statusFooterRect);

            if (_isTearingPage)
            {
                RenderActionProgressModal(bodyRect, NotebookLocalization.TearingPageModalTitle(_isRussianUi), GetTearProgress01());
            }
            else if (_isSewingPages)
            {
                RenderActionProgressModal(bodyRect, NotebookLocalization.SewingPagesModalTitle(_isRussianUi), GetSewProgress01());
            }

            if (isRepaint)
            {
                SetPointerHandCursor(_hoveringAnyButtonThisFrame && !IsActionInProgress);
            }
        }

        private float MeasureButtonWidth(string label, float minWidth = 54f, bool hasIcon = false)
        {
            float iconExtra = hasIcon ? 16f : 0f;
            if (_btnStyle == null)
            {
                return Mathf.Max(minWidth, label.Length * 8.5f + 18f + iconExtra);
            }

            _measureGuiContent.text = label;
            Vector2 size = _btnStyle.CalcSize(_measureGuiContent);
            _measureGuiContent.text = string.Empty;
            return Mathf.Max(minWidth, Mathf.Ceil(size.x) + 12f + iconExtra);
        }

        private void RenderPaperBody(Rect bodyRect)
        {
            if (_isTornPageMode)
            {
                Rect tornRect = new(bodyRect.x + 24f, bodyRect.y + 8f, bodyRect.width - 48f, bodyRect.height - 16f);
                if (_leatherEdgeShadeTopTex != null)
                {
                    GUI.DrawTexture(new Rect(tornRect.x + 3f, tornRect.yMax, tornRect.width, 8f), _leatherEdgeShadeTopTex);
                }
                GUI.DrawTexture(tornRect, _paperTex);
                RenderPageCanvasAndTextPartial(tornRect);
                return;
            }

            // Detailed stitched leather cover, burnished bevel rim, and sculpted left spine (or spread notch)
            RenderDetailedLeatherCover(bodyRect, IsTwoPageSpreadActive);

            if (_activeNotebook is not { HasPages: true })
            {
                Rect emptyRect = new(bodyRect.x + 40f, bodyRect.y + 14f, bodyRect.width - 56f, bodyRect.height - 28f);
                GUI.Label(
                    emptyRect,
                    NotebookLocalization.EmptyNotebookCoverMessage(_isRussianUi),
                    _titleStyle);
                return;
            }

            if (!IsTwoPageSpreadActive)
            {
                Rect pageRect = new(bodyRect.x + 40f, bodyRect.y + 14f, bodyRect.width - 56f, bodyRect.height - 28f);
                RenderPageStackBackdrop(pageRect, _activeNotebook.PageCount, showLeftStack: false, showRightStack: true);

                // Unchanged ruled paper sheet
                GUI.DrawTexture(pageRect, _paperTex);
                RenderPageCanvasAndTextPartial(pageRect);
                RenderSheetTopBookmarkMarker(pageRect, isBookmarkedSheet: _activeNotebook.HasValidBookmark && _activeNotebook.BookmarkedPageIndex == _activeNotebook.CurrentPageIndex);

                // Soft binding tuck shadow along the left edge where the sheet enters the sculpted spine
                if (_creaseShadowRightTex != null)
                {
                    GUI.DrawTexture(new Rect(pageRect.x, pageRect.y, 14f, pageRect.height), _creaseShadowRightTex);
                }
                return;
            }

            // Two-Page Spread: left sheet + central notebook binding seam + right sheet (or inside back cover)
            const float edgePadX = 16f;
            const float edgePadY = 14f;
            float seamW = NotebookSpreadLayout.SpreadCenterSeamWidth;
            float seamX = Mathf.Round(bodyRect.x + (bodyRect.width - seamW) * 0.5f);

            Rect leftPageRect = new(
                bodyRect.x + edgePadX,
                bodyRect.y + edgePadY,
                Mathf.Max(120f, seamX - (bodyRect.x + edgePadX)),
                bodyRect.height - edgePadY * 2f);

            Rect rightPageRect = new(
                seamX + seamW,
                bodyRect.y + edgePadY,
                Mathf.Max(120f, (bodyRect.xMax - edgePadX) - (seamX + seamW)),
                bodyRect.height - edgePadY * 2f);

            SpreadVisiblePages vis = NotebookSpreadLayout.ResolveVisiblePages(
                _activeNotebook.PageCount,
                _activeNotebook.CurrentPageIndex,
                isTwoPageSpread: true);

            NotebookPageContent leftPage = _activeNotebook.Pages[vis.LeftPageIndex];
            NotebookPageContent? rightPage = vis.HasRightPage ? _activeNotebook.Pages[vis.RightPageIndex] : null;

            int leftStackPages = Math.Max(1, vis.LeftPageIndex + 1);
            int rightStackPages = Math.Max(0, _activeNotebook.PageCount - vis.LeftPageIndex - 1);

            RenderPageStackBackdrop(leftPageRect, leftStackPages, showLeftStack: true, showRightStack: false);
            if (rightPage != null)
            {
                RenderPageStackBackdrop(rightPageRect, rightStackPages, showLeftStack: false, showRightStack: true);
            }

            GUI.DrawTexture(leftPageRect, _paperTex);
            if (rightPage != null)
            {
                GUI.DrawTexture(rightPageRect, _paperTex);
            }
            else if (_emptyCoverInsetTex != null)
            {
                GUI.DrawTexture(rightPageRect, _emptyCoverInsetTex);
            }

            RenderSpreadPagesPartial(
                leftPageRect,
                leftPage,
                vis.LeftPageIndex,
                rightPageRect,
                rightPage,
                vis.RightPageIndex,
                vis.ActivePageIndex);

            // Soft inner-page gutter shadows curving into the central binding fold
            const float gutterShadowW = 24f;
            if (_creaseShadowLeftTex != null)
            {
                GUI.DrawTexture(new Rect(leftPageRect.xMax - gutterShadowW, leftPageRect.y, gutterShadowW, leftPageRect.height), _creaseShadowLeftTex);
            }
            if (rightPage != null && _creaseShadowRightTex != null)
            {
                GUI.DrawTexture(new Rect(rightPageRect.x, rightPageRect.y, gutterShadowW, rightPageRect.height), _creaseShadowRightTex);
            }

            // Central stitched notebook seam
            Rect centerSeamRect = new(seamX, bodyRect.y + 8f, seamW, bodyRect.height - 16f);
            GUI.DrawTexture(centerSeamRect, _centerSeamTex ?? _spineTex);

            // Subtle active-sheet highlight + corner page numbers using live post-click CurrentPageIndex
            int liveActiveIndex = _activeNotebook.CurrentPageIndex;
            int bookmarkedIndex = _activeNotebook.HasValidBookmark ? _activeNotebook.BookmarkedPageIndex : -1;
            RenderSheetTopBookmarkMarker(leftPageRect, isBookmarkedSheet: bookmarkedIndex == vis.LeftPageIndex);
            DrawSpreadPageFooter(leftPageRect, vis.LeftPageIndex + 1, isLeft: true, isActive: liveActiveIndex == vis.LeftPageIndex);
            if (rightPage != null)
            {
                RenderSheetTopBookmarkMarker(rightPageRect, isBookmarkedSheet: bookmarkedIndex == vis.RightPageIndex);
                DrawSpreadPageFooter(rightPageRect, vis.RightPageIndex + 1, isLeft: false, isActive: liveActiveIndex == vis.RightPageIndex);
            }
        }

        private void DrawSpreadPageFooter(Rect sheetRect, int oneBasedPageNumber, bool isLeft, bool isActive)
        {
            if (isActive && _activePageAccentTex != null)
            {
                GUI.DrawTexture(new Rect(sheetRect.x, sheetRect.yMax - 3f, sheetRect.width, 3f), _activePageAccentTex);
            }

            GUIStyle? style = isActive ? _pageNumberActiveStyle : _pageNumberStyle;
            if (style != null)
            {
                string numText = isActive ? $"— {oneBasedPageNumber} —" : oneBasedPageNumber.ToString();
                float labelW = 64f;
                float labelX = isLeft ? sheetRect.x + 12f : sheetRect.xMax - labelW - 12f;
                style.alignment = isLeft ? TextAnchor.LowerLeft : TextAnchor.LowerRight;
                GUI.Label(new Rect(labelX, sheetRect.yMax - 22f, labelW, 18f), numText, style);
            }
        }

        private void RenderBottomBar(Rect rect)
        {
            DrawFramedPanel(rect);

            bool compactBar = rect.width < 810f;
            bool ru = _isRussianUi;

            string closeLabel = NotebookLocalization.CloseEscButton(ru);
            float closeW = MeasureButtonWidth(closeLabel, 104f);
            float rightX = rect.xMax - 12f - closeW;
            if (DrawNotebookButton(new Rect(rightX, rect.y + 9f, closeW, 30f), closeLabel, _btnStyle))
            {
                Close();
            }

            if (!_isTornPageMode && _activeNotebook != null)
            {
                bool prevEnabled = GUI.enabled;
                bool spread = IsTwoPageSpreadActive;
                SpreadVisiblePages vis = NotebookSpreadLayout.ResolveVisiblePages(
                    _activeNotebook.PageCount,
                    _activeNotebook.CurrentPageIndex,
                    spread);

                bool canPrev = vis.CanTurnPrevious;
                bool canNext = vis.CanTurnNext(_activeNotebook.PageCount);

                string prevLabel = NotebookLocalization.PrevPageButton(ru);
                string nextLabel = NotebookLocalization.NextPageButton(ru);
                float prevW = MeasureButtonWidth(prevLabel, 72f);
                float nextW = MeasureButtonWidth(nextLabel, 72f);

                float leftX = rect.x + 12f;
                GUI.enabled = prevEnabled && canPrev;
                if (DrawNotebookButton(new Rect(leftX, rect.y + 9f, prevW, 30f), prevLabel, _btnStyle))
                {
                    TurnPage(-1);
                }
                leftX += prevW + 5f;

                GUI.enabled = prevEnabled && canNext;
                if (DrawNotebookButton(new Rect(leftX, rect.y + 9f, nextW, 30f), nextLabel, _btnStyle))
                {
                    TurnPage(1);
                }
                leftX += nextW + 6f;

                // Single-page / Two-page spread view toggle directly under the notebook
                GUI.enabled = prevEnabled;
                Texture2D? viewIcon = compactBar ? null : (spread ? _iconSpreadPagesTex : _iconSinglePageTex);
                string viewLabel = NotebookLocalization.ViewModeButton(spread, ru);
                float viewW = MeasureButtonWidth(viewLabel, compactBar ? 58f : 74f, hasIcon: viewIcon != null);
                if (DrawNotebookButton(new Rect(leftX, rect.y + 9f, viewW, 30f), viewLabel, spread ? _btnActiveStyle : _btnStyle, viewIcon))
                {
                    ToggleTwoPageSpread();
                }
                leftX += viewW + 6f;

                const float searchBtnW = 30f;
                GUI.enabled = prevEnabled && _activeNotebook.HasPages;
                if (DrawIconOnlyButton(
                        new Rect(leftX, rect.y + 9f, searchBtnW, 30f),
                        _iconSearchTex,
                        _isSearchBarOpen ? _btnActiveStyle : _btnStyle))
                {
                    ToggleSearchBarFromButton();
                }
                GUI.enabled = prevEnabled;
                leftX += searchBtnW + 8f;

                bool confirmingTear = Time.realtimeSinceStartup <= _tearConfirmDeadline;
                string tearLabel = NotebookLocalization.TearPageButton(confirmingTear, ru);
                Texture2D? tearIcon = compactBar ? null : _iconTearPageTex;
                float tearW = MeasureButtonWidth(tearLabel, 112f, hasIcon: tearIcon != null);
                rightX -= tearW + 6f;

                GUI.enabled = prevEnabled && _activeNotebook.HasPages;
                if (DrawNotebookButton(
                        new Rect(rightX, rect.y + 9f, tearW, 30f),
                        tearLabel,
                        confirmingTear ? _btnDangerConfirmStyle : _btnDangerStyle,
                        tearIcon))
                {
                    HandleTearPageClicked();
                }

                bool canSew = _activeNotebook.CanAddPaperStack(out int toAdd) && _hasPaperStackInInv && _hasSewingKitInInv;
                Texture2D? sewIcon = compactBar ? null : _iconSewNeedleTex;
                string sewLabel = NotebookLocalization.SewPagesButton(
                    atMax: _activeNotebook.PageCount >= NotebookDocument.MaxPageCount,
                    compact: compactBar,
                    pagesToAdd: toAdd,
                    ru);
                float sewW = MeasureButtonWidth(sewLabel, compactBar ? 74f : 126f, hasIcon: sewIcon != null);
                rightX -= sewW + 6f;

                GUI.enabled = prevEnabled && _activeNotebook.PageCount < NotebookDocument.MaxPageCount;
                if (DrawNotebookButton(new Rect(rightX, rect.y + 9f, sewW, 30f), sewLabel, canSew ? _btnActiveStyle : _btnStyle, sewIcon))
                {
                    HandleAddPaperStackClicked();
                }

                GUI.enabled = prevEnabled;

                float infoW = Mathf.Max(48f, rightX - leftX - 8f);
                RenderBottomPageCounterOrJumpField(new Rect(leftX, rect.y + 12f, infoW, 24f), spread, ru);
            }
            else
            {
                float infoW = Mathf.Max(120f, rightX - (rect.x + 24f));
                GUI.Label(new Rect(rect.x + 16f, rect.y + 12f, infoW, 24f), NotebookLocalization.TornPageFooterHint(ru), _pageInfoStyle);
            }
        }

        private void RenderStatusFooter(Rect rect)
        {
            if (string.IsNullOrEmpty(_statusMessage) || Time.realtimeSinceStartup >= _statusExpireTime)
            {
                return;
            }

            DrawFramedPanel(rect);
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

            DrawFramedPanel(box);

            GUI.Label(new Rect(box.x + 14f, box.y + 10f, box.width - 28f, 24f), title, _progressLabelStyle);

            Rect track = new(box.x + 18f, box.y + 42f, box.width - 36f, 16f);
            GUI.DrawTexture(track, _progressTrackTex);

            Rect fill = new(track.x + 2f, track.y + 2f, Mathf.Max(0f, (track.width - 4f) * Mathf.Clamp01(progress)), track.height - 4f);
            GUI.DrawTexture(fill, _progressFillTex);

            GUI.Label(new Rect(box.x + 14f, box.y + 64f, box.width - 28f, 20f), NotebookLocalization.PressEscToCancel(_isRussianUi), _statusStyle);
        }

        private bool DrawNotebookButton(Rect rect, string label, GUIStyle? style, Texture2D? icon = null)
        {
            if (GUI.enabled && rect.Contains(GetMouseGuiPosition()))
            {
                _hoveringAnyButtonThisFrame = true;
            }

            GUIStyle? effectiveStyle = icon != null ? ResolveIconVariantStyle(style) : style;
            bool clicked = GUI.Button(rect, label, effectiveStyle);

            if (icon != null)
            {
                Rect iconRect = new(
                    Mathf.Round(rect.x + 7f),
                    Mathf.Round(rect.y + (rect.height - 14f) * 0.5f),
                    14f,
                    14f);

                Color prev = GUI.color;
                if (!GUI.enabled)
                {
                    GUI.color = new Color(1f, 1f, 1f, 0.45f);
                }
                GUI.DrawTexture(iconRect, icon);
                GUI.color = prev;
            }

            return clicked;
        }

        private bool DrawIconOnlyButton(Rect rect, Texture2D? icon, GUIStyle? style)
        {
            if (GUI.enabled && rect.Contains(GetMouseGuiPosition()))
            {
                _hoveringAnyButtonThisFrame = true;
            }

            bool clicked = GUI.Button(rect, string.Empty, style);
            if (icon != null)
            {
                Rect iconRect = new(
                    Mathf.Round(rect.x + (rect.width - 14f) * 0.5f),
                    Mathf.Round(rect.y + (rect.height - 14f) * 0.5f),
                    14f,
                    14f);

                Color prev = GUI.color;
                if (!GUI.enabled)
                {
                    GUI.color = new Color(1f, 1f, 1f, 0.45f);
                }
                GUI.DrawTexture(iconRect, icon);
                GUI.color = prev;
            }

            return clicked;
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
            if (DrawNotebookButton(rect, label, active ? _btnActiveStyle : _btnStyle, GetModeMiniIcon(tool)))
            {
                CloseActiveDropdown();
                ResetCanvasDragPartial();
                _activeTool = tool;
                NotebookInventoryBridge.PlayGuiClick();
            }
        }

        private void InvalidateCachedStyles() => _stylesValid = false;

        private void EnsureRenderResources()
        {
            _backdropTex ??= MakeSolidTex(new Color(0.05f, 0.05f, 0.06f, 0.76f));
            EnsureThemeResources();
            _leatherTex ??= MakeSolidTex(new Color(0.27f, 0.15f, 0.08f, 1f));
            _spineTex ??= MakeSolidTex(new Color(0.16f, 0.09f, 0.05f, 1f));
            _centerSeamTex ??= MakeCenterSeamTexture(48, 128);
            _creaseShadowLeftTex ??= MakeHorizontalFadeTexture(32, fadeToRight: true, maxAlpha: 0.25f);
            _creaseShadowRightTex ??= MakeHorizontalFadeTexture(32, fadeToRight: false, maxAlpha: 0.25f);
            _activePageAccentTex ??= MakeSolidTex(new Color(0.62f, 0.39f, 0.18f, 0.65f));
            _emptyCoverInsetTex ??= MakeSolidTex(new Color(0.21f, 0.12f, 0.06f, 0.92f));
            _toolbarBgTex ??= MakeSolidTex(new Color(0.13f, 0.13f, 0.15f, 0.96f));
            _progressTrackTex ??= MakeSolidTex(new Color(0.07f, 0.07f, 0.09f, 1f));
            _progressFillTex ??= MakeSolidTex(new Color(0.84f, 0.74f, 0.46f, 1f));
            _btnNormalTex ??= MakeSolidTex(new Color(0.22f, 0.23f, 0.26f, 1f));
            _btnActiveTex ??= MakeSolidTex(new Color(0.25f, 0.44f, 0.34f, 1f));
            _btnDangerTex ??= MakeSolidTex(new Color(0.50f, 0.17f, 0.17f, 1f));
            _btnDangerConfirmTex ??= MakeSolidTex(new Color(0.72f, 0.19f, 0.19f, 1f));
            _btnInkBlackTex ??= MakeSolidTex(new Color(0.16f, 0.17f, 0.20f, 1f));
            _btnInkBlueTex ??= MakeSolidTex(new Color(0.13f, 0.29f, 0.54f, 1f));
            _btnInkRedTex ??= MakeSolidTex(new Color(0.58f, 0.15f, 0.17f, 1f));
            _btnInkGreenTex ??= MakeSolidTex(new Color(0.14f, 0.39f, 0.23f, 1f));
            _dropdownBorderTex ??= MakeSolidTex(new Color(0.42f, 0.44f, 0.48f, 0.95f));
            _selectionOutlineTex ??= MakeSolidTex(new Color(0.95f, 0.90f, 0.72f, 0.95f));
            _paperTex ??= MakePaperBaseTexture(128, 128);
            _paperRuleTex ??= MakeSolidTex(new Color(0.72f, 0.77f, 0.81f, 0.92f));
            _paperMarginTex ??= MakeSolidTex(new Color(0.82f, 0.55f, 0.53f, 0.94f));
            _caretTex ??= MakeSolidTex(new Color(0.54f, 0.29f, 0.09f, 0.96f));
            _eraserRingTex ??= MakeEraserRingTexture(128);
            _handCursorTex ??= MakeHandCursorTexture();
            EnsureSearchHighlightTextures();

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
            _titleStyle.normal.textColor = new Color(0.93f, 0.94f, 0.95f);

            _pageInfoStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                alignment = TextAnchor.MiddleLeft
            };
            _pageInfoStyle.normal.textColor = new Color(0.84f, 0.84f, 0.86f);

            _pageNumberStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Normal,
                alignment = TextAnchor.LowerLeft
            };
            _pageNumberStyle.normal.textColor = new Color(0.42f, 0.39f, 0.34f, 0.72f);

            _pageNumberActiveStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.LowerLeft
            };
            _pageNumberActiveStyle.normal.textColor = new Color(0.45f, 0.27f, 0.12f, 0.95f);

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

            _ribbonBadgeStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 10,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.UpperCenter,
                wordWrap = false,
                padding = new RectOffset(0, 0, 0, 0)
            };
            _ribbonBadgeStyle.normal.textColor = new Color(0.98f, 0.88f, 0.62f, 0.98f);

            _titleInputTextStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                wordWrap = false,
                clipping = TextClipping.Clip,
                padding = new RectOffset(0, 0, 0, 0)
            };
            _titleInputTextStyle.normal.textColor = new Color(0.96f, 0.95f, 0.90f, 1f);

            _titlePlaceholderStyle = new GUIStyle(_titleInputTextStyle)
            {
                fontStyle = FontStyle.Italic
            };
            _titlePlaceholderStyle.normal.textColor = new Color(0.62f, 0.66f, 0.70f, 0.80f);

            _btnStyle = MakeButtonStyle(_btnNormalTex!, _btnNormalHoverTex, new Color(0.89f, 0.91f, 0.93f));
            _btnActiveStyle = MakeButtonStyle(_btnActiveTex!, _btnActiveHoverTex, Color.white);
            _btnDangerStyle = MakeButtonStyle(_btnDangerTex!, _btnDangerHoverTex, new Color(0.97f, 0.93f, 0.93f));
            _btnDangerConfirmStyle = MakeButtonStyle(_btnDangerConfirmTex!, _btnDangerConfirmHoverTex, Color.white);
            _btnInkBlackStyle = MakeButtonStyle(_btnInkBlackTex!, _btnInkBlackHoverTex, new Color(0.94f, 0.95f, 0.96f));
            _btnInkBlueStyle = MakeButtonStyle(_btnInkBlueTex!, _btnInkBlueHoverTex, Color.white);
            _btnInkRedStyle = MakeButtonStyle(_btnInkRedTex!, _btnInkRedHoverTex, Color.white);
            _btnInkGreenStyle = MakeButtonStyle(_btnInkGreenTex!, _btnInkGreenHoverTex, Color.white);
            RebuildIconButtonStyles();
            _stylesValid = true;
        }

        private static GUIStyle MakeButtonStyle(Texture2D bg, Texture2D? hoverBg, Color textCol)
        {
            Texture2D effectiveHover = hoverBg != null ? hoverBg : bg;
            var st = new GUIStyle(GUI.skin.button)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                border = new RectOffset(4, 4, 4, 4),
                padding = new RectOffset(10, 10, 3, 3)
            };
            st.normal.background = bg;
            st.hover.background = effectiveHover;
            st.active.background = effectiveHover;
            st.normal.textColor = textCol;
            st.hover.textColor = Color.white;
            st.active.textColor = Color.white;
            return st;
        }

        private static Texture2D MakeCenterSeamTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color[w * h];
            float halfW = (w - 1) * 0.5f;

            for (int y = 0; y < h; y++)
            {
                // Subtle stitched-thread notches repeated down the center fold
                bool stitchMark = (y % 16) >= 5 && (y % 16) <= 10;
                for (int x = 0; x < w; x++)
                {
                    float nx = MathF.Abs((x - halfW) / MathF.Max(1f, halfW)); // 0 at center, 1 at paper edges

                    // Concave leather trough: deepest shadow at center, gentle leather shoulder toward page edges
                    float depth = 0.42f + 0.58f * Mathf.Pow(nx, 0.85f);
                    float r = 0.20f * depth;
                    float g = 0.115f * depth;
                    float b = 0.065f * depth;

                    // Crisp dark spine groove along exact center
                    if (nx < 0.09f)
                    {
                        float groove = 0.48f + (nx / 0.09f) * 0.35f;
                        r *= groove;
                        g *= groove;
                        b *= groove;
                        if (stitchMark && nx < 0.045f)
                        {
                            r = 0.46f;
                            g = 0.36f;
                            b = 0.24f;
                        }
                    }
                    else if (nx > 0.88f)
                    {
                        // Paper-edge tuck shadow where pages enter the binding
                        float edgeDarken = 1f - ((nx - 0.88f) / 0.12f) * 0.35f;
                        r *= edgeDarken;
                        g *= edgeDarken;
                        b *= edgeDarken;
                    }

                    pixels[y * w + x] = new Color(Mathf.Clamp01(r), Mathf.Clamp01(g), Mathf.Clamp01(b), 1f);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            return tex;
        }

        private static Texture2D MakeHorizontalFadeTexture(int w, bool fadeToRight, float maxAlpha)
        {
            var tex = new Texture2D(w, 2, TextureFormat.RGBA32, mipChain: false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color[w * 2];
            for (int x = 0; x < w; x++)
            {
                float t = x / (float)(w - 1);
                float strength = fadeToRight ? t : (1f - t);
                float alpha = Mathf.Pow(strength, 2.2f) * maxAlpha;
                Color c = new(0.14f, 0.09f, 0.05f, alpha);
                pixels[x] = c;
                pixels[w + x] = c;
            }

            tex.SetPixels(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            return tex;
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
            DestroyTex(ref _centerSeamTex);
            DestroyTex(ref _creaseShadowLeftTex);
            DestroyTex(ref _creaseShadowRightTex);
            DestroyTex(ref _activePageAccentTex);
            DestroyTex(ref _emptyCoverInsetTex);
            DestroyTex(ref _paperTex);
            DestroyTex(ref _paperRuleTex);
            DestroyTex(ref _paperMarginTex);
            DestroyTex(ref _caretTex);
            DestroyTex(ref _eraserRingTex);
            DestroyTex(ref _toolbarBgTex);
            DestroyTex(ref _progressTrackTex);
            DestroyTex(ref _progressFillTex);
            DestroyTex(ref _btnNormalTex);
            DestroyTex(ref _btnActiveTex);
            DestroyTex(ref _btnDangerTex);
            DestroyTex(ref _btnDangerConfirmTex);
            DestroyTex(ref _btnInkBlackTex);
            DestroyTex(ref _btnInkBlueTex);
            DestroyTex(ref _btnInkRedTex);
            DestroyTex(ref _btnInkGreenTex);
            DestroyTex(ref _dropdownBorderTex);
            DestroyTex(ref _selectionOutlineTex);
            DestroyTex(ref _handCursorTex);
            DisposeSearchHighlightTextures();
            DisposeThemeTextures();
            DisposeCanvasPartial();
            ClearCachedGuiStyles();
            _stylesValid = false;
        }

        private void ClearCachedGuiStyles()
        {
            _titleStyle = null;
            _statusStyle = null;
            _btnStyle = null;
            _btnActiveStyle = null;
            _btnDangerStyle = null;
            _btnDangerConfirmStyle = null;
            _btnInkBlackStyle = null;
            _btnInkBlueStyle = null;
            _btnInkRedStyle = null;
            _btnInkGreenStyle = null;
            _pageInfoStyle = null;
            _pageNumberStyle = null;
            _pageNumberActiveStyle = null;
            _progressLabelStyle = null;
            _ribbonBadgeStyle = null;
            _titleInputTextStyle = null;
            _titlePlaceholderStyle = null;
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
