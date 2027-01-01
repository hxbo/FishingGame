using Fishing.Audio;
using Fishing.Game;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Fishing.World
{
    /// <summary>昼夜循环、雾气和风。</summary>
    public sealed class DayCycle : MonoBehaviour
    {
        static readonly int ReflectionId = Shader.PropertyToID("_FishingReflection");
        static readonly int WeatherId = Shader.PropertyToID("_LakeWeather");
        static readonly int LightDirectionId = Shader.PropertyToID("_LightDirectionWS");
        static readonly int CloudDriftId = Shader.PropertyToID("_CloudDrift");

        public Light sun;
        public Material sky;
        public WaterSurface water;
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
        float cloudDrift;
        Camera reflectionCamera;
        RenderTexture reflection;
        int nextFace = 6;

        public bool IsNight => hour < 5f || hour >= 19.5f;

        /// <summary>雾的浓度 0–1。</summary>
        public float Mist { get; private set; }

        void Awake()
        {
            // 使用副本，避免运行时改动材质资源。
            runtimeSky = new Material(sky);
            RenderSettings.skybox = runtimeSky;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            weatherSeed = Random.value * 100f;
            // profile 返回运行时副本，不会改动资源。
            if (grading != null && grading.profile.TryGet(out ColorAdjustments adjustments))
            {
                exposure = adjustments.postExposure;
                dayExposure = exposure.value;
            }
            CreateReflection();
        }

        /// <summary>湖面上方的实时反射，让水面和金属随昼夜变化，并映出岸边树林。</summary>
        void CreateReflection()
        {
            var go = new GameObject("Lake Reflection");
            go.transform.SetParent(transform, false);
            reflectionCamera = go.AddComponent<Camera>();
            reflectionCamera.enabled = false;
            reflectionCamera.clearFlags = CameraClearFlags.Skybox;
            reflectionCamera.cullingMask = ~(1 << LakeBuilder.WaterLayer);
            reflectionCamera.nearClipPlane = 3f;
            reflectionCamera.farClipPlane = 500f;
            var data = reflectionCamera.GetUniversalAdditionalCameraData();
            data.renderShadows = false;
            data.requiresColorOption = CameraOverrideOption.Off;
            data.requiresDepthOption = CameraOverrideOption.Off;
            reflection = new RenderTexture(512, 512, 24, RenderTextureFormat.DefaultHDR)
            {
                name = "Lake Reflection", dimension = TextureDimension.Cube,
                useMipMap = true, autoGenerateMips = false, filterMode = FilterMode.Trilinear,
            };
        }

        void UpdateReflection()
        {
            environmentTimer -= Time.deltaTime;
            if (environmentTimer <= 0f || !reflection.IsCreated())
            {
                environmentTimer = 1.5f;
                DynamicGI.UpdateEnvironment();
                Vector3 eye = fishing.view.position;
                // 码头上的取样点放在桩外，沿岸移动时跟随玩家。
                if (Mathf.Abs(eye.x) < 2f && eye.z > -7f) eye.z = Mathf.Max(eye.z, LakeBuilder.DockEnd + 1f);
                eye.y = water.transform.position.y + 0.15f;
                reflectionCamera.transform.position = eye;
                nextFace = 0;
            }
            if (nextFace >= 6) return;
            // 首帧完整渲染，以后分六帧更新，不依赖窗口是否可见。
            bool first = !reflection.IsCreated();
            reflectionCamera.RenderToCubemap(reflection, first ? 63 : 1 << nextFace);
            nextFace = first ? 6 : nextFace + 1;
            if (nextFace < 6) return;
            reflection.GenerateMips();
            Shader.SetGlobalTexture(ReflectionId, reflection);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = reflection;
        }

        void OnDestroy()
        {
            if (runtimeSky != null) Destroy(runtimeSky);
            if (reflection != null) Destroy(reflection);
        }

        void Update()
        {
            hour = Mathf.Repeat(hour + Time.deltaTime * 24f / (dayMinutes * 60f), 24f);
            fishing.night = IsNight;

            // 太阳高度：6 点升起，18 点落下，12 点最高。
            float elevation = Mathf.Sin((hour - 6f) / 12f * Mathf.PI);
            float day = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.12f, 0.25f, elevation));
            float golden = Mathf.Clamp01(1f - Mathf.Abs(elevation - 0.08f) / 0.4f) * day;

            UpdateLight(elevation, day, golden);

            // 风随时间缓慢变化，清晨雾更浓。
            float wind = Mathf.PerlinNoise(weatherSeed, Time.time * 0.008f);
            water.windStrength = wind;
            sound.wind = wind;
            float dawn = Mathf.Clamp01(1f - Mathf.Abs(hour - 6.5f) / 2.5f);
            float weather = Mathf.InverseLerp(0.45f, 0.85f, Mathf.PerlinNoise(weatherSeed + 50f, Time.time * 0.006f));
            Mist = Mathf.Clamp01(Mathf.Max(dawn * 0.8f, weather) * (1f - 0.5f * wind));

            cloudDrift += Time.deltaTime * Mathf.Lerp(0.006f, 0.022f, wind);
            Shader.SetGlobalVector(WeatherId, new Vector4(1f - day, golden, Mist, wind));
            UpdateAtmosphere(day, golden);

            UpdateReflection();
        }

        void UpdateLight(float elevation, float day, float golden)
        {
            bool isSun = elevation > -0.08f;
            // 夜晚同一盏灯充当月光，从玩家侧后方照来，让鱼竿和对岸的树受光。
            float angle = isSun ? elevation * (62f + 37f * golden) : 38f;
            float heading = isSun ? Mathf.Lerp(-24f, 28f, Mathf.InverseLerp(6f, 18f, hour)) : 125f;
            // 太阳位于湖对岸上方，水面能看到波光。
            sun.transform.rotation = Quaternion.Euler(Mathf.Max(angle, 1.5f), 180f + heading, 0f);

            Color sunColor = Color.Lerp(new Color(1f, 0.96f, 0.9f), new Color(1f, 0.62f, 0.34f), golden);
            sun.color = isSun ? sunColor : new Color(0.55f, 0.68f, 1f);
            sun.intensity = isSun ? Mathf.Lerp(0f, 1.6f, day) : Mathf.InverseLerp(-0.08f, -0.3f, elevation) * 0.5f;
        }

        void UpdateAtmosphere(float day, float golden)
        {
            runtimeSky.SetVector(LightDirectionId, -sun.transform.forward);
            runtimeSky.SetFloat(CloudDriftId, cloudDrift);
            if (exposure != null) exposure.value = dayExposure + Mathf.Lerp(0.9f, 0f, day);

            // 颜色按 gamma 填写，换算到线性后会暗很多，夜晚的值不能太小。
            Color skyColor = Color.Lerp(new Color(0.32f, 0.39f, 0.52f), new Color(0.56f, 0.67f, 0.76f), day);
            Color horizon = Color.Lerp(new Color(0.15f, 0.22f, 0.33f), new Color(0.62f, 0.77f, 0.84f), day);
            horizon = Color.Lerp(horizon, new Color(0.99f, 0.72f, 0.55f), golden * 0.78f);
            RenderSettings.ambientSkyColor = skyColor;
            // 夜晚的环境光比雾色亮，近处看得清，远处仍然融进夜色。
            RenderSettings.ambientEquatorColor = Color.Lerp(new Color(0.26f, 0.32f, 0.44f), horizon * 0.65f, day);
            RenderSettings.ambientGroundColor = skyColor * Mathf.Lerp(0.5f, 0.3f, day);
            RenderSettings.fogColor = horizon;
            RenderSettings.fogDensity = Mathf.Lerp(0.0026f, 0.0072f, Mist);
        }
    }
}
