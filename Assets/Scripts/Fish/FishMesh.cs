using System;
using System.Collections.Generic;
using UnityEngine;

namespace Fishing.Fish
{
    /// <summary>
    /// 按 FishShape 生成鱼的静止网格，游动由 Fish.shader 在顶点阶段完成。
    /// 子网格：0 身体和触须，1 鳍，2 眼睛。
    /// uv0：身体为（体长位置，腹 0 背 1，鳞片列，鳞片行）；鳍为（沿根部，根 0 边缘 1，鳍条数，硬棘比例）；
    /// 眼睛为圆盘坐标。
    /// 顶点色：r 鳞片遮罩，g 柔软程度，b 触须，a 胸鳍。
    /// </summary>
    public sealed class FishMesh
    {
        const int Rings = 112;
        const int Sides = 48;
        const int FinRows = 8;
        const float FirstRing = 0.003f;

        readonly FishShape shape;
        readonly List<Vector3> positions = new List<Vector3>();
        readonly List<Vector4> uvs = new List<Vector4>();
        readonly List<Color> colors = new List<Color>();
        readonly List<int> body = new List<int>();
        readonly List<int> fins = new List<int>();
        readonly List<int> eyes = new List<int>();

        FishMesh(FishShape shape) => this.shape = shape;

        public static Mesh Build(FishShape shape, string name)
        {
            var builder = new FishMesh(shape);
            builder.AddBody();
            builder.AddBarbels();
            builder.AddMedianFins();
            builder.AddTail();
            builder.AddPairedFins();
            builder.AddEye(1f);
            builder.AddEye(-1f);
            return builder.ToMesh(name);
        }

        Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(positions);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.subMeshCount = 3;
            mesh.SetTriangles(body, 0);
            mesh.SetTriangles(fins, 1);
            mesh.SetTriangles(eyes, 2);
            mesh.RecalculateNormals();

            // 合并腹部接缝两侧的法线，避免出现一条折线。
            Vector3[] normals = mesh.normals;
            for (int i = 0; i < Rings; i++)
            {
                int a = i * (Sides + 1), b = a + Sides;
                normals[a] = normals[b] = (normals[a] + normals[b]).normalized;
            }
            mesh.normals = normals;

            // 顶点会在着色器里摆动，预留空间避免被错误剔除。
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(1f, 1f, 1.4f));
            mesh.UploadMeshData(true);
            return mesh;
        }

        // ---- 身体 ----

        /// <summary>身体表面上的点。角度 -90 为腹部，0 为右侧，90 为背部。</summary>
        Vector3 Surface(float s, float degrees)
        {
            float angle = degrees * Mathf.Deg2Rad;
            float sin = Mathf.Sin(angle), cos = Mathf.Cos(angle);
            float y = shape.Axis(s) + sin * (sin > 0f ? shape.Top(s) : shape.Bottom(s));
            float x = cos * shape.HalfWidth(s);
            if (sin > 0f) x *= 1f - shape.Ridge * sin * sin;

            // 鳃盖微微隆起，后缘陡然落下。
            float edge = GillEdge(sin);
            float gill = Smooth(edge - 0.08f, edge - 0.01f, s) * (1f - Smooth(edge - 0.01f, edge + 0.008f, s));
            x += cos * Mathf.Abs(cos) * gill * shape.GillLift;

            // 下颌向下张开，嘴角处合拢。
            float reach = s / shape.MouthLength;
            if (reach < 1f)
            {
                float below = shape.Axis(0f) + shape.MouthY - shape.MouthSlope * s - y;
                y -= shape.Gape * (shape.MouthLength - s) * Smooth(0f, 0.008f, below);
                float crease = below / 0.006f;
                x *= 1f - 0.3f * Mathf.Exp(-crease * crease) * (1f - reach);
            }
            return new Vector3(x, y, shape.Z(s));
        }

        float GillEdge(float sin) => shape.Head * (1f - 0.2f * (sin + 0.1f) * (sin + 0.1f));

        void AddBody()
        {
            var ring = new Vector3[Sides + 1];
            float column = 0f, previous = FirstRing;
            for (int i = 0; i < Rings; i++)
            {
                // 头部细节多，圈数更密。
                float s = Mathf.Lerp(FirstRing, 1f, Mathf.Pow(i / (float)(Rings - 1), 1.3f));
                float half = 0f;
                for (int k = 0; k <= Sides; k++)
                {
                    ring[k] = Surface(s, k * 360f / Sides - 90f);
                    if (k > 0 && k <= Sides / 2) half += Vector3.Distance(ring[k], ring[k - 1]);
                }
                // 按截面周长累积列号，身体变细时鳞片同步变小，保持方正。
                column += (s - previous) * shape.BodyLength / Mathf.Max(half, 0.03f);
                previous = s;

                for (int k = 0; k <= Sides; k++)
                {
                    float turn = k / (Sides * 0.5f);
                    float row = turn <= 1f ? turn : 2f - turn;
                    float sin = Mathf.Sin((k * 360f / Sides - 90f) * Mathf.Deg2Rad);
                    float edge = GillEdge(sin);
                    float scales = shape.ScaleRows > 0f ? Smooth(edge, edge + 0.012f, s) : 0f;
                    AddVertex(ring[k], new Vector4(s, sin * 0.5f + 0.5f, column, row), new Color(scales, 0f, 0f, 0f));
                }
            }

            for (int i = 0; i < Rings - 1; i++)
            {
                for (int k = 0; k < Sides; k++)
                {
                    int a = i * (Sides + 1) + k, next = a + Sides + 1;
                    AddTriangle(body, a, next, a + 1);
                    AddTriangle(body, a + 1, next, next + 1);
                }
            }
            AddCap(0, FirstRing, true);
            AddCap(Rings - 1, 1f, false);
        }

        void AddCap(int ring, float s, bool front)
        {
            int center = positions.Count, start = ring * (Sides + 1);
            AddVertex(new Vector3(0f, shape.Axis(s), shape.Z(s) + (front ? 0.001f : -0.001f)), new Vector4(s, 0.5f, 0f, 0.5f), Color.clear);
            for (int k = 0; k < Sides; k++)
            {
                if (front) AddTriangle(body, center, start + k, start + k + 1);
                else AddTriangle(body, center, start + k + 1, start + k);
            }
        }

        // ---- 触须 ----

        void AddBarbels()
        {
            foreach (Barbel barbel in shape.Barbels)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 root = Mirror(Surface(barbel.At, barbel.Angle), side);
                    Vector3 direction = Mirror(barbel.Direction, side);
                    // 先朝外伸，再被水流带向后下方。
                    Vector3 middle = root + direction * (barbel.Length * 0.5f);
                    Vector3 tip = root + direction * (barbel.Length * 0.8f) + new Vector3(0f, -0.3f, -0.45f) * barbel.Length;
                    AddTube(root - direction * barbel.Thickness, middle, tip, barbel.Thickness, barbel.Thickness * 0.2f, 1f);
                }
            }
            if (shape.Trunk <= 0f) return;
            // 象鼻鱼的吻突从下颌向前下方弯出。
            var chin = new Vector3(0f, shape.Axis(0f) - 0.008f, 0.488f);
            AddTube(chin, chin + new Vector3(0f, -0.15f, 0.75f) * shape.Trunk, chin + new Vector3(0f, -0.75f, 1f) * shape.Trunk, 0.011f, 0.005f, 0.25f);
        }

        /// <summary>沿二次曲线渐细的管子。</summary>
        void AddTube(Vector3 from, Vector3 control, Vector3 to, float startRadius, float endRadius, float flex)
        {
            const int segments = 14, around = 8;
            int start = positions.Count;
            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments, r = 1f - t;
                Vector3 center = from * (r * r) + control * (2f * r * t) + to * (t * t);
                Vector3 along = ((control - from) * r + (to - control) * t).normalized;
                Vector3 across = Vector3.Cross(along, Mathf.Abs(along.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                Vector3 up = Vector3.Cross(along, across);
                float radius = Mathf.Lerp(startRadius, endRadius, t);
                for (int k = 0; k <= around; k++)
                {
                    float angle = k * Mathf.PI * 2f / around;
                    AddVertex(center + (across * Mathf.Cos(angle) + up * Mathf.Sin(angle)) * radius,
                        new Vector4(0.05f, 0.75f, 0f, 0.5f), new Color(0f, t * t * flex, 1f, 0f));
                }
            }
            for (int i = 0; i < segments; i++)
            {
                for (int k = 0; k < around; k++)
                {
                    int a = start + i * (around + 1) + k, next = a + around + 1;
                    AddTriangle(body, a, a + 1, next);
                    AddTriangle(body, a + 1, next + 1, next);
                }
            }
        }

        // ---- 鳍 ----

        void AddMedianFins()
        {
            foreach (FinSpec spec in shape.Fins)
            {
                FinSpec fin = spec;
                float sign = fin.Top ? 1f : -1f;
                AddFin(fin.Rays, fin.Spiny, 0.5f, 0f, 0.25f, u =>
                {
                    float s = Mathf.Lerp(fin.From, fin.To, u);
                    // 根部略埋入身体，避免露出缝隙。
                    float height = (fin.Top ? shape.Top(s) : shape.Bottom(s)) * 0.93f;
                    return new Vector3(0f, shape.Axis(s) + sign * height, shape.Z(s));
                }, u =>
                {
                    float rise = u < fin.Crest
                        ? Mathf.Lerp(fin.Front, 1f, Mathf.Sin(u / fin.Crest * Mathf.PI * 0.5f))
                        : Mathf.Lerp(1f, fin.Rear, (u - fin.Crest) / (1f - fin.Crest));
                    float length = fin.Height * rise;
                    return new Vector3(0f, sign * length, -fin.Sweep * length);
                });
            }
        }

        void AddTail()
        {
            bool shark = shape.Tail == TailStyle.Shark;
            float spread = shark ? 0.85f : shape.Tail == TailStyle.Forked ? 0.62f : 0.48f;
            AddFin(shark ? 0 : 20, 0f, 0.8f, 0f, 0f, u =>
            {
                float k = u * 2f - 1f;
                float height = (k > 0f ? shape.Top(1f) : shape.Bottom(1f)) * 0.95f;
                return new Vector3(0f, shape.Axis(1f) + k * height, shape.Z(1f) + 0.006f);
            }, u =>
            {
                float k = u * 2f - 1f;
                float angle = k * spread;
                float length = shape.TailSize * TailReach(k);
                return new Vector3(0f, Mathf.Tan(angle) * length, -length);
            });
        }

        /// <summary>尾鳍各处的长度，-1 为下叶尖端，1 为上叶尖端。</summary>
        float TailReach(float k)
        {
            float edge = Mathf.Abs(k);
            switch (shape.Tail)
            {
                case TailStyle.Forked: return Mathf.Lerp(0.5f, 1f, Mathf.Pow(edge, 1.25f));
                case TailStyle.Notched: return Mathf.Lerp(0.85f, 1f, edge) - 0.12f * Mathf.Pow(edge, 8f);
                case TailStyle.Rounded: return 1f - 0.32f * edge * edge;
                default: return Mathf.Lerp(0.3f, k > 0f ? 1f : 0.52f, Mathf.Pow(edge, 1.15f));
            }
        }

        void AddPairedFins()
        {
            int rays = shape.Tail == TailStyle.Shark ? 0 : 13;
            for (int i = -1; i <= 1; i += 2)
            {
                int side = i;
                float at = GillEdge(Mathf.Sin(shape.PectoralAngle * Mathf.Deg2Rad)) + 0.012f;
                AddFin(rays, 0f, 0.7f, 1f, 0.12f,
                    u => Mirror(Surface(at + 0.012f * u, shape.PectoralAngle - 16f * u) * 0.985f, side, at + 0.012f * u),
                    u =>
                    {
                        float reach = shape.RoundPectoral ? 0.75f + 0.25f * Mathf.Sin(u * Mathf.PI) : Mathf.Lerp(1f, 0.5f, u);
                        Vector3 direction = Vector3.Lerp(new Vector3(0.5f, 0.05f, -1f), new Vector3(0.45f, -0.7f, -0.6f), u).normalized;
                        return Mirror(direction * (shape.PectoralSize * reach), side);
                    });

                AddFin(rays == 0 ? 0 : 8, 0f, 0.6f, 0f, 0.15f,
                    u => Mirror(Surface(shape.PelvicAt + 0.03f * u, -64f) * 0.985f, side, shape.PelvicAt + 0.03f * u),
                    u =>
                    {
                        Vector3 direction = Vector3.Lerp(new Vector3(0.3f, -0.75f, -0.65f), new Vector3(0.12f, -0.3f, -1f), u).normalized;
                        return Mirror(direction * (shape.PelvicSize * Mathf.Lerp(1f, 0.5f, u)), side);
                    });
            }
        }

        /// <param name="bow">鳍条向后弯曲的程度。</param>
        void AddFin(int rays, float spiny, float flex, float pectoral, float bow, Func<float, Vector3> root, Func<float, Vector3> reach)
        {
            int columns = Mathf.Clamp(rays, 16, 48);
            int start = positions.Count;
            for (int i = 0; i <= columns; i++)
            {
                float u = i / (float)columns;
                Vector3 origin = root(u), extent = reach(u);
                for (int j = 0; j <= FinRows; j++)
                {
                    float v = j / (float)FinRows;
                    Vector3 p = origin + extent * v;
                    p.z -= bow * extent.magnitude * v * v;
                    // 硬棘不像软鳍条那样飘动。
                    float soft = spiny > 0f && u < spiny ? 0.25f : 1f;
                    AddVertex(p, new Vector4(u, v, rays, spiny), new Color(0f, v * v * flex * soft, 0f, pectoral));
                }
            }
            for (int i = 0; i < columns; i++)
            {
                for (int j = 0; j < FinRows; j++)
                {
                    int a = start + i * (FinRows + 1) + j, next = a + FinRows + 1;
                    AddTriangle(fins, a, a + 1, next);
                    AddTriangle(fins, a + 1, next + 1, next);
                }
            }
        }

        // ---- 眼睛 ----

        /// <summary>略微凸出的眼球，虹膜和瞳孔由着色器绘制。</summary>
        void AddEye(float side)
        {
            const int rows = 10, around = 28;
            float degrees = Mathf.Asin(Mathf.Clamp(shape.EyeHeight, -0.95f, 0.95f)) * Mathf.Rad2Deg;
            Vector3 center = Surface(shape.EyeAt, degrees);
            Vector3 forward = Surface(shape.EyeAt - 0.012f, degrees) - Surface(shape.EyeAt + 0.012f, degrees);
            Vector3 upward = Surface(shape.EyeAt, degrees + 6f) - Surface(shape.EyeAt, degrees - 6f);
            Vector3 normal = Vector3.Cross(upward, forward).normalized;

            center = Mirror(center, side);
            normal = Mirror(normal, side);
            Vector3 ahead = Vector3.ProjectOnPlane(Vector3.forward, normal).normalized;
            Vector3 up = Vector3.ProjectOnPlane(Vector3.up, normal).normalized;
            float radius = shape.EyeSize;
            center -= normal * (radius * 0.35f);

            int start = positions.Count;
            for (int i = 0; i <= rows; i++)
            {
                float tilt = i / (float)rows * Mathf.PI * 0.5f;
                for (int k = 0; k <= around; k++)
                {
                    float angle = k * Mathf.PI * 2f / around;
                    float x = Mathf.Cos(angle) * Mathf.Sin(tilt), y = Mathf.Sin(angle) * Mathf.Sin(tilt);
                    // 眼球压扁一些，更贴合头部。
                    Vector3 p = center + (ahead * x + up * y) * radius + normal * (Mathf.Cos(tilt) * radius * 0.7f);
                    AddVertex(p, new Vector4(x, y, 0f, 0f), Color.clear);
                }
            }
            for (int i = 0; i < rows; i++)
            {
                for (int k = 0; k < around; k++)
                {
                    int a = start + i * (around + 1) + k, next = a + around + 1;
                    if (side > 0f)
                    {
                        AddTriangle(eyes, a, next + 1, next);
                        AddTriangle(eyes, a, a + 1, next + 1);
                    }
                    else
                    {
                        AddTriangle(eyes, a, next, next + 1);
                        AddTriangle(eyes, a, next + 1, a + 1);
                    }
                }
            }
        }

        // ---- 辅助 ----

        void AddVertex(Vector3 position, Vector4 uv, Color color)
        {
            positions.Add(position);
            uvs.Add(uv);
            colors.Add(color);
        }

        static void AddTriangle(List<int> target, int a, int b, int c)
        {
            target.Add(a);
            target.Add(b);
            target.Add(c);
        }

        static Vector3 Mirror(Vector3 v, float side) => new Vector3(v.x * side, v.y, v.z);

        /// <summary>镜像并恢复缩放前的体长位置，只向身体内侧收缩。</summary>
        Vector3 Mirror(Vector3 v, float side, float s) => new Vector3(v.x * side, v.y, shape.Z(s));

        static float Smooth(float from, float to, float value) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, value));
    }
}
