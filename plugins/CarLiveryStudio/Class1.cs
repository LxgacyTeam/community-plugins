using BigCityLegacy.Api;
using BepInEx;
using UnityEngine;
using System.IO;
using System.Collections.Generic;
using System.Reflection;
using System;
using BigCityLegacy.UI;
using Application = UnityEngine.Application;

namespace ImageOverlayMod
{
    [BepInPlugin("com.yourname.imageoverlay", "Image Overlay Mod", "22.0.10")]
    [BepInDependency("com.bigcitylegacy.baseplugin", "1.5.0")]
    [LegacyPluginApi(1, LegacyPluginFeatureLevel.ClientOnly)]
    [LegacyPluginActivation(RequiresRestart = false)]
    public class Plugin : BaseUnityPlugin, ILegacyPluginActivation
    {
        private ILegacyPluginContext api;
        private BepInEx.Configuration.ConfigEntry<bool> activation;
        private bool active;
        public bool IsEnabled => active;
        private ImageOverlayBehaviour overlay;
        private bool previousRunInBackground;
        public void Enable() => SetActivation(true);
        public void Disable() => SetActivation(false);

        private void SetActivation(bool value)
        {
            if (!overlay || active == value) return;
            ApplyActivation(value);
            activation.Value = value;
        }

        private void ApplyActivation(bool value)
        {
            if (value) previousRunInBackground = Application.runInBackground;
            Application.runInBackground = value || previousRunInBackground;
            overlay.enabled = value;
            active = value;
        }

        void Awake()
        {
            api = LegacyPluginApi.CreateContext(this);
            activation = api.Settings.Bind("Activation", "Enabled", true);
            if (api.IsDedicatedServer) return;


            var go = new GameObject("ImageOverlayRunner");
            DontDestroyOnLoad(go);
            overlay = go.AddComponent<ImageOverlayBehaviour>();
            overlay.enabled = false;
            Logger.LogInfo("[涂装垫图] 功能已加载！");

            api.UI.RegisterHotkey("menu", "Car Livery Studio controls", overlay.ToggleMenu, overlay.MenuKeys());
            api.UI.RegisterHotkey("opacity-up", "Increase overlay opacity", () => overlay.ChangeOpacity(0.01f), KeyCode.Equals);
            api.UI.RegisterHotkey("opacity-down", "Decrease overlay opacity", () => overlay.ChangeOpacity(-0.01f), KeyCode.Minus);
            api.UI.RegisterHotkey("opacity-up-numpad", "Increase overlay opacity (numpad)", () => overlay.ChangeOpacity(0.01f), KeyCode.KeypadPlus);
            api.UI.RegisterHotkey("opacity-down-numpad", "Decrease overlay opacity (numpad)", () => overlay.ChangeOpacity(-0.01f), KeyCode.KeypadMinus);
            api.UI.RegisterLauncher("Car Livery Studio", overlay.ToggleMenu);
            if (activation.Value) ApplyActivation(true);
        }

        private void OnDestroy()
        {
            api?.Dispose();
            if (!overlay) return;
            if (active) ApplyActivation(false);
            Destroy(overlay.gameObject);
        }

}

    public class ImageItem
    {
        public Texture2D tex;
        public Rect rect;
        public float aspectRatio;
        public float opacity = 0.5f;
        public string name;
    }

    public class ImageOverlayBehaviour : MonoBehaviour
    {
        private bool _isEditMode = false;
        private bool _isMinimized = false;
        private List<ImageItem> _images = new List<ImageItem>();
        private ImageItem _activeImg = null;
        private Vector3 _mouseOffset;

        private string _folderPath;
        private string _statusMessage = "";

        private CursorLockMode _originalLockMode;
        private bool _originalVisible;

        private int _langIndex = 0;

        private Camera _gameCam = null;
        private float _targetFov = 45f;
        private bool _fovLocked;
        private float originalFov;
        private Vector3 appliedCameraOffset;

        private Vector3 _camOffset = Vector3.zero;
        private Vector2 _lastMousePos;


        // ★ 新增：自定义快捷键变量
        private KeyCode _toggleKey = KeyCode.G;
        private bool _useAlt = true;
        private bool _useCtrl = false;
        private bool _useShift = false;

        // ===== LegacyUI 核心变量 =====
        private LegacyUIWindow window;
        private LegacyUIWindow miniWindow;
        private LegacyUIScaleSettings scaleSettings;
        private LegacyUIAnimationSettings animations;
        private LegacyUIDropdown langDropdown;
        private string[] langOptions = { "中文", "English", "Русский" };

        private string L(string cn, string en, string ru)
        {
            if (_langIndex == 1) return en;
            if (_langIndex == 2) return ru;
            return cn;
        }

        void Start()
        {
            if (PlayerPrefs.HasKey("LiveryRef_Lang"))
                _langIndex = PlayerPrefs.GetInt("LiveryRef_Lang");
            else
            {
                var sysLang = Application.systemLanguage;
                if (sysLang == SystemLanguage.Chinese || sysLang == SystemLanguage.ChineseSimplified || sysLang == SystemLanguage.ChineseTraditional)
                    _langIndex = 0;
                else if (sysLang == SystemLanguage.Russian)
                    _langIndex = 2;
                else
                    _langIndex = 1;
                PlayerPrefs.SetInt("LiveryRef_Lang", _langIndex);
            }


            string rootDir = Path.GetDirectoryName(Application.dataPath);
            _folderPath = Path.Combine(rootDir, "LiveryRef");

            if (!Directory.Exists(_folderPath))
            {
                Directory.CreateDirectory(_folderPath);
                _statusMessage = L("已创建 LiveryRef 文件夹，请放入图片！", "Created LiveryRef folder. Put images inside!", "Создана папка LiveryRef. Поместите туда картинки!");
            }

            LegacyInput.Init();
            scaleSettings = new LegacyUIScaleSettings();
            animations = new LegacyUIAnimationSettings();

            langDropdown = new LegacyUIDropdown(langOptions, _langIndex)
            {
                PopupWidth = 340f,
                MaxHeight = 115f,
                ItemHeight = 27f
            };

            langDropdown.SelectionChanged += delegate (int index)
            {
                _langIndex = index;
                PlayerPrefs.SetInt("LiveryRef_Lang", _langIndex);
                _statusMessage = L("语言已切换", "Language switched", "Язык изменен");
            };

            // 主窗口加上作者署名，高度拉长到 620 用于容纳新按键设置
            window = new LegacyUIWindow(
                "Livery Reference Tool <color=yellow>by: 一只car</color>",
                new Rect(20f, 20f, 360f, 620f),
                new LegacyUIWindowOptions
                {
                    BackdropBlur = false,
                    ShowCloseButton = true,
                    RightHint = "",
                    PlayerPrefsKey = "LiveryRefUI.Window",
                    InputBlockMode = LegacyUIInputBlockMode.Window
                });

            // 小方块悬浮窗
            miniWindow = new LegacyUIWindow(
                "Livery",
                new Rect(20f, 20f, 100f, 70f),
                new LegacyUIWindowOptions
                {
                    ShowCloseButton = false,
                    RightHint = ""
                });
        }

        void OnEnable() { Camera.onPreRender += OnPreRenderCallback; Camera.onPostRender += OnPostRenderCallback; }
        void OnDisable()
        {
            Camera.onPreRender -= OnPreRenderCallback;
            Camera.onPostRender -= OnPostRenderCallback;
            CloseEditor();
        }

        void OnDestroy()
        {
            foreach (var image in _images)
                if (image.tex) Destroy(image.tex);
        }

        private void CloseEditor()
        {
            if (!_isEditMode) return;
            _isEditMode = false;
            _isMinimized = false;
            if (window != null) window.Visible = false;
            if (miniWindow != null) miniWindow.Visible = false;
            Cursor.lockState = _originalLockMode;
            Cursor.visible = _originalVisible;
            if (_gameCam)
            {
                if (_fovLocked) _gameCam.fieldOfView = originalFov;
                _gameCam.transform.position -= appliedCameraOffset;
            }
            appliedCameraOffset = Vector3.zero;
            _fovLocked = false;
        }

        private void InitCam()
        {
            try
            {
                var camType = Type.GetType("Cam, Assembly-CSharp");
                if (camType == null)
                {
                    foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                    {
                        camType = asm.GetType("Cam", false);
                        if (camType != null) break;
                    }
                }
                if (camType != null)
                {
                    var meField = camType.GetField("me", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                    var camMe = meField?.GetValue(null) as Component;
                    if (camMe != null)
                    {
                        var unityCamField = camType.GetField("unityCam", BindingFlags.Public | BindingFlags.Instance | BindingFlags.NonPublic);
                        _gameCam = unityCamField?.GetValue(camMe) as Camera;
                    }
                }
            }
            catch { }
        }

        private void OnPreRenderCallback(Camera cam)
        {
            if (_gameCam == null) InitCam();
            if (_isEditMode && cam == _gameCam && cam != null)
            {
                if (_fovLocked) cam.fieldOfView = _targetFov;
                appliedCameraOffset = cam.transform.right * _camOffset.x + cam.transform.up * _camOffset.y;
                cam.transform.position += appliedCameraOffset;
            }
        }

        private void OnPostRenderCallback(Camera cam)
        {
            if (_isEditMode && cam == _gameCam && cam != null)
            {
                cam.transform.position -= appliedCameraOffset;
                appliedCameraOffset = Vector3.zero;
            }
        }

        internal KeyCode[] MenuKeys()
        {
            LoadKeybindings();
            if (_toggleKey == KeyCode.G && _useAlt && !_useCtrl && !_useShift)
                return new[] { KeyCode.LeftAlt, KeyCode.LeftShift, KeyCode.G };
            var keys = new List<KeyCode> { _toggleKey };
            if (_useCtrl) keys.Add(KeyCode.LeftControl);
            if (_useAlt) keys.Add(KeyCode.LeftAlt);
            if (_useShift) keys.Add(KeyCode.LeftShift);
            return keys.Count <= 3 && _toggleKey != KeyCode.None ? keys.ToArray() :
                new[] { KeyCode.LeftAlt, KeyCode.LeftShift, KeyCode.G };
        }

        internal void ChangeOpacity(float delta)
        {
            if (isActiveAndEnabled && _isEditMode && _activeImg != null)
                _activeImg.opacity = Mathf.Clamp01(_activeImg.opacity + delta);
        }

        internal void ToggleMenu()
        {
            if (!isActiveAndEnabled || window == null) return;
            if (_isEditMode)
            {
                if (_isMinimized)
                {
                    _isMinimized = false;
                    window.Visible = true;
                }
                else CloseEditor();
                return;
            }

            if (!_gameCam) InitCam();
            if (_gameCam) originalFov = _gameCam.fieldOfView;
            _originalLockMode = Cursor.lockState;
            _originalVisible = Cursor.visible;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            _isEditMode = true;
            _fovLocked = true;
            window.Visible = true;
        }

        void Update()
        {


            if (_isEditMode && !_isMinimized && window != null && !window.Visible)
            {
                CloseEditor();
                return;
            }

            if (_isEditMode)
            {
                UnityEngine.Cursor.lockState = CursorLockMode.None;
                UnityEngine.Cursor.visible = true;

                bool isOverPanel = false;
                ImageItem hoveredImg = null;
                if (!isOverPanel)
                {
                    Vector2 guiMousePos = new Vector2(Input.mousePosition.x, UnityEngine.Screen.height - Input.mousePosition.y);
                    for (int i = _images.Count - 1; i >= 0; i--)
                    {
                        if (_images[i].rect.Contains(guiMousePos))
                        {
                            hoveredImg = _images[i];
                            break;
                        }
                    }
                }

                if (hoveredImg != null) _activeImg = hoveredImg;

                float scroll = Input.mouseScrollDelta.y;
                if (scroll == 0f) scroll = Input.GetAxis("Mouse ScrollWheel");
                bool isCtrlPressed = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
                bool isShiftPressed = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);



                if (scroll != 0f && !isCtrlPressed && !isOverPanel)
                {
                    if (_gameCam == null) InitCam();
                    if (_gameCam != null)
                    {
                        _fovLocked = true;
                        _targetFov = Mathf.Clamp(_targetFov - scroll * 1f, 5f, 120f);
                    }
                }

                if (_activeImg != null && isCtrlPressed && scroll != 0f && !isOverPanel)
                {
                    float centerX = _activeImg.rect.x + _activeImg.rect.width / 2f;
                    float centerY = _activeImg.rect.y + _activeImg.rect.height / 2f;
                    float step = 10f;
                    if (scroll > 0) _activeImg.rect.width += step;
                    else if (scroll < 0) _activeImg.rect.width -= step;
                    _activeImg.rect.width = Mathf.Clamp(_activeImg.rect.width, 50f, 3000f);
                    _activeImg.rect.height = _activeImg.rect.width / _activeImg.aspectRatio;
                    _activeImg.rect.x = centerX - _activeImg.rect.width / 2f;
                    _activeImg.rect.y = centerY - _activeImg.rect.height / 2f;
                }

                if (isShiftPressed && !isOverPanel)
                {
                    if (Input.GetMouseButtonDown(1)) _lastMousePos = Input.mousePosition;
                    if (Input.GetMouseButton(1))
                    {
                        Vector2 currentPos = Input.mousePosition;
                        Vector2 delta = currentPos - _lastMousePos;
                        _lastMousePos = currentPos;
                        _camOffset.x -= delta.x * 0.002f;
                        _camOffset.y -= delta.y * 0.002f;
                    }
                }
                else if (_activeImg != null && !isOverPanel)
                {
                    if (Input.GetMouseButtonDown(1))
                    {
                        _mouseOffset = Input.mousePosition - new Vector3(_activeImg.rect.x, UnityEngine.Screen.height - _activeImg.rect.y - _activeImg.rect.height, 0);
                        _images.Remove(_activeImg);
                        _images.Add(_activeImg);
                    }
                    if (Input.GetMouseButton(1))
                    {
                        Vector3 currentMouse = Input.mousePosition - _mouseOffset;
                        _activeImg.rect.x = currentMouse.x;
                        _activeImg.rect.y = UnityEngine.Screen.height - currentMouse.y - _activeImg.rect.height;
                    }
                }
            }
        }

        void OnGUI()
        {
            GUI.depth = -1000;

            foreach (var img in _images)
            {
                GUI.color = new Color(1f, 1f, 1f, img.opacity);
                GUI.DrawTexture(img.rect, img.tex, ScaleMode.StretchToFill, true);
            }
            GUI.color = Color.white;

            if (_isEditMode)
            {
                using (new LegacyUIGuiScope(-10000, scaleSettings, animations, null))
                {
                    if (_isMinimized)
                    {
                        if (miniWindow != null && miniWindow.IsRendered)
                        {
                            miniWindow.Draw(delegate (Rect content)
                            {
                                if (LegacyUI.GreenButton(new Rect(content.x + 5, content.y + 5, content.width - 10, content.height - 10), L("[ 展开 ]", "[ Expand ]", "[ Развернуть ]")))
                                {
                                    _isMinimized = false;
                                    window.Visible = true;
                                }
                            });
                        }
                    }
                    else
                    {
                        if (window != null && window.IsRendered)
                        {
                            langDropdown.HandlePopupInput();
                            window.Draw(DrawWindowContent);
                            langDropdown.DrawPopup();
                        }
                    }
                }
            }
        }

        private void DrawWindowContent(Rect content)
        {
            LegacyUILayout ui = new LegacyUILayout(content, 7f);

            langDropdown.Draw(ui.Row(27f));
            ui.Space(8);

            if (LegacyUI.GreenButton(ui.Row(32f), L("从 LiveryRef 加载全部图片", "Load All Images", "Загрузить все картинки")))
                LoadImagesFromFolder();

            if (LegacyUI.DangerButton(ui.Row(28f), L("关闭所有已加载图片", "Close All Images", "Закрыть все картинки")))
                ClearAllImages();

            ui.Space(4);

            if (LegacyUI.Button(ui.Row(30f), L("恢复默认设置", "Restore Defaults", "Сброс настроек")))
                ResetToDefault();

            if (LegacyUI.Button(ui.Row(30f), L("最小化到小方块", "Minimize Panel", "Свернуть панель")))
            {
                _isMinimized = true;
                window.Visible = false;
            }

            ui.Space(8);

            // ★ 新增：快捷键设置 UI
            Rect keyRow = ui.Row(30f);
            float halfW = keyRow.width / 2f;

            // 修复：去掉了 _panelLabelStyle 参数，使用默认样式
            LegacyUI.Label(keyRow, L("在 BCL 热键中修改", "Rebind in BCL Hotkeys", "Назначается в горячих клавишах BCL"));

            if (_activeImg != null)
            {
                LegacyUI.Label(ui.Row(20f), L($"悬停: {_activeImg.name}", $"Hovered: {_activeImg.name}", $"Текущая: {_activeImg.name}"));
                LegacyUI.Label(ui.Row(20f), L($"透明度: {(_activeImg.opacity * 100):F0}%", $"Opacity: {(_activeImg.opacity * 100):F0}%", $"Прозрачность: {(_activeImg.opacity * 100):F0}%"));
                _activeImg.opacity = LegacyUI.HorizontalSlider(ui.Row(20f), _activeImg.opacity, 0f, 1f);
            }
            else
            {
                LegacyUI.HintBox(ui.Row(28f), L("将光标移动到图片上以调整", "Hover over an image to adjust", "Наведите на картинку"));
            }

            ui.Space(8);
            LegacyUI.Label(ui.Row(20f), L($"当前全局 FOV: {_targetFov:F0}°", $"Current FOV: {_targetFov:F0}°", $"Текущий FOV: {_targetFov:F0}°"));
            ui.Space(10);

            string hotkeys = L(
                "<b>【快捷键指南】</b>\n" +
                "<color=yellow>按键设置</color> : 开启 / 关闭此面板\n" +
                "<color=yellow>鼠标右键拖动</color> : 移动光标下的图片\n" +
                "<color=yellow>Shift + 鼠标右键</color> : 平移摄像机视角\n" +
                "<color=yellow>Ctrl + 鼠标滚轮</color> : 缩放光标下的图片\n" +
                "<color=yellow>鼠标滚轮</color> : 加减 FOV\n" +
                "<color=yellow>键盘 + / - 键</color> : 微调光标下图片透明度",

                "<b>[Hotkeys]</b>\n" +
                "<color=yellow>Custom Key</color> : Toggle Panel\n" +
                "<color=yellow>RMB Drag</color> : Move hovered image\n" +
                "<color=yellow>Shift + RMB</color> : Move Camera\n" +
                "<color=yellow>Ctrl + Wheel</color> : Scale hovered image\n" +
                "<color=yellow>Wheel</color> : Adjust FOV\n" +
                "<color=yellow>+ / - Keys</color> : Hovered image opacity",

                "<b>[Горячие клавиши]</b>\n" +
                "<color=yellow>Своя клавиша</color> : Открыть / Закрыть\n" +
                "<color=yellow>ПКМ</color> : Двигать картинку под курсором\n" +
                "<color=yellow>Shift + ПКМ</color> : Двигать камеру\n" +
                "<color=yellow>Ctrl + Колесо</color> : Масштаб\n" +
                "<color=yellow>Колесо</color> : Изменить FOV\n" +
                "<color=yellow>Клавиши + / -</color> : Прозрачность"
            );

            LegacyUI.HintBox(ui.Row(135f), hotkeys);

            if (!string.IsNullOrEmpty(_statusMessage))
                LegacyUI.Status(ui.Row(22f), _statusMessage);
        }

        // ★ 辅助方法：获取按键字符串




        private void LoadKeybindings()
        {
            if (PlayerPrefs.HasKey("LiveryRef_ToggleKey"))
            {
                try { _toggleKey = (KeyCode)Enum.Parse(typeof(KeyCode), PlayerPrefs.GetString("LiveryRef_ToggleKey")); }
                catch { _toggleKey = KeyCode.G; }
                _useAlt = PlayerPrefs.GetInt("LiveryRef_UseAlt", 1) == 1;
                _useCtrl = PlayerPrefs.GetInt("LiveryRef_UseCtrl", 0) == 1;
                _useShift = PlayerPrefs.GetInt("LiveryRef_UseShift", 0) == 1;
            }
            else
            {
                _toggleKey = KeyCode.G;
                _useAlt = true;
                _useCtrl = false;
                _useShift = false;
            }
        }

        private void ClearAllImages()
        {
            foreach (var img in _images)
            {
                if (img.tex != null) Destroy(img.tex);
            }
            _images.Clear();
            _activeImg = null;
            _statusMessage = L("已关闭所有图片", "All images closed", "Все картинки закрыты");
        }

        private void ResetToDefault()
        {
            _targetFov = 45f;
            _fovLocked = true;
            _camOffset = Vector3.zero;

            foreach (var img in _images)
            {
                img.opacity = 0.5f;
                float screenW = UnityEngine.Screen.width;
                float screenH = UnityEngine.Screen.height;
                img.rect.width = screenW;
                img.rect.height = screenW / img.aspectRatio;
                if (img.rect.height < screenH)
                {
                    img.rect.height = screenH;
                    img.rect.width = screenH * img.aspectRatio;
                }
                img.rect.x = (screenW - img.rect.width) / 2f;
                img.rect.y = (screenH - img.rect.height) / 2f;
            }
            _statusMessage = L("已恢复默认设置", "Defaults restored", "Настройки сброшены");
        }

        private void LoadImagesFromFolder()
        {
            if (!Directory.Exists(_folderPath))
            {
                Directory.CreateDirectory(_folderPath);
                _statusMessage = L("已创建文件夹，请放入图片！", "Created folder. Put images inside!", "Создана папка. Поместите картинки!");
                return;
            }

            foreach (var img in _images)
            {
                if (img.tex != null) Destroy(img.tex);
            }
            _images.Clear();
            _activeImg = null;

            string[] extensions = { "*.png", "*.jpg", "*.jpeg" };
            List<string> files = new List<string>();
            foreach (var ext in extensions) files.AddRange(Directory.GetFiles(_folderPath, ext));

            foreach (var path in files)
            {
                try
                {
                    byte[] fileData = File.ReadAllBytes(path);
                    Texture2D tex = new Texture2D(2, 2);

                    if (ImageConversion.LoadImage(tex, fileData))
                    {
                        if (tex.width > 2048 || tex.height > 2048)
                        {
                            float ratio = Mathf.Min(2048f / tex.width, 2048f / tex.height);
                            int newW = Mathf.RoundToInt(tex.width * ratio);
                            int newH = Mathf.RoundToInt(tex.height * ratio);
                            RenderTexture rt = RenderTexture.GetTemporary(newW, newH);
                            Graphics.Blit(tex, rt);
                            RenderTexture prev = RenderTexture.active;
                            RenderTexture.active = rt;
                            Texture2D newTex = new Texture2D(newW, newH, TextureFormat.RGBA32, false);
                            newTex.ReadPixels(new Rect(0, 0, newW, newH), 0, 0);
                            newTex.Apply();
                            RenderTexture.active = prev;
                            RenderTexture.ReleaseTemporary(rt);
                            Destroy(tex);
                            tex = newTex;
                        }

                        var newImg = new ImageItem
                        {
                            tex = tex,
                            aspectRatio = (float)tex.width / tex.height,
                            opacity = 0.5f,
                            name = Path.GetFileName(path)
                        };

                        float screenW = UnityEngine.Screen.width;
                        float screenH = UnityEngine.Screen.height;
                        newImg.rect = new Rect(0, 0, screenW, screenW / newImg.aspectRatio);

                        if (newImg.rect.height < screenH)
                        {
                            newImg.rect.height = screenH;
                            newImg.rect.width = screenH * newImg.aspectRatio;
                        }
                        newImg.rect.x = (screenW - newImg.rect.width) / 2f;
                        newImg.rect.y = (screenH - newImg.rect.height) / 2f;
                        _images.Add(newImg);
                    }
                }
                catch (System.Exception e)
                {
                    Debug.LogError($"[涂装垫图] 加载失败 {path}: {e.Message}");
                }
            }

            if (_images.Count > 0)
            {
                _activeImg = _images[_images.Count - 1];
                _statusMessage = L($"成功加载 {_images.Count} 张图片", $"Loaded {_images.Count} images", $"Загружено {_images.Count} картинок");
            }
            else
            {
                _statusMessage = L("文件夹里没有图片！", "No images in folder!", "В папке нет картинок!");
            }
        }
    }
}
