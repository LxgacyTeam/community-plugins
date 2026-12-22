using BigCityLegacy.Api;
using BepInEx;
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using static System.Runtime.CompilerServices.RuntimeHelpers;

namespace AirborneVehicleControl
{
    [BepInPlugin("com.yourname.airbornevehiclecontrol", "Airborne Vehicle Control", "1.0.1")]
    [BepInDependency("com.bigcitylegacy.baseplugin", "1.5.0")]
    [LegacyPluginApi(1, LegacyPluginFeatureLevel.ClientOnly)]
    [LegacyPluginActivation(RequiresRestart = false)]
    public class AirborneVehiclePlugin : BaseUnityPlugin, ILegacyPluginActivation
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

        // =====================================================================
        //  基础参数（正常空中微调时使用）
        // =====================================================================
        private const float PitchAngularAcceleration = 2.0f;
        private const float RollAngularAcceleration = 5.0f;
        private const float MaxPitchAngularSpeed = 10.0f;
        private const float MaxRollAngularSpeed = 10.0f;
        private const float AngularDamping = 1.15f;

        // =====================================================================
        //  ★ 翻车时自动增强参数
        // =====================================================================
        // 车身 up 与世界上方向的点积：
        //   upDot = 1.0  →  正立
        //   upDot = 0.5  →  倾斜约 60°（开始触发）
        //   upDot = 0.0  →  侧翻 90°（flipFactor ≈ 0.33）
        //   upDot = -1.0 →  完全倒扣（flipFactor = 1.0）
        //
        //   flipFactor = clamp01((0.5 - upDot) / 1.5)
        //
        // 力度随 flipFactor 线性放大：
        private const float FlipAccelBoost = 4.0f;    // 加速度最高 4 倍（2→8，5→20）
        private const float FlipSpeedBoost = 2.5f;    // 最大角速度最高 2.5 倍（10→25）
        private const float FlipDampingReduce = 0.75f; // 阻尼最多衰减 75%（1.15→0.29）

        // =====================================================================
        //  离地检测射线参数（仅作 fallback）
        // =====================================================================
        private const float GroundProbeDistance = 0.38f;
        private const float GroundProbeStartHeight = 0.12f;

        private CarControl _lastCar;
        private Rigidbody _lastBody;
        private Collider[] _colliders = new Collider[0];
        private FieldInfo _parentControlField;

        // CarPh 物理反射缓存
        private CarPh _cachedCarPh;
        private FieldInfo _carPhNumContactsField;
        private FieldInfo _carPhIsFlyField;

        // ModLoaderPlugin 集合反射缓存
        private static bool _modLoaderScanned = false;
        private static object _airplaneCarsSet = null;
        private static MethodInfo _airplaneCarsContains = null;
        private static object _boatWaterSet = null;
        private static MethodInfo _boatWaterContains = null;

        // 调试日志用
        private float _lastLoggedFlipFactor = -1f;
        private float _debugLogTimer = 0f;

        private void Awake()
        {
            api = LegacyPluginApi.CreateContext(this);
            activation = api.Settings.Bind("Activation", "Enabled", true);
            if (api.IsDedicatedServer) return;

            _parentControlField = typeof(Control).GetField(
                "parent_control",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);

            var bf = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            _carPhNumContactsField = typeof(CarPh).GetField("num_wheel_contacts", bf);
            _carPhIsFlyField = typeof(CarPh).GetField("is_fly", bf);

            ScanModLoaderSets();

            Logger.LogInfo(
                "[AirborneVehicleControl] 已加载。接地判定：CarPh.num_wheel_contacts / is_fly " +
                $"（num_wheel_contacts: {(_carPhNumContactsField != null ? "OK" : "缺失")}，" +
                $"is_fly: {(_carPhIsFlyField != null ? "OK" : "缺失")}，" +
                $"AirplaneCars: {(_airplaneCarsContains != null ? "OK" : "缺失")}，" +
                $"BoatWaterMode: {(_boatWaterContains != null ? "OK" : "缺失")}）");
            Logger.LogInfo(
                "[AirborneVehicleControl] 翻车增强：加速度 x" + FlipAccelBoost +
                "，角速度 x" + FlipSpeedBoost +
                "，阻尼衰减 " + (FlipDampingReduce * 100f) + "%");

            api.UI.RegisterLauncher("SkyBalance", ToggleStatus);
            initialized = true;
            ApplyActivation(activation.Value);
        }

        private void FixedUpdate()
        {
            if (!active) return;
            CarControl car = GetCurrentCar();
            if (car == null) { ResetCachedVehicle(); return; }

            Rigidbody rb = GetVehicleRigidbody(car);
            if (rb == null) return;

            if (car != _lastCar || rb != _lastBody)
                CacheVehicle(car, rb);

            if (IsGrounded(car, rb))
                return;

            float dt = Time.fixedDeltaTime;
            float pitchInput = 0f;
            float rollInput = 0f;

            if (Input.GetKey(KeyCode.W)) pitchInput = 1f;
            else if (Input.GetKey(KeyCode.S)) pitchInput = -1f;

            if (Input.GetKey(KeyCode.A)) rollInput = -1f;
            else if (Input.GetKey(KeyCode.D)) rollInput = 1f;

            // =================================================================
            //  ★ 核心：根据车身姿态动态计算力度倍率
            // =================================================================
            Vector3 worldUp = rb.rotation * Vector3.up;
            float upDot = Vector3.Dot(worldUp, Vector3.up); // 1=正立, 0=侧翻, -1=倒扣
            float flipFactor = Mathf.Clamp01((0.5f - upDot) / 1.5f);

            float accelMul = 1f + flipFactor * (FlipAccelBoost - 1f);
            float speedMul = 1f + flipFactor * (FlipSpeedBoost - 1f);
            float dampMul = 1f - flipFactor * FlipDampingReduce;

            float effPitchAccel = PitchAngularAcceleration * accelMul;
            float effRollAccel = RollAngularAcceleration * accelMul;
            float effMaxPitchSpd = MaxPitchAngularSpeed * speedMul;
            float effMaxRollSpd = MaxRollAngularSpeed * speedMul;
            float effDamping = AngularDamping * dampMul;

            Vector3 localAngularVelocity = Quaternion.Inverse(rb.rotation) * rb.angularVelocity;

            float pitchAccel = -pitchInput * effPitchAccel;
            float rollAccel = -rollInput * effRollAccel;

            localAngularVelocity.x += pitchAccel * dt;
            localAngularVelocity.z += rollAccel * dt;

            if (Mathf.Abs(pitchInput) < 0.01f)
                localAngularVelocity.x = Mathf.MoveTowards(
                    localAngularVelocity.x, 0f, effDamping * dt);

            if (Mathf.Abs(rollInput) < 0.01f)
                localAngularVelocity.z = Mathf.MoveTowards(
                    localAngularVelocity.z, 0f, effDamping * dt);

            localAngularVelocity.x = Mathf.Clamp(
                localAngularVelocity.x, -effMaxPitchSpd, effMaxPitchSpd);
            localAngularVelocity.z = Mathf.Clamp(
                localAngularVelocity.z, -effMaxRollSpd, effMaxRollSpd);

            rb.angularVelocity = rb.rotation * localAngularVelocity;

            // 调试输出：翻车状态变化时打一行（可以注释掉）
            _debugLogTimer += dt;
            if (_debugLogTimer > 1f)
            {
                _debugLogTimer = 0f;
                if (Mathf.Abs(flipFactor - _lastLoggedFlipFactor) > 0.15f)
                {
                    _lastLoggedFlipFactor = flipFactor;
                    Logger.LogInfo(
                        $"[Airborne] upDot={upDot:F2} flipFactor={flipFactor:F2} " +
                        $"accelMul={accelMul:F2}x speedMul={speedMul:F2}x dampMul={dampMul:F2}x");
                }
            }
        }

        private void CacheVehicle(CarControl car, Rigidbody rb)
        {
            _lastCar = car;
            _lastBody = rb;
            _colliders = car.GetComponentsInChildren<Collider>(true);
            _cachedCarPh = car.GetComponentInChildren<CarPh>();
        }

        // =====================================================================
        //  接地判定（读游戏自己的物理接触状态）
        // =====================================================================
        private bool IsGrounded(CarControl car, Rigidbody rb)
        {
            if (IsSpecialVehicle(car)) return true;

            if (_cachedCarPh != null)
            {
                try
                {
                    if (_carPhNumContactsField != null)
                        return (int)_carPhNumContactsField.GetValue(_cachedCarPh) > 0;
                    if (_carPhIsFlyField != null)
                        return !(bool)_carPhIsFlyField.GetValue(_cachedCarPh);
                }
                catch { }
            }
            return IsGroundedByRaycast(car, rb);
        }

        private static bool IsSpecialVehicle(CarControl car)
        {
            if (car == null) return false;
            ScanModLoaderSets();
            try
            {
                if (_airplaneCarsSet != null && _airplaneCarsContains != null &&
                    (bool)_airplaneCarsContains.Invoke(_airplaneCarsSet, new object[] { car }))
                    return true;
                if (_boatWaterSet != null && _boatWaterContains != null &&
                    (bool)_boatWaterContains.Invoke(_boatWaterSet, new object[] { car }))
                    return true;
            }
            catch { }
            return false;
        }

        private static void ScanModLoaderSets()
        {
            if (_modLoaderScanned) return;
            _modLoaderScanned = true;
            try
            {
                Type mlType = null;
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    mlType = asm.GetType("MDMP_ModLoader.ModLoaderPlugin", false);
                    if (mlType != null) break;
                }
                if (mlType == null) return;

                var sbf = BindingFlags.Public | BindingFlags.Static;

                var airField = mlType.GetField("AirplaneCars", sbf);
                if (airField != null)
                {
                    _airplaneCarsSet = airField.GetValue(null);
                    if (_airplaneCarsSet != null)
                        _airplaneCarsContains = _airplaneCarsSet.GetType().GetMethod(
                            "Contains", new[] { typeof(CarControl) });
                }

                var boatField = mlType.GetField("BoatWaterMode", sbf);
                if (boatField != null)
                {
                    _boatWaterSet = boatField.GetValue(null);
                    if (_boatWaterSet != null)
                        _boatWaterContains = _boatWaterSet.GetType().GetMethod(
                            "Contains", new[] { typeof(CarControl) });
                }
            }
            catch { }
        }

        // =====================================================================
        //  Fallback：射线方案
        // =====================================================================
        private bool IsGroundedByRaycast(CarControl car, Rigidbody rb)
        {
            Bounds bounds = GetVehicleBounds(car, rb);
            Vector3 center = bounds.center;
            float y = bounds.min.y + GroundProbeStartHeight;
            float x = bounds.extents.x * 0.78f;
            float z = bounds.extents.z * 0.78f;

            Vector3[] probes =
            {
                new Vector3(center.x - x, y, center.z - z),
                new Vector3(center.x + x, y, center.z - z),
                new Vector3(center.x - x, y, center.z + z),
                new Vector3(center.x + x, y, center.z + z),
                new Vector3(center.x,     y, center.z)
            };

            float distance = GroundProbeStartHeight + GroundProbeDistance;

            for (int i = 0; i < probes.Length; i++)
            {
                RaycastHit[] hits = Physics.RaycastAll(
                    probes[i], Vector3.down, distance,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

                for (int h = 0; h < hits.Length; h++)
                {
                    if (hits[h].collider == null) continue;
                    if (IsPartOfVehicle(hits[h].collider.transform, car.transform)) continue;
                    return true;
                }
            }
            return false;
        }

        private Bounds GetVehicleBounds(CarControl car, Rigidbody rb)
        {
            bool found = false;
            Bounds result = new Bounds(rb.worldCenterOfMass, Vector3.one);
            if (_colliders != null)
            {
                for (int i = 0; i < _colliders.Length; i++)
                {
                    Collider c = _colliders[i];
                    if (c == null || c.isTrigger || !c.enabled) continue;
                    if (!found) { result = c.bounds; found = true; }
                    else result.Encapsulate(c.bounds);
                }
            }
            return result;
        }

        private static bool IsPartOfVehicle(Transform candidate, Transform vehicle)
        {
            return candidate == vehicle || candidate.IsChildOf(vehicle);
        }

        private static Rigidbody GetVehicleRigidbody(UnityEngine.Component car)
        {
            Rigidbody rb = car.GetComponent<Rigidbody>();
            if (rb == null) rb = car.GetComponentInChildren<Rigidbody>();
            return rb;
        }

        private CarControl GetCurrentCar()
        {
            try
            {
                PropertyInfo playerProperty = typeof(PlayerControl).GetProperty(
                    "curPlyaer",
                    BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                object playerObject = playerProperty != null
                    ? playerProperty.GetValue(null, null) : null;

                UnityEngine.Component player = playerObject as UnityEngine.Component;
                if (player == null) return null;

                UnityEngine.Component parentControl = _parentControlField != null
                    ? _parentControlField.GetValue(player) as UnityEngine.Component : null;

                if (parentControl == null) return null;
                return parentControl.GetComponent<CarControl>();
            }
            catch (Exception e)
            {
                Logger.LogDebug("[AirborneVehicleControl] 获取当前车辆失败：" + e.Message);
                return null;
            }
        }

        private void ResetCachedVehicle()
        {
            _lastCar = null;
            _lastBody = null;
            _colliders = new Collider[0];
            _cachedCarPh = null;
        }

        private void OnDestroy() {
            api?.Dispose();
 ResetCachedVehicle(); }

        private bool showStatus = true;

        private void ToggleStatus() { if (active) showStatus = !showStatus; }

        private void OnGUI()
        {
            if (!active || !showStatus || !LegacyHelpers.IsGameplayRunning) return;
            GUIStyle style = new GUIStyle(GUI.skin.label);
            style.fontSize = Mathf.RoundToInt(16 * Mathf.Clamp(Screen.width / 1920f, 0.75f, 1.4f));
            style.fontStyle = FontStyle.Bold;
            style.normal.textColor = Color.white;
            style.alignment = TextAnchor.UpperRight;
            GUI.Label(new Rect(Screen.width - 390, 8, 380, 28),
                "Airborne Vehicle Control  [AUTO ON]", style);
        }

        private void OnActivationChanged(bool value) { if (!value) ResetCachedVehicle(); }
}
}