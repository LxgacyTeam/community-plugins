using BigCityLegacy.Api;
using BepInEx;
using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace MDMP_WeaponAdsSystem
{
    [BepInPlugin("com.mcnb1.mdmp.adssystem", "MDMP Weapon ADS System", "1.0.1")]
    [BepInDependency("com.bigcitylegacy.baseplugin", "1.5.0")]
    [LegacyPluginApi(1, LegacyPluginFeatureLevel.ClientOnly)]
    [LegacyPluginActivation(RequiresRestart = false)]
    public class AdsSystemPlugin : BaseUnityPlugin, ILegacyPluginActivation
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

            var go = new GameObject("MdmpAdsManager");
            UnityEngine.Object.DontDestroyOnLoad(go);
            manager = go.AddComponent<AdsManager>();
            manager.enabled = false;

            api.UI.RegisterHotkey("menu", "Weapon ADS controls", manager.TogglePanel, KeyCode.LeftAlt, KeyCode.A);
            api.UI.RegisterLauncher("Weapon ADS", manager.TogglePanel);
            api.UI.RegisterHotkey("aim", "Toggle weapon aiming", manager.ToggleAim, AdsManager.AdsKey == KeyCode.None ? KeyCode.Mouse4 : AdsManager.AdsKey);
            initialized = true;
            ApplyActivation(activation.Value);
        }

        private AdsManager manager;
        private void OnActivationChanged(bool value) => manager.enabled = value;

        private void OnDestroy()
        {
            api?.Dispose();
            if (manager) { manager.enabled = false; Destroy(manager.gameObject); }
        }

}

    public struct WeaponAdsData
    {
        public Vector3 Pos;
        public Vector3 Rot;
    }

    public class AdsManager : MonoBehaviour
    {
        public static bool IsAiming = false;

        public static Transform CurrentWeaponTransform = null;
        public static string CurrentWeaponName = "";
        public static WeaponAdsData? CurrentMatchedData = null;

        public static KeyCode AdsKey = KeyCode.Mouse4;

        // UI 状态变量
        private int _langIndex = 0;
        private int _adsMode = 0;

        private bool _showPanel = false;
        private bool _isListeningForKey = false;

        private GUIStyle _headerStyle, _labelStyle, _btnStyle;
        private GUIStyle _modeSelectedStyle, _modeNormalStyle;

        private Texture2D _bgGreen;
        private Texture2D _bgDark;

        private bool _toggleState = false;
        private Camera _gameCam = null;
        private MonoBehaviour _camFirstPersonComp = null;
        private bool _wasFirstPersonEnabled = false;
        private bool _isOverridingFirstPerson = false;

        public static readonly Dictionary<string, WeaponAdsData> WeaponData = new Dictionary<string, WeaponAdsData>(StringComparer.OrdinalIgnoreCase)
        {
            { "Famas", new WeaponAdsData { Pos = new Vector3(-0.0463f, 0.2044f, -0.1231f), Rot = new Vector3(7.64f, 11.19f, -0.03f) } },
            { "Pistol", new WeaponAdsData { Pos = new Vector3(0.0000f, 0.0999f, -0.1514f), Rot = new Vector3(0.00f, 0.00f, 0.00f) } },
            { "Usp-S", new WeaponAdsData { Pos = new Vector3(0.0064f, 0.0953f, -0.1520f), Rot = new Vector3(2.06f, -0.46f, 0.00f) } },
            { "Deagle", new WeaponAdsData { Pos = new Vector3(0.0257f, 0.1039f, -0.1520f), Rot = new Vector3(3.37f, -3.33f, 0.00f) } },
            { "Uzi", new WeaponAdsData { Pos = new Vector3(-0.0207f, 0.1356f, -0.1785f), Rot = new Vector3(2.88f, -3.33f, 0.00f) } },
            { "MP5", new WeaponAdsData { Pos = new Vector3(-0.0345f, 0.1861f, -0.0792f), Rot = new Vector3(14.58f, 4.74f, 0.00f) } },
            { "PP19_Bizon", new WeaponAdsData { Pos = new Vector3(-0.0342f, 0.2140f, -0.0763f), Rot = new Vector3(4.29f, 9.15f, 0.00f) } },
            { "M16", new WeaponAdsData { Pos = new Vector3(-0.0374f, 0.1961f, -0.1070f), Rot = new Vector3(4.20f, 0.78f, 0.00f) } },
            { "Ak47", new WeaponAdsData { Pos = new Vector3(-0.0210f, 0.1775f, -0.1013f), Rot = new Vector3(2.38f, -0.37f, 0.00f) } }
        };

        private string L(string cn, string en, string ru)
        {
            if (_langIndex == 1) return en;
            if (_langIndex == 2) return ru;
            return cn;
        }

        private Texture2D MakeTex(int width, int height, Color col)
        {
            Color[] pix = new Color[width * height];
            for (int i = 0; i < pix.Length; i++) pix[i] = col;
            Texture2D result = new Texture2D(width, height);
            result.SetPixels(pix);
            result.Apply();
            return result;
        }

        void Awake()
        {
            AdsKey = (KeyCode)PlayerPrefs.GetInt("MDMP_ADS_Key", (int)KeyCode.Mouse4);
            _adsMode = PlayerPrefs.GetInt("MDMP_ADS_Mode", 0);
            _langIndex = PlayerPrefs.GetInt("MDMP_ADS_Lang", 0);
        }

        void OnEnable() { Camera.onPreRender += OnPreRenderCallback; }
        void OnDisable()
        {
            Camera.onPreRender -= OnPreRenderCallback;
            ClosePanel();
            RestoreNearClip();
            if (_isOverridingFirstPerson && _camFirstPersonComp)
                _camFirstPersonComp.enabled = _wasFirstPersonEnabled;
            _isOverridingFirstPerson = false;
            IsAiming = _toggleState = false;
        }

        private CursorLockMode previousCursorLock;
        private bool previousCursorVisible;
        private Camera adjustedCamera;
        private float originalNearClip;

        internal void TogglePanel()
        {
            if (!enabled || !LegacyHelpers.IsGameplayRunning) return;
            if (_showPanel) { ClosePanel(); return; }
            previousCursorLock = Cursor.lockState;
            previousCursorVisible = Cursor.visible;
            _showPanel = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void ClosePanel()
        {
            if (!_showPanel) return;
            _showPanel = false;
            _isListeningForKey = false;
            Cursor.lockState = previousCursorLock;
            Cursor.visible = previousCursorVisible;
        }

        internal void ToggleAim()
        {
            if (enabled && !_showPanel && _adsMode == 1 && LegacyHelpers.IsGameplayRunning &&
                CurrentWeaponTransform && CurrentMatchedData.HasValue)
                _toggleState = !_toggleState;
        }

        private void RestoreNearClip()
        {
            if (adjustedCamera) adjustedCamera.nearClipPlane = originalNearClip;
            adjustedCamera = null;
        }

        void Update()
        {
            if (_gameCam == null) InitCam();



            if (_isListeningForKey)
            {
                foreach (KeyCode kcode in Enum.GetValues(typeof(KeyCode)))
                {
                    if (kcode == KeyCode.Mouse0) continue;
                    if (Input.GetKeyDown(kcode))
                    {
                        AdsKey = kcode;
                        PlayerPrefs.SetInt("MDMP_ADS_Key", (int)AdsKey);
                        PlayerPrefs.Save();
                        _isListeningForKey = false;
                        break;
                    }
                }
                return;
            }

            UpdateWeapon();

            bool canAdsInput = CurrentWeaponTransform != null && CurrentMatchedData.HasValue;

            if (_adsMode == 0) // 长按
            {
                IsAiming = !_showPanel && GetAdsKeyDownState() && canAdsInput;
            }
            else if (_adsMode == 1) // 点击
            {

                IsAiming = _toggleState && canAdsInput;
                if (!canAdsInput) _toggleState = false;
            }

            if (!IsAiming) RestoreNearClip();

            if (CurrentWeaponTransform == null)
            {
                IsAiming = false;
                _toggleState = false;
            }

            if (_camFirstPersonComp != null)
            {
                if (IsAiming)
                {
                    if (!_isOverridingFirstPerson)
                    {
                        _wasFirstPersonEnabled = _camFirstPersonComp.enabled;
                        _isOverridingFirstPerson = true;
                    }
                    if (!_camFirstPersonComp.enabled)
                        _camFirstPersonComp.enabled = true;
                }
                else
                {
                    if (_isOverridingFirstPerson)
                    {
                        _camFirstPersonComp.enabled = _wasFirstPersonEnabled;
                        _isOverridingFirstPerson = false;
                    }
                }
            }
        }

        private bool GetAdsKeyDownState()
        {
            if (AdsKey >= KeyCode.Mouse0 && AdsKey <= KeyCode.Mouse6)
                return Input.GetMouseButton((int)AdsKey - (int)KeyCode.Mouse0);
            return Input.GetKey(AdsKey);
        }

        private void InitCam()
        {
            try
            {
                var camType = Type.GetType("Cam, Assembly-CSharp");
                var meField = camType?.GetField("me", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                var camMe = meField?.GetValue(null) as Component;

                if (camMe != null)
                {
                    var unityCamField = camType.GetField("unityCam", BindingFlags.Public | BindingFlags.Instance);
                    _gameCam = unityCamField?.GetValue(camMe) as Camera;

                    var fpcType = Type.GetType("CamFirstPerson, Assembly-CSharp");
                    if (fpcType != null)
                    {
                        _camFirstPersonComp = camMe.GetComponent(fpcType) as MonoBehaviour;
                    }
                }
            }
            catch { }
        }

        private void UpdateWeapon()
        {
            CurrentWeaponTransform = null;
            CurrentWeaponName = "未手持武器";
            CurrentMatchedData = null;

            var pcType = Type.GetType("PlayerControl, Assembly-CSharp");
            var prop = pcType?.GetProperty("curPlyaer", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            var player = prop?.GetValue(null) as Component;

            if (player != null)
            {
                FieldInfo selectField = null;
                Type t = player.GetType();
                while (t != null && selectField == null)
                {
                    selectField = t.GetField("selectWeapone", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    t = t.BaseType;
                }
                object weapone = selectField?.GetValue(player);
                if (weapone != null)
                {
                    FieldInfo wiField = null;
                    t = weapone.GetType();
                    while (t != null && wiField == null)
                    {
                        wiField = t.GetField("weaponeInfo", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        t = t.BaseType;
                    }
                    Component wi = wiField?.GetValue(weapone) as Component;
                    if (wi != null)
                    {
                        CurrentWeaponTransform = wi.transform;
                        CurrentWeaponName = CurrentWeaponTransform.name.Replace("(Clone)", "").Trim();

                        foreach (var kvp in WeaponData)
                        {
                            if (CurrentWeaponName.IndexOf(kvp.Key, StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                CurrentMatchedData = kvp.Value;
                                break;
                            }
                        }
                    }
                }
            }
        }

        // ★ 在渲染前的最后一毫秒强制同步，消除帧率撕裂
        private void OnPreRenderCallback(Camera cam)
        {
            if (cam != _gameCam || _gameCam == null || !IsAiming) return;
            if (CurrentWeaponTransform == null || !CurrentMatchedData.HasValue) return;

            try
            {
                var data = CurrentMatchedData.Value;

                // 因为是在渲染前最后一刻读取，此时武器模型的位置早已被动画系统更新到了最精确的位置。
                // 相机直接硬贴上去，二者绝对严丝合缝，绝无残影！
                cam.transform.position = CurrentWeaponTransform.TransformPoint(data.Pos);
                cam.transform.localRotation = Quaternion.Euler(data.Rot);
                if (adjustedCamera != cam)
                {
                    RestoreNearClip();
                    adjustedCamera = cam;
                    originalNearClip = cam.nearClipPlane;
                }
                cam.nearClipPlane = 0.01f;
            }
            catch { }
        }

        private void OnGUI()
        {
            if (!_showPanel) return;

            if (_headerStyle == null)
            {
                _headerStyle = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold };
                _headerStyle.normal.textColor = new Color(1f, 0.9f, 0.3f, 1f);
                _labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 15 };
                _labelStyle.normal.textColor = Color.white;
                _btnStyle = new GUIStyle(GUI.skin.button) { fontSize = 15, fontStyle = FontStyle.Bold };

                _bgGreen = MakeTex(2, 2, new Color(0.2f, 0.7f, 0.3f, 1f));
                _bgDark = MakeTex(2, 2, new Color(0.2f, 0.2f, 0.2f, 1f));

                _modeSelectedStyle = new GUIStyle(GUI.skin.button) { fontSize = 15, fontStyle = FontStyle.Bold };
                _modeSelectedStyle.normal.background = _bgGreen;
                _modeSelectedStyle.hover.background = _bgGreen;
                _modeSelectedStyle.normal.textColor = Color.white;

                _modeNormalStyle = new GUIStyle(GUI.skin.button) { fontSize = 15 };
                _modeNormalStyle.normal.background = _bgDark;
                _modeNormalStyle.hover.background = _bgDark;
                _modeNormalStyle.normal.textColor = Color.gray;
            }

            float w = 420f;
            float h = 280f;
            float x = Screen.width - w - 20f;
            float y = 20f;

            GUI.color = new Color(0.05f, 0.05f, 0.08f, 0.95f);
            GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
            GUI.color = new Color(0.3f, 0.9f, 0.3f, 0.9f);
            GUI.DrawTexture(new Rect(x, y, w, 2f), Texture2D.whiteTexture);
            GUI.color = Color.white;

            GUILayout.BeginArea(new Rect(x + 15, y + 15, w - 30, h - 30));

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("中文", _langIndex == 0 ? _modeSelectedStyle : _modeNormalStyle)) { _langIndex = 0; PlayerPrefs.SetInt("MDMP_ADS_Lang", 0); }
            if (GUILayout.Button("English", _langIndex == 1 ? _modeSelectedStyle : _modeNormalStyle)) { _langIndex = 1; PlayerPrefs.SetInt("MDMP_ADS_Lang", 1); }
            if (GUILayout.Button("Русский", _langIndex == 2 ? _modeSelectedStyle : _modeNormalStyle)) { _langIndex = 2; PlayerPrefs.SetInt("MDMP_ADS_Lang", 2); }

            GUILayout.FlexibleSpace();
            if (GUILayout.Button("X", _btnStyle, GUILayout.Width(30), GUILayout.Height(30)))
            {
                ClosePanel();
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(10);
            GUILayout.Label(L("【 武器开镜系统 (Alt+A) 】", "[ Weapon ADS System (Alt+A) ]", "[ Оружейная система ADS (Alt+A) ]"), _headerStyle);
            GUILayout.Space(10);

            GUILayout.BeginHorizontal();
            GUILayout.Label(L("开镜按键:", "ADS Key:", "Клавиша ADS:"), _labelStyle);
            if (_adsMode == 0)
            {
                if (GUILayout.Button(AdsKey.ToString(), _btnStyle, GUILayout.Width(100))) _isListeningForKey = true;
            }
            else GUILayout.Label(L("在 BCL 热键中修改", "Set in BCL Hotkeys", "Назначается в горячих клавишах BCL"), _labelStyle);
            GUILayout.EndHorizontal();

            if (_isListeningForKey)
            {
                GUILayout.Label(L("请按键盘或鼠标键...", "Press any key...", "Нажмите клавишу..."), _labelStyle);
            }

            GUILayout.Space(10);
            GUILayout.Label(L("开镜模式:", "ADS Mode:", "Режим ADS:"), _labelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(L("长按", "Hold", "Удержание"), _adsMode == 0 ? _modeSelectedStyle : _modeNormalStyle, GUILayout.Height(35))) { _adsMode = 0; PlayerPrefs.SetInt("MDMP_ADS_Mode", 0); }
            if (GUILayout.Button(L("点击", "Toggle", "Переключение"), _adsMode == 1 ? _modeSelectedStyle : _modeNormalStyle, GUILayout.Height(35))) { _adsMode = 1; PlayerPrefs.SetInt("MDMP_ADS_Mode", 1); }
            GUILayout.EndHorizontal();

            GUILayout.Space(15);
            GUILayout.Label(L("当前武器: ", "Current Weapon: ", "Текущее оружие: ") + CurrentWeaponName, _labelStyle);

            GUILayout.EndArea();
        }
    }
}