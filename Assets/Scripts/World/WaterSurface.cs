using UnityEngine;

namespace Fishing.World
{
    /// <summary>
    /// 水面波浪和涟漪。CPU 与着色器使用同一组参数和同一时钟，
    /// 因此浮漂、鱼和水花能准确贴合画面中的水面。
    /// </summary>
    public sealed class WaterSurface : MonoBehaviour
    {
        const int WaveCount = 4;
        const int MaxRipples = 16;

        static readonly int WavesId = Shader.PropertyToID("_FishingWaves");
        static readonly int WaveSpeedsId = Shader.PropertyToID("_FishingWaveSpeeds");
        static readonly int RipplesId = Shader.PropertyToID("_FishingRipples");
        static readonly int TimeId = Shader.PropertyToID("_FishingTime");

        public static WaterSurface Instance { get; private set; }

        /// <summary>风浪强度，0 平静，1 大风，由天气系统控制。</summary>
        [Range(0f, 1f)] public float windStrength = 0.3f;

        // xy 为方向，z 为波数，w 为振幅。
        readonly Vector4[] waves = new Vector4[WaveCount];
        readonly float[] speeds = new float[WaveCount];
        // xy 为世界坐标 xz，z 为开始时间，w 为强度。
        readonly Vector4[] ripples = new Vector4[MaxRipples];

        // 角度、波长（米）、平静时振幅、大风时振幅。
        static readonly Vector4[] Presets =
        {
            new Vector4(18f, 11f, 0.009f, 0.075f),
            new Vector4(-27f, 6.5f, 0.006f, 0.041f),
            new Vector4(64f, 3.7f, 0.003f, 0.021f),
            new Vector4(-81f, 2.1f, 0.002f, 0.009f),
        };

        float clock;
        int nextRipple;

        void Awake()
        {
            for (int i = 0; i < MaxRipples; i++) ripples[i] = new Vector4(0f, 0f, -1000f, 0f);
            Upload();
        }

        void OnEnable() => Instance = this;

        void OnDisable()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            clock += Time.deltaTime;
            Upload();
        }

        void Upload()
        {
            for (int i = 0; i < WaveCount; i++)
            {
                Vector4 p = Presets[i];
                float angle = p.x * Mathf.Deg2Rad;
                float k = 2f * Mathf.PI / p.y;
                waves[i] = new Vector4(Mathf.Cos(angle), Mathf.Sin(angle), k, Mathf.Lerp(p.z, p.w, windStrength));
                // 深水波的角频率。
                speeds[i] = Mathf.Sqrt(9.81f * k);
            }
            Shader.SetGlobalVectorArray(WavesId, waves);
            Shader.SetGlobalFloatArray(WaveSpeedsId, speeds);
            Shader.SetGlobalVectorArray(RipplesId, ripples);
            Shader.SetGlobalFloat(TimeId, clock);
        }

        /// <summary>在指定位置激起一圈涟漪，强度 0–1。</summary>
        public void AddRipple(Vector3 position, float strength)
        {
            ripples[nextRipple] = new Vector4(position.x, position.z, clock, Mathf.Clamp01(strength));
            nextRipple = (nextRipple + 1) % MaxRipples;
        }

        /// <summary>某一世界坐标处的水面高度。</summary>
        public float HeightAt(Vector3 position)
        {
            // 波浪会水平推动顶点，先反推出位移前的坐标。
            var target = new Vector2(position.x, position.z);
            Vector2 source = target;
            for (int i = 0; i < 3; i++)
            {
                Vector3 offset = Displace(source);
                source = target - new Vector2(offset.x, offset.z);
            }
            return transform.position.y + Displace(source).y;
        }

        /// <summary>某一世界坐标处的水面法线。</summary>
        public Vector3 NormalAt(Vector3 position)
        {
            const float step = 0.15f;
            float dx = HeightAt(position + Vector3.right * step) - HeightAt(position - Vector3.right * step);
            float dz = HeightAt(position + Vector3.forward * step) - HeightAt(position - Vector3.forward * step);
            return new Vector3(-dx, 2f * step, -dz).normalized;
        }

        // 必须与 Water.shader 中的 WaveOffset 保持一致。
        Vector3 Displace(Vector2 p)
        {
            Vector3 sum = Vector3.zero;
            for (int i = 0; i < WaveCount; i++)
            {
                Vector4 w = waves[i];
                float phase = w.z * (w.x * p.x + w.y * p.y) - speeds[i] * clock;
                float c = Mathf.Cos(phase) * w.w;
                sum.x += w.x * c;
                sum.z += w.y * c;
                sum.y += Mathf.Sin(phase) * w.w;
            }
            return sum;
        }
    }
}
