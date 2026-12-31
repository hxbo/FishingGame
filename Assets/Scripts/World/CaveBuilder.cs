using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fishing.World
{
    public struct OreVeinAnchor
    {
        public Vector3 Position;
        public Vector3 Normal;
        /// <summary>在岩壁曲面上的参数坐标。</summary>
        public Vector2 Wall;
    }

    /// <summary>
    /// 幽谷岩洞：程序化生成地下水潭、拱顶和天窗、四周岩壁、木石钓台和灯光。
    /// 钟乳石、晶簇、植物等点缀见 CaveBuilder.Decor.cs，营地和睡袋见 CaveBuilder.Camp.cs，
    /// 会动的部分（火苗、光束、滴水、蝙蝠）由 CaveAtmosphere 驱动。
    /// 障碍物都带碰撞体；拱顶和装饰放在 Ignore Raycast 层，不影响抛竿判定。
    /// </summary>
    public sealed partial class CaveBuilder : MonoBehaviour
    {
        public const float JettyHeight = 0.55f;
        public const float JettyEnd = 5.4f;

        static readonly Vector2 PoolCenter = new Vector2(0f, 36f);
        static readonly Vector2 PoolRadius = new Vector2(48f, 38f);

        public Material caveRock;
        public Material wood;
        public Material bark;
        public Material rock;
        public Material metal;
        public Material rope;
        public Material water;
        public Material crystalGlow;
        public Material mushroomGlow;
        public Material warmGlow;
        public Material sleepingBagMat;
        public Material bedLinen;
        public Material campMat;
        /// <summary>木头、皮革等没有织纹的营地用品，颜色取自顶点。</summary>
        public Material campProp;
        public Material foliage;
        public Material poolWater;
        public Material flame;
        /// <summary>点亮的马灯玻璃罩。</summary>
        public Material lampGlass;
        public Material lightBeam;
        public Material waterfall;
        /// <summary>柔和光点，用于浮尘、火星和水雾。</summary>
        public Material dust;
        public WaterSurface waterSurface;

        public Light CampFireLight { get; private set; }
        public Light JettyLanternLight { get; private set; }
        public Light SkylightFill { get; private set; }
        public Material WarmGlowInstance { get; private set; }
        public Transform SleepingBag { get; private set; }
        public Vector3 WakePosition { get; private set; }
        public Quaternion WakeRotation { get; private set; }
        public Vector3 SpawnPosition => new Vector3(0f, JettyHeight + 0.05f, 3.6f);
        public Quaternion SpawnRotation => Quaternion.identity;
        /// <summary>岩洞可行走岩壁上的可采矿脉挂点（由 CaveMining 生成与睡醒刷新）。</summary>
        public List<OreVeinAnchor> OreAnchors { get; } = new List<OreVeinAnchor>();

        readonly List<Object> created = new List<Object>();
        System.Random rng;
        bool built;

        public void EnsureBuilt()
        {
            if (built) return;
            built = true;
            rng = new System.Random(20261226);

            if (warmGlow != null)
            {
                WarmGlowInstance = new Material(warmGlow);
                created.Add(WarmGlowInstance);
            }

            BuildFloor();
            BuildWater();
            BuildVaultAndSkylights();
            BuildJetty();
            BuildMiningWallOutcrops();
            BuildDripstones();
            BuildShoreRocks();
            BuildTerraces();
            BuildCrystalsAndMushrooms();
            BuildPlants();
            BuildGlowworms();
            BuildCampsiteAndSleepingBag();
            BuildJettyClutter();
            BuildAmbientCavernLights();
            BuildAtmosphere();
        }

        void OnDestroy()
        {
            foreach (var obj in created)
                if (obj != null) Destroy(obj);
        }

        // ---- 溶洞地形函数 ----

        public static float PoolDistance(float x, float z)
        {
            float dx = (x - PoolCenter.x) / PoolRadius.x;
            float dz = (z - PoolCenter.y) / PoolRadius.y;
            float a = Mathf.Atan2(dz, dx);
            // 营地与钓台所在的南岸（-90 度）保留平整宽阔石台。
            float campMask = Mathf.Clamp01(Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, -90f)) / 42f);
            float wobble = (Mathf.Sin(a * 3f + 1.2f) * 0.08f + Mathf.Sin(a * 6f - 0.5f) * 0.04f) * campMask;
            return Mathf.Sqrt(dx * dx + dz * dz) + wobble;
        }

        public static float FloorHeight(float x, float z)
        {
            float d = PoolDistance(x, z);
            float micro = (Noise(x * 0.14f, z * 0.14f) - 0.5f) * 0.36f;
            // 营地平石台（x ∈ [-11, 9], z ∈ [-13, -1]）保持舒适缓坡，便于走动且不穿模。
            float campFlat = Mathf.Clamp01(1f - new Vector2((x + 1.5f) / 11f, (z + 7f) / 7f).magnitude);
            if (d < 1f) return -8.5f * Mathf.Pow(1f - d, 0.9f) + micro * (1f - d);

            float away = d - 1f;
            float shelf = 0.68f * (1f - Mathf.Exp(-away * 10f));
            float outerRise = CaveShapes.Smooth(0.18f, 0.72f, away) * (6.5f + 4.5f * Noise(x * 0.05f, z * 0.05f));
            float h = shelf + outerRise * (1f - campFlat * 0.85f) + micro * (1f - campFlat * 0.7f);
            return h;
        }

        static float Noise(float x, float y) => Mathf.PerlinNoise(x + 600f, y + 600f);

        /// <summary>地面网格：营地一带约 0.2 米一格，越远越稀。</summary>
        void BuildFloor()
        {
            const int cells = 230;
            var builder = new MeshBuilder(true);

            var deepStone = new Color(0.13f, 0.19f, 0.21f);
            var gravel = new Color(0.40f, 0.38f, 0.34f);
            var limestone = new Color(0.50f, 0.46f, 0.40f);
            var clay = new Color(0.44f, 0.35f, 0.26f);

            for (int j = 0; j <= cells; j++)
            {
                float z = Spread(j / (float)cells, -5f, 40f, 121f);
                for (int i = 0; i <= cells; i++)
                {
                    float x = Spread(i / (float)cells, -1f, 80f, 82f);
                    float y = FloorHeight(x, z);
                    Color col = Color.Lerp(deepStone, gravel, Mathf.InverseLerp(-2.5f, 0.05f, y));
                    col = Color.Lerp(col, limestone, CaveShapes.Smooth(0.15f, 0.6f, y + (Noise(x * 0.7f, z * 0.7f) - 0.5f) * 0.4f));
                    col = Color.Lerp(col, clay, CaveShapes.Smooth(0.52f, 0.78f, Noise(x * 0.23f + 3f, z * 0.23f + 9f)) * 0.55f);
                    col *= 0.84f + 0.32f * Noise(x * 1.1f, z * 1.1f);
                    // 贴近岩壁根部的地面照不到光。
                    float wall = new Vector2((x + 1f) / 11.4f, (z + 2f) / 10.6f).magnitude;
                    float shade = z < 0f ? CaveShapes.Smooth(0.84f, 1.06f, wall) * 0.6f : 0f;
                    builder.Vertex(new Vector3(x, y, z), col, shade);
                }
            }
            builder.AddGridTriangles(cells, cells);

            var go = Spawn("Cave Floor", builder, caveRock, false);
            go.AddComponent<MeshCollider>().sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
        }

        /// <summary>把 0–1 映射到坐标，center 附近密、两端稀。</summary>
        static float Spread(float t, float center, float before, float after)
        {
            float s = t * 2f - 1f;
            float reach = Mathf.Abs(s) * 0.24f + Mathf.Abs(s * s * s) * 0.76f;
            return center + (s < 0f ? -before : after) * reach;
        }

        void BuildWater()
        {
            const int cells = 180;
            const float size = 136f;
            var builder = new MeshBuilder();
            for (int j = 0; j <= cells; j++)
            {
                for (int i = 0; i <= cells; i++)
                {
                    builder.Vertices.Add(new Vector3(
                        (i / (float)cells - 0.5f) * size, 0f, PoolCenter.y + (j / (float)cells - 0.5f) * size));
                    builder.Uvs.Add(new Vector2(i / (float)cells, j / (float)cells));
                }
            }
            builder.AddGridTriangles(cells, cells);
            var go = Spawn("Cave Water", builder, water, false);
            go.layer = 4; // Water layer，避免反射探针重复反射水面
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>
        /// 拱顶内壁上的一点。a 为水平方位角；t 从 0（水面以下的岩脚）到 1（天窗边缘）。
        /// 钟乳石、藤蔓和光束都按它定位，不会悬空。
        /// </summary>
        static Vector3 VaultPoint(float a, float t)
        {
            float phi = t * (Mathf.PI * 0.405f);
            float horiz = Mathf.Cos(phi), vert = Mathf.Sin(phi);
            float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
            float n1 = Noise(ca * 2.2f + t * 2.4f, sa * 2.2f + t * 2.4f);
            float n2 = Noise(ca * 5.5f + 13f, sa * 5.5f + t * 4.5f);
            float rim = 1f + (Mathf.Sin(a * 3f + 0.6f) * 0.12f + Mathf.Sin(a * 5f - 0.8f) * 0.06f) * t;
            float reach = (0.88f + 0.20f * n1 + 0.08f * n2) * rim * horiz;
            float x = PoolCenter.x + t * 2.5f + ca * VaultRadius.x * reach;
            float z = PoolCenter.y + t * 4.5f + sa * VaultRadius.y * reach;
            float y = -3.5f + (VaultHeight + 3.5f) * Mathf.Pow(vert, 0.68f) + (n1 - 0.5f) * 2.6f * horiz;

            // 大块断裂面、小块碎岩，以及横向层理形成的岩檐。
            var p = new Vector3(x, y, z);
            float crag = CaveShapes.Crag(p * 0.105f) * 5.2f + CaveShapes.Crag(p * 0.37f) * 1.3f;
            float ledge = Mathf.Repeat(y * 0.42f + CaveShapes.Noise3(p * 0.09f) * 2.2f, 1f);
            crag += (1f - ledge) * (1f - ledge) * 0.9f * horiz;
            Vector3 inward = new Vector3(-ca * horiz, -vert * 0.75f, -sa * horiz).normalized;
            return p + inward * (crag * Mathf.Lerp(1f, 0.45f, t));
        }

        static readonly Vector2 VaultRadius = new Vector2(62f, 56f);
        const float VaultHeight = 23f;

        /// <summary>某处正上方的洞顶高度（近似）。</summary>
        static float CeilingHeight(float x, float z)
        {
            float t = 0.7f, a = 0f;
            for (int k = 0; k < 3; k++)
            {
                float dx = (x - PoolCenter.x - t * 2.5f) / VaultRadius.x, dz = (z - PoolCenter.y - t * 4.5f) / VaultRadius.y;
                a = Mathf.Atan2(dz, dx);
                t = Mathf.Clamp(Mathf.Acos(Mathf.Clamp(new Vector2(dx, dz).magnitude / 0.98f, 0f, 1f)) / (Mathf.PI * 0.405f), 0.05f, 1f);
            }
            return VaultPoint(a, t).y;
        }

        /// <summary>
        /// 拱顶和四壁。洞壁双面投影，阳光只能从天窗照进来。
        /// 整体放在 Ignore Raycast 层，避免阻挡抛竿落水射线。
        /// </summary>
        void BuildVaultAndSkylights()
        {
            const int rows = 92, lip = 7, segs = 260;
            var builder = new MeshBuilder(true);
            var foot = new Color(0.27f, 0.31f, 0.33f);
            var middle = new Color(0.47f, 0.43f, 0.37f);
            var roof = new Color(0.34f, 0.37f, 0.40f);
            var rimColor = new Color(0.55f, 0.51f, 0.43f);
            var soil = new Color(0.30f, 0.24f, 0.17f);

            for (int r = 0; r <= rows + lip; r++)
            {
                float t = Mathf.Min(1f, r / (float)rows);
                float over = Mathf.Max(0f, (r - rows) / (float)lip);
                for (int s = 0; s < segs; s++)
                {
                    float a = s * Mathf.PI * 2f / segs;
                    Vector3 p = VaultPoint(a, t);
                    if (over > 0f)
                    {
                        // 天窗边缘往上翻，露出地表土层的厚度。
                        var outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                        p += Vector3.up * (over * 4.2f) + outward * (over * over * 3.4f + CaveShapes.Crag(p * 0.5f + Vector3.up * over * 2f) * 0.9f * over);
                    }
                    float n = CaveShapes.Noise3(p * 0.21f), fine = CaveShapes.Noise3(p * 0.9f);
                    Color c = Color.Lerp(foot, middle, CaveShapes.Smooth(0.05f, 0.45f, t));
                    c = Color.Lerp(c, roof, CaveShapes.Smooth(0.50f, 0.82f, t));
                    c = Color.Lerp(c, rimColor, CaveShapes.Smooth(0.86f, 1.0f, t));
                    c = Color.Lerp(c, new Color(0.52f, 0.36f, 0.24f), CaveShapes.Smooth(0.58f, 0.80f, n) * 0.5f);
                    c = Color.Lerp(c, soil, over * 0.8f) * (0.78f + 0.44f * fine);
                    float hollow = Mathf.Clamp01(-CaveShapes.Crag(p * 0.37f) * 1.6f);
                    builder.Vertex(p, c, hollow * 0.55f);
                }
            }
            builder.StitchRings(0, rows + lip + 1, segs, true);

            var go = Spawn("Cave Vault", builder, caveRock, true);
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.TwoSided;
            go.layer = LayerMask.NameToLayer("Ignore Raycast");

            // 营地石台外围的防穿墙隐形岩壁碰撞盒（把玩家稳稳限制在干爽石台和钓台内）
            AddBoundWall("Cave Back Wall", new Vector3(-1f, 2f, -13.5f), new Vector3(28f, 6f, 1.2f));
            AddBoundWall("Cave Left Wall", new Vector3(-12.5f, 2f, -6f), new Vector3(1.2f, 6f, 18f));
            AddBoundWall("Cave Right Wall", new Vector3(10.5f, 2f, -6f), new Vector3(1.2f, 6f, 18f));
        }

        // ---- 溶洞木石钓台 ----

        void BuildJetty()
        {
            var woodMesh = new MeshBuilder();
            var ropeMesh = new MeshBuilder();
            var metalMesh = new MeshBuilder();
            var postMesh = new MeshBuilder(true);
            var ironMesh = new MeshBuilder(true);
            var glassMesh = new MeshBuilder(true);
            Vector3 lampPos = Vector3.zero;

            const float width = 2.4f, start = -5.4f, plank = 0.22f;
            for (float z = start; z < JettyEnd; z += plank)
            {
                var tilt = Quaternion.Euler(0f, Range(-0.5f, 0.5f), Range(-0.35f, 0.35f));
                woodMesh.AddBox(new Vector3(Range(-0.02f, 0.02f), JettyHeight - 0.03f, z + plank * 0.5f),
                    new Vector3(width + Range(-0.04f, 0.05f), 0.055f, plank - 0.016f), tilt);
            }

            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * (width * 0.5f - 0.12f);
                woodMesh.AddBox(new Vector3(x, JettyHeight - 0.13f, (start + JettyEnd) * 0.5f),
                    new Vector3(0.11f, 0.16f, JettyEnd - start), Quaternion.identity);

                for (float z = start + 0.5f; z <= JettyEnd; z += 2.4f)
                {
                    float px = x + side * 0.15f;
                    bool isLantern = side < 0 && z > JettyEnd - 1.3f;
                    AddPost(postMesh, new Vector3(px, -3.5f, z), isLantern ? JettyHeight + 1.52f : JettyHeight + 0.34f, 0.080f, z * 3.7f + side * 11f);
                    // 灯臂直接装在这根柱子上，位置取自柱子本身，不会再和柱子错开。
                    if (isLantern) lampPos = AddLanternArm(postMesh, ironMesh, glassMesh, new Vector3(px, JettyHeight, z));
                    if (!isLantern && z > -1f)
                    {
                        for (int k = 0; k < 2; k++)
                            ropeMesh.AddRing(new Vector3(px, JettyHeight + 0.16f + k * 0.032f, z), 0.082f, 0.014f, 12);
                    }
                }
            }

            var lGo = new GameObject("Cave Jetty Light");
            lGo.transform.SetParent(transform, false);
            // 光源放在灯罩里会把灯柱和灯架照得一片死白，所以往湖面方向挪开一些。
            lGo.transform.position = lampPos + new Vector3(0.22f, 0.10f, 0.40f);
            JettyLanternLight = lGo.AddComponent<Light>();
            JettyLanternLight.type = LightType.Point;
            JettyLanternLight.color = new Color(1f, 0.74f, 0.40f);
            JettyLanternLight.range = 16f;
            JettyLanternLight.intensity = 3.2f;
            JettyLanternLight.shadows = LightShadows.None;

            // 钓台右侧鱼桶（带实体碰撞防穿模）
            var bucketPos = new Vector3(0.84f, JettyHeight, 3.2f);
            AddPail(metalMesh, ropeMesh, bucketPos);
            AddBoundWall("Cave Bucket Col", bucketPos + Vector3.up * 0.17f, new Vector3(0.36f, 0.36f, 0.36f));

            Spawn("Cave Jetty", woodMesh, wood, true);
            Spawn("Cave Jetty Ropes", ropeMesh, rope != null ? rope : wood, false);
            Spawn("Cave Jetty Metal", metalMesh, metal != null ? metal : rock, true);
            Spawn("Cave Jetty Posts", postMesh, campProp, true);
            Spawn("Cave Lantern Iron", ironMesh, metal != null ? metal : rock, true);
            Spawn("Cave Lantern Glass", glassMesh, lampGlass != null ? lampGlass : WarmGlowInstance, false);

            // 平整步行碰撞体与两侧防落水护栏
            var walk = new GameObject("Cave Jetty Collider");
            walk.transform.SetParent(transform, false);
            var box = walk.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, JettyHeight - 0.15f, (start + JettyEnd) * 0.5f);
            box.size = new Vector3(width, 0.3f, JettyEnd - start);

            AddBoundWall("Jetty Front Wall", new Vector3(0f, 1.5f, JettyEnd + 0.1f), new Vector3(width + 0.4f, 2.4f, 0.2f));
            for (int side = -1; side <= 1; side += 2)
                AddBoundWall("Jetty Side Wall", new Vector3(side * (width * 0.5f + 0.12f), 1.5f, 1.4f), new Vector3(0.24f, 2.4f, 8.2f));
        }

        /// <summary>
        /// 围绕营地西、南、东三侧建造连续起伏、平滑着色的喀斯特石灰岩崖壁（带精确 MeshCollider），
        /// 自地面无缝延伸至溶洞拱顶（高 19m 无断边），并在岩壁自然高度（0.75~1.45m）生成 16 处矿脉挂点。
        /// </summary>
        void BuildMiningWallOutcrops()
        {
            OreAnchors.Clear();
            var wall = new MeshBuilder(true);
            var solid = new MeshBuilder();
            AddCliff(wall, 300, 110, true);
            // 碰撞用较稀的网格，形状出自同一函数，与外观吻合。
            AddCliff(solid, 150, 44, false);

            var cliffGo = Spawn("Cave Natural Cliff Wall", wall, caveRock, true);
            cliffGo.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.TwoSided;
            Mesh solidMesh = solid.ToMesh("Cave Cliff Collision");
            created.Add(solidMesh);
            cliffGo.AddComponent<MeshCollider>().sharedMesh = solidMesh;

            // 在连续岩壁腰胸高度（距地面约 0.75~1.48m）的自然凹凸岩面布置 16 处矿脉候选点
            (float u, float h)[] wallSpots =
            {
                (0.11f, 0.92f), (0.17f, 1.32f), (0.23f, 0.80f), (0.29f, 1.18f),
                (0.35f, 0.96f), (0.41f, 1.38f), (0.47f, 0.88f), (0.52f, 1.24f),
                (0.58f, 0.82f), (0.64f, 1.30f), (0.69f, 1.02f), (0.75f, 1.40f),
                (0.80f, 0.86f), (0.85f, 1.22f), (0.89f, 0.94f), (0.43f, 0.80f),
            };

            foreach (var spot in wallSpots)
            {
                // 按实际地面以上高度换算 v（总高约 20m，底部埋入地面下 0.7m）
                float v = Mathf.Clamp((spot.h + 0.70f) / 20.5f, 0.05f, 0.14f);
                Vector3 pos = CliffPoint(spot.u, v);
                Vector3 du = CliffPoint(Mathf.Min(1f, spot.u + 0.008f), v) - CliffPoint(Mathf.Max(0f, spot.u - 0.008f), v);
                Vector3 dv = CliffPoint(spot.u, Mathf.Min(1f, v + 0.01f)) - CliffPoint(spot.u, Mathf.Max(0f, v - 0.01f));
                Vector3 n = Vector3.Cross(dv, du).normalized;
                Vector3 toCamp = new Vector3(-1f - pos.x, 0f, -4f - pos.z).normalized;
                if (Vector3.Dot(n, toCamp) < 0f) n = -n;
                // 紧贴岩壁表面略微内嵌，让晶簇仿佛直接从石壁岩缝长出，绝不悬空
                OreAnchors.Add(new OreVeinAnchor { Position = pos - n * 0.02f, Normal = n, Wall = new Vector2(spot.u, v) });
            }
        }

        void AddCliff(MeshBuilder wall, int segs, int rows, bool paint)
        {
            for (int r = 0; r <= rows; r++)
            {
                // 视线高度附近加密。
                float v = Mathf.Pow(r / (float)rows, 1.55f);
                for (int s = 0; s <= segs; s++)
                {
                    Vector3 p = CliffPoint(s / (float)segs, v);
                    if (!paint)
                    {
                        wall.Vertex(p, Color.white);
                        continue;
                    }
                    Color c = CliffColor(p, v, out float shade);
                    wall.Vertex(p, c, shade);
                }
            }
            wall.StitchGrid(0, segs, rows, true);
        }

        static Color CliffColor(Vector3 p, float v, out float shade)
        {
            var damp = new Color(0.30f, 0.33f, 0.34f);
            var limestone = new Color(0.50f, 0.46f, 0.40f);
            var warm = new Color(0.55f, 0.41f, 0.28f);
            var upper = new Color(0.33f, 0.36f, 0.39f);
            Color c = Color.Lerp(damp, limestone, CaveShapes.Smooth(0.02f, 0.10f, v));
            // 横向层理带着铁锈色。
            float strata = CaveShapes.Noise3(p.x * 0.12f, p.y * 1.35f, p.z * 0.12f);
            c = Color.Lerp(c, warm, CaveShapes.Smooth(0.52f, 0.78f, strata) * 0.6f);
            c = Color.Lerp(c, upper, CaveShapes.Smooth(0.40f, 0.85f, v));
            c *= 0.80f + 0.40f * CaveShapes.Noise3(p * 0.8f);
            float hollow = Mathf.Clamp01(-CaveShapes.Crag(p * 0.45f) * 1.5f) * 0.5f;
            shade = Mathf.Clamp01(hollow + 0.55f * Mathf.Exp(-Mathf.Max(0f, v - 0.034f) * 55f));
            return c;
        }

        /// <summary>
        /// 矿脉所在的晶洞：贴着岩壁曲面隆起一圈崩裂的石缘，中间凹陷。边缘与岩壁同色并埋进去，看不出接缝。
        /// 坐标相对于挂点，+Z 朝洞内。
        /// </summary>
        public Mesh BuildVeinRock(OreVeinAnchor anchor)
        {
            const int rings = 18, sides = 40;
            const float e = 0.002f;
            float u = anchor.Wall.x, v = anchor.Wall.y;
            Quaternion toLocal = Quaternion.Inverse(Quaternion.LookRotation(anchor.Normal, Vector3.up));
            Vector3 pu = toLocal * (CliffPoint(u + e, v) - CliffPoint(u - e, v)) / (2f * e);
            Vector3 pv = toLocal * (CliffPoint(u, v + e) - CliffPoint(u, v - e)) / (2f * e);
            float det = pu.x * pv.y - pv.x * pu.y;
            var fresh = new Color(0.62f, 0.57f, 0.49f);
            var deep = new Color(0.20f, 0.18f, 0.17f);

            var b = new MeshBuilder(true);
            for (int r = 0; r <= rings; r++)
            {
                float t = r / (float)rings;
                for (int s = 0; s < sides; s++)
                {
                    float a = s * Mathf.PI * 2f / sides;
                    var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                    float reach = 0.25f + 0.13f * CaveShapes.Noise3(d * 1.4f + anchor.Position);
                    float x = d.x * reach * t, y = d.y * reach * t * 0.9f;
                    float su = u + (x * pv.y - y * pv.x) / det, sv = v + (y * pu.x - x * pu.y) / det;
                    Vector3 world = CliffPoint(su, sv);
                    float rim = CaveShapes.Smooth(0.98f, 0.66f, t) * CaveShapes.Smooth(0.34f, 0.62f, t);
                    float inside = CaveShapes.Smooth(0.60f, 0.36f, t);
                    float chip = CaveShapes.Crag(world * 7f) * 0.050f + CaveShapes.Crag(world * 17f) * 0.022f;
                    float lift = -0.03f * CaveShapes.Smooth(0.86f, 1f, t) + rim * (0.062f + chip) + inside * (0.022f + chip * 0.35f);
                    Color c = CliffColor(world, sv, out float shade);
                    c = Color.Lerp(c, fresh, rim * 0.45f * CaveShapes.Smooth(0.35f, 0.65f, CaveShapes.Noise3(world * 9f)));
                    c = Color.Lerp(c, deep, inside * 0.8f);
                    b.Vertex(toLocal * (world - anchor.Position) + Vector3.forward * lift, c, Mathf.Clamp01(shade + inside * 0.45f));
                }
            }
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < sides; s++)
                {
                    int n = (s + 1) % sides, i0 = r * sides + s, i1 = r * sides + n;
                    b.AddTriangle(i0, i0 + sides, i1 + sides);
                    b.AddTriangle(i0, i1 + sides, i1);
                }
            return b.ToMesh("Ore Vein Rock");
        }

        /// <summary>营地三面岩壁：u ∈ [0,1] 从西岸绕过营地后方至东岸，v ∈ [0,1] 自地面升至约 20 米并入拱顶。</summary>
        static Vector3 CliffPoint(float u, float v)
        {
            float angle = Mathf.Lerp(166f, 374f, u) * Mathf.Deg2Rad;
            float ca = Mathf.Cos(angle), sa = Mathf.Sin(angle);

            float rib = Mathf.Sin(u * 21f + 0.7f) * 0.62f + Mathf.Sin(u * 43f - 1.3f) * 0.28f;
            float strata = Mathf.Sin(v * 34f + u * 5f) * 0.16f;
            // 高处向外敞开并入拱顶；两端靠近湖面处外展，融入岸壁。
            float topSweep = CaveShapes.Smooth(0.32f, 1.0f, v) * 8.5f;
            float ends = 1f - CaveShapes.Smooth(0.0f, 0.10f, u) * (1f - CaveShapes.Smooth(0.90f, 1.0f, u));

            var rough = new Vector3(ca * 11.4f, v * 20.5f, sa * 10.6f);
            float crag = CaveShapes.Crag(rough * 0.23f) * 2.1f + CaveShapes.Crag(rough * 0.85f) * 0.55f;
            float ledge = Mathf.Repeat(rough.y * 0.55f + CaveShapes.Noise3(rough * 0.3f) * 1.8f, 1f);
            crag += (1f - ledge) * (1f - ledge) * 0.28f;

            float spread = rib + strata + topSweep + ends * 4.5f - crag;
            float x = -1.0f + ca * (11.7f + spread);
            float z = -2.0f + sa * (10.9f + spread * 0.92f);
            return new Vector3(x, FloorHeight(x, z) - 0.70f + v * 20.5f, z);
        }

        void BuildAmbientCavernLights()
        {
            // 天窗倾泻的柔和顶光（随昼夜明暗与冷暖变化），照亮拱顶钟乳石、石柱和地下湖面。
            var skyGo = new GameObject("Cavern Skylight Fill");
            skyGo.transform.SetParent(transform, false);
            skyGo.transform.position = new Vector3(2.5f, 15.5f, 38f);
            SkylightFill = skyGo.AddComponent<Light>();
            SkylightFill.type = LightType.Point;
            SkylightFill.color = new Color(0.66f, 0.84f, 0.96f);
            SkylightFill.range = 75f;
            SkylightFill.intensity = 18f;
            SkylightFill.shadows = LightShadows.None;

            // 冷色补光放在大晶簇旁边，看起来像晶簇发出的光。
            (Vector3 at, Color color, float range, float intensity)[] fills =
            {
                (new Vector3(-22f, 3.2f, 20f), new Color(0.26f, 0.82f, 0.96f), 34f, 11f),
                (new Vector3(21.5f, 3.2f, 18f), new Color(0.62f, 0.46f, 1.00f), 32f, 10f),
                (new Vector3(9.0f, 1.9f, 0.2f), new Color(0.30f, 0.92f, 0.80f), 13f, 3.2f),
                (new Vector3(0f, 9.5f, 56f), new Color(0.42f, 0.66f, 0.95f), 46f, 12f),
            };
            for (int i = 0; i < fills.Length; i++)
            {
                var go = new GameObject("Crystal Light " + i);
                go.transform.SetParent(transform, false);
                go.transform.position = fills[i].at;
                var l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = fills[i].color;
                l.range = fills[i].range;
                l.intensity = fills[i].intensity;
                l.shadows = LightShadows.None;
            }
        }

        // ---- 辅助 ----

        void AddBoundWall(string name, Vector3 center, Vector3 size)
        {
            var wall = new GameObject(name) { layer = LayerMask.NameToLayer("Ignore Raycast") };
            wall.transform.SetParent(transform, false);
            var col = wall.AddComponent<BoxCollider>();
            col.center = center;
            col.size = size;
        }

        static void AddLocalCollider(Transform parent, string name, Vector3 center, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var col = go.AddComponent<BoxCollider>();
            col.center = center;
            col.size = size;
        }

        GameObject Attach(Transform parent, string label, MeshBuilder builder, Material mat, bool shadows)
        {
            var go = Spawn(label, builder, mat, shadows);
            go.transform.SetParent(parent, false);
            return go;
        }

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
}
