using BigCityLegacy.Api;

using System;
using System.Reflection;
using BepInEx;
using HarmonyLib;
using UnityEngine;

namespace MdmpFreeCam
{
    [BepInPlugin("com.mdmp.freecam", "MDMP Free Cam", "1.0.1")]
    [BepInDependency("com.bigcitylegacy.baseplugin", "1.5.0")]
    [LegacyPluginApi(1, LegacyPluginFeatureLevel.ClientOnly)]
    [LegacyPluginActivation(RequiresRestart = false)]
    public class FreeCamPlugin : BaseUnityPlugin, ILegacyPluginActivation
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

        private Harmony _harmony;

        private void Awake()
        {
            api = LegacyPluginApi.CreateContext(this);
            activation = api.Settings.Bind("Activation", "Enabled", true);
            if (api.IsDedicatedServer) return;

            GameObject go = new GameObject("MdmpFreeCam");
            UnityEngine.Object.DontDestroyOnLoad(go);
            cameraControls = go.AddComponent<FreeCamBehaviour>();
            cameraControls.enabled = false;

            try
            {
                Type camType = FreeCamBehaviour.FindGameType("Cam");

                if (camType == null)
                {
                    Logger.LogWarning("[FreeCam] 找不到 Cam 类");
                }
                else
                {
                    MethodInfo[] methods = camType.GetMethods(
                        BindingFlags.Public |
                        BindingFlags.NonPublic |
                        BindingFlags.Instance);

                    MethodInfo prefix = typeof(FreeCamTurnPatch).GetMethod(
                        "Prefix",
                        BindingFlags.Public | BindingFlags.Static);

                    _harmony = new Harmony("com.mdmp.freecam");

                    int patched = 0;

                    foreach (MethodInfo method in methods)
                    {
                        if (method.Name != "turn")
                            continue;

                        _harmony.Patch(
                            method,
                            prefix: new HarmonyMethod(prefix));

                        patched++;
                    }

                    if (patched > 0)
                        Logger.LogInfo("[FreeCam] Cam.turn 补丁已安装，数量：" + patched);
                    else
                        Logger.LogWarning("[FreeCam] 找到了 Cam 类，但没有找到 turn 方法");
                }
            }
            catch (Exception e)
            {
                Logger.LogError("[FreeCam] Harmony 补丁安装失败：" + e);
            }

            Logger.LogInfo("[FreeCam] 插件已加载，Ctrl + 主键盘 5 开关相机");

            api.UI.RegisterHotkey("menu", "Follow the camera controls", OpenCamera, KeyCode.LeftControl, KeyCode.Alpha5);
            api.UI.RegisterLauncher("Follow the camera", OpenCamera);
            api.UI.RegisterHotkey("help", "Show camera help", ToggleHelp, KeyCode.LeftControl, KeyCode.LeftAlt);
            api.UI.RegisterHotkey("reset", "Reset camera", cameraControls.ResetCamera, KeyCode.LeftShift, KeyCode.T);
            api.UI.RegisterHotkey("target", "Switch camera target", cameraControls.CycleTarget, KeyCode.Alpha0);
            initialized = true;
            ApplyActivation(activation.Value);
        }

        private FreeCamBehaviour cameraControls;
        private void OpenCamera() { if (active && LegacyHelpers.IsGameplayRunning) cameraControls.ToggleCamera(); }
        private void ToggleHelp() { if (active && FreeCamBehaviour.Enabled) FreeCamBehaviour.PanelVisible = !FreeCamBehaviour.PanelVisible; }
        private void OnActivationChanged(bool value) => cameraControls.enabled = value;

        private void OnDestroy()
        {
            api?.Dispose();
            if (cameraControls) { cameraControls.enabled = false; Destroy(cameraControls.gameObject); }
            _harmony?.UnpatchSelf();
        }

}

    public static class FreeCamTurnPatch
    {
        public static bool Prefix()
        {
            return !FreeCamBehaviour.Enabled;
        }
    }

    public class FreeCamBehaviour : MonoBehaviour
    {
        public static bool Enabled = false;
        public static bool PanelVisible = true;

        public static Vector3 LocalOffset =
            new Vector3(0f, 1.5f, -4f);

        public static Vector3 LocalEuler = Vector3.zero;

        public static string TargetMode = "auto";

        public static float MouseSensitivity = 0.3f;
        public static float BaseFov = 60f;

        public static bool IsFixed = false;

        private static UnityEngine.Component _targetControl;
        private static Camera _gameCam;

        private static FieldInfo _bodyPosField;
        private static FieldInfo _bodyRotField;

        private static Type _controlType;
        private static Type _camType;
        private static Type _playerControlType;

        private float _lastMouseMoveTime;
        private const float FixedDelay = 1.0f;

        private void Awake()
        {
            _controlType = FindGameType("Control");
            _camType = FindGameType("Cam");
            _playerControlType = FindGameType("PlayerControl");

            if (_controlType != null)
            {
                BindingFlags flags =
                    BindingFlags.Public |
                    BindingFlags.NonPublic |
                    BindingFlags.Instance;

                _bodyPosField = FindFieldInHierarchy(
                    _controlType, "body_pos", flags);

                _bodyRotField = FindFieldInHierarchy(
                    _controlType, "body_rot", flags);
            }

            if (_controlType == null)
                UnityEngine.Debug.LogWarning("[FreeCam] 找不到 Control 类型");

            if (_playerControlType == null)
                UnityEngine.Debug.LogWarning("[FreeCam] 找不到 PlayerControl 类型");
        }

        private void OnEnable()
        {
            Camera.onPreRender += OnPreRenderCallback;
        }

        private void OnDisable()
        {
            Camera.onPreRender -= OnPreRenderCallback;

            if (Enabled)
            {
                RestoreGameCamera();
                Enabled = false;
            }
        }

        internal void ResetCamera()
        {
            if (!Enabled) return;
            LocalOffset = new Vector3(0f, 1.5f, -4f);
            LocalEuler = Vector3.zero;
            BaseFov = 60f;
            Camera gameCam = ResolveGameCam();
            if (gameCam != null)
                gameCam.fieldOfView = BaseFov;
        }

        internal void CycleTarget()
        {
            if (!Enabled) return;
            if (TargetMode == "auto")
                TargetMode = "vehicle";
            else if (TargetMode == "vehicle")
                TargetMode = "player";
            else
                TargetMode = "auto";
            UnityEngine.Debug.Log(
                "[FreeCam] 目标模式：" + TargetMode);
        }

        private void Update()
        {
            bool ctrlPressed =
                Input.GetKey(KeyCode.LeftControl) ||
                Input.GetKey(KeyCode.RightControl);

            if (!Enabled)
            {
                _targetControl = null;
                return;
            }

            _targetControl = ResolveTarget();

            if (_targetControl == null)
                return;

            float dt = Time.deltaTime;

            // 按住 Ctrl：慢速移动（正常速度的 20%）
            float moveSpeed = ctrlPressed ? 1f : 5f;
            float moveStep = moveSpeed * dt;

            Quaternion localRotation = Quaternion.Euler(LocalEuler);

            Vector3 camForward =
                localRotation * Vector3.forward;

            Vector3 camRight =
                localRotation * Vector3.right;

            // 相机位置调整
            if (Input.GetKey(KeyCode.UpArrow))
                LocalOffset += camForward * moveStep;

            if (Input.GetKey(KeyCode.DownArrow))
                LocalOffset -= camForward * moveStep;

            if (Input.GetKey(KeyCode.LeftArrow))
                LocalOffset -= camRight * moveStep;

            if (Input.GetKey(KeyCode.RightArrow))
                LocalOffset += camRight * moveStep;

            if (Input.GetKey(KeyCode.PageUp))
                LocalOffset += Vector3.up * moveStep;

            if (Input.GetKey(KeyCode.PageDown))
                LocalOffset -= Vector3.up * moveStep;

            // 鼠标旋转
            float mx =
                Input.GetAxis("Mouse X") *
                MouseSensitivity * 10f;

            float my =
                Input.GetAxis("Mouse Y") *
                MouseSensitivity * 10f;

            if (Mathf.Abs(mx) > 0.01f ||
                Mathf.Abs(my) > 0.01f)
            {
                LocalEuler = new Vector3(
                    LocalEuler.x - my,
                    LocalEuler.y + mx,
                    LocalEuler.z
                );

                _lastMouseMoveTime = Time.unscaledTime;
                IsFixed = false;
            }
            else
            {
                if (!IsFixed &&
                    Time.unscaledTime - _lastMouseMoveTime > FixedDelay)
                {
                    IsFixed = true;
                }
            }

            // FOV 调整
            float scroll = Input.GetAxis("Mouse ScrollWheel");

            if (Mathf.Abs(scroll) > 0.001f)
            {
                BaseFov = Mathf.Clamp(
                    BaseFov - scroll * 30f,
                    5f,
                    120f);

                Camera gameCam = ResolveGameCam();

                if (gameCam != null)
                    gameCam.fieldOfView = BaseFov;
            }


// 数字 0：切换目标模式

        }

        internal void ToggleCamera()
        {
            Enabled = !Enabled;

            UnityEngine.Debug.Log(
                "[FreeCam] " + (Enabled ? "开启" : "关闭"));

            if (Enabled)
            {
                Camera gameCam = ResolveGameCam();

                if (gameCam != null)
                    BaseFov = gameCam.fieldOfView;
                else
                    BaseFov = 60f;

                _lastMouseMoveTime = Time.unscaledTime;
                IsFixed = false;
            }
            else
            {
                RestoreGameCamera();
                _targetControl = null;
            }
        }

        private void OnPreRenderCallback(Camera cam)
        {
            if (!Enabled)
                return;

            if (_targetControl == null)
                return;

            Camera gameCam = ResolveGameCam();

            if (gameCam == null || cam != gameCam)
                return;

            try
            {
                Vector3 targetPos =
                    _targetControl.transform.position;

                Quaternion targetRot =
                    _targetControl.transform.rotation;

                if (_bodyPosField != null)
                {
                    object value =
                        _bodyPosField.GetValue(_targetControl);

                    if (value is Vector3)
                        targetPos = (Vector3)value;
                }

                if (_bodyRotField != null)
                {
                    object value =
                        _bodyRotField.GetValue(_targetControl);

                    if (value is Quaternion)
                        targetRot = (Quaternion)value;
                }

                Vector3 worldPos =
                    targetPos + targetRot * LocalOffset;

                Quaternion worldRot =
                    targetRot * Quaternion.Euler(LocalEuler);

                cam.transform.position = worldPos;
                cam.transform.rotation = worldRot;
                cam.fieldOfView = BaseFov;

                // 同步游戏自身的相机方向
                try
                {
                    if (_camType == null)
                        _camType = FindGameType("Cam");

                    if (_camType != null)
                    {
                        BindingFlags staticFlags =
                            BindingFlags.Static |
                            BindingFlags.Public |
                            BindingFlags.NonPublic;

                        FieldInfo meField =
                            _camType.GetField("me", staticFlags);

                        object camMe =
                            meField != null
                                ? meField.GetValue(null)
                                : null;

                        if (camMe != null)
                        {
                            MethodInfo setDirMethod =
                                _camType.GetMethod(
                                    "SetCamDir",
                                    BindingFlags.Public |
                                    BindingFlags.NonPublic |
                                    BindingFlags.Instance);

                            if (setDirMethod != null)
                            {
                                setDirMethod.Invoke(
                                    camMe,
                                    new object[] { worldRot });
                            }
                        }
                    }
                }
                catch (Exception e)
                {
                    UnityEngine.Debug.LogWarning(
                        "[FreeCam] SetCamDir 调用失败：" + e.Message);
                }
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogWarning(
                    "[FreeCam] 相机更新失败：" + e.Message);
            }
        }

        private static void RestoreGameCamera()
        {
            try
            {
                Camera gameCam = ResolveGameCam();

                if (gameCam == null)
                    return;

                if (_camType == null)
                    _camType = FindGameType("Cam");

                if (_camType == null)
                    return;

                BindingFlags staticFlags =
                    BindingFlags.Static |
                    BindingFlags.Public |
                    BindingFlags.NonPublic;

                BindingFlags instanceFlags =
                    BindingFlags.Instance |
                    BindingFlags.Public |
                    BindingFlags.NonPublic;

                FieldInfo meField =
                    _camType.GetField("me", staticFlags);

                object camMe =
                    meField != null
                        ? meField.GetValue(null)
                        : null;

                if (camMe == null)
                    return;

                FieldInfo lastSetField =
                    FindFieldInHierarchy(
                        camMe.GetType(),
                        "last_set_tr",
                        instanceFlags);

                if (lastSetField == null)
                    return;

                object lastSet =
                    lastSetField.GetValue(camMe);

                if (lastSet == null)
                    return;

                FieldInfo trField =
                    FindFieldInHierarchy(
                        lastSet.GetType(),
                        "tr",
                        instanceFlags);

                if (trField == null)
                    return;

                object tr = trField.GetValue(lastSet);

                if (tr == null)
                    return;

                FieldInfo posField =
                    FindFieldInHierarchy(
                        tr.GetType(),
                        "pos",
                        instanceFlags);

                FieldInfo rotField =
                    FindFieldInHierarchy(
                        tr.GetType(),
                        "rot",
                        instanceFlags);

                FieldInfo fovField =
                    FindFieldInHierarchy(
                        lastSet.GetType(),
                        "fov_y",
                        instanceFlags);

                if (posField != null)
                {
                    object pos = posField.GetValue(tr);

                    if (pos is Vector3)
                        gameCam.transform.position = (Vector3)pos;
                }

                if (rotField != null)
                {
                    object rot = rotField.GetValue(tr);

                    if (rot is Quaternion)
                        gameCam.transform.rotation = (Quaternion)rot;
                }

                if (fovField != null)
                {
                    object fov = fovField.GetValue(lastSet);

                    if (fov is float)
                        gameCam.fieldOfView = (float)fov;
                }
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogWarning(
                    "[FreeCam] 恢复原版相机失败：" + e.Message);
            }
        }

        private static Camera ResolveGameCam()
        {
            if (_gameCam != null)
                return _gameCam;

            try
            {
                if (_camType == null)
                    _camType = FindGameType("Cam");

                if (_camType == null)
                    return null;

                BindingFlags staticFlags =
                    BindingFlags.Static |
                    BindingFlags.Public |
                    BindingFlags.NonPublic;

                BindingFlags instanceFlags =
                    BindingFlags.Instance |
                    BindingFlags.Public |
                    BindingFlags.NonPublic;

                FieldInfo meField =
                    _camType.GetField("me", staticFlags);

                if (meField == null)
                    return null;

                object camMe = meField.GetValue(null);

                if (camMe == null)
                    return null;

                FieldInfo cameraField =
                    FindFieldInHierarchy(
                        camMe.GetType(),
                        "unityCam",
                        instanceFlags);

                if (cameraField == null)
                    return null;

                _gameCam =
                    cameraField.GetValue(camMe) as Camera;

                return _gameCam;
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogWarning(
                    "[FreeCam] 获取游戏相机失败：" + e.Message);

                return null;
            }
        }

        private static UnityEngine.Component ResolveTarget()
        {
            try
            {
                if (_playerControlType == null)
                    _playerControlType = FindGameType("PlayerControl");

                if (_playerControlType == null)
                    return null;

                BindingFlags staticFlags =
                    BindingFlags.Static |
                    BindingFlags.Public |
                    BindingFlags.NonPublic;

                BindingFlags instanceFlags =
                    BindingFlags.Instance |
                    BindingFlags.Public |
                    BindingFlags.NonPublic;

                object player = null;

                // 原版字段名拼写为 curPlyaer
                PropertyInfo curProperty =
                    _playerControlType.GetProperty(
                        "curPlyaer",
                        staticFlags);

                if (curProperty != null)
                    player = curProperty.GetValue(null, null);

                if (player == null)
                {
                    FieldInfo curField =
                        _playerControlType.GetField(
                            "curPlyaer",
                            staticFlags);

                    if (curField != null)
                        player = curField.GetValue(null);
                }

                UnityEngine.Component playerComponent =
                    player as UnityEngine.Component;

                if (playerComponent == null)
                    return null;

                FieldInfo parentField =
                    FindFieldInHierarchy(
                        player.GetType(),
                        "parent_control",
                        instanceFlags);

                UnityEngine.Component parent = null;

                if (parentField != null)
                {
                    parent =
                        parentField.GetValue(player)
                        as UnityEngine.Component;
                }

                if (parent == null)
                {
                    PropertyInfo parentProperty =
                        player.GetType().GetProperty(
                            "parent_control",
                            instanceFlags);

                    if (parentProperty != null)
                    {
                        parent =
                            parentProperty.GetValue(player, null)
                            as UnityEngine.Component;
                    }
                }

                if (TargetMode == "player")
                    return playerComponent;

                if (parent != null)
                    return parent;

                return playerComponent;
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogWarning(
                    "[FreeCam] 获取跟随目标失败：" + e.Message);

                return null;
            }
        }

        private void OnGUI()
        {
            if (!Enabled || !PanelVisible)
                return;

            int fontSize = Mathf.RoundToInt(
                15f * Mathf.Clamp(Screen.width / 1920f, 0.7f, 1.5f));

            GUIStyle style = new GUIStyle();
            style.fontSize = fontSize;
            style.wordWrap = true;
            style.normal.textColor = Color.yellow;

            float w = 450f;
            float h = 420f;
            float x = 15f;
            // 面板整体向上移动 60 像素，避免贴近屏幕底部
            float y = Mathf.Max(15f, Screen.height - h - 75f);

            GUI.color = new Color(0f, 0f, 0f, 0.55f);

            GUI.DrawTexture(
                new Rect(x - 12f, y - 12f, w + 24f, h + 24f),
                Texture2D.whiteTexture);

            GUI.color = Color.white;

            string text;

            switch (Application.systemLanguage)
            {
                case SystemLanguage.Chinese:
                case SystemLanguage.ChineseSimplified:
                case SystemLanguage.ChineseTraditional:
                    text =
                        "【跟随相机】\n" +
                        "--------------------------------\n" +
                        "【FOV 缩放】\n" +
                        "鼠标滚轮：拉近 / 拉远\n\n" +
                        "【位置微调】\n" +
                        "↑ / ↓：相机前后移动\n" +
                        "← / →：相机左右移动\n" +
                        "PageUp / PageDown：相机上下移动\n" +
                        "按住 Ctrl：慢速移动\n\n" +
                        "【其它】\n" +
                        "Shift + T：重置全部参数\n" +
                        "Ctrl + 主键盘 5：关闭相机\n" +
                        "Ctrl + Alt：隐藏 / 显示提示面板\n\n" +
                        "--------------------------------\n" +
                        "当前偏移：" +
                        LocalOffset.x.ToString("F1") + ", " +
                        LocalOffset.y.ToString("F1") + ", " +
                        LocalOffset.z.ToString("F1") + "\n" +
                        "当前旋转：" +
                        LocalEuler.x.ToString("F1") + ", " +
                        LocalEuler.y.ToString("F1") + ", " +
                        LocalEuler.z.ToString("F1") + "\n" +
                        "当前 FOV：" + BaseFov.ToString("F0");
                    break;

                case SystemLanguage.Russian:
                    text =
                        "【Камера слежения】\n" +
                        "--------------------------------\n" +
                        "【Масштаб FOV】\n" +
                        "Колесо мыши: приближение / отдаление\n\n" +
                        "【Настройка позиции】\n" +
                        "↑ / ↓: движение камеры вперед / назад\n" +
                        "← / →: движение камеры влево / вправо\n" +
                        "PageUp / PageDown: движение камеры вверх / вниз\n" +
                        "Удерживайте Ctrl: медленное движение\n\n" +
                        "【Прочее】\n" +
                        "Shift + T: сброс всех параметров\n" +
                        "Ctrl + 5: выключить камеру\n" +
                        "Ctrl + Alt: скрыть / показать подсказку\n\n" +
                        "--------------------------------\n" +
                        "Смещение: " +
                        LocalOffset.x.ToString("F1") + ", " +
                        LocalOffset.y.ToString("F1") + ", " +
                        LocalOffset.z.ToString("F1") + "\n" +
                        "Поворот: " +
                        LocalEuler.x.ToString("F1") + ", " +
                        LocalEuler.y.ToString("F1") + ", " +
                        LocalEuler.z.ToString("F1") + "\n" +
                        "Текущий FOV: " + BaseFov.ToString("F0");
                    break;

                default:
                    text =
                        "[Follow Camera]\n" +
                        "--------------------------------\n" +
                        "[FOV Zoom]\n" +
                        "Mouse Wheel: Zoom in / out\n\n" +
                        "[Position Adjustment]\n" +
                        "↑ / ↓: Move camera forward / backward\n" +
                        "← / →: Move camera left / right\n" +
                        "PageUp / PageDown: Move camera up / down\n" +
                        "Hold Ctrl: Move slowly\n\n" +
                        "[Other]\n" +
                        "Shift + T: Reset all parameters\n" +
                        "Ctrl + 5: Disable camera\n" +
                        "Ctrl + Alt: Hide / show hint panel\n\n" +
                        "--------------------------------\n" +
                        "Current Offset: " +
                        LocalOffset.x.ToString("F1") + ", " +
                        LocalOffset.y.ToString("F1") + ", " +
                        LocalOffset.z.ToString("F1") + "\n" +
                        "Current Rotation: " +
                        LocalEuler.x.ToString("F1") + ", " +
                        LocalEuler.y.ToString("F1") + ", " +
                        LocalEuler.z.ToString("F1") + "\n" +
                        "Current FOV: " + BaseFov.ToString("F0");
                    break;
            }

            GUI.Label(
                new Rect(x, y, w, h),
                text,
                style);
        }


        // 在当前加载的游戏程序集里查找类型
        public static Type FindGameType(string typeName)
        {
            Assembly[] assemblies =
                AppDomain.CurrentDomain.GetAssemblies();

            foreach (Assembly assembly in assemblies)
            {
                try
                {
                    Type type = assembly.GetType(typeName, false);

                    if (type != null)
                        return type;
                }
                catch
                {
                }
            }

            return null;
        }

        // 同时检查当前类和它的父类，查找私有字段
        private static FieldInfo FindFieldInHierarchy(
            Type type,
            string fieldName,
            BindingFlags flags)
        {
            while (type != null)
            {
                FieldInfo field =
                    type.GetField(fieldName, flags);

                if (field != null)
                    return field;

                type = type.BaseType;
            }

            return null;
        }
    }
}
