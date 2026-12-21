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

        public static bool TrySewExtraPaperStack(NotebookDocument document, out string statusMessage)
        {
            if (!document.CanAddPaperStack(out _))
            {
                statusMessage = "В блокноте уже максимум страниц (60).";
                PlayGuiError();
                return false;
            }

            try
            {
                Inventory? inv = GameManager.GetInventoryComponent();
                if (inv?.m_Items == null)
                {
                    statusMessage = "Инвентарь недоступен.";
                    return false;
                }

                GearItem? paperStack = null;
                GearItem? sewingKit = null;
                GearItem? scissors = null;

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

                if (paperStack == null || sewingKit == null)
                {
                    statusMessage = "Нужны Стопка бумаги и Набор для шитья.";
                    PlayGuiError();
                    return false;
                }

                if (!document.TryAddPaperStack(out int addedPages))
                {
                    statusMessage = "Достигнут предел 60 страниц.";
                    return false;
                }

                inv.DestroyGear(paperStack);

                float sewingMaxHp = sewingKit.GearItemData != null && sewingKit.GearItemData.m_MaxHP > 0f
                    ? sewingKit.GearItemData.m_MaxHP
                    : 100f;
                sewingKit.Degrade(0.05f * sewingMaxHp);

                int minutes = 20;
                if (scissors != null)
                {
                    minutes = ScissorsLogic.ComputeAcceleratedMinutes(20, Settings.Settings.Instance.scissorsSpeedBonusPercent, 5);
                    float scMaxHp = scissors.GearItemData != null && scissors.GearItemData.m_MaxHP > 0f
                        ? scissors.GearItemData.m_MaxHP
                        : 100f;
                    scissors.Degrade((ScissorsLogic.CardboardOrPaperWearPercent / 100f) * scMaxHp);
                }

                TimeOfDay? tod = GameManager.GetTimeOfDayComponent();
                tod?.Accelerate(0.35f, minutes / 60f, doFadeToBlack: false);

                PlayUiSound("Play_SndInvPaper");
                statusMessage = $"Подшито +{addedPages} стр. (всего {document.PageCount} / {NotebookDocument.MaxPageCount}).";
                return true;
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"[{BuildInfo.Name}] Failed to sew paper stack: {ex.Message}");
                statusMessage = "Ошибка при подшивке страниц.";
                return false;
            }
        }

        public static bool TrySpawnTornPageToInventory(
            NotebookPageContent detachedPage,
            StationerySaveManager saveManager,
            out string statusMessage)
        {
            try
            {
                PlayerManager? pm = GameManager.GetPlayerManagerComponent();
                if (pm == null)
                {
                    statusMessage = "Игрок недоступен.";
                    return false;
                }

                GearItem? spawned = InstantiateGearInInventorySafe(pm, GearNames.TornPage, units: 1);

                if (spawned == null)
                {
                    statusMessage = "Не удалось добавить вырванный лист в инвентарь.";
                    PlayGuiError();
                    return false;
                }

                string tornGuid = GetOrAssignPersistentItemGuid(spawned);
                saveManager.BindTornPageInstance(tornGuid, spawned.m_InstanceID, detachedPage);
                PlayUiSound("Play_SndInvPaper");
                statusMessage = "Страница вырвана и убрана в инвентарь.";
                return true;
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"[{BuildInfo.Name}] Failed to instantiate torn page: {ex.Message}");
                statusMessage = "Ошибка при вырывании страницы.";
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

        public static string GetFriendlyToolLabel(string gearName)
        {
            string n = GearNames.Normalize(gearName);
            if (GearNames.EqualsGear(n, GearNames.PenBlue)) return "Синяя ручка";
            if (GearNames.EqualsGear(n, GearNames.PenRed)) return "Красная ручка";
            if (GearNames.EqualsGear(n, GearNames.PenBlack)) return "Чёрная ручка";
            if (GearNames.EqualsGear(n, GearNames.PenGreen)) return "Зелёная ручка";
            if (GearNames.EqualsGear(n, GearNames.PenMulti)) return "4-цветная";
            if (GearNames.EqualsGear(n, GearNames.PencilEraser)) return "Карандаш+ластик";
            if (GearNames.EqualsGear(n, GearNames.Pencil)) return "Карандаш";
            if (GearNames.EqualsGear(n, GearNames.EraserDual)) return "Ластик";
            if (GearNames.EqualsGear(n, GearNames.EraserSand)) return "Песчаный ластик";
            return n;
        }

        public static void PlayNotebookOpenSound() => PlayUiSound("Play_GUIJournalOpen");

        public static void PlayNotebookCloseSound() => PlayUiSound("Play_GUIJournalClose");

        public static void PlayPaperTurnSound() => PlayUiSound("Play_MapPageFlip");

        public static uint StartPaperTearLoop() => PlayUiSound("Play_HarvestingPaper");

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
    }
}
