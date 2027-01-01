using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fishing.World
{
    /// <summary>
    /// 启动时生成湖盆地形、水面网格、码头、树林、芦苇和石头。
    /// 码头朝 +Z 伸入湖中，水面高度为 0。
    /// </summary>
    public sealed class LakeBuilder : MonoBehaviour
    {
        public const float DockHeight = 0.55f;
        public const float DockEnd = 6f;
        public const int WaterLayer = 4;

        const float WorldSize = 320f;
        const int GroundCells = 220;
        const int GroundTexture = 1024;
        static readonly Vector2 LakeCenter = new Vector2(0f, 48f);
        static readonly Vector2 LakeRadius = new Vector2(64f, 50f);

        public Material ground;
        public Material wood;
        public Material bark;
        public Material leaves;
        public Material rock;
        public Material reed;
        public Material water;
        public WaterSurface waterSurface;

        readonly List<Object> created = new List<Object>();
        System.Random rng;

        void Awake()
        {
            rng = new System.Random(20261222);
            BuildGround();
            Spawn("Alpine ridges", LakeLandscape.Mountains(LakeCenter), rock, false);
            BuildWater();
            BuildDock();
            BuildCliffAndTrees();
            BuildReeds();
            BuildRocks();
        }

        void OnDestroy()
        {
            foreach (var item in created)
                if (item != null) Destroy(item);
        }

        // ---- 地形 ----

        /// <summary>到湖岸的归一化距离：小于 1 在湖内。</summary>
        static float LakeDistance(float x, float z)
        {
            float dx = (x - LakeCenter.x) / LakeRadius.x, dz = (z - LakeCenter.y) / LakeRadius.y;
            float angle = Mathf.Atan2(dz, dx);
            // 让湖岸线有自然起伏，码头所在的 -90 度方向保持平直。
            float dockMask = Mathf.Clamp01(Mathf.Abs(Mathf.DeltaAngle(angle * Mathf.Rad2Deg, -90f)) / 35f);
            float wobble = (Mathf.Sin(angle * 3f + 0.7f) * 0.07f + Mathf.Sin(angle * 7f) * 0.03f) * dockMask;
            return Mathf.Sqrt(dx * dx + dz * dz) + wobble;
        }

        public static float GroundHeight(float x, float z)
        {
            float d = LakeDistance(x, z);
            float bumps = (Noise(x * 0.09f, z * 0.09f) - 0.5f) * 0.6f;
            if (d < 1f) return -7f * Mathf.Pow(1f - d, 0.95f) + bumps * (1f - d);

            float away = d - 1f;
            float bank = 1.1f * (1f - Mathf.Exp(-away * 9f));
            float hills = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 2.2f, away))
                * (10f + 22f * Noise(x * 0.013f + 5f, z * 0.013f));
            return bank + hills + bumps * Mathf.Clamp01(away * 5f);
        }

        static float Noise(float x, float y) => Mathf.PerlinNoise(x + 300f, y + 300f);

        void BuildGround()
        {
            var builder = new MeshBuilder();
            float cell = WorldSize / GroundCells;
            var origin = new Vector2(-WorldSize * 0.5f, LakeCenter.y - WorldSize * 0.5f);
            for (int j = 0; j <= GroundCells; j++)
            {
                for (int i = 0; i <= GroundCells; i++)
                {
                    float x = origin.x + i * cell, z = origin.y + j * cell;
                    builder.Vertices.Add(new Vector3(x, GroundHeight(x, z), z));
                    builder.Uvs.Add(new Vector2(i / (float)GroundCells, j / (float)GroundCells));
                }
            }
            builder.AddGridTriangles(GroundCells, GroundCells);

            var go = Spawn("Ground", builder, ground, false);
            go.AddComponent<MeshCollider>().sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.material.SetTexture("_BaseMap", PaintGround(origin));
            created.Add(renderer.material);
        }

        Texture2D PaintGround(Vector2 origin)
        {
            var texture = new Texture2D(GroundTexture, GroundTexture, TextureFormat.RGBA32, true)
            {
                name = "Ground", wrapMode = TextureWrapMode.Clamp, anisoLevel = 8,
            };
            var mud = new Color(0.17f, 0.14f, 0.10f);
            var sand = new Color(0.42f, 0.36f, 0.26f);
            var grass = new Color(0.20f, 0.27f, 0.10f);
            var dry = new Color(0.36f, 0.35f, 0.17f);
            var pixels = new Color[GroundTexture * GroundTexture];
            for (int j = 0; j < GroundTexture; j++)
            {
                for (int i = 0; i < GroundTexture; i++)
                {
                    float x = origin.x + (i + 0.5f) / GroundTexture * WorldSize;
                    float z = origin.y + (j + 0.5f) / GroundTexture * WorldSize;
                    float height = GroundHeight(x, z) + (Noise(x * 0.8f, z * 0.8f) - 0.5f) * 0.5f;
                    Color color = Color.Lerp(mud, sand, Mathf.InverseLerp(-1.2f, 0.15f, height));
                    Color meadow = Color.Lerp(grass, dry, Mathf.InverseLerp(0.4f, 0.75f, Noise(x * 0.06f, z * 0.06f)));
                    color = Color.Lerp(color, meadow, Mathf.InverseLerp(0.3f, 0.75f, height));
                    color *= 0.72f + 0.56f * Noise(x * 2.7f, z * 2.7f);
                    color.a = 1f;
                    pixels[j * GroundTexture + i] = color;
                }
            }
            texture.SetPixels(pixels);
            texture.Apply(true, true);
            created.Add(texture);
            return texture;
        }

        void BuildWater()
        {
            const int cells = 230;
            const float size = 184f;
            var builder = new MeshBuilder();
            for (int j = 0; j <= cells; j++)
            {
                for (int i = 0; i <= cells; i++)
                {
                    builder.Vertices.Add(new Vector3(
                        (i / (float)cells - 0.5f) * size, 0f, LakeCenter.y + (j / (float)cells - 0.5f) * size));
                    builder.Uvs.Add(new Vector2(i / (float)cells, j / (float)cells));
                }
            }
            builder.AddGridTriangles(cells, cells);

            var go = Spawn("Water", builder, water, false);
            go.transform.SetParent(waterSurface.transform, false);
            // 反射相机按渲染物体的图层剔除，子物体不会继承父物体的图层。
            go.layer = WaterLayer;
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        // ---- 码头 ----

        void BuildDock()
        {
            var builder = new MeshBuilder();
            const float width = 2.4f, start = -7f, plank = 0.2f;
            for (float z = start; z < DockEnd; z += plank)
            {
                // 每块木板略有高低和歪斜。
                var tilt = Quaternion.Euler(0f, Range(-0.6f, 0.6f), Range(-0.4f, 0.4f));
                builder.AddBox(new Vector3(Range(-0.02f, 0.02f), DockHeight - 0.03f + Range(-0.005f, 0.005f), z + plank * 0.5f),
                    new Vector3(width + Range(-0.04f, 0.06f), 0.05f, plank - 0.015f), tilt);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * (width * 0.5f - 0.12f);
                builder.AddBox(new Vector3(x, DockHeight - 0.13f, (start + DockEnd) * 0.5f),
                    new Vector3(0.1f, 0.15f, DockEnd - start), Quaternion.identity);
                for (float z = start + 0.4f; z <= DockEnd; z += 2.5f)
                    builder.AddTube(new Vector3(x + side * 0.16f, -3.5f, z), new Vector3(x + side * 0.16f, DockHeight + 0.32f, z), 0.09f, 0.08f, 10);
            }
            Spawn("Dock", builder, wood, true);

            // 用平整的碰撞体代替木板网格，走路不会颠簸。
            var walk = new GameObject("Dock Collider");
            walk.transform.SetParent(transform, false);
            var box = walk.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, DockHeight - 0.15f, (start + DockEnd) * 0.5f);
            box.size = new Vector3(width, 0.3f, DockEnd - start);

            // 看不见的护栏，防止玩家走进湖里。
            AddWall(new Vector3(0f, 1.5f, DockEnd + 0.1f), new Vector3(width + 0.4f, 2f, 0.2f));
            for (int side = -1; side <= 1; side += 2)
                AddWall(new Vector3(side * (width * 0.5f + 0.1f), 1.5f, 2f), new Vector3(0.2f, 2f, 8f));
        }

        void AddWall(Vector3 center, Vector3 size)
        {
            var wall = new GameObject("Wall") { layer = LayerMask.NameToLayer("Ignore Raycast") };
            wall.transform.SetParent(transform, false);
            var box = wall.AddComponent<BoxCollider>();
            box.center = center;
            box.size = size;
        }

        // ---- 湖岸和植被 ----

        void BuildCliffAndTrees()
        {
            var trunks = new MeshBuilder();
            var crowns = new MeshBuilder();
            int placed = 0;
            for (int attempt = 0; attempt < 5000 && placed < 720; attempt++)
            {
                float x = Range(-150f, 150f), z = LakeCenter.y + Range(-150f, 150f);
                if ((new Vector2(x, z) - LakeCenter).sqrMagnitude > 150f * 150f) continue;
                float d = LakeDistance(x, z);
                if (d < 1.12f || Noise(x * 0.05f + 40f, z * 0.05f) < 0.38f) continue;
                if (LakeLandscape.InCliff(x, z)) continue;
                // 码头后方留出空地。
                if (Mathf.Abs(x) < 9f && z < 0f && z > -28f) continue;
                placed++;

                AddPine(trunks, crowns, new Vector3(x, GroundHeight(x, z) - 0.2f, z), Range(5f, 15f));
            }

            var ledges = new List<Vector3>();
            var cliff = Spawn("Lakeside grotto", LakeLandscape.Grotto(ledges), rock, true);
            cliff.AddComponent<MeshCollider>().sharedMesh = cliff.GetComponent<MeshFilter>().sharedMesh;
            foreach (Vector3 root in ledges)
                AddPine(trunks, crowns, root, Range(2.5f, 6f));

            Spawn("Trunks", trunks, bark, true);
            Spawn("Crowns", crowns, leaves, true);
        }

        void AddPine(MeshBuilder trunks, MeshBuilder crowns, Vector3 root, float height)
        {
            var lean = new Vector3(Range(-0.45f, 0.45f), 0f, Range(-0.45f, 0.45f));
            trunks.AddTube(root, root + Vector3.up * height * 0.9f + lean, height * 0.016f, 0.03f, 6);
            const int layers = 7;
            float spread = height * Range(0.11f, 0.20f);
            for (int n = 0; n < layers; n++)
            {
                float t = n / (float)layers;
                Vector3 center = root + Vector3.up * height * Mathf.Lerp(0.18f, 0.9f, t) + lean * t;
                float radius = spread * Mathf.Lerp(1f, 0.15f, t) * Range(0.85f, 1.15f);
                crowns.AddCone(center, radius, height * Mathf.Lerp(0.28f, 0.12f, t), 9, Range(0f, 360f), rng);
            }
        }

        void BuildReeds()
        {
            var builder = new MeshBuilder();
            for (int attempt = 0; attempt < 9000; attempt++)
            {
                float angle = Range(0f, Mathf.PI * 2f), distance = Range(0.93f, 1.03f);
                float x = LakeCenter.x + Mathf.Cos(angle) * LakeRadius.x * distance;
                float z = LakeCenter.y + Mathf.Sin(angle) * LakeRadius.y * distance;
                if (Mathf.Abs(x) < 5f && z < 12f) continue;
                if (LakeLandscape.InCliff(x, z)) continue;
                float height = GroundHeight(x, z);
                if (height < -0.7f || height > 0.35f || Noise(x * 0.2f, z * 0.2f + 70f) < 0.5f) continue;

                var root = new Vector3(x, height - 0.05f, z);
                var direction = Quaternion.Euler(0f, Range(0f, 360f), 0f) * Vector3.right;
                Vector3 tip = root + Vector3.up * Range(1f, 2f) + direction * Range(0.1f, 0.5f);
                builder.AddBlade(root, tip, direction * 0.018f);
            }
            var go = Spawn("Reeds", builder, reed, true);
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        void BuildRocks()
        {
            var builder = new MeshBuilder();
            for (int n = 0; n < 130; n++)
            {
                float angle = Range(0f, Mathf.PI * 2f), distance = Range(0.95f, 1.12f);
                float x = LakeCenter.x + Mathf.Cos(angle) * LakeRadius.x * distance;
                float z = LakeCenter.y + Mathf.Sin(angle) * LakeRadius.y * distance;
                if (Mathf.Abs(x) < 3f && z < 12f) continue;
                if (LakeLandscape.InCliff(x, z)) continue;
                float size = Mathf.Lerp(0.2f, 1.3f, Mathf.Pow(Range(0f, 1f), 2.5f));
                builder.AddRock(new Vector3(x, GroundHeight(x, z) + size * 0.1f, z), size, Range(0f, 100f));
            }
            Spawn("Rocks", builder, rock, true);
        }

        // ---- 辅助 ----

        GameObject Spawn(string label, MeshBuilder builder, Material material, bool castShadows)
        {
            Mesh mesh = builder.ToMesh(label);
            created.Add(mesh);
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        float Range(float min, float max) => min + (max - min) * (float)rng.NextDouble();
    }

    /// <summary>拼接简单几何体的网格工具。</summary>
    public sealed class MeshBuilder
    {
        public readonly List<Vector3> Vertices = new List<Vector3>();
        public readonly List<Vector2> Uvs = new List<Vector2>();
        public readonly List<int> Triangles = new List<int>();

        public Mesh ToMesh(string label)
        {
            var mesh = new Mesh { name = label, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(Vertices);
            mesh.SetUVs(0, Uvs);
            mesh.SetTriangles(Triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public void AddGridTriangles(int columns, int rows, int start = 0)
        {
            for (int j = 0; j < rows; j++)
            {
                for (int i = 0; i < columns; i++)
                {
                    int a = start + j * (columns + 1) + i, up = a + columns + 1;
                    AddTriangle(a, up, up + 1);
                    AddTriangle(a, up + 1, a + 1);
                }
            }
        }

        public void AddBox(Vector3 center, Vector3 size, Quaternion rotation)
        {
            Vector3 h = size * 0.5f;
            Vector3 x = rotation * new Vector3(h.x, 0, 0), y = rotation * new Vector3(0, h.y, 0), z = rotation * new Vector3(0, 0, h.z);
            AddFace(center + y, x, z);
            AddFace(center - y, z, x);
            AddFace(center + x, z, y);
            AddFace(center - x, y, z);
            AddFace(center + z, y, x);
            AddFace(center - z, x, y);
        }

        // 朝向为 v × u。
        void AddFace(Vector3 center, Vector3 u, Vector3 v)
        {
            int start = Vertices.Count;
            Vertices.Add(center - u - v);
            Vertices.Add(center - u + v);
            Vertices.Add(center + u + v);
            Vertices.Add(center + u - v);
            float lengthU = u.magnitude * 2f, lengthV = v.magnitude * 2f;
            Uvs.Add(new Vector2(0, 0));
            Uvs.Add(new Vector2(0, lengthV));
            Uvs.Add(new Vector2(lengthU, lengthV));
            Uvs.Add(new Vector2(lengthU, 0));
            AddTriangle(start, start + 1, start + 2);
            AddTriangle(start, start + 2, start + 3);
        }

        /// <summary>两端半径可不同的管子，末端封口。</summary>
        public void AddTube(Vector3 from, Vector3 to, float fromRadius, float toRadius, int sides)
        {
            int start = Vertices.Count;
            Quaternion rotation = Quaternion.FromToRotation(Vector3.up, to - from);
            float length = Vector3.Distance(from, to);
            for (int s = 0; s <= sides; s++)
            {
                float angle = s * Mathf.PI * 2f / sides;
                Vector3 direction = rotation * new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Vertices.Add(from + direction * fromRadius);
                Vertices.Add(to + direction * toRadius);
                Uvs.Add(new Vector2(s / (float)sides, 0f));
                Uvs.Add(new Vector2(s / (float)sides, length));
            }
            int cap = Vertices.Count;
            Vertices.Add(to);
            Uvs.Add(new Vector2(0.5f, length));
            for (int s = 0; s < sides; s++)
            {
                int a = start + s * 2;
                AddTriangle(a, a + 1, a + 3);
                AddTriangle(a, a + 3, a + 2);
                AddTriangle(cap, a + 3, a + 1);
            }
        }

        /// <summary>边缘参差的树冠层。</summary>
        public void AddCone(Vector3 center, float radius, float height, int sides, float twist, System.Random rng)
        {
            Vector3 top = center + Vector3.up * height;
            var rim = new Vector3[sides];
            for (int s = 0; s < sides; s++)
            {
                float angle = s * Mathf.PI * 2f / sides + twist * Mathf.Deg2Rad;
                float r = radius * (0.62f + 0.65f * (float)rng.NextDouble());
                float drop = radius * 0.46f * (float)rng.NextDouble();
                rim[s] = center + new Vector3(Mathf.Cos(angle) * r, -drop, Mathf.Sin(angle) * r);
            }
            Vector3 under = center + Vector3.up * height * 0.15f;
            for (int s = 0; s < sides; s++)
            {
                Vector3 a = rim[s], b = rim[(s + 1) % sides];
                AddLooseTriangle(top, b, a);
                AddLooseTriangle(under, a, b);
            }
        }

        /// <summary>单片芦苇叶，材质需关闭背面剔除。</summary>
        public void AddBlade(Vector3 root, Vector3 tip, Vector3 halfWidth)
        {
            // 中段略微前倾，形成弧度。
            Vector3 middle = Vector3.Lerp(root, tip, 0.55f);
            middle.y += (tip.y - root.y) * 0.08f;
            int start = Vertices.Count;
            Vertices.Add(root - halfWidth);
            Vertices.Add(root + halfWidth);
            Vertices.Add(middle - halfWidth * 0.8f);
            Vertices.Add(middle + halfWidth * 0.8f);
            Vertices.Add(tip);
            Uvs.Add(new Vector2(0, 0));
            Uvs.Add(new Vector2(1, 0));
            Uvs.Add(new Vector2(0, 0.55f));
            Uvs.Add(new Vector2(1, 0.55f));
            Uvs.Add(new Vector2(0.5f, 1));
            AddTriangle(start, start + 2, start + 3);
            AddTriangle(start, start + 3, start + 1);
            AddTriangle(start + 2, start + 4, start + 3);
        }

        public void AddRock(Vector3 center, float size, float seed) =>
            AddRock(center, size * new Vector3(1f, 0.6f, 0.85f), Quaternion.identity, seed);

        /// <summary>略带棱角的岩块，可沿层理倾斜和拉伸。</summary>
        public void AddRock(Vector3 center, Vector3 radii, Quaternion rotation, float seed)
        {
            const int rings = 7, sides = 11;
            int start = Vertices.Count;
            for (int r = 0; r <= rings; r++)
            {
                float polar = r * Mathf.PI / rings;
                for (int s = 0; s <= sides; s++)
                {
                    float angle = (s % sides) * Mathf.PI * 2f / sides;
                    var direction = new Vector3(Mathf.Sin(polar) * Mathf.Cos(angle), Mathf.Cos(polar), Mathf.Sin(polar) * Mathf.Sin(angle));
                    float bump = 0.74f + 0.52f * Mathf.PerlinNoise(seed + direction.x * 1.4f + direction.y + 10f, seed + direction.z * 1.4f + 10f);
                    Vector3 squared = Vector3.Scale(direction, direction);
                    float shape = Mathf.Pow(squared.sqrMagnitude, -0.25f);
                    Vertices.Add(center + rotation * Vector3.Scale(direction, radii) * (shape * bump));
                    Uvs.Add(Vector2.zero);
                }
            }
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < sides; s++)
                {
                    int a = start + r * (sides + 1) + s, below = a + sides + 1;
                    AddTriangle(a, a + 1, below);
                    AddTriangle(a + 1, below + 1, below);
                }
            }
        }

        void AddLooseTriangle(Vector3 a, Vector3 b, Vector3 c)
        {
            int start = Vertices.Count;
            Vertices.Add(a);
            Vertices.Add(b);
            Vertices.Add(c);
            Uvs.Add(new Vector2(0.5f, 1f));
            Uvs.Add(new Vector2(0f, 0f));
            Uvs.Add(new Vector2(1f, 0f));
            AddTriangle(start, start + 1, start + 2);
        }

        void AddTriangle(int a, int b, int c)
        {
            Triangles.Add(a);
            Triangles.Add(b);
            Triangles.Add(c);
        }
    }
}
