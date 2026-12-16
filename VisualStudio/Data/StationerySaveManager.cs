using System.Text.Json;
using StationeryPack.Core;

namespace StationeryPack.Data
{
    /// <summary>
    /// High-performance per-save-slot storage manager under <c>Mods/StationeryPack_Data/&lt;SaveSlot&gt;/</c>.
    /// Keeps an O(1) metadata index in memory for dynamic item weights while lazy-loading individual
    /// notebooks and torn pages on demand and writing via atomic <c>.tmp</c> file swaps.
    /// </summary>
    public sealed class StationerySaveManager
    {
        public const string RootDataFolderName = "StationeryPack_Data";
        private const string FallbackSlotName = "unsaved_session";

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = false
        };

        private readonly string _baseDirectory;
        private readonly Dictionary<int, NotebookIndexEntry> _notebooksByInstance = new();
        private readonly Dictionary<int, TornPageIndexEntry> _tornPagesByInstance = new();
        private readonly Dictionary<string, NotebookDocument> _loadedNotebooks = new(StringComparer.Ordinal);
        private readonly Dictionary<string, NotebookPageContent> _loadedTornPages = new(StringComparer.Ordinal);
        private readonly HashSet<string> _dirtyNotebookIds = new(StringComparer.Ordinal);
        private readonly HashSet<string> _dirtyTornPageIds = new(StringComparer.Ordinal);
        private readonly HashSet<string> _pendingDeletedPageIds = new(StringComparer.Ordinal);
        private readonly HashSet<string> _spawnedScenes = new(StringComparer.OrdinalIgnoreCase);

        private string _activeSlot = FallbackSlotName;
        private bool _indexDirty;

        public StationerySaveManager(string? customBaseDirectory = null)
        {
            if (!string.IsNullOrWhiteSpace(customBaseDirectory))
            {
                _baseDirectory = customBaseDirectory;
            }
            else
            {
                string modDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? ".";
                _baseDirectory = Path.Combine(modDir, RootDataFolderName);
            }

            Directory.CreateDirectory(_baseDirectory);
        }

        public string BaseDirectory => _baseDirectory;

        public string ActiveSlot => _activeSlot;

        /// <summary>
        /// Switches to the specified save slot, clearing uncommitted session state from any prior slot
        /// and loading the lightweight <c>index.json</c> for O(1) inventory queries.
        /// </summary>
        public void SwitchSaveSlot(string? saveSlotName)
        {
            string normalized = SanitizeSlotName(saveSlotName);
            if (string.Equals(_activeSlot, normalized, StringComparison.Ordinal) &&
                (_notebooksByInstance.Count > 0 || _tornPagesByInstance.Count > 0 || File.Exists(GetIndexFilePath(normalized))))
            {
                return;
            }

            _activeSlot = normalized;
            ReloadActiveSlotFromDisk();
        }

        /// <summary>
        /// Ensures an active save slot is bound right before saving: if the player created notes during
        /// an unsaved new-game session before TLD assigned or flushed the slot name, re-homes the dirty
        /// state to <paramref name="saveSlotName"/> without discarding in-memory edits.
        /// </summary>
        public void EnsureActiveSlotForSave(string? saveSlotName)
        {
            string normalized = SanitizeSlotName(saveSlotName);
            if (string.Equals(normalized, FallbackSlotName, StringComparison.Ordinal) ||
                string.Equals(_activeSlot, normalized, StringComparison.Ordinal))
            {
                return;
            }

            if (string.Equals(_activeSlot, FallbackSlotName, StringComparison.Ordinal) &&
                (_notebooksByInstance.Count > 0 || _tornPagesByInstance.Count > 0 || _spawnedScenes.Count > 0))
            {
                _activeSlot = normalized;
                _indexDirty = true;
                return;
            }

            SwitchSaveSlot(normalized);
        }

        /// <summary>
        /// Discards uncommitted in-memory edits (e.g. when player dies or reloads a save without saving)
        /// and reloads <c>index.json</c> from disk.
        /// </summary>
        public void ReloadActiveSlotFromDisk()
        {
            ClearInMemoryState();

            string indexPath = GetIndexFilePath(_activeSlot);
            if (!File.Exists(indexPath))
            {
                return;
            }

            try
            {
                string json = File.ReadAllText(indexPath);
                SlotIndexSaveData? index = JsonSerializer.Deserialize<SlotIndexSaveData>(json, JsonOptions);
                if (index == null)
                {
                    return;
                }

                foreach (NotebookIndexEntry nb in index.Notebooks)
                {
                    if (nb.InstanceId != 0 && !string.IsNullOrWhiteSpace(nb.DocumentId))
                    {
                        _notebooksByInstance[nb.InstanceId] = nb;
                    }
                }

                foreach (TornPageIndexEntry tp in index.TornPages)
                {
                    if (tp.InstanceId != 0 && !string.IsNullOrWhiteSpace(tp.PageId))
                    {
                        _tornPagesByInstance[tp.InstanceId] = tp;
                    }
                }

                foreach (string scene in index.SpawnedTabletopScenes)
                {
                    if (!string.IsNullOrWhiteSpace(scene))
                    {
                        _spawnedScenes.Add(scene);
                    }
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"[{BuildInfo.Name}] Failed to read index for slot '{_activeSlot}': {ex.Message}");
            }
        }

        /// <summary>
        /// Fast O(1) page-count lookup used by dynamic weight and inventory description patches without disk I/O.
        /// </summary>
        public int GetNotebookPageCountFast(int gearInstanceId)
        {
            if (gearInstanceId != 0 && _notebooksByInstance.TryGetValue(gearInstanceId, out NotebookIndexEntry? meta))
            {
                return Math.Clamp(meta.PageCount, 0, NotebookDocument.MaxPageCount);
            }

            return NotebookDocument.InitialPageCount;
        }

        public float GetNotebookWeightKgFast(
            int gearInstanceId,
            float singleLeatherWeightKg = NotebookDocument.DefaultDriedLeatherWeightKg,
            float paperStackWeightKg = NotebookDocument.DefaultPaperStackWeightKg)
        {
            int pages = GetNotebookPageCountFast(gearInstanceId);
            return NotebookDocument.ComputeWeightKg(pages, singleLeatherWeightKg, paperStackWeightKg);
        }

        public string GetItemPreviewFast(int gearInstanceId, bool isNotebook)
        {
            if (gearInstanceId == 0)
            {
                return string.Empty;
            }

            if (isNotebook && _notebooksByInstance.TryGetValue(gearInstanceId, out NotebookIndexEntry? nb))
            {
                return nb.Preview;
            }

            if (!isNotebook && _tornPagesByInstance.TryGetValue(gearInstanceId, out TornPageIndexEntry? tp))
            {
                return tp.Preview;
            }

            return string.Empty;
        }

        /// <summary>
        /// Lazily loads (or initializes on first open) the <see cref="NotebookDocument"/> bound to a <c>GearItem</c> instance ID.
        /// </summary>
        public NotebookDocument GetOrCreateNotebook(int gearInstanceId)
        {
            if (_notebooksByInstance.TryGetValue(gearInstanceId, out NotebookIndexEntry? meta))
            {
                if (_loadedNotebooks.TryGetValue(meta.DocumentId, out NotebookDocument? cached))
                {
                    return cached;
                }

                string nbPath = GetNotebookFilePath(_activeSlot, meta.DocumentId);
                if (File.Exists(nbPath))
                {
                    try
                    {
                        string json = File.ReadAllText(nbPath);
                        NotebookSaveDto? dto = JsonSerializer.Deserialize<NotebookSaveDto>(json, JsonOptions);
                        if (dto != null)
                        {
                            NotebookDocument loaded = StationeryDtoMapper.FromDto(dto);
                            _loadedNotebooks[loaded.DocumentId] = loaded;
                            SyncNotebookIndexMeta(gearInstanceId, loaded);
                            return loaded;
                        }
                    }
                    catch (Exception ex)
                    {
                        MelonLogger.Error($"[{BuildInfo.Name}] Failed to load notebook '{meta.DocumentId}': {ex.Message}");
                    }
                }
            }

            var created = NotebookDocument.CreateNew();
            _loadedNotebooks[created.DocumentId] = created;
            if (gearInstanceId != 0)
            {
                SyncNotebookIndexMeta(gearInstanceId, created);
                _dirtyNotebookIds.Add(created.DocumentId);
                _indexDirty = true;
            }
            return created;
        }

        /// <summary>
        /// Marks a notebook as modified and updates its O(1) in-memory weight/page-count index immediately.
        /// </summary>
        public void MarkNotebookDirty(int gearInstanceId, NotebookDocument document)
        {
            _loadedNotebooks[document.DocumentId] = document;
            _dirtyNotebookIds.Add(document.DocumentId);
            if (gearInstanceId != 0)
            {
                SyncNotebookIndexMeta(gearInstanceId, document);
                _indexDirty = true;
            }
        }

        /// <summary>
        /// Registers a newly torn-out page against the spawned <c>GEAR_TornPage</c> instance ID.
        /// </summary>
        public void BindTornPageInstance(int tornGearInstanceId, NotebookPageContent pageContent)
        {
            if (string.IsNullOrWhiteSpace(pageContent.PageId))
            {
                pageContent.PageId = Guid.NewGuid().ToString("N");
            }

            _loadedTornPages[pageContent.PageId] = pageContent;
            _dirtyTornPageIds.Add(pageContent.PageId);
            _pendingDeletedPageIds.Remove(pageContent.PageId);

            if (tornGearInstanceId != 0)
            {
                _tornPagesByInstance[tornGearInstanceId] = new TornPageIndexEntry
                {
                    InstanceId = tornGearInstanceId,
                    PageId = pageContent.PageId,
                    Preview = ExtractPagePreview(pageContent)
                };
                _indexDirty = true;
            }
        }

        /// <summary>
        /// Lazily loads (or creates blank) <see cref="NotebookPageContent"/> for a <c>GEAR_TornPage</c> instance.
        /// </summary>
        public NotebookPageContent GetOrCreateTornPage(int tornGearInstanceId)
        {
            if (_tornPagesByInstance.TryGetValue(tornGearInstanceId, out TornPageIndexEntry? meta))
            {
                if (_loadedTornPages.TryGetValue(meta.PageId, out NotebookPageContent? cached))
                {
                    return cached;
                }

                string pagePath = GetTornPageFilePath(_activeSlot, meta.PageId);
                if (File.Exists(pagePath))
                {
                    try
                    {
                        string json = File.ReadAllText(pagePath);
                        PageSaveDto? dto = JsonSerializer.Deserialize<PageSaveDto>(json, JsonOptions);
                        if (dto != null)
                        {
                            NotebookPageContent loaded = StationeryDtoMapper.FromPageDto(dto);
                            _loadedTornPages[loaded.PageId] = loaded;
                            return loaded;
                        }
                    }
                    catch (Exception ex)
                    {
                        MelonLogger.Error($"[{BuildInfo.Name}] Failed to load torn page '{meta.PageId}': {ex.Message}");
                    }
                }
            }

            var blank = new NotebookPageContent();
            BindTornPageInstance(tornGearInstanceId, blank);
            return blank;
        }

        public void MarkTornPageDirty(int tornGearInstanceId, NotebookPageContent pageContent)
        {
            _loadedTornPages[pageContent.PageId] = pageContent;
            _dirtyTornPageIds.Add(pageContent.PageId);
            if (tornGearInstanceId != 0)
            {
                _tornPagesByInstance[tornGearInstanceId] = new TornPageIndexEntry
                {
                    InstanceId = tornGearInstanceId,
                    PageId = pageContent.PageId,
                    Preview = ExtractPagePreview(pageContent)
                };
                _indexDirty = true;
            }
        }

        /// <summary>
        /// Marks a torn page as burned/destroyed in memory; actual disk file removal is deferred until
        /// <see cref="CommitActiveSlot"/> so reloading an earlier save preserves consistency.
        /// </summary>
        public void MarkTornPageDestroyed(int tornGearInstanceId)
        {
            if (!_tornPagesByInstance.Remove(tornGearInstanceId, out TornPageIndexEntry? removed))
            {
                return;
            }

            _loadedTornPages.Remove(removed.PageId);
            _dirtyTornPageIds.Remove(removed.PageId);
            _pendingDeletedPageIds.Add(removed.PageId);
            _indexDirty = true;
        }

        public bool TryMarkSceneTabletopSpawned(string sceneName)
        {
            if (string.IsNullOrWhiteSpace(sceneName) || !_spawnedScenes.Add(sceneName.Trim()))
            {
                return false;
            }

            _indexDirty = true;
            return true;
        }

        /// <summary>
        /// Flushes dirty documents/pages to disk atomically (safe to call when closing the notebook UI);
        /// pass <paramref name="purgeDestroyedFiles"/> = <c>true</c> only during actual TLD game-save commits.
        /// </summary>
        public void FlushDirtyToDisk(bool purgeDestroyedFiles = false)
        {
            if (!_indexDirty && _dirtyNotebookIds.Count == 0 && _dirtyTornPageIds.Count == 0 &&
                (!purgeDestroyedFiles || _pendingDeletedPageIds.Count == 0))
            {
                return;
            }

            try
            {
                string slotDir = GetSlotDirectory(_activeSlot);
                string nbDir = Path.Combine(slotDir, "notebooks");
                string pgDir = Path.Combine(slotDir, "pages");
                Directory.CreateDirectory(nbDir);
                Directory.CreateDirectory(pgDir);

                foreach (string docId in _dirtyNotebookIds)
                {
                    if (_loadedNotebooks.TryGetValue(docId, out NotebookDocument? doc))
                    {
                        string json = JsonSerializer.Serialize(StationeryDtoMapper.ToDto(doc), JsonOptions);
                        WriteTextAtomically(GetNotebookFilePath(_activeSlot, docId), json);
                    }
                }
                _dirtyNotebookIds.Clear();

                foreach (string pageId in _dirtyTornPageIds)
                {
                    if (_loadedTornPages.TryGetValue(pageId, out NotebookPageContent? page))
                    {
                        string json = JsonSerializer.Serialize(StationeryDtoMapper.ToPageDto(page), JsonOptions);
                        WriteTextAtomically(GetTornPageFilePath(_activeSlot, pageId), json);
                    }
                }
                _dirtyTornPageIds.Clear();

                if (purgeDestroyedFiles && _pendingDeletedPageIds.Count > 0)
                {
                    foreach (string deadPageId in _pendingDeletedPageIds)
                    {
                        // Only delete file if no other instance references the same PageId
                        bool stillReferenced = _tornPagesByInstance.Values.Any(v => v.PageId == deadPageId);
                        if (!stillReferenced)
                        {
                            string deadPath = GetTornPageFilePath(_activeSlot, deadPageId);
                            if (File.Exists(deadPath))
                            {
                                File.Delete(deadPath);
                            }
                        }
                    }
                    _pendingDeletedPageIds.Clear();
                }

                if (_indexDirty || purgeDestroyedFiles)
                {
                    var indexDto = new SlotIndexSaveData
                    {
                        ModVersion = BuildInfo.Version,
                        Notebooks = _notebooksByInstance.Values.OrderBy(static x => x.InstanceId).ToList(),
                        TornPages = _tornPagesByInstance.Values.OrderBy(static x => x.InstanceId).ToList(),
                        SpawnedTabletopScenes = _spawnedScenes.OrderBy(static s => s, StringComparer.OrdinalIgnoreCase).ToList()
                    };
                    string indexJson = JsonSerializer.Serialize(indexDto, JsonOptions);
                    WriteTextAtomically(GetIndexFilePath(_activeSlot), indexJson);
                    _indexDirty = false;
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"[{BuildInfo.Name}] Failed to flush stationery data for '{_activeSlot}': {ex.Message}");
            }
        }

        /// <summary>
        /// Called when TLD commits a save slot: flushes all dirty data and permanently purges burned torn-page files.
        /// </summary>
        public void CommitActiveSlot() => FlushDirtyToDisk(purgeDestroyedFiles: true);

        /// <summary>
        /// Removes the entire directory for a deleted save slot.
        /// </summary>
        public void DeleteSaveSlotData(string? saveSlotName)
        {
            string slot = SanitizeSlotName(saveSlotName);
            if (string.Equals(_activeSlot, slot, StringComparison.Ordinal))
            {
                ClearInMemoryState();
            }

            string slotDir = GetSlotDirectory(slot);
            if (Directory.Exists(slotDir))
            {
                try
                {
                    Directory.Delete(slotDir, recursive: true);
                }
                catch (Exception ex)
                {
                    MelonLogger.Error($"[{BuildInfo.Name}] Failed to delete save slot folder '{slotDir}': {ex.Message}");
                }
            }
        }

        public static string SanitizeSlotName(string? rawSlot)
        {
            if (string.IsNullOrWhiteSpace(rawSlot))
            {
                return FallbackSlotName;
            }

            char[] invalid = Path.GetInvalidFileNameChars();
            var sb = new System.Text.StringBuilder(rawSlot.Length);
            foreach (char ch in rawSlot.Trim())
            {
                if (ch is '/' or '\\' or ':' || Array.IndexOf(invalid, ch) >= 0)
                {
                    sb.Append('_');
                }
                else
                {
                    sb.Append(ch);
                }
            }

            string cleaned = sb.ToString().Trim('.');
            return string.IsNullOrWhiteSpace(cleaned) ? FallbackSlotName : cleaned;
        }

        private void ClearInMemoryState()
        {
            _notebooksByInstance.Clear();
            _tornPagesByInstance.Clear();
            _loadedNotebooks.Clear();
            _loadedTornPages.Clear();
            _dirtyNotebookIds.Clear();
            _dirtyTornPageIds.Clear();
            _pendingDeletedPageIds.Clear();
            _spawnedScenes.Clear();
            _indexDirty = false;
        }

        private void SyncNotebookIndexMeta(int gearInstanceId, NotebookDocument doc)
        {
            _notebooksByInstance[gearInstanceId] = new NotebookIndexEntry
            {
                InstanceId = gearInstanceId,
                DocumentId = doc.DocumentId,
                PageCount = doc.PageCount,
                CurrentPageIndex = doc.CurrentPageIndex,
                Preview = doc.GetPreviewSummary()
            };
        }

        private static string ExtractPagePreview(NotebookPageContent page)
        {
            string plain = page.GetPlainText();
            if (string.IsNullOrWhiteSpace(plain))
            {
                return page.Strokes.Count > 0 ? "[Sketch]" : string.Empty;
            }

            string firstLine = plain
                .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(static s => s.Trim())
                .FirstOrDefault(static s => s.Length > 0) ?? string.Empty;

            return firstLine.Length <= 48 ? firstLine : firstLine[..48] + "...";
        }

        private string GetSlotDirectory(string slot) => Path.Combine(_baseDirectory, slot);

        private string GetIndexFilePath(string slot) => Path.Combine(GetSlotDirectory(slot), "index.json");

        private string GetNotebookFilePath(string slot, string docId) =>
            Path.Combine(GetSlotDirectory(slot), "notebooks", $"{docId}.json");

        private string GetTornPageFilePath(string slot, string pageId) =>
            Path.Combine(GetSlotDirectory(slot), "pages", $"{pageId}.json");

        private static void WriteTextAtomically(string targetPath, string content)
        {
            string? parent = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrEmpty(parent))
            {
                Directory.CreateDirectory(parent);
            }

            string tmpPath = targetPath + ".tmp";
            File.WriteAllText(tmpPath, content);
            File.Move(tmpPath, targetPath, overwrite: true);
        }
    }
}
