using StationeryPack.Settings;

namespace StationeryPack.Core
{
    /// <summary>
    /// Lightweight snapshot of a writing or erasing item present in the player's inventory.
    /// </summary>
    public readonly record struct InventoryToolItem(
        string GearName,
        int InstanceId,
        float ConditionPercent)
    {
        public bool IsUsable => ConditionPercent > 0.01f;
    }

    /// <summary>
    /// Outcome of evaluating an erase request against the current <see cref="StationeryMode"/> and player inventory.
    /// </summary>
    public readonly record struct ErasePermission(
        bool CanErasePencil,
        bool CanErasePen,
        bool RequiresInventoryItem,
        int UsedToolInstanceId,
        string UsedToolGearName,
        float ConditionCostOnPencil,
        float ConditionCostOnPen,
        bool LeavesPaperScuffOnPen)
    {
        public bool CanEraseAnything => CanErasePencil || CanErasePen;
    }

    /// <summary>
    /// Configurable durability wear rates for writing instruments and erasers (populated from ModSettings or factory defaults).
    /// </summary>
    public readonly record struct WritingWearProfile(
        float SinglePenWriteWearPercent,
        float MultiPenWriteWearPercent,
        float PencilWriteWearPercent,
        float DualEraserPencilWearPercent,
        float BuiltInEraserPencilWearPercent,
        float SandEraserPencilWearPercent,
        float SandEraserPenInkWearPercent)
    {
        /// <summary>Factory default writing and erasing durability costs (including 1% eraser wear per 6 pencil characters).</summary>
        public static WritingWearProfile Default { get; } = new(
            SinglePenWriteWearPercent: WritingToolResolver.SinglePenWriteWearPercent,
            MultiPenWriteWearPercent: WritingToolResolver.MultiPenWriteWearPercent,
            PencilWriteWearPercent: WritingToolResolver.PencilWriteWearPercent,
            DualEraserPencilWearPercent: WritingToolResolver.DualEraserPencilWearPercent,
            BuiltInEraserPencilWearPercent: WritingToolResolver.BuiltInPencilEraserWearPercent,
            SandEraserPencilWearPercent: WritingToolResolver.SandEraserPencilWearPercent,
            SandEraserPenInkWearPercent: WritingToolResolver.SandEraserPenInkWearPercent);

        /// <summary>
        /// Builds a clamped runtime wear profile from the active <see cref="Settings.Settings"/> instance.
        /// </summary>
        public static WritingWearProfile FromSettings(Settings.Settings? settings)
        {
            if (settings == null)
            {
                return Default;
            }

            return new WritingWearProfile(
                SinglePenWriteWearPercent: Math.Clamp(settings.singlePenWriteWearPercent, 0.01f, 10f),
                MultiPenWriteWearPercent: Math.Clamp(settings.multiPenWriteWearPercent, 0.01f, 10f),
                PencilWriteWearPercent: Math.Clamp(settings.pencilWriteWearPercent, 0.01f, 10f),
                DualEraserPencilWearPercent: WritingToolResolver.ComputeEraserWearPerCharacter(settings.dualEraserCharsPerPercent),
                BuiltInEraserPencilWearPercent: WritingToolResolver.ComputeEraserWearPerCharacter(settings.builtInEraserCharsPerPercent),
                SandEraserPencilWearPercent: WritingToolResolver.ComputeEraserWearPerCharacter(settings.sandEraserPencilCharsPerPercent),
                SandEraserPenInkWearPercent: Math.Clamp(settings.sandEraserPenWearPercent, 0.1f, 50f));
        }
    }

    /// <summary>
    /// Resolves available writing tools, active ink colors (including 4-in-1 multicolor switching),
    /// and Realistic vs Simplified erasing rules and durability wear costs.
    /// </summary>
    public static class WritingToolResolver
    {
        public const float SinglePenWriteWearPercent = 0.20f;
        public const float MultiPenWriteWearPercent = 0.30f;
        public const float PencilWriteWearPercent = 0.20f;

        /// <summary>Default number of erased pencil characters per 1% eraser condition loss.</summary>
        public const float DefaultEraserCharsPerPercent = 24.0f;

        public const float DualEraserPencilWearPercent = 1.0f / DefaultEraserCharsPerPercent;
        public const float SandEraserPencilWearPercent = 1.0f / DefaultEraserCharsPerPercent;
        public const float BuiltInPencilEraserWearPercent = 1.0f / DefaultEraserCharsPerPercent;

        /// <summary>
        /// High wear cost when abrasive grit eraser scrapes permanent ballpoint pen ink in Realistic mode.
        /// </summary>
        public const float SandEraserPenInkWearPercent = 4.50f;

        /// <summary>
        /// Normalized page stroke length (~11 px on a ~780 px page) equivalent to erasing one typed character,
        /// so erasing drawn lines consumes eraser durability at the same rate as erasing text of matching width.
        /// </summary>
        public const float NormalizedStrokeLengthPerCharacter = 0.014f;

        /// <summary>
        /// Converts a configured durability setting (characters erased per 1% condition loss) into per-character wear percentage.
        /// </summary>
        public static float ComputeEraserWearPerCharacter(float charsPerPercent) =>
            1.0f / Math.Clamp(charsPerPercent, 1.0f, 100.0f);

        /// <summary>
        /// Converts thickness-weighted normalized stroke length into character-equivalent erase units.
        /// </summary>
        public static float ConvertStrokeLengthToCharacterUnits(float weightedNormalizedLength) =>
            weightedNormalizedLength <= 0f
                ? 0f
                : weightedNormalizedLength / NormalizedStrokeLengthPerCharacter;

        /// <summary>
        /// Computes total eraser condition wear (%) for an erase action combining erased text characters
        /// and erased freehand/straight stroke lengths.
        /// </summary>
        public static float ComputeEraseWearPercent(
            in ErasePermission permission,
            int erasedPencilChars,
            float erasedPencilStrokeWeightedLength,
            int erasedPenChars,
            float erasedPenStrokeWeightedLength)
        {
            if (!permission.RequiresInventoryItem || permission.UsedToolInstanceId == 0)
            {
                return 0f;
            }

            float totalWear = 0f;

            float pencilStrokeUnits = ConvertStrokeLengthToCharacterUnits(erasedPencilStrokeWeightedLength);
            if (erasedPencilStrokeWeightedLength > 0f && pencilStrokeUnits < 1f)
            {
                pencilStrokeUnits = 1f;
            }

            float totalPencilUnits = Math.Max(0, erasedPencilChars) + pencilStrokeUnits;
            if (totalPencilUnits > 0f)
            {
                totalWear += totalPencilUnits * permission.ConditionCostOnPencil;
            }

            float penStrokeUnits = ConvertStrokeLengthToCharacterUnits(erasedPenStrokeWeightedLength);
            float totalPenUnits = Math.Max(0, erasedPenChars) + penStrokeUnits;
            if (totalPenUnits > 0f)
            {
                // Charge 1 abrasive scrape tick for up to 3 char-equivalents, scaling linearly for longer pen strokes
                float penTicks = totalPenUnits <= 3f ? 1f : totalPenUnits / 3f;
                totalWear += penTicks * permission.ConditionCostOnPen;
            }

            return totalWear;
        }

        private static readonly InkColor[] MultiPenColors =
        {
            InkColor.Black,
            InkColor.Blue,
            InkColor.Red,
            InkColor.Green
        };

        /// <summary>
        /// Returns all ink colors selectable for the given writing instrument prefab name.
        /// </summary>
        public static IReadOnlyList<InkColor> GetSupportedInkColors(string? gearName)
        {
            if (GearNames.IsMulticolorPen(gearName))
            {
                return MultiPenColors;
            }

            if (GearNames.TryGetDefaultInkColor(gearName, out InkColor single))
            {
                return new[] { single };
            }

            return Array.Empty<InkColor>();
        }

        /// <summary>
        /// Filters usable writing instruments (<c>HP &gt; 0%</c>) from an inventory snapshot.
        /// </summary>
        public static List<InventoryToolItem> GetUsableWritingTools(IEnumerable<InventoryToolItem> inventory)
        {
            var result = new List<InventoryToolItem>();
            foreach (InventoryToolItem item in inventory)
            {
                if (item.IsUsable && GearNames.IsWritingInstrument(item.GearName))
                {
                    result.Add(item);
                }
            }
            return result;
        }

        /// <summary>
        /// Computes durability wear for one writing/drawing commit with the selected tool using factory defaults.
        /// </summary>
        public static float GetWriteWearPercent(string? gearName) =>
            GetWriteWearPercent(gearName, WritingWearProfile.Default);

        /// <summary>
        /// Computes durability wear for one writing/drawing commit using the provided <see cref="WritingWearProfile"/>.
        /// </summary>
        public static float GetWriteWearPercent(string? gearName, in WritingWearProfile wearProfile)
        {
            if (GearNames.IsMulticolorPen(gearName))
            {
                return wearProfile.MultiPenWriteWearPercent;
            }
            if (GearNames.IsPen(gearName))
            {
                return wearProfile.SinglePenWriteWearPercent;
            }
            if (GearNames.IsPencil(gearName))
            {
                return wearProfile.PencilWriteWearPercent;
            }
            return 0f;
        }

        /// <summary>
        /// Determines erase permissions and default durability wear costs for the current mode and inventory.
        /// </summary>
        public static ErasePermission ResolveErasePermission(
            StationeryMode mode,
            bool allowErasingPenInSimplified,
            IEnumerable<InventoryToolItem> inventory,
            int preferredEraserInstanceId = 0) =>
            ResolveErasePermission(
                mode,
                allowErasingPenInSimplified,
                inventory,
                preferredEraserInstanceId,
                WritingWearProfile.Default);

        /// <summary>
        /// Determines whether the player can erase graphite pencil and/or ballpoint pen ink, which tool is consumed,
        /// how much durability is spent (from <paramref name="wearProfile"/>), and whether paper scuffing occurs.
        /// </summary>
        public static ErasePermission ResolveErasePermission(
            StationeryMode mode,
            bool allowErasingPenInSimplified,
            IEnumerable<InventoryToolItem> inventory,
            int preferredEraserInstanceId,
            in WritingWearProfile wearProfile)
        {
            if (mode == StationeryMode.Simplified)
            {
                return new ErasePermission(
                    CanErasePencil: true,
                    CanErasePen: allowErasingPenInSimplified,
                    RequiresInventoryItem: false,
                    UsedToolInstanceId: 0,
                    UsedToolGearName: string.Empty,
                    ConditionCostOnPencil: 0f,
                    ConditionCostOnPen: 0f,
                    LeavesPaperScuffOnPen: false);
            }

            // Realistic mode: inspect usable erasers in inventory (honoring explicit user tool choice if valid)
            var usableErasers = inventory
                .Where(static i => i.IsUsable && GearNames.IsAnyEraserTool(i.GearName))
                .ToList();

            if (usableErasers.Count == 0)
            {
                return default;
            }

            InventoryToolItem chosen = default;
            if (preferredEraserInstanceId != 0)
            {
                chosen = usableErasers.FirstOrDefault(i => i.InstanceId == preferredEraserInstanceId);
            }

            if (string.IsNullOrEmpty(chosen.GearName))
            {
                // Prefer Dual Eraser -> Pencil with Eraser -> Sand Eraser by default so Sand Eraser isn't wasted accidentally,
                // unless Sand Eraser is the only eraser or explicitly chosen in the UI toolbar.
                chosen = usableErasers
                    .OrderBy(static i => PriorityOfDefaultEraser(i.GearName))
                    .ThenByDescending(static i => i.ConditionPercent)
                    .First();
            }

            if (GearNames.IsAbrasiveSandEraser(chosen.GearName))
            {
                return new ErasePermission(
                    CanErasePencil: true,
                    CanErasePen: true,
                    RequiresInventoryItem: true,
                    UsedToolInstanceId: chosen.InstanceId,
                    UsedToolGearName: GearNames.Normalize(chosen.GearName),
                    ConditionCostOnPencil: wearProfile.SandEraserPencilWearPercent,
                    ConditionCostOnPen: wearProfile.SandEraserPenInkWearPercent,
                    LeavesPaperScuffOnPen: true);
            }

            float pencilWear = GearNames.HasBuiltInEraser(chosen.GearName)
                ? wearProfile.BuiltInEraserPencilWearPercent
                : wearProfile.DualEraserPencilWearPercent;

            return new ErasePermission(
                CanErasePencil: true,
                CanErasePen: false,
                RequiresInventoryItem: true,
                UsedToolInstanceId: chosen.InstanceId,
                UsedToolGearName: GearNames.Normalize(chosen.GearName),
                ConditionCostOnPencil: pencilWear,
                ConditionCostOnPen: 0f,
                LeavesPaperScuffOnPen: false);
        }

        private static int PriorityOfDefaultEraser(string gearName)
        {
            if (GearNames.EqualsGear(gearName, GearNames.EraserDual))
            {
                return 0;
            }
            if (GearNames.HasBuiltInEraser(gearName))
            {
                return 1;
            }
            return 2; // EraserSand
        }
    }
}
