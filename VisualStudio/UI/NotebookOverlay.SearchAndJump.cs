using StationeryPack.Core;

namespace StationeryPack.UI
{
    public sealed partial class NotebookOverlay
    {
        private bool _isEditingPageJump;
        private string _pageJumpBuffer = string.Empty;
        private Rect _pageJumpBarTotalRect;
        private float _pageJumpCaretOrigin;

        private bool _isSearchBarOpen;
        private bool _isSearchInputFocused;
        private string _searchQueryBuffer = string.Empty;
        private readonly List<NotebookSearchMatch> _searchMatches = new();
        private int _activeSearchMatchIndex = -1;
        private int _searchOriginPageIndex;
        private int _searchOriginCaretIndex;
        private float _searchCaretOrigin;

        private Texture2D? _searchMatchActiveFillTex;
        private Texture2D? _searchMatchActiveBorderTex;
        private Texture2D? _searchMatchPassiveFillTex;

        private void EnsureSearchHighlightTextures()
        {
            _searchMatchActiveFillTex ??= MakeSolidTex(new Color(0.95f, 0.74f, 0.16f, 0.44f));
            _searchMatchActiveBorderTex ??= MakeSolidTex(new Color(0.82f, 0.44f, 0.08f, 0.92f));
            _searchMatchPassiveFillTex ??= MakeSolidTex(new Color(0.95f, 0.84f, 0.28f, 0.24f));
        }

        private void DisposeSearchHighlightTextures()
        {
            DestroyTex(ref _searchMatchActiveFillTex);
            DestroyTex(ref _searchMatchActiveBorderTex);
            DestroyTex(ref _searchMatchPassiveFillTex);
        }

        private void ResetSearchAndJumpStateOnOverlayReset()
        {
            _isEditingPageJump = false;
            _pageJumpBuffer = string.Empty;
            _pageJumpBarTotalRect = Rect.zero;

            _isSearchBarOpen = false;
            _isSearchInputFocused = false;
            _searchQueryBuffer = string.Empty;
            _searchMatches.Clear();
            _activeSearchMatchIndex = -1;
        }

        private void CancelTransientNavigationEditorsOnAction()
        {
            CancelPageJumpEdit(silent: true);
            _isSearchInputFocused = false;
        }

        private void BeginPageJumpEdit(Rect initialBounds = default)
        {
            if (_isTornPageMode || _activeNotebook is not { HasPages: true } || IsActionInProgress)
            {
                return;
            }

            CancelTitleEdit(silent: true);
            _isSearchInputFocused = false;
            CloseActiveDropdown();
            ResetCanvasDragPartial();
            _tearConfirmDeadline = 0f;

            _isEditingPageJump = true;
            _pageJumpBuffer = string.Empty;
            _pageJumpCaretOrigin = Time.realtimeSinceStartup;
            if (initialBounds.width > 0f)
            {
                _pageJumpBarTotalRect = initialBounds;
            }
            NotebookInventoryBridge.PlayGuiClick();
        }

        private void CancelPageJumpEdit(bool silent)
        {
            if (!_isEditingPageJump)
            {
                return;
            }

            _isEditingPageJump = false;
            _pageJumpBuffer = string.Empty;
            _pageJumpBarTotalRect = Rect.zero;
            if (!silent)
            {
                NotebookInventoryBridge.PlayGuiClick();
            }
        }

        private void CommitPageJumpEdit()
        {
            if (!_isEditingPageJump)
            {
                return;
            }

            if (_activeNotebook is not { HasPages: true } || string.IsNullOrWhiteSpace(_pageJumpBuffer))
            {
                CancelPageJumpEdit(silent: false);
                return;
            }

            string raw = _pageJumpBuffer;
            _isEditingPageJump = false;
            _pageJumpBuffer = string.Empty;
            _pageJumpBarTotalRect = Rect.zero;

            if (!NotebookSearchHelper.TryParsePageJumpTarget(raw, _activeNotebook.PageCount, out int targetPageIndex))
            {
                NotebookInventoryBridge.PlayGuiClick();
                ShowStatus(NotebookLocalization.PageJumpInvalidRangeStatus(_activeNotebook.PageCount, _isRussianUi), 2.2f);
                return;
            }

            JumpToNotebookPage(targetPageIndex, targetCaretIndex: null, playSamePageClick: true);
            ShowStatus(NotebookLocalization.PageJumpedStatus(targetPageIndex + 1, _isRussianUi), 2.0f);
        }

        private void HandleOutsidePageJumpClick(Event? ev)
        {
            if (!_isEditingPageJump || ev == null || ev.type != EventType.MouseDown)
            {
                return;
            }

            if (_pageJumpBarTotalRect.width > 0f && !_pageJumpBarTotalRect.Contains(ev.mousePosition))
            {
                CancelPageJumpEdit(silent: false);
                ev.Use();
            }
        }

        private void HandlePageJumpKeyDown(Event ev)
        {
            if (ev.keyCode is KeyCode.Return or KeyCode.KeypadEnter)
            {
                CommitPageJumpEdit();
                ev.Use();
                return;
            }

            bool ctrl = ev.control || ev.command;
            if (ev.keyCode == KeyCode.Backspace)
            {
                if (ctrl)
                {
                    _pageJumpBuffer = string.Empty;
                }
                else if (_pageJumpBuffer.Length > 0)
                {
                    _pageJumpBuffer = _pageJumpBuffer[..^1];
                }
                _pageJumpCaretOrigin = Time.realtimeSinceStartup;
                ev.Use();
                return;
            }

            if (ctrl && ev.keyCode == KeyCode.V)
            {
                string digits = NotebookSearchHelper.ExtractAsciiDigits(
                    GUIUtility.systemCopyBuffer,
                    NotebookSearchHelper.MaxPageJumpDigits);
                if (!string.IsNullOrEmpty(digits))
                {
                    int room = NotebookSearchHelper.MaxPageJumpDigits - _pageJumpBuffer.Length;
                    if (room > 0)
                    {
                        _pageJumpBuffer += digits.Length <= room ? digits : digits[..room];
                        _pageJumpCaretOrigin = Time.realtimeSinceStartup;
                    }
                }
                ev.Use();
                return;
            }

            if (!ctrl && !ev.alt && ev.character is >= '0' and <= '9')
            {
                if (_pageJumpBuffer.Length < NotebookSearchHelper.MaxPageJumpDigits)
                {
                    _pageJumpBuffer += ev.character;
                    _pageJumpCaretOrigin = Time.realtimeSinceStartup;
                }
                ev.Use();
                return;
            }

            ev.Use();
        }

        private void RenderBottomPageCounterOrJumpField(Rect slotRect, bool spread, bool ru)
        {
            if (_activeNotebook == null)
            {
                return;
            }

            if (!_isEditingPageJump)
            {
                string fullPageText = NotebookSpreadLayout.FormatPageCounterText(
                    _activeNotebook.PageCount,
                    _activeNotebook.CurrentPageIndex,
                    spread,
                    _activeNotebook.CalculateWeightKg(),
                    ru,
                    includeWeight: true);

                string pageText = fullPageText;
                float textW = slotRect.width;
                if (_pageInfoStyle != null)
                {
                    _measureGuiContent.text = fullPageText;
                    float fullW = Mathf.Ceil(_pageInfoStyle.CalcSize(_measureGuiContent).x) + 4f;
                    _measureGuiContent.text = string.Empty;

                    if (fullW > slotRect.width)
                    {
                        pageText = NotebookSpreadLayout.FormatPageCounterText(
                            _activeNotebook.PageCount,
                            _activeNotebook.CurrentPageIndex,
                            spread,
                            _activeNotebook.CalculateWeightKg(),
                            ru,
                            includeWeight: false);
                        _measureGuiContent.text = pageText;
                        textW = Mathf.Min(slotRect.width, Mathf.Ceil(_pageInfoStyle.CalcSize(_measureGuiContent).x) + 4f);
                        _measureGuiContent.text = string.Empty;
                    }
                    else
                    {
                        textW = fullW;
                    }
                }

                Rect hitRect = new(slotRect.x, slotRect.y - 2f, Mathf.Max(48f, textW), slotRect.height + 4f);
                bool canJump = GUI.enabled && !IsAnyDropdownOpen && _activeNotebook.HasPages;
                bool hovered = canJump && hitRect.Contains(GetMouseGuiPosition());
                if (hovered)
                {
                    _hoveringAnyButtonThisFrame = true;
                    if (_selectionOutlineTex != null)
                    {
                        GUI.DrawTexture(
                            new Rect(hitRect.x, slotRect.yMax - 2f, Mathf.Max(32f, textW - 4f), 1f),
                            _selectionOutlineTex);
                    }
                }

                GUI.Label(slotRect, pageText, _pageInfoStyle);

                Event? ev = Event.current;
                if (canJump && ev != null && ev.type == EventType.MouseDown && ev.button == 0 &&
                    hitRect.Contains(ev.mousePosition))
                {
                    BeginPageJumpEdit(hitRect);
                    ev.Use();
                }
                return;
            }

            // Inline IL2CPP-safe digits-only page jump field (1..PageCount)
            const float btnW = 26f;
            const float gap = 4f;
            bool showCancelBtn = slotRect.width >= 118f;
            float buttonsTotalW = showCancelBtn ? (btnW * 2f + gap * 2f) : (btnW + gap);
            float boxW = Mathf.Clamp(slotRect.width - buttonsTotalW, 46f, 76f);
            float barY = slotRect.y - 2f;
            const float barH = 28f;

            Rect boxRect = new(slotRect.x, barY, boxW, barH);
            Rect okRect = new(boxRect.xMax + gap, barY, btnW, barH);
            Rect cancelRect = new(okRect.xMax + gap, barY, btnW, barH);
            float totalRight = showCancelBtn ? cancelRect.xMax : okRect.xMax;
            _pageJumpBarTotalRect = new Rect(slotRect.x, barY - 1f, totalRight - slotRect.x, barH + 2f);

            if (_progressTrackTex != null)
            {
                GUI.DrawTexture(boxRect, _progressTrackTex);
            }
            DrawButtonSelectionOutline(boxRect);

            Rect innerRect = new(boxRect.x + 6f, boxRect.y + 2f, boxRect.width - 12f, boxRect.height - 4f);
            float caretLocalX = 0f;
            if (_pageJumpBuffer.Length == 0)
            {
                GUI.Label(
                    innerRect,
                    NotebookLocalization.PageJumpPlaceholder(_activeNotebook.PageCount, ru),
                    _titlePlaceholderStyle);
            }
            else
            {
                GUI.Label(innerRect, _pageJumpBuffer, _titleInputTextStyle);
                caretLocalX = NotebookPageBounds.MeasureLayoutPrefixWidth(_pageJumpBuffer, MeasureTitleInputWidth);
            }

            bool showCaret = ((int)((Time.realtimeSinceStartup - _pageJumpCaretOrigin) * 2f) & 1) == 0;
            if (showCaret && _caretTex != null)
            {
                float caretX = Mathf.Clamp(Mathf.Round(innerRect.x + caretLocalX), innerRect.x, innerRect.xMax - 2f);
                GUI.DrawTexture(new Rect(caretX, boxRect.y + 5f, 2f, 18f), _caretTex);
            }

            if (DrawNotebookButton(okRect, "✓", _btnActiveStyle))
            {
                CommitPageJumpEdit();
            }

            if (showCancelBtn && DrawNotebookButton(cancelRect, "✕", _btnStyle))
            {
                CancelPageJumpEdit(silent: false);
            }
        }

        private void ToggleSearchBarFromButton()
        {
            if (_isSearchBarOpen)
            {
                CloseSearchBar(silent: false);
            }
            else
            {
                OpenOrFocusSearchBar();
            }
        }

        private void OpenOrFocusSearchBar()
        {
            if (_isTornPageMode || _activeNotebook is not { HasPages: true } || IsActionInProgress)
            {
                return;
            }

            CancelTitleEdit(silent: true);
            CancelPageJumpEdit(silent: true);
            CloseActiveDropdown();
            ResetCanvasDragPartial();
            _tearConfirmDeadline = 0f;

            bool wasOpen = _isSearchBarOpen;
            _isSearchBarOpen = true;
            _isSearchInputFocused = true;
            _searchCaretOrigin = Time.realtimeSinceStartup;
            _searchOriginPageIndex = _activeNotebook.CurrentPageIndex;
            _searchOriginCaretIndex = _textCursor.CaretIndex;

            if (!wasOpen && !string.IsNullOrWhiteSpace(_searchQueryBuffer))
            {
                NotebookSearchHelper.FindMatches(_activeNotebook, _searchQueryBuffer, _searchMatches);
                _activeSearchMatchIndex = NotebookSearchHelper.FindNearestMatchIndex(
                    _searchMatches,
                    _searchOriginPageIndex,
                    _searchOriginCaretIndex);
            }

            NotebookInventoryBridge.PlayGuiClick();
        }

        private void CloseSearchBar(bool silent)
        {
            if (!_isSearchBarOpen)
            {
                return;
            }

            _isSearchBarOpen = false;
            _isSearchInputFocused = false;
            _searchMatches.Clear();
            _activeSearchMatchIndex = -1;
            if (!silent)
            {
                NotebookInventoryBridge.PlayGuiClick();
            }
        }

        private void HandleOutsideSearchFocusClick(Event? ev, Rect searchBarRect)
        {
            if (!_isSearchBarOpen || !_isSearchInputFocused || ev == null || ev.type != EventType.MouseDown)
            {
                return;
            }

            if (searchBarRect.width > 0f && !searchBarRect.Contains(ev.mousePosition))
            {
                // Unfocus search input without consuming the click so paper/toolbar clicks work on the first click
                _isSearchInputFocused = false;
            }
        }

        private void HandleSearchKeyDown(Event ev)
        {
            bool ctrl = ev.control || ev.command;

            if (ev.keyCode is KeyCode.Return or KeyCode.KeypadEnter)
            {
                StepSearchMatch(ev.shift ? -1 : 1);
                ev.Use();
                return;
            }

            if (ev.keyCode == KeyCode.UpArrow)
            {
                StepSearchMatch(-1);
                ev.Use();
                return;
            }

            if (ev.keyCode == KeyCode.DownArrow)
            {
                StepSearchMatch(1);
                ev.Use();
                return;
            }

            if (ev.keyCode == KeyCode.Backspace)
            {
                if (ctrl)
                {
                    if (_searchQueryBuffer.Length > 0)
                    {
                        _searchQueryBuffer = string.Empty;
                        OnSearchQueryEdited();
                    }
                }
                else if (_searchQueryBuffer.Length > 0)
                {
                    _searchQueryBuffer = _searchQueryBuffer[..^1];
                    OnSearchQueryEdited();
                }
                _searchCaretOrigin = Time.realtimeSinceStartup;
                ev.Use();
                return;
            }

            if (ctrl && ev.keyCode == KeyCode.V)
            {
                string pasted = NotebookSearchHelper.SanitizeSearchInput(GUIUtility.systemCopyBuffer);
                if (!string.IsNullOrEmpty(pasted) && _searchQueryBuffer.Length < NotebookSearchHelper.MaxSearchQueryLength)
                {
                    int room = NotebookSearchHelper.MaxSearchQueryLength - _searchQueryBuffer.Length;
                    _searchQueryBuffer += pasted.Length <= room ? pasted : pasted[..room];
                    _searchCaretOrigin = Time.realtimeSinceStartup;
                    OnSearchQueryEdited();
                }
                ev.Use();
                return;
            }

            if (!ctrl && !ev.alt && ev.character != '\0' && !char.IsControl(ev.character) &&
                ev.character is not '\r' and not '\n' and not '\t')
            {
                if (_searchQueryBuffer.Length < NotebookSearchHelper.MaxSearchQueryLength)
                {
                    _searchQueryBuffer += ev.character;
                    _searchCaretOrigin = Time.realtimeSinceStartup;
                    OnSearchQueryEdited();
                }
                ev.Use();
                return;
            }

            ev.Use();
        }

        private void OnSearchQueryEdited()
        {
            if (_activeNotebook == null)
            {
                _searchMatches.Clear();
                _activeSearchMatchIndex = -1;
                return;
            }

            NotebookSearchHelper.FindMatches(_activeNotebook, _searchQueryBuffer, _searchMatches);
            if (_searchMatches.Count == 0)
            {
                _activeSearchMatchIndex = -1;
                return;
            }

            _activeSearchMatchIndex = NotebookSearchHelper.FindNearestMatchIndex(
                _searchMatches,
                _searchOriginPageIndex,
                _searchOriginCaretIndex);
            NavigateToActiveSearchMatch(playSamePageClick: false);
        }

        private void StepSearchMatch(int direction)
        {
            if (!_isSearchBarOpen || _activeNotebook == null)
            {
                return;
            }

            if (_searchMatches.Count == 0 && !string.IsNullOrWhiteSpace(_searchQueryBuffer))
            {
                NotebookSearchHelper.FindMatches(_activeNotebook, _searchQueryBuffer, _searchMatches);
            }

            if (_searchMatches.Count == 0)
            {
                NotebookInventoryBridge.PlayGuiClick();
                return;
            }

            _activeSearchMatchIndex = NotebookSearchHelper.StepMatchIndex(
                _searchMatches.Count,
                _activeSearchMatchIndex,
                direction);
            NavigateToActiveSearchMatch(playSamePageClick: true);
        }

        private void NavigateToActiveSearchMatch(bool playSamePageClick)
        {
            if (_activeNotebook == null ||
                _activeSearchMatchIndex < 0 ||
                _activeSearchMatchIndex >= _searchMatches.Count)
            {
                return;
            }

            NotebookSearchMatch match = _searchMatches[_activeSearchMatchIndex];
            JumpToNotebookPage(
                match.PageIndex,
                targetCaretIndex: match.CaretIndex + match.Length,
                playSamePageClick: playSamePageClick);
        }

        private void RefreshSearchMatchesAfterDocumentEdit()
        {
            if (!_isSearchBarOpen || _activeNotebook == null)
            {
                return;
            }

            NotebookSearchHelper.FindMatches(_activeNotebook, _searchQueryBuffer, _searchMatches);
            if (_searchMatches.Count == 0)
            {
                _activeSearchMatchIndex = -1;
                return;
            }

            _activeSearchMatchIndex = NotebookSearchHelper.FindBestMatchAfterEdit(
                _searchMatches,
                _activeNotebook.CurrentPageIndex,
                Math.Max(0, _textCursor.CaretIndex - Math.Max(1, _searchQueryBuffer.Length)));
        }

        private void JumpToNotebookPage(int targetPageIndex, int? targetCaretIndex, bool playSamePageClick)
        {
            if (_isTornPageMode ||
                _activeNotebook is not { HasPages: true } ||
                targetPageIndex < 0 ||
                targetPageIndex >= _activeNotebook.PageCount)
            {
                return;
            }

            CloseActiveDropdown();
            TrimUncommittedClickPaddingPartial();
            ResetCanvasDragPartial();
            _tearConfirmDeadline = 0f;

            bool wasAlreadyVisibleInSpread = false;
            if (IsTwoPageSpreadActive)
            {
                SpreadVisiblePages visBefore = NotebookSpreadLayout.ResolveVisiblePages(
                    _activeNotebook.PageCount,
                    _activeNotebook.CurrentPageIndex,
                    isTwoPageSpread: true);
                wasAlreadyVisibleInSpread = targetPageIndex == visBefore.LeftPageIndex ||
                                            targetPageIndex == visBefore.RightPageIndex;
            }

            if (_activeNotebook.CurrentPageIndex != targetPageIndex && _activeNotebook.GoToPage(targetPageIndex))
            {
                MarkActiveContentDirty(refreshSearchMatches: false);
                if (wasAlreadyVisibleInSpread)
                {
                    OnSpreadFocusChangedPartial();
                    if (playSamePageClick)
                    {
                        NotebookInventoryBridge.PlayGuiClick();
                    }
                }
                else
                {
                    OnPageChangedPartial();
                    NotebookInventoryBridge.PlayPaperTurnSound();
                }
            }
            else if (playSamePageClick)
            {
                NotebookInventoryBridge.PlayGuiClick();
            }

            NotebookPageContent? destPage = ActivePage;
            if (targetCaretIndex.HasValue && destPage != null)
            {
                _textCursor.ResetLineWidthAnchor();
                _textCursor.SetCaretIndex(destPage, targetCaretIndex.Value, NotebookDocument.MaxPageCount);
                ResetCaretBlinkVisible();
                _markupDirty = true;
            }
        }

        private void RenderSearchBar(Rect barRect, bool ru)
        {
            if (!_isSearchBarOpen || _isTornPageMode || _activeNotebook == null || barRect.width <= 0f)
            {
                return;
            }

            DrawFramedPanel(barRect);
            bool compact = barRect.width < 760f;
            float rowY = barRect.y + 4f;
            const float rowH = 26f;

            // Right-hand close button [✕]
            const float closeBtnW = 28f;
            Rect closeRect = new(barRect.xMax - 12f - closeBtnW, rowY, closeBtnW, rowH);
            if (DrawNotebookButton(closeRect, "✕", _btnStyle))
            {
                CloseSearchBar(silent: false);
                return;
            }

            float leftX = barRect.x + 12f;
            if (_iconSearchTex != null)
            {
                GUI.DrawTexture(new Rect(leftX, Mathf.Round(barRect.y + (barRect.height - 14f) * 0.5f), 14f, 14f), _iconSearchTex);
                leftX += 18f;
            }

            if (!compact)
            {
                string findLbl = NotebookLocalization.SearchLabel(ru);
                float lblW = 52f;
                if (_pageInfoStyle != null)
                {
                    _measureGuiContent.text = findLbl;
                    lblW = Mathf.Ceil(_pageInfoStyle.CalcSize(_measureGuiContent).x) + 6f;
                    _measureGuiContent.text = string.Empty;
                }
                GUI.Label(new Rect(leftX, rowY + 1f, lblW, rowH - 2f), findLbl, _pageInfoStyle);
                leftX += lblW + 4f;
            }

            const float navBtnW = 30f;
            const float gap = 5f;
            float maxInputW = compact ? 210f : 290f;
            float reservedRightW = navBtnW * 2f + gap * 3f + (compact ? 118f : 176f);
            float inputW = Mathf.Clamp(closeRect.x - leftX - reservedRightW, 130f, maxInputW);
            Rect inputBoxRect = new(leftX, rowY, inputW, rowH);

            if (GUI.enabled && inputBoxRect.Contains(GetMouseGuiPosition()))
            {
                _hoveringAnyButtonThisFrame = true;
            }

            if (_progressTrackTex != null)
            {
                GUI.DrawTexture(inputBoxRect, _progressTrackTex);
            }

            if (_isSearchInputFocused)
            {
                DrawButtonSelectionOutline(inputBoxRect);
            }
            else if (_dropdownBorderTex != null)
            {
                GUI.DrawTexture(new Rect(inputBoxRect.x, inputBoxRect.yMax - 1f, inputBoxRect.width, 1f), _dropdownBorderTex);
            }

            Event? ev = Event.current;
            if (GUI.enabled && ev != null && ev.type == EventType.MouseDown && ev.button == 0 &&
                inputBoxRect.Contains(ev.mousePosition))
            {
                CancelTitleEdit(silent: true);
                CancelPageJumpEdit(silent: true);
                _isSearchInputFocused = true;
                _searchCaretOrigin = Time.realtimeSinceStartup;
                ev.Use();
            }

            Rect innerTextRect = new(inputBoxRect.x + 8f, inputBoxRect.y + 1f, inputBoxRect.width - 16f, inputBoxRect.height - 2f);
            float caretLocalX = 0f;
            if (_searchQueryBuffer.Length == 0)
            {
                GUI.Label(innerTextRect, NotebookLocalization.SearchPlaceholder(ru), _titlePlaceholderStyle);
            }
            else
            {
                string visibleQuery = NotebookPageBounds.SliceVisibleInputTail(
                    _searchQueryBuffer,
                    Mathf.Max(16f, innerTextRect.width - 3f),
                    MeasureTitleInputWidth,
                    out caretLocalX);
                GUI.Label(innerTextRect, visibleQuery, _titleInputTextStyle);
            }

            if (_isSearchInputFocused && _caretTex != null)
            {
                bool showCaret = ((int)((Time.realtimeSinceStartup - _searchCaretOrigin) * 2f) & 1) == 0;
                if (showCaret)
                {
                    float caretX = Mathf.Clamp(
                        Mathf.Round(innerTextRect.x + caretLocalX),
                        innerTextRect.x,
                        innerTextRect.xMax - 2f);
                    GUI.DrawTexture(new Rect(caretX, inputBoxRect.y + 5f, 2f, 16f), _caretTex);
                }
            }

            float navX = inputBoxRect.xMax + gap;
            bool prevEnabled = GUI.enabled;
            bool hasMatches = _searchMatches.Count > 0;
            GUI.enabled = prevEnabled && hasMatches;

            if (DrawNotebookButton(new Rect(navX, rowY, navBtnW, rowH), "◀", _btnStyle))
            {
                StepSearchMatch(-1);
            }
            navX += navBtnW + 4f;

            if (DrawNotebookButton(new Rect(navX, rowY, navBtnW, rowH), "▶", _btnStyle))
            {
                StepSearchMatch(1);
            }
            navX += navBtnW + 10f;
            GUI.enabled = prevEnabled;

            float counterW = Mathf.Max(60f, closeRect.x - navX - 6f);
            Rect counterRect = new(navX, rowY + 1f, counterW, rowH - 2f);

            if (string.IsNullOrWhiteSpace(_searchQueryBuffer))
            {
                GUI.Label(counterRect, NotebookLocalization.SearchEmptyHint(ru), _pageInfoStyle);
            }
            else if (!hasMatches)
            {
                GUI.Label(
                    counterRect,
                    NotebookLocalization.SearchMatchCounter(0, 0, 0, compact, ru),
                    _statusStyle);
            }
            else
            {
                int safeIdx = Math.Clamp(_activeSearchMatchIndex, 0, _searchMatches.Count - 1);
                NotebookSearchMatch activeMatch = _searchMatches[safeIdx];
                string matchInfo = NotebookLocalization.SearchMatchCounter(
                    safeIdx + 1,
                    _searchMatches.Count,
                    activeMatch.PageIndex + 1,
                    compact,
                    ru);
                GUI.Label(counterRect, matchInfo, _pageInfoStyle);
            }
        }

        private void RenderPageSearchHighlights(
            NotebookPageContent page,
            int pageIndex,
            Rect textRect,
            in RuledPaperLayout paperLayout)
        {
            if (!_isSearchBarOpen || _isTornPageMode || _searchMatches.Count == 0)
            {
                return;
            }

            EnsureSearchHighlightTextures();
            if (_searchMatchActiveFillTex == null || _searchMatchPassiveFillTex == null)
            {
                return;
            }

            float hlHeight = Mathf.Max(14f, Mathf.Round(_cachedSingleLineHeight * 0.96f));
            float yOffsetInLine = Mathf.Max(0f, (_cachedSingleLineHeight - hlHeight) * 0.45f);

            for (int i = 0; i < _searchMatches.Count; i++)
            {
                NotebookSearchMatch m = _searchMatches[i];
                if (m.PageIndex < pageIndex)
                {
                    continue;
                }
                if (m.PageIndex > pageIndex)
                {
                    break;
                }

                if (m.LineIndex < 0 || m.LineIndex >= paperLayout.VisibleLineCount)
                {
                    continue;
                }

                (float startLocalX, float startLocalY) = NotebookPageBounds.ResolveCaretLocalPosition(
                    page,
                    m.CaretIndex,
                    paperLayout,
                    MeasurePlainLineWidth);
                (float endLocalX, _) = NotebookPageBounds.ResolveCaretLocalPosition(
                    page,
                    m.CaretIndex + m.Length,
                    paperLayout,
                    MeasurePlainLineWidth);

                float x0 = Mathf.Clamp(Mathf.Round(textRect.x + startLocalX - 1f), textRect.x, textRect.xMax - 4f);
                float x1 = Mathf.Clamp(Mathf.Round(textRect.x + MathF.Max(startLocalX + 4f, endLocalX) + 1f), x0 + 4f, textRect.xMax);
                float y0 = Mathf.Round(textRect.y + startLocalY + yOffsetInLine);
                Rect hlRect = new(x0, y0, x1 - x0, hlHeight);

                bool isActiveMatch = i == _activeSearchMatchIndex;
                GUI.DrawTexture(hlRect, isActiveMatch ? _searchMatchActiveFillTex : _searchMatchPassiveFillTex);
                if (isActiveMatch && _searchMatchActiveBorderTex != null)
                {
                    GUI.DrawTexture(new Rect(hlRect.x, hlRect.yMax - 2f, hlRect.width, 2f), _searchMatchActiveBorderTex);
                }
            }
        }
    }
}
