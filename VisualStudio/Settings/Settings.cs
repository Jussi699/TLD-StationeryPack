namespace StationeryPack.Settings
{
    /// <summary>
    /// Controls item requirements for erasing and writing inside the notebook.
    /// </summary>
    public enum StationeryMode
    {
        /// <summary>Erasing pencil requires an eraser; pen ink requires cross-out, page tear, or abrasive grit eraser.</summary>
        Realistic = 0,

        /// <summary>Allows erasing inside the notebook freely without requiring an eraser item.</summary>
        Simplified = 1
    }

    /// <summary>
    /// Controls bandage output bonus when crafting bandages with scissors in inventory.
    /// </summary>
    public enum ScissorsBandageMode
    {
        /// <summary>Faster crafting and yields 3 bandages per 1 cloth instead of 2.</summary>
        ThreeBandagesAndFast = 0,

        /// <summary>Faster crafting only while keeping the vanilla 2 bandages yield.</summary>
        TwoBandagesFastOnly = 1
    }

    /// <summary>
    /// Trigger choice rendered inside ModSettings to restore all StationeryPack settings to defaults.
    /// </summary>
    public enum ResetSettingsAction
    {
        /// <summary>Idle state (no reset triggered).</summary>
        Off = 0,

        /// <summary>Immediately restores all fields to defaults and snaps back to <see cref="Off"/>.</summary>
        ResetNow = 1
    }

#pragma warning disable CS1591
    /// <summary>
    /// In-game ModSettings configuration for StationeryPack with change-diff synchronization in <see cref="OnConfirm"/>
    /// and an instant reset-to-defaults trigger in <see cref="OnChange"/>.
    /// </summary>
    public sealed class Settings : JsonModSettings
    {
        internal const StationeryMode DefaultStationeryMode = StationeryMode.Realistic;
        internal const bool DefaultAllowErasingPenInSimplified = true;
        internal const bool DefaultAllowPencilMapSurvey = true;
        internal const float DefaultPencilSurveyConditionLoss = 5f;
        internal const ScissorsBandageMode DefaultBandageBonusMode = ScissorsBandageMode.ThreeBandagesAndFast;
        internal const float DefaultScissorsSpeedBonusPercent = 40f;
        internal const KeyCode DefaultQuickOpenNotebookKey = KeyCode.N;
        internal const float DefaultNotebookFontSize = 18f;
        internal const float DefaultDualEraserCharsPerPercent = 24f;
        internal const float DefaultBuiltInEraserCharsPerPercent = 24f;
        internal const float DefaultSandEraserPencilCharsPerPercent = 24f;
        internal const float DefaultSandEraserPenWearPercent = 4.5f;
        internal const float DefaultSinglePenWriteWearPercent = 0.20f;
        internal const float DefaultMultiPenWriteWearPercent = 0.30f;
        internal const float DefaultPencilWriteWearPercent = 0.20f;
        internal const float DefaultScissorsClothWearPercent = 1.0f;
        internal const float DefaultScissorsPaperWearPercent = 2.5f;
        internal const float DefaultScissorsLeatherWearPercent = 4.0f;
        internal const float DefaultScissorsCarcassWearPerHourPercent = 40f;
        internal const float DefaultScissorKnifeWearMultiplierPercent = 100f;
        internal const float DefaultPilgrimSpawn = 85f;
        internal const float DefaultVoyagerSpawn = 70f;
        internal const float DefaultStalkerSpawn = 50f;
        internal const float DefaultInterloperSpawn = 35f;

        internal static Settings Instance { get; } = new();

        [Section("Gameplay Mode")]

        [Name("Stationery Mode")]
        [Description("Realistic: erasing pencil requires a pencil-eraser or rubber eraser; regular erasers cannot erase pen ink (only abrasive sand eraser can scrape ink with high wear & paper scuff). Simplified: erase freely without needing an eraser item.")]
        [Choice("Realistic", "Simplified")]
        public StationeryMode stationeryMode = DefaultStationeryMode;

        [Name("Allow Erasing Pen Ink in Simplified Mode")]
        [Description("When enabled in Simplified mode, the eraser tool also erases ballpoint pen text and strokes cleanly without leaving marks.")]
        public bool allowErasingPenInSimplified = DefaultAllowErasingPenInSimplified;

        [Section("Map Survey (Pencil)")]

        [Name("Allow Pencil Map Survey")]
        [Description("Allows using any Wooden Pencil or Pencil with Eraser to survey the local map just like charcoal.")]
        public bool allowPencilMapSurvey = DefaultAllowPencilMapSurvey;

        [Name("Pencil Condition Loss Per Survey (%)")]
        [Description("Condition percentage consumed per map survey action (default 5% = 20 surveys per pencil).")]
        [Slider(1f, 25f, 25)]
        public float pencilSurveyConditionLoss = DefaultPencilSurveyConditionLoss;

        [Section("Scissors Balance")]

        [Name("Bandage Crafting Bonus")]
        [Description("Controls whether having Scissors in inventory yields 3 bandages from 1 cloth (plus faster crafting) or only speeds up crafting.")]
        [Choice("3 Bandages + Faster", "2 Bandages (Faster Only)")]
        public ScissorsBandageMode bandageBonusMode = DefaultBandageBonusMode;

        [Name("Cloth Harvest & Sewing Speed Bonus (%)")]
        [Description("Percentage time reduction when cutting cloth/clothing, sewing repairs, or crafting simple cloth/leather gear with Scissors.")]
        [Slider(20f, 60f, 41)]
        public float scissorsSpeedBonusPercent = DefaultScissorsSpeedBonusPercent;

        [Section("Notebook UI & Controls")]

        [Name("Quick Open Notebook Key")]
        [Description("Optional hotkey to open your survival notebook directly during gameplay. Set to None to open only from Inventory.")]
        public KeyCode quickOpenNotebookKey = DefaultQuickOpenNotebookKey;

        [Name("Default Notebook Font Size")]
        [Description("Text font size inside the notebook UI (14-28).")]
        [Slider(14f, 28f, 15)]
        public float notebookFontSize = DefaultNotebookFontSize;

        [Section("Writing & Eraser Wear")]

        [Name("Rubber Eraser Durability (Chars / 1%)")]
        [Description("Pencil characters erased per 1% condition loss on the Dual Rubber Eraser (default 24 = 1% wear per 24 characters).")]
        [Slider(1f, 60f, 60, NumberFormat = "{0:F0}")]
        public float dualEraserCharsPerPercent = DefaultDualEraserCharsPerPercent;

        [Name("Pencil Built-in Eraser (Chars / 1%)")]
        [Description("Pencil characters erased per 1% condition loss when erasing with a Pencil with Eraser (default 24 = 1% wear per 24 characters).")]
        [Slider(1f, 60f, 60, NumberFormat = "{0:F0}")]
        public float builtInEraserCharsPerPercent = DefaultBuiltInEraserCharsPerPercent;

        [Name("Sand Eraser on Pencil (Chars / 1%)")]
        [Description("Pencil characters erased per 1% condition loss on the Abrasive Sand Eraser (default 24 = 1% wear per 24 characters).")]
        [Slider(1f, 60f, 60, NumberFormat = "{0:F0}")]
        public float sandEraserPencilCharsPerPercent = DefaultSandEraserPencilCharsPerPercent;

        [Name("Sand Eraser on Pen Ink (% Wear)")]
        [Description("Condition percentage lost per scrape when removing permanent pen ink with the Abrasive Sand Eraser in Realistic mode (default 4.5%).")]
        [Slider(0.5f, 15.0f, 30, NumberFormat = "{0:F1}")]
        public float sandEraserPenWearPercent = DefaultSandEraserPenWearPercent;

        [Name("Ballpoint Pen Write Wear (%/40 Chars)")]
        [Description("Condition percentage lost per 40 written characters or freehand stroke for Blue, Red, Black, and Green pens (default 0.20%).")]
        [Slider(0.05f, 2.00f, 40, NumberFormat = "{0:F2}")]
        public float singlePenWriteWearPercent = DefaultSinglePenWriteWearPercent;

        [Name("4-Color Pen Write Wear (%/40 Chars)")]
        [Description("Condition percentage lost per 40 written characters or freehand stroke for the 4-Color Ballpoint Pen (default 0.30%).")]
        [Slider(0.05f, 2.00f, 40, NumberFormat = "{0:F2}")]
        public float multiPenWriteWearPercent = DefaultMultiPenWriteWearPercent;

        [Name("Pencil Write Wear (%/40 Chars)")]
        [Description("Condition percentage lost per 40 written characters or freehand stroke when writing in the notebook with a Pencil (default 0.20%).")]
        [Slider(0.05f, 2.00f, 40, NumberFormat = "{0:F2}")]
        public float pencilWriteWearPercent = DefaultPencilWriteWearPercent;

        [Section("Scissors & Knife Wear")]

        [Name("Scissors Wear on Cloth (%)")]
        [Description("Condition percentage lost per cloth/clothing harvest, breakdown, bandage cut, or cloth sewing repair (default 1.0%).")]
        [Slider(0.2f, 5.0f, 25, NumberFormat = "{0:F1}")]
        public float scissorsClothWearPercent = DefaultScissorsClothWearPercent;

        [Name("Scissors Wear on Paper/Books (%)")]
        [Description("Condition percentage lost per book harvest or notebook page sewing action with Scissors (default 2.5%).")]
        [Slider(0.5f, 10.0f, 20, NumberFormat = "{0:F1}")]
        public float scissorsPaperWearPercent = DefaultScissorsPaperWearPercent;

        [Name("Scissors Wear on Leather (%)")]
        [Description("Condition percentage lost per leather harvest, craft, or leather repair with Scissors (default 4.0%).")]
        [Slider(0.5f, 15.0f, 30, NumberFormat = "{0:F1}")]
        public float scissorsLeatherWearPercent = DefaultScissorsLeatherWearPercent;

        [Name("Scissors Carcass Harvest Wear (%/hr)")]
        [Description("Condition percentage lost per hour when attempting emergency carcass harvesting with Household Scissors (default 40%/hr).")]
        [Slider(10f, 100f, 19, NumberFormat = "{0:F0}")]
        public float scissorsCarcassWearPerHourPercent = DefaultScissorsCarcassWearPerHourPercent;

        [Name("Scissor Knife Wear Rate (%)")]
        [Description("Overall condition wear multiplier for the Improvised Scissor Knife across harvesting, crafting, breakdowns, ice fishing, and struggles (default 100%).")]
        [Slider(25f, 200f, 36, NumberFormat = "{0:F0}")]
        public float scissorKnifeWearMultiplierPercent = DefaultScissorKnifeWearMultiplierPercent;

        [Section("Spawn Rates")]

        [Name("Pilgrim Spawn Expectation (%)")]
        [Slider(0f, 100f, 101)]
        public float pilgrimSpawnExpectation = DefaultPilgrimSpawn;

        [Name("Voyager Spawn Expectation (%)")]
        [Slider(0f, 100f, 101)]
        public float voyagerSpawnExpectation = DefaultVoyagerSpawn;

        [Name("Stalker Spawn Expectation (%)")]
        [Slider(0f, 100f, 101)]
        public float stalkerSpawnExpectation = DefaultStalkerSpawn;

        [Name("Interloper Spawn Expectation (%)")]
        [Slider(0f, 100f, 101)]
        public float interloperSpawnExpectation = DefaultInterloperSpawn;

        [Section("Reset")]

        [Name("Reset All Settings to Default")]
        [Description("Switch to 'Reset Now' to immediately restore all Stationery Pack settings to their default values, then press Confirm to save.")]
        [Choice("Off", "Reset Now")]
        public ResetSettingsAction resetAllSettings = ResetSettingsAction.Off;
#pragma warning restore CS1591

        private StationeryMode _confirmedMode;
        private bool _confirmedAllowPenSimplified;
        private float _confirmedFontSize;
        private float _confirmedPilgrim;
        private float _confirmedVoyager;
        private float _confirmedStalker;
        private float _confirmedInterloper;

        internal static event Action<bool, bool>? SettingsConfirmed;

        /// <summary>
        /// Restores every StationeryPack ModSettings option back to its factory default value.
        /// </summary>
        internal void ResetToDefaults()
        {
            stationeryMode = DefaultStationeryMode;
            allowErasingPenInSimplified = DefaultAllowErasingPenInSimplified;
            allowPencilMapSurvey = DefaultAllowPencilMapSurvey;
            pencilSurveyConditionLoss = DefaultPencilSurveyConditionLoss;
            bandageBonusMode = DefaultBandageBonusMode;
            scissorsSpeedBonusPercent = DefaultScissorsSpeedBonusPercent;
            quickOpenNotebookKey = DefaultQuickOpenNotebookKey;
            notebookFontSize = DefaultNotebookFontSize;
            dualEraserCharsPerPercent = DefaultDualEraserCharsPerPercent;
            builtInEraserCharsPerPercent = DefaultBuiltInEraserCharsPerPercent;
            sandEraserPencilCharsPerPercent = DefaultSandEraserPencilCharsPerPercent;
            sandEraserPenWearPercent = DefaultSandEraserPenWearPercent;
            singlePenWriteWearPercent = DefaultSinglePenWriteWearPercent;
            multiPenWriteWearPercent = DefaultMultiPenWriteWearPercent;
            pencilWriteWearPercent = DefaultPencilWriteWearPercent;
            scissorsClothWearPercent = DefaultScissorsClothWearPercent;
            scissorsPaperWearPercent = DefaultScissorsPaperWearPercent;
            scissorsLeatherWearPercent = DefaultScissorsLeatherWearPercent;
            scissorsCarcassWearPerHourPercent = DefaultScissorsCarcassWearPerHourPercent;
            scissorKnifeWearMultiplierPercent = DefaultScissorKnifeWearMultiplierPercent;
            pilgrimSpawnExpectation = DefaultPilgrimSpawn;
            voyagerSpawnExpectation = DefaultVoyagerSpawn;
            stalkerSpawnExpectation = DefaultStalkerSpawn;
            interloperSpawnExpectation = DefaultInterloperSpawn;
            resetAllSettings = ResetSettingsAction.Off;
        }

        /// <inheritdoc/>
        protected override void OnChange(FieldInfo field, object? oldValue, object? newValue)
        {
            base.OnChange(field, oldValue, newValue);

            if (field != null &&
                field.Name == nameof(resetAllSettings) &&
                newValue is ResetSettingsAction.ResetNow)
            {
                ResetToDefaults();
                RefreshGUI();
            }
        }

        /// <inheritdoc/>
        protected override void OnConfirm()
        {
            if (resetAllSettings != ResetSettingsAction.Off)
            {
                ResetToDefaults();
                RefreshGUI();
            }

            base.OnConfirm();

            bool fontChanged = Math.Abs(notebookFontSize - _confirmedFontSize) > 0.001f;
            bool spawnsChanged =
                Math.Abs(pilgrimSpawnExpectation - _confirmedPilgrim) > 0.001f ||
                Math.Abs(voyagerSpawnExpectation - _confirmedVoyager) > 0.001f ||
                Math.Abs(stalkerSpawnExpectation - _confirmedStalker) > 0.001f ||
                Math.Abs(interloperSpawnExpectation - _confirmedInterloper) > 0.001f;
            bool modeChanged =
                stationeryMode != _confirmedMode ||
                allowErasingPenInSimplified != _confirmedAllowPenSimplified;

            SnapshotConfirmedValues();

            if (fontChanged || spawnsChanged || modeChanged)
            {
                SettingsConfirmed?.Invoke(fontChanged, spawnsChanged);
            }
        }

        private void SnapshotConfirmedValues()
        {
            _confirmedMode = stationeryMode;
            _confirmedAllowPenSimplified = allowErasingPenInSimplified;
            _confirmedFontSize = notebookFontSize;
            _confirmedPilgrim = pilgrimSpawnExpectation;
            _confirmedVoyager = voyagerSpawnExpectation;
            _confirmedStalker = stalkerSpawnExpectation;
            _confirmedInterloper = interloperSpawnExpectation;
        }

        internal static void OnLoad()
        {
            Instance.AddToModSettings(BuildInfo.GUIName);
            if (Instance.resetAllSettings != ResetSettingsAction.Off)
            {
                Instance.resetAllSettings = ResetSettingsAction.Off;
            }
            Instance.RefreshGUI();
            Instance.SnapshotConfirmedValues();
        }
    }
}
