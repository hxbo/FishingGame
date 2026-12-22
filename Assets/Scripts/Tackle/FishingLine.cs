using Fishing.World;
using UnityEngine;

namespace Fishing.Tackle
{
    /// <summary>
    /// Verlet 鱼线：两端固定在竿梢和钓组上，中间受重力和风影响。
    /// 松弛时自然下垂并浮在水面，绷紧时拉直并高频颤动。
    /// </summary>
    [RequireComponent(typeof(LineRenderer))]
    public sealed class FishingLine : MonoBehaviour
    {
        const int Points = 40;
        const int Iterations = 24;
        const float FixedStep = 1f / 90f;
        /// <summary>鱼线实际直径（米）。</summary>
        const float Diameter = 0.0012f;
        /// <summary>远处至少保持的屏幕宽度（像素），避免细线闪烁消失。</summary>
        const float MinPixels = 1.4f;

        public RodRig rod;
        /// <summary>线的另一端：浮漂、拟饵或鱼嘴。</summary>
        public Transform end;

        /// <summary>松弛程度：0 完全绷直，1 明显下垂。</summary>
        [Range(0f, 1f)] public float slack = 0.4f;
        /// <summary>张力 0–1，影响颤动和颜色。</summary>
        [Range(0f, 1f)] public float tension;
        public Vector3 wind = new Vector3(0.6f, 0f, 0.2f);

        readonly Vector3[] current = new Vector3[Points];
        readonly Vector3[] previous = new Vector3[Points];
        readonly Vector3[] drawn = new Vector3[Points];

        LineRenderer line;
        Camera view;
        float accumulator;
        bool ready;

        void Awake()
        {
            line = GetComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = Points;
            line.widthMultiplier = 1f;
            line.startWidth = line.endWidth = Diameter;
        }

        void OnEnable() => ready = false;

        /// <summary>让鱼线立即回到两端之间的直线，切换钓组后调用。</summary>
        public void ResetLine()
        {
            Vector3 a = rod.TipPosition, b = end.position;
            for (int i = 0; i < Points; i++)
                current[i] = previous[i] = Vector3.Lerp(a, b, i / (float)(Points - 1));
            accumulator = 0f;
            ready = true;
        }

        // 相机渲染前更新，确保已经拿到本帧弯曲后的竿梢位置。
        void OnBeforeRender()
        {
            if (rod == null || end == null)
            {
                line.enabled = false;
                return;
            }
            line.enabled = true;
            if (!ready) ResetLine();

            accumulator = Mathf.Min(accumulator + Time.deltaTime, 0.05f);
            while (accumulator >= FixedStep)
            {
                Simulate();
                accumulator -= FixedStep;
            }
            Draw();
        }

        void Start() => Application.onBeforeRender += OnBeforeRender;
        void OnDestroy() => Application.onBeforeRender -= OnBeforeRender;

        void Simulate()
        {
            Vector3 acceleration = Physics.gravity * 0.35f + wind;
            Vector3 step = acceleration * (FixedStep * FixedStep);
            for (int i = 1; i < Points - 1; i++)
            {
                Vector3 velocity = (current[i] - previous[i]) * 0.985f;
                previous[i] = current[i];
                current[i] += velocity + step;
            }

            Vector3 tip = rod.TipPosition, tail = end.position;
            float distance = Vector3.Distance(tip, tail);
            float segment = distance * (1f + 0.06f * slack) / (Points - 1);

            for (int n = 0; n < Iterations; n++)
            {
                current[0] = tip;
                current[Points - 1] = tail;
                for (int i = 0; i < Points - 1; i++)
                {
                    Vector3 delta = current[i + 1] - current[i];
                    float size = delta.magnitude;
                    // 线只能被拉紧，不能被压缩。
                    if (size <= segment || size < 0.00001f) continue;
                    Vector3 correction = delta * ((size - segment) / size);
                    bool fixedA = i == 0, fixedB = i + 1 == Points - 1;
                    float shareA = fixedA ? 0f : fixedB ? 1f : 0.5f;
                    current[i] += correction * shareA;
                    current[i + 1] -= correction * (1f - shareA);
                }
            }
            current[0] = tip;
            current[Points - 1] = tail;

            Stiffen();
            LimitSag(tip, tail, distance, segment);
            // 绷紧的线会直接切入水中，只有松弛的线才浮在水面。
            if (slack > 0.05f) FloatOnWater();
        }

        /// <summary>鱼线有少许抗弯能力：把每个点拉向相邻两点的中间，抹平折角而保留整体弧度。</summary>
        void Stiffen()
        {
            for (int n = 0; n < 2; n++)
            {
                for (int i = 1; i < Points - 1; i++)
                {
                    Vector3 shift = ((current[i - 1] + current[i + 1]) * 0.5f - current[i]) * 0.5f;
                    current[i] += shift;
                    previous[i] += shift;
                }
            }
        }

        /// <summary>
        /// 线几乎不能伸长，垂度不大时各点沿两端连线均匀分布，只会横向摆动。
        /// 纵向直接归位，避免线在重力下堆叠出折角；横向以等长抛物线的垂度封顶，
        /// 弥补迭代次数有限、末端快速移动时来不及绷直的问题。
        /// </summary>
        void LimitSag(Vector3 tip, Vector3 tail, float distance, float segment)
        {
            if (distance < 0.001f) return;
            Vector3 axis = (tail - tip) / distance;
            // 抛物线弧长约为 D(1 + 8h²/3D²)，由多出的线长反推最大垂度 h。
            float excess = Mathf.Max(0f, segment * (Points - 1) / distance - 1f);
            float depth = distance * Mathf.Sqrt(0.375f * excess);
            for (int i = 1; i < Points - 1; i++)
            {
                float t = i / (float)(Points - 1);
                Vector3 offset = current[i] - tip;
                Vector3 sag = offset - axis * Vector3.Dot(offset, axis);
                Vector3 limited = tip + axis * (t * distance) + Vector3.ClampMagnitude(sag, 4f * t * (1f - t) * depth);
                // 上一步的位置同步平移，否则修正量会变成额外速度，让线抖出折角。
                previous[i] += limited - current[i];
                current[i] = limited;
            }
        }

        void FloatOnWater()
        {
            var water = WaterSurface.Instance;
            if (water == null) return;
            // 末端在水下时，靠近末端的一小段允许沉入水中。
            bool endSubmerged = end.position.y < water.HeightAt(end.position) - 0.05f;
            int last = endSubmerged ? Points - 7 : Points - 1;
            for (int i = 1; i < last; i++)
            {
                float height = water.HeightAt(current[i]) + 0.004f;
                if (current[i].y >= height) continue;
                current[i].y = height;
                // 水的阻力让贴水的线段很快静止。
                previous[i] = Vector3.Lerp(previous[i], current[i], 0.5f);
            }
        }

        float WidthAt(Vector3 position)
        {
            if (view == null) view = Camera.main;
            if (view == null) return Diameter;
            float distance = Vector3.Distance(view.transform.position, position);
            float pixel = 2f * distance * Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad) / Mathf.Max(1, view.pixelHeight);
            return Mathf.Max(Diameter, pixel * MinPixels);
        }

        void Draw()
        {
            Vector3 along = (end.position - rod.TipPosition).normalized;
            Vector3 side = Vector3.Cross(along, Vector3.up).normalized;
            float shake = Mathf.InverseLerp(0.6f, 1f, tension) * 0.012f;
            for (int i = 0; i < Points; i++)
            {
                float t = i / (float)(Points - 1);
                float wave = Mathf.Sin(t * Mathf.PI * 3f) * Mathf.Sin(Time.time * 95f);
                drawn[i] = current[i] + side * (wave * shake);
            }
            // 固定步长模拟会落后渲染帧，两端始终使用最新位置。
            drawn[0] = rod.TipPosition;
            drawn[Points - 1] = end.position;
            line.SetPositions(drawn);
            line.startWidth = WidthAt(drawn[0]);
            line.endWidth = WidthAt(drawn[Points - 1]);
        }
    }
}
