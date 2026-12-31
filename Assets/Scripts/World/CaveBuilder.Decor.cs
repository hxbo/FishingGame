using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fishing.World
{
    /// <summary>溶洞里的自然点缀：钟乳石、石柱、石幔、乱石、钙华池、晶簇、蘑菇、蕨类、藤蔓和荧光虫丝。</summary>
    public sealed partial class CaveBuilder
    {
        static readonly Color StoneDark = new Color(0.33f, 0.34f, 0.34f);
        static readonly Color StoneLight = new Color(0.56f, 0.52f, 0.45f);
        static readonly Color Calcite = new Color(0.78f, 0.72f, 0.60f);

        /// <summary>水面上方的钟乳石尖，水滴从这里落下。</summary>
        readonly List<Vector3> dripTips = new List<Vector3>();

        // ---- 钟乳石、石柱、石幔 ----

        void BuildDripstones()
        {
            var ceiling = new MeshBuilder(true);
            var pillars = new MeshBuilder(true);
            var curtains = new MeshBuilder(true);

            // 洞顶的钟乳石成簇生长：一根主石带一圈小石。
            for (int i = 0; i < 74; i++)
            {
                float a = Range(0f, Mathf.PI * 2f), t = Mathf.Lerp(0.36f, 0.97f, Mathf.Sqrt(Range(0f, 1f)));
                Vector3 root = VaultPoint(a, t);
                if (root.y < 7f) continue;
                float length = Mathf.Min(Range(1.8f, 7.2f), root.y - 6f);
                AddStalactite(ceiling, root, length, length * Range(0.085f, 0.125f), 16, 22);
                int around = 3 + rng.Next(6);
                for (int k = 0; k < around; k++)
                {
                    Vector3 near = VaultPoint(a + Range(-0.055f, 0.055f), Mathf.Min(1f, t + Range(-0.035f, 0.035f)));
                    float small = length * Range(0.14f, 0.55f);
                    AddStalactite(ceiling, near, small, small * Range(0.07f, 0.12f), 9, 11);
                }
            }
            // 细如麦秆的鹅管。
            for (int i = 0; i < 260; i++)
            {
                Vector3 root = VaultPoint(Range(0f, Mathf.PI * 2f), Range(0.45f, 0.98f));
                float length = Range(0.5f, 1.9f);
                ceiling.AddDripstone(root + Vector3.up * 0.3f, root + Vector3.down * length, 0.045f, i, 5, 4, StoneLight, Calcite, 0.5f);
            }
            // 营地岩壁的岩檐下垂着的一丛丛，近处看得最清楚。只有石面往里倾的地方才长得出来。
            for (int i = 0; i < 44; i++)
            {
                float u = 0f, v = 0f, best = 0f;
                for (int tries = 0; tries < 18; tries++)
                {
                    float tu = Range(0.03f, 0.97f), tv = Range(0.17f, 0.46f), depth = Underside(tu, tv, out _);
                    if (depth <= best) continue;
                    best = depth;
                    u = tu;
                    v = tv;
                }
                for (int k = 0; k < 6; k++)
                {
                    float room = Underside(Mathf.Clamp01(u + (k == 0 ? 0f : Range(-0.014f, 0.014f))), v + (k == 0 ? 0f : Range(-0.006f, 0.006f)), out Vector3 root);
                    if (room < 0.16f) continue;
                    float radius = Mathf.Min(room * 0.30f, 0.17f) * (k == 0 ? 1f : Range(0.35f, 0.75f));
                    AddStalactite(ceiling, root, radius * Range(8f, 13f), radius, k == 0 ? 14 : 9, k == 0 ? 18 : 10);
                }
            }
            // 石幔顺着岩壁往下淌；洞顶的则直直垂着。
            for (int i = 0; i < 10; i++)
            {
                float u = 0.06f + i * 0.095f + Range(-0.02f, 0.02f), v = Range(0.20f, 0.33f), half = Range(0.018f, 0.034f);
                Vector3 outward = (new Vector3(-1f, 0f, -2f) - Flat(CliffPoint(u, v))).normalized;
                curtains.AddDrapery((s, down) => CliffPoint(Mathf.Clamp01(u + (s * 2f - 1f) * half), v - down / 20.5f), outward, Range(1.2f, 2.6f), i * 3.7f, 48, 22, StoneDark, Calcite);
            }
            for (int i = 0; i < 16; i++)
            {
                float a = Range(0f, Mathf.PI * 2f), t = Range(0.30f, 0.62f), half = Range(0.03f, 0.06f);
                Vector3 outward = Flat(new Vector3(PoolCenter.x, 0f, PoolCenter.y) - VaultPoint(a, t)).normalized;
                curtains.AddDrapery((s, down) => VaultPoint(a + (s * 2f - 1f) * half, t) + Vector3.up * 0.3f + Vector3.down * down, outward, Range(2.2f, 5f), i * 5.3f + 40f, 44, 14, StoneDark, Calcite);
            }

            // 湖中石柱偏在两侧和远岸，正前方留给抛竿。
            Vector2[] spots =
            {
                new Vector2(-24f, 22f), new Vector2(-32f, 46f), new Vector2(-18f, 62f), new Vector2(-28.5f, 25f),
                new Vector2(23f, 20f), new Vector2(33f, 44f), new Vector2(20f, 64f), new Vector2(36f, 40f),
            };
            for (int i = 0; i < spots.Length; i++)
            {
                Vector2 p = spots[i];
                float radius = i % 4 == 3 ? Range(0.6f, 0.9f) : Range(1.3f, 2.0f);
                pillars.AddColumn(new Vector3(p.x, FloorHeight(p.x, p.y) - 1f, p.y), new Vector3(p.x, CeilingHeight(p.x, p.y) + 1.8f, p.y), radius, i * 7.7f, 44, 110, StoneDark, Calcite);
            }
            // 岩壁两端各立一根粗石柱，遮住岩壁收口；中间两根半嵌在壁上。
            foreach (float u in new[] { 0.0f, 0.262f, 0.552f, 1.0f })
            {
                Vector3 p = CliffPoint(u, 0.04f);
                bool end = u < 0.01f || u > 0.99f;
                p += (Flat(p) - new Vector3(-1f, 0f, -2f)).normalized * (end ? 0.2f : 0.45f);
                float radius = end ? 1.9f : 0.62f;
                pillars.AddColumn(new Vector3(p.x, FloorHeight(p.x, p.z) - 0.8f, p.z), new Vector3(p.x, end ? 20f : 13f, p.z), radius, 60f + u * 31f, 84, 120, StoneDark, Calcite);
                if (end) AddBoundWall("Cave Column Col", new Vector3(p.x, 3f, p.z), new Vector3(4.6f, 8f, 4.6f));
            }

            Overhead(Spawn("Cave Stalactites", ceiling, caveRock, false));
            GameObject curtainGo = Spawn("Cave Draperies", curtains, caveRock, false);
            Overhead(curtainGo);
            Overhead(Spawn("Cave Columns", pillars, caveRock, true));
        }

        void AddStalactite(MeshBuilder mesh, Vector3 root, float length, float radius, int sides, int rows)
        {
            Vector3 tip = root + new Vector3(Range(-0.05f, 0.05f) * length, -length, Range(-0.05f, 0.05f) * length);
            mesh.AddDripstone(root + Vector3.up * (radius * 1.6f), tip, radius, Range(0f, 90f), sides, rows, StoneDark, Calcite);
            if (length > 1.6f && PoolDistance(tip.x, tip.z) < 0.93f) dripTips.Add(tip);
        }

        /// <summary>
        /// 岩壁某处上方约半米内石面往洞里探出多少米；root 是岩檐底面里侧的一点，从那里垂下的东西根部埋在石头里。
        /// </summary>
        static float Underside(float u, float v, out Vector3 root)
        {
            Vector3 low = CliffPoint(u, v), high = CliffPoint(u, v + 0.022f);
            Vector3 inward = (new Vector3(-1f, 0f, -2f) - Flat(low)).normalized;
            float room = Vector3.Dot(Flat(high) - Flat(low), inward);
            root = new Vector3(low.x, high.y, low.z) + inward * (room * 0.45f);
            return room;
        }

        static void Overhead(GameObject go) => go.layer = LayerMask.NameToLayer("Ignore Raycast");

        static Vector3 Flat(Vector3 p) => new Vector3(p.x, 0f, p.z);

        // ---- 岸边乱石和石笋 ----

        void BuildShoreRocks()
        {
            var rocks = new MeshBuilder(true);
            var pebbles = new MeshBuilder(true);

            for (int i = 0; i < 96; i++)
            {
                float a = Range(0f, Mathf.PI * 2f), dist = Range(0.97f, 1.17f);
                float x = PoolCenter.x + Mathf.Cos(a) * PoolRadius.x * dist, z = PoolCenter.y + Mathf.Sin(a) * PoolRadius.y * dist;
                if (InCampArea(x, z)) continue;
                float y = FloorHeight(x, z);
                bool near = z < 5f && Mathf.Abs(x) < 16f;

                if (rng.NextDouble() < 0.42)
                {
                    float h = Range(1.0f, 3.6f), r = h * Range(0.12f, 0.17f);
                    AddStalagmite(rocks, x, z, h, r);
                    for (int k = rng.Next(4); k > 0; k--)
                        AddStalagmite(rocks, x + Range(-1f, 1f), z + Range(-1f, 1f), h * Range(0.2f, 0.5f), r * Range(0.35f, 0.6f));
                    if (near) AddBoundWall("Stalagmite Col", new Vector3(x, y + h * 0.5f, z), new Vector3(r * 2.2f, h, r * 2.2f));
                }
                else
                {
                    float size = Range(0.45f, 1.7f);
                    AddRockPile(rocks, new Vector3(x, y, z), size);
                    if (near && size > 0.6f) AddBoundWall("Cave Boulder Col", new Vector3(x, y + size * 0.35f, z), new Vector3(size * 1.5f, size, size * 1.5f));
                }
            }

            // 营地四角和岩壁根部，近看的石头单独摆，不挡路、不挡矿脉。
            (float u, float away, float size)[] corners =
            {
                (0.075f, 1.0f, 0.62f), (0.145f, 0.75f, 0.42f), (0.262f, 1.0f, 0.5f), (0.385f, 0.7f, 0.36f), (0.497f, 0.7f, 0.40f),
                (0.610f, 0.7f, 0.38f), (0.665f, 0.75f, 0.44f), (0.825f, 0.8f, 0.42f), (0.91f, 0.85f, 0.55f),
            };
            foreach (var c in corners)
            {
                Vector3 p = CliffPoint(c.u, 0.05f);
                p += (new Vector3(-1f, 0f, -2f) - Flat(p)).normalized * c.away;
                AddRockPile(rocks, new Vector3(p.x, FloorHeight(p.x, p.z), p.z), c.size);
                if (rng.NextDouble() < 0.6) AddStalagmite(rocks, p.x + Range(-0.7f, 0.7f), p.z + Range(-0.4f, 0.4f), Range(0.35f, 1.0f), Range(0.07f, 0.13f));
                if (c.size > 0.45f) AddBoundWall("Camp Boulder Col", new Vector3(p.x, FloorHeight(p.x, p.z) + c.size * 0.3f, p.z), new Vector3(c.size * 1.5f, c.size, c.size * 1.5f));
            }

            // 碎石：岸线和岩壁根部最多。
            for (int i = 0; i < 620; i++)
            {
                float x, z;
                if (i % 3 == 0)
                {
                    Vector3 p = CliffPoint(Range(0.02f, 0.98f), 0.05f);
                    p += (new Vector3(-1f, 0f, -2f) - Flat(p)).normalized * Range(0.1f, 1.6f);
                    x = p.x;
                    z = p.z;
                }
                else
                {
                    x = Range(-15f, 14f);
                    z = i % 3 == 1 ? Range(-3.6f, -1.2f) : Range(-12f, -1f);
                }
                if (Mathf.Abs(x) < 1.3f && z > -5.6f || InBedArea(x, z)) continue;
                float size = Range(0.025f, 0.085f) * (rng.NextDouble() < 0.1 ? 2.1f : 1f);
                Color c = Color.Lerp(StoneDark, StoneLight, Range(0f, 1f));
                pebbles.AddBoulder(new Vector3(x, FloorHeight(x, z) + size * 0.22f, z), new Vector3(size, size * Range(0.5f, 0.8f), size * Range(0.7f, 1f)), Range(0f, 90f), 5, 8, c * 0.9f, c);
            }

            Overhead(Spawn("Cave Rocks", rocks, caveRock, true));
            Overhead(Spawn("Cave Pebbles", pebbles, caveRock, true));
        }

        void AddStalagmite(MeshBuilder mesh, float x, float z, float height, float radius)
        {
            float y = FloorHeight(x, z);
            mesh.AddDripstone(new Vector3(x, y - 0.12f, z), new Vector3(x + Range(-0.06f, 0.06f) * height, y + height, z + Range(-0.06f, 0.06f) * height),
                radius, Range(0f, 90f), 18, 22, StoneDark, Calcite, 0.28f);
        }

        /// <summary>一块大石加几块滚落在旁边的小石。</summary>
        void AddRockPile(MeshBuilder mesh, Vector3 p, float size)
        {
            Color low = Color.Lerp(StoneDark, StoneLight, Range(0f, 0.45f)), high = Color.Lerp(low, StoneLight, 0.7f);
            mesh.AddBoulder(p + Vector3.up * (size * 0.22f), new Vector3(size, size * Range(0.62f, 0.9f), size * Range(0.75f, 1f)), Range(0f, 90f), 18, 28, low, high);
            for (int k = 1 + rng.Next(4); k > 0; k--)
            {
                float s = size * Range(0.16f, 0.42f), a = Range(0f, Mathf.PI * 2f);
                float x = p.x + Mathf.Cos(a) * size * 1.15f, z = p.z + Mathf.Sin(a) * size * 1.1f;
                mesh.AddBoulder(new Vector3(x, FloorHeight(x, z) + s * 0.25f, z), new Vector3(s, s * 0.7f, s * 0.85f), Range(0f, 90f), 9, 14, low, high);
            }
        }

        /// <summary>钓台、营地和两者之间的通道，不放会挡路的东西。</summary>
        static bool InCampArea(float x, float z) =>
            Mathf.Abs(x) < 4.5f && z < 8f && z > -12f || Mathf.Abs(x + 1f) < 9.5f && z < -2.5f && z > -11.5f;

        /// <summary>睡袋、篝火和坐木占用的地面。</summary>
        static bool InBedArea(float x, float z) => Vector2.Distance(new Vector2(x, z), new Vector2(-2.7f, -7.0f)) < 2.5f;

        // ---- 钙华池 ----

        /// <summary>每个水盆的 xz 和半径，晶簇和植物要避开。</summary>
        readonly List<Vector3> basins = new List<Vector3>();

        bool InTerrace(float x, float z, float margin)
        {
            foreach (Vector3 b in basins)
                if (Vector2.Distance(new Vector2(x, z), new Vector2(b.x, b.y)) < b.z * 1.25f + margin) return true;
            return false;
        }

        /// <summary>西岸岩壁渗出的泉水漫过一级级钙华池，流进湖里。</summary>
        void BuildTerraces()
        {
            var stone = new MeshBuilder(true);
            var pools = new MeshBuilder(true);
            var trickle = new MeshBuilder(true);
            Vector3 wall = CliffPoint(0.045f, 0.06f);
            Vector3 toward = (new Vector3(-6.2f, 0f, -1.2f) - Flat(wall)).normalized;
            Vector3 side = new Vector3(-toward.z, 0f, toward.x);

            (float along, float across, float radius, float height)[] steps =
            {
                (0.15f, 0.0f, 0.72f, 1.10f), (0.95f, -0.45f, 0.70f, 0.78f), (1.05f, 0.65f, 0.62f, 0.66f),
                (1.95f, 0.10f, 0.88f, 0.44f), (2.35f, -1.00f, 0.66f, 0.28f), (3.05f, 0.62f, 0.80f, 0.17f),
            };
            for (int i = 0; i < steps.Length; i++)
            {
                var step = steps[i];
                Vector3 c = Flat(wall) + toward * step.along + side * step.across;
                float ground = FloorHeight(c.x, c.z);
                AddBasin(stone, pools, new Vector3(c.x, ground, c.z), step.radius, step.height, i * 4.1f);
                basins.Add(new Vector3(c.x, c.z, step.radius));
                if (step.radius > 0.6f && step.height > 0.25f)
                    AddBoundWall("Terrace Col", new Vector3(c.x, ground + step.height * 0.5f, c.z), new Vector3(step.radius * 1.7f, step.height, step.radius * 1.7f));
                for (int k = 0; k < 3; k++)
                {
                    float a = Mathf.Atan2(toward.z, toward.x) + Range(-0.8f, 0.8f);
                    AddSheet(trickle, new Vector3(c.x, ground + step.height + 0.01f, c.z) + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (step.radius * 1.03f), Range(0.035f, 0.07f), step.height * 0.75f);
                }
            }
            // 岩缝里的泉眼。
            Vector3 spring = wall + toward * 0.22f;
            spring.y = FloorHeight(wall.x, wall.z) + 2.5f;
            AddSheet(trickle, spring, 0.10f, 1.4f);
            stone.AddDrapery((s, down) => spring + side * (s - 0.5f) + Vector3.up * (0.1f - down), toward, 1.3f, 5f, 30, 14, StoneLight, Calcite);

            Overhead(Spawn("Cave Terraces", stone, WetCalcite(), true));
            if (poolWater != null) Quiet(Spawn("Cave Terrace Pools", pools, poolWater, false));
            if (waterfall != null) SpawnGlow("Cave Terrace Trickle", trickle, waterfall, 1.6f);
        }

        Material wetCalcite;

        Material WetCalcite()
        {
            if (wetCalcite != null) return wetCalcite;
            wetCalcite = new Material(caveRock) { name = "Wet Calcite" };
            wetCalcite.SetFloat("_Moss", 0.12f);
            wetCalcite.SetFloat("_Wetness", 0.95f);
            wetCalcite.SetFloat("_Relief", 0.8f);
            created.Add(wetCalcite);
            return wetCalcite;
        }

        /// <summary>边缘呈花瓣状的浅水盆，外壁挂着流石。</summary>
        void AddBasin(MeshBuilder stone, MeshBuilder pools, Vector3 ground, float radius, float height, float seed)
        {
            const int sides = 64;
            // 半径倍数、高度比例（1 为盆沿，盆底在盆沿以下 9 厘米）。
            (float k, float y)[] profile =
            {
                (1.26f, -0.30f), (1.20f, 0.10f), (1.15f, 0.36f), (1.13f, 0.60f), (1.10f, 0.82f), (1.05f, 0.97f), (1.0f, 1f), (0.95f, 0.98f),
            };
            int start = stone.Vertices.Count;
            var scallop = new float[sides];
            for (int s = 0; s < sides; s++)
            {
                float a = s * Mathf.PI * 2f / sides;
                scallop[s] = 1f + 0.10f * Mathf.Abs(Mathf.Sin(a * 3.5f + seed)) + 0.12f * (CaveShapes.Noise3(Mathf.Cos(a) * 1.6f + seed, 0f, Mathf.Sin(a) * 1.6f) - 0.5f);
            }
            int rows = profile.Length + 3;
            for (int r = 0; r < rows; r++)
            {
                for (int s = 0; s < sides; s++)
                {
                    float a = s * Mathf.PI * 2f / sides;
                    float flute = CaveShapes.Noise3(Mathf.Cos(a) * 9f + seed, r * 0.35f, Mathf.Sin(a) * 9f);
                    bool inside = r >= profile.Length;
                    float k = inside ? 0.88f - (r - profile.Length) * 0.42f : profile[r].k + (r < 5 ? (flute - 0.5f) * 0.16f : 0f);
                    float y = inside ? height - 0.09f + (r == profile.Length ? 0.02f : 0f) : profile[r].y * height;
                    float rr = radius * k * Mathf.Lerp(1f, scallop[s], Mathf.Clamp01(k));
                    Color c = inside ? new Color(0.42f, 0.66f, 0.62f) : Color.Lerp(new Color(0.62f, 0.50f, 0.36f), Calcite * 1.08f, Mathf.Clamp01(profile[r].y * 0.8f + flute * 0.5f));
                    stone.Vertex(ground + new Vector3(Mathf.Cos(a) * rr, y, Mathf.Sin(a) * rr), c, inside ? 0.1f : 0.35f * (1f - Mathf.Clamp01(profile[r].y + 0.2f)));
                }
            }
            stone.StitchRings(start, rows, sides);
            int last = start + (rows - 1) * sides;
            stone.CapRing(last, sides, stone.Vertex(ground + Vector3.up * (height - 0.09f), new Color(0.42f, 0.66f, 0.62f), 0.1f), true);

            int rim = pools.Vertices.Count;
            for (int s = 0; s < sides; s++)
            {
                float a = s * Mathf.PI * 2f / sides;
                pools.Vertex(ground + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (radius * 0.965f * scallop[s]) + Vector3.up * (height - 0.018f), Color.white);
            }
            pools.CapRing(rim, sides, pools.Vertex(ground + Vector3.up * (height - 0.018f), Color.white), true);
        }

        // ---- 晶簇和荧光蘑菇 ----

        void BuildCrystalsAndMushrooms()
        {
            var crystals = new MeshBuilder(true);
            var mushrooms = new MeshBuilder(true);
            var host = new MeshBuilder(true);

            Color[] palette =
            {
                new Color(0.20f, 0.78f, 0.95f), // 冰青
                new Color(0.24f, 0.88f, 0.66f), // 碧绿
                new Color(0.58f, 0.36f, 0.96f), // 幽紫
                new Color(0.95f, 0.55f, 0.78f), // 蔷薇
            };

            for (int i = 0; i < 46; i++)
            {
                float a = Range(0f, Mathf.PI * 2f), dist = Range(0.98f, 1.14f);
                float x = PoolCenter.x + Mathf.Cos(a) * PoolRadius.x * dist, z = PoolCenter.y + Mathf.Sin(a) * PoolRadius.y * dist;
                if (InCampArea(x, z) || InTerrace(x, z, 0.8f)) continue;
                float y = FloorHeight(x, z);
                if (y < -0.4f || y > 5.5f) continue;
                var up = new Vector3(Range(-0.3f, 0.3f), 1f, Range(-0.3f, 0.3f)).normalized;
                float size = Range(0.6f, 1.9f);
                crystals.AddCrystalCluster(new Vector3(x, y, z), up, size, 7 + rng.Next(8), rng, palette[rng.Next(3)]);
                // 营地附近走得到的地方，大晶簇不能让人穿过去。
                if (z < 5f && Mathf.Abs(x) < 16f) AddBoundWall("Cave Crystal Col", new Vector3(x, y + size * 0.4f, z), new Vector3(size * 0.9f, size * 0.9f, size * 0.9f));
            }

            // 几处大晶簇，旁边配有补光。
            (Vector3 at, Vector3 normal, float size, int count, int color)[] heroes =
            {
                (new Vector3(-22.4f, 0.4f, 20.9f), new Vector3(0.55f, 0.75f, -0.5f), 3.6f, 22, 0),
                (new Vector3(21.2f, 0.4f, 19.0f), new Vector3(-0.6f, 0.75f, -0.45f), 3.3f, 20, 2),
                (new Vector3(9.6f, 0f, 0.4f), new Vector3(-0.45f, 0.9f, -0.15f), 1.35f, 18, 1),
                (new Vector3(-19.0f, 0.2f, 60.0f), new Vector3(0.3f, 0.85f, -0.6f), 3.2f, 16, 3),
                (new Vector3(20.5f, 0.2f, 61.5f), new Vector3(-0.3f, 0.85f, -0.6f), 3.4f, 16, 0),
            };
            foreach (var h in heroes)
            {
                Vector3 at = h.at;
                if (at.y == 0f) at.y = FloorHeight(at.x, at.z);
                crystals.AddCrystalCluster(at, h.normal.normalized, h.size, h.count, rng, palette[h.color]);
                host.AddBoulder(at - Vector3.up * (h.size * 0.12f), new Vector3(h.size * 0.55f, h.size * 0.3f, h.size * 0.5f), h.size * 9f, 14, 22, StoneDark, StoneLight);
            }
            // 岩壁上的小晶簇，避开矿脉高度，免得和可开采的矿混淆。
            for (int i = 0; i < 10; i++)
            {
                float u = 0.05f + i * 0.097f + Range(-0.03f, 0.03f), v = Range(0.19f, 0.36f), size = Range(0.35f, 0.75f);
                Vector3 p = CliffPoint(u, v);
                Vector3 inward = (new Vector3(-1f, 0f, -2f) - Flat(p)).normalized;
                // 根部埋深一些，像从岩缝里长出来，而不是贴在壁上。
                crystals.AddCrystalCluster(p - inward * (0.06f + size * 0.12f), (inward + Vector3.up * Range(0f, 0.6f)).normalized, size, 11 + rng.Next(6), rng, palette[rng.Next(4)]);
            }

            // 蘑菇：石缝、岩壁根部、朽木旁，一丛里大小不一。
            Color[] caps = { new Color(0.22f, 0.86f, 0.80f), new Color(0.36f, 0.66f, 1.0f), new Color(0.62f, 0.46f, 0.98f) };
            for (int i = 0; i < 44; i++)
            {
                float x, z;
                if (i % 2 == 0)
                {
                    Vector3 p = CliffPoint(Range(0.03f, 0.97f), 0.05f);
                    p += (new Vector3(-1f, 0f, -2f) - Flat(p)).normalized * Range(0.25f, 1.1f);
                    x = p.x;
                    z = p.z;
                }
                else
                {
                    x = Range(-13f, 12f);
                    z = Range(-11f, -1.6f);
                }
                if (Mathf.Abs(x) < 2.0f && z > -8.5f || InBedArea(x, z) || InTerrace(x, z, 0.25f)) continue;
                float y = FloorHeight(x, z);
                if (y < 0.08f) continue;
                Color color = caps[rng.Next(100) < 66 ? 0 : 1 + rng.Next(2)];
                for (int k = 3 + rng.Next(6); k > 0; k--)
                {
                    float px = x + Range(-0.24f, 0.24f), pz = z + Range(-0.24f, 0.24f), h = Range(0.05f, 0.24f);
                    var lean = new Vector3(px - x, 0f, pz - z) * Range(0.4f, 1.3f);
                    mushrooms.AddMushroom(new Vector3(px, FloorHeight(px, pz) - 0.01f, pz), lean, h, h * Range(0.36f, 0.58f), Range(0f, 9f), color * Range(0.8f, 1.1f));
                }
            }
            // 岩壁上的层架菇。
            for (int i = 0; i < 12; i++)
            {
                float u = Range(0.03f, 0.97f), v = Range(0.075f, 0.15f), size = Range(0.10f, 0.19f);
                Color color = caps[rng.Next(3)];
                // 几层叠着长，越往上越小；让开矿脉。
                for (int k = 0; k < 3; k++)
                {
                    Vector3 p = CliffPoint(Mathf.Clamp01(u + Range(-0.003f, 0.003f)), v + k * 0.0065f);
                    if (OreAnchors.Exists(ore => (ore.Position - p).sqrMagnitude < 0.8f * 0.8f)) continue;
                    Vector3 inward = (new Vector3(-1f, 0f, -2f) - Flat(p)).normalized;
                    mushrooms.AddBracket(p - inward * (size * 0.25f), inward, size * (1f - k * 0.20f) * Range(0.85f, 1.1f), i * 3.1f + k, color * Range(0.85f, 1.05f));
                }
            }

            Overhead(Spawn("Cave Crystal Base", host, caveRock, false));
            Quiet(Spawn("Cave Crystals", crystals, crystalGlow, false));
            Quiet(Spawn("Cave Mushrooms", mushrooms, mushroomGlow != null ? mushroomGlow : crystalGlow, false));
        }

        // ---- 蕨类、藤蔓 ----

        void BuildPlants()
        {
            if (foliage == null) return;
            var plants = new MeshBuilder(true);
            var fresh = new Color(0.34f, 0.56f, 0.22f);
            var deep = new Color(0.20f, 0.40f, 0.20f);

            // 天窗边缘垂下的藤蔓，被天光照亮。
            for (int i = 0; i < 74; i++)
            {
                float a = Range(0f, Mathf.PI * 2f);
                Vector3 root = VaultPoint(a, Range(0.95f, 1f)) + Vector3.up * 0.3f;
                AddVine(plants, root, Range(1.6f, 8.5f), i, Color.Lerp(deep, fresh, Range(0.2f, 1f)), 0.5f);
            }
            // 营地岩壁上的短藤。
            for (int i = 0; i < 16; i++)
            {
                float u = Range(0.03f, 0.97f), v = Range(0.22f, 0.36f);
                Vector3 p = CliffPoint(u, v);
                AddVine(plants, p + (new Vector3(-1f, 0f, -2f) - Flat(p)).normalized * 0.2f, Range(0.7f, 2.4f), 100 + i, Color.Lerp(deep, fresh, Range(0.4f, 0.9f)), 0.20f);
            }
            // 蕨丛：岸边、石头旁、岩壁根部。
            for (int i = 0; i < 40; i++)
            {
                float x, z;
                if (i % 2 == 0)
                {
                    Vector3 p = CliffPoint(Range(0.02f, 0.98f), 0.05f);
                    p += (new Vector3(-1f, 0f, -2f) - Flat(p)).normalized * Range(0.2f, 0.7f);
                    x = p.x;
                    z = p.z;
                }
                else
                {
                    x = Range(-15f, 14f);
                    z = Range(-3.8f, -1.6f);
                }
                if (Mathf.Abs(x) < 2.2f && z > -7f || InBedArea(x, z) || InTerrace(x, z, 0.3f)) continue;
                float y = FloorHeight(x, z);
                if (y < 0.06f) continue;
                int fronds = 6 + rng.Next(5);
                float size = Range(0.32f, 0.72f);
                for (int k = 0; k < fronds; k++)
                    plants.AddFern(new Vector3(x, y - 0.01f, z), k * 360f / fronds + Range(-16f, 16f), size * Range(0.75f, 1.1f), i * 3.1f + k, Color.Lerp(deep, fresh, Range(0f, 0.7f)));
            }
            Quiet(Spawn("Cave Plants", plants, foliage, false));
        }

        void AddVine(MeshBuilder mesh, Vector3 root, float length, float seed, Color color, float leaf)
        {
            const float step = 0.24f;
            int knots = Mathf.Max(3, Mathf.CeilToInt(length / step));
            Vector3 last = root;
            for (int i = 1; i <= knots; i++)
            {
                float t = i / (float)knots;
                Vector3 p = root + new Vector3((CaveShapes.Noise3(seed, t * length * 0.5f, 0f) - 0.5f) * 0.8f, -length * t, (CaveShapes.Noise3(seed, t * length * 0.5f, 5f) - 0.5f) * 0.8f);
                Vector3 across = Quaternion.Euler(0f, seed * 40f + i * 137f, 0f) * Vector3.right;
                Color c = color * (0.8f + 0.4f * CaveShapes.Noise3(seed, i, 9f));
                mesh.AddColoredBlade(last, p, across * 0.012f, new Color(0.20f, 0.18f, 0.10f), new Color(0.24f, 0.26f, 0.12f), t * 0.25f, t * 0.25f);
                for (int side = -1; side <= 1; side += 2)
                {
                    float size = leaf * (0.35f + 0.65f * (1f - t)) * (0.6f + 0.6f * CaveShapes.Noise3(seed, i * 1.7f, side));
                    Vector3 tip = p + (across * side + Vector3.down * 0.7f).normalized * size;
                    mesh.AddColoredBlade(p, tip, Vector3.Cross(across, Vector3.down) * (size * 0.24f), c * 0.6f, c, t * 0.25f, t * 0.30f);
                }
                last = p;
            }
        }

        // ---- 荧光虫丝 ----

        /// <summary>洞顶和岩檐下的荧光小虫垂着沾满黏液的细丝，像一片低垂的星空。</summary>
        void BuildGlowworms()
        {
            var silk = new MeshBuilder(true);
            var thread = new Color(0.10f, 0.26f, 0.34f);
            var bead = new Color(0.30f, 0.80f, 1.0f);
            for (int patch = 0; patch < 30; patch++)
            {
                bool low = patch % 3 == 0;
                float a = Range(0f, Mathf.PI * 2f), t = Range(0.40f, 0.86f), u = Range(0.05f, 0.95f), v = Range(0.26f, 0.42f);
                for (int i = 0; i < 26; i++)
                {
                    Vector3 root;
                    if (low)
                    {
                        root = CliffPoint(Mathf.Clamp01(u + Range(-0.045f, 0.045f)), v + Range(-0.03f, 0.03f));
                        root += (new Vector3(-1f, 0f, -2f) - Flat(root)).normalized * Range(0.05f, 0.35f);
                    }
                    else root = VaultPoint(a + Range(-0.10f, 0.10f), Mathf.Min(0.99f, t + Range(-0.05f, 0.05f)));
                    float length = Range(0.12f, low ? 0.5f : 1.3f), size = low ? 0.007f : 0.028f;
                    for (int cross = 0; cross < 2; cross++)
                        silk.AddColoredBlade(root + Vector3.up * 0.05f, root + Vector3.down * length, (cross == 0 ? Vector3.right : Vector3.forward) * (size * 0.16f), thread, thread, 0f, 0f);
                    for (int k = 0; k < 4; k++)
                        silk.AddCrystal(root + Vector3.down * (length * (0.12f + k * 0.28f)), Vector3.down, size * 2.6f, size * (k == 0 ? 1.4f : 0.75f), i + k, bead, bead * (k == 0 ? 1.4f : 0.9f));
                }
            }
            Quiet(Spawn("Cave Glowworms", silk, mushroomGlow != null ? mushroomGlow : crystalGlow, false));
        }

        // ---- 动态部分 ----

        void BuildAtmosphere()
        {
            var air = gameObject.AddComponent<CaveAtmosphere>();
            air.cave = this;
            air.dripTips = dripTips;
            air.dropMaterial = poolWater;
            air.dustMaterial = dust;
            air.batMaterial = campProp;
            air.fire = fireCenter;
            air.opening = new Vector3(PoolCenter.x + 2.5f, VaultHeight - 0.8f, PoolCenter.y + 4.5f);
            air.openingSize = new Vector2(VaultRadius.x * 0.294f, VaultRadius.y * 0.294f);
            air.pool = new Vector4(PoolCenter.x, PoolCenter.y, PoolRadius.x, PoolRadius.y);

            // 光束：从天窗的不同位置往下，粗细不一，由着色器对准太阳方向。
            if (lightBeam != null)
            {
                var beams = new MeshBuilder(true);
                for (int i = 0; i < 15; i++)
                {
                    float a = i * 2.399f, away = Mathf.Sqrt(i / 15f) * 0.86f;
                    Vector3 from = air.opening + new Vector3(Mathf.Cos(a) * air.openingSize.x * away, 0f, Mathf.Sin(a) * air.openingSize.y * away);
                    AddSheet(beams, from, Range(1.0f, 4.2f), 60f);
                }
                SpawnGlow("Cave Light Beams", beams, lightBeam, 90f);
            }
            // 天窗后缘落进湖里的细瀑布。
            if (waterfall != null)
            {
                var falls = new MeshBuilder(true);
                Vector3 lip = VaultPoint(2.35f, 1f);
                for (int i = 0; i < 5; i++)
                {
                    var from = new Vector3(lip.x + Range(-0.7f, 0.7f) + 0.6f, lip.y + Range(-0.4f, 0.4f), lip.z + Range(-0.5f, 0.3f));
                    AddSheet(falls, from, Range(0.45f, 1.1f), from.y);
                }
                SpawnGlow("Cave Waterfall", falls, waterfall, 30f);
                air.splash = new Vector3(lip.x + 0.6f, 0f, lip.z);
            }
            air.Build();
        }

        /// <summary>一片由着色器展开并始终朝向镜头的薄片。</summary>
        void AddSheet(MeshBuilder mesh, Vector3 root, float halfWidth, float length)
        {
            int start = mesh.Vertices.Count;
            var data = new Color(Range(0f, 1f), halfWidth, length, 1f);
            for (int i = 0; i < 4; i++)
            {
                mesh.Vertices.Add(root);
                mesh.Uvs.Add(new Vector2(i % 2 * 2 - 1, i / 2));
                mesh.Colors.Add(data);
            }
            mesh.AddTriangle(start, start + 2, start + 3);
            mesh.AddTriangle(start, start + 3, start + 1);
        }

        GameObject SpawnGlow(string label, MeshBuilder mesh, Material material, float reach)
        {
            GameObject go = Spawn(label, mesh, material, false);
            // 顶点都缩在根部，真实范围由着色器展开，包围盒要自己放大，否则会被提前剔除。
            Mesh shape = go.GetComponent<MeshFilter>().sharedMesh;
            Bounds bounds = shape.bounds;
            bounds.Expand(reach * 2f);
            shape.bounds = bounds;
            go.GetComponent<MeshRenderer>().receiveShadows = false;
            Overhead(go);
            return go;
        }

        static void Quiet(GameObject go)
        {
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            Overhead(go);
        }
    }
}
