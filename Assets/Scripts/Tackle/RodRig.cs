using UnityEngine;

namespace Fishing.Tackle
{
    /// <summary>
    /// 程序化鱼竿：每帧按受力方向弯曲锥形竿身，越靠近竿梢弯得越多。
    /// 本地 +Z 为竿身方向，原点在握把处。
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class RodRig : MonoBehaviour
    {
        const int Rings = 28;
        const int Sides = 8;

        public float length = 2.4f;
        public float buttRadius = 0.011f;
        public float tipRadius = 0.0016f;
        /// <summary>最大弯曲角度（度）。</summary>
        public float maxBend = 95f;
        /// <summary>竿身柔韧度，来自鱼竿属性。</summary>
        public float flex = 1f;

        readonly Vector3[] centers = new Vector3[Rings];
        readonly Quaternion[] frames = new Quaternion[Rings];
        readonly Vector3[] vertices = new Vector3[Rings * (Sides + 1)];
        readonly Vector3[] normals = new Vector3[Rings * (Sides + 1)];

        Mesh mesh;
        // 竿梢的弯曲状态（本地 XY），用弹簧模拟回弹。
        Vector2 bend;
        Vector2 bendVelocity;
        Vector2 targetBend;

        /// <summary>竿梢世界坐标，鱼线由此引出。</summary>
        public Vector3 TipPosition => transform.TransformPoint(centers[Rings - 1]);

        void Awake()
        {
            BuildMesh();
            Rebuild();
        }

        void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
        }

        /// <param name="pullTarget">鱼线另一端的世界坐标。</param>
        /// <param name="load">受力 0–1。</param>
        public void SetLoad(Vector3 pullTarget, float load)
        {
            Vector3 local = transform.InverseTransformDirection(pullTarget - TipPosition).normalized;
            var side = new Vector2(local.x, local.y);
            // 力与竿身越接近垂直，弯曲越明显；完全顺着竿身时几乎不弯。
            targetBend = side * (Mathf.Clamp01(load) * flex);
        }

        /// <summary>给竿梢一个瞬间冲击，供抛竿、咬钩和提竿使用。</summary>
        public void Kick(Vector2 impulse) => bendVelocity += impulse;

        void LateUpdate()
        {
            // 限制步长，避免卡顿时弹簧发散。
            float remaining = Mathf.Min(Time.deltaTime, 0.1f);
            while (remaining > 0f)
            {
                float dt = Mathf.Min(remaining, 1f / 120f);
                remaining -= dt;
                Vector2 acceleration = (targetBend - bend) * 260f - bendVelocity * 13f;
                bendVelocity += acceleration * dt;
                bend += bendVelocity * dt;
            }
            bend = Vector2.ClampMagnitude(bend, 1.15f);
            Rebuild();
        }

        void Rebuild()
        {
            float amount = bend.magnitude;
            // 绕与弯曲方向垂直的轴旋转，使 +Z 转向弯曲方向。
            Vector3 axis = amount > 0.0001f ? new Vector3(-bend.y, bend.x, 0f) / amount : Vector3.right;
            float segment = length / (Rings - 1);

            centers[0] = Vector3.zero;
            frames[0] = Quaternion.identity;
            for (int i = 1; i < Rings; i++)
            {
                float t = i / (float)(Rings - 1);
                // 幂次大于 1，让弯曲集中在竿梢；受力越大，弯曲点越往下移。
                float power = Mathf.Lerp(2.8f, 1.7f, Mathf.Clamp01(amount));
                frames[i] = Quaternion.AngleAxis(maxBend * amount * Mathf.Pow(t, power), axis);
                centers[i] = centers[i - 1] + frames[i] * Vector3.forward * segment;
            }

            int v = 0;
            for (int i = 0; i < Rings; i++)
            {
                float radius = Mathf.Lerp(buttRadius, tipRadius, i / (float)(Rings - 1));
                for (int s = 0; s <= Sides; s++, v++)
                {
                    float angle = s * Mathf.PI * 2f / Sides;
                    Vector3 normal = frames[i] * new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                    normals[v] = normal;
                    vertices[v] = centers[i] + normal * radius;
                }
            }
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.RecalculateBounds();
        }

        void BuildMesh()
        {
            mesh = new Mesh { name = "Rod" };
            mesh.MarkDynamic();

            var uvs = new Vector2[vertices.Length];
            var triangles = new int[(Rings - 1) * Sides * 6];
            int v = 0, n = 0;
            for (int i = 0; i < Rings; i++)
            {
                for (int s = 0; s <= Sides; s++, v++)
                {
                    uvs[v] = new Vector2(s / (float)Sides, i / (float)(Rings - 1));
                    if (i == Rings - 1 || s == Sides) continue;
                    int next = v + Sides + 1;
                    triangles[n++] = v;
                    triangles[n++] = v + 1;
                    triangles[n++] = next;
                    triangles[n++] = v + 1;
                    triangles[n++] = next + 1;
                    triangles[n++] = next;
                }
            }
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            GetComponent<MeshFilter>().sharedMesh = mesh;
        }
    }
}
