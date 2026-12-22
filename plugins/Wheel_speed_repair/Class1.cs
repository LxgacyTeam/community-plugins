using BigCityLegacy.Api;
using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace MDMP_WheelRotationFix
{
    [BepInPlugin(
        "com.mcnb1.mdmp.wheelspeedfix",
        "MDMP Wheel Speed Fix",
        "1.2.1"
    )]
    [BepInDependency("com.bigcitylegacy.baseplugin", "1.5.0")]
    [LegacyPluginApi(1, LegacyPluginFeatureLevel.ClientOnly)]
    [LegacyPluginActivation(RequiresRestart = false)]
    public class WheelFixPlugin : BaseUnityPlugin, ILegacyPluginActivation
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

        internal static ConfigEntry<float> SpeedMultiplier;
        internal static ConfigEntry<float> VisualRadiusFactor;
        internal static ConfigEntry<bool> RearLockOnHandbrake;
        internal static ConfigEntry<float> AirAngularDeceleration;

        private Harmony _harmony;

        private void Awake()
        {
            api = LegacyPluginApi.CreateContext(this);
            activation = api.Settings.Bind("Activation", "Enabled", true);
            if (api.IsDedicatedServer) return;

            SpeedMultiplier = Config.Bind(
                "General",
                "SpeedMultiplier",
                1.0f,
                "额外转速倍率。1.0 = 按车速叠加原版转速。"
            );

            VisualRadiusFactor = Config.Bind(
                "General",
                "VisualRadiusFactor",
                0.5f,
                "视觉半径系数：视觉半径 = abs(lossyScale.y) × 本值。"
            );

            RearLockOnHandbrake = Config.Bind(
                "General",
                "RearLockOnHandbrake",
                true,
                "拉手刹时后轮视觉抱死。"
            );

            AirAngularDeceleration = Config.Bind(
                "Air",
                "AirAngularDeceleration",
                0.7f,
                new ConfigDescription(
                    "空中车轮恒定角减速度，单位：转/秒²。数值越小，车轮空转越久。",
                    new AcceptableValueRange<float>(0f, 20f)
                )
            );



            initialized = true;
            ApplyActivation(activation.Value);
        }

        private void OnDestroy()
        {
            api?.Dispose();

            _harmony?.UnpatchSelf();
        }

        private bool InstallPatch()
        {
            _harmony = new Harmony(
                "com.mcnb1.mdmp.wheelspeedfix"
            );

            var wheelType = AccessTools.TypeByName("CarPhWheel");

            if (wheelType == null)
            {
                Logger.LogError(
                    "[转速修复] 找不到 CarPhWheel"
                );
                return false;
            }

            var method =
                AccessTools.Method(wheelType, "CaclImpulce")
                ?? AccessTools.Method(wheelType, "CalcImpulse");

            if (method == null)
            {
                Logger.LogError(
                    "[转速修复] 找不到 CaclImpulce/CalcImpulse"
                );
                return false;
            }

            if (!Patch_WheelRotationSpeed.Init(
                wheelType,
                Logger
            ))
            {
                Logger.LogError(
                    "[转速修复] 字段缓存失败"
                );
                return false;
            }

            _harmony.Patch(
                method,
                prefix: new HarmonyMethod(
                    typeof(Patch_WheelRotationSpeed),
                    nameof(Patch_WheelRotationSpeed.Prefix)
                ),
                postfix: new HarmonyMethod(
                    typeof(Patch_WheelRotationSpeed),
                    nameof(Patch_WheelRotationSpeed.Postfix)
                )
            );

            Logger.LogInfo(
                $"[转速修复] 已拦截 {wheelType.Name}.{method.Name}"
            );

            Logger.LogInfo(
                "[转速修复] 三路线控制系统已初始化。"
            );
            return true;
        }

        private void OnActivationChanged(bool value)
        {
            if (value)
            {
                if (!InstallPatch()) throw new InvalidOperationException("Wheel rotation patch could not be installed.");
            }
            else _harmony?.UnpatchSelf();
        }

}

    public static class Patch_WheelRotationSpeed
    {
        // ========================================================
        // Cached reflection fields
        // ========================================================

        private static FieldInfo _carPhField;
        private static FieldInfo _radiusField;
        private static FieldInfo _isBackField;
        private static FieldInfo _rotateField;

        private static FieldInfo _bodyField;
        private static FieldInfo _inMenuField;
        private static FieldInfo _userInputField;
        private static FieldInfo _vHandBreakField;
        private static FieldInfo _isFlyField;

        // Actual engine output.
        private static FieldInfo _valUpField;

        private static FieldInfo _contactInfoField;
        private static PropertyInfo _contactInfoProp;

        private static FieldInfo _isInContactField;
        private static PropertyInfo _isInContactProp;

        private static ManualLogSource _log;

        private static int _errorCount;
        private const int MaxErrorLogs = 5;

        // ========================================================
        // Independent state for every physical wheel
        // ========================================================

        private class WheelState
        {
            public float rotateBefore;

            // Current visual rotation speed.
            // Unit: turns per second.
            public float turnsPerSecond;
        }

        private static readonly ConditionalWeakTable<object, WheelState>
            _states = new ConditionalWeakTable<object, WheelState>();

        private static WheelState GetState(object wheel)
        {
            return _states.GetValue(
                wheel,
                delegate
                {
                    return new WheelState();
                }
            );
        }

        // ========================================================
        // Initialization
        // ========================================================

        public static bool Init(
            Type wheelType,
            ManualLogSource log
        )
        {
            _log = log;

            _carPhField = AccessTools.Field(
                wheelType,
                "car_ph"
            );

            _radiusField = AccessTools.Field(
                wheelType,
                "radius_with_tire_mm"
            );

            _isBackField = AccessTools.Field(
                wheelType,
                "IsBack"
            );

            _rotateField = AccessTools.Field(
                wheelType,
                "rotate"
            );

            if (
                _carPhField == null ||
                _radiusField == null ||
                _isBackField == null ||
                _rotateField == null
            )
            {
                log.LogError(
                    "[转速修复] CarPhWheel 关键字段缺失"
                );

                return false;
            }

            Type carPhType = _carPhField.FieldType;

            _bodyField = AccessTools.Field(
                carPhType,
                "body"
            );

            _inMenuField = AccessTools.Field(
                carPhType,
                "in_menu"
            );

            _userInputField = AccessTools.Field(
                carPhType,
                "user_input"
            );

            _isFlyField = AccessTools.Field(
                carPhType,
                "is_fly"
            );

            // Read actual engine output from CarPh.val_up.
            _valUpField = AccessTools.Field(
                carPhType,
                "val_up"
            );

            if (_bodyField == null)
            {
                log.LogError(
                    "[转速修复] CarPh.body 缺失"
                );

                return false;
            }

            if (_valUpField == null)
            {
                log.LogError(
                    "[转速修复] CarPh.val_up 缺失"
                );

                return false;
            }

            if (_userInputField != null)
            {
                Type uiType = _userInputField.FieldType;

                // Only handbrake fields are accepted here.
                // Do not use v_break / v_brake:
                // they may represent the normal foot brake.

                _vHandBreakField =
                    AccessTools.Field(uiType, "v_hadbreak")
                    ?? AccessTools.Field(uiType, "v_handbreak")
                    ?? AccessTools.Field(uiType, "handbrake");
            }

            // Contact information.

            _contactInfoField = AccessTools.Field(
                wheelType,
                "contactInfo"
            );

            if (_contactInfoField == null)
            {
                _contactInfoProp = AccessTools.Property(
                    wheelType,
                    "contactInfo"
                );
            }

            Type ciType =
                _contactInfoField != null
                    ? _contactInfoField.FieldType
                    : _contactInfoProp?.PropertyType;

            if (ciType != null)
            {
                _isInContactField = AccessTools.Field(
                    ciType,
                    "isInContact"
                );

                if (_isInContactField == null)
                {
                    _isInContactProp = AccessTools.Property(
                        ciType,
                        "isInContact"
                    );
                }
            }

            if (
                (_contactInfoField == null &&
                 _contactInfoProp == null) ||
                (_isInContactField == null &&
                 _isInContactProp == null)
            )
            {
                log.LogWarning(
                    "[转速修复] 找不到 contactInfo.isInContact，" +
                    "将回退 CarPh.is_fly"
                );
            }

            if (_vHandBreakField == null)
            {
                log.LogWarning(
                    "[转速修复] 找不到手刹字段，" +
                    "后轮手刹锁止可能无法工作"
                );
            }

            log.LogInfo(
                "[转速修复] 反射字段缓存完成"
            );

            log.LogInfo(
                "[转速修复] CarPh.val_up 已成功缓存，路线1使用实际动力输出判断。"
            );

            return true;
        }

        // ========================================================
        // PREFIX
        // Save original rotate before original physics.
        // ========================================================

        public static void Prefix(object __instance)
        {
            try
            {
                if (__instance == null)
                    return;

                WheelState state = GetState(__instance);

                state.rotateBefore =
                    (float)_rotateField.GetValue(__instance);
            }
            catch (Exception e)
            {
                LogError("Prefix", e);
            }
        }

        // ========================================================
        // POSTFIX
        // Three independent rotation routes.
        // ========================================================

        public static void Postfix(object __instance)
        {
            try
            {
                if (__instance == null)
                    return;

                Component comp = __instance as Component;

                if (comp == null)
                    return;

                WheelState state = GetState(__instance);

                float dt = Time.fixedDeltaTime;

                if (dt <= 0.000001f)
                    return;

                object carPh = _carPhField.GetValue(
                    __instance
                );

                if (carPh == null)
                    return;

                bool inMenu =
                    _inMenuField != null &&
                    (bool)_inMenuField.GetValue(carPh);

                // Menu safeguard.

                if (inMenu)
                {
                    state.turnsPerSecond = 0f;

                    _rotateField.SetValue(
                        __instance,
                        0f
                    );

                    return;
                }

                Rigidbody body = _bodyField.GetValue(
                    carPh
                ) as Rigidbody;

                if (body == null)
                    return;

                bool isBack = (bool)_isBackField.GetValue(
                    __instance
                );

                // ------------------------------------------------
                // Read handbrake input.
                // ------------------------------------------------

                bool handbrake = false;

                if (_userInputField != null)
                {
                    object input = _userInputField.GetValue(
                        carPh
                    );

                    if (
                        input != null &&
                        _vHandBreakField != null
                    )
                    {
                        handbrake =
                            (float)_vHandBreakField.GetValue(
                                input
                            ) > 0.01f;
                    }
                }

                // ------------------------------------------------
                // Read actual engine output.
                //
                // Positive val_up = forward engine power.
                // Negative val_up = reverse engine power.
                // Zero val_up = no engine power.
                //
                // This value is shared by all wheels of this car.
                // ------------------------------------------------

                float valUp = (float)_valUpField.GetValue(
                    carPh
                );

                bool throttleActive =
                    Mathf.Abs(valUp) > 0.0001f;

                bool grounded = ReadIsGrounded(
                    __instance,
                    carPh
                );

                float rotateBefore = state.rotateBefore;

                float rotateAfter = (float)_rotateField.GetValue(
                    __instance
                );

                // ------------------------------------------------
                // Get unified visual radius.
                // ------------------------------------------------

                float visualRadius = GetVisualRadius(
                    comp,
                    __instance
                );

                if (visualRadius < 0.0001f)
                    return;

                float circumference =
                    2f * Mathf.PI * visualRadius;

                // ------------------------------------------------
                // ROUTE PRIORITY 1:
                // Rear handbrake.
                //
                // Works on ground and in air.
                // ------------------------------------------------

                if (
                    handbrake &&
                    isBack &&
                    WheelFixPlugin.RearLockOnHandbrake.Value
                )
                {
                    state.turnsPerSecond = 0f;

                    _rotateField.SetValue(
                        __instance,
                        rotateBefore
                    );

                    return;
                }

                // ------------------------------------------------
                // Calculate the shared kinematic rotation speed.
                //
                // This is the same calculation used by Route 1
                // and Route 2.
                // ------------------------------------------------

                float kinematicTurnsPerSecond =
                    CalculateKinematicTurnsPerSecond(
                        body,
                        circumference
                    );

                // ------------------------------------------------
                // ROUTE 1:
                // Actual engine power on ground OR in the air.
                //
                // Positive and negative val_up both activate Route 1.
                //
                // Preserve original rotation result.
                // Add kinematic visual rotation.
                // ------------------------------------------------

                if (throttleActive)
                {
                    float multiplier = Mathf.Max(
                        0f,
                        WheelFixPlugin.SpeedMultiplier.Value
                    );

                    float additionalTurnsPerSecond =
                        kinematicTurnsPerSecond * multiplier;

                    float newRotate =
                        rotateAfter +
                        additionalTurnsPerSecond * dt;

                    if (
                        Mathf.Abs(newRotate) > 1000f ||
                        float.IsNaN(newRotate) ||
                        float.IsInfinity(newRotate)
                    )
                    {
                        newRotate = 0f;
                        state.turnsPerSecond = 0f;
                    }
                    else
                    {
                        // IMPORTANT:
                        // Save TOTAL actual visual speed.
                        //
                        // This includes:
                        // 1. Original physics rotation.
                        // 2. Kinematic throttle compensation.
                        //
                        // If engine power is released in the air,
                        // Route 3 will inherit this value.

                        state.turnsPerSecond =
                            (newRotate - rotateBefore) / dt;
                    }

                    _rotateField.SetValue(
                        __instance,
                        newRotate
                    );

                    return;
                }

                // ------------------------------------------------
                // ROUTE 3:
                // Airborne wheel inertia when engine power is zero.
                //
                // Each wheel independently inherits its own
                // previous turnsPerSecond.
                // ------------------------------------------------

                if (!grounded)
                {
                    // Apply a small constant opposing angular deceleration.
                    // MoveTowards reduces the wheel's own angular speed
                    // toward zero without allowing it to reverse direction.
                    // Unit: turns per second squared.
                    float angularDeceleration = Mathf.Max(
                        0f,
                        WheelFixPlugin.AirAngularDeceleration.Value
                    );

                    state.turnsPerSecond = Mathf.MoveTowards(
                        state.turnsPerSecond,
                        0f,
                        angularDeceleration * dt
                    );

                    float newRotate =
                        rotateBefore +
                        state.turnsPerSecond * dt;

                    if (
                        Mathf.Abs(newRotate) > 1000f ||
                        float.IsNaN(newRotate) ||
                        float.IsInfinity(newRotate)
                    )
                    {
                        newRotate = 0f;
                        state.turnsPerSecond = 0f;
                    }

                    _rotateField.SetValue(
                        __instance,
                        newRotate
                    );

                    return;
                }

                // ------------------------------------------------
                // ROUTE 2:
                // Ground + no engine power.
                //
                // Ignore original rotate increment.
                // Calculate this wheel's rotation directly
                // from vehicle speed and its visual radius.
                //
                // Rear handbrake has already been handled above.
                // ------------------------------------------------

                float groundTurnsPerSecond =
                    kinematicTurnsPerSecond;

                state.turnsPerSecond =
                    groundTurnsPerSecond;

                float groundRotate =
                    rotateBefore +
                    groundTurnsPerSecond * dt;

                if (
                    Mathf.Abs(groundRotate) > 1000f ||
                    float.IsNaN(groundRotate) ||
                    float.IsInfinity(groundRotate)
                )
                {
                    groundRotate = 0f;
                    state.turnsPerSecond = 0f;
                }

                _rotateField.SetValue(
                    __instance,
                    groundRotate
                );
            }
            catch (Exception e)
            {
                LogError("Postfix", e);
            }
        }

        // ========================================================
        // Unified kinematic calculation
        //
        // Shared by Route 1 and Route 2.
        //
        // Unit: turns per second.
        // ========================================================

        private static float CalculateKinematicTurnsPerSecond(
            Rigidbody body,
            float circumference
        )
        {
            if (body == null || circumference <= 0.0001f)
                return 0f;

            Vector3 forward = body.transform.forward;

            // Preserve the same velocity source and projection
            // used by your existing 1.1.4 code.

            float speed = Vector3.Dot(
                body.velocity,
                forward
            );

            return speed / circumference;
        }

        // ========================================================
        // Visual radius
        //
        // Preferred:
        // abs(lossyScale.y) * VisualRadiusFactor
        //
        // Fallback:
        // radius_with_tire_mm
        // ========================================================

        private static float GetVisualRadius(
            Component comp,
            object wheel
        )
        {
            float scale = Mathf.Abs(
                comp.transform.lossyScale.y
            );

            float factor = Mathf.Max(
                0f,
                WheelFixPlugin.VisualRadiusFactor.Value
            );

            float visualRadius = scale * factor;

            if (visualRadius >= 0.0001f)
                return visualRadius;

            // Physical radius fallback.

            float physicalRadius = Mathf.Abs(
                (float)_radiusField.GetValue(wheel)
            );

            // Convert millimeters to meters.
            if (physicalRadius > 10f)
            {
                physicalRadius /= 1000f;
            }

            return physicalRadius;
        }

        // ========================================================
        // Ground / airborne detection
        //
        // Priority:
        // 1. contactInfo.isInContact
        // 2. CarPh.is_fly
        // ========================================================

        private static bool ReadIsGrounded(
            object wheel,
            object carPh
        )
        {
            try
            {
                if (
                    _contactInfoField != null ||
                    _contactInfoProp != null
                )
                {
                    object ci =
                        _contactInfoField != null
                            ? _contactInfoField.GetValue(wheel)
                            : _contactInfoProp.GetValue(wheel, null);

                    if (ci != null)
                    {
                        if (_isInContactField != null)
                        {
                            return (bool)_isInContactField.GetValue(
                                ci
                            );
                        }

                        if (_isInContactProp != null)
                        {
                            return (bool)_isInContactProp.GetValue(
                                ci,
                                null
                            );
                        }
                    }
                }
            }
            catch
            {
                // Continue to CarPh fallback.
            }

            try
            {
                if (_isFlyField != null)
                {
                    return !(bool)_isFlyField.GetValue(
                        carPh
                    );
                }
            }
            catch
            {
            }

            // If no reliable contact information exists,
            // assume grounded rather than unexpectedly freezing
            // all wheels.
            return true;
        }

        // ========================================================
        // Error logging
        // ========================================================

        private static void LogError(
            string stage,
            Exception e
        )
        {
            if (_errorCount++ < MaxErrorLogs)
            {
                _log?.LogWarning(
                    $"[转速修复] {stage} 异常: {e}"
                );
            }
        }
    }
}