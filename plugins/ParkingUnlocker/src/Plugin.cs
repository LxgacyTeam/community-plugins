using BigCityLegacy.Api;
using System;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace ParkingMissions
{
    [BepInPlugin(PluginGuid, "ParkingUnlocker", "1.0.1")]
    [BepInDependency("com.bigcitylegacy.baseplugin", "1.5.0")]
    [LegacyPluginApi(1, LegacyPluginFeatureLevel.ClientOnly)]
    [LegacyPluginActivation(RequiresRestart = true)]
    public sealed class Plugin : BaseUnityPlugin, ILegacyPluginActivation
    {
        private ILegacyPluginContext api;
        private BepInEx.Configuration.ConfigEntry<bool> activation;
        private bool active;
        public bool IsEnabled => active;
        public void Enable() => activation.Value = true;
        public void Disable() => activation.Value = false;

        private const string PluginGuid = "com.bigcitylegacy.parkingunlocker";
        private const string MissionSetKey = PluginGuid + ".MissionSet";
        private Harmony harmony;
        private const string SettingId = PluginGuid + ".mission_set";

        internal static ManualLogSource Log { get; private set; }
        internal static bool WantsParking => PlayerPrefs.GetInt(MissionSetKey, 0) == 1;

        private void Awake()
        {
            api = LegacyPluginApi.CreateContext(this);
            activation = api.Settings.Bind("Activation", "Enabled", true);
            if (api.IsDedicatedServer) return;
            if (!activation.Value) return;

            Log = Logger;
            harmony = new Harmony(PluginGuid);
            try
            {
                harmony.PatchAll(typeof(Plugin).Assembly);
                LegacySettingsMenuHelper.RegisterTextChoice(
                    id: SettingId,
                    group: "User",
                    label: new LegacyLocalizedText("Displayed missions", "Отображаемые миссии"),
                    binding: LegacyTextChoiceSettingBinding.PlayerPrefs(
                        key: MissionSetKey,
                        defaultIndex: 0,
                        values: new[]
                        {
                            new LegacyLocalizedText("Standard", "Стандартные"),
                            new LegacyLocalizedText("Parking", "Парковка")
                        }));
                active = true;
            }
            catch (Exception ex)
            {
                harmony.UnpatchSelf();
                Logger.LogError("Could not initialize Parking Missions: " + ex);
            }
        }

        private void OnDestroy()
        {
            if (active) LegacySettingsMenuHelper.Unregister(SettingId);
            harmony?.UnpatchSelf();
            api?.Dispose();
        }

        internal static void RestoreChoice(bool parking)
        {
            PlayerPrefs.SetInt(MissionSetKey, parking ? 1 : 0);
            PlayerPrefs.Save();
        }
    }
}
