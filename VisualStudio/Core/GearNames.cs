using StationeryPack.Settings;

namespace StationeryPack.Core
{
    /// <summary>
    /// Canonical prefab names and fast classification helpers for StationeryPack and related vanilla gear items.
    /// </summary>
    public static class GearNames
    {
        /// <summary>Blue ballpoint pen prefab name.</summary>
        public const string PenBlue = "GEAR_PenBlue";

        /// <summary>Red ballpoint pen prefab name.</summary>
        public const string PenRed = "GEAR_PenRed";

        /// <summary>Black ballpoint pen prefab name.</summary>
        public const string PenBlack = "GEAR_PenBlack";

        /// <summary>Green ballpoint pen prefab name.</summary>
        public const string PenGreen = "GEAR_PenGreen";

        /// <summary>Four-color retractable ballpoint pen prefab name.</summary>
        public const string PenMulti = "GEAR_PenMulti";

        /// <summary>Wooden graphite pencil with a built-in rubber eraser.</summary>
        public const string PencilEraser = "GEAR_PencilEraser";

        /// <summary>Wooden graphite pencil without an eraser tip.</summary>
        public const string Pencil = "GEAR_Pencil";

        /// <summary>Classic pink-and-blue rubber eraser.</summary>
        public const string EraserDual = "GEAR_EraserDual";

        /// <summary>Abrasive sand-grit eraser capable of scraping pen ink in Realistic mode.</summary>
        public const string EraserSand = "GEAR_EraserSand";

        /// <summary>Crafted cured-leather survival notebook.</summary>
        public const string Notebook = "GEAR_Notebook";

        /// <summary>Single sheet torn out from a survival notebook.</summary>
        public const string TornPage = "GEAR_TornPage";

        /// <summary>Household steel scissors.</summary>
        public const string Scissors = "GEAR_Scissors";

        /// <summary>Single disassembled scissor blade half.</summary>
        public const string ScissorBlade = "GEAR_ScissorBlade";

        /// <summary>Improvised knife crafted from two scissor blades and cloth.</summary>
        public const string ScissorKnife = "GEAR_ScissorKnife";

        /// <summary>Vanilla cured leather prefab name.</summary>
        public const string VanillaLeatherDried = "GEAR_LeatherDried";

        /// <summary>Vanilla stack of papers prefab name.</summary>
        public const string VanillaPaperStack = "GEAR_PaperStack";

        /// <summary>Vanilla sewing kit prefab name.</summary>
        public const string VanillaSewingKit = "GEAR_SewingKit";

        /// <summary>Vanilla fishing tackle prefab name.</summary>
        public const string VanillaHookAndLine = "GEAR_HookAndLine";

        /// <summary>Vanilla cloth prefab name.</summary>
        public const string VanillaCloth = "GEAR_Cloth";

        /// <summary>Vanilla bandage prefab name.</summary>
        public const string VanillaHeavyBandage = "GEAR_HeavyBandage";

        /// <summary>Vanilla charcoal prefab name.</summary>
        public const string VanillaCharcoal = "GEAR_Charcoal";

        /// <summary>Vanilla whetstone prefab name.</summary>
        public const string VanillaSharpeningStone = "GEAR_SharpeningStone";

        /// <summary>
        /// Strips Unity "(Clone)" suffixes and surrounding whitespace from an instantiated gear object name.
        /// </summary>
        public static string Normalize(string? rawName)
        {
            if (string.IsNullOrWhiteSpace(rawName))
            {
                return string.Empty;
            }

            ReadOnlySpan<char> span = rawName.AsSpan().Trim();
            const string cloneSuffix = "(Clone)";
            if (span.EndsWith(cloneSuffix.AsSpan(), StringComparison.OrdinalIgnoreCase))
            {
                span = span[..^cloneSuffix.Length].TrimEnd();
            }

            return span.ToString();
        }

        public static bool EqualsGear(string? rawName, string expectedGearName)
        {
            string normalized = Normalize(rawName);
            return string.Equals(normalized, expectedGearName, StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsPen(string? rawName)
        {
            string n = Normalize(rawName);
            return string.Equals(n, PenBlue, StringComparison.OrdinalIgnoreCase)
                || string.Equals(n, PenRed, StringComparison.OrdinalIgnoreCase)
                || string.Equals(n, PenBlack, StringComparison.OrdinalIgnoreCase)
                || string.Equals(n, PenGreen, StringComparison.OrdinalIgnoreCase)
                || string.Equals(n, PenMulti, StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsMulticolorPen(string? rawName) => EqualsGear(rawName, PenMulti);

        public static bool IsPencil(string? rawName)
        {
            string n = Normalize(rawName);
            return string.Equals(n, Pencil, StringComparison.OrdinalIgnoreCase)
                || string.Equals(n, PencilEraser, StringComparison.OrdinalIgnoreCase);
        }

        public static bool HasBuiltInEraser(string? rawName) => EqualsGear(rawName, PencilEraser);

        public static bool IsStandaloneEraser(string? rawName)
        {
            string n = Normalize(rawName);
            return string.Equals(n, EraserDual, StringComparison.OrdinalIgnoreCase)
                || string.Equals(n, EraserSand, StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsAnyEraserTool(string? rawName) =>
            IsStandaloneEraser(rawName) || HasBuiltInEraser(rawName);

        public static bool IsAbrasiveSandEraser(string? rawName) => EqualsGear(rawName, EraserSand);

        public static bool IsWritingInstrument(string? rawName) => IsPen(rawName) || IsPencil(rawName);

        public static bool IsNotebook(string? rawName) => EqualsGear(rawName, Notebook);

        public static bool IsTornPage(string? rawName) => EqualsGear(rawName, TornPage);

        public static bool IsScissors(string? rawName) => EqualsGear(rawName, Scissors);

        public static bool IsScissorKnife(string? rawName) => EqualsGear(rawName, ScissorKnife);

        /// <summary>
        /// Resolves the primary ink color produced by a writing instrument.
        /// </summary>
        public static bool TryGetDefaultInkColor(string? rawName, out InkColor color)
        {
            string n = Normalize(rawName);
            if (string.Equals(n, PenBlue, StringComparison.OrdinalIgnoreCase))
            {
                color = InkColor.Blue;
                return true;
            }
            if (string.Equals(n, PenRed, StringComparison.OrdinalIgnoreCase))
            {
                color = InkColor.Red;
                return true;
            }
            if (string.Equals(n, PenBlack, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(n, PenMulti, StringComparison.OrdinalIgnoreCase))
            {
                color = InkColor.Black;
                return true;
            }
            if (string.Equals(n, PenGreen, StringComparison.OrdinalIgnoreCase))
            {
                color = InkColor.Green;
                return true;
            }
            if (string.Equals(n, Pencil, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(n, PencilEraser, StringComparison.OrdinalIgnoreCase))
            {
                color = InkColor.Graphite;
                return true;
            }

            color = InkColor.Graphite;
            return false;
        }
    }
}
