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
