using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fishing.World
{
    /// <summary>
    /// 启动时程序化生成湖盆地形、远山叠嶂、水面、精细码头与夜间马灯、
    /// 初秋混交林（松树/白桦/垂柳/灌木）、香蒲芦苇、睡莲荷叶、枯木桩、系岸木船与湖畔小木屋。
    /// 码头朝 +Z 伸入湖中，水面高度为 0。
    /// </summary>
    public sealed class LakeBuilder : MonoBehaviour
    {
        public const float DockHeight = 0.55f;
        public const float DockEnd = 6f;

        const float WorldSize = 320f;
        const int GroundCells = 220;
        const int GroundTexture = 1024;
        public static readonly Vector2 LakeCenter = new Vector2(0f, 48f);
        public static readonly Vector2 LakeRadius = new Vector2(64f, 50f);

        public Material ground;
        public Material mountain;
        public Material wood;
        public Material bark;
        public Material birchBark;
        public Material leaves;
        public Material rock;
        public Material reed;
        public Material water;
        public Material metal;
        public Material rope;
        public Material cabinRoof;
        public Material warmGlow;
        public Material bedLinen;
        public Material bedBlanket;
        public Material cabinRug;
        public WaterSurface waterSurface;

        /// <summary>供 DayCycle 在夜晚点亮的码头马灯/木屋室内暖灯光源和发光材质实例。</summary>
        public Light DockLanternLight { get; private set; }
        public Light CabinLampLight { get; private set; }
        public Material NightGlowInstance { get; private set; }
        /// <summary>供 CabinSleep 交互用的木门枢轴、床中心、醒来站位与门洞中心。</summary>
        public Transform CabinDoorPivot { get; private set; }
        public Transform CabinBed { get; private set; }
        public Vector3 CabinWakePosition { get; private set; }
        public Quaternion CabinWakeRotation { get; private set; }
        /// <summary>供 LakeWildlife 驱动随水波轻晃的小木船与睡莲浮簇。</summary>
        public Transform MooredBoat { get; private set; }
        public readonly List<Transform> FloatingPatches = new List<Transform>();

        readonly List<Object> created = new List<Object>();
        System.Random rng;

        void Awake()
        {
            rng = new System.Random(20261222);
            if (warmGlow != null)
            {
                NightGlowInstance = new Material(warmGlow);
                created.Add(NightGlowInstance);
            }

            BuildGround();
            BuildMountains();
            BuildWater();
            BuildDock();
            BuildTrees();
            BuildReedsAndCattails();
            BuildLilyPads();
            BuildRocks();
            BuildSnags();
            BuildMooredBoat();
            BuildCabin();
        }

        void OnDestroy()
        {
            foreach (var item in created)
                if (item != null) Destroy(item);
        }

        // ---- 地形与远山 ----

        /// <summary>到湖岸的归一化距离：小于 1 在湖内。</summary>
        public static float LakeDistance(float x, float z)
        {
            float dx = (x - LakeCenter.x) / LakeRadius.x, dz = (z - LakeCenter.y) / LakeRadius.y;
            float angle = Mathf.Atan2(dz, dx);
            // 码头方向（-90 度）保持平直，左右两岸做出更自然的湖湾起伏。
            float dockMask = Mathf.Clamp01(Mathf.Abs(Mathf.DeltaAngle(angle * Mathf.Rad2Deg, -90f)) / 36f);
            float wobble = (Mathf.Sin(angle * 3f + 0.7f) * 0.09f
                + Mathf.Sin(angle * 5f - 1.1f) * 0.045f
                + Mathf.Sin(angle * 9f + 0.3f) * 0.02f) * dockMask;
            return Mathf.Sqrt(dx * dx + dz * dz) + wobble;
        }

        public static float GroundHeight(float x, float z)
        {
            float d = LakeDistance(x, z);
            float bumps = (Noise(x * 0.09f, z * 0.09f) - 0.5f) * 0.65f;
            if (d < 1f) return -7f * Mathf.Pow(1f - d, 0.95f) + bumps * (1f - d);

            float away = d - 1f;
            float bank = 1.15f * (1f - Mathf.Exp(-away * 8.5f));
            float ridge = Noise(x * 0.014f + 5f, z * 0.014f) * 0.72f + Noise(x * 0.032f + 17f, z * 0.032f) * 0.28f;
            float hills = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.32f, 2.1f, away)) * (11f + 26f * ridge);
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
            var mud = new Color(0.15f, 0.13f, 0.09f);
            var wetSand = new Color(0.33f, 0.29f, 0.22f);
            var gravel = new Color(0.46f, 0.42f, 0.34f);
            var grass = new Color(0.19f, 0.28f, 0.11f);
            var autumnGrass = new Color(0.40f, 0.36f, 0.15f);
            var leafLitter = new Color(0.37f, 0.24f, 0.11f);
            var cliff = new Color(0.31f, 0.31f, 0.30f);

            var pixels = new Color[GroundTexture * GroundTexture];
            for (int j = 0; j < GroundTexture; j++)
            {
                for (int i = 0; i < GroundTexture; i++)
                {
                    float x = origin.x + (i + 0.5f) / GroundTexture * WorldSize;
                    float z = origin.y + (j + 0.5f) / GroundTexture * WorldSize;
                    float h = GroundHeight(x, z);
                    float hx = GroundHeight(x + 1.2f, z);
                    float hz = GroundHeight(x, z + 1.2f);
                    float slope = new Vector2(hx - h, hz - h).magnitude / 1.2f;

                    float height = h + (Noise(x * 0.7f, z * 0.7f) - 0.5f) * 0.42f;
                    // 水底淤泥 -> 潮湿浅滩 -> 鹅卵石碎石岸
                    Color color = Color.Lerp(mud, wetSand, Mathf.InverseLerp(-1.3f, 0.05f, height));
                    color = Color.Lerp(color, gravel, Mathf.InverseLerp(0.05f, 0.38f, height));

                    // 岸上草地与初秋枯黄草斑、林下落叶层混合
                    float dryPatch = Mathf.InverseLerp(0.36f, 0.76f, Noise(x * 0.055f, z * 0.055f));
                    float leafPatch = Mathf.InverseLerp(0.56f, 0.82f, Noise(x * 0.08f + 19f, z * 0.08f + 11f));
                    Color meadow = Color.Lerp(grass, autumnGrass, dryPatch);
                    meadow = Color.Lerp(meadow, leafLitter, leafPatch * 0.58f);
                    color = Color.Lerp(color, meadow, Mathf.InverseLerp(0.34f, 0.85f, height));

                    // 陡坡露出自然灰褐山岩，避免大片平滑绿坡
                    float rockMask = Mathf.SmoothStep(0.28f, 0.58f, slope + (Noise(x * 0.14f, z * 0.14f) - 0.5f) * 0.18f);
                    color = Color.Lerp(color, cliff, rockMask * Mathf.InverseLerp(0.6f, 2.5f, height));

                    // 细微鹅卵石/草丛颗粒明暗
                    float micro = 0.76f + 0.48f * Noise(x * 2.9f, z * 2.9f);
                    color *= micro;
                    color.a = 1f;
                    pixels[j * GroundTexture + i] = color;
                }
            }
            texture.SetPixels(pixels);
            texture.Apply(true, true);
            created.Add(texture);
            return texture;
        }

        /// <summary>外围双层远山叠嶂剪影，加密分段与岩石层次，丰富天际线并映入湖面反射。</summary>
        void BuildMountains()
        {
            if (mountain == null) return;
            var builder = new MeshBuilder(true);
            AddMountainRing(builder, 185f, 330f, 144, 14, 24f, 64f, 11.3f,
                new Color(0.14f, 0.21f, 0.16f), new Color(0.28f, 0.30f, 0.32f), new Color(0.48f, 0.50f, 0.52f));
            AddMountainRing(builder, 290f, 435f, 160, 14, 42f, 108f, 47.7f,
                new Color(0.17f, 0.23f, 0.29f), new Color(0.32f, 0.36f, 0.42f), new Color(0.66f, 0.70f, 0.76f));

            var go = Spawn("Mountains", builder, mountain, false);
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        void AddMountainRing(MeshBuilder builder, float innerR, float outerR, int segs, int rings,
            float minPeak, float maxPeak, float seed, Color footCol, Color rockCol, Color peakCol)
        {
            int start = builder.Vertices.Count;
            for (int r = 0; r <= rings; r++)
            {
                float rt = r / (float)rings;
                // 山脊在 rt ≈ 0.48 达到最高峰，前后自然落坡。
                float profile = Mathf.Sin(rt * Mathf.PI);
                profile = Mathf.Pow(Mathf.Max(profile, 0f), 0.78f);
                float radius = Mathf.Lerp(innerR, outerR, rt);

                for (int s = 0; s <= segs; s++)
                {
                    float angle = s / (float)segs * Mathf.PI * 2f;
                    float ca = Mathf.Cos(angle), sa = Mathf.Sin(angle);
                    // 对岸（+Z，即 sin(angle) > 0）山势更雄伟，形成湖光山色主视觉。
                    float northBoost = Mathf.Lerp(0.68f, 1.22f, sa * 0.5f + 0.5f);
                    float n1 = Noise(ca * 2.6f + seed, sa * 2.6f + seed);
                    float n2 = Noise(ca * 6.4f + seed * 2.1f, sa * 6.4f + seed * 2.1f);
                    float n3 = Noise(ca * 14f + rt * 4f + seed, sa * 14f + rt * 4f);
                    // 锐化山脊折线
                    float ridge = 1f - Mathf.Abs(n1 * 2f - 1f);
                    float peakH = Mathf.Lerp(minPeak, maxPeak, Mathf.Clamp01(ridge * 0.65f + n2 * 0.35f)) * northBoost;
                    float y = -6f + profile * peakH + (n3 - 0.5f) * 9f * profile;

                    float x = LakeCenter.x + ca * radius;
                    float z = LakeCenter.y + sa * radius;
                    builder.Vertices.Add(new Vector3(x, y, z));
                    builder.Uvs.Add(new Vector2(s / (float)segs * 8f, rt));

                    float hNorm = Mathf.InverseLerp(8f, maxPeak * 0.95f, y);
                    Color c = Color.Lerp(footCol, rockCol, Mathf.SmoothStep(0.12f, 0.55f, hNorm));
                    c = Color.Lerp(c, peakCol, Mathf.SmoothStep(0.66f, 0.96f, hNorm + (n2 - 0.5f) * 0.14f));
                    builder.AddColor(c, 0f);
                }
            }

            int stride = segs + 1;
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < segs; s++)
                {
                    int a = start + r * stride + s;
                    int b = a + stride;
                    builder.AddTriangle(a, a + 1, b);
                    builder.AddTriangle(a + 1, b + 1, b);
                }
            }
        }

        void BuildWater()
        {
            const int cells = 230;
            const float size = 188f;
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
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        // ---- 码头与近景垂钓道具 ----

        void BuildDock()
        {
            var woodMesh = new MeshBuilder();
            var ropeMesh = new MeshBuilder();
            var metalMesh = new MeshBuilder();
            var glowMesh = new MeshBuilder();

            const float width = 2.4f, start = -7f, plank = 0.2f;
            for (float z = start; z < DockEnd; z += plank)
            {
                var tilt = Quaternion.Euler(0f, Range(-0.6f, 0.6f), Range(-0.4f, 0.4f));
                woodMesh.AddBox(new Vector3(Range(-0.02f, 0.02f), DockHeight - 0.03f + Range(-0.005f, 0.005f), z + plank * 0.5f),
                    new Vector3(width + Range(-0.04f, 0.06f), 0.05f, plank - 0.015f), tilt);
            }

            // 两侧承重纵梁、边缘压条与木桩 + 桩顶缠绕麻绳
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * (width * 0.5f - 0.12f);
                woodMesh.AddBox(new Vector3(x, DockHeight - 0.13f, (start + DockEnd) * 0.5f),
                    new Vector3(0.11f, 0.16f, DockEnd - start), Quaternion.identity);
                // 栈桥边缘低矮挡脚条
                woodMesh.AddBox(new Vector3(side * (width * 0.5f - 0.03f), DockHeight + 0.02f, (start + DockEnd) * 0.5f),
                    new Vector3(0.06f, 0.055f, DockEnd - start - 0.2f), Quaternion.identity);

                for (float z = start + 0.4f; z <= DockEnd; z += 2.5f)
                {
                    float px = x + side * 0.16f;
                    bool isLanternPost = side < 0 && z > DockEnd - 1.2f;
                    if (isLanternPost)
                    {
                        // 细巧的马灯柱外移到左前角外缘，不遮挡湖面主视野
                        float lx = px - 0.14f;
                        woodMesh.AddTube(new Vector3(lx, -3.5f, z), new Vector3(lx, DockHeight + 1.48f, z), 0.068f, 0.056f, 10);
                    }
                    else
                    {
                        woodMesh.AddTube(new Vector3(px, -3.5f, z), new Vector3(px, DockHeight + 0.36f, z), 0.095f, 0.082f, 10);
                        if (z > 0f)
                        {
                            for (int k = 0; k < 3; k++)
                                ropeMesh.AddRing(new Vector3(px, DockHeight + 0.16f + k * 0.032f, z), 0.092f, 0.015f, 14);
                        }
                    }
                }
            }

            // 岸边接入段加一段简洁木护栏，增强层次
            for (int side = -1; side <= 1; side += 2)
            {
                float rx = side * (width * 0.5f + 0.04f);
                woodMesh.AddTube(new Vector3(rx, DockHeight, start + 0.4f), new Vector3(rx, DockHeight + 0.85f, start + 0.4f), 0.05f, 0.045f, 8);
                woodMesh.AddTube(new Vector3(rx, DockHeight, start + 3.4f), new Vector3(rx, DockHeight + 0.85f, start + 3.4f), 0.05f, 0.045f, 8);
                woodMesh.AddBox(new Vector3(rx, DockHeight + 0.78f, start + 1.9f), new Vector3(0.06f, 0.05f, 3.1f), Quaternion.identity);
                AddSaggingRope(ropeMesh, new Vector3(rx, DockHeight + 0.48f, start + 0.45f), new Vector3(rx, DockHeight + 0.48f, start + 3.35f), 0.16f, 0.015f);
            }

            // ---- 码头前沿左侧外缘：复古暖光马灯（夜晚自动点亮） ----
            float lpX = -(width * 0.5f - 0.12f) - 0.30f;
            float lpZ = start + 0.4f + 5 * 2.5f;
            float armY = DockHeight + 1.38f;
            woodMesh.AddBox(new Vector3(lpX + 0.16f, armY, lpZ), new Vector3(0.38f, 0.045f, 0.045f), Quaternion.identity);
            woodMesh.AddTube(new Vector3(lpX + 0.02f, armY - 0.22f, lpZ), new Vector3(lpX + 0.22f, armY - 0.02f, lpZ), 0.020f, 0.020f, 6);

            Vector3 lanternPos = new Vector3(lpX + 0.29f, armY - 0.21f, lpZ);
            metalMesh.AddTube(new Vector3(lanternPos.x, armY - 0.02f, lanternPos.z), new Vector3(lanternPos.x, lanternPos.y + 0.10f, lanternPos.z), 0.007f, 0.007f, 6);
            metalMesh.AddTube(new Vector3(lanternPos.x, lanternPos.y + 0.06f, lanternPos.z), new Vector3(lanternPos.x, lanternPos.y + 0.125f, lanternPos.z), 0.092f, 0.026f, 12);
            metalMesh.AddTube(new Vector3(lanternPos.x, lanternPos.y - 0.095f, lanternPos.z), new Vector3(lanternPos.x, lanternPos.y - 0.06f, lanternPos.z), 0.078f, 0.068f, 12);
            for (int k = 0; k < 4; k++)
            {
                float a = k * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                Vector3 off = new Vector3(Mathf.Cos(a) * 0.065f, 0f, Mathf.Sin(a) * 0.065f);
                metalMesh.AddTube(lanternPos + off + Vector3.down * 0.07f, lanternPos + off + Vector3.up * 0.07f, 0.005f, 0.005f, 5);
            }
            glowMesh.AddTube(lanternPos + Vector3.down * 0.058f, lanternPos + Vector3.up * 0.058f, 0.048f, 0.045f, 12);

            var lampGo = new GameObject("Dock Lantern Light");
            lampGo.transform.SetParent(transform, false);
            lampGo.transform.position = lanternPos + Vector3.down * 0.02f;
            DockLanternLight = lampGo.AddComponent<Light>();
            DockLanternLight.type = LightType.Point;
            DockLanternLight.color = new Color(1f, 0.72f, 0.36f);
            DockLanternLight.range = 14f;
            DockLanternLight.intensity = 0f;
            DockLanternLight.shadows = LightShadows.None;

            // ---- 码头生活道具：木钓箱、铁皮鱼桶、斜靠抄网、盘放缆绳 ----
            // 1) 右侧木质钓箱（带金属搭扣与提手）
            var boxPos = new Vector3(0.84f, DockHeight + 0.16f, 1.35f);
            var boxRot = Quaternion.Euler(0f, -18f, 0f);
            woodMesh.AddBox(boxPos, new Vector3(0.46f, 0.30f, 0.28f), boxRot);
            woodMesh.AddBox(boxPos + Vector3.up * 0.165f, new Vector3(0.49f, 0.04f, 0.31f), boxRot);
            metalMesh.AddBox(boxPos + boxRot * new Vector3(0f, 0.12f, -0.148f), new Vector3(0.06f, 0.05f, 0.015f), boxRot);
            metalMesh.AddBox(boxPos + boxRot * new Vector3(0f, 0.20f, 0f), new Vector3(0.16f, 0.018f, 0.018f), boxRot);

            // 2) 右前侧铁皮鱼桶
            var bucketBase = new Vector3(0.86f, DockHeight, 3.65f);
            metalMesh.AddTube(bucketBase, bucketBase + Vector3.up * 0.34f, 0.145f, 0.175f, 14);
            metalMesh.AddRing(bucketBase + Vector3.up * 0.335f, 0.176f, 0.01f, 14);
            metalMesh.AddRing(bucketBase + Vector3.up * 0.12f, 0.158f, 0.008f, 14);

            // 3) 左前侧斜靠木桩的抄网
            Vector3 netBot = new Vector3(-0.92f, DockHeight + 0.02f, 3.25f);
            Vector3 netTop = new Vector3(-1.14f, DockHeight + 1.15f, 3.72f);
            woodMesh.AddTube(netBot, netTop, 0.016f, 0.014f, 8);
            metalMesh.AddRing(netTop + new Vector3(-0.04f, 0.18f, 0.07f), 0.22f, 0.01f, 16, Quaternion.Euler(76f, 18f, 0f));
            ropeMesh.AddTube(netTop + new Vector3(-0.04f, 0.18f, 0.07f), netTop + new Vector3(-0.18f, 0.04f, 0.15f), 0.21f, 0.06f, 12);

            // 4) 码头前端右侧一盘麻绳
            for (int r = 0; r < 3; r++)
                ropeMesh.AddRing(new Vector3(0.82f, DockHeight + 0.016f + r * 0.014f, 5.15f), 0.14f + r * 0.032f, 0.015f, 16);

            // 为码头道具与马灯柱补充实体碰撞，防止走近时穿模
            AddWall(boxPos, new Vector3(0.52f, 0.42f, 0.34f));
            AddWall(bucketBase + Vector3.up * 0.18f, new Vector3(0.36f, 0.36f, 0.36f));
            AddWall(new Vector3(lpX, DockHeight + 0.75f, lpZ), new Vector3(0.22f, 1.55f, 0.22f));

            Spawn("Dock", woodMesh, wood, true);
            Spawn("Dock Ropes", ropeMesh, rope != null ? rope : wood, true);
            Spawn("Dock Metal", metalMesh, metal != null ? metal : rock, true);
            if (NightGlowInstance != null)
            {
                var lanternGo = Spawn("Dock Lantern Glass", glowMesh, NightGlowInstance, false);
                lanternGo.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }

            // 平整碰撞体与隐形护栏（与原版保持完全一致的行走手感）
            var walk = new GameObject("Dock Collider");
            walk.transform.SetParent(transform, false);
            var box = walk.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, DockHeight - 0.15f, (start + DockEnd) * 0.5f);
            box.size = new Vector3(width, 0.3f, DockEnd - start);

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

        // ---- 初秋混交林：松树、金黄白桦、临水垂柳与岸边灌木 ----

        void BuildTrees()
        {
            var pineTrunks = new MeshBuilder();
            var birchTrunks = new MeshBuilder();
            var crowns = new MeshBuilder(true);
            var willowFronds = new MeshBuilder(true);

            // 初秋叶色板：冷杉苍绿 + 白桦亮绿 + 初秋金黄 / 暖琥珀 / 晚枫橙红
            Color[] pineColors =
            {
                new Color(0.11f, 0.22f, 0.12f),
                new Color(0.14f, 0.26f, 0.14f),
                new Color(0.10f, 0.20f, 0.16f),
                new Color(0.17f, 0.27f, 0.12f),
            };
            Color[] autumnBirchColors =
            {
                new Color(0.84f, 0.66f, 0.22f), // 清透初秋金黄
                new Color(0.76f, 0.54f, 0.18f), // 柔和暖琥珀
                new Color(0.58f, 0.64f, 0.20f), // 初秋黄绿
                new Color(0.68f, 0.36f, 0.16f), // 零星秋枫暖红
                new Color(0.28f, 0.44f, 0.16f), // 清爽阔叶绿
            };

            int placed = 0;
            for (int attempt = 0; attempt < 4600 && placed < 490; attempt++)
            {
                float x = Range(-148f, 148f), z = LakeCenter.y + Range(-148f, 148f);
                float d = LakeDistance(x, z);
                if (d < 1.09f || Noise(x * 0.05f + 40f, z * 0.05f) < 0.34f) continue;
                // 码头后方留出视线空地和小木屋位置
                if (Mathf.Abs(x) < 10f && z < 0f && z > -26f) continue;
                if (Vector2.Distance(new Vector2(x, z), new Vector2(-13f, -16f)) < 7.5f) continue;
                placed++;

                var root = new Vector3(x, GroundHeight(x, z) - 0.22f, z);
                // 靠近湖岸与小木屋周边的可行走区域树干加碰撞体，防止玩家穿树干
                bool addTrunkCol = d < 1.42f && z < 16f && Mathf.Abs(x) < 42f;
                // 靠近湖岸与山坡中前部混入更多初秋金黄白桦（约 32%），高处深林以常绿松林为主
                float autumnBias = Noise(x * 0.04f + 12f, z * 0.04f + 77f);
                bool isBirch = (d < 1.65f && autumnBias > 0.48f) || (d >= 1.65f && autumnBias > 0.68f);

                if (isBirch)
                {
                    float height = Range(6.5f, 12.5f);
                    var lean = new Vector3(Range(-0.45f, 0.45f), 0f, Range(-0.45f, 0.45f));
                    Vector3 trunkTop = root + Vector3.up * height * 0.72f + lean;
                    birchTrunks.AddTube(root, trunkTop, height * 0.017f, height * 0.008f, 6);
                    if (addTrunkCol) AddTrunkCollider(root, height * 0.022f + 0.12f, 2.8f);

                    // 多簇错落的切面蓬松秋叶冠（自然树冠剪影，告别气球感）
                    Color baseCol = autumnBirchColors[rng.Next(autumnBirchColors.Length)];
                    Color shadeCol = Color.Lerp(baseCol * 0.58f, new Color(0.18f, 0.16f, 0.09f), 0.28f);
                    Color topCol = Color.Lerp(baseCol, new Color(0.95f, 0.86f, 0.48f), 0.26f);

                    int clusters = 7 + rng.Next(4);
                    for (int c = 0; c < clusters; c++)
                    {
                        float a = c * 2.39996f + Range(0f, 0.4f); // 黄金角均匀错落分布
                        float dist = c == 0 ? 0f : Range(0.45f, 1.75f);
                        float ch = c == 0 ? height * 0.90f : height * Range(0.52f, 0.86f);
                        Vector3 center = root + new Vector3(Mathf.Cos(a) * dist, ch, Mathf.Sin(a) * dist) + lean * 0.8f;
                        if (c > 0 && c <= 3)
                            birchTrunks.AddTube(Vector3.Lerp(root, trunkTop, 0.65f), center, height * 0.009f, 0.028f, 5);
                        float rad = height * Range(0.105f, 0.165f);
                        crowns.AddFacetedFoliage(center, new Vector3(rad * 1.15f, rad * 0.88f, rad * 1.15f),
                            Range(0f, 100f), topCol, shadeCol, 0.14f, 0.44f);
                    }
                }
                else
                {
                    float height = Range(7.5f, 16.5f);
                    var lean = new Vector3(Range(-0.32f, 0.32f), 0f, Range(-0.32f, 0.32f));
                    pineTrunks.AddTube(root, root + Vector3.up * height * 0.9f + lean, height * 0.019f, 0.035f, 6);
                    if (addTrunkCol) AddTrunkCollider(root, height * 0.025f + 0.14f, 3.0f);

                    Color baseCol = pineColors[rng.Next(pineColors.Length)];
                    Color lowCol = baseCol * 0.68f;
                    Color highCol = Color.Lerp(baseCol, new Color(0.32f, 0.42f, 0.20f), 0.25f);

                    int layers = 6;
                    for (int n = 0; n < layers; n++)
                    {
                        float t = n / (float)layers;
                        Vector3 center = root + Vector3.up * height * Mathf.Lerp(0.18f, 0.88f, t) + lean * t;
                        float radius = height * Mathf.Lerp(0.21f, 0.055f, t) * Range(0.88f, 1.14f);
                        Color layerTop = Color.Lerp(baseCol, highCol, t);
                        Color layerBot = Color.Lerp(lowCol, baseCol, t * 0.7f);
                        crowns.AddColoredCone(center, radius, height * Mathf.Lerp(0.27f, 0.16f, t), 9,
                            Range(0f, 360f), rng, layerTop, layerBot, 0.08f + t * 0.26f);
                    }
                }
            }

            // 临水垂柳：沿左右与对岸湖湾点缀 14 棵微倾水面的垂柳，风吹柳丝摇曳
            for (int w = 0; w < 14; w++)
            {
                float angle = Mathf.Lerp(-0.72f, Mathf.PI + 0.72f, (w + 0.4f) / 14f) + Range(-0.08f, 0.08f);
                // 跳过码头正前方近处，保留开阔视野
                float deg = angle * Mathf.Rad2Deg;
                if (Mathf.Abs(Mathf.DeltaAngle(deg, -90f)) < 26f) continue;

                float dist = 1.045f;
                float x = LakeCenter.x + Mathf.Cos(angle) * LakeRadius.x * dist;
                float z = LakeCenter.y + Mathf.Sin(angle) * LakeRadius.y * dist;
                float y = GroundHeight(x, z);
                if (y < 0.05f || y > 2.2f) continue;

                Vector3 root = new Vector3(x, y - 0.2f, z);
                Vector3 toWater = new Vector3(LakeCenter.x - x, 0f, LakeCenter.y - z).normalized;
                float h = Range(5.8f, 8.2f);
                Vector3 top = root + Vector3.up * h * 0.72f + toWater * 1.4f;
                pineTrunks.AddTube(root, top, 0.24f, 0.10f, 7);

                Color wTop = new Color(0.36f, 0.48f, 0.19f);
                Color wBot = new Color(0.20f, 0.30f, 0.13f);
                for (int b = 0; b < 6; b++)
                {
                    float a = b * Mathf.PI * 2f / 6f + Range(0f, 0.45f);
                    Vector3 bEnd = top + new Vector3(Mathf.Cos(a) * 1.75f, Range(0.35f, 1.2f), Mathf.Sin(a) * 1.75f) + toWater * 0.55f;
                    pineTrunks.AddTube(Vector3.Lerp(root, top, 0.76f), bEnd, 0.085f, 0.028f, 5);
                    // 切面蓬松垂柳顶冠 + 外围自然垂落的宽叶帘（告别细长面条感）
                    crowns.AddFacetedFoliage(bEnd + Vector3.up * 0.15f, new Vector3(1.35f, 0.95f, 1.35f), Range(0f, 50f), wTop, wBot, 0.16f, 0.42f);
                    crowns.AddFacetedFoliage(bEnd + new Vector3(Mathf.Cos(a) * 0.7f, -0.75f, Mathf.Sin(a) * 0.7f),
                        new Vector3(0.85f, 1.15f, 0.85f), Range(0f, 50f), wTop * 0.95f, wBot, 0.25f, 0.55f);

                    for (int f = 0; f < 5; f++)
                    {
                        Vector3 fTop = bEnd + new Vector3(Range(-0.85f, 0.85f), Range(-0.15f, 0.35f), Range(-0.85f, 0.85f));
                        float drop = Range(1.4f, 2.4f);
                        Vector3 fBot = fTop + Vector3.down * drop + toWater * 0.2f;
                        Vector3 side = Quaternion.Euler(0f, Range(0f, 360f), 0f) * Vector3.right * 0.14f;
                        willowFronds.AddColoredBlade(fTop, fBot, side, wBot, wTop * 1.08f, 0.14f, 0.75f);
                    }
                }
            }

            // 林下与岸边自然切面灌木丛（偏苍翠与柔和枯草褐，避免鲜红球团感）
            Color[] shrubColors =
            {
                new Color(0.15f, 0.26f, 0.11f),
                new Color(0.21f, 0.31f, 0.12f),
                new Color(0.36f, 0.34f, 0.14f),
                new Color(0.45f, 0.31f, 0.14f),
            };
            for (int s = 0; s < 190; s++)
            {
                float angle = Range(0f, Mathf.PI * 2f);
                float dist = Range(1.04f, 1.38f);
                float x = LakeCenter.x + Mathf.Cos(angle) * LakeRadius.x * dist;
                float z = LakeCenter.y + Mathf.Sin(angle) * LakeRadius.y * dist;
                if (Mathf.Abs(x) < 4.5f && z < 8f && z > -14f) continue;
                if (Vector2.Distance(new Vector2(x, z), new Vector2(-13f, -16f)) < 5.5f) continue;
                float y = GroundHeight(x, z);
                if (y < 0.24f) continue;

                Color col = shrubColors[rng.Next(shrubColors.Length)];
                float sz = Range(0.42f, 0.95f);
                crowns.AddFacetedFoliage(new Vector3(x, y + sz * 0.26f, z),
                    new Vector3(sz * 1.25f, sz * 0.65f, sz * 1.15f),
                    Range(0f, 100f), col * 1.12f, col * 0.56f, 0.04f, 0.24f);
            }

            Spawn("Trunks", pineTrunks, bark, true);
            Spawn("Birch Trunks", birchTrunks, birchBark != null ? birchBark : bark, true);
            Spawn("Crowns", crowns, leaves, true);
            var willowGo = Spawn("Willow Fronds", willowFronds, reed, false);
            willowGo.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        // ---- 芦苇、香蒲与岸边细草（全部接入 GPU 风动） ----

        void BuildReedsAndCattails()
        {
            var reedMesh = new MeshBuilder(true);
            var cattailHeads = new MeshBuilder(true);

            Color reedRoot = new Color(0.24f, 0.34f, 0.13f);
            Color reedTipGreen = new Color(0.46f, 0.52f, 0.20f);
            Color reedTipGold = new Color(0.66f, 0.56f, 0.24f);
            Color cattailBrown = new Color(0.25f, 0.13f, 0.07f);

            for (int attempt = 0; attempt < 11500; attempt++)
            {
                float angle = Range(0f, Mathf.PI * 2f), distance = Range(0.92f, 1.05f);
                float x = LakeCenter.x + Mathf.Cos(angle) * LakeRadius.x * distance;
                float z = LakeCenter.y + Mathf.Sin(angle) * LakeRadius.y * distance;
                if (Mathf.Abs(x) < 4.5f && z < 11f) continue;
                float height = GroundHeight(x, z);
                if (height < -0.75f || height > 0.52f || Noise(x * 0.2f, z * 0.2f + 70f) < 0.46f) continue;

                var root = new Vector3(x, height - 0.06f, z);
                var dir = Quaternion.Euler(0f, Range(0f, 360f), 0f) * Vector3.right;
                float h = Range(0.95f, 2.15f);
                Vector3 tip = root + Vector3.up * h + dir * Range(0.08f, 0.48f);
                Color tipCol = Color.Lerp(reedTipGreen, reedTipGold, Range(0f, 1f));
                reedMesh.AddColoredBlade(root, tip, dir * 0.022f, reedRoot, tipCol, 0f, 0.92f);

                // 约 14% 的高芦苇带标志性深棕香蒲穗（蒲棒）
                if (h > 1.35f && rng.NextDouble() < 0.14)
                {
                    Vector3 headBot = Vector3.Lerp(root, tip, 0.72f);
                    Vector3 headTop = Vector3.Lerp(root, tip, 0.90f);
                    cattailHeads.AddColoredTube(headBot, headTop, 0.024f, 0.022f, 6, cattailBrown * 0.85f, cattailBrown * 1.15f, 0.72f, 0.88f);
                }
            }

            // 码头两侧近岸补充柔和野草簇，拉近前景层次
            for (int g = 0; g < 900; g++)
            {
                float x = Range(-26f, 26f), z = Range(-12f, 16f);
                if (Mathf.Abs(x) < 2.2f && z < 7.5f && z > -8.5f) continue;
                float y = GroundHeight(x, z);
                if (y < 0.12f || y > 2.0f || Noise(x * 0.35f, z * 0.35f) < 0.45f) continue;
                var root = new Vector3(x, y - 0.03f, z);
                var dir = Quaternion.Euler(0f, Range(0f, 360f), 0f) * Vector3.right;
                Vector3 tip = root + Vector3.up * Range(0.28f, 0.65f) + dir * Range(0.05f, 0.18f);
                Color tc = Color.Lerp(new Color(0.32f, 0.44f, 0.15f), new Color(0.62f, 0.54f, 0.22f), Range(0f, 0.85f));
                reedMesh.AddColoredBlade(root, tip, dir * 0.024f, reedRoot, tc, 0f, 0.55f);
            }

            var rGo = Spawn("Reeds", reedMesh, reed, false);
            rGo.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            var cGo = Spawn("Cattails", cattailHeads, leaves, false);
            cGo.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        // ---- 浅水湾睡莲与荷叶（随波浪轻晃，无碰撞体不挡抛竿） ----

        void BuildLilyPads()
        {
            Vector2[] patchAnchors =
            {
                new Vector2(-18f, 11f), new Vector2(-28f, 22f), new Vector2(-42f, 36f),
                new Vector2(16f, 10f), new Vector2(27f, 20f), new Vector2(40f, 34f),
                new Vector2(-10f, 6.5f), new Vector2(11f, 7.5f),
            };

            for (int p = 0; p < patchAnchors.Length; p++)
            {
                Vector2 center2 = patchAnchors[p];
                float depth = GroundHeight(center2.x, center2.y);
                if (depth > -0.15f || depth < -2.6f) continue;

                var builder = new MeshBuilder(true);
                int count = 10 + rng.Next(8);
                for (int i = 0; i < count; i++)
                {
                    float a = Range(0f, Mathf.PI * 2f);
                    float rad = Mathf.Sqrt(Range(0f, 1f)) * Range(1.4f, 3.6f);
                    float lx = Mathf.Cos(a) * rad, lz = Mathf.Sin(a) * rad;
                    if (GroundHeight(center2.x + lx, center2.y + lz) > -0.1f) continue;

                    float padRadius = Range(0.18f, 0.34f);
                    bool hasFlower = rng.NextDouble() < 0.24;
                    Color padCol = Color.Lerp(new Color(0.16f, 0.34f, 0.14f), new Color(0.30f, 0.42f, 0.15f), Range(0f, 1f));
                    Color flowerCol = rng.NextDouble() < 0.65 ? new Color(0.96f, 0.94f, 0.88f) : new Color(0.95f, 0.72f, 0.78f);
                    builder.AddLilyPad(new Vector3(lx, 0.015f, lz), padRadius, Range(0f, 360f), padCol, hasFlower, flowerCol);
                }

                if (builder.Vertices.Count == 0) continue;
                var go = Spawn("LilyPatch_" + p, builder, leaves, false);
                go.transform.position = new Vector3(center2.x, 0f, center2.y);
                go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                FloatingPatches.Add(go.transform);
            }
        }

        void BuildRocks()
        {
            var builder = new MeshBuilder();
            for (int n = 0; n < 170; n++)
            {
                float angle = Range(0f, Mathf.PI * 2f), distance = Range(0.94f, 1.15f);
                float x = LakeCenter.x + Mathf.Cos(angle) * LakeRadius.x * distance;
                float z = LakeCenter.y + Mathf.Sin(angle) * LakeRadius.y * distance;
                if (Mathf.Abs(x) < 3.5f && z < 11f) continue;
                float size = Mathf.Lerp(0.22f, 1.45f, Mathf.Pow(Range(0f, 1f), 2.3f));
                Vector3 rockPos = new Vector3(x, GroundHeight(x, z) + size * 0.1f, z);
                builder.AddRock(rockPos, size, Range(0f, 100f));
                // 近岸大石头加实体球形碰撞体，防穿模
                if (size > 0.55f && z < 16f && Mathf.Abs(x) < 38f)
                    AddTrunkCollider(rockPos - Vector3.up * size * 0.2f, size * 0.78f, size * 1.15f);
            }
            Spawn("Rocks", builder, rock, true);
        }

        void AddTrunkCollider(Vector3 root, float radius, float height)
        {
            var go = new GameObject("Obstacle");
            go.transform.SetParent(transform, false);
            go.transform.position = root + Vector3.up * (height * 0.5f);
            var col = go.AddComponent<CapsuleCollider>();
            col.radius = radius;
            col.height = height;
        }

        /// <summary>浅水区沧桑枯木桩与倒木，形成天然抛竿视觉参照点。</summary>
        void BuildSnags()
        {
            var builder = new MeshBuilder();
            Vector3[] spots =
            {
                new Vector3(-14.5f, 0f, 14f), new Vector3(-24f, 0f, 26f),
                new Vector3(15.5f, 0f, 13f), new Vector3(29f, 0f, 25f),
                new Vector3(-34f, 0f, 44f), new Vector3(36f, 0f, 42f),
            };
            foreach (Vector3 s in spots)
            {
                float gy = GroundHeight(s.x, s.z);
                if (gy > 0.1f || gy < -2.4f) continue;
                Vector3 root = new Vector3(s.x, gy - 0.3f, s.z);
                Vector3 top = new Vector3(s.x + Range(-0.6f, 0.6f), Range(0.65f, 1.35f), s.z + Range(-0.6f, 0.6f));
                builder.AddTube(root, top, Range(0.14f, 0.22f), Range(0.08f, 0.13f), 7);
                // 斜伸出一根断枝
                Vector3 fork = Vector3.Lerp(root, top, 0.68f);
                builder.AddTube(fork, fork + new Vector3(Range(-0.9f, 0.9f), Range(0.25f, 0.65f), Range(-0.9f, 0.9f)), 0.08f, 0.03f, 6);
            }
            Spawn("Snags", builder, bark, true);
        }

        // ---- 岸边系缆旧木船 ----

        void BuildMooredBoat()
        {
            var boatGo = new GameObject("Moored Boat");
            boatGo.transform.SetParent(transform, false);
            var pos = new Vector3(-8.2f, 0f, 4.8f);
            boatGo.transform.position = pos;
            boatGo.transform.rotation = Quaternion.Euler(0f, 32f, 0f);

            var hull = new MeshBuilder();
            // 船身横截面沿长度方向收尖（船头 +Z，船尾 -Z）
            const int sections = 10;
            float length = 3.2f;
            float[] halfW = { 0.34f, 0.56f, 0.70f, 0.76f, 0.78f, 0.75f, 0.66f, 0.50f, 0.28f, 0.06f, 0.02f };
            float[] botY = { -0.10f, -0.18f, -0.22f, -0.23f, -0.23f, -0.22f, -0.20f, -0.16f, -0.10f, 0.02f, 0.12f };
            float[] topY = { 0.34f, 0.31f, 0.29f, 0.28f, 0.28f, 0.29f, 0.31f, 0.34f, 0.38f, 0.43f, 0.46f };

            // 左右舷板 + 船底板 + 船尾封板
            for (int i = 0; i < sections; i++)
            {
                float z0 = Mathf.Lerp(-length * 0.5f, length * 0.5f, i / (float)sections);
                float z1 = Mathf.Lerp(-length * 0.5f, length * 0.5f, (i + 1) / (float)sections);
                float zm = (z0 + z1) * 0.5f;
                float segL = z1 - z0 + 0.015f;
                float bw = (halfW[i] + halfW[i + 1]) * 0.5f;
                float by = (botY[i] + botY[i + 1]) * 0.5f;
                float ty = (topY[i] + topY[i + 1]) * 0.5f;
                float sideH = ty - by;

                // 船底
                hull.AddBox(new Vector3(0f, by, zm), new Vector3(bw * 1.45f, 0.055f, segL), Quaternion.identity);
                // 左右舷
                float yaw = Mathf.Atan2(halfW[i + 1] - halfW[i], z1 - z0) * Mathf.Rad2Deg;
                for (int s = -1; s <= 1; s += 2)
                {
                    hull.AddBox(new Vector3(s * bw * 0.86f, (by + ty) * 0.5f, zm),
                        new Vector3(0.055f, sideH, segL * 1.05f),
                        Quaternion.Euler(0f, s * yaw, -s * 14f));
                }
            }
            // 船尾板 + 两条木座板 + 船桨
            hull.AddBox(new Vector3(0f, 0.12f, -length * 0.5f), new Vector3(0.68f, 0.44f, 0.06f), Quaternion.identity);
            hull.AddBox(new Vector3(0f, 0.16f, -0.55f), new Vector3(1.28f, 0.045f, 0.28f), Quaternion.identity);
            hull.AddBox(new Vector3(0f, 0.16f, 0.35f), new Vector3(1.22f, 0.045f, 0.28f), Quaternion.identity);
            // 斜放在船内的两支木桨
            hull.AddTube(new Vector3(-0.22f, 0.19f, -1.1f), new Vector3(-0.12f, 0.22f, 0.95f), 0.022f, 0.02f, 6);
            hull.AddBox(new Vector3(-0.11f, 0.22f, 1.05f), new Vector3(0.13f, 0.022f, 0.45f), Quaternion.Euler(0f, 4f, 12f));
            hull.AddTube(new Vector3(0.26f, 0.19f, -1.0f), new Vector3(0.15f, 0.22f, 0.9f), 0.022f, 0.02f, 6);
            hull.AddBox(new Vector3(0.14f, 0.22f, 1.0f), new Vector3(0.13f, 0.022f, 0.45f), Quaternion.Euler(0f, -5f, -10f));

            var meshGo = Spawn("Boat Hull", hull, wood, true);
            meshGo.transform.SetParent(boatGo.transform, false);
            MooredBoat = boatGo.transform;

            // 岸边系船桩与缆绳
            var post = new Vector3(-6.4f, GroundHeight(-6.4f, 1.4f), 1.4f);
            var moorWood = new MeshBuilder();
            moorWood.AddTube(post + Vector3.down * 0.5f, post + Vector3.up * 0.85f, 0.09f, 0.08f, 8);
            Spawn("Mooring Post", moorWood, bark, true);

            var moorRope = new MeshBuilder();
            Vector3 boatBow = pos + boatGo.transform.rotation * new Vector3(0f, 0.36f, -1.55f);
            AddSaggingRope(moorRope, post + Vector3.up * 0.58f, boatBow, 0.32f, 0.016f);
            Spawn("Mooring Rope", moorRope, rope != null ? rope : wood, false);
        }

        // ---- 码头后方林间实体湖畔小木屋（可推门步入，内有木床可夜间入睡） ----

        void BuildCabin()
        {
            float cx = -13.5f, cz = -16.5f;
            Quaternion rot = Quaternion.Euler(0f, 28f, 0f);
            // 取木屋基底范围内的最高地面高度，确保室内木地板稳稳高于地形、不穿草穿土。
            float maxGround = GroundHeight(cx, cz);
            for (float ox = -2.8f; ox <= 2.8f; ox += 1.4f)
            {
                for (float oz = -2.4f; oz <= 2.4f; oz += 1.2f)
                {
                    Vector3 wp = new Vector3(cx, 0f, cz) + rot * new Vector3(ox, 0f, oz);
                    maxGround = Mathf.Max(maxGround, GroundHeight(wp.x, wp.z));
                }
            }
            float floorWorldY = maxGround + 0.24f;

            var root = new GameObject("Lakeside Cabin");
            root.transform.SetParent(transform, false);
            root.transform.position = new Vector3(cx, floorWorldY, cz);
            root.transform.rotation = rot;

            var wallMesh = new MeshBuilder();
            var roofMesh = new MeshBuilder();
            var stoneMesh = new MeshBuilder();
            var frameMesh = new MeshBuilder();
            var glowMesh = new MeshBuilder();
            var metalMesh = new MeshBuilder();
            var linenMesh = new MeshBuilder();
            var blanketMesh = new MeshBuilder();
            var rugMesh = new MeshBuilder();

            // 室内坐标系：y = 0 为木地板顶面，+Z 为朝向湖面与码头的正门方向。
            const float w = 5.6f, d = 4.6f, h = 2.85f, t = 0.22f;
            float hw = w * 0.5f, hd = d * 0.5f;

            // 1. 深埋山坡的石质地基 + 实体室内木地板 + 门廊地板 + 宽木台阶
            stoneMesh.AddBox(new Vector3(0f, -1.05f, 0.35f), new Vector3(w + 0.36f, 1.92f, d + 2.15f), Quaternion.identity);
            wallMesh.AddBox(new Vector3(0f, -0.06f, 0f), new Vector3(w, 0.12f, d), Quaternion.identity);
            wallMesh.AddBox(new Vector3(0f, -0.06f, hd + 0.85f), new Vector3(w + 0.12f, 0.12f, 1.72f), Quaternion.identity);
            AddCabinCollider(root.transform, "Cabin Floor", new Vector3(0f, -0.10f, 0.42f), new Vector3(w + 0.12f, 0.20f, d + 1.72f));

            // 门廊前方三级宽台阶，保证 CharacterController（stepOffset=0.35）平顺走上木屋
            for (int step = 0; step < 4; step++)
            {
                float sy = -0.16f - step * 0.18f;
                float sz = hd + 1.88f + step * 0.36f;
                wallMesh.AddBox(new Vector3(0f, sy, sz), new Vector3(2.1f, 0.16f, 0.38f), Quaternion.identity);
                AddCabinCollider(root.transform, "Cabin Step " + step, new Vector3(0f, sy, sz), new Vector3(2.1f, 0.16f, 0.38f));
            }

            // 2. 四面实体空心墙体（正门留 1.24m x 2.18m 门洞，前后左右留真实采光窗洞）
            // -- 前墙 (z = +hd)：左窗、中门洞、右窗 --
            const float doorHalf = 0.62f, doorH = 2.18f;
            // 门框两侧实墙段与窗下/窗上墙段
            AddWallSegment(root.transform, wallMesh, "Front Left Outer", new Vector3(-2.45f, h * 0.5f, hd), new Vector3(0.70f, h, t));
            AddWallSegment(root.transform, wallMesh, "Front Left UnderWin", new Vector3(-1.60f, 0.52f, hd), new Vector3(1.00f, 1.04f, t));
            AddWallSegment(root.transform, wallMesh, "Front Left OverWin", new Vector3(-1.60f, 2.40f, hd), new Vector3(1.00f, 0.90f, t));
            AddWallSegment(root.transform, wallMesh, "Front Left Jamb", new Vector3(-0.86f, h * 0.5f, hd), new Vector3(0.48f, h, t));

            AddWallSegment(root.transform, wallMesh, "Front Right Jamb", new Vector3(0.86f, h * 0.5f, hd), new Vector3(0.48f, h, t));
            AddWallSegment(root.transform, wallMesh, "Front Right UnderWin", new Vector3(1.60f, 0.52f, hd), new Vector3(1.00f, 1.04f, t));
            AddWallSegment(root.transform, wallMesh, "Front Right OverWin", new Vector3(1.60f, 2.40f, hd), new Vector3(1.00f, 0.90f, t));
            AddWallSegment(root.transform, wallMesh, "Front Right Outer", new Vector3(2.45f, h * 0.5f, hd), new Vector3(0.70f, h, t));
            // 门洞上方横梁墙
            AddWallSegment(root.transform, wallMesh, "Front Door Header", new Vector3(0f, (doorH + h) * 0.5f, hd), new Vector3(doorHalf * 2f + 0.04f, h - doorH, t));

            // 门框包边
            frameMesh.AddBox(new Vector3(-doorHalf, doorH * 0.5f, hd), new Vector3(0.08f, doorH, t + 0.05f), Quaternion.identity);
            frameMesh.AddBox(new Vector3(doorHalf, doorH * 0.5f, hd), new Vector3(0.08f, doorH, t + 0.05f), Quaternion.identity);
            frameMesh.AddBox(new Vector3(0f, doorH, hd), new Vector3(doorHalf * 2f + 0.14f, 0.08f, t + 0.05f), Quaternion.identity);

            // 前墙左右真窗洞木框与田字窗格（窗洞空透，屋内外互见）
            for (int side = -1; side <= 1; side += 2)
                AddOpenWindowFrame(frameMesh, new Vector3(side * 1.60f, 1.50f, hd), 0.98f, 0.92f, t, true);

            // -- 后墙 (z = -hd)：整面实墙 --
            AddWallSegment(root.transform, wallMesh, "Back Wall", new Vector3(0f, h * 0.5f, -hd), new Vector3(w, h, t));

            // -- 左墙 (x = -hw)：床头侧实墙 --
            AddWallSegment(root.transform, wallMesh, "Left Wall", new Vector3(-hw, h * 0.5f, 0f), new Vector3(t, h, d));

            // -- 右墙 (x = +hw)：带临湖大窗洞 --
            AddWallSegment(root.transform, wallMesh, "Right Front", new Vector3(hw, h * 0.5f, 1.48f), new Vector3(t, h, 1.64f));
            AddWallSegment(root.transform, wallMesh, "Right Back", new Vector3(hw, h * 0.5f, -1.48f), new Vector3(t, h, 1.64f));
            AddWallSegment(root.transform, wallMesh, "Right UnderWin", new Vector3(hw, 0.52f, 0f), new Vector3(t, 1.04f, 1.32f));
            AddWallSegment(root.transform, wallMesh, "Right OverWin", new Vector3(hw, 2.40f, 0f), new Vector3(t, 0.90f, 1.32f));
            AddOpenWindowFrame(frameMesh, new Vector3(hw, 1.50f, 0f), 1.28f, 0.92f, t, false);

            // 3. 门廊木柱 + 双面封闭山墙 + 双坡大屋顶 + 室内木屋梁 + 石砌烟囱与室内壁炉基座
            for (int side = -1; side <= 1; side += 2)
            {
                wallMesh.AddTube(new Vector3(side * (hw - 0.16f), 0f, hd + 1.55f),
                    new Vector3(side * (hw - 0.16f), h, hd + 1.55f), 0.09f, 0.085f, 8);
                AddCabinCollider(root.transform, "Porch Pillar " + side,
                    new Vector3(side * (hw - 0.16f), h * 0.5f, hd + 1.55f), new Vector3(0.22f, h, 0.22f));
            }
            float peakY = h + 1.68f;
            // 前后山墙均做内外双面，进屋抬头看屋顶三角墙也严丝合缝
            wallMesh.AddGable(new Vector3(-hw, h, hd), new Vector3(hw, h, hd), new Vector3(0f, peakY, hd), true);
            wallMesh.AddGable(new Vector3(-hw, h, hd - t * 0.45f), new Vector3(hw, h, hd - t * 0.45f), new Vector3(0f, peakY, hd - t * 0.45f), false);
            wallMesh.AddGable(new Vector3(-hw, h, -hd), new Vector3(hw, h, -hd), new Vector3(0f, peakY, -hd), false);
            wallMesh.AddGable(new Vector3(-hw, h, -hd + t * 0.45f), new Vector3(hw, h, -hd + t * 0.45f), new Vector3(0f, peakY, -hd + t * 0.45f), true);
            // 室内三根原木屋顶横梁
            for (int b = -1; b <= 1; b++)
                frameMesh.AddBox(new Vector3(0f, h - 0.06f, b * 1.45f), new Vector3(w - 0.25f, 0.14f, 0.14f), Quaternion.identity);

            float roofLen = d + 2.55f;
            float roofZ = 0.68f;
            roofMesh.AddBox(new Vector3(-1.62f, h + 0.84f, roofZ), new Vector3(3.85f, 0.16f, roofLen), Quaternion.Euler(0f, 0f, 31f));
            roofMesh.AddBox(new Vector3(1.62f, h + 0.84f, roofZ), new Vector3(3.85f, 0.16f, roofLen), Quaternion.Euler(0f, 0f, -31f));
            roofMesh.AddBox(new Vector3(0f, h + 1.74f, roofZ), new Vector3(0.24f, 0.22f, roofLen + 0.12f), Quaternion.identity);

            // 石砌壁炉基座与穿顶烟囱（右后角）
            stoneMesh.AddBox(new Vector3(1.85f, 0.72f, -1.78f), new Vector3(1.15f, 1.44f, 0.82f), Quaternion.identity);
            stoneMesh.AddBox(new Vector3(1.85f, h + 1.15f, -1.78f), new Vector3(0.72f, 2.8f, 0.72f), Quaternion.identity);
            stoneMesh.AddBox(new Vector3(1.85f, h + 2.58f, -1.78f), new Vector3(0.84f, 0.12f, 0.84f), Quaternion.identity);
            AddCabinCollider(root.transform, "Cabin Hearth", new Vector3(1.85f, 0.72f, -1.78f), new Vector3(1.15f, 1.44f, 0.82f));

            // 4. 活动木门（绕左门框枢轴向室内旋转，靠近自动轻推打开）
            var doorPivot = new GameObject("Cabin Door Pivot").transform;
            doorPivot.SetParent(root.transform, false);
            doorPivot.localPosition = new Vector3(-doorHalf + 0.04f, 0f, hd);
            var doorMesh = new MeshBuilder();
            var doorMetal = new MeshBuilder();
            float doorW = doorHalf * 2f - 0.08f;
            doorMesh.AddBox(new Vector3(doorW * 0.5f, doorH * 0.5f, 0f), new Vector3(doorW, doorH - 0.04f, 0.07f), Quaternion.identity);
            // 门板横木撑与金属门把手
            doorMesh.AddBox(new Vector3(doorW * 0.5f, 0.45f, 0f), new Vector3(doorW - 0.10f, 0.12f, 0.10f), Quaternion.identity);
            doorMesh.AddBox(new Vector3(doorW * 0.5f, 1.65f, 0f), new Vector3(doorW - 0.10f, 0.12f, 0.10f), Quaternion.identity);
            doorMetal.AddBox(new Vector3(doorW - 0.14f, 1.02f, 0f), new Vector3(0.05f, 0.05f, 0.18f), Quaternion.identity);
            AttachChild(doorPivot, "Door Panel", doorMesh, cabinRoof != null ? cabinRoof : bark, true);
            AttachChild(doorPivot, "Door Handle", doorMetal, metal != null ? metal : rock, false);
            // 门板自动顺滑避让，不挂阻挡碰撞体防止开门瞬间顶飞或穿模。
            CabinDoorPivot = doorPivot;

            // 5. 室内木床（左后角，带床头板、床柱、软垫、温暖秋色棉被、枕头与实体碰撞）
            Vector3 bedLocal = new Vector3(-1.52f, 0f, -1.02f);
            const float bedW = 1.42f, bedL = 2.08f;
            // 床框与四根床脚柱
            frameMesh.AddBox(bedLocal + new Vector3(0f, 0.28f, 0f), new Vector3(bedW, 0.16f, bedL), Quaternion.identity);
            frameMesh.AddBox(bedLocal + new Vector3(0f, 0.66f, -bedL * 0.5f + 0.04f), new Vector3(bedW + 0.06f, 0.86f, 0.09f), Quaternion.identity);
            frameMesh.AddBox(bedLocal + new Vector3(0f, 0.44f, bedL * 0.5f - 0.04f), new Vector3(bedW + 0.04f, 0.42f, 0.08f), Quaternion.identity);
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                    frameMesh.AddBox(bedLocal + new Vector3(sx * (bedW * 0.47f), sz < 0f ? 0.58f : 0.36f, sz * (bedL * 0.48f)),
                        new Vector3(0.10f, sz < 0f ? 1.16f : 0.72f, 0.10f), Quaternion.identity);
            // 软床垫 + 白色枕头 + 叠放的暖秋色厚棉被
            linenMesh.AddBox(bedLocal + new Vector3(0f, 0.44f, 0f), new Vector3(bedW - 0.08f, 0.18f, bedL - 0.10f), Quaternion.identity);
            linenMesh.AddBox(bedLocal + new Vector3(0f, 0.59f, -bedL * 0.34f), new Vector3(0.86f, 0.14f, 0.44f), Quaternion.Euler(7f, 0f, 0f));
            blanketMesh.AddBox(bedLocal + new Vector3(0f, 0.54f, 0.24f), new Vector3(bedW - 0.02f, 0.08f, bedL * 0.68f), Quaternion.identity);
            // 棉被垂落两侧床沿
            blanketMesh.AddBox(bedLocal + new Vector3(bedW * 0.49f, 0.42f, 0.24f), new Vector3(0.05f, 0.24f, bedL * 0.66f), Quaternion.identity);
            blanketMesh.AddBox(bedLocal + new Vector3(-bedW * 0.49f, 0.42f, 0.24f), new Vector3(0.05f, 0.24f, bedL * 0.66f), Quaternion.identity);

            var bedAnchor = new GameObject("Cabin Bed").transform;
            bedAnchor.SetParent(root.transform, false);
            bedAnchor.localPosition = bedLocal + new Vector3(0f, 0.48f, 0f);
            var bedCol = bedAnchor.gameObject.AddComponent<BoxCollider>();
            bedCol.center = new Vector3(0f, -0.08f, 0f);
            bedCol.size = new Vector3(bedW + 0.04f, 0.78f, bedL + 0.04f);
            CabinBed = bedAnchor;

            // 醒来时站在床右侧、面向门窗与湖景
            CabinWakePosition = root.transform.TransformPoint(new Vector3(-0.22f, 0.08f, -0.55f));
            CabinWakeRotation = Quaternion.LookRotation(root.transform.TransformDirection(new Vector3(0.18f, 0f, 1f)).normalized, Vector3.up);

            // 6. 床头矮柜 + 暖光床头台灯 + 临窗木桌凳 + 室内编织地毯
            Vector3 nightStand = new Vector3(-0.32f, 0f, -1.85f);
            frameMesh.AddBox(nightStand + Vector3.up * 0.30f, new Vector3(0.54f, 0.60f, 0.48f), Quaternion.identity);
            AddCabinCollider(root.transform, "Nightstand", nightStand + Vector3.up * 0.30f, new Vector3(0.54f, 0.60f, 0.48f));
            // 床头小马灯
            Vector3 lampLocal = nightStand + Vector3.up * 0.74f;
            metalMesh.AddTube(lampLocal + Vector3.down * 0.14f, lampLocal + Vector3.down * 0.08f, 0.08f, 0.06f, 10);
            metalMesh.AddTube(lampLocal + Vector3.up * 0.08f, lampLocal + Vector3.up * 0.14f, 0.09f, 0.03f, 10);
            glowMesh.AddTube(lampLocal + Vector3.down * 0.08f, lampLocal + Vector3.up * 0.08f, 0.055f, 0.052f, 10);

            // 室内柔和暖光点光源（夜晚明亮温馨，白天保留淡淡室内补光不黑死）
            var cabinLightGo = new GameObject("Cabin Interior Light");
            cabinLightGo.transform.SetParent(root.transform, false);
            cabinLightGo.transform.localPosition = new Vector3(0f, 2.25f, -0.35f);
            CabinLampLight = cabinLightGo.AddComponent<Light>();
            CabinLampLight.type = LightType.Point;
            CabinLampLight.color = new Color(1f, 0.78f, 0.46f);
            CabinLampLight.range = 10.5f;
            CabinLampLight.intensity = 1.0f;
            CabinLampLight.shadows = LightShadows.None;

            // 临右窗木桌与小方凳
            Vector3 tablePos = new Vector3(1.88f, 0f, 0.10f);
            frameMesh.AddBox(tablePos + Vector3.up * 0.76f, new Vector3(0.86f, 0.07f, 1.32f), Quaternion.identity);
            foreach (float sx in new[] { -0.36f, 0.36f })
                foreach (float sz in new[] { -0.56f, 0.56f })
                    frameMesh.AddBox(tablePos + new Vector3(sx, 0.37f, sz), new Vector3(0.07f, 0.74f, 0.07f), Quaternion.identity);
            AddCabinCollider(root.transform, "Cabin Table", tablePos + Vector3.up * 0.40f, new Vector3(0.88f, 0.80f, 1.34f));

            Vector3 stoolPos = new Vector3(1.12f, 0f, 0.10f);
            frameMesh.AddBox(stoolPos + Vector3.up * 0.45f, new Vector3(0.40f, 0.06f, 0.40f), Quaternion.Euler(0f, 14f, 0f));
            foreach (float sx in new[] { -0.14f, 0.14f })
                foreach (float sz in new[] { -0.14f, 0.14f })
                    frameMesh.AddBox(stoolPos + new Vector3(sx, 0.22f, sz), new Vector3(0.05f, 0.44f, 0.05f), Quaternion.identity);
            AddCabinCollider(root.transform, "Cabin Stool", stoolPos + Vector3.up * 0.24f, new Vector3(0.42f, 0.48f, 0.42f));

            // 室内中央暖色编织地毯
            rugMesh.AddBox(new Vector3(0.25f, 0.012f, 0.15f), new Vector3(1.95f, 0.02f, 1.45f), Quaternion.identity);

            AttachChild(root.transform, "Cabin Walls", wallMesh, wood, true);
            AttachChild(root.transform, "Cabin Frames", frameMesh, bark, true);
            AttachChild(root.transform, "Cabin Roof", roofMesh, cabinRoof != null ? cabinRoof : bark, true);
            AttachChild(root.transform, "Cabin Stone", stoneMesh, rock, true);
            AttachChild(root.transform, "Cabin Metal", metalMesh, metal != null ? metal : rock, false);
            AttachChild(root.transform, "Cabin Bed Linen", linenMesh, bedLinen != null ? bedLinen : wood, true);
            AttachChild(root.transform, "Cabin Bed Blanket", blanketMesh, bedBlanket != null ? bedBlanket : cabinRoof, true);
            AttachChild(root.transform, "Cabin Rug", rugMesh, cabinRug != null ? cabinRug : rope, false);
            if (NightGlowInstance != null)
            {
                var lGo = AttachChild(root.transform, "Cabin Lamp Glass", glowMesh, NightGlowInstance, false);
                lGo.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        static void AddWallSegment(Transform parent, MeshBuilder mesh, string name, Vector3 center, Vector3 size)
        {
            mesh.AddBox(center, size, Quaternion.identity);
            AddCabinCollider(parent, name, center, size);
        }

        static void AddCabinCollider(Transform parent, string name, Vector3 localCenter, Vector3 localSize)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var col = go.AddComponent<BoxCollider>();
            col.center = localCenter;
            col.size = localSize;
        }

        static void AddOpenWindowFrame(MeshBuilder mesh, Vector3 center, float width, float height, float wallDepth, bool alongX)
        {
            float d = wallDepth + 0.05f;
            const float bar = 0.06f, mullion = 0.04f;
            if (alongX)
            {
                mesh.AddBox(center + Vector3.up * (height * 0.5f), new Vector3(width + bar, bar, d), Quaternion.identity);
                mesh.AddBox(center - Vector3.up * (height * 0.5f), new Vector3(width + bar, bar, d), Quaternion.identity);
                mesh.AddBox(center - Vector3.right * (width * 0.5f), new Vector3(bar, height, d), Quaternion.identity);
                mesh.AddBox(center + Vector3.right * (width * 0.5f), new Vector3(bar, height, d), Quaternion.identity);
                mesh.AddBox(center, new Vector3(width, mullion, mullion), Quaternion.identity);
                mesh.AddBox(center, new Vector3(mullion, height, mullion), Quaternion.identity);
            }
            else
            {
                mesh.AddBox(center + Vector3.up * (height * 0.5f), new Vector3(d, bar, width + bar), Quaternion.identity);
                mesh.AddBox(center - Vector3.up * (height * 0.5f), new Vector3(d, bar, width + bar), Quaternion.identity);
                mesh.AddBox(center - Vector3.forward * (width * 0.5f), new Vector3(d, height, bar), Quaternion.identity);
                mesh.AddBox(center + Vector3.forward * (width * 0.5f), new Vector3(d, height, bar), Quaternion.identity);
                mesh.AddBox(center, new Vector3(mullion, mullion, width), Quaternion.identity);
                mesh.AddBox(center, new Vector3(mullion, height, mullion), Quaternion.identity);
            }
        }

        // ---- 辅助 ----

        static void AddSaggingRope(MeshBuilder builder, Vector3 a, Vector3 b, float sag, float radius)
        {
            const int segs = 10;
            Vector3 prev = a;
            for (int i = 1; i <= segs; i++)
            {
                float t = i / (float)segs;
                Vector3 next = Vector3.Lerp(a, b, t) + Vector3.down * (4f * t * (1f - t) * sag);
                builder.AddTube(prev, next, radius, radius, 6);
                prev = next;
            }
        }

        GameObject AttachChild(Transform parent, string label, MeshBuilder builder, Material material, bool castShadows)
        {
            var go = Spawn(label, builder, material, castShadows);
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

    /// <summary>拼接简单程序化几何体的网格工具，支持可选顶点色（RGB=线性颜色，A=风动权重）。</summary>
    public sealed class MeshBuilder
    {
        public readonly List<Vector3> Vertices = new List<Vector3>();
        public readonly List<Vector2> Uvs = new List<Vector2>();
        public readonly List<Color> Colors = new List<Color>();
        public readonly List<int> Triangles = new List<int>();

        readonly bool useColors;

        public MeshBuilder(bool withColors = false) => useColors = withColors;

        public Mesh ToMesh(string label)
        {
            var mesh = new Mesh { name = label, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(Vertices);
            mesh.SetUVs(0, Uvs);
            if (useColors && Colors.Count == Vertices.Count) mesh.SetColors(Colors);
            mesh.SetTriangles(Triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>写入 sRGB 颜色（自动转为线性写入顶点色），A 通道保存风动权重。</summary>
        public void AddColor(Color srgb, float windWeight)
        {
            if (!useColors) return;
            Color lin = srgb.linear;
            lin.a = windWeight;
            Colors.Add(lin);
        }

        public void AddGridTriangles(int columns, int rows)
        {
            for (int j = 0; j < rows; j++)
            {
                for (int i = 0; i < columns; i++)
                {
                    int a = j * (columns + 1) + i, up = a + columns + 1;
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
            for (int i = 0; i < 4; i++) AddColor(Color.white, 0f);
            AddTriangle(start, start + 1, start + 2);
            AddTriangle(start, start + 2, start + 3);
        }

        /// <summary>两端半径可不同的管子，末端封口。</summary>
        public void AddTube(Vector3 from, Vector3 to, float fromRadius, float toRadius, int sides) =>
            AddColoredTube(from, to, fromRadius, toRadius, sides, Color.white, Color.white, 0f, 0f);

        public void AddColoredTube(Vector3 from, Vector3 to, float fromRadius, float toRadius, int sides,
            Color fromColor, Color toColor, float fromWind, float toWind)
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
                AddColor(fromColor, fromWind);
                AddColor(toColor, toWind);
            }
            int cap = Vertices.Count;
            Vertices.Add(to);
            Uvs.Add(new Vector2(0.5f, length));
            AddColor(toColor, toWind);
            for (int s = 0; s < sides; s++)
            {
                int a = start + s * 2;
                AddTriangle(a, a + 1, a + 3);
                AddTriangle(a, a + 3, a + 2);
                AddTriangle(cap, a + 3, a + 1);
            }
        }

        /// <summary>圆环（用于缠绕麻绳、铁桶箍、抄网框）。</summary>
        public void AddRing(Vector3 center, float majorR, float minorR, int segs, Quaternion? rot = null)
        {
            Quaternion q = rot ?? Quaternion.identity;
            const int tubeSides = 6;
            int start = Vertices.Count;
            for (int i = 0; i <= segs; i++)
            {
                float a = i / (float)segs * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 ringCenter = dir * majorR;
                for (int j = 0; j <= tubeSides; j++)
                {
                    float b = j / (float)tubeSides * Mathf.PI * 2f;
                    Vector3 local = ringCenter + dir * (Mathf.Cos(b) * minorR) + Vector3.up * (Mathf.Sin(b) * minorR);
                    Vertices.Add(center + q * local);
                    Uvs.Add(new Vector2(i / (float)segs * 4f, j / (float)tubeSides));
                    AddColor(Color.white, 0f);
                }
            }
            int stride = tubeSides + 1;
            for (int i = 0; i < segs; i++)
            {
                for (int j = 0; j < tubeSides; j++)
                {
                    int a = start + i * stride + j;
                    int b = a + stride;
                    AddTriangle(a, b, b + 1);
                    AddTriangle(a, b + 1, a + 1);
                }
            }
        }

        /// <summary>带顶底渐变色和风动权重的松树冠层。</summary>
        public void AddColoredCone(Vector3 center, float radius, float height, int sides, float twist,
            System.Random rng, Color topColor, Color rimColor, float windWeight)
        {
            Vector3 top = center + Vector3.up * height;
            var rim = new Vector3[sides];
            for (int s = 0; s < sides; s++)
            {
                float angle = s * Mathf.PI * 2f / sides + twist * Mathf.Deg2Rad;
                float r = radius * (0.78f + 0.4f * (float)rng.NextDouble());
                float drop = radius * 0.3f * (float)rng.NextDouble();
                rim[s] = center + new Vector3(Mathf.Cos(angle) * r, -drop, Mathf.Sin(angle) * r);
            }
            Vector3 under = center + Vector3.up * height * 0.15f;
            for (int s = 0; s < sides; s++)
            {
                Vector3 a = rim[s], b = rim[(s + 1) % sides];
                AddColoredLooseTriangle(top, b, a, topColor, rimColor, rimColor, windWeight * 0.6f, windWeight, windWeight);
                AddColoredLooseTriangle(under, a, b, rimColor * 0.72f, rimColor * 0.85f, rimColor * 0.85f, windWeight * 0.3f, windWeight, windWeight);
            }
        }

        /// <summary>切面低多边形叶簇（与松树硬朗切面风格统一，自然有体积层次，无气球平滑感）。</summary>
        public void AddFacetedFoliage(Vector3 center, Vector3 radii, float seed,
            Color topColor, Color bottomColor, float windMin, float windMax)
        {
            const int rings = 4, sides = 7;
            var grid = new Vector3[rings + 1, sides + 1];
            var cols = new Color[rings + 1, sides + 1];
            var winds = new float[rings + 1, sides + 1];
            for (int r = 0; r <= rings; r++)
            {
                float polar = r * Mathf.PI / rings;
                float upT = Mathf.Cos(polar) * 0.5f + 0.5f;
                for (int s = 0; s <= sides; s++)
                {
                    float angle = (s % sides) * Mathf.PI * 2f / sides + (r % 2) * 0.28f;
                    var dir = new Vector3(Mathf.Sin(polar) * Mathf.Cos(angle), Mathf.Cos(polar), Mathf.Sin(polar) * Mathf.Sin(angle));
                    float bump = 0.70f + 0.56f * Mathf.PerlinNoise(seed + dir.x * 2.1f + 10f, seed + dir.z * 2.1f + dir.y * 1.5f + 10f);
                    grid[r, s] = center + Vector3.Scale(dir, radii) * bump;
                    float shadeNoise = 0.88f + 0.24f * Mathf.PerlinNoise(seed + s * 1.3f, r * 1.7f + 3f);
                    cols[r, s] = Color.Lerp(bottomColor, topColor, upT) * shadeNoise;
                    winds[r, s] = Mathf.Lerp(windMin, windMax, upT);
                }
            }
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < sides; s++)
                {
                    int sn = (s + 1) % sides;
                    // 跳过南北极点处的零面积退化三角形，避免法线归零。
                    if (r > 0)
                        AddColoredLooseTriangle(grid[r, s], grid[r, sn], grid[r + 1, s],
                            cols[r, s], cols[r, sn], cols[r + 1, s], winds[r, s], winds[r, sn], winds[r + 1, s]);
                    if (r < rings - 1)
                        AddColoredLooseTriangle(grid[r, sn], grid[r + 1, sn], grid[r + 1, s],
                            cols[r, sn], cols[r + 1, sn], cols[r + 1, s], winds[r, sn], winds[r + 1, sn], winds[r + 1, s]);
                }
            }
        }

        /// <summary>封闭木屋屋顶下方的三角形山墙。</summary>
        public void AddGable(Vector3 left, Vector3 right, Vector3 peak, bool flip)
        {
            int start = Vertices.Count;
            Vertices.Add(left);
            Vertices.Add(right);
            Vertices.Add(peak);
            Uvs.Add(new Vector2(0f, 0f));
            Uvs.Add(new Vector2(Vector3.Distance(left, right), 0f));
            Uvs.Add(new Vector2(Vector3.Distance(left, right) * 0.5f, peak.y - left.y));
            for (int i = 0; i < 3; i++) AddColor(Color.white, 0f);
            if (flip) AddTriangle(start, start + 1, start + 2);
            else AddTriangle(start, start + 2, start + 1);
        }

        /// <summary>有机蓬松叶球（用于白桦秋叶、垂柳冠与灌木丛）。</summary>
        public void AddFoliageBlob(Vector3 center, Vector3 radii, float seed, int rings, int sides,
            Color topColor, Color bottomColor, float windMin, float windMax)
        {
            int start = Vertices.Count;
            for (int r = 0; r <= rings; r++)
            {
                float polar = r * Mathf.PI / rings;
                float upT = Mathf.Cos(polar) * 0.5f + 0.5f;
                for (int s = 0; s <= sides; s++)
                {
                    float angle = (s % sides) * Mathf.PI * 2f / sides;
                    var dir = new Vector3(Mathf.Sin(polar) * Mathf.Cos(angle), Mathf.Cos(polar), Mathf.Sin(polar) * Mathf.Sin(angle));
                    float bump = 0.74f + 0.48f * Mathf.PerlinNoise(seed + dir.x * 1.7f + 10f, seed + dir.z * 1.7f + dir.y * 1.3f + 10f);
                    Vertices.Add(center + Vector3.Scale(dir, radii) * bump);
                    Uvs.Add(new Vector2(s / (float)sides, r / (float)rings));
                    Color c = Color.Lerp(bottomColor, topColor, upT);
                    AddColor(c, Mathf.Lerp(windMin, windMax, upT));
                }
            }
            int stride = sides + 1;
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < sides; s++)
                {
                    int a = start + r * stride + s, below = a + stride;
                    AddTriangle(a, a + 1, below);
                    AddTriangle(a + 1, below + 1, below);
                }
            }
        }

        /// <summary>带渐变色和风摆权重的芦苇/柳丝叶片。</summary>
        public void AddColoredBlade(Vector3 root, Vector3 tip, Vector3 halfWidth,
            Color rootColor, Color tipColor, float rootWind, float tipWind)
        {
            Vector3 middle = Vector3.Lerp(root, tip, 0.55f);
            middle.y += (tip.y - root.y) * 0.08f;
            Color midColor = Color.Lerp(rootColor, tipColor, 0.52f);
            float midWind = Mathf.Lerp(rootWind, tipWind, 0.45f);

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
            AddColor(rootColor, rootWind);
            AddColor(rootColor, rootWind);
            AddColor(midColor, midWind);
            AddColor(midColor, midWind);
            AddColor(tipColor, tipWind);
            AddTriangle(start, start + 2, start + 3);
            AddTriangle(start, start + 3, start + 1);
            AddTriangle(start + 2, start + 4, start + 3);
        }

        /// <summary>带缺口的圆形荷叶与可选睡莲花朵。</summary>
        public void AddLilyPad(Vector3 center, float radius, float yawDeg, Color padColor, bool hasFlower, Color flowerColor)
        {
            const int segs = 12;
            float yaw = yawDeg * Mathf.Deg2Rad;
            int cIdx = Vertices.Count;
            Vertices.Add(center + Vector3.up * 0.005f);
            Uvs.Add(new Vector2(0.5f, 0.5f));
            AddColor(padColor * 0.78f, 0.04f);

            // 留出 26 度经典荷叶缺口
            float arc = Mathf.PI * 2f - 26f * Mathf.Deg2Rad;
            for (int i = 0; i <= segs; i++)
            {
                float a = yaw + arc * (i / (float)segs);
                Vector3 p = center + new Vector3(Mathf.Cos(a) * radius, 0.012f, Mathf.Sin(a) * radius);
                Vertices.Add(p);
                Uvs.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
                AddColor(padColor * 1.08f, 0.08f);
            }
            for (int i = 0; i < segs; i++)
                AddTriangle(cIdx, cIdx + 1 + i + 1, cIdx + 1 + i);

            if (!hasFlower) return;
            Vector3 fBase = center + Vector3.up * 0.018f;
            float petalLen = radius * 0.36f;
            for (int p = 0; p < 7; p++)
            {
                float a = yaw + p * Mathf.PI * 2f / 7f;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 side = new Vector3(-dir.z, 0f, dir.x) * (petalLen * 0.36f);
                Vector3 tip = fBase + dir * petalLen + Vector3.up * (petalLen * 0.55f);
                AddColoredLooseTriangle(fBase - side * 0.4f, fBase + side * 0.4f, tip,
                    new Color(0.95f, 0.85f, 0.35f), new Color(0.95f, 0.85f, 0.35f), flowerColor, 0.04f, 0.04f, 0.14f);
            }
        }

        /// <summary>用噪声扰动的扁球体作石头，支持自定义顶点颜色。</summary>
        public void AddRock(Vector3 center, float size, float seed) => AddColoredRock(center, size, seed, Color.white);

        public void AddColoredRock(Vector3 center, float size, float seed, Color color)
        {
            const int rings = 7, sides = 11;
            int start = Vertices.Count;
            for (int r = 0; r <= rings; r++)
            {
                float polar = r * Mathf.PI / rings;
                float topFade = Mathf.Lerp(0.72f, 1.12f, Mathf.Cos(polar) * 0.5f + 0.5f);
                for (int s = 0; s <= sides; s++)
                {
                    float angle = (s % sides) * Mathf.PI * 2f / sides;
                    var direction = new Vector3(Mathf.Sin(polar) * Mathf.Cos(angle), Mathf.Cos(polar), Mathf.Sin(polar) * Mathf.Sin(angle));
                    float bump = 0.65f + 0.7f * Mathf.PerlinNoise(seed + direction.x * 1.4f + direction.y + 10f, seed + direction.z * 1.4f + 10f);
                    Vertices.Add(center + Vector3.Scale(direction, new Vector3(1f, 0.6f, 0.85f)) * (size * bump));
                    Uvs.Add(new Vector2(s / (float)sides, r / (float)rings) * size);
                    AddColor(color * topFade, 0f);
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

        void AddColoredLooseTriangle(Vector3 a, Vector3 b, Vector3 c,
            Color ca, Color cb, Color cc, float wa, float wb, float wc)
        {
            int start = Vertices.Count;
            Vertices.Add(a);
            Vertices.Add(b);
            Vertices.Add(c);
            Uvs.Add(new Vector2(0.5f, 1f));
            Uvs.Add(new Vector2(0f, 0f));
            Uvs.Add(new Vector2(1f, 0f));
            AddColor(ca, wa);
            AddColor(cb, wb);
            AddColor(cc, wc);
            AddTriangle(start, start + 1, start + 2);
        }

        public void AddTriangle(int a, int b, int c)
        {
            Triangles.Add(a);
            Triangles.Add(b);
            Triangles.Add(c);
        }
    }
}
