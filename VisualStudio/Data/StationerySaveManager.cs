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

        private readonly record struct PendingDestroyedNotebook(
            NotebookIndexEntry Entry,
            NotebookDocument? LoadedDocument,
            bool WasDirty);

        private readonly record struct PendingDestroyedTornPage(
            TornPageIndexEntry Entry,
            NotebookPageContent? LoadedPage,
            bool WasDirty);

        private readonly object _syncRoot = new();
        private readonly string _baseDirectory;
        private readonly string _normalizedBasePrefix;
        private readonly Dictionary<string, NotebookIndexEntry> _notebooksByGuid = new(StringComparer.Ordinal);
        private readonly Dictionary<int, NotebookIndexEntry> _notebooksByInstance = new();
        private readonly Dictionary<string, TornPageIndexEntry> _tornPagesByGuid = new(StringComparer.Ordinal);
        private readonly Dictionary<int, TornPageIndexEntry> _tornPagesByInstance = new();
        private readonly Dictionary<string, NotebookDocument> _loadedNotebooks = new(StringComparer.Ordinal);
        private readonly Dictionary<string, NotebookPageContent> _loadedTornPages = new(StringComparer.Ordinal);
        private readonly HashSet<string> _dirtyNotebookIds = new(StringComparer.Ordinal);
        private readonly HashSet<string> _dirtyTornPageIds = new(StringComparer.Ordinal);
        private readonly HashSet<string> _pendingDeletedNotebookIds = new(StringComparer.Ordinal);
        private readonly HashSet<string> _pendingDeletedPageIds = new(StringComparer.Ordinal);
        private readonly Dictionary<string, PendingDestroyedNotebook> _pendingDestroyedNotebooksByGuid = new(StringComparer.Ordinal);
        private readonly Dictionary<string, PendingDestroyedTornPage> _pendingDestroyedTornPagesByGuid = new(StringComparer.Ordinal);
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
            string fullBase = Path.GetFullPath(_baseDirectory)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            _normalizedBasePrefix = fullBase + Path.DirectorySeparatorChar;
        }

        public string BaseDirectory => _baseDirectory;

        public string ActiveSlot
        {
            get
            {
                lock (_syncRoot)
                {
                    return _activeSlot;
                }
            }
        }

        public bool HasBoundSaveSlot
        {
            get
            {
                lock (_syncRoot)
                {
                    return !string.Equals(_activeSlot, FallbackSlotName, StringComparison.Ordinal);
                }
            }
        }

        /// <summary>
        /// Total number of runtime <c>m_InstanceID</c> entries currently cached across notebooks and torn pages.
        /// </summary>
        public int TrackedInstanceBindingCount
        {
            get
            {
                lock (_syncRoot)
                {
                    return _notebooksByInstance.Count + _tornPagesByInstance.Count;
                }
            }
        }

        /// <summary>
        /// Explicitly binds <paramref name="saveSlotName"/> and reloads its committed <c>index.json</c> from disk,
        /// discarding any uncommitted in-memory state from a prior session (used when loading/creating a slot from Main Menu).
        /// </summary>
        public void LoadSlotFromDisk(string? saveSlotName)
        {
            lock (_syncRoot)
            {
                string normalized = SanitizeSlotName(saveSlotName);
                _activeSlot = normalized;
                ReloadActiveSlotFromDiskCore();
            }
        }

        /// <summary>
        /// Switches to the specified save slot, clearing uncommitted session state from any prior slot
        /// and loading the lightweight <c>index.json</c> for O(1) inventory queries.
        /// </summary>
        public void SwitchSaveSlot(string? saveSlotName)
        {
            lock (_syncRoot)
            {
                string normalized = SanitizeSlotName(saveSlotName);
                if (string.Equals(_activeSlot, normalized, StringComparison.Ordinal) &&
                    (_notebooksByGuid.Count > 0 || _notebooksByInstance.Count > 0 ||
                     _tornPagesByGuid.Count > 0 || _tornPagesByInstance.Count > 0 ||
                     _spawnedScenes.Count > 0 ||
                     File.Exists(GetIndexFilePath(normalized))))
                {
                    return;
                }

                _activeSlot = normalized;
                ReloadActiveSlotFromDiskCore();
            }
        }

        /// <summary>
        /// Ensures an active save slot is bound right before saving: if the player created notes during
        /// an unsaved new-game session before TLD assigned or flushed the slot name, re-homes the dirty
        /// state to <paramref name="saveSlotName"/> without discarding in-memory edits.
        /// Never switches away from an already-bound slot so transient autosave/quicksave names cannot clobber edits.
        /// </summary>
        public void EnsureActiveSlotForSave(string? saveSlotName)
        {
            lock (_syncRoot)
            {
                string normalized = SanitizeSlotName(saveSlotName);
                if (string.Equals(normalized, FallbackSlotName, StringComparison.Ordinal) ||
                    IsTransientSlotNameCore(normalized) ||
                    string.Equals(_activeSlot, normalized, StringComparison.Ordinal))
                {
                    return;
                }

                if (!string.Equals(_activeSlot, FallbackSlotName, StringComparison.Ordinal))
                {
                    return;
                }

                if (_notebooksByGuid.Count > 0 || _notebooksByInstance.Count > 0 ||
                    _tornPagesByGuid.Count > 0 || _tornPagesByInstance.Count > 0 ||
                    _spawnedScenes.Count > 0)
                {
                    _activeSlot = normalized;
                    _indexDirty = true;
                    return;
                }

                _activeSlot = normalized;
                ReloadActiveSlotFromDiskCore();
            }
        }

        /// <summary>
        /// Closes the active save slot on exit to Main Menu, discarding uncommitted session edits
        /// and resetting <see cref="ActiveSlot"/> to unbound so a subsequent new game or loaded save
        /// in the same session binds cleanly without cross-slot leakage.
        /// </summary>
        public void CloseActiveSlot()
        {
            lock (_syncRoot)
            {
                _activeSlot = FallbackSlotName;
                ClearInMemoryState();
            }
        }

        /// <summary>
        /// Discards uncommitted in-memory edits (e.g. when player dies or reloads checkpoint without saving)
        /// and reloads <c>index.json</c> from disk.
        /// </summary>
        public void ReloadActiveSlotFromDisk()
        {
            lock (_syncRoot)
            {
                ReloadActiveSlotFromDiskCore();
            }
        }

        private void ReloadActiveSlotFromDiskCore()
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

                if (index.Notebooks != null)
                {
                    foreach (NotebookIndexEntry nb in index.Notebooks)
                    {
                        if (nb == null || string.IsNullOrWhiteSpace(nb.DocumentId))
                        {
                            continue;
                        }

                        nb.DocumentId = SanitizeEntityId(nb.DocumentId);
                        nb.Title = NotebookDocument.SanitizeTitle(nb.Title);
                        if (!string.IsNullOrWhiteSpace(nb.ItemGuid))
                        {
                            _notebooksByGuid[nb.ItemGuid] = nb;
                        }
                        if (nb.InstanceId != 0)
                        {
                            _notebooksByInstance[nb.InstanceId] = nb;
                        }
                    }
                }

                if (index.TornPages != null)
                {
                    foreach (TornPageIndexEntry tp in index.TornPages)
                    {
                        if (tp == null || string.IsNullOrWhiteSpace(tp.PageId))
                        {
                            continue;
                        }

                        tp.PageId = SanitizeEntityId(tp.PageId);
                        if (!string.IsNullOrWhiteSpace(tp.ItemGuid))
                        {
                            _tornPagesByGuid[tp.ItemGuid] = tp;
                        }
                        if (tp.InstanceId != 0)
                        {
                            _tornPagesByInstance[tp.InstanceId] = tp;
                        }
                    }
                }

                if (index.SpawnedTabletopScenes != null)
                {
                    foreach (string scene in index.SpawnedTabletopScenes)
                    {
                        if (!string.IsNullOrWhiteSpace(scene))
                        {
                            _spawnedScenes.Add(scene);
                        }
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
        public int GetNotebookPageCountFast(int gearInstanceId) =>
            GetNotebookPageCountFast(itemGuid: null, gearInstanceId);

        public int GetNotebookPageCountFast(string? itemGuid, int gearInstanceId)
        {
            lock (_syncRoot)
            {
                NotebookIndexEntry? meta = FindNotebookMeta(itemGuid, gearInstanceId);
                if (meta != null)
                {
                    return Math.Clamp(meta.PageCount, 0, NotebookDocument.MaxPageCount);
                }

                return NotebookDocument.InitialPageCount;
            }
        }

        public float GetNotebookWeightKgFast(
            int gearInstanceId,
            float singleLeatherWeightKg = NotebookDocument.DefaultDriedLeatherWeightKg,
            float paperStackWeightKg = NotebookDocument.DefaultPaperStackWeightKg) =>
            GetNotebookWeightKgFast(itemGuid: null, gearInstanceId, singleLeatherWeightKg, paperStackWeightKg);

        public float GetNotebookWeightKgFast(
            string? itemGuid,
            int gearInstanceId,
            float singleLeatherWeightKg = NotebookDocument.DefaultDriedLeatherWeightKg,
            float paperStackWeightKg = NotebookDocument.DefaultPaperStackWeightKg)
        {
            int pages = GetNotebookPageCountFast(itemGuid, gearInstanceId);
            return NotebookDocument.ComputeWeightKg(pages, singleLeatherWeightKg, paperStackWeightKg);
        }

        public string GetNotebookTitleFast(string? itemGuid, int gearInstanceId)
        {
            lock (_syncRoot)
            {
                NotebookIndexEntry? nb = FindNotebookMeta(itemGuid, gearInstanceId);
                if (nb == null)
                {
                    return string.Empty;
                }

                if (!string.IsNullOrWhiteSpace(nb.Title))
                {
                    return nb.Title;
                }

                if (_loadedNotebooks.TryGetValue(nb.DocumentId, out NotebookDocument? loaded) &&
                    !string.IsNullOrWhiteSpace(loaded.Title))
                {
                    return loaded.Title;
                }

                return string.Empty;
            }
        }

        public string GetItemPreviewFast(int gearInstanceId, bool isNotebook) =>
            GetItemPreviewFast(itemGuid: null, gearInstanceId, isNotebook);

        public string GetItemPreviewFast(string? itemGuid, int gearInstanceId, bool isNotebook)
        {
            lock (_syncRoot)
            {
                if (isNotebook)
                {
                    NotebookIndexEntry? nb = FindNotebookMeta(itemGuid, gearInstanceId);
                    return nb != null ? nb.Preview : string.Empty;
                }

                TornPageIndexEntry? tp = FindTornPageMeta(itemGuid, gearInstanceId);
                return tp != null ? tp.Preview : string.Empty;
            }
        }

        /// <summary>
        /// Lazily loads (or initializes on first open) the <see cref="NotebookDocument"/> bound to an item.
        /// Prefers persistent <c>ObjectGuid</c> so pages survive scene transitions even when Unity instance IDs change.
        /// </summary>
        public NotebookDocument GetOrCreateNotebook(int gearInstanceId) =>
            GetOrCreateNotebook(itemGuid: null, gearInstanceId);

        public NotebookDocument GetOrCreateNotebook(string? itemGuid, int gearInstanceId)
        {
            lock (_syncRoot)
            {
                NotebookIndexEntry? meta = FindNotebookMeta(itemGuid, gearInstanceId);
                if (meta != null)
                {
                    if (_loadedNotebooks.TryGetValue(meta.DocumentId, out NotebookDocument? cached))
                    {
                        SyncNotebookIndexMeta(itemGuid, gearInstanceId, cached);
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
                                loaded.DocumentId = SanitizeEntityId(meta.DocumentId);
                                _loadedNotebooks[loaded.DocumentId] = loaded;
                                SyncNotebookIndexMeta(itemGuid, gearInstanceId, loaded);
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
                if (!string.IsNullOrWhiteSpace(itemGuid) || gearInstanceId != 0)
                {
                    SyncNotebookIndexMeta(itemGuid, gearInstanceId, created);
                    _dirtyNotebookIds.Add(created.DocumentId);
                    _indexDirty = true;
                }
                return created;
            }
        }

        /// <summary>
        /// Marks a notebook as modified and updates its O(1) in-memory weight/page-count index immediately.
        /// </summary>
        public void MarkNotebookDirty(int gearInstanceId, NotebookDocument document) =>
            MarkNotebookDirty(itemGuid: null, gearInstanceId, document);

        public void MarkNotebookDirty(string? itemGuid, int gearInstanceId, NotebookDocument document)
        {
            lock (_syncRoot)
            {
                document.DocumentId = SanitizeEntityId(document.DocumentId);
                _loadedNotebooks[document.DocumentId] = document;
                _dirtyNotebookIds.Add(document.DocumentId);
                _pendingDeletedNotebookIds.Remove(document.DocumentId);
                if (!string.IsNullOrWhiteSpace(itemGuid))
                {
                    _pendingDestroyedNotebooksByGuid.Remove(itemGuid);
                }
                if (!string.IsNullOrWhiteSpace(itemGuid) || gearInstanceId != 0)
                {
                    SyncNotebookIndexMeta(itemGuid, gearInstanceId, document);
                    _indexDirty = true;
                }
            }
        }

        /// <summary>
        /// Marks a notebook as harvested/destroyed in memory; actual disk file removal is deferred until
        /// <see cref="CommitActiveSlot"/> so quitting or reloading without saving rolls back cleanly.
        /// </summary>
        public void MarkNotebookDestroyed(int gearInstanceId) =>
            MarkNotebookDestroyed(itemGuid: null, gearInstanceId);

        public void MarkNotebookDestroyed(string? itemGuid, int gearInstanceId)
        {
            lock (_syncRoot)
            {
                NotebookIndexEntry? removed = FindNotebookMeta(itemGuid, gearInstanceId, allowResurrect: false);
                if (removed == null)
                {
                    return;
                }

                string stashGuid = !string.IsNullOrWhiteSpace(itemGuid) ? itemGuid : removed.ItemGuid;
                _loadedNotebooks.TryGetValue(removed.DocumentId, out NotebookDocument? stashedDoc);
                bool wasDirty = _dirtyNotebookIds.Contains(removed.DocumentId);
                if (!string.IsNullOrWhiteSpace(stashGuid))
                {
                    _pendingDestroyedNotebooksByGuid[stashGuid] = new PendingDestroyedNotebook(removed, stashedDoc, wasDirty);
                }

                if (!string.IsNullOrWhiteSpace(removed.ItemGuid))
                {
                    _notebooksByGuid.Remove(removed.ItemGuid);
                }
                if (!string.IsNullOrWhiteSpace(itemGuid))
                {
                    _notebooksByGuid.Remove(itemGuid);
                }
                if (removed.InstanceId != 0)
                {
                    _notebooksByInstance.Remove(removed.InstanceId);
                }
                if (gearInstanceId != 0)
                {
                    _notebooksByInstance.Remove(gearInstanceId);
                }

                _loadedNotebooks.Remove(removed.DocumentId);
                _dirtyNotebookIds.Remove(removed.DocumentId);
                _pendingDeletedNotebookIds.Add(removed.DocumentId);
                _indexDirty = true;
            }
        }

        /// <summary>
        /// Registers a newly torn-out page against the spawned <c>GEAR_TornPage</c> persistent GUID and instance ID.
        /// </summary>
        public void BindTornPageInstance(int tornGearInstanceId, NotebookPageContent pageContent) =>
            BindTornPageInstance(itemGuid: null, tornGearInstanceId, pageContent);

        public void BindTornPageInstance(string? itemGuid, int tornGearInstanceId, NotebookPageContent pageContent)
        {
            lock (_syncRoot)
            {
                pageContent.PageId = SanitizeEntityId(pageContent.PageId);

                _loadedTornPages[pageContent.PageId] = pageContent;
                _dirtyTornPageIds.Add(pageContent.PageId);
                _pendingDeletedPageIds.Remove(pageContent.PageId);
                if (!string.IsNullOrWhiteSpace(itemGuid))
                {
                    _pendingDestroyedTornPagesByGuid.Remove(itemGuid);
                }

                if (!string.IsNullOrWhiteSpace(itemGuid) || tornGearInstanceId != 0)
                {
                    SyncTornPageIndexMeta(itemGuid, tornGearInstanceId, pageContent);
                    _indexDirty = true;
                }
            }
        }

        /// <summary>
        /// Lazily loads (or creates blank) <see cref="NotebookPageContent"/> for a <c>GEAR_TornPage</c>.
        /// </summary>
        public NotebookPageContent GetOrCreateTornPage(int tornGearInstanceId) =>
            GetOrCreateTornPage(itemGuid: null, tornGearInstanceId);

        public NotebookPageContent GetOrCreateTornPage(string? itemGuid, int tornGearInstanceId)
        {
            lock (_syncRoot)
            {
                TornPageIndexEntry? meta = FindTornPageMeta(itemGuid, tornGearInstanceId);
                if (meta != null)
                {
                    if (_loadedTornPages.TryGetValue(meta.PageId, out NotebookPageContent? cached))
                    {
                        SyncTornPageIndexMeta(itemGuid, tornGearInstanceId, cached);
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
                                loaded.PageId = SanitizeEntityId(meta.PageId);
                                _loadedTornPages[loaded.PageId] = loaded;
                                SyncTornPageIndexMeta(itemGuid, tornGearInstanceId, loaded);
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
                BindTornPageInstance(itemGuid, tornGearInstanceId, blank);
                return blank;
            }
        }

        public void MarkTornPageDirty(int tornGearInstanceId, NotebookPageContent pageContent) =>
            MarkTornPageDirty(itemGuid: null, tornGearInstanceId, pageContent);

        public void MarkTornPageDirty(string? itemGuid, int tornGearInstanceId, NotebookPageContent pageContent)
        {
            lock (_syncRoot)
            {
                pageContent.PageId = SanitizeEntityId(pageContent.PageId);
                _loadedTornPages[pageContent.PageId] = pageContent;
                _dirtyTornPageIds.Add(pageContent.PageId);
                _pendingDeletedPageIds.Remove(pageContent.PageId);
                if (!string.IsNullOrWhiteSpace(itemGuid))
                {
                    _pendingDestroyedTornPagesByGuid.Remove(itemGuid);
                }
                if (!string.IsNullOrWhiteSpace(itemGuid) || tornGearInstanceId != 0)
                {
                    SyncTornPageIndexMeta(itemGuid, tornGearInstanceId, pageContent);
                    _indexDirty = true;
                }
            }
        }

        /// <summary>
        /// Marks a torn page as burned/destroyed in memory; actual disk file removal is deferred until
        /// <see cref="CommitActiveSlot"/> so reloading an earlier save preserves consistency.
        /// </summary>
        public void MarkTornPageDestroyed(int tornGearInstanceId) =>
            MarkTornPageDestroyed(itemGuid: null, tornGearInstanceId);

        public void MarkTornPageDestroyed(string? itemGuid, int tornGearInstanceId)
        {
            lock (_syncRoot)
            {
                TornPageIndexEntry? removed = FindTornPageMeta(itemGuid, tornGearInstanceId, allowResurrect: false);
                if (removed == null)
                {
                    return;
                }

                string stashGuid = !string.IsNullOrWhiteSpace(itemGuid) ? itemGuid : removed.ItemGuid;
                _loadedTornPages.TryGetValue(removed.PageId, out NotebookPageContent? stashedPage);
                bool wasDirty = _dirtyTornPageIds.Contains(removed.PageId);
                if (!string.IsNullOrWhiteSpace(stashGuid))
                {
                    _pendingDestroyedTornPagesByGuid[stashGuid] = new PendingDestroyedTornPage(removed, stashedPage, wasDirty);
                }

                if (!string.IsNullOrWhiteSpace(removed.ItemGuid))
                {
                    _tornPagesByGuid.Remove(removed.ItemGuid);
                }
                if (!string.IsNullOrWhiteSpace(itemGuid))
                {
                    _tornPagesByGuid.Remove(itemGuid);
                }
                if (removed.InstanceId != 0)
                {
                    _tornPagesByInstance.Remove(removed.InstanceId);
                }
                if (tornGearInstanceId != 0)
                {
                    _tornPagesByInstance.Remove(tornGearInstanceId);
                }

                _loadedTornPages.Remove(removed.PageId);
                _dirtyTornPageIds.Remove(removed.PageId);
                _pendingDeletedPageIds.Add(removed.PageId);
                _indexDirty = true;
            }
        }

        public bool IsSceneTabletopSpawned(string? sceneName)
        {
            lock (_syncRoot)
            {
                return !string.IsNullOrWhiteSpace(sceneName) && _spawnedScenes.Contains(sceneName.Trim());
            }
        }

        public bool TryMarkSceneTabletopSpawned(string sceneName)
        {
            lock (_syncRoot)
            {
                if (string.IsNullOrWhiteSpace(sceneName) || !_spawnedScenes.Add(sceneName.Trim()))
                {
                    return false;
                }

                _indexDirty = true;
                return true;
            }
        }

        /// <summary>
        /// Flushes dirty documents/pages to disk atomically (safe to call on main thread or TLD async save worker);
        /// pass <paramref name="purgeDestroyedFiles"/> = <c>true</c> only during actual TLD game-save commits.
        /// </summary>
        public void FlushDirtyToDisk(bool purgeDestroyedFiles = false)
        {
            lock (_syncRoot)
            {
                if (!_indexDirty && _dirtyNotebookIds.Count == 0 && _dirtyTornPageIds.Count == 0 &&
                    (!purgeDestroyedFiles || (_pendingDeletedPageIds.Count == 0 && _pendingDeletedNotebookIds.Count == 0)))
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

                    if (purgeDestroyedFiles && _pendingDeletedNotebookIds.Count > 0)
                    {
                        foreach (string deadDocId in _pendingDeletedNotebookIds)
                        {
                            bool stillReferenced =
                                _notebooksByGuid.Values.Any(v => v.DocumentId == deadDocId) ||
                                _notebooksByInstance.Values.Any(v => v.DocumentId == deadDocId);
                            if (!stillReferenced)
                            {
                                string deadPath = GetNotebookFilePath(_activeSlot, deadDocId);
                                if (IsPathInsideBaseDirectory(deadPath) && File.Exists(deadPath))
                                {
                                    File.Delete(deadPath);
                                }
                            }
                        }
                        _pendingDeletedNotebookIds.Clear();
                        _pendingDestroyedNotebooksByGuid.Clear();
                    }

                    if (purgeDestroyedFiles && _pendingDeletedPageIds.Count > 0)
                    {
                        foreach (string deadPageId in _pendingDeletedPageIds)
                        {
                            // Only delete file if no other instance or GUID references the same PageId
                            bool stillReferenced =
                                _tornPagesByGuid.Values.Any(v => v.PageId == deadPageId) ||
                                _tornPagesByInstance.Values.Any(v => v.PageId == deadPageId);
                            if (!stillReferenced)
                            {
                                string deadPath = GetTornPageFilePath(_activeSlot, deadPageId);
                                if (IsPathInsideBaseDirectory(deadPath) && File.Exists(deadPath))
                                {
                                    File.Delete(deadPath);
                                }
                            }
                        }
                        _pendingDeletedPageIds.Clear();
                        _pendingDestroyedTornPagesByGuid.Clear();
                    }

                    if (_indexDirty || purgeDestroyedFiles)
                    {
                        var indexDto = new SlotIndexSaveData
                        {
                            ModVersion = BuildInfo.Version,
                            Notebooks = CollectDistinctNotebooks(),
                            TornPages = CollectDistinctTornPages(),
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
            lock (_syncRoot)
            {
                string slot = SanitizeSlotName(saveSlotName);
                if (string.Equals(_activeSlot, slot, StringComparison.Ordinal))
                {
                    _activeSlot = FallbackSlotName;
                    ClearInMemoryState();
                }

                string slotDir = GetSlotDirectory(slot);
                if (IsPathInsideBaseDirectory(slotDir) && Directory.Exists(slotDir))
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
            if (string.IsNullOrWhiteSpace(cleaned))
            {
                return FallbackSlotName;
            }

            return IsReservedWindowsDeviceName(cleaned) ? "_" + cleaned : cleaned;
        }

        /// <summary>
        /// Sanitizes a serialized <c>DocumentId</c> or <c>PageId</c> to a safe single-segment identifier
        /// (<c>[a-zA-Z0-9_-]</c>, max 64 chars) so crafted JSON cannot traverse directories.
        /// </summary>
        public static string SanitizeEntityId(string? rawId)
        {
            if (string.IsNullOrWhiteSpace(rawId))
            {
                return Guid.NewGuid().ToString("N");
            }

            var sb = new System.Text.StringBuilder(Math.Min(64, rawId.Length));
            foreach (char ch in rawId.Trim())
            {
                if ((ch >= 'a' && ch <= 'z') ||
                    (ch >= 'A' && ch <= 'Z') ||
                    (ch >= '0' && ch <= '9') ||
                    ch is '-' or '_')
                {
                    sb.Append(ch);
                    if (sb.Length >= 64)
                    {
                        break;
                    }
                }
            }

            string cleaned = sb.ToString().Trim('-', '_');
            if (string.IsNullOrWhiteSpace(cleaned))
            {
                return Guid.NewGuid().ToString("N");
            }

            return IsReservedWindowsDeviceName(cleaned) ? "id_" + cleaned : cleaned;
        }

        private static bool IsTransientSlotNameCore(string slotName) =>
            string.Equals(slotName, "autosave", StringComparison.OrdinalIgnoreCase) ||
            slotName.StartsWith("quicksave", StringComparison.OrdinalIgnoreCase);

        private static bool IsReservedWindowsDeviceName(string name)
        {
            int dot = name.IndexOf('.');
            string stem = dot >= 0 ? name[..dot] : name;
            if (stem.Equals("CON", StringComparison.OrdinalIgnoreCase) ||
                stem.Equals("PRN", StringComparison.OrdinalIgnoreCase) ||
                stem.Equals("AUX", StringComparison.OrdinalIgnoreCase) ||
                stem.Equals("NUL", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (stem.Length == 4 &&
                (stem.StartsWith("COM", StringComparison.OrdinalIgnoreCase) ||
                 stem.StartsWith("LPT", StringComparison.OrdinalIgnoreCase)) &&
                stem[3] is >= '1' and <= '9')
            {
                return true;
            }

            return false;
        }

        private bool IsPathInsideBaseDirectory(string candidatePath)
        {
            if (string.IsNullOrWhiteSpace(candidatePath))
            {
                return false;
            }

            try
            {
                string full = Path.GetFullPath(candidatePath);
                return full.StartsWith(_normalizedBasePrefix, StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        private void ClearInMemoryState()
        {
            _notebooksByGuid.Clear();
            _notebooksByInstance.Clear();
            _tornPagesByGuid.Clear();
            _tornPagesByInstance.Clear();
            _loadedNotebooks.Clear();
            _loadedTornPages.Clear();
            _dirtyNotebookIds.Clear();
            _dirtyTornPageIds.Clear();
            _pendingDeletedNotebookIds.Clear();
            _pendingDeletedPageIds.Clear();
            _pendingDestroyedNotebooksByGuid.Clear();
            _pendingDestroyedTornPagesByGuid.Clear();
            _spawnedScenes.Clear();
            _indexDirty = false;
        }

        private NotebookIndexEntry? FindNotebookMeta(string? itemGuid, int gearInstanceId, bool allowResurrect = true)
        {
            if (!string.IsNullOrWhiteSpace(itemGuid))
            {
                if (_notebooksByGuid.TryGetValue(itemGuid, out NotebookIndexEntry? byGuid))
                {
                    return byGuid;
                }

                if (allowResurrect &&
                    _pendingDestroyedNotebooksByGuid.TryGetValue(itemGuid, out PendingDestroyedNotebook stashed))
                {
                    _pendingDestroyedNotebooksByGuid.Remove(itemGuid);
                    _pendingDeletedNotebookIds.Remove(stashed.Entry.DocumentId);
                    NotebookIndexEntry restored = stashed.Entry;
                    if (gearInstanceId != 0)
                    {
                        restored.InstanceId = gearInstanceId;
                        _notebooksByInstance[gearInstanceId] = restored;
                    }
                    _notebooksByGuid[itemGuid] = restored;
                    if (stashed.LoadedDocument != null)
                    {
                        _loadedNotebooks[restored.DocumentId] = stashed.LoadedDocument;
                    }
                    if (stashed.WasDirty)
                    {
                        _dirtyNotebookIds.Add(restored.DocumentId);
                    }
                    _indexDirty = true;
                    return restored;
                }
            }

            if (gearInstanceId != 0 &&
                _notebooksByInstance.TryGetValue(gearInstanceId, out NotebookIndexEntry? byInst))
            {
                return byInst;
            }

            return null;
        }

        private TornPageIndexEntry? FindTornPageMeta(string? itemGuid, int tornGearInstanceId, bool allowResurrect = true)
        {
            if (!string.IsNullOrWhiteSpace(itemGuid))
            {
                if (_tornPagesByGuid.TryGetValue(itemGuid, out TornPageIndexEntry? byGuid))
                {
                    return byGuid;
                }

                if (allowResurrect &&
                    _pendingDestroyedTornPagesByGuid.TryGetValue(itemGuid, out PendingDestroyedTornPage stashed))
                {
                    _pendingDestroyedTornPagesByGuid.Remove(itemGuid);
                    _pendingDeletedPageIds.Remove(stashed.Entry.PageId);
                    TornPageIndexEntry restored = stashed.Entry;
                    if (tornGearInstanceId != 0)
                    {
                        restored.InstanceId = tornGearInstanceId;
                        _tornPagesByInstance[tornGearInstanceId] = restored;
                    }
                    _tornPagesByGuid[itemGuid] = restored;
                    if (stashed.LoadedPage != null)
                    {
                        _loadedTornPages[restored.PageId] = stashed.LoadedPage;
                    }
                    if (stashed.WasDirty)
                    {
                        _dirtyTornPageIds.Add(restored.PageId);
                    }
                    _indexDirty = true;
                    return restored;
                }
            }

            if (tornGearInstanceId != 0 &&
                _tornPagesByInstance.TryGetValue(tornGearInstanceId, out TornPageIndexEntry? byInst))
            {
                return byInst;
            }

            return null;
        }

        private void SyncNotebookIndexMeta(string? itemGuid, int gearInstanceId, NotebookDocument doc)
        {
            NotebookIndexEntry? existing = FindNotebookMeta(itemGuid, gearInstanceId);
            int previousInst = existing?.InstanceId ?? 0;
            string resolvedGuid = !string.IsNullOrWhiteSpace(itemGuid)
                ? itemGuid
                : existing?.ItemGuid ?? string.Empty;
            int resolvedInst = gearInstanceId != 0
                ? gearInstanceId
                : previousInst;

            if (previousInst != 0 &&
                previousInst != resolvedInst &&
                _notebooksByInstance.TryGetValue(previousInst, out NotebookIndexEntry? staleEntry) &&
                string.Equals(staleEntry.DocumentId, doc.DocumentId, StringComparison.Ordinal))
            {
                _notebooksByInstance.Remove(previousInst);
            }

            var entry = new NotebookIndexEntry
            {
                ItemGuid = resolvedGuid,
                InstanceId = resolvedInst,
                DocumentId = doc.DocumentId,
                PageCount = doc.PageCount,
                CurrentPageIndex = doc.CurrentPageIndex,
                Title = NotebookDocument.SanitizeTitle(doc.Title),
                Preview = doc.GetPreviewSummary()
            };

            if (!string.IsNullOrWhiteSpace(resolvedGuid))
            {
                _notebooksByGuid[resolvedGuid] = entry;
            }
            if (resolvedInst != 0)
            {
                _notebooksByInstance[resolvedInst] = entry;
            }
        }

        private void SyncTornPageIndexMeta(string? itemGuid, int tornGearInstanceId, NotebookPageContent page)
        {
            TornPageIndexEntry? existing = FindTornPageMeta(itemGuid, tornGearInstanceId);
            int previousInst = existing?.InstanceId ?? 0;
            string resolvedGuid = !string.IsNullOrWhiteSpace(itemGuid)
                ? itemGuid
                : existing?.ItemGuid ?? string.Empty;
            int resolvedInst = tornGearInstanceId != 0
                ? tornGearInstanceId
                : previousInst;

            if (previousInst != 0 &&
                previousInst != resolvedInst &&
                _tornPagesByInstance.TryGetValue(previousInst, out TornPageIndexEntry? staleEntry) &&
                string.Equals(staleEntry.PageId, page.PageId, StringComparison.Ordinal))
            {
                _tornPagesByInstance.Remove(previousInst);
            }

            var entry = new TornPageIndexEntry
            {
                ItemGuid = resolvedGuid,
                InstanceId = resolvedInst,
                PageId = page.PageId,
                Preview = ExtractPagePreview(page)
            };

            if (!string.IsNullOrWhiteSpace(resolvedGuid))
            {
                _tornPagesByGuid[resolvedGuid] = entry;
            }
            if (resolvedInst != 0)
            {
                _tornPagesByInstance[resolvedInst] = entry;
            }
        }

        private List<NotebookIndexEntry> CollectDistinctNotebooks()
        {
            var byDoc = new Dictionary<string, NotebookIndexEntry>(StringComparer.Ordinal);
            foreach (NotebookIndexEntry entry in _notebooksByInstance.Values)
            {
                byDoc[entry.DocumentId] = entry;
            }
            foreach (NotebookIndexEntry entry in _notebooksByGuid.Values)
            {
                byDoc[entry.DocumentId] = entry;
            }
            return byDoc.Values
                .OrderBy(static x => x.ItemGuid, StringComparer.Ordinal)
                .ThenBy(static x => x.InstanceId)
                .ToList();
        }

        private List<TornPageIndexEntry> CollectDistinctTornPages()
        {
            var byPage = new Dictionary<string, TornPageIndexEntry>(StringComparer.Ordinal);
            foreach (TornPageIndexEntry entry in _tornPagesByInstance.Values)
            {
                byPage[entry.PageId] = entry;
            }
            foreach (TornPageIndexEntry entry in _tornPagesByGuid.Values)
            {
                byPage[entry.PageId] = entry;
            }
            return byPage.Values
                .OrderBy(static x => x.ItemGuid, StringComparer.Ordinal)
                .ThenBy(static x => x.InstanceId)
                .ToList();
        }

        private static string ExtractPagePreview(NotebookPageContent page)
        {
            string plain = page.GetPlainText();
            if (string.IsNullOrWhiteSpace(plain))
            {
                return page.Strokes.Count > 0 ? NotebookDocument.SketchOnlyPreviewToken : string.Empty;
            }

            string firstLine = plain
                .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(static s => s.Trim())
                .FirstOrDefault(static s => s.Length > 0) ?? string.Empty;

            return firstLine.Length <= 48 ? firstLine : firstLine[..48] + "...";
        }

        private string GetSlotDirectory(string slot) => Path.Combine(_baseDirectory, SanitizeSlotName(slot));

        private string GetIndexFilePath(string slot) => Path.Combine(GetSlotDirectory(slot), "index.json");

        private string GetNotebookFilePath(string slot, string docId) =>
            Path.Combine(GetSlotDirectory(slot), "notebooks", $"{SanitizeEntityId(docId)}.json");

        private string GetTornPageFilePath(string slot, string pageId) =>
            Path.Combine(GetSlotDirectory(slot), "pages", $"{SanitizeEntityId(pageId)}.json");

        private void WriteTextAtomically(string targetPath, string content)
        {
            if (!IsPathInsideBaseDirectory(targetPath))
            {
                throw new InvalidOperationException("Refusing to write stationery save file outside StationeryPack_Data.");
            }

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
