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

#pragma warning disable CS1591
    /// <summary>
    /// In-game ModSettings configuration for StationeryPack with change-diff synchronization in <see cref="OnConfirm"/>.
    /// </summary>
    public sealed class Settings : JsonModSettings
    {
        internal static Settings Instance { get; } = new();

        [Section("Gameplay Mode")]

        [Name("Stationery Mode")]
        [Description("Realistic: erasing pencil requires a pencil-eraser or rubber eraser; regular erasers cannot erase pen ink (only abrasive sand eraser can scrape ink with high wear & paper scuff). Simplified: erase freely without needing an eraser item.")]
        [Choice("Realistic", "Simplified")]
        public StationeryMode stationeryMode = StationeryMode.Realistic;

        [Name("Allow Erasing Pen Ink in Simplified Mode")]
        [Description("When enabled in Simplified mode, the eraser tool also erases ballpoint pen text and strokes cleanly without leaving marks.")]
        public bool allowErasingPenInSimplified = true;

        [Section("Map Survey (Pencil)")]

        [Name("Allow Pencil Map Survey")]
        [Description("Allows using any Wooden Pencil or Pencil with Eraser to survey the local map just like charcoal.")]
        public bool allowPencilMapSurvey = true;

        [Name("Pencil Condition Loss Per Survey (%)")]
        [Description("Condition percentage consumed per map survey action (default 5% = 20 surveys per pencil).")]
        [Slider(1f, 25f, 25)]
        public float pencilSurveyConditionLoss = 5f;

        [Section("Scissors Balance")]

        [Name("Bandage Crafting Bonus")]
        [Description("Controls whether having Scissors in inventory yields 3 bandages from 1 cloth (plus faster crafting) or only speeds up crafting.")]
        [Choice("3 Bandages + Faster", "2 Bandages (Faster Only)")]
        public ScissorsBandageMode bandageBonusMode = ScissorsBandageMode.ThreeBandagesAndFast;

        [Name("Cloth Harvest & Sewing Speed Bonus (%)")]
        [Description("Percentage time reduction when cutting cloth/clothing, sewing repairs, or crafting simple cloth/leather gear with Scissors.")]
        [Slider(20f, 60f, 41)]
        public float scissorsSpeedBonusPercent = 40f;

        [Section("Notebook UI & Controls")]

        [Name("Quick Open Notebook Key")]
        [Description("Optional hotkey to open your survival notebook directly during gameplay. Set to None to open only from Inventory.")]
        public KeyCode quickOpenNotebookKey = KeyCode.N;

        [Name("Default Notebook Font Size")]
        [Description("Text font size inside the notebook UI (14-28).")]
        [Slider(14f, 28f, 15)]
        public float notebookFontSize = 18f;

        [Section("Spawn Rates")]

        [Name("Pilgrim Spawn Expectation (%)")]
        [Slider(0f, 100f, 101)]
        public float pilgrimSpawnExpectation = 85f;

        [Name("Voyager Spawn Expectation (%)")]
        [Slider(0f, 100f, 101)]
        public float voyagerSpawnExpectation = 70f;

        [Name("Stalker Spawn Expectation (%)")]
        [Slider(0f, 100f, 101)]
        public float stalkerSpawnExpectation = 50f;

        [Name("Interloper Spawn Expectation (%)")]
        [Slider(0f, 100f, 101)]
        public float interloperSpawnExpectation = 35f;
#pragma warning restore CS1591

        private StationeryMode _confirmedMode;
        private bool _confirmedAllowPenSimplified;
        private float _confirmedFontSize;
        private float _confirmedPilgrim;
        private float _confirmedVoyager;
        private float _confirmedStalker;
        private float _confirmedInterloper;

        internal static event Action<bool, bool>? SettingsConfirmed;

        /// <inheritdoc/>
        protected override void OnConfirm()
        {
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
            Instance.RefreshGUI();
            Instance.SnapshotConfirmedValues();
        }
    }
}
