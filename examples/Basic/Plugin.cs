using BepInEx;
using BepInEx.Configuration;
using BigCityLegacy.Api;

namespace Template.Basic
{
    // BepInEx checks the BCL product version before loading this DLL. Plugin API checks
    // the API contract separately when the context is created. Keep both in the manager manifest.
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    [BepInDependency("com.bigcitylegacy.baseplugin", "1.5.0")]
    [LegacyPluginApi(1, LegacyPluginFeatureLevel.ClientOnly, apiProtocolVersion: 1)]
    [LegacyPluginActivation(RequiresRestart = false)]
    public sealed class Plugin : BaseUnityPlugin, ILegacyPluginActivation
    {
        public const string PluginGuid = "com.example.template.basic";
        public const string PluginName = "Basic Plugin Template";
        public const string PluginVersion = "1.0.0";

        private ILegacyPluginContext context;
        private ConfigEntry<bool> enabledSetting;
        private ConfigEntry<string> message;

        // Activation API reports the feature's current state. The saved setting records
        // what to start the next time this component is enabled.
        public bool IsEnabled { get; private set; }

        private void OnEnable()
        {
            // CreateContext gives this plugin its own services on the Unity thread.
            // Bind returns entries in this plugin's BepInEx config file.
            context = LegacyPluginApi.CreateContext(this);
            enabledSetting = context.Settings.Bind("General", "Enabled", true, "Enable the sample feature.");
            message = context.Settings.Bind("General", "Message", "Hello from BCL!", "Message logged when enabled.");
            SetActive(enabledSetting.Value);
        }

        // The manager calls these on the Unity thread. With RequiresRestart=false,
        // the feature must reach the requested state before the method returns.
        public void Enable() => ApplyActivation(true);
        public void Disable() => ApplyActivation(false);

        private void ApplyActivation(bool active)
        {
            enabledSetting.Value = active;
            context.Settings.Save();
            SetActive(active);
        }

        private void SetActive(bool active)
        {
            if (IsEnabled == active)
                return;

            IsEnabled = active;
            // Replace these logs with feature startup and shutdown. The context logger
            // identifies this plugin by GUID in the BCL log.
            if (active)
                context.Logger.LogInfo(message.Value);
            else
                context.Logger.LogInfo("Sample feature stopped.");
        }

        private void OnDisable()
        {
            // Unity can disable this component during shutdown. Release its context
            // and leave the user's saved activation preference available for the next run.
            SetActive(false);
            context?.Dispose();
            context = null;
        }
    }
}
