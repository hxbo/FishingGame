using System.Collections.Generic;
using UnityEngine;

namespace Fishing.EditorTools
{
    /// <summary>
    /// 生成戴手套的双手和衣袖。手由一段段圆头骨节平滑融合，再提取表面，指缝和掌心自然过渡。
    /// 由 SceneBuilder 烘焙成资源，运行时没有额外开销。
    /// </summary>
    public static class HandModels
    {
        /// <summary>提取表面的网格边长（米）。</summary>
        const float Cell = 0.002f;

        /// <summary>右手腕，鱼竿坐标。</summary>
        public static readonly Vector3 RightWrist = new Vector3(0.05f, 0.06f, 0.032f);
        /// <summary>左手腕，以摇把握球为原点。</summary>
        public static readonly Vector3 LeftWrist = new Vector3(-0.045f, -0.005f, -0.118f);

        struct Bone
        {
            public Vector3 A, B;
            public float Ra, Rb;
        }

        sealed class Hand
        {
            public readonly List<Bone> Palm = new List<Bone>();
            public readonly List<Bone[]> Fingers = new List<Bone[]>();
            /// <summary>指节护片和腕带，颜色与手套不同。</summary>
            public readonly List<Bone> Guard = new List<Bone>();

            public float Fabric(Vector3 p)
            {
                float palm = float.MaxValue;
                foreach (Bone bone in Palm) palm = Blend(palm, Distance(bone, p), 0.014f);

                float fingers = float.MaxValue;
                foreach (Bone[] finger in Fingers)
                {
                    float d = float.MaxValue;
                    foreach (Bone bone in finger) d = Mathf.Min(d, Distance(bone, p));
                    // 手指之间几乎不融合，保留指缝。
                    fingers = Blend(fingers, d, 0.003f);
                }
                return Blend(palm, fingers, 0.01f);
            }

            public float Trim(Vector3 p)
            {
                float d = float.MaxValue;
                foreach (Bone bone in Guard) d = Mathf.Min(d, Distance(bone, p));
                return d;
            }

            public float Surface(Vector3 p) => Blend(Fabric(p), Trim(p), 0.002f);

            public Bounds Bounds()
            {
                var bounds = new Bounds(Palm[0].A, Vector3.zero);
                void Add(Bone bone)
                {
                    float r = Mathf.Max(bone.Ra, bone.Rb) + Cell * 3f;
                    bounds.Encapsulate(new Bounds(bone.A, Vector3.one * (r * 2f)));
                    bounds.Encapsulate(new Bounds(bone.B, Vector3.one * (r * 2f)));
                }
                foreach (Bone bone in Palm) Add(bone);
                foreach (Bone bone in Guard) Add(bone);
                foreach (Bone[] finger in Fingers)
                    foreach (Bone bone in finger) Add(bone);
                return bounds;
            }
        }

        // ---- 造型 ----

        /// <summary>
        /// 右手握竿，坐标与鱼竿一致：+Z 为竿身。掌心在右上方，手指从下方绕到左侧，
        /// 轮脚从中指和无名指之间穿过，拇指压在竿身上。
        /// </summary>
        public static Mesh Right()
        {
            var hand = new Hand();
            float[] along = { 0.135f, 0.117f, 0.083f, 0.065f };
            float[] radius = { 0.0098f, 0.01f, 0.0096f, 0.0086f };
            var knuckles = new Vector3[4];
            for (int i = 0; i < 4; i++)
            {
                float z = along[i], r = radius[i];
                Vector3 knuckle = knuckles[i] = Around(15f, 0.036f, z - 0.008f);
                hand.Fingers.Add(Finger(r, knuckle, Around(-55f, 0.031f, z - 0.002f), Around(-120f, 0.0275f, z), Around(-168f, 0.0255f, z + 0.001f)));
                Vector3 carpal = RightWrist + new Vector3(0f, -0.004f, (z - 0.1f) * 0.25f);
                hand.Palm.Add(Segment(knuckle, carpal, 0.0115f, 0.0145f));
            }
            hand.Palm.Add(Segment(new Vector3(0.036f, 0.03f, 0.112f), new Vector3(0.04f, 0.036f, 0.062f), 0.013f, 0.014f));

            var thumbBase = new Vector3(0.034f, 0.05f, 0.055f);
            var thumbKnuckle = new Vector3(0.008f, 0.037f, 0.082f);
            hand.Palm.Add(Segment(thumbBase, thumbKnuckle, 0.0155f, 0.0125f));
            hand.Fingers.Add(new[]
            {
                Segment(thumbKnuckle, new Vector3(-0.012f, 0.028f, 0.106f), 0.0122f, 0.0112f),
                Segment(new Vector3(-0.012f, 0.028f, 0.106f), new Vector3(-0.0215f, 0.0145f, 0.128f), 0.0112f, 0.0095f),
            });

            Vector3 back = new Vector3(0.2f, 0.32f, -0.93f).normalized;
            // 腕部只伸进袖口一小截，手腕弯折时不会从袖子侧面顶出来。
            hand.Palm.Add(Segment(RightWrist, RightWrist + back * 0.012f, 0.022f, 0.021f));
            hand.Guard.Add(Segment(RightWrist + back * 0.004f, RightWrist + back * 0.014f, 0.0265f, 0.0265f));
            for (int i = 0; i < 3; i++)
                hand.Guard.Add(Segment(Around(28f, 0.044f, along[i] - 0.014f), Around(28f, 0.044f, along[i + 1] - 0.014f), 0.0075f, 0.0075f));
            return Extract(hand, "Right Hand");
        }

        /// <summary>左手捏住摇把，原点是握球中心，+Z 由手腕指向指尖，掌心朝右。</summary>
        public static Mesh Left()
        {
            var hand = new Hand();
            Vector3[] knuckles =
            {
                new Vector3(-0.04f, 0.018f, -0.03f), new Vector3(-0.045f, 0f, -0.025f),
                new Vector3(-0.043f, -0.018f, -0.03f), new Vector3(-0.038f, -0.034f, -0.04f),
            };
            // 食指在前、拇指在后夹住握球，中指从下方托着，另外两指自然弯曲。
            hand.Fingers.Add(Finger(0.0098f, knuckles[0], new Vector3(-0.036f, 0.012f, 0.015f), new Vector3(-0.016f, 0.004f, 0.03f), new Vector3(0.003f, 0f, 0.022f)));
            hand.Fingers.Add(Finger(0.01f, knuckles[1], new Vector3(-0.038f, -0.007f, 0.019f), new Vector3(-0.018f, -0.0155f, 0.0255f), new Vector3(0.001f, -0.0185f, 0.0115f)));
            hand.Fingers.Add(Finger(0.0096f, knuckles[2], new Vector3(-0.034f, -0.027f, 0.009f), new Vector3(-0.012f, -0.036f, 0.007f), new Vector3(-0.002f, -0.036f, -0.012f)));
            hand.Fingers.Add(Finger(0.0086f, knuckles[3], new Vector3(-0.03f, -0.044f, -0.007f), new Vector3(-0.01f, -0.049f, -0.009f), new Vector3(-0.002f, -0.047f, -0.026f)));

            var thumbKnuckle = new Vector3(-0.022f, 0.029f, -0.055f);
            var thumbMiddle = new Vector3(-0.013f, 0.025f, -0.029f);
            hand.Palm.Add(Segment(new Vector3(-0.037f, 0.012f, -0.092f), thumbKnuckle, 0.0165f, 0.0128f));
            hand.Fingers.Add(new[]
            {
                Segment(thumbKnuckle, thumbMiddle, 0.0122f, 0.0112f),
                Segment(thumbMiddle, new Vector3(0.001f, 0.01f, -0.0185f), 0.0112f, 0.0095f),
            });

            for (int i = 0; i < 4; i++)
                hand.Palm.Add(Segment(knuckles[i], LeftWrist + new Vector3(0f, 0.012f - i * 0.0075f, 0.01f), 0.0115f, 0.0145f));
            hand.Palm.Add(Segment(new Vector3(-0.036f, 0.008f, -0.062f), new Vector3(-0.034f, -0.024f, -0.066f), 0.0135f, 0.013f));

            hand.Palm.Add(Segment(LeftWrist, LeftWrist + Vector3.back * 0.012f, 0.022f, 0.021f));
            hand.Guard.Add(Segment(LeftWrist + Vector3.back * 0.004f, LeftWrist + Vector3.back * 0.014f, 0.0265f, 0.0265f));
            var outside = new Vector3(-0.0085f, 0.001f, -0.005f);
            for (int i = 0; i < 3; i++)
                hand.Guard.Add(Segment(knuckles[i] + outside, knuckles[i + 1] + outside, 0.0075f, 0.0075f));
            return Extract(hand, "Left Hand");
        }

        /// <summary>前臂衣袖，原点在手腕，+Z 指向手肘。长度超出画面，看不到断口。</summary>
        public static Mesh Sleeve()
        {
            const int sides = 32;
            const float length = 0.55f;
            var profile = new List<Vector2>
            {
                // 袖口向内翻一圈，正面看不到空洞。
                new Vector2(0.02f, 0.02f), new Vector2(0.006f, 0.0265f), new Vector2(0f, 0.03f),
                new Vector2(0.003f, 0.0335f), new Vector2(0.012f, 0.035f), new Vector2(0.022f, 0.0342f),
            };
            for (int i = 1; i <= 60; i++)
            {
                float t = i / 60f;
                profile.Add(new Vector2(Mathf.Lerp(0.022f, length, t), Mathf.Lerp(0.0342f, 0.062f, Mathf.Pow(t, 0.8f))));
            }

            int rings = profile.Count;
            var vertices = new Vector3[rings * (sides + 1)];
            var uvs = new Vector2[vertices.Length];
            var triangles = new List<int>();
            for (int i = 0, v = 0; i < rings; i++)
            {
                float z = profile[i].x;
                for (int s = 0; s <= sides; s++, v++)
                {
                    float angle = s % sides * Mathf.PI * 2f / sides;
                    // 布料褶皱：靠近袖口较密，沿圆周错开。
                    float fold = Mathf.Sin(z * 105f + 1.6f * Mathf.Sin(angle * 2f + 0.6f) + 0.8f * Mathf.Sin(angle * 3f));
                    float amount = 0.0024f * Mathf.InverseLerp(0.022f, 0.07f, z);
                    float r = profile[i].y + fold * amount;
                    vertices[v] = new Vector3(Mathf.Cos(angle) * r, Mathf.Sin(angle) * r, z);
                    uvs[v] = new Vector2(s / (float)sides, z / length);
                    if (i == rings - 1 || s == sides) continue;
                    int next = v + sides + 1;
                    triangles.AddRange(new[] { v, v + 1, next, v + 1, next + 1, next });
                }
            }

            var mesh = new Mesh { name = "Sleeve", vertices = vertices, uv = uvs };
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            // 接缝两侧的法线取平均，避免出现一条折线。
            Vector3[] normals = mesh.normals;
            for (int i = 0; i < rings; i++)
            {
                int a = i * (sides + 1), b = a + sides;
                normals[a] = normals[b] = (normals[a] + normals[b]).normalized;
            }
            // 三角形朝向以袖身中段为准，必要时整体翻面。
            int middle = rings / 2 * (sides + 1);
            if (normals[middle].x < 0f)
            {
                triangles.Reverse();
                mesh.SetTriangles(triangles, 0);
                for (int i = 0; i < normals.Length; i++) normals[i] = -normals[i];
            }
            mesh.normals = normals;
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>手套配色表：横向由布料过渡到护片，纵向由指缝暗部过渡到受光面，与网格 UV 对应。</summary>
        public static Texture2D Palette(Color fabric, Color guard)
        {
            const int width = 128, height = 32;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { name = "Glove", wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float edge = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.44f, 0.56f, x / (width - 1f)));
                    Color color = Color.Lerp(fabric, guard, edge) * Mathf.Lerp(0.38f, 1f, y / (height - 1f));
                    color.a = 1f;
                    pixels[y * width + x] = color;
                }
            }
            texture.SetPixels(pixels);
            texture.Apply(false);
            return texture;
        }

        // ---- 骨节 ----

        /// <summary>绕竿身一圈的位置，0 度在右侧，90 度在上方。</summary>
        static Vector3 Around(float degrees, float radius, float z)
        {
            float a = degrees * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, z);
        }

        static Bone Segment(Vector3 a, Vector3 b, float ra, float rb) => new Bone { A = a, B = b, Ra = ra, Rb = rb };

        static Bone[] Finger(float r, Vector3 knuckle, Vector3 middle, Vector3 end, Vector3 tip) => new[]
        {
            Segment(knuckle, middle, 0.0112f, r + 0.0005f),
            Segment(middle, end, r + 0.0005f, r),
            Segment(end, tip, r, r * 0.88f),
        };

        static float Distance(Bone bone, Vector3 p)
        {
            Vector3 ab = bone.B - bone.A, ap = p - bone.A;
            float t = Mathf.Clamp01(Vector3.Dot(ap, ab) / Mathf.Max(ab.sqrMagnitude, 1e-10f));
            return (ap - ab * t).magnitude - Mathf.Lerp(bone.Ra, bone.Rb, t);
        }

        static float Blend(float a, float b, float k)
        {
            float h = Mathf.Max(k - Mathf.Abs(a - b), 0f) / k;
            return Mathf.Min(a, b) - h * h * k * 0.25f;
        }

        // ---- 提取表面 ----

        static Mesh Extract(Hand hand, string label)
        {
            Bounds bounds = hand.Bounds();
            Vector3 origin = bounds.min;
            int nx = Mathf.CeilToInt(bounds.size.x / Cell) + 1;
            int ny = Mathf.CeilToInt(bounds.size.y / Cell) + 1;
            int nz = Mathf.CeilToInt(bounds.size.z / Cell) + 1;
            int Index(int x, int y, int z) => x + nx * (y + ny * z);

            var field = new float[nx * ny * nz];
            for (int z = 0; z < nz; z++)
                for (int y = 0; y < ny; y++)
                    for (int x = 0; x < nx; x++)
                        field[Index(x, y, z)] = hand.Surface(origin + new Vector3(x, y, z) * Cell);

            // 每个跨越表面的格子放一个顶点，取各条边交点的平均。
            var cells = new int[field.Length];
            var vertices = new List<Vector3>();
            var corner = new float[8];
            for (int z = 0; z < nz; z++)
            {
                for (int y = 0; y < ny; y++)
                {
                    for (int x = 0; x < nx; x++)
                    {
                        int cell = Index(x, y, z);
                        cells[cell] = -1;
                        if (x == nx - 1 || y == ny - 1 || z == nz - 1) continue;
                        for (int c = 0; c < 8; c++) corner[c] = field[Index(x + (c & 1), y + ((c >> 1) & 1), z + ((c >> 2) & 1))];

                        Vector3 sum = Vector3.zero;
                        int count = 0;
                        for (int c = 0; c < 8; c++)
                        {
                            for (int axis = 1; axis <= 4; axis <<= 1)
                            {
                                if ((c & axis) != 0) continue;
                                float a = corner[c], b = corner[c | axis];
                                if (a < 0f == b < 0f) continue;
                                sum += Vector3.Lerp(Corner(c), Corner(c | axis), a / (a - b));
                                count++;
                            }
                        }
                        if (count == 0) continue;
                        cells[cell] = vertices.Count;
                        vertices.Add(origin + (new Vector3(x, y, z) + sum / count) * Cell);
                    }
                }
            }

            var normals = new List<Vector3>(vertices.Count);
            var uvs = new List<Vector2>(vertices.Count);
            for (int i = 0; i < vertices.Count; i++)
            {
                Vector3 p = vertices[i];
                // 贴回真实表面，消除格子痕迹。
                for (int n = 0; n < 2; n++) p -= Gradient(hand, p) * hand.Surface(p);
                vertices[i] = p;
                Vector3 normal = Gradient(hand, p);
                normals.Add(normal);

                float trim = Mathf.Clamp01(0.5f + (hand.Fabric(p) - hand.Trim(p)) * 130f);
                float near = Mathf.Clamp01(hand.Surface(p + normal * 0.006f) / 0.006f);
                float far = Mathf.Clamp01(hand.Surface(p + normal * 0.016f) / 0.016f);
                uvs.Add(new Vector2(trim, near * 0.5f + far * 0.5f));
            }

            var triangles = new List<int>();
            void Quad(int a, int b, int c, int d)
            {
                if (a < 0 || b < 0 || c < 0 || d < 0) return;
                Vector3 face = Vector3.Cross(vertices[c] - vertices[a], vertices[d] - vertices[b]);
                Vector3 outward = normals[a] + normals[b] + normals[c] + normals[d];
                if (Vector3.Dot(face, outward) >= 0f) triangles.AddRange(new[] { a, b, c, a, c, d });
                else triangles.AddRange(new[] { a, c, b, a, d, c });
            }
            for (int z = 1; z < nz - 1; z++)
            {
                for (int y = 1; y < ny - 1; y++)
                {
                    for (int x = 1; x < nx - 1; x++)
                    {
                        bool inside = field[Index(x, y, z)] < 0f;
                        if (inside != field[Index(x + 1, y, z)] < 0f)
                            Quad(cells[Index(x, y - 1, z - 1)], cells[Index(x, y, z - 1)], cells[Index(x, y, z)], cells[Index(x, y - 1, z)]);
                        if (inside != field[Index(x, y + 1, z)] < 0f)
                            Quad(cells[Index(x - 1, y, z - 1)], cells[Index(x, y, z - 1)], cells[Index(x, y, z)], cells[Index(x - 1, y, z)]);
                        if (inside != field[Index(x, y, z + 1)] < 0f)
                            Quad(cells[Index(x - 1, y - 1, z)], cells[Index(x, y - 1, z)], cells[Index(x, y, z)], cells[Index(x - 1, y, z)]);
                    }
                }
            }

            var mesh = new Mesh { name = label };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        static Vector3 Corner(int c) => new Vector3(c & 1, (c >> 1) & 1, (c >> 2) & 1);

        static Vector3 Gradient(Hand hand, Vector3 p)
        {
            const float e = 0.0006f;
            return new Vector3(
                hand.Surface(p + Vector3.right * e) - hand.Surface(p + Vector3.left * e),
                hand.Surface(p + Vector3.up * e) - hand.Surface(p + Vector3.down * e),
                hand.Surface(p + Vector3.forward * e) - hand.Surface(p + Vector3.back * e)).normalized;
        }
    }
}
