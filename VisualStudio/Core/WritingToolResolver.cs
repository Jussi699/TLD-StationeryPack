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
    /// Resolves available writing tools, active ink colors (including 4-in-1 multicolor switching),
    /// and Realistic vs Simplified erasing rules and durability wear costs.
    /// </summary>
    public static class WritingToolResolver
    {
        public const float SinglePenWriteWearPercent = 0.20f;
        public const float MultiPenWriteWearPercent = 0.30f;
        public const float PencilWriteWearPercent = 0.20f;

        public const float DualEraserPencilWearPercent = 0.50f;
        public const float SandEraserPencilWearPercent = 0.40f;
        public const float BuiltInPencilEraserWearPercent = 0.50f;

        /// <summary>
        /// High wear cost when abrasive grit eraser scrapes permanent ballpoint pen ink in Realistic mode.
        /// </summary>
        public const float SandEraserPenInkWearPercent = 4.50f;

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
        /// Computes durability wear for one writing/drawing commit with the selected tool.
        /// </summary>
        public static float GetWriteWearPercent(string? gearName)
        {
            if (GearNames.IsMulticolorPen(gearName))
            {
                return MultiPenWriteWearPercent;
            }
            if (GearNames.IsPen(gearName))
            {
                return SinglePenWriteWearPercent;
            }
            if (GearNames.IsPencil(gearName))
            {
                return PencilWriteWearPercent;
            }
            return 0f;
        }

        /// <summary>
        /// Determines whether the player can erase graphite pencil and/or ballpoint pen ink, which tool is consumed,
        /// how much durability is spent, and whether paper scuffing occurs.
        /// </summary>
        public static ErasePermission ResolveErasePermission(
            StationeryMode mode,
            bool allowErasingPenInSimplified,
            IEnumerable<InventoryToolItem> inventory,
            int preferredEraserInstanceId = 0)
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
                    ConditionCostOnPencil: SandEraserPencilWearPercent,
                    ConditionCostOnPen: SandEraserPenInkWearPercent,
                    LeavesPaperScuffOnPen: true);
            }

            float pencilWear = GearNames.HasBuiltInEraser(chosen.GearName)
                ? BuiltInPencilEraserWearPercent
                : DualEraserPencilWearPercent;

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
