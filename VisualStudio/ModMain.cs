namespace StationeryPack
{
    /// <summary>
    /// MelonLoader entry point for StationeryPack.
    /// </summary>
    public sealed class ModMain : MelonMod
    {
        internal static MelonLogger.Instance? Log { get; private set; }

        /// <inheritdoc/>
        public override void OnInitializeMelon()
        {
            Log = LoggerInstance;
            Settings.Settings.OnLoad();
            Log.Msg($"{BuildInfo.Name} v{BuildInfo.Version} by {BuildInfo.Author} initialized.");
        }
    }
}
