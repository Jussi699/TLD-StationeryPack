using Il2CppTLD.Gear;
using StationeryPack.Core;
using StationeryPack.Data;
using GearNames = StationeryPack.Core.GearNames;

namespace StationeryPack.UI
{
    /// <summary>
    /// Safe IL2CPP bridge connecting the notebook UI to player inventory items, tool wear,
    /// paper-stack sewing, torn-page instantiation, and TLD paper audio effects.
    /// </summary>
    internal static class NotebookInventoryBridge
    {
        public static List<InventoryToolItem> CaptureInventoryTools(out bool hasPaperStack, out bool hasSewingKit)
        {
            hasPaperStack = false;
            hasSewingKit = false;
            var tools = new List<InventoryToolItem>();

            try
            {
                Inventory? inv = GameManager.GetInventoryComponent();
                if (inv == null || inv.m_Items == null)
                {
                    return tools;
                }

                for (int i = 0; i < inv.m_Items.Count; i++)
                {
                    GearItemObject? obj = inv.m_Items[i];
                    GearItem? gi = obj?.m_GearItem;
                    if (gi == null)
                    {
                        continue;
                    }

                    string name = GearNames.Normalize(gi.name);
                    if (string.IsNullOrEmpty(name))
                    {
                        continue;
                    }

                    float pct = gi.GetNormalizedCondition() * 100f;
                    if (pct <= 0.01f)
                    {
                        continue;
                    }

                    if (GearNames.EqualsGear(name, GearNames.VanillaPaperStack))
                    {
                        hasPaperStack = true;
                    }
                    else if (GearNames.EqualsGear(name, GearNames.VanillaSewingKit))
                    {
                        hasSewingKit = true;
                    }
                    else if (GearNames.IsWritingInstrument(name) || GearNames.IsStandaloneEraser(name))
                    {
                        tools.Add(new InventoryToolItem(name, gi.m_InstanceID, pct));
                    }
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"[{BuildInfo.Name}] Failed to scan inventory tools: {ex.Message}");
            }

            return tools;
        }

        public static string GetExistingItemGuid(GearItem? gi)
        {
            if (gi == null)
            {
                return string.Empty;
            }

            try
            {
                return ObjectGuid.MaybeGetGuidFromGameObject(gi.gameObject) ?? string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }

        /// <summary>
        /// Ensures a persistent TLD <see cref="ObjectGuid"/> is attached to <paramref name="gi"/> so
        /// <c>GearItem.Serialize</c>/<c>Deserialize</c> preserves notebook and torn-page identity across
        /// scene transitions and save reloads.
        /// </summary>
        public static string GetOrAssignPersistentItemGuid(GearItem? gi)
        {
            if (gi == null)
            {
                return string.Empty;
            }

            try
            {
                string? existing = ObjectGuid.MaybeGetGuidFromGameObject(gi.gameObject);
                if (!string.IsNullOrWhiteSpace(existing))
                {
                    return existing;
                }

                string created = Guid.NewGuid().ToString("N");
                ObjectGuid.MaybeAttachObjectGuidAndRegister(gi.gameObject, created);
                ObjectGuid? attached = ObjectGuid.GetObjectGuidFromGO(gi.gameObject);
                if (attached != null)
                {
                    gi.m_ObjectGuid = attached;
                }
                string? registered = ObjectGuid.MaybeGetGuidFromGameObject(gi.gameObject);
                return !string.IsNullOrWhiteSpace(registered) ? registered : created;
            }
            catch
            {
                return string.Empty;
            }
        }

        public static GearItem? FindFirstNotebookGearItem()
        {
            try
            {
                Inventory? inv = GameManager.GetInventoryComponent();
                if (inv?.m_Items == null)
                {
                    return null;
                }

                for (int i = 0; i < inv.m_Items.Count; i++)
                {
                    GearItemObject? itemObj = inv.m_Items[i];
                    GearItem? gi = itemObj != null ? itemObj.m_GearItem : null;
                    if (gi != null && GearNames.IsNotebook(gi.name))
                    {
                        return gi;
                    }
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"[{BuildInfo.Name}] Failed to search for notebook: {ex.Message}");
            }

            return null;
        }

        public static int FindFirstNotebookInstanceId()
        {
            GearItem? gi = FindFirstNotebookGearItem();
            return gi != null ? gi.m_InstanceID : 0;
        }

        public static bool HasUsableScissors()
        {
            try
            {
                Inventory? inv = GameManager.GetInventoryComponent();
                if (inv?.m_Items == null)
                {
                    return false;
                }

                for (int i = 0; i < inv.m_Items.Count; i++)
                {
                    GearItemObject? itemObj = inv.m_Items[i];
                    GearItem? gi = itemObj != null ? itemObj.m_GearItem : null;
                    if (gi != null && GearNames.IsScissors(gi.name) && gi.GetNormalizedCondition() > 0.001f)
                    {
                        return true;
                    }
                }
            }
            catch
            {
                // Ignore transient IL2CPP lookup failure
            }

            return false;
        }

        public static void ApplyToolWear(int toolInstanceId, float conditionLossPercent)
        {
            if (toolInstanceId == 0 || conditionLossPercent <= 0f)
            {
                return;
            }

            try
            {
                Inventory? inv = GameManager.GetInventoryComponent();
                if (inv?.m_Items == null)
                {
                    return;
                }

                for (int i = 0; i < inv.m_Items.Count; i++)
                {
                    GearItem? gi = inv.m_Items[i]?.m_GearItem;
                    if (gi != null && gi.m_InstanceID == toolInstanceId)
                    {
                        float maxHp = gi.GearItemData != null && gi.GearItemData.m_MaxHP > 0f
                            ? gi.GearItemData.m_MaxHP
                            : 100f;
                        gi.Degrade((conditionLossPercent / 100f) * maxHp);
                        return;
                    }
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"[{BuildInfo.Name}] Failed to apply wear to tool {toolInstanceId}: {ex.Message}");
            }
        }

        public static bool CanStartSewingPaperStack(NotebookDocument document, out string failureMessage)
        {
            bool ru = Patches.InventoryNotebookPatches.IsRussianLanguage();
            if (!document.CanAddPaperStack(out _))
            {
                failureMessage = NotebookLocalization.MaxPagesReachedStatus(ru);
                PlayGuiError();
                return false;
            }

            try
            {
                Inventory? inv = GameManager.GetInventoryComponent();
                if (inv?.m_Items == null)
                {
                    failureMessage = NotebookLocalization.InventoryUnavailableStatus(ru);
                    PlayGuiError();
                    return false;
                }

                FindSewingSupplies(inv, out GearItem? paperStack, out GearItem? sewingKit, out _);
                if (paperStack == null || sewingKit == null)
                {
                    failureMessage = NotebookLocalization.NeedPaperStackAndSewingKitStatus(ru);
                    PlayGuiError();
                    return false;
                }

                failureMessage = string.Empty;
                return true;
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"[{BuildInfo.Name}] Failed to validate sewing supplies: {ex.Message}");
                failureMessage = NotebookLocalization.FailedToCheckInventoryStatus(ru);
                PlayGuiError();
                return false;
            }
        }

        public static bool TrySewExtraPaperStack(NotebookDocument document, out string statusMessage)
        {
            bool ru = Patches.InventoryNotebookPatches.IsRussianLanguage();
            if (!document.CanAddPaperStack(out _))
            {
                statusMessage = NotebookLocalization.MaxPagesReachedStatus(ru);
                PlayGuiError();
                return false;
            }

            try
            {
                Inventory? inv = GameManager.GetInventoryComponent();
                if (inv?.m_Items == null)
                {
                    statusMessage = NotebookLocalization.InventoryUnavailableStatus(ru);
                    return false;
                }

                FindSewingSupplies(inv, out GearItem? paperStack, out GearItem? sewingKit, out GearItem? scissors);
                if (paperStack == null || sewingKit == null)
                {
                    statusMessage = NotebookLocalization.NeedPaperStackAndSewingKitStatus(ru);
                    PlayGuiError();
                    return false;
                }

                // Consume 1 unit of paper BEFORE mutating the document so a failure can never grant free pages
                if (!ConsumeOneStackableUnitSafe(inv, paperStack))
                {
                    statusMessage = NotebookLocalization.FailedToConsumePaperStackStatus(ru);
                    PlayGuiError();
                    return false;
                }

                if (!document.TryAddPaperStack(out int addedPages))
                {
                    statusMessage = NotebookLocalization.PageLimit60ReachedStatus(ru);
                    return false;
                }

                float sewingMaxHp = sewingKit.GearItemData != null && sewingKit.GearItemData.m_MaxHP > 0f
                    ? sewingKit.GearItemData.m_MaxHP
                    : 100f;
                sewingKit.Degrade(0.05f * sewingMaxHp);

                bool usedScissors = false;
                if (scissors != null)
                {
                    usedScissors = true;
                    float scMaxHp = scissors.GearItemData != null && scissors.GearItemData.m_MaxHP > 0f
                        ? scissors.GearItemData.m_MaxHP
                        : 100f;
                    ScissorsWearProfile scWear = ScissorsWearProfile.FromSettings(Settings.Settings.Instance);
                    float paperWear = ScissorsLogic.GetWearForMaterial(ScissorsMaterialKind.PaperOrCardboard, units: 1, scWear);
                    scissors.Degrade((paperWear / 100f) * scMaxHp);
                }

                PlayUiSound("Play_SndInvPaper");
                statusMessage = NotebookLocalization.PagesSewnSuccessStatus(addedPages, document.PageCount, usedScissors, ru);
                return true;
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"[{BuildInfo.Name}] Failed to sew paper stack: {ex.Message}");
                statusMessage = NotebookLocalization.SewPagesErrorStatus(ru);
                return false;
            }
        }

        private static void FindSewingSupplies(
            Inventory inv,
            out GearItem? paperStack,
            out GearItem? sewingKit,
            out GearItem? scissors)
        {
            paperStack = null;
            sewingKit = null;
            scissors = null;

            for (int i = 0; i < inv.m_Items.Count; i++)
            {
                GearItem? gi = inv.m_Items[i]?.m_GearItem;
                if (gi == null || gi.GetNormalizedCondition() <= 0.001f)
                {
                    continue;
                }

                if (paperStack == null && GearNames.EqualsGear(gi.name, GearNames.VanillaPaperStack))
                {
                    paperStack = gi;
                }
                else if (sewingKit == null && GearNames.EqualsGear(gi.name, GearNames.VanillaSewingKit))
                {
                    sewingKit = gi;
                }
                else if (scissors == null && GearNames.IsScissors(gi.name))
                {
                    scissors = gi;
                }
            }
        }

        private static bool ContainsGearItem(Inventory inv, GearItem target)
        {
            if (inv.m_Items == null)
            {
                return false;
            }

            for (int i = 0; i < inv.m_Items.Count; i++)
            {
                GearItem? gi = inv.m_Items[i]?.m_GearItem;
                if (gi != null && (gi.Pointer == target.Pointer || gi.m_InstanceID == target.m_InstanceID))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Safely consumes exactly 1 unit from a stackable or single inventory item without crashing in
        /// Unity 6's <c>GearItem.DisableTextureStreaming</c> when destroying the final unit.
        /// </summary>
        private static bool ConsumeOneStackableUnitSafe(Inventory inv, GearItem item)
        {
            try
            {
                StackableItem? stack = item.m_StackableItem;
                if (stack != null && stack.m_Units > 1)
                {
                    int unitsBefore = stack.m_Units;
                    try
                    {
                        inv.RemoveUnits(item, 1);
                    }
                    catch
                    {
                        // Fall through to explicit unit decrement below
                    }

                    if (stack.m_Units >= unitsBefore)
                    {
                        stack.m_Units = unitsBefore - 1;
                    }

                    return stack.m_Units < unitsBefore;
                }

                // Clear texture-streaming flag before destroying the last unit to avoid Unity 6 NRE in DisableTextureStreaming
                try
                {
                    item.m_IsTextureStreamingDisabled = false;
                }
                catch
                {
                    // Ignore if property is unavailable on older builds
                }

                try
                {
                    inv.DestroyGear(item);
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[{BuildInfo.Name}] DestroyGear threw on last paper stack, applying safe removal: {ex.Message}");
                }

                if (!ContainsGearItem(inv, item))
                {
                    return true;
                }

                // Fallback: detach directly from Inventory.m_Items and queue Unity object teardown
                for (int i = inv.m_Items.Count - 1; i >= 0; i--)
                {
                    GearItem? gi = inv.m_Items[i]?.m_GearItem;
                    if (gi != null && (gi.Pointer == item.Pointer || gi.m_InstanceID == item.m_InstanceID))
                    {
                        inv.m_Items.RemoveAt(i);
                        break;
                    }
                }

                try
                {
                    item.MarkForNextUpdateDestroy(true);
                }
                catch
                {
                    // Ignore if method differs
                }

                try
                {
                    if (item.gameObject != null)
                    {
                        UnityEngine.Object.Destroy(item.gameObject);
                    }
                }
                catch
                {
                    // Ignore already-destroyed GameObject
                }

                return !ContainsGearItem(inv, item);
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"[{BuildInfo.Name}] Failed to consume paper stack unit: {ex.Message}");
                return false;
            }
        }

        public static bool TrySpawnTornPageToInventory(
            NotebookPageContent detachedPage,
            StationerySaveManager saveManager,
            out string statusMessage)
        {
            bool ru = Patches.InventoryNotebookPatches.IsRussianLanguage();
            try
            {
                PlayerManager? pm = GameManager.GetPlayerManagerComponent();
                if (pm == null)
                {
                    statusMessage = NotebookLocalization.PlayerUnavailableStatus(ru);
                    return false;
                }

                GearItem? spawned = InstantiateGearInInventorySafe(pm, GearNames.TornPage, units: 1);

                if (spawned == null)
                {
                    statusMessage = NotebookLocalization.FailedToAddTornPageStatus(ru);
                    PlayGuiError();
                    return false;
                }

                string tornGuid = GetOrAssignPersistentItemGuid(spawned);
                saveManager.BindTornPageInstance(tornGuid, spawned.m_InstanceID, detachedPage);
                PlayUiSound("Play_SndInvPaper");
                statusMessage = NotebookLocalization.PageTornSuccessStatus(ru);
                return true;
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"[{BuildInfo.Name}] Failed to instantiate torn page: {ex.Message}");
                statusMessage = NotebookLocalization.TearPageErrorStatus(ru);
                return false;
            }
        }

        /// <summary>
        /// Version-tolerant helper that instantiates a gear item in player inventory across both TLD 2.25
        /// and TLD Unity 6 without referencing removed <c>GearItem.LoadGearItemPrefab</c> tokens.
        /// </summary>
        public static GearItem? InstantiateGearInInventorySafe(PlayerManager pm, string gearName, int units = 1)
        {
            int count = Math.Max(1, units);

            // 1. Prefer (string, int, float, InventoryInstantiateFlags) overload present in TLD Unity 6
            MethodInfo[] methods = typeof(PlayerManager)
                .GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .Where(static m => m.Name == nameof(PlayerManager.InstantiateItemInPlayerInventory))
                .ToArray();

            foreach (MethodInfo m in methods)
            {
                ParameterInfo[] ps = m.GetParameters();
                if (ps.Length >= 2 && ps[0].ParameterType == typeof(string) && ps[1].ParameterType == typeof(int))
                {
                    object?[] args = BuildInstantiateArgs(ps, gearName, count);
                    if (m.Invoke(pm, args) is GearItem direct)
                    {
                        return direct;
                    }
                }
            }

            // 2. Universal fallback across TLD 2.25 and Unity 6: GearItem.InstantiateGearItem + AddItemToPlayerInventory
            GearItem? lastAdded = null;
            for (int i = 0; i < count; i++)
            {
                GearItem? created = GearItem.InstantiateGearItem(gearName);
                if (created == null)
                {
                    break;
                }

                GearItem? added = pm.AddItemToPlayerInventory(created, trackItemLooted: false, enableNotificationFlag: true);
                lastAdded = added ?? created;
            }

            return lastAdded;
        }

        private static object?[] BuildInstantiateArgs(ParameterInfo[] parameters, object firstArg, int units)
        {
            var args = new object?[parameters.Length];
            args[0] = firstArg;
            for (int i = 1; i < parameters.Length; i++)
            {
                Type pt = parameters[i].ParameterType;
                if (pt == typeof(int))
                {
                    args[i] = units;
                }
                else if (pt == typeof(float))
                {
                    args[i] = 1.0f;
                }
                else if (pt == typeof(bool))
                {
                    args[i] = false;
                }
                else if (pt.IsEnum)
                {
                    args[i] = Enum.ToObject(pt, 0);
                }
                else
                {
                    args[i] = parameters[i].HasDefaultValue ? parameters[i].DefaultValue : null;
                }
            }
            return args;
        }

        public static string GetFriendlyToolLabel(string gearName, bool isRussian = true) =>
            NotebookLocalization.FriendlyToolLabel(gearName, isRussian);

        public static int GetCurrentSurvivalDayNumber()
        {
            try
            {
                TimeOfDay? tod = GameManager.GetTimeOfDayComponent();
                if (tod != null)
                {
                    return Math.Max(1, tod.GetDayNumber());
                }
            }
            catch
            {
                // Fallback to Day 1 outside active sandbox
            }

            return 1;
        }

        public static void GetCurrentSurvivalDayAndLocation(
            out int dayNumber,
            out string locationName,
            out string fallbackRegionName)
        {
            dayNumber = GetCurrentSurvivalDayNumber();
            locationName = string.Empty;
            fallbackRegionName = string.Empty;

            try
            {
                string? activeScene = GameManager.m_ActiveScene;
                if (string.IsNullOrWhiteSpace(activeScene))
                {
                    return;
                }

                try
                {
                    string? sceneDisplay = InterfaceManager.GetNameForScene(activeScene);
                    locationName = NotebookLocalization.CleanResolvedLocationName(sceneDisplay, activeScene);
                }
                catch
                {
                    // Ignore missing scene mapping entry
                }

                try
                {
                    string? regionKey = InterfaceManager.GetRegionForScene(activeScene);
                    if (!string.IsNullOrWhiteSpace(regionKey))
                    {
                        string? regionDisplay = InterfaceManager.GetNameForScene(regionKey);
                        fallbackRegionName = NotebookLocalization.CleanResolvedLocationName(regionDisplay, regionKey);

                        if (string.IsNullOrEmpty(fallbackRegionName))
                        {
                            string? localizedDirect = Localization.Get(regionKey);
                            fallbackRegionName = NotebookLocalization.CleanResolvedLocationName(localizedDirect, regionKey);
                        }

                        if (string.IsNullOrEmpty(fallbackRegionName) &&
                            !regionKey.StartsWith("GAMEPLAY_", StringComparison.OrdinalIgnoreCase))
                        {
                            string locKey = "GAMEPLAY_" + regionKey;
                            string? localizedPrefixed = Localization.Get(locKey);
                            fallbackRegionName = NotebookLocalization.CleanResolvedLocationName(localizedPrefixed, locKey);
                        }
                    }
                }
                catch
                {
                    // Ignore missing parent region mapping
                }

                if (string.IsNullOrEmpty(locationName) && !string.IsNullOrEmpty(fallbackRegionName))
                {
                    locationName = fallbackRegionName;
                }
            }
            catch
            {
                // Safe no-op if active scene state is unavailable
            }
        }

        public static void PlayNotebookOpenSound() => PlayUiSound("Play_GUIJournalOpen");

        public static void PlayNotebookCloseSound() => PlayUiSound("Play_GUIJournalClose");

        public static void PlayPaperTurnSound() => PlayUiSound("Play_MapPageFlip");

        public static uint StartPaperTearLoop()
        {
            uint id = PlayPlayerActionSound("Play_HarvestingPaper");
            return id != 0 ? id : PlayPlayerActionSound("Play_PaperRustle");
        }

        public static uint StartSewingLoop() => PlayPlayerActionSound("Play_RepairingCloth");

        public static void StopAudioLoop(ref uint audioId, int fadeOutMs = 120)
        {
            if (audioId == 0)
            {
                return;
            }

            try
            {
                uint id = audioId;
                GameAudioManager.StopPlayingID(ref id, fadeOutMs);
            }
            catch
            {
                // Ignore if sound already ended
            }
            finally
            {
                audioId = 0;
            }
        }

        public static void PlayGuiClick()
        {
            try
            {
                GameAudioManager.PlayGUIButtonClick();
            }
            catch
            {
                // Safe no-op outside active audio scene
            }
        }

        public static void PlayGuiError()
        {
            try
            {
                GameAudioManager.PlayGUIError();
            }
            catch
            {
                // Safe no-op outside active audio scene
            }
        }

        private static uint PlayUiSound(string eventName)
        {
            try
            {
                GameObject? emitter = InterfaceManager.GetSoundEmitter() ?? GameManager.GetPlayerObject();
                if (emitter != null)
                {
                    return GameAudioManager.PlaySound(eventName, emitter);
                }
            }
            catch
            {
                // Ignore missing Wwise event or inactive emitter
            }

            return 0;
        }

        /// <summary>
        /// Posts 3D-attenuated action loops (such as <c>Play_HarvestingPaper</c> and <c>Play_RepairingCloth</c>)
        /// directly onto <see cref="GameManager.GetPlayerObject"/> at the active <c>AkAudioListener</c> position,
        /// rather than <see cref="InterfaceManager.GetSoundEmitter"/> at world origin <c>(0, 0, 0)</c> where 3D
        /// distance attenuation would silence them.
        /// </summary>
        private static uint PlayPlayerActionSound(string eventName)
        {
            try
            {
                GameObject? playerEmitter = GameManager.GetPlayerObject() ?? InterfaceManager.GetSoundEmitter();
                if (playerEmitter != null)
                {
                    return GameAudioManager.PlaySound(eventName, playerEmitter);
                }
            }
            catch
            {
                // Ignore missing Wwise event or inactive player object
            }

            return 0;
        }
    }
}
