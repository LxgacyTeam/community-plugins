using BigCityLegacy.UI.Blur;
using BigCityLegacy.Api;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Configuration;
using BigCityLegacy.UI;
using System;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace AdvancedHUD
{
    // ── SaveData вынесен на уровень namespace — XmlSerializer требует public top-level тип ──
    [Serializable]
    public class SaveData
    {
        public bool[] widgetVisible;
        public float[] widgetPositions;
        // Компас
        public bool compassVisible = false;
        public bool showDegrees = true;
        public bool showCardinals = true;
        public bool showMarkerLine = true;
        public bool showCurrentDeg = true;
        public bool showTickLines = true;
        public bool showBorder = true;
        public float compassY = 10f;
        public float compassX = 0f;
        public float compassWidth = 600f;
        public float compassHeight = 36f;
        public float fontSizeBig = 20f;
        public float fontSizeSmall = 12f;
        public float fontSizeDeg = 14f;
        public float fieldOfView = 90f;
        public float degreeStep = 30f;
        public float borderThickness = 1f;
        public float[] colorNorth = { 1, 0, 0, 1 };
        public float[] colorCardinal = { 1, 1, 1, 1 };
        public float[] colorDegree = { 0.7f, 0.7f, 0.7f, 1 };
        public float[] colorBar = { 0, 0, 0, 0.55f };
        public float[] colorMarker = { 1, 1, 0, 1 };
        public float[] colorBorder = { 1, 1, 1, 0.3f };
        public float[] colorTickBig = { 1, 1, 1, 0.8f };
        public float[] colorTickSmall = { 1, 1, 1, 0.35f };
        public float[] colorCurrentDeg = { 1, 1, 1, 1 };
        // Спидометр
        public bool speedoVisible = false;
        public bool speedoHideOnFoot = true;
        public bool speedoUseMph = false;
        public bool speedoArcadeMode = false;
        public bool speedoShowRedZone = true;
        public bool speedoShowGear = true;
        public bool speedoShowUnit = true;
        public bool speedoShowTicks = true;
        public bool speedoShowNumbers = true;
        public float speedoX = -1f;
        public float speedoY = -1f;
        public float speedoSize = 200f;
        public float speedoMaxSpeed = 180f;
        public float speedoArcStart = 220f;
        public float speedoArcEnd = 320f;
        public float speedoThickness = 10f;
        public float speedoArcadeBoost = 0.15f;
        public float[] speedoBg = { 0.05f, 0.05f, 0.05f, 0.92f };
        public float[] speedoRingOuter = { 0.15f, 0.15f, 0.18f, 1 };
        public float[] speedoTrackBg = { 0.1f, 0.1f, 0.12f, 1 };
        public float[] speedoTrackFill = { 0.2f, 0.5f, 1, 1 };
        public float[] speedoRedZone = { 0.9f, 0.1f, 0.1f, 0.55f };
        public float[] speedoNeedle = { 0.95f, 0.1f, 0.1f, 1 };
        public float[] speedoNeedleBase = { 0.6f, 0.6f, 0.6f, 1 };
        public float[] speedoTickMaj = { 0.3f, 0.6f, 1, 1 };
        public float[] speedoTickMin = { 0.2f, 0.4f, 0.8f, 0.8f };
        public float[] speedoNumbers = { 0.3f, 0.6f, 1, 1 };
        public float[] speedoUnit = { 0.3f, 0.6f, 1, 0.8f };
        public float[] speedoSpeedNum = { 1f, 1f, 1f, 1f };
        public float[] speedoGearBg = { 0.2f, 0.5f, 1, 1 };
        public float[] speedoGearText = { 0, 0, 0, 1 };
        // RPM-дуга
        public bool rpmArcVisible = false;
        public float rpmArcStartOffset = 0f;
        public float rpmArcSweep = 320f;
        public float rpmArcThickness = 7f;
        public float rpmArcGap = 6f;
        public bool rpmArcShowRedZone = true;
        public float rpmMax = 9000f;
        public float[] rpmArcBg = { 0.1f, 0.1f, 0.12f, 1 };
        public float[] rpmArcFill = { 0.1f, 0.9f, 0.3f, 1 };
        public float[] rpmArcRedZone = { 0.9f, 0.1f, 0.1f, 0.8f };
        // Прицел
        public bool crosshairEnabled = false;
        public bool crosshairHideWhenUnarmed = true;
        public int crosshairPreset = 0;
        public int crosshairStyle = 0;   // 0=cross 1=dot 2=circle 3=cross+dot 4=cross+circle 5=T-shape 6=sniper
        public float crosshairSize = 20f;
        public float crosshairThickness = 2f;
        public float crosshairGap = 4f;
        public bool crosshairDot = false;
        public float[] crosshairColor = { 0f, 1f, 0f, 1f };
    }

    [BepInPlugin("com.mods.advancedhud", "AdvancedHUD", "1.6.7")]
    [BepInDependency("com.bigcitylegacy.baseplugin", "1.5.0")]
    [LegacyPluginApi(1, LegacyPluginFeatureLevel.ClientOnly)]
    [LegacyPluginActivation(RequiresRestart = false)]
    public class AdvancedHUDPlugin : BaseUnityPlugin, ILegacyPluginActivation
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

        internal static ManualLogSource Log;
        internal static ConfigFile Settings;
        internal static string SettingsPath;
        private GameObject guiObject;

        private void Awake()
        {
            api = LegacyPluginApi.CreateContext(this);
            activation = api.Settings.Bind("Activation", "Enabled", true);
            if (api.IsDedicatedServer) return;

            Log = Logger;
            Settings = Config;
            try
            {
                string settingsDir = Path.Combine(Path.GetDirectoryName(Info.Location), "AdvancedHUD");
                if (!string.IsNullOrEmpty(settingsDir) && !Directory.Exists(settingsDir))
                    Directory.CreateDirectory(settingsDir);
                SettingsPath = Path.Combine(settingsDir ?? "", "AdvancedHUD_Settings.xml");
            }
            catch (Exception ex)
            {
                SettingsPath = Path.Combine(BepInEx.Paths.GameRootPath, "AdvancedHUD_Settings.xml");
                Log.LogWarning("[AdvancedHUD] Could not resolve plugin dir, using fallback: " + SettingsPath + " | " + ex.Message);
            }
            Log.LogInfo("[AdvancedHUD] Settings path: " + SettingsPath);
            LegacyInput.Init();


            api.UI.RegisterHotkey("menu", "AdvancedHUD controls", ToggleMenu, KeyCode.LeftAlt, KeyCode.X);
            api.UI.RegisterLauncher("AdvancedHUD", ToggleMenu);
            initialized = true;
            ApplyActivation(activation.Value);
        }

        private AdvancedHUDGui gui;

        private void ToggleMenu()
        {
            if (active && gui) gui.ToggleMenu();
        }

        private void OnActivationChanged(bool value)
        {
            if (value)
            {
                guiObject = new GameObject("AdvancedHUDGui");
                DontDestroyOnLoad(guiObject);
                gui = guiObject.AddComponent<AdvancedHUDGui>();
            }
            else if (guiObject)
            {
                guiObject.SetActive(false);
                Destroy(guiObject);
                guiObject = null;
                gui = null;
            }
        }

        // ─────────────────────────────────────────────────────────────────────
        public class AdvancedHUDGui : MonoBehaviour
        {
            const int W_VEHICLE = 0;
            const int W_HEALTH = 1;
            const int W_WEAPONS = 2;
            const int W_POSITION = 3;
            const int W_PERF = 4;
            const int W_SESSION = 5;
            const int W_CLOCK = 6;
            const int W_SPEEDO = 7;
            const int WIDGET_COUNT = 8;

            static readonly string[] WIDGET_NAMES =
                { "Simple Speedometer", "Health", "Weapons", "Position", "Performance", "Session", "Clock", "Custom Speedometer" };

            LegacyUIWindow[] _windows;
            LegacyUIWindow _settingsWin;
            LegacyUIScrollView _settingsScroll;
            readonly LegacyUIScaleSettings _scale = new LegacyUIScaleSettings();
            ConfigEntry<bool> _blur;
            ConfigEntry<float> _plainAlpha, _blurAlpha;
            LegacyUITheme _speedTheme;
            readonly LegacyUIScrollView _weaponsScroll = new LegacyUIScrollView(new Rect())
            { DrawBackground = false, ShowHorizontalScrollbar = false };

            float _fps, _frameTimeMs, _lowFpsPct;
            float _fpsTimer;
            int _fpsFrames, _lowFrames, _totalFrames;
            float _sessionStart;

            // ── Прицел ───────────────────────────────────────────────────────
            struct CrosshairPreset
            {
                public string name;
                public int style;       // 0=cross 1=dot 2=circle 3=cross+dot 4=cross+circle 5=T-shape 6=sniper
                public float size, thickness, gap;
                public bool dot;
                public Color color;
                public CrosshairPreset(string n, int st, float sz, float th, float gp, bool d, Color c)
                { name = n; style = st; size = sz; thickness = th; gap = gp; dot = d; color = c; }
            }

            static readonly CrosshairPreset[] _presets = new CrosshairPreset[]
            {
                new CrosshairPreset("Default",          0, 20f, 2f,  4f,  false, new Color(0f,   1f,   0f,   1f)),
                new CrosshairPreset("Small Cross",      0, 10f, 1.5f,2f,  false, new Color(0f,   1f,   0f,   1f)),
                new CrosshairPreset("Large Cross",      0, 30f, 2f,  6f,  false, new Color(0f,   1f,   0f,   1f)),
                new CrosshairPreset("Thick Cross",      0, 16f, 4f,  3f,  false, new Color(0f,   1f,   0f,   1f)),
                new CrosshairPreset("Dot",              1,  4f, 4f,  0f,  true,  new Color(0f,   1f,   0f,   1f)),
                new CrosshairPreset("Circle",           2, 18f, 2f,  0f,  false, new Color(0f,   1f,   0f,   1f)),
                new CrosshairPreset("Circle + Dot",     2, 18f, 2f,  0f,  true,  new Color(0f,   1f,   0f,   1f)),
                new CrosshairPreset("Cross + Dot",      3, 16f, 2f,  3f,  true,  new Color(0f,   1f,   0f,   1f)),
                new CrosshairPreset("Cross + Circle",   4, 20f, 2f,  4f,  false, new Color(0f,   1f,   0f,   1f)),
                new CrosshairPreset("T-Shape",          5, 20f, 2f,  4f,  false, new Color(0f,   1f,   0f,   1f)),
                new CrosshairPreset("Sniper",           6, 50f, 1f,  20f, false, new Color(1f,   1f,   1f,   0.9f)),
                new CrosshairPreset("Tactical",         0, 20f, 2f,  0f,  true,  new Color(0f,   1f,   0f,   1f)),
                new CrosshairPreset("Red Dot",          1,  5f, 5f,  0f,  true,  new Color(1f,   0.1f, 0.1f, 1f)),
                new CrosshairPreset("Blue Cross",       0, 18f, 2f,  3f,  false, new Color(0.3f, 0.6f, 1f,   1f)),
                new CrosshairPreset("White Circle",     2, 20f, 1.5f,0f,  false, new Color(1f,   1f,   1f,   0.85f)),
                new CrosshairPreset("CS Classic",       0, 15f, 2f,  5f,  false, new Color(0f,   1f,   0f,   1f)),
                new CrosshairPreset("Minimal",          0,  8f, 1f,  2f,  false, new Color(1f,   1f,   1f,   0.7f)),
            };

            bool _crosshairEnabled = false;
            bool _crosshairHideWhenUnarmed = true;
            int _crosshairPreset = 0;

            // ── Поиск прицела игры ───────────────────────────────
            bool _crosshairDumpDone = false;
            float _crosshairDumpTimer = 0f;
            GameObject _gamePointer = null; // WeaponePointer_UI — прицел игры
            bool _ownsPointerVisibility;
            LegacyBclBlur _backdrop;
            GameObject _cursorOwner;
            static readonly System.Xml.Serialization.XmlSerializer SettingsSerializer =
                new System.Xml.Serialization.XmlSerializer(typeof(SaveData));
            string _lastSnapshot;
            float _saveAt = float.PositiveInfinity;
            int _crosshairStyle = 0;
            float _crosshairSize = 20f;
            float _crosshairThickness = 2f;
            float _crosshairGap = 4f;
            bool _crosshairDot = false;
            Color _crosshairColor = new Color(0f, 1f, 0f, 1f);
            bool _crosshairEnemyHighlight = true;  // подсветка врага
            bool _crosshairOnEnemy = false;         // прямо сейчас смотрим на врага
            Color _crosshairCurrentColor;           // итоговый цвет (базовый или красный)
            bool _crosshairSettingsExpanded = false;

            // ── Компас ───────────────────────────────────────────────────────
            bool _compassVisible = false;
            bool _showDegrees = true;
            bool _showCardinals = true;
            bool _showMarkerLine = true;
            bool _showCurrentDeg = true;
            bool _showTickLines = true;
            bool _showBorder = true;
            bool _compassSettingsExpanded = false;
            float _compassY = 10f;
            float _compassX = 0f;
            float _compassWidth = 600f;
            float _compassHeight = 36f;
            float _fontSizeBig = 20f;
            float _fontSizeSmall = 12f;
            float _fontSizeDeg = 14f;
            float _fieldOfView = 90f;
            float _degreeStep = 30f;
            float _borderThickness = 1f;
            Color _colorNorth = Color.red;
            Color _colorCardinal = Color.white;
            Color _colorDegree = new Color(0.7f, 0.7f, 0.7f);
            Color _colorBar = new Color(0f, 0f, 0f, 0.55f);
            Color _colorMarker = Color.yellow;
            Color _colorBorder = new Color(1f, 1f, 1f, 0.3f);
            Color _colorTickBig = new Color(1f, 1f, 1f, 0.8f);
            Color _colorTickSmall = new Color(1f, 1f, 1f, 0.35f);
            Color _colorCurrentDeg = Color.white;
            float _yaw = 0f;
            GUIStyle _cStyleBig, _cStyleSmall, _cStyleDeg;
            float _cCachedBig = -1f, _cCachedSmall = -1f, _cCachedDeg = -1f;

            // ── Спидометр ─────────────────────────────────────────────────────
            bool _speedoVisible = false;
            bool _speedoHideOnFoot = true;
            bool _speedoUseMph = false;
            bool _speedoArcadeMode = false;
            bool _speedoSettingsExpanded = false;
            bool _speedoShowRedZone = true;
            bool _speedoShowGear = true;
            bool _speedoShowUnit = true;
            bool _speedoShowTicks = true;
            bool _speedoShowNumbers = true;
            float _speedoX = -1f;
            float _speedoY = -1f;
            float _speedoSize = 200f;
            float _speedoMaxSpeed = 180f;
            float _speedoArcStart = 220f;
            float _speedoArcEnd = 320f;
            float _speedoThickness = 10f;
            float _speedoArcadeBoost = 0.15f;
            Color _speedoBg = new Color(0.05f, 0.05f, 0.05f, 0.92f);
            Color _speedoRingOuter = new Color(0.15f, 0.15f, 0.18f, 1f);
            Color _speedoTrackBg = new Color(0.1f, 0.1f, 0.12f, 1f);
            Color _speedoTrackFill = new Color(0.2f, 0.5f, 1f, 1f);
            Color _speedoRedZone = new Color(0.9f, 0.1f, 0.1f, 0.55f);
            Color _speedoNeedle = new Color(0.95f, 0.1f, 0.1f, 1f);
            Color _speedoNeedleBase = new Color(0.6f, 0.6f, 0.6f, 1f);
            Color _speedoTickMaj = new Color(0.3f, 0.6f, 1f, 1f);
            Color _speedoTickMin = new Color(0.2f, 0.4f, 0.8f, 0.8f);
            Color _speedoNumbers = new Color(0.3f, 0.6f, 1f, 1f);
            Color _speedoUnit = new Color(0.3f, 0.6f, 1f, 0.8f);
            Color _speedoGearBg = new Color(0.2f, 0.5f, 1f, 1f);
            Color _speedoGearText = Color.black;
            bool _speedoDragging = false;
            Vector2 _speedoDragOffset;
            float _arcadeNoise = 0f;
            float _arcadeNoiseTimer = 0f;
            GUIStyle _speedoStyleNum, _speedoStyleUnit, _speedoStyleGear, _rpmLabelStyle, _speedoStyleSpeedNum;
            float _speedoCachedSize = -1f;

            // ── RPM-дуга ──────────────────────────────────────────────────────
            bool _rpmArcVisible = false;
            float _rpmArcStartOffset = 0f;
            float _rpmArcSweep = 320f;
            float _rpmArcThickness = 7f;
            float _rpmArcGap = 6f;
            Color _rpmArcBg = new Color(0.1f, 0.1f, 0.12f, 1f);
            Color _rpmArcFill = new Color(0.1f, 0.9f, 0.3f, 1f);
            Color _rpmArcRedZone = new Color(0.9f, 0.1f, 0.1f, 0.8f);
            bool _rpmArcShowRedZone = true;
            float _rpmMax = 9000f;
            bool _rpmArcSettingsExpanded = false;

            // ── Reflection ────────────────────────────────────────────────────
            static readonly BindingFlags BF_INST = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            static readonly BindingFlags BF_STATIC = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            static readonly Type t_PlayerControl = FindType("PlayerControl");
            static readonly Type t_Control = FindType("Control");
            static readonly Type t_CarControl = FindType("CarControl");
            static readonly Type t_CarEngine = FindType("CarEngine");
            static readonly PropertyInfo p_curPlayer = SafeProp(t_PlayerControl, "curPlyaer", BF_STATIC);
            static readonly FieldInfo f_parent_control = SafeField(t_PlayerControl, "parent_control", BF_INST);
            static readonly FieldInfo f_weapones = SafeField(t_Control, "weapones", BF_INST);
            static readonly FieldInfo f_selectWeapone = SafeField(t_Control, "selectWeapone", BF_INST);
            static readonly FieldInfo f_live = SafeField(t_Control, "_live", BF_INST);
            static readonly FieldInfo f_body = SafeField(t_Control, "body", BF_INST);
            static readonly FieldInfo f_body_pos = SafeField(t_Control, "body_pos", BF_INST);
            static readonly FieldInfo f_azot_mul = SafeField(t_CarControl, "azot_mul", BF_INST);
            static readonly FieldInfo f_ph_car = SafeField(t_CarControl, "ph_car", BF_INST);
            static readonly FieldInfo f_engine = FindField("CarPh", "engine", BF_INST);
            static readonly FieldInfo f_rpm = SafeField(t_CarEngine, "rpm", BF_INST);
            static readonly FieldInfo f_cur_gear = SafeField(t_CarEngine, "cur_gear", BF_INST);
            static readonly FieldInfo f_cur_state = SafeField(t_CarEngine, "cur_state", BF_INST);
            static readonly Type t_FlyCamera = FindType("FlyCamera");
            static readonly FieldInfo f_flyMe = SafeField(t_FlyCamera, "me", BF_STATIC);
            static readonly FieldInfo f_flyCam = SafeField(t_FlyCamera, "cam", BF_INST);
            static readonly Type t_CamCurrent = FindType("CamCurrent");
            static readonly FieldInfo f_unityCam = SafeField(t_CamCurrent, "unityCam", BF_INST);
            static readonly Type t_Cam = FindType("Cam");
            static readonly FieldInfo f_camMe = SafeField(t_Cam, "me", BF_STATIC);
            Camera _cachedCamera;
            bool _cachedIsFly;
            Vector3 _cachedPlayerPos;
            Vector3 _cachedCamPos;
            int _posCacheFrame = -999;

            static Type FindType(string name)
            {
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                    try { foreach (var t in asm.GetTypes()) if (t.Name == name) return t; } catch { }
                return null;
            }
            static FieldInfo SafeField(Type t, string n, BindingFlags f)
            { try { return t?.GetField(n, f); } catch { return null; } }
            static FieldInfo FindField(string typeName, string fieldName, BindingFlags f)
            { var t = FindType(typeName); return SafeField(t, fieldName, f); }
            static PropertyInfo SafeProp(Type t, string n, BindingFlags f)
            { try { return t?.GetProperty(n, f); } catch { return null; } }
            static object GetVal(FieldInfo fi, object obj)
            { try { return fi?.GetValue(obj); } catch { return null; } }
            static object GetProp(PropertyInfo pi, object obj)
            { try { return pi?.GetValue(obj, null); } catch { return null; } }
            static object WalkField(object obj, string name)
            {
                if (obj == null) return null;
                Type t = obj.GetType();
                while (t != null)
                {
                    try { var fi = t.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly); if (fi != null) return fi.GetValue(obj); }
                    catch { }
                    t = t.BaseType;
                }
                return null;
            }

            object GetPlayer() { return GetProp(p_curPlayer, null); }
            object GetCar(object player) { return GetVal(f_parent_control, player); }

            // ── Конвертеры Color <-> float[] ──────────────────────────────────
            static Color C(float[] a) => a != null && a.Length >= 4 ? new Color(a[0], a[1], a[2], a[3]) : Color.white;
            static float[] A(Color c) => new float[] { c.r, c.g, c.b, c.a };

            // ═════════════════════════════════════════════════════════════════
            // SAVE / LOAD
            // ═════════════════════════════════════════════════════════════════
            void SaveSettings()
            {
                _saveAt = float.PositiveInfinity;
                try
                {
                    var d = CaptureSettings();
                    string snapshot = SerializeSettings(d);
                    if (snapshot == _lastSnapshot) return;
                    string path = AdvancedHUDPlugin.SettingsPath;
                    string tempPath = path + ".tmp";
                    File.WriteAllText(tempPath, snapshot);
                    if (File.Exists(path)) File.Replace(tempPath, path, null);
                    else File.Move(tempPath, path);
                    _lastSnapshot = snapshot;
                }
                catch (Exception e)
                {
                    _saveAt = Time.unscaledTime + 5f;
                    AdvancedHUDPlugin.Log.LogError("[AdvancedHUD] Save error: " + e.Message);
                }
            }

            static string SerializeSettings(SaveData data)
            {
                using (var writer = new MemoryStream())
                {
                    SettingsSerializer.Serialize(writer, data);
                    return System.Text.Encoding.UTF8.GetString(writer.ToArray());
                }
            }

            SaveData CaptureSettings()
            {
                var data = new SaveData
                {
                    compassVisible = _compassVisible,
                    showDegrees = _showDegrees,
                    showCardinals = _showCardinals,
                    showMarkerLine = _showMarkerLine,
                    showCurrentDeg = _showCurrentDeg,
                    showTickLines = _showTickLines,
                    showBorder = _showBorder,
                    compassY = _compassY,
                    compassX = _compassX,
                    compassWidth = _compassWidth,
                    compassHeight = _compassHeight,
                    fontSizeBig = _fontSizeBig,
                    fontSizeSmall = _fontSizeSmall,
                    fontSizeDeg = _fontSizeDeg,
                    fieldOfView = _fieldOfView,
                    degreeStep = _degreeStep,
                    borderThickness = _borderThickness,
                    colorNorth = A(_colorNorth),
                    colorCardinal = A(_colorCardinal),
                    colorDegree = A(_colorDegree),
                    colorBar = A(_colorBar),
                    colorMarker = A(_colorMarker),
                    colorBorder = A(_colorBorder),
                    colorTickBig = A(_colorTickBig),
                    colorTickSmall = A(_colorTickSmall),
                    colorCurrentDeg = A(_colorCurrentDeg),
                    speedoVisible = _speedoVisible,
                    speedoHideOnFoot = _speedoHideOnFoot,
                    speedoUseMph = _speedoUseMph,
                    speedoArcadeMode = _speedoArcadeMode,
                    speedoShowRedZone = _speedoShowRedZone,
                    speedoShowGear = _speedoShowGear,
                    speedoShowUnit = _speedoShowUnit,
                    speedoShowTicks = _speedoShowTicks,
                    speedoShowNumbers = _speedoShowNumbers,
                    speedoX = _speedoX,
                    speedoY = _speedoY,
                    speedoSize = _speedoSize,
                    speedoMaxSpeed = _speedoMaxSpeed,
                    speedoArcStart = _speedoArcStart,
                    speedoArcEnd = _speedoArcEnd,
                    speedoThickness = _speedoThickness,
                    speedoArcadeBoost = _speedoArcadeBoost,
                    speedoBg = A(_speedoBg),
                    speedoRingOuter = A(_speedoRingOuter),
                    speedoTrackBg = A(_speedoTrackBg),
                    speedoTrackFill = A(_speedoTrackFill),
                    speedoRedZone = A(_speedoRedZone),
                    speedoNeedle = A(_speedoNeedle),
                    speedoNeedleBase = A(_speedoNeedleBase),
                    speedoTickMaj = A(_speedoTickMaj),
                    speedoTickMin = A(_speedoTickMin),
                    speedoNumbers = A(_speedoNumbers),
                    speedoUnit = A(_speedoUnit),
                    speedoGearBg = A(_speedoGearBg),
                    speedoGearText = A(_speedoGearText),
                    rpmArcVisible = _rpmArcVisible,
                    rpmArcStartOffset = _rpmArcStartOffset,
                    rpmArcSweep = _rpmArcSweep,
                    rpmArcThickness = _rpmArcThickness,
                    rpmArcGap = _rpmArcGap,
                    rpmArcShowRedZone = _rpmArcShowRedZone,
                    rpmMax = _rpmMax,
                    rpmArcBg = A(_rpmArcBg),
                    rpmArcFill = A(_rpmArcFill),
                    rpmArcRedZone = A(_rpmArcRedZone),
                    crosshairEnabled = _crosshairEnabled,
                    crosshairHideWhenUnarmed = _crosshairHideWhenUnarmed,
                    crosshairPreset = _crosshairPreset,
                    crosshairStyle = _crosshairStyle,
                    crosshairSize = _crosshairSize,
                    crosshairThickness = _crosshairThickness,
                    crosshairGap = _crosshairGap,
                    crosshairDot = _crosshairDot,
                    crosshairColor = A(_crosshairColor),
                };
                data.widgetVisible = new bool[W_SPEEDO];
                data.widgetPositions = new float[W_SPEEDO * 2];
                for (int i = 0; i < W_SPEEDO; i++)
                {
                    data.widgetVisible[i] = _windows[i].Visible;
                    data.widgetPositions[i * 2] = _windows[i].Rect.x;
                    data.widgetPositions[i * 2 + 1] = _windows[i].Rect.y;
                }
                return data;
            }

            void LoadSettings()
            {
                try
                {
                    if (!File.Exists(AdvancedHUDPlugin.SettingsPath)) return;
                    SaveData d;
                    using (var sr = new StreamReader(AdvancedHUDPlugin.SettingsPath))
                        d = (SaveData)SettingsSerializer.Deserialize(sr);
                    if (d == null) return;

                    for (int i = 0; i < W_SPEEDO; i++)
                    {
                        if (d.widgetVisible != null && i < d.widgetVisible.Length)
                            _windows[i].Visible = d.widgetVisible[i];
                        if (d.widgetPositions == null || i * 2 + 1 >= d.widgetPositions.Length) continue;
                        var rect = _windows[i].Rect;
                        rect.position = new Vector2(d.widgetPositions[i * 2], d.widgetPositions[i * 2 + 1]);
                        _windows[i].Rect = rect;
                    }
                    _compassVisible = d.compassVisible;
                    _showDegrees = d.showDegrees;
                    _showCardinals = d.showCardinals;
                    _showMarkerLine = d.showMarkerLine;
                    _showCurrentDeg = d.showCurrentDeg;
                    _showTickLines = d.showTickLines;
                    _showBorder = d.showBorder;
                    _compassY = d.compassY;
                    _compassX = d.compassX;
                    _compassWidth = d.compassWidth;
                    _compassHeight = d.compassHeight;
                    _fontSizeBig = d.fontSizeBig;
                    _fontSizeSmall = d.fontSizeSmall;
                    _fontSizeDeg = d.fontSizeDeg;
                    _fieldOfView = d.fieldOfView;
                    _degreeStep = d.degreeStep;
                    _borderThickness = d.borderThickness;
                    _colorNorth = C(d.colorNorth);
                    _colorCardinal = C(d.colorCardinal);
                    _colorDegree = C(d.colorDegree);
                    _colorBar = C(d.colorBar);
                    _colorMarker = C(d.colorMarker);
                    _colorBorder = C(d.colorBorder);
                    _colorTickBig = C(d.colorTickBig);
                    _colorTickSmall = C(d.colorTickSmall);
                    _colorCurrentDeg = C(d.colorCurrentDeg);

                    _speedoVisible = d.speedoVisible;
                    _speedoHideOnFoot = d.speedoHideOnFoot;
                    _speedoUseMph = d.speedoUseMph;
                    _speedoArcadeMode = d.speedoArcadeMode;
                    _speedoShowRedZone = d.speedoShowRedZone;
                    _speedoShowGear = d.speedoShowGear;
                    _speedoShowUnit = d.speedoShowUnit;
                    _speedoShowTicks = d.speedoShowTicks;
                    _speedoShowNumbers = d.speedoShowNumbers;
                    _speedoX = d.speedoX;
                    _speedoY = d.speedoY;
                    _speedoSize = d.speedoSize;
                    _speedoMaxSpeed = d.speedoMaxSpeed;
                    _speedoArcStart = d.speedoArcStart;
                    _speedoArcEnd = d.speedoArcEnd;
                    _speedoThickness = d.speedoThickness;
                    _speedoArcadeBoost = d.speedoArcadeBoost;
                    _speedoBg = C(d.speedoBg);
                    _speedoRingOuter = C(d.speedoRingOuter);
                    _speedoTrackBg = C(d.speedoTrackBg);
                    _speedoTrackFill = C(d.speedoTrackFill);
                    _speedoRedZone = C(d.speedoRedZone);
                    _speedoNeedle = C(d.speedoNeedle);
                    _speedoNeedleBase = C(d.speedoNeedleBase);
                    _speedoTickMaj = C(d.speedoTickMaj);
                    _speedoTickMin = C(d.speedoTickMin);
                    _speedoNumbers = C(d.speedoNumbers);
                    _speedoUnit = C(d.speedoUnit);
                    _speedoGearBg = C(d.speedoGearBg);
                    _speedoGearText = C(d.speedoGearText);

                    _rpmArcVisible = d.rpmArcVisible;
                    _rpmArcStartOffset = d.rpmArcStartOffset;
                    _rpmArcSweep = d.rpmArcSweep;
                    _rpmArcThickness = d.rpmArcThickness;
                    _rpmArcGap = d.rpmArcGap;
                    _rpmArcShowRedZone = d.rpmArcShowRedZone;
                    _rpmMax = d.rpmMax;
                    _rpmArcBg = C(d.rpmArcBg);
                    _rpmArcFill = C(d.rpmArcFill);
                    _rpmArcRedZone = C(d.rpmArcRedZone);

                    _crosshairEnabled = d.crosshairEnabled;
                    _crosshairHideWhenUnarmed = d.crosshairHideWhenUnarmed;
                    _crosshairPreset = d.crosshairPreset;
                    _crosshairStyle = d.crosshairStyle;
                    _crosshairSize = d.crosshairSize;
                    _crosshairThickness = d.crosshairThickness;
                    _crosshairGap = d.crosshairGap;
                    _crosshairDot = d.crosshairDot;
                    _crosshairColor = C(d.crosshairColor);

                    _speedoCachedSize = -1f;
                    AdvancedHUDPlugin.Log.LogInfo("[AdvancedHUD] Settings loaded.");
                }
                catch (Exception e) { AdvancedHUDPlugin.Log.LogError("[AdvancedHUD] Load error: " + e.Message); }
            }

            void ResetSettingsToDefault()
            {
                foreach (var window in _windows) window.Visible = false;
                _crosshairEnabled = false;
                _crosshairHideWhenUnarmed = true;
                _crosshairPreset = 0;
                _crosshairStyle = 0;
                _crosshairSize = 20f;
                _crosshairThickness = 2f;
                _crosshairGap = 4f;
                _crosshairDot = false;
                _crosshairColor = Color.green;
                _blur.Value = false;
                _plainAlpha.Value = _plainAlpha.DefaultValue is float plain ? plain : 0.75f;
                _blurAlpha.Value = _blurAlpha.DefaultValue is float blurred ? blurred : 1f;
                ResetPositions();
                _compassVisible = false; _showDegrees = true; _showCardinals = true;
                _showMarkerLine = true; _showCurrentDeg = true; _showTickLines = true; _showBorder = true;
                _compassY = 10f; _compassX = 0f; _compassWidth = 600f; _compassHeight = 36f;
                _fontSizeBig = 20f; _fontSizeSmall = 12f; _fontSizeDeg = 14f;
                _fieldOfView = 90f; _degreeStep = 30f; _borderThickness = 1f;
                _colorNorth = Color.red; _colorCardinal = Color.white;
                _colorDegree = new Color(0.7f, 0.7f, 0.7f); _colorBar = new Color(0, 0, 0, 0.55f);
                _colorMarker = Color.yellow; _colorBorder = new Color(1, 1, 1, 0.3f);
                _colorTickBig = new Color(1, 1, 1, 0.8f); _colorTickSmall = new Color(1, 1, 1, 0.35f);
                _colorCurrentDeg = Color.white;

                _speedoVisible = false; _speedoHideOnFoot = true; _speedoUseMph = false;
                _speedoArcadeMode = false; _speedoShowRedZone = true; _speedoShowGear = true;
                _speedoShowUnit = true; _speedoShowTicks = true; _speedoShowNumbers = true;
                _speedoX = -1f; _speedoY = -1f; _speedoSize = 200f; _speedoMaxSpeed = 180f;
                _speedoArcStart = 220f; _speedoArcEnd = 320f; _speedoThickness = 10f; _speedoArcadeBoost = 0.15f;
                _speedoBg = new Color(0.05f, 0.05f, 0.05f, 0.92f); _speedoRingOuter = new Color(0.15f, 0.15f, 0.18f, 1);
                _speedoTrackBg = new Color(0.1f, 0.1f, 0.12f, 1); _speedoTrackFill = new Color(0.2f, 0.5f, 1, 1);
                _speedoRedZone = new Color(0.9f, 0.1f, 0.1f, 0.55f); _speedoNeedle = new Color(0.95f, 0.1f, 0.1f, 1);
                _speedoNeedleBase = new Color(0.6f, 0.6f, 0.6f, 1); _speedoTickMaj = new Color(0.3f, 0.6f, 1, 1);
                _speedoTickMin = new Color(0.2f, 0.4f, 0.8f, 0.8f); _speedoNumbers = new Color(0.3f, 0.6f, 1, 1);
                _speedoUnit = new Color(0.3f, 0.6f, 1, 0.8f); _speedoGearBg = new Color(0.2f, 0.5f, 1, 1);
                _speedoGearText = Color.black;

                _rpmArcVisible = false; _rpmArcStartOffset = 0f; _rpmArcSweep = 320f;
                _rpmArcThickness = 7f; _rpmArcGap = 6f; _rpmArcShowRedZone = true; _rpmMax = 9000f;
                _rpmArcBg = new Color(0.1f, 0.1f, 0.12f, 1); _rpmArcFill = new Color(0.1f, 0.9f, 0.3f, 1);
                _rpmArcRedZone = new Color(0.9f, 0.1f, 0.1f, 0.8f);
                _speedoCachedSize = -1f;
            }

            // ── Lifecycle ─────────────────────────────────────────────────────
            void Awake()
            {
                _sessionStart = Time.realtimeSinceStartup;
                _blur = AdvancedHUDPlugin.Settings.Bind("Appearance", "BackdropBlur", false, "Blur widget backgrounds.");
                _plainAlpha = AdvancedHUDPlugin.Settings.Bind("Appearance", "BackgroundAlpha", 0.75f, new ConfigDescription("Opacity.", new AcceptableValueRange<float>(0f, 1f)));
                _blurAlpha = AdvancedHUDPlugin.Settings.Bind("Appearance", "BlurBackgroundAlpha", 1f, new ConfigDescription("Opacity with blur.", new AcceptableValueRange<float>(0f, 1f)));

                int sw = Mathf.RoundToInt(Screen.width / _scale.ResolveScale());
                int sh = Mathf.RoundToInt(Screen.height / _scale.ResolveScale());
                _speedoX = sw / 2f - _speedoSize / 2f;
                _speedoY = sh - _speedoSize - 20f;

                var opts = new LegacyUIWindowOptions
                {
                    Draggable = true,
                    ClampToScreen = true,
                    ShowCloseButton = false,
                    FadeWhileDragging = true,
                    DragAlpha = 0.55f,
                    BackgroundAlpha = _plainAlpha.Value,
                    BackdropBlur = _blur.Value,
                    BlurTintAlpha = 0.75f,
                    InputBlockMode = LegacyUIInputBlockMode.Window,
                };

                _windows = new LegacyUIWindow[WIDGET_COUNT];
                _windows[W_VEHICLE] = new LegacyUIWindow("Simple Speedometer", new Rect(20, sh - 285, 260, 265), opts);
                _windows[W_HEALTH] = new LegacyUIWindow("Health", new Rect(20, 20, 240, 165), opts);
                _windows[W_WEAPONS] = new LegacyUIWindow("Weapons", new Rect(sw - 260, 20, 240, 240), opts);
                _windows[W_POSITION] = new LegacyUIWindow("Position", new Rect(sw - 260, 270, 240, 235), opts);
                _windows[W_PERF] = new LegacyUIWindow("Performance", new Rect(sw - 260, sh - 210, 240, 190), opts);
                _windows[W_SESSION] = new LegacyUIWindow("Session", new Rect(sw / 2 - 110, sh - 110, 220, 90), opts);
                _windows[W_CLOCK] = new LegacyUIWindow("Clock", new Rect(sw / 2 - 110, 20, 220, 90), opts);
                _windows[W_SPEEDO] = new LegacyUIWindow("Custom Speedometer", new Rect(0, 0, 0, 0), opts);
                foreach (var w in _windows) w.Visible = false;

                _settingsWin = new LegacyUIWindow("⚙  AdvancedHUD",
                    new Rect(sw / 2 - 170, sh / 2 - 240, 340, 480),
                    new LegacyUIWindowOptions
                    {
                        Draggable = true,
                        ClampToScreen = true,
                        ShowCloseButton = true,
                        FadeWhileDragging = true,
                        DragAlpha = 0.6f,
                        BackgroundAlpha = 0.95f,
                        InputBlockMode = LegacyUIInputBlockMode.Window,
                    });
                _settingsWin.Visible = false;

                _settingsScroll = new LegacyUIScrollView(new Rect(0, 0, 340, 440))
                { Padding = 6f, ShowHorizontalScrollbar = false, ShowVerticalScrollbar = true, DrawBackground = false };

                // Загружаем сохранённые настройки при старте
                LoadSettings();
                _lastSnapshot = SerializeSettings(CaptureSettings());
                _backdrop = LegacyBclBlur.Create(gameObject);
                _settingsWin.Closed += SaveSettings;
                _cursorOwner = new GameObject("AdvancedHUD.SettingsCursor");
                _cursorOwner.SetActive(false);
                _cursorOwner.transform.SetParent(transform, false);
                _cursorOwner.AddComponent<CursorRequred>();
            }

            internal void ToggleMenu()
            {
                if (!LegacyHelpers.IsGameplayRunning) return;
                _settingsWin.Visible = !_settingsWin.Visible;
                if (!_settingsWin.Visible) SaveSettings();
            }

            void OnDisable()
            {
                if (_windows != null) SaveSettings();
                RestoreGamePointer();
            }

            void RestoreGamePointer()
            {
                if (_ownsPointerVisibility && _gamePointer) _gamePointer.SetActive(true);
                _ownsPointerVisibility = false;
                _gamePointer = null;
            }

            void Update()
            {
                bool gameplay = LegacyHelpers.IsGameplayRunning;
                if (_cursorOwner && _cursorOwner.activeSelf != (gameplay && _settingsWin.Visible))
                    _cursorOwner.SetActive(gameplay && _settingsWin.Visible);
                if (Time.unscaledTime >= _saveAt) SaveSettings();
                if (!gameplay)
                {
                    RestoreGamePointer();
                    return;
                }

                if (_windows[W_POSITION].Visible) UpdatePositionCache(GetPlayer());
                UpdateYaw();

                // ── Скрытие/показ прицела игры при включении кастомного ──
                if (_crosshairEnabled)
                {
                    if (!_gamePointer) _gamePointer = GameObject.Find("WeaponePointer_UI");
                    if (_gamePointer && _gamePointer.activeSelf)
                    {
                        _ownsPointerVisibility = true;
                        _gamePointer.SetActive(false);
                    }
                }
                else RestoreGamePointer();

                // ── Raycast: смотрим на врага? ───────────────────────
                _crosshairOnEnemy = false;
                if (false && _crosshairEnabled && _crosshairEnemyHighlight)
                {
                    Camera cam = Camera.main;
                    if (cam == null) foreach (var c in Camera.allCameras) { if (c.enabled) { cam = c; break; } }
                    if (cam != null)
                    {
                        Ray ray = cam.ScreenPointToRay(new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f));
                        RaycastHit hit;
                        if (Physics.Raycast(ray, out hit, 300f))
                        {
                            GameObject hitGo = hit.collider.gameObject;
                            // Проверяем по тегу, имени и компоненту PlayerControl
                            string hitName = hitGo.name.ToLower();
                            string hitTag = hitGo.tag;
                            bool isEnemy = hitTag == "Player" || hitTag == "NPC" || hitTag == "Enemy"
                                || hitName.Contains("player") || hitName.Contains("human")
                                || hitName.Contains("npc") || hitName.Contains("enemy")
                                || hitName.Contains("male") || hitName.Contains("female");
                            // Дополнительно — ищем PlayerControl через reflection
                            if (!isEnemy && t_PlayerControl != null)
                                isEnemy = hitGo.GetComponent(t_PlayerControl) != null
                                       || hitGo.GetComponentInParent(t_PlayerControl) != null;
                            _crosshairOnEnemy = isEnemy;
                        }
                    }
                }
                _crosshairCurrentColor = (_crosshairEnemyHighlight && _crosshairOnEnemy)
                    ? Color.red
                    : _crosshairColor;

                // ── Дамп объектов прицела (один раз через 3 сек после старта) ──
                if (!_crosshairDumpDone)
                {
                    _crosshairDumpTimer += Time.unscaledDeltaTime;
                    if (_crosshairDumpTimer >= 3f)
                    {
                        _crosshairDumpDone = true;
                        AdvancedHUDPlugin.Log.LogInfo("[AdvancedHUD] === CROSSHAIR DUMP START ===");

                        // 1) Поиск по имени — широкий список ключевых слов
                        string[] keywords = { "cross", "reticle", "cursor", "aim", "sight",
                                              "target", "hud", "weapon", "gun", "shoot",
                                              "fire", "icon", "ui_", "dot", "mark" };
                        foreach (var go in FindObjectsOfType<GameObject>())
                        {
                            string n = go.name.ToLower();
                            foreach (var kw in keywords)
                            {
                                if (n.Contains(kw))
                                {
                                    AdvancedHUDPlugin.Log.LogInfo("[AdvancedHUD] NAME: \"" + go.name
                                        + "\" active=" + go.activeSelf
                                        + " path=" + GetGameObjectPath(go));
                                    break;
                                }
                            }
                        }

                        // 2) Поиск всех UnityEngine.UI.Image — прицел скорее всего Image
                        AdvancedHUDPlugin.Log.LogInfo("[AdvancedHUD] --- UI.Image objects ---");
                        foreach (var img in FindObjectsOfType<UnityEngine.UI.Image>())
                        {
                            string n = img.name.ToLower();
                            string path = GetGameObjectPath(img.gameObject);
                            // Логируем только короткие пути (не глубоко вложенные)
                            int depth = path.Split('/').Length;
                            if (depth <= 5)
                                AdvancedHUDPlugin.Log.LogInfo("[AdvancedHUD] IMAGE: \"" + img.name
                                    + "\" active=" + img.gameObject.activeSelf
                                    + " path=" + path);
                        }

                        AdvancedHUDPlugin.Log.LogInfo("[AdvancedHUD] === CROSSHAIR DUMP END ===");
                    }
                }

                if (_speedoArcadeMode)
                {
                    _arcadeNoiseTimer -= Time.unscaledDeltaTime;
                    if (_arcadeNoiseTimer <= 0f) { _arcadeNoise = UnityEngine.Random.Range(-2f, 2f); _arcadeNoiseTimer = 0.18f; }
                }

                _fpsFrames++; _totalFrames++;
                float dt = Time.unscaledDeltaTime;
                if (dt > 0f && 1f / dt < 30f) _lowFrames++;
                _fpsTimer += dt;
                if (_fpsTimer >= 1f)
                {
                    _fps = _fpsFrames / _fpsTimer;
                    _frameTimeMs = (_fpsTimer / _fpsFrames) * 1000f;
                    _lowFpsPct = _totalFrames > 0 ? _lowFrames / (float)_totalFrames * 100f : 0f;
                    _fpsFrames = _lowFrames = _totalFrames = 0; _fpsTimer = 0f;
                }
            }

            static string GetGameObjectPath(GameObject go)
            {
                string path = go.name;
                var t = go.transform.parent;
                while (t != null) { path = t.name + "/" + path; t = t.parent; }
                return path;
            }

            void UpdateYaw()
            {
                if (Camera.main != null) { _yaw = Camera.main.transform.eulerAngles.y; return; }
                foreach (var c in Camera.allCameras)
                    if (c != null && c.isActiveAndEnabled) { _yaw = c.transform.eulerAngles.y; return; }
            }

            void OnGUI()
            {
                if (!LegacyHelpers.IsGameplayRunning) return;
                var inputEvent = Event.current.type;
                if (inputEvent == EventType.MouseUp || inputEvent == EventType.MouseDrag ||
                    inputEvent == EventType.MouseDown || inputEvent == EventType.KeyUp || inputEvent == EventType.ScrollWheel)
                    _saveAt = Time.unscaledTime + 0.4f;
                if (_backdrop) _backdrop.EnableBlur = _blur.Value;
                for (int i = 0; i < W_SPEEDO; i++) _windows[i].Title = T(WIDGET_NAMES[i]);
                foreach (var window in _windows)
                { window.Options.BackdropBlur = _blur.Value; window.Options.BlurTintAlpha = 0.75f; window.Options.BackgroundAlpha = _blur.Value ? _blurAlpha.Value : _plainAlpha.Value; }
                using (new LegacyUIGuiScope(-10000, _scale, null, _backdrop))
                {
                    if (_compassVisible) DrawCompass();
                    object player = GetPlayer();
                    object car = player != null ? GetCar(player) : null;
                    if (_windows[W_VEHICLE].Visible) _windows[W_VEHICLE].Draw(r => DrawVehicle(r, car));
                    if (_windows[W_HEALTH].Visible) _windows[W_HEALTH].Draw(r => DrawHealth(r, player, car));
                    if (_windows[W_WEAPONS].Visible) _windows[W_WEAPONS].Draw(r => DrawWeapons(r, player));
                    if (_windows[W_POSITION].Visible) _windows[W_POSITION].Draw(r => DrawPosition(r, player));
                    if (_windows[W_PERF].Visible) _windows[W_PERF].Draw(r => DrawPerf(r));
                    if (_windows[W_SESSION].Visible) _windows[W_SESSION].Draw(r => DrawSession(r));
                    if (_windows[W_CLOCK].Visible) _windows[W_CLOCK].Draw(r => LegacyUI.Title(r, DateTime.Now.ToString("HH:mm:ss")));
                    if (_speedoVisible) DrawSpeedometer(car);
                    if (_settingsWin.IsRendered) _settingsWin.Draw(DrawSettings);
                }
                // Прицел рисуем вне scope — нужны реальные пиксели экрана
                if (_crosshairEnabled && Event.current.type == EventType.Repaint)
                    DrawCrosshair();
            }

            // ── GL helpers ───────────────────────────────────────────────────
            static Material _glMat;
            static Material GetGLMat()
            {
                if (_glMat != null) return _glMat;
                var shader = Shader.Find("Hidden/Internal-Colored") ?? Shader.Find("UI/Default");
                _glMat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                _glMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                _glMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                _glMat.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
                _glMat.SetInt("_ZWrite", 0);
                return _glMat;
            }

            static Vector3 GUIToGL(float x, float y)
            {
                float scale = LegacyUI.Scale > 0f ? LegacyUI.Scale : 1f;
                return new Vector3(x * scale / Screen.width * 2f - 1f, -y * scale / Screen.height * 2f + 1f, 0f);
            }

            void DrawArc(float cx, float cy, float rO, float rI, float aS, float aSw, Color col, int steps = 80)
            {
                if (Event.current.type != EventType.Repaint || Mathf.Abs(aSw) < 0.1f || rO <= 0f) return;
                GetGLMat().SetPass(0); GL.PushMatrix(); GL.LoadProjectionMatrix(Matrix4x4.identity); GL.modelview = Matrix4x4.identity;
                GL.Begin(GL.TRIANGLES); GL.Color(col);
                float step = aSw / steps;
                for (int i = 0; i < steps; i++)
                {
                    float a1 = (aS + step * i) * Mathf.Deg2Rad;
                    float a2 = (aS + step * (i + 1)) * Mathf.Deg2Rad;
                    float s1 = Mathf.Sin(a1), c1 = -Mathf.Cos(a1), s2 = Mathf.Sin(a2), c2 = -Mathf.Cos(a2);
                    GL.Vertex(GUIToGL(cx + s1 * rO, cy + c1 * rO)); GL.Vertex(GUIToGL(cx + s2 * rO, cy + c2 * rO)); GL.Vertex(GUIToGL(cx + s1 * rI, cy + c1 * rI));
                    GL.Vertex(GUIToGL(cx + s1 * rI, cy + c1 * rI)); GL.Vertex(GUIToGL(cx + s2 * rO, cy + c2 * rO)); GL.Vertex(GUIToGL(cx + s2 * rI, cy + c2 * rI));
                }
                GL.End(); GL.PopMatrix();
            }

            void DrawNeedle(float cx, float cy, float angle, float len, float w, Color col)
            {
                if (Event.current.type != EventType.Repaint) return;
                float rad = angle * Mathf.Deg2Rad, sA = Mathf.Sin(rad), cA = -Mathf.Cos(rad);
                float px = cA * w * 0.5f, py = sA * w * 0.5f;
                GetGLMat().SetPass(0); GL.PushMatrix(); GL.LoadProjectionMatrix(Matrix4x4.identity); GL.modelview = Matrix4x4.identity;
                GL.Begin(GL.TRIANGLES); GL.Color(col);
                GL.Vertex(GUIToGL(cx + sA * len, cy + cA * len));
                GL.Vertex(GUIToGL(cx - sA * len * 0.15f + px, cy - cA * len * 0.15f + py));
                GL.Vertex(GUIToGL(cx - sA * len * 0.15f - px, cy - cA * len * 0.15f - py));
                GL.End(); GL.PopMatrix();
            }

            void DrawTick(float cx, float cy, float angle, float rI, float rO, float w, Color col)
            {
                if (Event.current.type != EventType.Repaint) return;
                float rad = angle * Mathf.Deg2Rad, sA = Mathf.Sin(rad), cA = -Mathf.Cos(rad);
                float px = cA * w * 0.5f, py = sA * w * 0.5f;
                GetGLMat().SetPass(0); GL.PushMatrix(); GL.LoadProjectionMatrix(Matrix4x4.identity); GL.modelview = Matrix4x4.identity;
                GL.Begin(GL.TRIANGLES); GL.Color(col);
                GL.Vertex(GUIToGL(cx + sA * rO + px, cy + cA * rO + py)); GL.Vertex(GUIToGL(cx + sA * rO - px, cy + cA * rO - py)); GL.Vertex(GUIToGL(cx + sA * rI + px, cy + cA * rI + py));
                GL.Vertex(GUIToGL(cx + sA * rI + px, cy + cA * rI + py)); GL.Vertex(GUIToGL(cx + sA * rO - px, cy + cA * rO - py)); GL.Vertex(GUIToGL(cx + sA * rI - px, cy + cA * rI - py));
                GL.End(); GL.PopMatrix();
            }

            // ── Спидометр ─────────────────────────────────────────────────────
            void EnsureSpeedoStyles()
            {
                if (Mathf.Approximately(_speedoCachedSize, _speedoSize)) return;
                _speedoCachedSize = _speedoSize;
                float r = _speedoSize / 2f;
                _speedoStyleNum = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = Mathf.RoundToInt(r * 0.11f) };
                _speedoStyleUnit = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = Mathf.RoundToInt(r * 0.10f) };
                _speedoStyleGear = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = Mathf.RoundToInt(r * 0.38f) };
                _rpmLabelStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = Mathf.Max(8, Mathf.RoundToInt(r * 0.09f)) };
                _speedoStyleSpeedNum = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = Mathf.Max(12, Mathf.RoundToInt(r * 0.28f)) };
            }

            void DrawSpeedometer(object car)
            {
                bool isRepaint = Event.current.type == EventType.Repaint;
                bool isMouse = Event.current.type == EventType.MouseDown || Event.current.type == EventType.MouseDrag || Event.current.type == EventType.MouseUp;
                if (!isRepaint && !isMouse) return;
                EnsureSpeedoStyles();
                if (_speedoStyleNum == null) return;
                if (_speedoHideOnFoot && car == null) return;

                float scale = LegacyUI.Scale > 0f ? LegacyUI.Scale : 1f;
                float size = _speedoSize;
                if (_speedoX < 0f) { _speedoX = Screen.width / scale / 2f - size / 2f; _speedoY = Screen.height / scale - size - 20f; }

                Rect speRect = new Rect(_speedoX, _speedoY, size, size);
                if (Event.current.type == EventType.MouseDown && speRect.Contains(Event.current.mousePosition))
                { _speedoDragging = true; _speedoDragOffset = Event.current.mousePosition - new Vector2(_speedoX, _speedoY); Event.current.Use(); }
                if (_speedoDragging)
                {
                    if (Event.current.type == EventType.MouseDrag)
                    { Vector2 np = Event.current.mousePosition - _speedoDragOffset; _speedoX = Mathf.Clamp(np.x, 0f, Screen.width / scale - size); _speedoY = Mathf.Clamp(np.y, 0f, Screen.height / scale - size); Event.current.Use(); }
                    if (Event.current.type == EventType.MouseUp) { _speedoDragging = false; Event.current.Use(); }
                }
                if (!isRepaint) return;

                float r = size / 2f, cx = _speedoX + r, cy = _speedoY + r;

                float speedKmh = 0f, rpm = 0f;
                if (car != null)
                {
                    var rb = GetVal(f_body, car) as Rigidbody;
                    if (rb != null) speedKmh = rb.velocity.magnitude * 3.6f;
                    object phCar = GetVal(f_ph_car, car);
                    if (phCar != null) { object eng = GetVal(f_engine, phCar); if (eng != null) { object rv = GetVal(f_rpm, eng); if (rv != null) try { rpm = Convert.ToSingle(rv); } catch { } } }
                }

                float displaySpeed = speedKmh;
                if (_speedoArcadeMode)
                {
                    float raw = speedKmh, final = raw;
                    if (raw > 30f) final = raw * 1.05f;
                    if (raw > 50f) final = raw * 1.1f;
                    if (raw > 70f) final = raw * 1.12f;
                    if (raw > 90f) final = raw * 1.14f;
                    if (raw > 140f) final = raw * 1.26f;
                    if (raw > 170f) final = raw * 1.35f;
                    if (raw > 200f) final = final * 1.34f;
                    if (raw > 260f) final = raw * 1.341f;
                    displaySpeed = Mathf.Max(0f, final + _arcadeNoise);
                }

                string gear = "N";
                if (displaySpeed >= 1f) gear = "1";
                if (displaySpeed >= 30f) gear = "2";
                if (displaySpeed >= 60f) gear = "3";
                if (displaySpeed >= 100f) gear = "4";
                if (displaySpeed >= 150f) gear = "5";
                if (displaySpeed >= 220f) gear = "6";

                float speedDisplay = _speedoUseMph ? displaySpeed * 0.621371f : displaySpeed;
                float maxDisp = _speedoUseMph ? _speedoMaxSpeed * 0.621371f : _speedoMaxSpeed;
                string unitStr = _speedoUseMph ? LegacyLocalizer.Text("mph", "миль/ч") : LegacyLocalizer.Text("km/h", "км/ч");
                float speedFrac = Mathf.Clamp01(speedDisplay / Mathf.Max(1f, maxDisp));
                float rpmFrac = Mathf.Clamp01(rpm / Mathf.Max(1f, _rpmMax));

                // RPM-дуга
                if (_rpmArcVisible)
                {
                    float rpmROut = r + _rpmArcGap + _rpmArcThickness;
                    float rpmRIn = r + _rpmArcGap;
                    float rpmStart = _speedoArcStart + _rpmArcStartOffset;
                    DrawArc(cx, cy, rpmROut, rpmRIn, rpmStart, _rpmArcSweep, _rpmArcBg, 120);
                    if (_rpmArcShowRedZone) { float rs = _rpmArcSweep * 0.80f; DrawArc(cx, cy, rpmROut, rpmRIn, rpmStart + rs, _rpmArcSweep - rs, _rpmArcRedZone, 40); }
                    if (rpmFrac > 0.001f) DrawArc(cx, cy, rpmROut, rpmRIn, rpmStart, _rpmArcSweep * rpmFrac, _rpmArcFill, Mathf.Max(4, Mathf.RoundToInt(100 * rpmFrac)));
                    if (_rpmLabelStyle != null)
                    {
                        float rpmRMid = r + _rpmArcGap + _rpmArcThickness * 0.5f;
                        float rpmGapMid = rpmStart + _rpmArcSweep + (360f - _rpmArcSweep) * 0.5f;
                        float rlw = r * 0.32f, rlh = r * 0.18f;
                        _rpmLabelStyle.normal.textColor = _rpmArcFill;
                        GUI.Label(new Rect(cx + Mathf.Sin(rpmGapMid * Mathf.Deg2Rad) * rpmRMid - rlw * 0.5f,
                                          cy - Mathf.Cos(rpmGapMid * Mathf.Deg2Rad) * rpmRMid - rlh * 0.5f, rlw, rlh), "RPM", _rpmLabelStyle);
                    }
                }

                // Спидометр
                DrawArc(cx, cy, r, r - 4f, 0f, 360f, _speedoRingOuter, 72);
                DrawArc(cx, cy, r - 4f, 0f, 0f, 360f, _speedoBg, 72);
                float trackR = r * 0.82f, trackW = _speedoThickness;
                DrawArc(cx, cy, trackR, trackR - trackW, _speedoArcStart, _speedoArcEnd, _speedoTrackBg, 120);
                if (_speedoShowRedZone) { float rs = _speedoArcEnd * 0.80f; DrawArc(cx, cy, trackR, trackR - trackW, _speedoArcStart + rs, _speedoArcEnd - rs, _speedoRedZone, 40); }
                if (speedFrac > 0.001f) DrawArc(cx, cy, trackR, trackR - trackW, _speedoArcStart, _speedoArcEnd * speedFrac, _speedoTrackFill, Mathf.Max(4, Mathf.RoundToInt(90 * speedFrac)));

                if (_speedoShowTicks || _speedoShowNumbers)
                {
                    int majorCount = 9, minorPer = 4;
                    float tickROut = r * 0.78f, tickRMaj = r * 0.69f, tickRMin = r * 0.73f, numR = r * 0.58f;
                    for (int i = 0; i <= majorCount * (minorPer + 1); i++)
                    {
                        bool isMajor = i % (minorPer + 1) == 0;
                        float frac = i / (float)(majorCount * (minorPer + 1));
                        float deg = _speedoArcStart + _speedoArcEnd * frac;
                        float sinA = Mathf.Sin(deg * Mathf.Deg2Rad), cosA = -Mathf.Cos(deg * Mathf.Deg2Rad);
                        if (_speedoShowTicks) DrawTick(cx, cy, deg, isMajor ? tickRMaj : tickRMin, tickROut, isMajor ? 2.5f : 1.5f, isMajor ? _speedoTickMaj : _speedoTickMin);
                        if (_speedoShowNumbers && isMajor)
                        {
                            float val = maxDisp * (i / (minorPer + 1)) / majorCount;
                            float nw = r * 0.28f, nh = r * 0.18f;
                            _speedoStyleNum.normal.textColor = _speedoNumbers;
                            GUI.Label(new Rect(cx + sinA * numR - nw / 2f, cy + cosA * numR - nh / 2f, nw, nh), Mathf.RoundToInt(val).ToString(), _speedoStyleNum);
                        }
                    }
                }

                float needleAngle = _speedoArcStart + _speedoArcEnd * speedFrac, needleLen = r * 0.70f;
                DrawNeedle(cx, cy, needleAngle, needleLen, 4f, new Color(0, 0, 0, 0.5f));
                DrawNeedle(cx, cy, needleAngle, needleLen, 2.5f, _speedoNeedle);
                DrawArc(cx, cy, r * 0.08f, 0f, 0f, 360f, _speedoNeedleBase, 20);

                // ── Крупное число скорости в центре внизу ──
                if (_speedoStyleSpeedNum != null)
                {
                    _speedoStyleSpeedNum.normal.textColor = _speedoTrackFill;
                    GUI.Label(new Rect(cx - r * 0.45f, cy + r * 0.18f, r * 0.9f, r * 0.35f),
                              Mathf.RoundToInt(speedDisplay).ToString(), _speedoStyleSpeedNum);
                }

                if (_speedoShowUnit) { _speedoStyleUnit.normal.textColor = _speedoUnit; GUI.Label(new Rect(cx - r * 0.3f, cy + r * 0.52f, r * 0.6f, r * 0.18f), unitStr, _speedoStyleUnit); }
                if (_speedoShowGear)
                {
                    float gr = r * 0.22f;
                    DrawArc(cx, cy - r * 0.08f, gr, 0f, 0f, 360f, _speedoGearBg, 24);
                    _speedoStyleGear.normal.textColor = _speedoGearText;
                    GUI.Label(new Rect(cx - gr, cy - r * 0.08f - gr, gr * 2f, gr * 2f), gear, _speedoStyleGear);
                }
            }

            // ── Компас ────────────────────────────────────────────────────────
            void EnsureCompassStyles()
            {
                if (!Mathf.Approximately(_cCachedBig, _fontSizeBig)) { _cCachedBig = _fontSizeBig; _cStyleBig = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = Mathf.RoundToInt(_fontSizeBig) }; }
                if (!Mathf.Approximately(_cCachedSmall, _fontSizeSmall)) { _cCachedSmall = _fontSizeSmall; _cStyleSmall = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = Mathf.RoundToInt(_fontSizeSmall) }; }
                if (!Mathf.Approximately(_cCachedDeg, _fontSizeDeg)) { _cCachedDeg = _fontSizeDeg; _cStyleDeg = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = Mathf.RoundToInt(_fontSizeDeg) }; }
            }

            void DrawCompass()
            {
                if (Event.current.type == EventType.Repaint) EnsureCompassStyles();
                if (_cStyleBig == null || Event.current.type != EventType.Repaint) return;
                float scale = LegacyUI.Scale > 0f ? LegacyUI.Scale : 1f;
                float cx = Screen.width / scale / 2f + _compassX, barX = cx - _compassWidth / 2f, barY = _compassY;
                var background = new Rect(barX, barY, _compassWidth, _compassHeight);
                bool blurred = _blur.Value && _backdrop && _backdrop.Draw(background);
                float alpha = blurred ? 0.75f * _blurAlpha.Value : _plainAlpha.Value;
                GUI.color = new Color(_colorBar.r, _colorBar.g, _colorBar.b, alpha);
                GUI.DrawTexture(background, Texture2D.whiteTexture);
                GUI.color = Color.white;
                if (_showBorder)
                {
                    float t = _borderThickness; GUI.color = _colorBorder;
                    GUI.DrawTexture(new Rect(barX, barY, _compassWidth, t), Texture2D.whiteTexture);
                    GUI.DrawTexture(new Rect(barX, barY + _compassHeight - t, _compassWidth, t), Texture2D.whiteTexture);
                    GUI.DrawTexture(new Rect(barX, barY, t, _compassHeight), Texture2D.whiteTexture);
                    GUI.DrawTexture(new Rect(barX + _compassWidth - t, barY, t, _compassHeight), Texture2D.whiteTexture);
                    GUI.color = Color.white;
                }
                for (int angle = -180; angle <= 180; angle++)
                {
                    float worldAngle = (_yaw + angle + 360f) % 360f;
                    float screenX = cx + (angle / (_fieldOfView / 2f)) * (_compassWidth / 2f);
                    if (screenX < barX + 2f || screenX > barX + _compassWidth - 2f) continue;
                    int wa = Mathf.RoundToInt(worldAngle) % 360;
                    bool isN = wa == 0, isCard = wa == 90 || wa == 180 || wa == 270;
                    bool isBig = wa % Mathf.Max(1, Mathf.RoundToInt(_degreeStep)) == 0, is10 = wa % 10 == 0;
                    if (_showCardinals && (isN || isCard))
                    {
                        string lbl = isN ? LegacyLocalizer.Text("N", "С") : wa == 90 ? LegacyLocalizer.Text("E", "В") : wa == 180 ? LegacyLocalizer.Text("S", "Ю") : LegacyLocalizer.Text("W", "З");
                        _cStyleBig.normal.textColor = isN ? _colorNorth : _colorCardinal;
                        GUI.Label(new Rect(screenX - 20f, barY, 40f, _compassHeight), lbl, _cStyleBig);
                        if (_showTickLines) { GUI.color = isN ? _colorNorth : _colorTickBig; GUI.DrawTexture(new Rect(screenX - 1f, barY, 2f, _compassHeight * 0.55f), Texture2D.whiteTexture); GUI.color = Color.white; }
                    }
                    else if (_showDegrees && isBig)
                    {
                        _cStyleSmall.normal.textColor = _colorDegree;
                        GUI.Label(new Rect(screenX - 18f, barY, 36f, _compassHeight), wa + "°", _cStyleSmall);
                        if (_showTickLines) { GUI.color = _colorTickBig; GUI.DrawTexture(new Rect(screenX - 1f, barY + _compassHeight * 0.55f, 1f, _compassHeight * 0.45f), Texture2D.whiteTexture); GUI.color = Color.white; }
                    }
                    else if (_showTickLines && is10)
                    { GUI.color = _colorTickSmall; GUI.DrawTexture(new Rect(screenX, barY + _compassHeight * 0.72f, 1f, _compassHeight * 0.28f), Texture2D.whiteTexture); GUI.color = Color.white; }
                }
                if (_showMarkerLine) { GUI.color = _colorMarker; GUI.DrawTexture(new Rect(cx - 1f, barY, 2f, _compassHeight), Texture2D.whiteTexture); GUI.DrawTexture(new Rect(cx - 5f, barY + _compassHeight, 10f, 6f), Texture2D.whiteTexture); GUI.color = Color.white; }
                if (_showCurrentDeg) { _cStyleDeg.normal.textColor = _colorCurrentDeg; GUI.Label(new Rect(cx - 35f, barY + _compassHeight + 6f, 70f, 24f), Mathf.RoundToInt(_yaw) + "°", _cStyleDeg); }
            }

            // ── HUD виджеты ───────────────────────────────────────────────────
            void DrawVehicle(Rect content, object car)
            {
                LegacyUILayout ui = new LegacyUILayout(content, 5f);
                float speed = 0f;
                if (car != null) { var rb = GetVal(f_body, car) as Rigidbody; if (rb != null) speed = rb.velocity.magnitude * 3.6f; }
                if (_speedTheme == null) { _speedTheme = new LegacyUITheme(); _speedTheme.Styles.Title.fontSize = 38; _speedTheme.Styles.Title.alignment = TextAnchor.MiddleCenter; }
                using (LegacyUI.WithTheme(_speedTheme)) LegacyUI.Title(ui.Row(52f), $"{speed:F0} " + LegacyLocalizer.Text("km/h", "км/ч"));
                string gear = "N"; float rpm = 0f; string engineStr = "—";
                if (car != null)
                {
                    object phCar = GetVal(f_ph_car, car);
                    if (phCar != null)
                    {
                        object eng = GetVal(f_engine, phCar); if (eng != null)
                        {
                            object rv = GetVal(f_rpm, eng); if (rv != null) try { rpm = Convert.ToSingle(rv); } catch { }
                            object gv = GetVal(f_cur_gear, eng); if (gv != null) { int g = 0; try { g = Convert.ToInt32(gv); } catch { } gear = g < 0 ? "R" : g == 0 ? "N" : g.ToString(); }
                            object sv = GetVal(f_cur_state, eng); if (sv != null) { int s = 0; try { s = Convert.ToInt32(sv); } catch { } if (s == 0) engineStr = T("Off"); else if (s == 1) engineStr = T("Starting"); else if (s == 2) engineStr = T("On"); }
                        }
                    }
                }
                LegacyUI.Label(ui.Row(20f), T("Gear") + $":    {gear}");
                LegacyUI.Label(ui.Row(20f), T("RPM") + $":     {rpm:F0}");
                LegacyUI.ProgressBar(ui.Row(16f), rpm, 0d, 9000f);
                float nitro = 1f;
                if (car != null) { object nv = GetVal(f_azot_mul, car); if (nv != null) try { nitro = Convert.ToSingle(nv); } catch { } }
                LegacyUI.Label(ui.Row(20f), T("Nitro") + $":   {nitro:F1}x");
                LegacyUI.Label(ui.Row(20f), T("Engine") + $":  {engineStr}");
            }

            void DrawHealth(Rect content, object player, object car)
            {
                LegacyUILayout ui = new LegacyUILayout(content, 5f);
                float pHp = 0f; if (player != null) { object v = GetVal(f_live, player); if (v != null) try { pHp = Convert.ToSingle(v); } catch { } }
                LegacyUI.Label(ui.Row(20f), T("Player") + $":  {pHp:F0} / 100"); LegacyUI.ProgressBar(ui.Row(16f), pHp, 0d, 100f);
                ui.Space(6f);
                float cHp = 0f; if (car != null) { object v = GetVal(f_live, car); if (v != null) try { cHp = Convert.ToSingle(v); } catch { } }
                LegacyUI.Label(ui.Row(20f), T("Car") + $":     {cHp:F0} / 100"); LegacyUI.ProgressBar(ui.Row(16f), cHp, 0d, 100f);
            }

            void DrawWeapons(Rect content, object player)
            { _weaponsScroll.ViewRect = content; _weaponsScroll.Draw(inner => DrawWeaponsContent(inner, player)); }

            void DrawWeaponsContent(Rect content, object player)
            {
                LegacyUILayout ui = new LegacyUILayout(content, 4f);
                if (player == null) { LegacyUI.MiniHint(ui.Row(20f), T("No player")); return; }
                var list = GetVal(f_weapones, player) as System.Collections.IList;
                object curObj = GetVal(f_selectWeapone, player);
                int curId = -1; if (curObj is UnityEngine.Object uo) curId = uo.GetInstanceID();
                if (list == null) { LegacyUI.MiniHint(ui.Row(20f), T("No data")); return; }
                for (int i = 0; i < list.Count; i++)
                {
                    object w = list[i]; if (w == null) continue;
                    object typeObj = WalkField(w, "type"); string wName = typeObj?.ToString() ?? "?";
                    if (wName == "Player_Hand" || wName == "Unknow" || wName == "?" || wName == "Unknown") continue;
                    if (wName.StartsWith("Player_")) wName = wName.Substring(7);
                    object ammoVal = WalkField(w, "totalBulletsCount") ?? WalkField(w, "ammo") ?? WalkField(w, "ammoCount") ?? WalkField(w, "count");
                    string ammo = ammoVal != null ? ammoVal.ToString() : "∞";
                    bool isCur = curId >= 0 && w is UnityEngine.Object wo2 && wo2.GetInstanceID() == curId;
                    string line = (isCur ? "▶ " : "  ") + wName + "  [" + ammo + "]";
                    if (isCur) using (LegacyUI.WithTheme(GetHighlightTheme())) LegacyUI.Label(ui.Row(20f), line);
                    else LegacyUI.Label(ui.Row(20f), line);
                }
            }

            LegacyUITheme _highlightTheme;
            LegacyUITheme GetHighlightTheme()
            {
                if (_highlightTheme != null) return _highlightTheme;
                var p = new LegacyUIPalette { Text = Color.yellow, TextBright = Color.yellow };
                return _highlightTheme = new LegacyUITheme(p);
            }

            void UpdatePositionCache(object player)
            {
                if (Time.frameCount - _posCacheFrame < 10) return;
                _posCacheFrame = Time.frameCount;
                _cachedPlayerPos = Vector3.zero;
                if (player != null)
                {
                    object v = GetVal(f_body_pos, player);
                    if (v is Vector3 vp && vp != Vector3.zero) _cachedPlayerPos = vp;
                    else { var rb = GetVal(f_body, player) as Rigidbody; if (rb != null) _cachedPlayerPos = rb.position; else if (player is Component comp) _cachedPlayerPos = comp.transform.position; }
                }
                _cachedIsFly = false; Vector3 flyCamPos = Vector3.zero;
                try { object flyMe = GetVal(f_flyMe, null); if (flyMe != null) { _cachedIsFly = true; object cc = GetVal(f_flyCam, flyMe); if (cc != null) { var uc = GetVal(f_unityCam, cc) as Camera; if (uc != null) flyCamPos = uc.transform.position; } } }
                catch { }
                if (_cachedIsFly) { _cachedCamPos = flyCamPos; }
                else
                {
                    if (_cachedCamera == null || !_cachedCamera.isActiveAndEnabled)
                    {
                        _cachedCamera = null;
                        try { object co = GetVal(f_camMe, null); if (co is Component cc) { var f = cc.GetComponentInChildren<Camera>(true); if (f != null && f.enabled && f.gameObject.activeInHierarchy) _cachedCamera = f; } } catch { }
                        if (_cachedCamera == null) foreach (Camera cam in Camera.allCameras) if (cam.enabled && cam.gameObject.activeInHierarchy) { _cachedCamera = cam; break; }
                    }
                    _cachedCamPos = _cachedCamera != null ? _cachedCamera.transform.position : Vector3.zero;
                }
            }

            void DrawPosition(Rect content, object player)
            {
                LegacyUILayout ui = new LegacyUILayout(content, 5f);
                Vector3 pos = _cachedIsFly ? _cachedCamPos : _cachedPlayerPos;
                LegacyUI.MiniHint(ui.Row(16f), _cachedIsFly ? T("Free Camera") : T("Player"));
                LegacyUI.Label(ui.Row(20f), $"X:  {pos.x:F1}");
                LegacyUI.Label(ui.Row(20f), $"Y:  {pos.y:F1}");
                LegacyUI.Label(ui.Row(20f), $"Z:  {pos.z:F1}");
                ui.Space(4f);
                if (LegacyUI.Button(ui.Row(26f), T("Player") + $"  {_cachedPlayerPos.x:F1} {_cachedPlayerPos.y:F1} {_cachedPlayerPos.z:F1}"))
                { string s = $"{_cachedPlayerPos.x:F2}, {_cachedPlayerPos.y:F2}, {_cachedPlayerPos.z:F2}"; GUIUtility.systemCopyBuffer = s; AdvancedHUDPlugin.Log.LogInfo($"[Position] Player: {s}"); }
                ui.Space(4f);
                if (LegacyUI.Button(ui.Row(26f), T("Camera") + $"  {_cachedCamPos.x:F1} {_cachedCamPos.y:F1} {_cachedCamPos.z:F1}"))
                { string s = $"{_cachedCamPos.x:F2}, {_cachedCamPos.y:F2}, {_cachedCamPos.z:F2}"; GUIUtility.systemCopyBuffer = s; AdvancedHUDPlugin.Log.LogInfo($"[Position] Camera: {s}"); }
            }

            void DrawPerf(Rect content)
            {
                LegacyUILayout ui = new LegacyUILayout(content, 5f);
                LegacyUI.Label(ui.Row(20f), $"FPS:       {_fps:F1}");
                LegacyUI.Label(ui.Row(20f), T("Frame ms") + $":  {_frameTimeMs:F2}");
                LegacyUI.Label(ui.Row(20f), T("Low FPS%") + $":  {_lowFpsPct:F1}%");
                LegacyUI.Label(ui.Row(20f), T("Mono MB") + $":   {(System.GC.GetTotalMemory(false) / 1048576f):F0}");
                ui.Space(4f); LegacyUI.ProgressBar(ui.Row(16f), _fps, 0d, 120f);
            }

            void DrawSession(Rect content)
            {
                float e = Time.realtimeSinceStartup - _sessionStart;
                int h = (int)(e / 3600), m = (int)(e % 3600 / 60), s = (int)(e % 60);
                LegacyUI.Label(content, $"⏱  {h:D2}:{m:D2}:{s:D2}");
            }

            // ── Настройки ─────────────────────────────────────────────────────
            static string T(string text)
            {
                switch (text)
                {
                    case "Simple Speedometer": return LegacyLocalizer.Text(text, "Простой спидометр");
                    case "Health": return LegacyLocalizer.Text(text, "Здоровье");
                    case "Weapons": return LegacyLocalizer.Text(text, "Оружие");
                    case "Position": return LegacyLocalizer.Text(text, "Координаты");
                    case "Performance": return LegacyLocalizer.Text(text, "Производительность");
                    case "Session": return LegacyLocalizer.Text(text, "Время сессии");
                    case "Clock": return LegacyLocalizer.Text(text, "Часы");
                    case "Custom Speedometer": return LegacyLocalizer.Text(text, "Круглый спидометр");
                    case "CompassHUD": return LegacyLocalizer.Text(text, "Компас");
                    case "Widget appearance": return LegacyLocalizer.Text(text, "Внешний вид виджетов");
                    case "Backdrop Blur": return LegacyLocalizer.Text(text, "Размытие фона");
                    case "Background opacity": return LegacyLocalizer.Text(text, "Непрозрачность фона");
                    case "Toggle widgets:": return LegacyLocalizer.Text(text, "Виджеты");
                    case "Compass Settings": return LegacyLocalizer.Text(text, "Настройки компаса");
                    case "— Display —": return LegacyLocalizer.Text(text, "— Отображение —");
                    case "Degrees on bar": return LegacyLocalizer.Text(text, "Градусы на шкале");
                    case "N / E / S / W": return LegacyLocalizer.Text(text, "С / В / Ю / З");
                    case "Center marker": return LegacyLocalizer.Text(text, "Центральная метка");
                    case "Current degree": return LegacyLocalizer.Text(text, "Текущий угол");
                    case "Tick lines": return LegacyLocalizer.Text(text, "Деления");
                    case "Border": return LegacyLocalizer.Text(text, "Рамка");
                    case "— Position & Size —": return LegacyLocalizer.Text(text, "— Положение и размер —");
                    case "Offset X": return LegacyLocalizer.Text(text, "Смещение по X");
                    case "Width": return LegacyLocalizer.Text(text, "Ширина");
                    case "Height": return LegacyLocalizer.Text(text, "Высота");
                    case "Degree step": return LegacyLocalizer.Text(text, "Шаг делений");
                    case "FOV": return LegacyLocalizer.Text(text, "Угол обзора");
                    case "— Fonts —": return LegacyLocalizer.Text(text, "— Шрифты —");
                    case "N/E/S/W size": return LegacyLocalizer.Text(text, "Размер букв сторон света");
                    case "Degree size": return LegacyLocalizer.Text(text, "Размер подписей углов");
                    case "Current deg size": return LegacyLocalizer.Text(text, "Размер текущего угла");
                    case "— Colors —": return LegacyLocalizer.Text(text, "— Цвета —");
                    case "North (N)": return LegacyLocalizer.Text(text, "Север (С)");
                    case "Cardinals E/S/W": return LegacyLocalizer.Text(text, "Восток, юг и запад");
                    case "Degrees": return LegacyLocalizer.Text(text, "Градусы");
                    case "Ticks big": return LegacyLocalizer.Text(text, "Крупные деления");
                    case "Ticks small": return LegacyLocalizer.Text(text, "Мелкие деления");
                    case "Custom Speedometer Settings": return LegacyLocalizer.Text(text, "Настройки круглого спидометра");
                    case "— Mode —": return LegacyLocalizer.Text(text, "— Режим —");
                    case "Hide when on foot": return LegacyLocalizer.Text(text, "Скрывать вне автомобиля");
                    case "Miles per hour (mph)": return LegacyLocalizer.Text(text, "Мили в час");
                    case "Arcade mode": return LegacyLocalizer.Text(text, "Аркадный режим");
                    case "Speed multipliers: ×1.05 → ×1.35 by threshold": return LegacyLocalizer.Text(text, "Множители скорости от ×1,05 до ×1,35");
                    case "— Display elements —": return LegacyLocalizer.Text(text, "— Элементы —");
                    case "Red zone (>80%)": return LegacyLocalizer.Text(text, "Красная зона (>80%)");
                    case "Gear indicator": return LegacyLocalizer.Text(text, "Индикатор передачи");
                    case "Unit label": return LegacyLocalizer.Text(text, "Единица измерения");
                    case "Tick marks": return LegacyLocalizer.Text(text, "Деления");
                    case "Speed numbers": return LegacyLocalizer.Text(text, "Подписи скорости");
                    case "— Size & Shape —": return LegacyLocalizer.Text(text, "— Размер и форма —");
                    case "Diameter": return LegacyLocalizer.Text(text, "Диаметр");
                    case "Max speed": return LegacyLocalizer.Text(text, "Максимальная скорость");
                    case "Arc start": return LegacyLocalizer.Text(text, "Начало дуги");
                    case "Arc sweep": return LegacyLocalizer.Text(text, "Угол дуги");
                    case "Track thickness": return LegacyLocalizer.Text(text, "Толщина шкалы");
                    case "Background": return LegacyLocalizer.Text(text, "Фон");
                    case "Outer ring": return LegacyLocalizer.Text(text, "Внешнее кольцо");
                    case "Track bg": return LegacyLocalizer.Text(text, "Фон шкалы");
                    case "Speed arc fill": return LegacyLocalizer.Text(text, "Заполнение шкалы скорости");
                    case "Red zone": return LegacyLocalizer.Text(text, "Красная зона");
                    case "Needle": return LegacyLocalizer.Text(text, "Стрелка");
                    case "Needle hub": return LegacyLocalizer.Text(text, "Ось стрелки");
                    case "Major ticks": return LegacyLocalizer.Text(text, "Крупные деления");
                    case "Minor ticks": return LegacyLocalizer.Text(text, "Мелкие деления");
                    case "Numbers": return LegacyLocalizer.Text(text, "Цифры");
                    case "Gear circle": return LegacyLocalizer.Text(text, "Фон индикатора передачи");
                    case "Gear text": return LegacyLocalizer.Text(text, "Текст индикатора передачи");
                    case "Background alpha": return LegacyLocalizer.Text(text, "Непрозрачность фона спидометра");
                    case "— Position (drag or sliders) —": return LegacyLocalizer.Text(text, "— Перемещение —");
                    case "RPM Arc": return LegacyLocalizer.Text(text, "Тахометр");
                    case "Show RPM arc": return LegacyLocalizer.Text(text, "Показывать тахометр");
                    case "RPM red zone": return LegacyLocalizer.Text(text, "Красная зона тахометра");
                    case "Max RPM": return LegacyLocalizer.Text(text, "Максимальные обороты");
                    case "Gap from ring": return LegacyLocalizer.Text(text, "Отступ от кольца");
                    case "Thickness": return LegacyLocalizer.Text(text, "Толщина");
                    case "Start offset": return LegacyLocalizer.Text(text, "Смещение начала");
                    case "Sweep": return LegacyLocalizer.Text(text, "Угол дуги");
                    case "RPM track bg": return LegacyLocalizer.Text(text, "Фон тахометра");
                    case "RPM arc fill": return LegacyLocalizer.Text(text, "Заполнение тахометра");
                    case "Crosshair": return LegacyLocalizer.Text(text, "Прицел");
                    case "Enable Crosshair": return LegacyLocalizer.Text(text, "Включить прицел");
                    case "Hide when unarmed": return LegacyLocalizer.Text(text, "Скрывать без оружия");
                    case "— Presets —": return LegacyLocalizer.Text(text, "— Пресеты —");
                    case "— Custom —": return LegacyLocalizer.Text(text, "— Настройка —");
                    case "Style": return LegacyLocalizer.Text(text, "Стиль");
                    case "Cross": return LegacyLocalizer.Text(text, "Крест");
                    case "Dot": return LegacyLocalizer.Text(text, "Точка");
                    case "Circle": return LegacyLocalizer.Text(text, "Круг");
                    case "Cross+Dot": return LegacyLocalizer.Text(text, "Крест с точкой");
                    case "Cross+Circle": return LegacyLocalizer.Text(text, "Крест с кругом");
                    case "T-Shape": return LegacyLocalizer.Text(text, "Т-образный");
                    case "Sniper": return LegacyLocalizer.Text(text, "Снайперский");
                    case "Size": return LegacyLocalizer.Text(text, "Размер");
                    case "Gap": return LegacyLocalizer.Text(text, "Разрыв");
                    case "Center dot": return LegacyLocalizer.Text(text, "Точка в центре");
                    case "Color": return LegacyLocalizer.Text(text, "Цвет");
                    case "↺  Reset Positions": return LegacyLocalizer.Text(text, "↺  Сбросить положение");
                    case "↺  Reset to Default": return LegacyLocalizer.Text(text, "↺  Сбросить настройки");
                    case "Default": return LegacyLocalizer.Text(text, "По умолчанию");
                    case "Small Cross": return LegacyLocalizer.Text(text, "Малый крест");
                    case "Large Cross": return LegacyLocalizer.Text(text, "Большой крест");
                    case "Thick Cross": return LegacyLocalizer.Text(text, "Толстый крест");
                    case "Circle + Dot": return LegacyLocalizer.Text(text, "Круг с точкой");
                    case "Cross + Dot": return LegacyLocalizer.Text(text, "Крест с точкой");
                    case "Cross + Circle": return LegacyLocalizer.Text(text, "Крест с кругом");
                    case "Tactical": return LegacyLocalizer.Text(text, "Тактический");
                    case "Red Dot": return LegacyLocalizer.Text(text, "Красная точка");
                    case "Blue Cross": return LegacyLocalizer.Text(text, "Синий крест");
                    case "White Circle": return LegacyLocalizer.Text(text, "Белый круг");
                    case "CS Classic": return LegacyLocalizer.Text(text, "Классика CS");
                    case "Minimal": return LegacyLocalizer.Text(text, "Минималистичный");
                    case "Player": return LegacyLocalizer.Text(text, "Игрок");
                    case "Car": return LegacyLocalizer.Text(text, "Машина");
                    case "Camera": return LegacyLocalizer.Text(text, "Камера");
                    case "Free Camera": return LegacyLocalizer.Text(text, "Свободная камера");
                    case "No player": return LegacyLocalizer.Text(text, "Игрок недоступен");
                    case "No data": return LegacyLocalizer.Text(text, "Нет данных");
                    case "Gear": return LegacyLocalizer.Text(text, "Передача");
                    case "Engine": return LegacyLocalizer.Text(text, "Двигатель");
                    case "Nitro": return LegacyLocalizer.Text(text, "Нитро");
                    case "RPM": return LegacyLocalizer.Text(text, "Об/мин");
                    case "Frame ms": return LegacyLocalizer.Text(text, "Время кадра, мс");
                    case "Low FPS%": return LegacyLocalizer.Text(text, "Просадки FPS, %");
                    case "Mono MB": return LegacyLocalizer.Text(text, "Память Mono, МБ");
                    case "Off": return LegacyLocalizer.Text(text, "Выключен");
                    case "Starting": return LegacyLocalizer.Text(text, "Запускается");
                    case "On": return LegacyLocalizer.Text(text, "Работает");
                    default: return text;
                }
            }

            void DrawSettings(Rect content)
            {
                _settingsScroll.ViewRect = content;
                _settingsScroll.Draw(inner =>
                {
                    LegacyUILayout ui = new LegacyUILayout(inner, 6f);

                    LegacyUI.Title(ui.Row(20f), T("Widget appearance"));
                    bool blur = LegacyUI.Toggle(ui.Row(22f), _blur.Value, T("Backdrop Blur"));
                    if (blur != _blur.Value) _blur.Value = blur;
                    ConfigEntry<float> alpha = blur ? _blurAlpha : _plainAlpha;
                    LegacyUI.Label(ui.Row(20f), T("Background opacity") + $": {alpha.Value:0.00}");
                    float nextAlpha = LegacyUI.HorizontalSlider(ui.Row(18f), alpha.Value, 0f, 1f);
                    if (!Mathf.Approximately(nextAlpha, alpha.Value)) alpha.Value = nextAlpha;
                    ui.Space(6f);

                    LegacyUI.Title(ui.Row(20f), T("Toggle widgets:"));
                    ui.Space(2f); LegacyUI.Separator(ui.Row(1f)); ui.Space(4f);
                    bool speedoVis = LegacyUI.Toggle(ui.Row(22f), _speedoVisible, T("Custom Speedometer"));
                    if (speedoVis != _speedoVisible) _speedoVisible = speedoVis;
                    for (int i = 0; i < WIDGET_COUNT; i++)
                    {
                        if (i == W_SPEEDO) continue;
                        bool cur = _windows[i].Visible, next = LegacyUI.Toggle(ui.Row(22f), cur, T(WIDGET_NAMES[i]));
                        if (next != cur) _windows[i].Visible = next;
                    }
                    ui.Space(6f); LegacyUI.Separator(ui.Row(1f)); ui.Space(6f);

                    // Компас
                    _compassVisible = LegacyUI.Toggle(ui.Row(22f), _compassVisible, T("CompassHUD"));
                    if (LegacyUI.Button(ui.Row(22f), (_compassSettingsExpanded ? "▼" : "▶") + "  " + T("Compass Settings"))) _compassSettingsExpanded = !_compassSettingsExpanded;
                    if (_compassSettingsExpanded)
                    {
                        ui.Space(2f);
                        LegacyUI.MiniHint(ui.Row(14f), T("— Display —"));
                        _showDegrees = LegacyUI.Toggle(ui.Row(20f), _showDegrees, T("Degrees on bar"));
                        _showCardinals = LegacyUI.Toggle(ui.Row(20f), _showCardinals, T("N / E / S / W"));
                        _showMarkerLine = LegacyUI.Toggle(ui.Row(20f), _showMarkerLine, T("Center marker"));
                        _showCurrentDeg = LegacyUI.Toggle(ui.Row(20f), _showCurrentDeg, T("Current degree"));
                        _showTickLines = LegacyUI.Toggle(ui.Row(20f), _showTickLines, T("Tick lines"));
                        _showBorder = LegacyUI.Toggle(ui.Row(20f), _showBorder, T("Border"));
                        ui.Space(4f);
                        LegacyUI.MiniHint(ui.Row(14f), T("— Position & Size —"));
                        LegacyUI.Label(ui.Row(16f), $"Y: {_compassY:F0}"); _compassY = LegacyUI.HorizontalSlider(ui.Row(14f), _compassY, 0f, 400f);
                        LegacyUI.Label(ui.Row(16f), T("Offset X") + $": {_compassX:F0}"); _compassX = LegacyUI.HorizontalSlider(ui.Row(14f), _compassX, -400f, 400f);
                        LegacyUI.Label(ui.Row(16f), T("Width") + $": {_compassWidth:F0}"); _compassWidth = LegacyUI.HorizontalSlider(ui.Row(14f), _compassWidth, 150f, Screen.width);
                        LegacyUI.Label(ui.Row(16f), T("Height") + $": {_compassHeight:F0}"); _compassHeight = LegacyUI.HorizontalSlider(ui.Row(14f), _compassHeight, 20f, 80f);
                        LegacyUI.Label(ui.Row(16f), T("Degree step") + $": {_degreeStep:F0}"); _degreeStep = LegacyUI.HorizontalSlider(ui.Row(14f), _degreeStep, 10f, 90f);
                        LegacyUI.Label(ui.Row(16f), T("FOV") + $": {_fieldOfView:F0}"); _fieldOfView = LegacyUI.HorizontalSlider(ui.Row(14f), _fieldOfView, 30f, 180f);
                        ui.Space(4f);
                        LegacyUI.MiniHint(ui.Row(14f), T("— Fonts —"));
                        LegacyUI.Label(ui.Row(16f), T("N/E/S/W size") + $": {_fontSizeBig:F0}"); _fontSizeBig = LegacyUI.HorizontalSlider(ui.Row(14f), _fontSizeBig, 8f, 36f);
                        LegacyUI.Label(ui.Row(16f), T("Degree size") + $": {_fontSizeSmall:F0}"); _fontSizeSmall = LegacyUI.HorizontalSlider(ui.Row(14f), _fontSizeSmall, 6f, 28f);
                        LegacyUI.Label(ui.Row(16f), T("Current deg size") + $": {_fontSizeDeg:F0}"); _fontSizeDeg = LegacyUI.HorizontalSlider(ui.Row(14f), _fontSizeDeg, 8f, 30f);
                        LegacyUI.Label(ui.Row(16f), T("Border") + $": {_borderThickness:F0}"); _borderThickness = LegacyUI.HorizontalSlider(ui.Row(14f), _borderThickness, 1f, 6f);
                        ui.Space(4f);
                        LegacyUI.MiniHint(ui.Row(14f), T("— Colors —"));
                        DrawColorSliders(ref ui, T("North (N)"), ref _colorNorth);
                        DrawColorSliders(ref ui, T("Cardinals E/S/W"), ref _colorCardinal);
                        DrawColorSliders(ref ui, T("Degrees"), ref _colorDegree);
                        DrawColorSliders(ref ui, T("Center marker"), ref _colorMarker);
                        DrawColorSliders(ref ui, T("Ticks big"), ref _colorTickBig);
                        DrawColorSliders(ref ui, T("Ticks small"), ref _colorTickSmall);
                        DrawColorSliders(ref ui, T("Current degree"), ref _colorCurrentDeg);
                        DrawColorSliders(ref ui, T("Border"), ref _colorBorder);
                        ui.Space(4f);
                    }

                    // Спидометр
                    ui.Space(4f); LegacyUI.Separator(ui.Row(1f)); ui.Space(6f);
                    if (LegacyUI.Button(ui.Row(22f), (_speedoSettingsExpanded ? "▼" : "▶") + " " + T("Custom Speedometer Settings"))) _speedoSettingsExpanded = !_speedoSettingsExpanded;
                    if (_speedoSettingsExpanded)
                    {
                        ui.Space(2f);
                        LegacyUI.MiniHint(ui.Row(14f), T("— Mode —"));
                        bool hof = LegacyUI.Toggle(ui.Row(20f), _speedoHideOnFoot, T("Hide when on foot")); if (hof != _speedoHideOnFoot) _speedoHideOnFoot = hof;
                        bool mph = LegacyUI.Toggle(ui.Row(20f), _speedoUseMph, T("Miles per hour (mph)")); if (mph != _speedoUseMph) { _speedoUseMph = mph; _speedoCachedSize = -1f; }
                        bool arc = LegacyUI.Toggle(ui.Row(20f), _speedoArcadeMode, T("Arcade mode")); if (arc != _speedoArcadeMode) _speedoArcadeMode = arc;
                        if (_speedoArcadeMode) LegacyUI.MiniHint(ui.Row(14f), T("Speed multipliers: ×1.05 → ×1.35 by threshold"));
                        ui.Space(4f);
                        LegacyUI.MiniHint(ui.Row(14f), T("— Display elements —"));
                        _speedoShowRedZone = LegacyUI.Toggle(ui.Row(20f), _speedoShowRedZone, T("Red zone (>80%)"));
                        _speedoShowGear = LegacyUI.Toggle(ui.Row(20f), _speedoShowGear, T("Gear indicator"));
                        _speedoShowUnit = LegacyUI.Toggle(ui.Row(20f), _speedoShowUnit, T("Unit label"));
                        _speedoShowTicks = LegacyUI.Toggle(ui.Row(20f), _speedoShowTicks, T("Tick marks"));
                        _speedoShowNumbers = LegacyUI.Toggle(ui.Row(20f), _speedoShowNumbers, T("Speed numbers"));
                        ui.Space(4f);
                        LegacyUI.MiniHint(ui.Row(14f), T("— Size & Shape —"));
                        LegacyUI.Label(ui.Row(16f), T("Diameter") + $": {_speedoSize:F0}px");
                        float ns = LegacyUI.HorizontalSlider(ui.Row(14f), _speedoSize, 100f, 400f); if (!Mathf.Approximately(ns, _speedoSize)) { _speedoSize = ns; _speedoCachedSize = -1f; }
                        LegacyUI.Label(ui.Row(16f), T("Max speed") + $": {_speedoMaxSpeed:F0} km/h"); _speedoMaxSpeed = LegacyUI.HorizontalSlider(ui.Row(14f), _speedoMaxSpeed, 60f, 400f);
                        LegacyUI.Label(ui.Row(16f), T("Arc start") + $": {_speedoArcStart:F0}°"); _speedoArcStart = LegacyUI.HorizontalSlider(ui.Row(14f), _speedoArcStart, 90f, 270f);
                        LegacyUI.Label(ui.Row(16f), T("Arc sweep") + $": {_speedoArcEnd:F0}°"); _speedoArcEnd = LegacyUI.HorizontalSlider(ui.Row(14f), _speedoArcEnd, 90f, 350f);
                        LegacyUI.Label(ui.Row(16f), T("Track thickness") + $": {_speedoThickness:F0}px"); _speedoThickness = LegacyUI.HorizontalSlider(ui.Row(14f), _speedoThickness, 4f, 30f);
                        ui.Space(4f);
                        LegacyUI.MiniHint(ui.Row(14f), T("— Colors —"));
                        DrawColorSliders(ref ui, T("Background"), ref _speedoBg);
                        DrawColorSliders(ref ui, T("Outer ring"), ref _speedoRingOuter);
                        DrawColorSliders(ref ui, T("Track bg"), ref _speedoTrackBg);
                        DrawColorSliders(ref ui, T("Speed arc fill"), ref _speedoTrackFill);
                        DrawColorSliders(ref ui, T("Red zone"), ref _speedoRedZone);
                        DrawColorSliders(ref ui, T("Needle"), ref _speedoNeedle);
                        DrawColorSliders(ref ui, T("Needle hub"), ref _speedoNeedleBase);
                        DrawColorSliders(ref ui, T("Major ticks"), ref _speedoTickMaj);
                        DrawColorSliders(ref ui, T("Minor ticks"), ref _speedoTickMin);
                        DrawColorSliders(ref ui, T("Numbers"), ref _speedoNumbers);
                        DrawColorSliders(ref ui, T("Unit label"), ref _speedoUnit);
                        DrawColorSliders(ref ui, T("Gear circle"), ref _speedoGearBg);
                        DrawColorSliders(ref ui, T("Gear text"), ref _speedoGearText);
                        LegacyUI.Label(ui.Row(16f), T("Background alpha") + $": {_speedoBg.a:F2}");
                        _speedoBg.a = LegacyUI.HorizontalSlider(ui.Row(14f), _speedoBg.a, 0f, 1f);
                        ui.Space(4f);
                        LegacyUI.MiniHint(ui.Row(14f), T("— Position (drag or sliders) —"));
                        float sw = Screen.width / (LegacyUI.Scale > 0 ? LegacyUI.Scale : 1f), sh = Screen.height / (LegacyUI.Scale > 0 ? LegacyUI.Scale : 1f);
                        LegacyUI.Label(ui.Row(16f), $"X: {_speedoX:F0}"); _speedoX = LegacyUI.HorizontalSlider(ui.Row(14f), _speedoX, 0f, sw - _speedoSize);
                        LegacyUI.Label(ui.Row(16f), $"Y: {_speedoY:F0}"); _speedoY = LegacyUI.HorizontalSlider(ui.Row(14f), _speedoY, 0f, sh - _speedoSize);
                        ui.Space(4f);

                        // RPM Arc
                        LegacyUI.Separator(ui.Row(1f)); ui.Space(4f);
                        if (LegacyUI.Button(ui.Row(22f), (_rpmArcSettingsExpanded ? "▼" : "▶") + "  " + T("RPM Arc"))) _rpmArcSettingsExpanded = !_rpmArcSettingsExpanded;
                        if (_rpmArcSettingsExpanded)
                        {
                            ui.Space(2f);
                            _rpmArcVisible = LegacyUI.Toggle(ui.Row(20f), _rpmArcVisible, T("Show RPM arc"));
                            _rpmArcShowRedZone = LegacyUI.Toggle(ui.Row(20f), _rpmArcShowRedZone, T("RPM red zone"));
                            ui.Space(4f);
                            LegacyUI.Label(ui.Row(16f), T("Max RPM") + $": {_rpmMax:F0}"); _rpmMax = LegacyUI.HorizontalSlider(ui.Row(14f), _rpmMax, 3000f, 15000f);
                            LegacyUI.Label(ui.Row(16f), T("Gap from ring") + $": {_rpmArcGap:F0}px"); _rpmArcGap = LegacyUI.HorizontalSlider(ui.Row(14f), _rpmArcGap, 2f, 30f);
                            LegacyUI.Label(ui.Row(16f), T("Thickness") + $": {_rpmArcThickness:F0}px"); _rpmArcThickness = LegacyUI.HorizontalSlider(ui.Row(14f), _rpmArcThickness, 2f, 20f);
                            LegacyUI.Label(ui.Row(16f), T("Start offset") + $": {_rpmArcStartOffset:F0}°"); _rpmArcStartOffset = LegacyUI.HorizontalSlider(ui.Row(14f), _rpmArcStartOffset, -180f, 180f);
                            LegacyUI.Label(ui.Row(16f), T("Sweep") + $": {_rpmArcSweep:F0}°"); _rpmArcSweep = LegacyUI.HorizontalSlider(ui.Row(14f), _rpmArcSweep, 90f, 360f);
                            ui.Space(4f);
                            LegacyUI.MiniHint(ui.Row(14f), T("— Colors —"));
                            DrawColorSliders(ref ui, T("RPM track bg"), ref _rpmArcBg);
                            DrawColorSliders(ref ui, T("RPM arc fill"), ref _rpmArcFill);
                            DrawColorSliders(ref ui, T("RPM red zone"), ref _rpmArcRedZone);
                            ui.Space(4f);
                        }
                    }

                    // ── Прицел ───────────────────────────────────────────────
                    LegacyUI.Separator(ui.Row(1f)); ui.Space(4f);
                    if (LegacyUI.Button(ui.Row(22f), (_crosshairSettingsExpanded ? "▼" : "▶") + "  " + T("Crosshair")))
                        _crosshairSettingsExpanded = !_crosshairSettingsExpanded;
                    if (_crosshairSettingsExpanded)
                    {
                        ui.Space(2f);
                        _crosshairEnabled = LegacyUI.Toggle(ui.Row(20f), _crosshairEnabled, T("Enable Crosshair"));
                        _crosshairHideWhenUnarmed = LegacyUI.Toggle(ui.Row(20f), _crosshairHideWhenUnarmed, T("Hide when unarmed"));
                        ui.Space(4f);

                        // Пресеты
                        LegacyUI.MiniHint(ui.Row(14f), T("— Presets —"));
                        for (int pi = 0; pi < _presets.Length; pi++)
                        {
                            bool sel = _crosshairPreset == pi;
                            Rect pr = ui.Row(22f);
                            // Подсветка выбранного
                            if (sel) { GUI.color = new Color(0.2f, 0.5f, 0.2f, 0.4f); GUI.DrawTexture(pr, Texture2D.whiteTexture); GUI.color = Color.white; }
                            if (LegacyUI.Button(pr, (sel ? "✓ " : "   ") + T(_presets[pi].name)))
                            {
                                _crosshairPreset = pi;
                                _crosshairStyle = _presets[pi].style;
                                _crosshairSize = _presets[pi].size;
                                _crosshairThickness = _presets[pi].thickness;
                                _crosshairGap = _presets[pi].gap;
                                _crosshairDot = _presets[pi].dot;
                                _crosshairColor = _presets[pi].color;
                            }
                        }

                        // Настройка вручную
                        ui.Space(4f);
                        LegacyUI.MiniHint(ui.Row(14f), T("— Custom —"));
                        string[] styleNames = { T("Cross"), T("Dot"), T("Circle"), T("Cross+Dot"), T("Cross+Circle"), T("T-Shape"), T("Sniper") };
                        LegacyUI.Label(ui.Row(16f), T("Style") + ": " + styleNames[Mathf.Clamp(_crosshairStyle, 0, styleNames.Length - 1)]);
                        {
                            Rect row = ui.Row(20f); float bw = (row.width - 4f) / styleNames.Length;
                            for (int si = 0; si < styleNames.Length; si++)
                                if (LegacyUI.Button(new Rect(row.x + si * (bw + 1f), row.y, bw, row.height), si.ToString()))
                                    _crosshairStyle = si;
                        }
                        ui.Space(2f);
                        LegacyUI.Label(ui.Row(16f), T("Size") + $": {_crosshairSize:F0}px");
                        _crosshairSize = LegacyUI.HorizontalSlider(ui.Row(14f), _crosshairSize, 2f, 80f);
                        LegacyUI.Label(ui.Row(16f), T("Thickness") + $": {_crosshairThickness:F1}px");
                        _crosshairThickness = LegacyUI.HorizontalSlider(ui.Row(14f), _crosshairThickness, 1f, 10f);
                        LegacyUI.Label(ui.Row(16f), T("Gap") + $": {_crosshairGap:F0}px");
                        _crosshairGap = LegacyUI.HorizontalSlider(ui.Row(14f), _crosshairGap, 0f, 30f);
                        _crosshairDot = LegacyUI.Toggle(ui.Row(20f), _crosshairDot, T("Center dot"));
                        ui.Space(4f);
                        DrawColorSliders(ref ui, T("Color"), ref _crosshairColor);
                        ui.Space(4f);
                    }

                    // Кнопки
                    LegacyUI.Separator(ui.Row(1f)); ui.Space(6f);
                    if (LegacyUI.Button(ui.Row(26f), T("↺  Reset Positions"))) ResetPositions();
                    ui.Space(4f);
                    ui.Space(4f);
                    if (LegacyUI.Button(ui.Row(26f), T("↺  Reset to Default"))) ResetSettingsToDefault();
                    ui.Space(4f);
                });
            }

            bool IsHoldingWeapon()
            {
                try
                {
                    object player = GetPlayer();
                    if (player == null) return false;
                    object cur = GetVal(f_selectWeapone, player);
                    if (cur == null) return false;
                    // Получаем тип оружия через поле "type"
                    object typeObj = WalkField(cur, "type");
                    if (typeObj == null) return true; // поле не найдено — не скрываем
                    string typeName = typeObj.ToString();
                    // Player_Hand = кулак (безоружный), Unknow/Unknown = нет оружия
                    return typeName != "Player_Hand"
                        && typeName != "Unknow"
                        && typeName != "Unknown"
                        && typeName != "?";
                }
                catch { return true; } // при ошибке — не скрываем
            }

            void DrawCrosshair()
            {
                if (!_crosshairEnabled) return;
                if (_crosshairHideWhenUnarmed && !IsHoldingWeapon()) return;
                float cx = Screen.width * 0.5f;
                float cy = Screen.height * 0.5f;
                float sz = _crosshairSize;
                float th = _crosshairThickness;
                float gap = _crosshairGap;
                Color col = _crosshairCurrentColor;

                // ── Вспомогательные функции ──────────────────────────────────
                // Горизонтальная полоска
                Action<float, float, float, float, Color> hLine = (x, y, w, h, c) =>
                { GUI.color = c; GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture); };
                // Вертикальная полоска
                Action<float, float, float, float, Color> vLine = (x, y, w, h, c) =>
                { GUI.color = c; GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture); };
                // Квадратная точка
                Action<float, float, float, Color> dot = (x, y, s, c) =>
                { GUI.color = c; GUI.DrawTexture(new Rect(x - s * 0.5f, y - s * 0.5f, s, s), Texture2D.whiteTexture); };
                // GL-окружность
                Action<float, float, float, float, Color> circle = (x, y, r, t, c) =>
                {
                    var mat = GetGLMat(); mat.SetPass(0);
                    GL.PushMatrix(); GL.LoadProjectionMatrix(Matrix4x4.identity); GL.modelview = Matrix4x4.identity;
                    // Перевод: GUI координаты (0,0 = top-left) → NDC (-1..1)
                    // Screen: (0,0)=bottom-left в GL → нужно инвертировать Y
                    GL.Begin(GL.LINES);
                    GL.Color(c);
                    int seg = 32;
                    for (int i = 0; i < seg; i++)
                    {
                        float a0 = (i / (float)seg) * Mathf.PI * 2f;
                        float a1 = ((i + 1) / (float)seg) * Mathf.PI * 2f;
                        // GUI→NDC: ndcX = (px/sw)*2-1, ndcY = 1-(py/sh)*2
                        float sw = Screen.width, sh = Screen.height;
                        float x0 = ((x + Mathf.Cos(a0) * r) / sw) * 2f - 1f;
                        float y0 = 1f - ((y + Mathf.Sin(a0) * r) / sh) * 2f;
                        float x1 = ((x + Mathf.Cos(a1) * r) / sw) * 2f - 1f;
                        float y1 = 1f - ((y + Mathf.Sin(a1) * r) / sh) * 2f;
                        GL.Vertex3(x0, y0, 0); GL.Vertex3(x1, y1, 0);
                    }
                    GL.End(); GL.PopMatrix();
                };

                // ── Рисуем по стилю ──────────────────────────────────────────
                int style = _crosshairStyle;

                bool drawCross = style == 0 || style == 3 || style == 4;
                bool drawTopArm = style != 5; // T-shape без верхнего луча
                bool drawCircle = style == 2 || style == 4;
                bool drawDot = _crosshairDot || style == 1 || style == 3;

                if (style == 6) // Sniper: только длинные тонкие лучи
                { drawCross = true; drawTopArm = true; }

                // Крест
                if (drawCross)
                {
                    // Правый
                    hLine(cx + gap, cy - th * 0.5f, sz, th, col);
                    // Левый
                    hLine(cx - gap - sz, cy - th * 0.5f, sz, th, col);
                    // Нижний
                    vLine(cx - th * 0.5f, cy + gap, th, sz, col);
                    // Верхний (если не T-shape)
                    if (drawTopArm)
                        vLine(cx - th * 0.5f, cy - gap - sz, th, sz, col);
                }

                // Окружность
                if (drawCircle)
                    circle(cx, cy, sz * 0.5f, th, col);

                // Точка
                if (drawDot)
                    dot(cx, cy, th + 2f, col);

                GUI.color = Color.white;
            }

            void DrawColorSliders(ref LegacyUILayout ui, string label, ref Color col)
            {
                LegacyUI.Label(ui.Row(14f), label);
                Rect row, left, right;
                row = ui.Row(14f); left = ui.SplitLeft(row, 14f); right = ui.SplitRight(row, 14f, 4f); LegacyUI.Label(left, "R"); col.r = LegacyUI.HorizontalSlider(right, col.r, 0f, 1f);
                row = ui.Row(14f); left = ui.SplitLeft(row, 14f); right = ui.SplitRight(row, 14f, 4f); LegacyUI.Label(left, "G"); col.g = LegacyUI.HorizontalSlider(right, col.g, 0f, 1f);
                row = ui.Row(14f); left = ui.SplitLeft(row, 14f); right = ui.SplitRight(row, 14f, 4f); LegacyUI.Label(left, "B"); col.b = LegacyUI.HorizontalSlider(right, col.b, 0f, 1f);
                ui.Space(2f);
            }

            void ResetPositions()
            {
                int sw = Mathf.RoundToInt(Screen.width / _scale.ResolveScale()), sh = Mathf.RoundToInt(Screen.height / _scale.ResolveScale());
                _windows[W_VEHICLE].Rect = new Rect(20, sh - 285, 260, 265);
                _windows[W_HEALTH].Rect = new Rect(20, 20, 240, 165);
                _windows[W_WEAPONS].Rect = new Rect(sw - 260, 20, 240, 240);
                _windows[W_POSITION].Rect = new Rect(sw - 260, 270, 240, 235);
                _windows[W_PERF].Rect = new Rect(sw - 260, sh - 210, 240, 190);
                _windows[W_SESSION].Rect = new Rect(sw / 2 - 110, sh - 110, 220, 90);
                _windows[W_CLOCK].Rect = new Rect(sw / 2 - 110, 20, 220, 90);
                _speedoX = sw / 2f - _speedoSize / 2f;
                _speedoY = sh - _speedoSize - 20f;
            }
        }

        private void OnDestroy()
        {
            api?.Dispose();
            if (active) OnActivationChanged(false);
        }

}
}
