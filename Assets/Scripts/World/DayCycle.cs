using Fishing.Audio;
using Fishing.Game;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Fishing.World
{
    /// <summary>
    /// 昼夜循环、动态流云星月天幕、雾气、全局风力以及夜晚自动暖光马灯/木屋窗光。
    /// </summary>
    public sealed class DayCycle : MonoBehaviour
    {
        static readonly int ReflectionId = Shader.PropertyToID("_FishingReflection");
        static readonly int WindId = Shader.PropertyToID("_FishingWind");
        static readonly int ZenithId = Shader.PropertyToID("_ZenithColor");
        static readonly int HorizonId = Shader.PropertyToID("_HorizonColor");
        static readonly int GroundId = Shader.PropertyToID("_GroundColor");
        static readonly int SunColorId = Shader.PropertyToID("_SunColor");
        static readonly int CloudLightId = Shader.PropertyToID("_CloudLightColor");
        static readonly int CloudShadowId = Shader.PropertyToID("_CloudShadowColor");
        static readonly int SunDirId = Shader.PropertyToID("_SunDir");
        static readonly int MoonDirId = Shader.PropertyToID("_MoonDir");
        static readonly int CloudCoverageId = Shader.PropertyToID("_CloudCoverage");
        static readonly int CloudTimeId = Shader.PropertyToID("_CloudTime");
        static readonly int NightFactorId = Shader.PropertyToID("_NightFactor");
        static readonly int GoldenFactorId = Shader.PropertyToID("_GoldenFactor");
        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        public Light sun;
        public Material sky;
        public WaterSurface water;
        public LakeBuilder lake;
        public CaveBuilder cave;
        public FishingController fishing;
        public FishingAudio sound;
        /// <summary>全局后期处理，夜晚提高曝光，模拟眼睛适应黑暗。</summary>
        public Volume grading;

        /// <summary>当前时刻，0–24。</summary>
        [Range(0f, 24f)] public float hour = 6.6f;
        /// <summary>现实中多少分钟为游戏内一天。</summary>
        public float dayMinutes = 24f;

        Material runtimeSky;
        FloatParameter exposure;
        float dayExposure;
        float environmentTimer;
        float weatherSeed;
        float cloudClock;
        bool caveMode;
        ReflectionProbe probe;
        Texture reflection;

        public bool IsNight => hour < 5f || hour >= 19.5f;
        /// <summary>只有夜晚（19:00 至次日 05:30）才允许在木屋床上睡觉。</summary>
        public bool CanSleep => hour >= 19f || hour < 5.5f;
        /// <summary>白天光照权重 0（深夜）– 1（晴昼），供生态和音效使用。</summary>
        public float DayWeight { get; private set; } = 1f;
        /// <summary>雾的浓度 0–1。</summary>
        public float Mist { get; private set; }

        void Awake()
        {
            runtimeSky = new Material(sky);
            RenderSettings.skybox = runtimeSky;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            weatherSeed = Random.value * 100f;
            if (grading != null && grading.profile.TryGet(out ColorAdjustments adjustments))
            {
                exposure = adjustments.postExposure;
                dayExposure = exposure.value;
            }
            CreateProbe();
        }

        void CreateProbe()
        {
            const int waterLayer = 4;
            QualitySettings.realtimeReflectionProbes = true;
            water.gameObject.layer = waterLayer;

            var go = new GameObject("Lake Reflection");
            go.transform.SetParent(transform, false);
            Vector3 forward = Vector3.ProjectOnPlane(fishing.view.forward, Vector3.up).normalized;
            Vector3 position = fishing.view.position + forward * 8f;
            position.y = water.transform.position.y + 1f;
            go.transform.position = position;

            probe = go.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.clearFlags = ReflectionProbeClearFlags.Skybox;
            probe.cullingMask = ~(1 << waterLayer);
            probe.resolution = 256;
            probe.hdr = true;
            probe.shadowDistance = 0f;
            probe.nearClipPlane = 0.3f;
            probe.farClipPlane = 750f;
            probe.size = Vector3.one * 1200f;
        }

        void ApplyReflection()
        {
            Texture latest = probe.texture;
            if (latest == null || latest == reflection) return;
            reflection = latest;
            Shader.SetGlobalTexture(ReflectionId, latest);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = latest;
        }

        void OnDestroy()
        {
            if (runtimeSky != null) Destroy(runtimeSky);
        }

        /// <summary>切换户外湖畔与地下岩洞的光照/雾效模式。</summary>
        public void SetCaveMode(bool isCave, CaveBuilder caveBuilder)
        {
            caveMode = isCave;
            if (caveBuilder != null) cave = caveBuilder;
            environmentTimer = 0f;
            if (probe != null) probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            ApplyTimeOfDay(0f);
        }

        /// <summary>在木屋床上或岩洞睡袋中睡到次日清晨，立即刷新天色、光照与湖面反射。</summary>
        public void SleepUntilMorning(float morningHour = 6.25f)
        {
            hour = Mathf.Repeat(morningHour, 24f);
            environmentTimer = 0f;
            if (probe != null) probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            ApplyTimeOfDay(0f);
        }

        void Update()
        {
            hour = Mathf.Repeat(hour + Time.deltaTime * 24f / (dayMinutes * 60f), 24f);
            ApplyTimeOfDay(Time.deltaTime);
        }

        void ApplyTimeOfDay(float dt)
        {
            fishing.night = IsNight;

            // 太阳高度：6 点升起，18 点落下，12 点最高。
            float elevation = Mathf.Sin((hour - 6f) / 12f * Mathf.PI);
            float day = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.12f, 0.25f, elevation));
            float golden = Mathf.Clamp01(1f - Mathf.Abs(elevation - 0.08f) / 0.42f) * day;
            DayWeight = day;

            Vector3 sunDir, moonDir;
            UpdateLight(elevation, day, golden, out sunDir, out moonDir);

            // 风随时间缓慢变化，清晨雾更浓；岩洞内部避风，波浪更平缓。
            float wind = Mathf.PerlinNoise(weatherSeed, Time.time * 0.008f);
            water.windStrength = caveMode ? wind * 0.22f : wind;
            sound.wind = caveMode ? wind * 0.15f : wind;
            sound.dayFactor = day;
            Shader.SetGlobalFloat(WindId, wind);
            cloudClock += dt * (0.55f + wind * 1.45f);

            float dawn = Mathf.Clamp01(1f - Mathf.Abs(hour - 6.5f) / 2.5f);
            float weather = Mathf.InverseLerp(0.45f, 0.85f, Mathf.PerlinNoise(weatherSeed + 50f, Time.time * 0.006f));
            Mist = Mathf.Clamp01(Mathf.Max(dawn * 0.72f, weather * 0.85f) * (1f - 0.5f * wind));

            float clouds = Mathf.Lerp(0.32f, 0.66f, Mathf.PerlinNoise(weatherSeed + 120f, Time.time * 0.004f));
            UpdateAtmosphere(day, golden, sunDir, moonDir, clouds);
            UpdateNightLamps(day);

            // 水面反射来自天空和远山，低频刷新即可。
            environmentTimer -= dt;
            if (environmentTimer <= 0f)
            {
                environmentTimer = 2f;
                DynamicGI.UpdateEnvironment();
                probe.RenderProbe();
                probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
            }
            ApplyReflection();
        }

        void UpdateLight(float elevation, float day, float golden, out Vector3 sunDir, out Vector3 moonDir)
        {
            bool isSun = elevation > -0.08f;
            float sunElev = Mathf.Max(elevation * 62f, 2f);
            float sunHeading = Mathf.Lerp(-70f, 70f, Mathf.InverseLerp(6f, 18f, hour));
            Quaternion sunRot = Quaternion.Euler(sunElev, 180f + sunHeading, 0f);
            Quaternion moonRot = Quaternion.Euler(24f, 170f, 0f);

            sunDir = -(sunRot * Vector3.forward);
            moonDir = -(moonRot * Vector3.forward);

            // 夜晚灯源切换为清冷月光，方向与天空中明月一致。
            sun.transform.rotation = isSun ? sunRot : moonRot;
            Color sunColor = Color.Lerp(new Color(1f, 0.96f, 0.90f), new Color(1f, 0.60f, 0.30f), golden);
            sun.color = isSun ? sunColor : new Color(0.56f, 0.70f, 1f);
            sun.intensity = isSun ? Mathf.Lerp(0f, 1.65f, day) : Mathf.InverseLerp(-0.08f, -0.3f, elevation) * 0.55f;
        }

        void UpdateAtmosphere(float day, float golden, Vector3 sunDir, Vector3 moonDir, float clouds)
        {
            if (exposure != null) exposure.value = dayExposure + Mathf.Lerp(0.85f, caveMode ? 0.70f : 0f, day); // 洞里白天也照不进多少光

            // 驱动自定义流云星月天空着色器（Fishing/Sky）
            Color zenith = Color.Lerp(new Color(0.03f, 0.055f, 0.12f), new Color(0.14f, 0.36f, 0.68f), day);
            zenith = Color.Lerp(zenith, new Color(0.24f, 0.30f, 0.52f), golden * 0.55f);

            Color horizon = Color.Lerp(new Color(0.09f, 0.13f, 0.22f), new Color(0.64f, 0.75f, 0.84f), day);
            horizon = Color.Lerp(horizon, new Color(0.95f, 0.64f, 0.42f), golden * 0.72f);

            Color ground = Color.Lerp(new Color(0.05f, 0.07f, 0.10f), new Color(0.22f, 0.26f, 0.24f), day);
            Color sunGlow = Color.Lerp(new Color(1f, 0.94f, 0.82f), new Color(1f, 0.56f, 0.24f), golden);
            Color cloudLight = Color.Lerp(new Color(0.22f, 0.28f, 0.40f), new Color(1f, 0.98f, 0.94f), day);
            cloudLight = Color.Lerp(cloudLight, new Color(1f, 0.72f, 0.46f), golden * 0.85f);
            Color cloudShadow = Color.Lerp(new Color(0.07f, 0.10f, 0.18f), new Color(0.46f, 0.55f, 0.66f), day);
            cloudShadow = Color.Lerp(cloudShadow, new Color(0.54f, 0.38f, 0.44f), golden * 0.65f);

            runtimeSky.SetColor(ZenithId, zenith);
            runtimeSky.SetColor(HorizonId, horizon);
            runtimeSky.SetColor(GroundId, ground);
            runtimeSky.SetColor(SunColorId, sunGlow);
            runtimeSky.SetColor(CloudLightId, cloudLight);
            runtimeSky.SetColor(CloudShadowId, cloudShadow);
            runtimeSky.SetVector(SunDirId, new Vector4(sunDir.x, sunDir.y, sunDir.z, 0f));
            runtimeSky.SetVector(MoonDirId, new Vector4(moonDir.x, moonDir.y, moonDir.z, 0f));
            runtimeSky.SetFloat(CloudCoverageId, clouds);
            runtimeSky.SetFloat(CloudTimeId, cloudClock);
            runtimeSky.SetFloat(NightFactorId, 1f - day);
            runtimeSky.SetFloat(GoldenFactorId, golden);

            // 环境光与雾效同步跟进昼夜、霞光及岩洞地下氛围
            if (caveMode)
            {
                // 溶洞内部：天窗随昼夜透入柔和冷暖天光，并保留幽青空气透视，看清钟乳石与溶洞拱壁
                RenderSettings.ambientSkyColor = Color.Lerp(new Color(0.30f, 0.40f, 0.52f), new Color(0.58f, 0.69f, 0.76f), day);
                RenderSettings.ambientEquatorColor = Color.Lerp(new Color(0.25f, 0.32f, 0.40f), new Color(0.50f, 0.56f, 0.59f), day);
                RenderSettings.ambientGroundColor = Color.Lerp(new Color(0.20f, 0.24f, 0.27f), new Color(0.30f, 0.31f, 0.30f), day);
                RenderSettings.fogColor = Color.Lerp(new Color(0.08f, 0.14f, 0.20f), new Color(0.18f, 0.28f, 0.34f), day);
                RenderSettings.fogDensity = 0.0058f;
                if (sun != null) sun.intensity *= 0.85f;
            }
            else
            {
                Color skyAmb = Color.Lerp(new Color(0.28f, 0.36f, 0.50f), new Color(0.48f, 0.58f, 0.70f), day);
                RenderSettings.ambientSkyColor = skyAmb;
                RenderSettings.ambientEquatorColor = Color.Lerp(new Color(0.24f, 0.30f, 0.42f), horizon * 0.68f, day);
                RenderSettings.ambientGroundColor = Color.Lerp(new Color(0.14f, 0.17f, 0.22f), new Color(0.22f, 0.23f, 0.18f), day);
                RenderSettings.fogColor = horizon;
                // 略微降低基准雾浓度，让远山轮廓清晰又保留空气透视层次。
                RenderSettings.fogDensity = Mathf.Lerp(0.0022f, 0.0115f, Mist);
            }
        }

        void UpdateNightLamps(float day)
        {
            float lampOn = Mathf.SmoothStep(0.62f, 0.10f, day);
            float flicker = 1f + 0.05f * Mathf.Sin(Time.time * 7.3f) + 0.03f * Mathf.Sin(Time.time * 13.7f);

            if (lake != null && lake.gameObject.activeInHierarchy)
            {
                if (lake.DockLanternLight != null)
                {
                    lake.DockLanternLight.enabled = lampOn > 0.01f;
                    lake.DockLanternLight.intensity = lampOn * 3.4f * flicker;
                }
                if (lake.CabinLampLight != null)
                {
                    lake.CabinLampLight.enabled = true;
                    lake.CabinLampLight.intensity = Mathf.Lerp(0.85f, 3.8f * flicker, lampOn);
                }
                if (lake.NightGlowInstance != null)
                {
                    Color em = new Color(1.0f, 0.68f, 0.26f) * (lampOn * 3.2f * flicker);
                    lake.NightGlowInstance.SetColor(EmissionColorId, em);
                }
            }

            if (cave != null && cave.gameObject.activeInHierarchy)
            {
                float fireFlicker = 1f + 0.09f * Mathf.Sin(Time.time * 9.1f) + 0.05f * Mathf.Sin(Time.time * 17.3f);
                if (cave.CampFireLight != null) cave.CampFireLight.intensity = 6.5f * fireFlicker;
                if (cave.JettyLanternLight != null) cave.JettyLanternLight.intensity = Mathf.Lerp(3.4f, 1.7f, day) * flicker;
                if (cave.SkylightFill != null)
                {
                    cave.SkylightFill.color = Color.Lerp(new Color(0.45f, 0.62f, 0.96f), new Color(0.76f, 0.88f, 0.96f), day);
                    cave.SkylightFill.intensity = Mathf.Lerp(8f, 22f, day);
                }
                if (cave.WarmGlowInstance != null)
                    cave.WarmGlowInstance.SetColor(EmissionColorId, new Color(1.0f, 0.68f, 0.26f) * (2.9f * flicker));
            }
        }
    }
}
