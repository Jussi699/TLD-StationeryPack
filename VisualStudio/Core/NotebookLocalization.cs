namespace StationeryPack.Core
{
    /// <summary>
    /// Centralized bilingual (Russian / English) UI strings and formatting helpers for the
    /// Notebook and Torn Page overlay, toolbar buttons, and inventory actions.
    /// </summary>
    public static class NotebookLocalization
    {
        public static string HeaderTitle(bool isTornPageMode, bool ru) =>
            isTornPageMode
                ? (ru ? "ВЫРВАННЫЙ ЛИСТ ИЗ БЛОКНОТА" : "TORN NOTEBOOK PAGE")
                : (ru ? "ПОХОДНЫЙ КОЖАНЫЙ БЛОКНОТ" : "SURVIVAL LEATHER NOTEBOOK");

        public static string ModeText(bool ru) => ru ? "Текст" : "Text";

        public static string ModeDraw(bool ru) => ru ? "Рисунок" : "Draw";

        public static string ModeStrike(bool ru) => ru ? "Зачеркнуть" : "Strike";

        public static string ModeErase(bool ru) => ru ? "Ластик" : "Eraser";

        public static string OverflowFullLabel(bool ru) => ru ? "Остальное... ▾" : "More... ▾";

        public static string FriendlyToolLabel(string gearName, bool ru)
        {
            string n = GearNames.Normalize(gearName);
            if (GearNames.EqualsGear(n, GearNames.PenBlue)) return ru ? "Синяя ручка" : "Blue Pen";
            if (GearNames.EqualsGear(n, GearNames.PenRed)) return ru ? "Красная ручка" : "Red Pen";
            if (GearNames.EqualsGear(n, GearNames.PenBlack)) return ru ? "Чёрная ручка" : "Black Pen";
            if (GearNames.EqualsGear(n, GearNames.PenGreen)) return ru ? "Зелёная ручка" : "Green Pen";
            if (GearNames.EqualsGear(n, GearNames.PenMulti)) return ru ? "4-цветная" : "4-Color";
            if (GearNames.EqualsGear(n, GearNames.PencilEraser)) return ru ? "Карандаш+ластик" : "Pencil+Eraser";
            if (GearNames.EqualsGear(n, GearNames.Pencil)) return ru ? "Карандаш" : "Pencil";
            if (GearNames.EqualsGear(n, GearNames.EraserDual)) return ru ? "Ластик" : "Eraser";
            if (GearNames.EqualsGear(n, GearNames.EraserSand)) return ru ? "Песчаный ластик" : "Sand Eraser";
            return n;
        }

        public static string FormatWriterButtonLabel(string gearName, int conditionPercent, bool ru)
        {
            if (GearNames.IsMulticolorPen(gearName))
            {
                return ru ? $"4-цветная ({conditionPercent}%) ▾" : $"4-Color ({conditionPercent}%) ▾";
            }

            return $"{FriendlyToolLabel(gearName, ru)} ({conditionPercent}%)";
        }

        public static string FormatEraserButtonLabel(string gearName, int conditionPercent, bool ru)
        {
            string suffix = GearNames.IsAbrasiveSandEraser(gearName)
                ? (ru ? " [ручка]" : " [ink]")
                : string.Empty;
            return $"{FriendlyToolLabel(gearName, ru)}{suffix} ({conditionPercent}%)";
        }

        public static string FullInkLabel(InkColor col, bool ru) => col switch
        {
            InkColor.Graphite => ru ? "Графит" : "Graphite",
            InkColor.Black => ru ? "Чёрный" : "Black",
            InkColor.Blue => ru ? "Синий" : "Blue",
            InkColor.Red => ru ? "Красный" : "Red",
            InkColor.Green => ru ? "Зелёный" : "Green",
            _ => col.ToString()
        };

        public static string ShortInkLabel(InkColor col, bool ru) => col switch
        {
            InkColor.Graphite => ru ? "Графит" : "Graph.",
            InkColor.Black => ru ? "Чёрн." : "Blk",
            InkColor.Blue => ru ? "Син." : "Blue",
            InkColor.Red => ru ? "Красн." : "Red",
            InkColor.Green => ru ? "Зел." : "Grn",
            _ => col.ToString()
        };

        public static string NoWriterReadOnlyHint(bool ru) =>
            ru
                ? "В инвентаре нет ручки или карандаша (режим чтения)"
                : "No pen or pencil in inventory (read-only mode)";

        public static string SimplifiedEraserHint(bool allowPen, bool ru) =>
            allowPen
                ? (ru
                    ? "Упрощённый режим: ластик стирает карандаш и ручку без предмета (колёсико — размер)"
                    : "Simplified mode: erases pencil & pen without an item (scroll wheel — size)")
                : (ru
                    ? "Упрощённый режим: ластик стирает карандаш без предмета (колёсико — размер)"
                    : "Simplified mode: erases pencil without an item (scroll wheel — size)");

        public static string NoEraserHint(bool ru) =>
            ru
                ? "Нет ластика или карандаша с ластиком в инвентаре"
                : "No eraser or pencil with eraser in inventory";

        public static string CloseEscButton(bool ru) => ru ? "Закрыть [Esc]" : "Close [Esc]";

        public static string PrevPageButton(bool ru) => ru ? "◀ Пред." : "◀ Prev";

        public static string NextPageButton(bool ru) => ru ? "След. ▶" : "Next ▶";

        public static string ViewModeButton(bool isSpread, bool ru) =>
            isSpread
                ? (ru ? "2 стр." : "2 pgs")
                : (ru ? "1 стр." : "1 pg");

        public static string TearPageButton(bool confirming, bool ru) =>
            confirming
                ? (ru ? "Точно вырвать?" : "Confirm tear?")
                : (ru ? "Вырвать лист" : "Tear Page");

        public static string SewPagesButton(bool atMax, bool compact, int pagesToAdd, bool ru)
        {
            if (atMax)
            {
                return ru ? "Макс. 60 стр." : "Max 60 pgs";
            }

            int safeAdd = Math.Max(1, pagesToAdd);
            if (compact)
            {
                return ru ? $"+{safeAdd} стр." : $"+{safeAdd} pgs";
            }

            return ru ? $"+{safeAdd} стр. (Шитьё)" : $"+{safeAdd} pgs (Sew)";
        }

        public static string TornPageFooterHint(bool ru) =>
            ru
                ? "Отдельный лист (можно дописать, выложить или сжечь)"
                : "Loose page (can be edited, placed, or used as tinder)";

        public static string EmptyNotebookCoverMessage(bool ru) =>
            ru
                ? "Все листы вырваны — осталась кожаная обложка.\nПодшей новую стопку бумаги кнопкой снизу!"
                : "All pages torn out — only the leather cover remains.\nSew in a new stack of paper using the button below!";

        public static string TearingPageModalTitle(bool ru) =>
            ru ? "Вырывание страницы..." : "Tearing page...";

        public static string SewingPagesModalTitle(bool ru) =>
            ru ? "Подшивка страниц..." : "Sewing pages...";

        public static string PressEscToCancel(bool ru) =>
            ru ? "Нажми [Esc] для отмены" : "Press [Esc] to cancel";

        public static string SpreadModeStatus(bool isTwoPage, bool ru) =>
            isTwoPage
                ? (ru ? "Режим: 2 страницы (разворот)" : "View: 2-page spread")
                : (ru ? "Режим: 1 страница" : "View: single page");

        public static string SewingCancelledStatus(bool ru) =>
            ru ? "Подшивка страниц отменена." : "Sewing pages cancelled.";

        public static string TearingCancelledStatus(bool ru) =>
            ru ? "Вырывание страницы отменено." : "Tearing page cancelled.";

        public static string ConfirmTearStatus(bool isSpread, int oneBasedPage, bool ru) =>
            isSpread
                ? (ru
                    ? $"Нажми «Точно вырвать?» ещё раз, чтобы вырвать стр. {oneBasedPage}."
                    : $"Click \"Confirm tear?\" again to tear out page {oneBasedPage}.")
                : (ru
                    ? "Нажми «Точно вырвать?» ещё раз для подтверждения."
                    : "Click \"Confirm tear?\" again to confirm.");

        public static string PageCopiedToClipboard(bool ru) =>
            ru ? "Текст страницы скопирован в буфер обмена." : "Page text copied to clipboard.";

        public static string NeedWriterForStrikeThrough(bool ru) =>
            ru
                ? "Нужна ручка или карандаш в инвентаре для зачёркивания."
                : "You need a pen or pencil in your inventory to cross out text.";

        public static string LineAboveFull(bool ru) =>
            ru
                ? "Строка выше заполнена до правого края."
                : "The line above is already full to the right margin.";

        public static string PenInkRequiresSandEraser(bool ru) =>
            ru
                ? "Чернила ручки нельзя стереть обычным ластиком! Используй «Зачеркнуть», песчаный ластик или вырви лист."
                : "Pen ink cannot be erased with a regular eraser! Use Strike, a sand eraser, or tear out the page.";

        public static string NoEraserInInventoryStatus(bool ru) =>
            ru
                ? "В инвентаре нет ластика или карандаша с ластиком."
                : "No eraser or pencil with eraser in inventory.";

        public static string NoEraserShortStatus(bool ru) =>
            ru ? "Нет ластика в инвентаре!" : "No eraser in inventory!";

        public static string EraserWornOutStatus(bool ru) =>
            ru ? "Ластик полностью стёрся!" : "Eraser has completely worn out!";

        public static string BrushThicknessStatus(float thickness, bool ru) =>
            ru ? $"Толщина линии/ластика: {thickness:0.0}" : $"Brush / eraser size: {thickness:0.0}";

        public static string NoWriterShortStatus(bool ru) =>
            ru ? "В инвентаре нет ручки или карандаша." : "No pen or pencil in inventory.";

        public static string NeedWriterToTypeStatus(bool ru) =>
            ru
                ? "Возьми в инвентарь ручку или карандаш, чтобы писать в блокноте."
                : "Carry a pen or pencil in your inventory to write in the notebook.";

        public static string PageBottomReachedStatus(bool isTornPage, bool ru) =>
            isTornPage
                ? (ru ? "Достигнут низ листа." : "Reached the bottom of the sheet.")
                : (ru
                    ? "Достигнут низ страницы — перелистни на следующую."
                    : "Reached the bottom of the page — turn to the next page.");

        public static string LineRightMarginReachedStatus(bool ru) =>
            ru
                ? "Достигнут правый край строки (Enter — новая строка)."
                : "Reached the right margin (press Enter for a new line).";

        public static string MaxPagesReachedStatus(bool ru) =>
            ru ? "В блокноте уже максимум страниц (60)." : "Notebook already has the maximum number of pages (60).";

        public static string InventoryUnavailableStatus(bool ru) =>
            ru ? "Инвентарь недоступен." : "Inventory is unavailable.";

        public static string NeedPaperStackAndSewingKitStatus(bool ru) =>
            ru ? "Нужны Стопка бумаги и Набор для шитья." : "Requires a Stack of Papers and a Sewing Kit.";

        public static string FailedToCheckInventoryStatus(bool ru) =>
            ru ? "Не удалось проверить инвентарь." : "Failed to inspect inventory.";

        public static string FailedToConsumePaperStackStatus(bool ru) =>
            ru ? "Не удалось использовать стопку бумаги." : "Failed to consume paper stack.";

        public static string PageLimit60ReachedStatus(bool ru) =>
            ru ? "Достигнут предел 60 страниц." : "Reached the 60-page limit.";

        public static string PagesSewnSuccessStatus(int addedPages, int totalPages, bool usedScissors, bool ru) =>
            usedScissors
                ? (ru
                    ? $"Подшито +{addedPages} стр. с ножницами (всего {totalPages} / {NotebookDocument.MaxPageCount})."
                    : $"Sewed +{addedPages} pgs using scissors ({totalPages} / {NotebookDocument.MaxPageCount} total).")
                : (ru
                    ? $"Подшито +{addedPages} стр. (всего {totalPages} / {NotebookDocument.MaxPageCount})."
                    : $"Sewed +{addedPages} pgs ({totalPages} / {NotebookDocument.MaxPageCount} total).");

        public static string SewPagesErrorStatus(bool ru) =>
            ru ? "Ошибка при подшивке страниц." : "Failed to sew pages.";

        public static string PlayerUnavailableStatus(bool ru) =>
            ru ? "Игрок недоступен." : "Player is unavailable.";

        public static string FailedToAddTornPageStatus(bool ru) =>
            ru ? "Не удалось добавить вырванный лист в инвентарь." : "Failed to add torn page to inventory.";

        public static string PageTornSuccessStatus(bool ru) =>
            ru ? "Страница вырвана и убрана в инвентарь." : "Page torn out and added to inventory.";

        public static string TearPageErrorStatus(bool ru) =>
            ru ? "Ошибка при вырывании страницы." : "Failed to tear out page.";

        public static string BookmarkPlacedStatus(int oneBasedPage, bool ru) =>
            ru
                ? $"Закладка установлена на стр. {oneBasedPage}."
                : $"Bookmark placed on page {oneBasedPage}.";

        public static string BookmarkRemovedStatus(bool ru) =>
            ru ? "Закладка убрана." : "Bookmark removed.";

        public static string BookmarkJumpedStatus(int oneBasedPage, bool ru) =>
            ru
                ? $"Переход к закладке (стр. {oneBasedPage})."
                : $"Jumped to bookmark (page {oneBasedPage}).";

        public static string BookmarkRibbonHoverHint(int bookmarkedOneBasedPage, bool isOnBookmarkedPage, bool ru)
        {
            if (bookmarkedOneBasedPage <= 0)
            {
                return ru
                    ? "Закладка: ЛКМ / Ctrl+B — заложить текущую страницу"
                    : "Bookmark: LMB / Ctrl+B — bookmark current page";
            }

            if (isOnBookmarkedPage)
            {
                return ru
                    ? $"Закладка на стр. {bookmarkedOneBasedPage} (ЛКМ / ПКМ / Ctrl+B — убрать)"
                    : $"Bookmarked page {bookmarkedOneBasedPage} (LMB / RMB / Ctrl+B — remove)";
            }

            return ru
                ? $"ЛКМ — к закладке (стр. {bookmarkedOneBasedPage})  |  ПКМ / Ctrl+B — переставить сюда"
                : $"LMB — jump to bookmark (pg. {bookmarkedOneBasedPage})  |  RMB / Ctrl+B — move here";
        }

        public static string TitlePlaceholder(bool ru) =>
            ru ? "Название (пусто — сброс)..." : "Title (empty — reset)...";

        public static string TitleSavedStatus(string title, bool ru) =>
            ru
                ? $"Название блокнота: «{title}»."
                : $"Notebook renamed to \"{title}\".";

        public static string TitleResetStatus(bool ru) =>
            ru
                ? "Возвращено стандартное название блокнота."
                : "Restored default notebook title.";

        public static string PageJumpPlaceholder(int pageCount, bool ru)
        {
            int safeMax = Math.Max(1, pageCount);
            return ru ? $"1..{safeMax}" : $"1..{safeMax}";
        }

        public static string PageJumpInvalidRangeStatus(int pageCount, bool ru) =>
            ru
                ? $"Укажи номер страницы от 1 до {Math.Max(1, pageCount)}."
                : $"Enter a page number from 1 to {Math.Max(1, pageCount)}.";

        public static string PageJumpedStatus(int oneBasedPage, bool ru) =>
            ru
                ? $"Переход на стр. {oneBasedPage}."
                : $"Jumped to page {oneBasedPage}.";

        public static string SearchLabel(bool ru) =>
            ru ? "Поиск:" : "Find:";

        public static string SearchPlaceholder(bool ru) =>
            ru ? "Найти текст (Enter — далее)..." : "Find text (Enter — next)...";

        public static string SearchEmptyHint(bool ru) =>
            ru ? "Введи слово или фразу" : "Type a word or phrase";

        public static string SearchMatchCounter(
            int activeOneBased,
            int totalMatches,
            int matchOneBasedPage,
            bool compact,
            bool ru)
        {
            if (totalMatches <= 0)
            {
                return ru ? "Ничего не найдено" : "No matches";
            }

            if (compact)
            {
                return ru
                    ? $"{activeOneBased} / {totalMatches} (с.{matchOneBasedPage})"
                    : $"{activeOneBased} / {totalMatches} (p.{matchOneBasedPage})";
            }

            return ru
                ? $"{activeOneBased} из {totalMatches} (стр. {matchOneBasedPage})"
                : $"{activeOneBased} of {totalMatches} (pg. {matchOneBasedPage})";
        }

        public static string DayStampButtonLabel(int dayNumber, bool ru)
        {
            int safeDay = Math.Max(1, dayNumber);
            return ru ? $"День {safeDay}" : $"Day {safeDay}";
        }

        /// <summary>
        /// Sanitizes a localized scene or region display string returned by the game, filtering out raw
        /// localization keys (<c>GAMEPLAY_*</c>) and internal Unity scene identifiers (<c>LakeRegion</c>, <c>CampOffice</c>).
        /// </summary>
        public static string CleanResolvedLocationName(string? candidate, string? rawSceneOrKey = null)
        {
            if (string.IsNullOrWhiteSpace(candidate))
            {
                return string.Empty;
            }

            var sb = new System.Text.StringBuilder(candidate.Length);
            bool prevSpace = true;
            for (int i = 0; i < candidate.Length; i++)
            {
                char ch = candidate[i];
                if (ch is '\r' or '\n' or '\t' || char.IsWhiteSpace(ch))
                {
                    if (!prevSpace)
                    {
                        sb.Append(' ');
                        prevSpace = true;
                    }
                    continue;
                }

                if (char.IsControl(ch))
                {
                    continue;
                }

                sb.Append(ch);
                prevSpace = false;
            }

            string cleaned = sb.ToString().Trim();
            if (cleaned.Length == 0 ||
                cleaned.StartsWith("GAMEPLAY_", StringComparison.OrdinalIgnoreCase) ||
                cleaned.Contains('_'))
            {
                return string.Empty;
            }

            if (!string.IsNullOrWhiteSpace(rawSceneOrKey) &&
                string.Equals(cleaned, rawSceneOrKey.Trim(), StringComparison.OrdinalIgnoreCase) &&
                LooksLikeInternalSceneIdentifier(cleaned))
            {
                return string.Empty;
            }

            return cleaned;
        }

        /// <summary>
        /// Formats a ready-to-write survival journal entry prefix such as
        /// <c>"День 14 — Загадочное озеро: "</c> or <c>"Day 14 — Mystery Lake: "</c>,
        /// falling back cleanly to <c>"День 14: "</c> / <c>"Day 14: "</c> when location is unknown.
        /// </summary>
        public static string FormatSurvivalEntryStamp(int dayNumber, string? locationName, bool ru)
        {
            int safeDay = Math.Max(1, dayNumber);
            string cleanLoc = CleanResolvedLocationName(locationName);
            if (string.IsNullOrEmpty(cleanLoc))
            {
                return ru ? $"День {safeDay}: " : $"Day {safeDay}: ";
            }

            return ru
                ? $"День {safeDay} — {cleanLoc}: "
                : $"Day {safeDay} — {cleanLoc}: ";
        }

        /// <summary>
        /// Builds ordered survival stamp candidates from most detailed (scene/building) to parent region to
        /// compact day-only stamp so narrow sheets or large font sizes never clip the trailing <c>": "</c>.
        /// </summary>
        public static List<string> BuildSurvivalStampCandidates(
            int dayNumber,
            string? locationName,
            string? fallbackRegionName,
            bool ru)
        {
            var candidates = new List<string>(3);
            string cleanLoc = CleanResolvedLocationName(locationName);
            string cleanRegion = CleanResolvedLocationName(fallbackRegionName);

            if (!string.IsNullOrEmpty(cleanLoc))
            {
                candidates.Add(FormatSurvivalEntryStamp(dayNumber, cleanLoc, ru));
            }

            if (!string.IsNullOrEmpty(cleanRegion) &&
                !string.Equals(cleanRegion, cleanLoc, StringComparison.OrdinalIgnoreCase))
            {
                candidates.Add(FormatSurvivalEntryStamp(dayNumber, cleanRegion, ru));
            }

            candidates.Add(FormatSurvivalEntryStamp(dayNumber, null, ru));
            return candidates;
        }

        private static bool LooksLikeInternalSceneIdentifier(string value)
        {
            if (value.Contains(' '))
            {
                return false;
            }

            if (value.EndsWith("Region", StringComparison.OrdinalIgnoreCase) ||
                value.EndsWith("Zone", StringComparison.OrdinalIgnoreCase) ||
                value.EndsWith("Transition", StringComparison.OrdinalIgnoreCase) ||
                value.EndsWith("Sandbox", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            for (int i = 1; i < value.Length; i++)
            {
                if (char.IsLower(value[i - 1]) && char.IsUpper(value[i]))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
