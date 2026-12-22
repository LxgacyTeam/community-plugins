using BigCityLegacy.Api;
using BepInEx;
using UnityEngine;

[BepInPlugin("com.madout.enhancedcamera", "Enhanced Chase Camera", "2.3.2")]
[BepInDependency("com.bigcitylegacy.baseplugin", "1.5.0")]
[LegacyPluginApi(1, LegacyPluginFeatureLevel.ClientOnly)]
[LegacyPluginActivation(RequiresRestart = false)]
public class EnhancedCameraPlugin : BaseUnityPlugin, ILegacyPluginActivation
{
    private ILegacyPluginContext api;
    private BepInEx.Configuration.ConfigEntry<bool> activation;
    private bool active;
    public bool IsEnabled => active;
    private bool initialized;
    public void Enable() => SetActivation(true);
    public void Disable() => SetActivation(false);

    private void SetActivation(bool value)
    {
        if (!initialized || active == value) return;
        ApplyActivation(value);
        activation.Value = value;
    }

    private void ApplyActivation(bool value)
    {
        bool previous = active;
        active = value;
        try { OnActivationChanged(value); }
        catch { active = previous; throw; }
    }

    private void Awake()
    {
        api = LegacyPluginApi.CreateContext(this);
        activation = api.Settings.Bind("Activation", "Enabled", true);
        if (api.IsDedicatedServer) return;

        api.UI.RegisterHotkey("menu", "Enhanced Chase Camera controls", ToggleMenu, KeyCode.LeftShift, KeyCode.C);
        api.UI.RegisterLauncher("Enhanced Chase Camera", ToggleMenu);
        initialized = true;
        ApplyActivation(activation.Value);
    }

    private HarmonyLib.Harmony harmony;
    private ModEnhancedCameraGUI controls;

    private void ToggleMenu()
    {
        if (active && controls) controls.ToggleMenu();
    }

    private void OnActivationChanged(bool value)
    {
        if (value)
        {
            harmony = new HarmonyLib.Harmony("com.madout.enhancedcamera");
            try
            {
                harmony.PatchAll(typeof(EnhancedCameraPlugin).Assembly);
                controls = gameObject.AddComponent<ModEnhancedCameraGUI>();
                if (Cam.me && Cam.me.input && Cam.me.slots.Count > 0)
                    EnhancedCameraMode.AddSlot(Cam.me, Cam.me.input.currentOrParent);
            }
            catch
            {
                OnActivationChanged(false);
                throw;
            }
            return;
        }
        if (controls)
        {
            controls.enabled = false;
            Destroy(controls);
            controls = null;
        }
        EnhancedCameraMode.RemoveSlot(Cam.me);
        harmony?.UnpatchSelf();
        harmony = null;
    }

    private void OnDestroy()
    {
        api?.Dispose();
        if (active) OnActivationChanged(false);
    }

}