using System.Collections.Generic;
using UnityEngine;

namespace Fishing.World
{
    /// <summary>远山、临水岩壁和洞腔。UV.x 区分岸石、近山和雪峰，UV.y 表示洞内遮蔽。</summary>
    static class LakeLandscape
    {
        static readonly Vector3 Mouth = new Vector3(-35f, 0f, 66f);
        static readonly Quaternion CliffRotation = Quaternion.Euler(0f, -32f, 0f);
        static readonly Quaternion ToCliff = Quaternion.Inverse(CliffRotation);

        public static MeshBuilder Mountains(Vector2 center)
        {
            var mesh = new MeshBuilder();
            AddRange(mesh, center, false, 640, 24);
            AddRange(mesh, center, true, 960, 36);
            return mesh;
        }

        // 两圈向湖心倾斜的山坡，山脊的高度和前后位置互相独立，形成山谷和侧向受光的褶皱。
        static void AddRange(MeshBuilder mesh, Vector2 center, bool far, int columns, int rows)
        {
            int start = mesh.Vertices.Count;
            float foot = far ? 204f : 151f;
            float crest = far ? 283f : 201f;
            for (int j = 0; j <= rows; j++)
            {
                float t = j / (float)rows;
                for (int i = 0; i <= columns; i++)
                {
                    float angle = (i % columns) * (2f * Mathf.PI / columns);
                    var dir = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
                    Vector2 p = dir * crest;
                    float broad = Noise(p, 0.012f, far ? 51f : 12f);
                    float fold = Ridge(p, 0.032f, 24f) + 0.47f * Ridge(p, 0.083f, 11f);
                    float height = far ? 30f + 50f * broad + 22f * fold : 14f + 32f * broad + 13f * fold;
                    if (far)
                    {
                        // 主峰和两旁的鞍部错开，给晨光留一条低谷。
                        height += 53f * Peak(angle, -0.06f, 0.27f) + 30f * Peak(angle, 0.77f, 0.31f)
                            - 35f * Peak(angle, -0.4f, 0.27f);
                    }
                    float r = Mathf.Lerp(foot, crest + (Noise(p, 0.019f, 37f) - 0.5f) * 65f, t);
                    Vector2 slope = dir * r;
                    float crags = Ridge(slope, 0.049f, 17f) + 0.48f * Ridge(slope, 0.113f, 36f);
                    float y = Mathf.Lerp(-5f, height, t * (0.75f + 0.25f * t))
                        + (crags - 0.8f) * (far ? 15f : 8f) * Mathf.Sin(t * 2.6f);
                    mesh.Vertices.Add(new Vector3(center.x + slope.x, y, center.y + slope.y));
                    mesh.Uvs.Add(new Vector2(far ? 2f : 1f, 0f));
                }
            }
            mesh.AddGridTriangles(columns, rows, start);
        }

        static float Peak(float angle, float center, float width)
        {
            float delta = Mathf.DeltaAngle(angle * Mathf.Rad2Deg, center * Mathf.Rad2Deg);
            return Mathf.Clamp01(1f - Mathf.Abs(delta) * Mathf.Deg2Rad / width);
        }

        static float Noise(Vector2 p, float frequency, float seed) =>
            Mathf.PerlinNoise(p.x * frequency + 300f + seed, p.y * frequency + 300f);

        static float Ridge(Vector2 p, float frequency, float seed) =>
            1f - Mathf.Abs(Noise(p, frequency, seed) * 2f - 1f);

        public static bool InCliff(float x, float z)
        {
            Vector3 local = ToCliff * (new Vector3(x, 0f, z) - Mouth);
            return local.x > -34f && local.x < 26f && local.z > -7f && local.z < 32f;
        }

        // 从洞底依次向外铺到洞口、崖顶和背坡。共用边界顶点，湖水可直接延伸进洞内。
        public static MeshBuilder Grotto(List<Vector3> ledges)
        {
            const int columns = 64, tunnel = 10, wall = 14, back = 14;
            var mesh = new MeshBuilder();
            for (int j = 0; j <= tunnel + wall + back; j++)
            {
                float depth = Mathf.Clamp01(1f - j / (float)tunnel);
                float climb = Mathf.Clamp01((j - tunnel) / (float)wall);
                float run = Mathf.Clamp01((j - tunnel - wall) / (float)back);
                for (int i = 0; i <= columns; i++)
                {
                    float u = 2f * i / columns - 1f;
                    float x = u * 22f;
                    var p = new Vector2(x, j);
                    float strata = Noise(p, 0.28f, 9f) - 0.5f;
                    float rib = Noise(new Vector2(x, j * 0.32f), 0.21f, 58f) - 0.5f;
                    float sides = Mathf.Clamp01((1f - Mathf.Abs(u)) * 2.6f);
                    float top = 22.5f - 4f * u + 7f * (Noise(p, 0.095f, 3f) - 0.5f) + 4f * rib;
                    float span = (x + 0.7f) / 8.4f;
                    float arch = Mathf.Pow(Mathf.Clamp01(1f - span * span), 0.33f);
                    float opening = arch * (13.4f - 2f * span + 2.6f * strata) * (1f - depth * (0.35f + 0.65f * depth));
                    float y = Mathf.Lerp(opening, top * sides, climb) * (1f - run * run) - 4f;
                    float z = 17f * depth + 6.5f * climb * climb + 26f * run + 4f * u * u;
                    x = x * (1f - 0.52f * depth) + 2.4f * depth;
                    var local = new Vector3(x + 1.4f * rib, y + strata, z + 5.2f * rib + 1.6f * strata);
                    Vector3 point = Mouth + CliffRotation * local;
                    mesh.Vertices.Add(point);
                    mesh.Uvs.Add(new Vector2(0f, Mathf.SmoothStep(0f, 1f, depth * 2.7f)));
                    if (j >= tunnel + wall && j <= tunnel + wall + 5 && point.y > 6f && (i + j * 7) % 11 == 0)
                        ledges.Add(point - Vector3.up * 0.45f);
                }
            }
            mesh.AddGridTriangles(columns, tunnel + wall + back);

            // 钟乳石根部直接取洞顶网格的顶点，防止悬空。
            for (int i = -8; i <= 8; i++)
            {
                int row = tunnel - 1 - Mathf.Abs(i % 3);
                Vector3 roof = mesh.Vertices[row * (columns + 1) + columns / 2 + i];
                float length = 0.55f + 2.1f * Mathf.Pow(Mathf.PerlinNoise(i * 0.71f + 12f, 7.4f), 2f);
                AddStalactite(mesh, roof, length);
            }

            // 左侧崖壁沿岸延伸，洞口右侧则逐级降低，中央留出水道。
            AddButtress(mesh, -26f, 4f,  7f,  7f,  7f, 11f);
            AddButtress(mesh, -20f, 6f,  3f,  5f,  9f,  7f);
            AddButtress(mesh, -15f, 6f, -1f,  4f,  8f,  4f);
            AddButtress(mesh, -10f, 2f, -1f,  3f,  5f,  3f);
            AddButtress(mesh,  11f, 3f, -1f,  3f,  6f,  4f);
            AddButtress(mesh,  16f, 4f,  1f,  4f,  7f,  4f);
            AddButtress(mesh,  21f, 1f,  4f,  6f,  5f,  7f);
            AddButtress(mesh, -6.5f, 0.4f, 3f, 1.6f, 2.2f, 2f);
            AddButtress(mesh,  6.1f, 0.2f, 5f, 1.3f, 1.2f, 2f);

            var rng = new System.Random(621);
            for (int i = 0; i < 68; i++)
            {
                float x = Mathf.Lerp(7f, 29f, (float)rng.NextDouble()) * (i % 2 == 0 ? -1f : 1f);
                float size = 0.4f + 3.6f * Mathf.Pow((float)rng.NextDouble(), 2f);
                float z = Mathf.Lerp(-9f, -2f, (float)rng.NextDouble()) + 0.006f * x * x;
                var point = new Vector3(x, size * 0.14f, z);
                var tilt = Quaternion.Euler(i * 17f, i * 83f, i * 47f);
                mesh.AddRock(Mouth + CliffRotation * point, new Vector3(size, size * 0.6f, size * 0.8f), tilt, i + 81f);
            }
            return mesh;
        }

        static void AddStalactite(MeshBuilder mesh, Vector3 roof, float length)
        {
            int start = mesh.Vertices.Count;
            const int sides = 6;
            for (int j = 0; j <= 2; j++)
            {
                float t = j * 0.5f;
                float radius = length * Mathf.Lerp(0.43f, 0.015f, t);
                Vector3 center = roof + Vector3.up * Mathf.Lerp(0.55f, -length, t);
                for (int i = 0; i <= sides; i++)
                {
                    float angle = i * Mathf.PI * 2f / sides;
                    mesh.Vertices.Add(center + radius * new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)));
                    mesh.Uvs.Add(new Vector2(0f, 0.48f - t * 0.2f));
                }
            }
            mesh.AddGridTriangles(sides, 2, start);
        }

        static void AddButtress(MeshBuilder mesh, float x, float y, float z, float width, float height, float depth)
        {
            var position = Mouth + CliffRotation * new Vector3(x, y, z);
            var rotation = CliffRotation * Quaternion.Euler(6f, x * 3f, -12f);
            mesh.AddRock(position, new Vector3(width, height, depth), rotation, 120f + x);
        }
    }
}
