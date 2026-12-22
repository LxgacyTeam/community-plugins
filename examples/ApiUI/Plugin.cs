using BepInEx;
using BepInEx.Configuration;
using BigCityLegacy.Api;
using BigCityLegacy.UI;
using UnityEngine;

namespace TemplatePlugin
{
    // ClientOnly fits local UI. The manager manifest mirrors the version requirements
    // and Plugin API declaration below.
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    [BepInDependency("com.bigcitylegacy.baseplugin", "1.5.0")]
    [LegacyPluginApi(1, LegacyPluginFeatureLevel.ClientOnly, apiProtocolVersion: 1)]
    [LegacyPluginActivation(RequiresRestart = false)]
    public sealed class Plugin : BaseUnityPlugin, ILegacyPluginActivation
    {
        public const string PluginGuid = "com.example.template.apiui";
        public const string PluginName = "API and UI Plugin Template";
        public const string PluginVersion = "1.0.0";

        private ILegacyPluginContext context;
        private ConfigEntry<bool> enabledSetting, showHints;
        private LegacyUIWindow window;
        private WindowCursor cursor;
        private int count;

        public bool IsEnabled { get; private set; }

        private void OnEnable()
        {
            // Get the plugin-scoped Native UI and settings services from the context.
            // Dedicated servers can load this assembly without allocating windows or hotkeys.
            context = LegacyPluginApi.CreateContext(this);
            enabledSetting = context.Settings.Bind("General", "Enabled", true, "Enable the counter window.");
            showHints = context.Settings.Bind("UI", "ShowHints", true, "Show a hint when the counter changes.");
            IsEnabled = enabledSetting.Value;
            if (context.IsDedicatedServer)
                return;

            string title = context.UI.Text("Example counter", "Пример счётчика");
            // Text selects the current game language. LegacyUIWindow draws and manages
            // the content area, close button and input blocking for this window.
            window = new LegacyUIWindow(title, new Rect(120f, 100f, 380f, 190f),
                new LegacyUIWindowOptions { ShowCloseButton = true, InputBlockMode = LegacyUIInputBlockMode.Window });
            window.Visible = false;
            cursor = new WindowCursor(transform);

            // RegisterLauncher adds an entry to Plugin Launcher. RegisterHotkey makes
            // the chord rebindable and lets BCL resolve conflicts with other plugins.
            // The context owns all three registrations and removes them when disposed.
            context.UI.RegisterLauncher(title, OpenWindow);
            context.UI.RegisterHotkey("window", title, ToggleWindow, KeyCode.LeftShift, KeyCode.F8);
            context.UI.RegisterSettings(gui =>
            {
                // BCL calls this during the manager's OnGUI. Draw controls into gui.Area
                // and bind them to the same config state used by the standalone window.
                var layout = new LegacyUILayout(gui.Area, 6f);
                showHints.Value = LegacyUI.Toggle(layout.Row(28f), showHints.Value,
                    context.UI.Text("Show counter hints", "Показывать подсказки счётчика"));
            });
        }

        public void Enable() => ApplyActivation(true);
        public void Disable() => ApplyActivation(false);

        private void ApplyActivation(bool active)
        {
            // Keep the settings available while the feature is inactive. Close the window
            // and release its cursor request when the manager disables the feature.
            enabledSetting.Value = active;
            context.Settings.Save();
            IsEnabled = active;
            if (!active)
            {
                window?.Close();
                cursor?.SetVisible(false);
            }
        }

        private void OpenWindow()
        {
            if (IsEnabled && window != null)
                window.Visible = true;
        }

        private void ToggleWindow()
        {
            if (IsEnabled && window != null)
                window.ToggleVisible();
        }

        private void OnGUI()
        {
            if (!IsEnabled || window == null)
                return;

            // Scope applies the framework's UI scaling and draw depth. DrawWindow receives
            // the usable window rectangle, which LegacyUILayout divides into rows.
            using (new LegacyUIGuiScope(-20000))
                window.Draw(DrawWindow);
        }

        private void DrawWindow(Rect area)
        {
            var layout = new LegacyUILayout(area, 6f);
            string caption = context.UI.Text("Count", "Счётчик");
            LegacyUI.Label(layout.Row(28f), $"{caption}: {count}");
            if (!LegacyUI.Button(layout.Row(30f), context.UI.Text("Increment", "Увеличить")))
                return;

            count++;
            // The Native UI service shows a hint in the game's alert layer.
            if (showHints.Value)
                context.UI.Alert($"{caption}: {count}", LegacyAlertDisplay.Hint);
        }

        // Request the native game cursor while the window is rendered, including its closing fade.
        private void LateUpdate() => cursor?.SetVisible(IsEnabled && window.IsRendered);

        private void OnDisable()
        {
            // This is Unity component teardown. Dispose removes the launcher entry,
            // the hotkey and the settings callback together.
            IsEnabled = false;
            window?.Close();
            window = null;
            cursor?.Dispose();
            cursor = null;
            context?.Dispose();
            context = null;
        }
    }
}
