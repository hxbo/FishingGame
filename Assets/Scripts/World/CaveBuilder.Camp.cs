using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fishing.World
{
    /// <summary>岩洞营地：羽绒睡袋、篝火、吊锅、背包、灯具，以及钓台旁的小船和杂物。</summary>
    public sealed partial class CaveBuilder
    {
        // 睡袋配色
        static readonly Color ShellColor = new Color(0.74f, 0.41f, 0.17f);
        static readonly Color FootColor = new Color(0.20f, 0.23f, 0.26f);
        static readonly Color LiningColor = new Color(0.84f, 0.71f, 0.49f);
        static readonly Color PipingColor = new Color(0.12f, 0.13f, 0.15f);

        // 营地配色
        static readonly Color Leather = new Color(0.40f, 0.25f, 0.14f);
        static readonly Color Canvas = new Color(0.36f, 0.39f, 0.27f);
        static readonly Color Iron = new Color(0.20f, 0.20f, 0.21f);
        static readonly Color Bark = new Color(0.33f, 0.25f, 0.18f);
        static readonly Color FreshCut = new Color(0.76f, 0.59f, 0.38f);

        /// <summary>营地各材质的网格，最后一次生成。</summary>
        sealed class CampMeshes
        {
            public readonly MeshBuilder Fabric = new MeshBuilder(true);
            public readonly MeshBuilder Rough = new MeshBuilder(true);
            public readonly MeshBuilder Props = new MeshBuilder(true);
            public readonly MeshBuilder Planks = new MeshBuilder(true);
            public readonly MeshBuilder Metal = new MeshBuilder(true);
            public readonly MeshBuilder Rope = new MeshBuilder(true);
            public readonly MeshBuilder Stone = new MeshBuilder(true);
            public readonly MeshBuilder Glow = new MeshBuilder(true);
            public readonly MeshBuilder Ember = new MeshBuilder(true);
        }

        Transform camp;
        Vector3 fireCenter;

        public Light CampLanternLight { get; private set; }

        /// <summary>营地局部坐标处的地面高度。</summary>
        float CampGround(float x, float z)
        {
            Vector3 p = camp.TransformPoint(new Vector3(x, 0f, z));
            return FloorHeight(p.x, p.z) - camp.position.y;
        }

        Vector3 OnGround(float x, float z, float lift = 0f) => new Vector3(x, CampGround(x, z) + lift, z);

        void BuildCampsiteAndSleepingBag()
        {
            const float sx = -3.4f, sz = -6.8f;
            camp = new GameObject("Cave Campsite").transform;
            camp.SetParent(transform, false);
            camp.position = new Vector3(sx, FloorHeight(sx, sz), sz);
            camp.rotation = Quaternion.Euler(0f, 22f, 0f);

            var m = new CampMeshes();
            AddGroundsheet(m.Rough);
            BuildSleepingBag();
            BuildCampfire(m);
            AddCrate(m, new Vector3(-0.98f, 0f, 0.74f), -15f, 0.62f, 0.44f, 0.46f);
            AddLocalCollider(camp, "Supply Crate Col", OnGround(-0.98f, 0.74f, 0.23f), new Vector3(0.70f, 0.50f, 0.58f));
            AddCrateTop(m);
            AddBackpack(m, OnGround(-1.02f, 0.02f), 205f);
            AddLocalCollider(camp, "Backpack Col", OnGround(-1.02f, 0.02f, 0.25f), new Vector3(0.44f, 0.5f, 0.36f));
            AddBoots(m, -0.72f, -0.72f);
            AddSeats(m);
            AddFirewood(m);
            AddMiningTools(m);
            AddLanternLine(m);

            Attach(camp, "Camp Fabric", m.Fabric, sleepingBagMat, true);
            Attach(camp, "Camp Canvas", m.Rough, campMat, true);
            Attach(camp, "Camp Props", m.Props, campProp, true);
            Attach(camp, "Camp Planks", m.Planks, wood, true);
            Attach(camp, "Camp Metal", m.Metal, metal, true);
            Attach(camp, "Camp Rope", m.Rope, rope, true);
            Attach(camp, "Camp Stones", m.Stone, DryStone(), true);
            AttachGlow(camp, "Camp Lantern Glass", m.Glow, lampGlass != null ? lampGlass : WarmGlowInstance);
            if (WarmGlowInstance != null)
            {
                var ember = new Material(WarmGlowInstance);
                ember.SetColor("_BaseColor", new Color(0.12f, 0.03f, 0.01f));
                ember.SetColor("_EmissionColor", new Color(1f, 0.24f, 0.04f) * 2.4f);
                created.Add(ember);
                AttachGlow(camp, "Camp Embers", m.Ember, ember);
            }
        }

        void AttachGlow(Transform parent, string label, MeshBuilder mesh, Material material)
        {
            if (material == null) return;
            Attach(parent, label, mesh, material, false).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        Material dryStone;

        /// <summary>火塘的石头被烤干了，没有苔藓和水光。</summary>
        Material DryStone()
        {
            if (dryStone != null) return dryStone;
            dryStone = new Material(caveRock) { name = "Dry Stone" };
            dryStone.SetFloat("_Moss", 0f);
            dryStone.SetFloat("_Wetness", 0f);
            dryStone.SetFloat("_DetailScale", 1.3f);
            created.Add(dryStone);
            return dryStone;
        }

        // ---- 睡袋 ----

        /// <summary>睡袋轮廓的半宽。z 从脚端 -1 到头端 1，肩部最宽。</summary>
        static float BagWidth(float z)
        {
            float w = Mathf.Lerp(0.285f, 0.405f, CaveShapes.Smooth(-0.95f, 0.18f, z));
            w = Mathf.Lerp(w, 0.30f, CaveShapes.Smooth(0.36f, 0.86f, z));
            if (z < -0.82f) w *= Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow((-0.82f - z) / 0.18f, 2.6f)));
            if (z > 0.70f) w *= Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow((z - 0.70f) / 0.30f, 2.2f)));
            return w;
        }

        /// <summary>绗缝间隔（米），羽绒格的宽度。</summary>
        const float Baffle = 0.148f;
        /// <summary>上层被面从脚端盖到这里，再往上敞开。</summary>
        const float BagFoot = -0.985f, BagOpening = 0.30f;

        /// <summary>
        /// 上层被面上的一点。q 从 0（脚端）到 1（敞口），u 从 -1 到 1 横跨睡袋。
        /// seam 返回到最近一条绗缝线的距离，puff 返回鼓起程度。
        /// </summary>
        static Vector3 BagCover(float q, float u, float lift, out float seam, out float puff, out float along)
        {
            float length = BagOpening - BagFoot;
            float run = q * length;
            float rows = Mathf.Round(length / Baffle);
            float cell = q * rows;
            float phase = cell - Mathf.Floor(cell);
            seam = Mathf.Min(phase, 1f - phase) * length / rows;
            puff = Mathf.Pow(Mathf.Sin(phase * Mathf.PI), 0.55f);

            // 绗缝线中间朝头部拱起一点，像真的被面那样。
            float z = BagFoot + run + (1f - u * u) * 0.045f * CaveShapes.Smooth(0f, 0.2f, q);
            float width = BagWidth(z) * 0.985f;
            // 脚部塞得最鼓，腰部没人睡时塌下去一些。
            float height = Mathf.Lerp(0.185f, 0.125f, CaveShapes.Smooth(-0.80f, -0.10f, z)) + 0.035f * CaveShapes.Smooth(-0.05f, 0.30f, z);
            if (z < -0.80f) height *= Mathf.Sqrt(Mathf.Max(0.02f, 1f - Mathf.Pow((-0.80f - z) / 0.19f, 2f)));
            height *= 0.86f + 0.28f * CaveShapes.Noise3(z * 2.6f + 3f, u * 1.6f, 7f);

            float theta = (1f - u) * Mathf.PI * 0.5f;
            float c = Mathf.Cos(theta), s = Mathf.Sin(theta);
            float x = width * Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 0.80f);
            float y = 0.068f + height * Mathf.Pow(Mathf.Max(0f, s), 0.72f);
            along = -theta * (width + height) * 0.62f;

            // 缝线把被面勒下去，线两侧挤出细密的放射状褶皱。
            float pull = (1f - puff) * 0.031f;
            float pucker = Mathf.Sin(along * 128f + CaveShapes.Noise3(along * 9f, cell, 2f) * 7f) * 0.0034f * Mathf.Exp(-seam * 46f) * Mathf.Clamp01(seam * 260f);
            float crease = (CaveShapes.Ridge(new Vector3(x * 9f, z * 7f, 3f)) - 0.5f) * 0.010f * puff;
            var normal = new Vector3(c * 0.75f, Mathf.Max(0.25f, s), 0f).normalized;
            return new Vector3(x, y, z) + normal * (lift - pull + pucker + crease);
        }

        void BuildSleepingBag()
        {
            // 地面朝湖面微微倾斜，睡袋整体贴着坡度放。
            float slopeZ = (CampGround(0f, 0.9f) - CampGround(0f, -0.9f)) / 1.8f;
            float slopeX = (CampGround(0.4f, 0f) - CampGround(-0.4f, 0f)) / 0.8f;
            var up = new Vector3(-slopeX, 1f, -slopeZ).normalized;
            float lift = 0f;
            for (float z = -1f; z <= 1f; z += 0.25f)
                for (float x = -0.45f; x <= 0.45f; x += 0.45f)
                    lift = Mathf.Max(lift, CampGround(x, z) - slopeX * x - slopeZ * z);

            Transform bag = new GameObject("Cave SleepingBag").transform;
            bag.SetParent(camp, false);
            bag.localRotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(Vector3.forward, up), up);
            bag.localPosition = up * (lift + 0.012f) + bag.localRotation * new Vector3(0f, 0.22f, 0f);
            // 交互按这个物体的位置和碰撞体判断，与 CabinSleep 共用。
            var body = bag.gameObject.AddComponent<BoxCollider>();
            body.center = new Vector3(0f, -0.08f, 0f);
            body.size = new Vector3(0.96f, 0.30f, 2.16f);
            SleepingBag = bag;

            // 睡醒后站在睡袋和篝火之间，离火塘留出一个身位。
            WakePosition = camp.TransformPoint(OnGround(0.92f, -0.62f, 0.12f));
            WakeRotation = Quaternion.LookRotation(Flat(camp.TransformDirection(new Vector3(0.35f, 0f, 1f))).normalized, Vector3.up);

            var shape = new GameObject("Shape").transform;
            shape.SetParent(bag, false);
            shape.localPosition = new Vector3(0f, -0.22f, 0f);

            var pad = new MeshBuilder(true);
            var shell = new MeshBuilder(true);
            var pillow = new MeshBuilder(true);
            var trim = new MeshBuilder(true);
            var zip = new MeshBuilder(true);
            AddPad(pad);
            AddBagBase(shell);
            AddBagCover(shell);
            AddBagTrim(trim, zip);
            pillow.AddCushion(new Vector3(0.01f, 0.142f, 0.665f), Quaternion.Euler(-5f, 7f, 2f), new Vector3(0.215f, 0.068f, 0.142f), 3.4f, 0.55f, 26, 72,
                new Color(0.83f, 0.81f, 0.74f), new Color(0.62f, 0.60f, 0.54f), PillowDent);

            Attach(shape, "Sleeping Pad", pad, campMat, true);
            Attach(shape, "Sleeping Bag", shell, sleepingBagMat, true);
            Attach(shape, "Camp Pillow", pillow, campMat, true);
            Attach(shape, "Bag Trim", trim, campProp, false);
            Attach(shape, "Bag Zipper", zip, metal, false);
        }

        static float PillowDent(Vector3 d)
        {
            float dent = d.y > 0f ? -0.020f * Mathf.Exp(-(d.x * d.x * 2.2f + d.z * d.z * 3f)) : 0f;
            // 四角的褶子朝中间收。
            float corner = Mathf.Abs(d.x * d.z);
            float fold = Mathf.Sin(Mathf.Atan2(d.z, d.x) * 26f) * 0.0045f * CaveShapes.Smooth(0.3f, 0.8f, corner);
            return dent + fold + (CaveShapes.Noise3(d * 3.1f + Vector3.one * 5f) - 0.5f) * 0.012f;
        }

        /// <summary>充气防潮垫：横向气室，圆角。</summary>
        static void AddPad(MeshBuilder m)
        {
            const int columns = 44, rows = 216;
            const float halfX = 0.475f, halfZ = 1.075f, corner = 0.13f, thick = 0.052f;
            var color = new Color(0.17f, 0.33f, 0.36f);
            for (int j = 0; j <= rows; j++)
            {
                float z = Mathf.Lerp(-halfZ, halfZ, j / (float)rows);
                float into = Mathf.Max(0f, Mathf.Abs(z) - (halfZ - corner));
                float reach = halfX - corner + Mathf.Sqrt(Mathf.Max(0f, corner * corner - into * into));
                for (int i = 0; i <= columns; i++)
                {
                    float u = i / (float)columns * 2f - 1f;
                    // 边缘加密，圆边才顺滑。
                    u = Mathf.Sign(u) * (1f - Mathf.Pow(1f - Mathf.Abs(u), 1.5f));
                    float x = u * reach;
                    float edge = Mathf.Min(reach - Mathf.Abs(x), halfZ - Mathf.Abs(z));
                    float round = Mathf.Sqrt(1f - Mathf.Pow(1f - Mathf.Clamp01(edge / 0.030f), 2f));
                    float chamber = Mathf.Repeat(z / 0.072f + 0.5f, 1f);
                    float ridge = Mathf.Pow(Mathf.Sin(chamber * Mathf.PI), 0.6f);
                    float inner = CaveShapes.Smooth(0.035f, 0.06f, edge);
                    float y = thick * round - (1f - ridge) * 0.014f * inner;
                    m.Vertex(new Vector3(x, y, z), color * (0.85f + 0.2f * ridge), (1f - ridge) * 0.35f * inner + (1f - round) * 0.5f);
                }
            }
            m.StitchGrid(0, columns, rows);
        }

        /// <summary>下层：外壁鼓起，头部围成兜帽，里面是米色内衬。</summary>
        static void AddBagBase(MeshBuilder m)
        {
            const int sides = 220;
            (float k, float y, bool inside)[] profile =
            {
                (0.90f, 0.02f, false), (0.99f, 0.10f, false), (1.045f, 0.28f, false), (1.06f, 0.50f, false), (1.045f, 0.74f, false), (1.00f, 0.92f, false),
                (0.955f, 1.00f, false), (0.905f, 0.97f, true), (0.865f, 0.82f, true), (0.835f, 0.60f, true), (0.80f, 0.36f, true), (0.74f, 0.16f, true),
                (0.62f, 0.06f, true), (0.42f, 0.03f, true), (0.20f, 0.02f, true), (0f, 0.02f, true),
            };
            var outline = new Vector2[sides];
            var run = new float[sides];
            for (int s = 0; s < sides; s++)
            {
                float t = s * Mathf.PI * 2f / sides, z = Mathf.Sin(t);
                outline[s] = new Vector2(Mathf.Sign(Mathf.Cos(t)) * BagWidth(z * 0.9995f), z);
                if (s > 0) run[s] = run[s - 1] + Vector2.Distance(outline[s], outline[s - 1]);
            }
            float total = run[sides - 1] + Vector2.Distance(outline[sides - 1], outline[0]);
            float cells = Mathf.Round(total / Baffle);

            int start = m.Vertices.Count;
            foreach (var p in profile)
            {
                for (int s = 0; s < sides; s++)
                {
                    float phase = Mathf.Repeat(run[s] / total * cells, 1f);
                    float puff = Mathf.Pow(Mathf.Sin(phase * Mathf.PI), 0.55f);
                    float seam = Mathf.Min(phase, 1f - phase) * total / cells;
                    float z = outline[s].y;
                    float hood = CaveShapes.Smooth(0.46f, 0.92f, z);
                    float rim = Mathf.Lerp(0.098f, 0.215f, hood), bed = 0.060f;
                    var spine = new Vector2(0f, Mathf.Clamp(z, -0.74f, 0.62f));
                    Vector2 at = spine + (outline[s] - spine) * p.k;
                    // 兜帽朝脸的方向微微收拢。
                    if (p.y > 0.5f) at.y -= hood * (p.y - 0.5f) * 0.09f;
                    float y = p.inside ? Mathf.Lerp(bed, rim, p.y) : rim * p.y;
                    // 中线两侧要对得上，越靠中间勒得越浅。
                    float side = Mathf.Clamp01(Mathf.Abs(p.k - 0.55f) * 2.2f) * Mathf.Clamp01(p.k * 3f);
                    Vector2 outward = (outline[s] - spine).normalized;
                    float squeeze = (1f - puff) * 0.017f * side * (p.inside ? -0.7f : 1f);
                    at -= outward * squeeze;
                    y -= (1f - puff) * 0.012f * Mathf.Clamp01(p.y * 1.5f);
                    if (p.k < 0.8f) y += (CaveShapes.Noise3(at.x * 11f, at.y * 8f, 4f) - 0.5f) * 0.016f;
                    Color c = p.inside ? LiningColor : Color.Lerp(ShellColor, FootColor, CaveShapes.Smooth(-0.70f, -0.72f, z));
                    float shade = (1f - puff) * 0.30f + (p.inside ? 0.30f * CaveShapes.Smooth(0.35f, 0.05f, z) + 0.12f : 0.40f * (1f - p.y));
                    m.Vertex(new Vector3(at.x, y, at.y), c, Mathf.Clamp01(shade), new Vector2(p.k * 0.4f + y, seam));
                }
            }
            m.StitchRings(start, profile.Length, sides);
        }

        /// <summary>上层：横向绗缝的羽绒被面，敞口处翻折，露出内衬。</summary>
        static void AddBagCover(MeshBuilder m)
        {
            float rowsOfDown = Mathf.Round((BagOpening - BagFoot) / Baffle);
            int rows = (int)rowsOfDown * 16;
            const int columns = 132;

            int start = m.Vertices.Count;
            for (int j = 0; j <= rows; j++)
            {
                float q = j / (float)rows;
                for (int i = 0; i <= columns; i++)
                {
                    float u = 1f - i / (float)columns * 2f;
                    Vector3 p = BagCover(q, u, 0f, out float seam, out float puff, out float along);
                    Color c = Color.Lerp(ShellColor, FootColor, CaveShapes.Smooth(2.02f, 1.98f, q * rowsOfDown));
                    float shade = (1f - puff) * 0.34f + 0.40f * Mathf.Pow(Mathf.Abs(u), 14f);
                    m.Vertex(p, c, shade, new Vector2(along, seam));
                }
            }
            m.StitchGrid(start, columns, rows, true);

            // 被面的里子，从敞口往里看得到。取样行与外层一致，绗缝勒下去的地方才不会穿出来。
            int inner = rows * 4 / 9;
            start = m.Vertices.Count;
            for (int j = 0; j <= inner; j++)
            {
                float q = (rows - inner + j) / (float)rows;
                for (int i = 0; i <= columns; i++)
                {
                    float u = 1f - i / (float)columns * 2f;
                    Vector3 p = BagCover(q, u, -0.018f * CaveShapes.Smooth(1f, 0.97f, q), out _, out _, out _);
                    m.Vertex(p, LiningColor, Mathf.Lerp(0.92f, 0.30f, j / (float)inner));
                }
            }
            m.StitchGrid(start, columns, inner);

            // 翻折的一角：先向上卷过一个小圆弧，再贴着被面往脚端铺，右侧翻得更开。
            const int fold = 46;
            const float roll = 0.027f;
            float length = BagOpening - BagFoot;
            start = m.Vertices.Count;
            for (int j = 0; j <= fold; j++)
            {
                for (int i = 0; i <= columns; i++)
                {
                    float u = 1f - i / (float)columns * 2f;
                    float reach = FoldReach(u);
                    float s = j / (float)fold * (Mathf.PI * roll + reach);
                    Vector3 p;
                    float seam = 1f;
                    if (s < Mathf.PI * roll)
                    {
                        Vector3 edge = BagCover(1f, u, 0f, out _, out _, out _);
                        float a = s / roll;
                        p = edge + FoldNormal(u) * (roll * (1f - Mathf.Cos(a))) + Vector3.forward * (roll * Mathf.Sin(a));
                    }
                    else
                    {
                        float back = s - Mathf.PI * roll;
                        float end = reach - back;
                        // 末端是包边，落回被面上。
                        float height = roll * 2f * Mathf.Sqrt(Mathf.Clamp01(end / 0.034f + 0.05f)) * Mathf.Lerp(1f, 0.72f, back / Mathf.Max(0.01f, reach));
                        p = BagCover(1f - back / length, u, height + 0.004f, out _, out _, out _);
                        p.y += (CaveShapes.Noise3(p.x * 8f, p.z * 9f, 1f) - 0.5f) * 0.014f;
                        seam = Mathf.Abs(end - 0.026f);
                    }
                    m.Vertex(p, LiningColor * (0.94f + 0.12f * CaveShapes.Noise3(p * 14f)), 0.30f * Mathf.Pow(Mathf.Abs(u), 8f), new Vector2(p.x, seam));
                }
            }
            // 翻过来之后朝上的是里子，绕序与外层相反。
            m.StitchGrid(start, columns, fold);
        }

        static float FoldReach(float u) => 0.15f + 0.30f * CaveShapes.Smooth(-0.55f, 1.0f, u);

        static Vector3 FoldNormal(float u)
        {
            float theta = (1f - u) * Mathf.PI * 0.5f;
            return new Vector3(Mathf.Cos(theta) * 0.75f, Mathf.Max(0.25f, Mathf.Sin(theta)), 0f).normalized;
        }

        /// <summary>包边、拉链、兜帽抽绳和品牌标。</summary>
        static void AddBagTrim(MeshBuilder trim, MeshBuilder zip)
        {
            float length = BagOpening - BagFoot;
            var path = new List<Vector3>();
            // 翻折边缘的深色包边。
            for (int i = 0; i <= 60; i++)
            {
                float u = Mathf.Lerp(0.985f, -0.985f, i / 60f);
                path.Add(BagCover(1f - FoldReach(u) / length, u, 0.012f, out _, out _, out _));
            }
            trim.AddCord(path, 0.0052f, 0.0052f, 7, PipingColor);

            // 右侧拉链：布带、两排链牙、拉头和拉绳。从被面翻开的地方起往脚端走。
            path.Clear();
            for (int i = 0; i <= 90; i++)
            {
                float z = Mathf.Lerp(BagOpening - FoldReach(1f) + 0.02f, -0.86f, i / 90f);
                path.Add(new Vector3(BagWidth(z) * 1.020f, 0.080f, z));
            }
            trim.AddCord(path, 0.0085f, 0.0085f, 8, PipingColor, 0.7f);
            for (int i = 0; i < 128; i++)
            {
                float t = i / 128f * (path.Count - 1);
                int k = Mathf.Min((int)t, path.Count - 2);
                Vector3 p = Vector3.Lerp(path[k], path[k + 1], t - k), ahead = (path[k + 1] - path[k]).normalized;
                Vector3 side = Vector3.Cross(Vector3.up, ahead).normalized;
                Vector3 face = side.x > 0f ? side : -side;
                zip.AddBevelBox(p + face * 0.0075f + Vector3.up * (i % 2 == 0 ? 0.0022f : -0.0022f), new Vector3(0.0045f, 0.0052f, 0.0036f), Quaternion.LookRotation(ahead), 0.001f, Color.white);
            }
            Vector3 head = path[2] + new Vector3(0.015f, 0.002f, 0f);
            zip.AddBevelBox(head, new Vector3(0.010f, 0.017f, 0.024f), Quaternion.identity, 0.003f, Color.white);
            trim.AddCord(new[] { head + new Vector3(0.004f, -0.004f, 0.008f), head + new Vector3(0.018f, -0.018f, 0.022f), head + new Vector3(0.022f, -0.042f, 0.034f), head + new Vector3(0.025f, -0.060f, 0.050f) },
                0.0032f, 0.0042f, 6, new Color(0.86f, 0.62f, 0.16f));

            // 兜帽抽绳，两端带调节扣。
            for (int side = -1; side <= 1; side += 2)
            {
                float z = 0.50f;
                var from = new Vector3(side * BagWidth(z) * 0.93f, 0.118f, z);
                var end = new Vector3(side * 0.225f, 0.108f, 0.365f);
                trim.AddCord(new[] { from, Vector3.Lerp(from, end, 0.35f) + new Vector3(0f, 0.012f, -0.022f), Vector3.Lerp(from, end, 0.7f) + new Vector3(0f, 0f, -0.018f), end }, 0.0030f, 0.0030f, 6, new Color(0.86f, 0.62f, 0.16f));
                trim.AddCushion(Vector3.Lerp(from, end, 0.66f) + new Vector3(0f, 0.004f, -0.018f), Quaternion.identity, new Vector3(0.010f, 0.008f, 0.014f), 3f, 0f, 6, 10, PipingColor, PipingColor);
            }

            // 脚部的缝制标牌。
            Vector3 badge = BagCover(0.80f, -0.42f, 0f, out _, out _, out _);
            Vector3 across = BagCover(0.80f, -0.32f, 0f, out _, out _, out _) - badge, down = badge - BagCover(0.76f, -0.42f, 0f, out _, out _, out _);
            Quaternion lie = Quaternion.LookRotation(down.normalized, Vector3.Cross(down, across).normalized);
            trim.AddBevelBox(badge + lie * Vector3.up * 0.006f, new Vector3(0.085f, 0.004f, 0.042f), lie, 0.0015f, Leather * 1.3f);
        }

        // ---- 地布、篝火 ----

        /// <summary>铺在石台上的帆布，贴着地面起伏，边缘有压痕和卷边。</summary>
        void AddGroundsheet(MeshBuilder m)
        {
            const int columns = 70, rows = 100;
            var color = new Color(0.34f, 0.31f, 0.23f);
            int start = m.Vertices.Count;
            for (int j = 0; j <= rows; j++)
            {
                for (int i = 0; i <= columns; i++)
                {
                    float u = i / (float)columns * 2f - 1f, v = j / (float)rows * 2f - 1f;
                    float ragged = 1f + 0.018f * (CaveShapes.Noise3(u * 3f, v * 3f, 2f) - 0.5f);
                    float x = u * 0.86f * ragged - 0.03f, z = v * 1.42f * ragged - 0.02f;
                    float edge = Mathf.Max(Mathf.Abs(u), Mathf.Abs(v));
                    // 折叠时留下的十字压痕，加上随意的细皱。
                    float crease = Mathf.Exp(-Mathf.Abs(u) * 26f) + Mathf.Exp(-Mathf.Abs(Mathf.Abs(v) - 0.5f) * 34f);
                    float wrinkle = (CaveShapes.Ridge(new Vector3(x * 3.4f, z * 3.4f, 1f)) - 0.35f) * 0.016f;
                    float curl = CaveShapes.Smooth(0.93f, 1f, edge) * 0.022f * CaveShapes.Noise3(x * 2.1f, z * 2.1f, 6f);
                    float under = Mathf.Max(Mathf.Abs(x) / 0.62f, Mathf.Abs(z) / 1.22f);
                    float free = CaveShapes.Smooth(0.86f, 1.05f, under);
                    float y = CampGround(x, z) + 0.004f + (wrinkle + crease * 0.006f + curl) * free;
                    m.Vertex(new Vector3(x, y, z), color * (0.88f + 0.24f * CaveShapes.Noise3(x * 1.6f, z * 1.6f, 3f)), 0.42f * (1f - free),
                        new Vector2(x + z, Mathf.Abs(1f - edge) * 0.9f + 0.0f > 0.03f ? Mathf.Abs((1f - edge) * 0.9f - 0.03f) : Mathf.Abs(0.03f - (1f - edge) * 0.9f)));
                }
            }
            m.StitchGrid(start, columns, rows);
        }

        void BuildCampfire(CampMeshes m)
        {
            Vector3 fire = OnGround(1.75f, 0.55f);
            fireCenter = camp.TransformPoint(fire);

            // 石圈：大小不一，内侧被熏黑。
            const int stones = 11;
            for (int k = 0; k < stones; k++)
            {
                float a = k * Mathf.PI * 2f / stones + Range(-0.07f, 0.07f), size = Range(0.105f, 0.155f);
                float x = fire.x + Mathf.Cos(a) * 0.46f, z = fire.z + Mathf.Sin(a) * 0.46f;
                Color c = Color.Lerp(StoneDark, StoneLight, Range(0.2f, 0.9f));
                m.Stone.AddBoulder(new Vector3(x, CampGround(x, z) + size * 0.38f, z), new Vector3(size, size * Range(0.62f, 0.95f), size * Range(0.75f, 0.95f)), k * 7.3f, 20, 30, c * 0.45f, c * 0.78f);
            }
            // 灰烬和焦土。
            int ash = m.Stone.Vertices.Count;
            const int ashRows = 9, ashSides = 40;
            for (int r = 0; r < ashRows; r++)
            {
                float k = 1f - r / (float)(ashRows - 1) * 0.97f;
                for (int s = 0; s < ashSides; s++)
                {
                    float a = s * Mathf.PI * 2f / ashSides, x = fire.x + Mathf.Cos(a) * 0.62f * k, z = fire.z + Mathf.Sin(a) * 0.62f * k;
                    float mound = 0.045f * CaveShapes.Smooth(0.62f, 0.1f, k) + 0.012f * CaveShapes.Noise3(x * 14f, z * 14f, 0f);
                    Color c = Color.Lerp(new Color(0.10f, 0.09f, 0.085f), new Color(0.46f, 0.44f, 0.42f), CaveShapes.Smooth(0.5f, 0.15f, k) * CaveShapes.Noise3(x * 11f, z * 11f, 5f));
                    m.Stone.Vertex(new Vector3(x, CampGround(x, z) + 0.004f + mound, z), c);
                }
            }
            m.Stone.StitchRings(ash, ashRows, ashSides);

            // 井字形架起的木柴，朝中心一端烧焦，下面压着炭火。
            for (int l = 0; l < 7; l++)
            {
                Quaternion turn = Quaternion.Euler(0f, l * 51.4f + Range(-9f, 9f), 0f);
                Vector3 outer = fire + turn * new Vector3(0f, 0.075f + 0.012f * l, 0.36f), inner = fire + turn * new Vector3(0.03f, 0.15f + 0.016f * l, -0.10f);
                AddLog(m.Props, outer, inner, Range(0.034f, 0.048f), l * 3.3f, Bark, new Color(0.055f, 0.050f, 0.048f));
            }
            for (int k = 0; k < 26; k++)
            {
                float a = Range(0f, Mathf.PI * 2f), away = Range(0.02f, 0.23f), s = Range(0.018f, 0.042f);
                m.Ember.AddBoulder(fire + new Vector3(Mathf.Cos(a) * away, 0.045f + Range(0f, 0.03f), Mathf.Sin(a) * away), new Vector3(s, s * 0.7f, s), k * 2.1f, 6, 8, Color.white, Color.white);
            }

            // 三脚架吊锅。
            Vector3 apex = fire + new Vector3(0f, 1.34f, 0f);
            for (int k = 0; k < 3; k++)
            {
                float a = k * Mathf.PI * 2f / 3f + 0.45f;
                float x = fire.x + Mathf.Cos(a) * 0.70f, z = fire.z + Mathf.Sin(a) * 0.70f;
                var foot = new Vector3(x, CampGround(x, z) - 0.03f, z);
                AddLog(m.Props, foot, apex + (apex - foot).normalized * 0.13f + new Vector3(Mathf.Cos(a + 2f), 0f, Mathf.Sin(a + 2f)) * 0.022f, 0.021f, 20f + k, Bark, Bark * 0.8f);
            }
            for (int k = 0; k < 4; k++) m.Rope.AddRing(apex + Vector3.up * (k * 0.014f - 0.02f), 0.046f, 0.008f, 14, Quaternion.Euler(k * 9f - 12f, k * 40f, 7f));
            Vector3 pot = fire + Vector3.up * 0.60f;
            for (int k = 0; k < 13; k++)
                m.Metal.AddRing(Vector3.Lerp(apex, pot + Vector3.up * 0.30f, k / 12f), 0.013f, 0.0032f, 8, Quaternion.Euler(90f, k % 2 * 90f, 0f));
            Color[] soot = { new Color(0.07f, 0.065f, 0.06f), new Color(0.08f, 0.075f, 0.07f), new Color(0.12f, 0.115f, 0.11f), new Color(0.16f, 0.155f, 0.15f) };
            m.Props.AddLathe(pot, Quaternion.identity, new[]
            {
                new Vector2(0.001f, 0f), new Vector2(0.080f, 0.004f), new Vector2(0.122f, 0.035f), new Vector2(0.136f, 0.085f), new Vector2(0.132f, 0.140f), new Vector2(0.126f, 0.156f),
                new Vector2(0.137f, 0.162f), new Vector2(0.136f, 0.169f), new Vector2(0.120f, 0.167f), new Vector2(0.117f, 0.130f), new Vector2(0.112f, 0.118f),
            }, 32, soot);
            int soup = m.Props.Vertices.Count;
            for (int s = 0; s < 24; s++) m.Props.Vertex(pot + new Vector3(Mathf.Cos(s * Mathf.PI / 12f) * 0.119f, 0.128f, Mathf.Sin(s * Mathf.PI / 12f) * 0.119f), new Color(0.52f, 0.30f, 0.12f));
            m.Props.CapRing(soup, 24, m.Props.Vertex(pot + Vector3.up * 0.130f, new Color(0.66f, 0.42f, 0.18f)), true);
            var bail = new Vector3[13];
            for (int k = 0; k < bail.Length; k++)
            {
                float a = Mathf.PI * k / (bail.Length - 1);
                bail[k] = pot + new Vector3(Mathf.Cos(a) * 0.136f, 0.150f + Mathf.Sin(a) * 0.155f, 0f);
            }
            m.Metal.AddCord(bail, 0.0045f, 0.0045f, 7, Color.white);

            AddLocalCollider(camp, "Campfire Col", fire + Vector3.up * 0.25f, new Vector3(1.05f, 0.55f, 1.05f));

            var glow = new GameObject("Campfire Light");
            glow.transform.SetParent(camp, false);
            glow.transform.localPosition = fire + new Vector3(0.05f, 0.98f, 0.05f);
            CampFireLight = glow.AddComponent<Light>();
            CampFireLight.type = LightType.Point;
            CampFireLight.color = new Color(1f, 0.58f, 0.25f);
            CampFireLight.range = 20f;
            CampFireLight.intensity = 6.5f;
            CampFireLight.shadows = LightShadows.None;

            if (flame == null) return;
            var flames = new MeshBuilder(true);
            for (int k = 0; k < 11; k++)
            {
                float a = k * 2.399f, away = Mathf.Sqrt(k / 11f) * 0.17f;
                AddSheet(flames, fireCenter + new Vector3(Mathf.Cos(a) * away, 0.05f, Mathf.Sin(a) * away), Mathf.Lerp(0.20f, 0.11f, k / 11f), Mathf.Lerp(0.58f, 0.28f, k / 11f) * Range(0.9f, 1.1f));
            }
            SpawnGlow("Campfire Flames", flames, flame, 0.8f);
        }

        /// <summary>带树皮沟纹的圆木，两端露出年轮。</summary>
        static void AddLog(MeshBuilder m, Vector3 from, Vector3 to, float radius, float seed, Color bark, Color farBark)
        {
            const int sides = 14, rows = 9;
            Vector3 axis = to - from;
            Quaternion q = Quaternion.FromToRotation(Vector3.up, axis);
            float length = axis.magnitude;
            int start = m.Vertices.Count;
            for (int r = 0; r <= rows; r++)
            {
                float t = r / (float)rows;
                Vector3 bow = q * new Vector3(Mathf.Sin(t * Mathf.PI) * radius * 0.35f * Mathf.Sin(seed), 0f, Mathf.Sin(t * Mathf.PI) * radius * 0.35f * Mathf.Cos(seed * 2f));
                for (int s = 0; s < sides; s++)
                {
                    float a = s * Mathf.PI * 2f / sides;
                    float groove = CaveShapes.Noise3(Mathf.Cos(a) * 4f + seed, t * length * 2.5f, Mathf.Sin(a) * 4f);
                    Color c = Color.Lerp(bark, farBark, CaveShapes.Smooth(0.45f, 0.85f, t + (groove - 0.5f) * 0.25f)) * (0.65f + 0.6f * groove);
                    m.Vertex(from + axis * t + bow + q * (new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (radius * (0.88f + 0.24f * groove))), c, (1f - groove) * 0.3f);
                }
            }
            m.StitchRings(start, rows + 1, sides);

            for (int end = 0; end < 2; end++)
            {
                bool top = end == 1;
                Vector3 centre = top ? to : from;
                Color wood = top ? Color.Lerp(FreshCut, farBark, bark == farBark ? 0f : 0.9f) : FreshCut;
                int ring = m.Vertices.Count;
                const int rings = 5;
                for (int r = 0; r < rings; r++)
                {
                    float k = 0.93f * (1f - r / (float)rings);
                    for (int s = 0; s < sides; s++)
                    {
                        float a = s * Mathf.PI * 2f / sides;
                        m.Vertex(centre + q * new Vector3(Mathf.Cos(a) * radius * k, 0f, Mathf.Sin(a) * radius * k), wood * (r % 2 == 0 ? 0.78f : 1f));
                    }
                }
                m.StitchRings(ring, rings, sides, !top);
                m.CapRing(ring + (rings - 1) * sides, sides, m.Vertex(centre, wood * 0.7f), top);
            }
        }

        // ---- 箱子、背包、靴子 ----

        /// <summary>木板钉成的箱子：竖角条、横板、铁皮包角和绳提手。</summary>
        void AddCrate(CampMeshes m, Vector3 at, float yaw, float width, float height, float depth)
        {
            Vector3 origin = OnGround(at.x, at.z, -0.01f);
            AddCrate(m.Planks, m.Metal, m.Rope, origin, Quaternion.Euler(0f, yaw, 0f), width, height, depth);
        }

        void AddCrate(MeshBuilder planks, MeshBuilder iron, MeshBuilder cord, Vector3 origin, Quaternion q, float width, float height, float depth)
        {
            const int boards = 4;
            float board = height / boards;
            for (int b = 0; b < boards; b++)
            {
                float y = (b + 0.5f) * board;
                for (int side = -1; side <= 1; side += 2)
                {
                    planks.AddBevelBox(origin + q * new Vector3(Range(-0.003f, 0.003f), y, side * (depth * 0.5f - 0.011f)), new Vector3(width, board - 0.007f, 0.022f), q * Quaternion.Euler(0f, 0f, Range(-0.6f, 0.6f)), 0.004f, Color.white);
                    planks.AddBevelBox(origin + q * new Vector3(side * (width * 0.5f - 0.011f), y, 0f), new Vector3(0.022f, board - 0.007f, depth - 0.046f), q * Quaternion.Euler(Range(-0.6f, 0.6f), 0f, 0f), 0.004f, Color.white);
                }
            }
            for (int i = 0; i < 5; i++)
                planks.AddBevelBox(origin + q * new Vector3((i - 2) * width / 5f, height + 0.009f, 0f), new Vector3(width / 5f - 0.006f, 0.020f, depth + 0.020f), q * Quaternion.Euler(0f, Range(-0.5f, 0.5f), 0f), 0.004f, Color.white);
            for (int x = -1; x <= 1; x += 2)
            {
                for (int z = -1; z <= 1; z += 2)
                {
                    planks.AddBevelBox(origin + q * new Vector3(x * (width * 0.5f - 0.030f), height * 0.5f, z * (depth * 0.5f + 0.010f)), new Vector3(0.052f, height, 0.020f), q, 0.004f, Color.white);
                    for (int e = 0; e < 2; e++)
                    {
                        float y = e == 0 ? 0.035f : height - 0.035f;
                        iron.AddBevelBox(origin + q * new Vector3(x * (width * 0.5f - 0.026f), y, z * (depth * 0.5f + 0.0215f)), new Vector3(0.070f, 0.058f, 0.003f), q, 0.001f, Color.white);
                        iron.AddBevelBox(origin + q * new Vector3(x * (width * 0.5f + 0.0015f), y, z * (depth * 0.5f - 0.012f)), new Vector3(0.003f, 0.058f, 0.070f), q, 0.001f, Color.white);
                        for (int r = 0; r < 2; r++)
                            iron.AddCushion(origin + q * new Vector3(x * (width * 0.5f - 0.012f - r * 0.032f), y, z * (depth * 0.5f + 0.024f)), q, new Vector3(0.0045f, 0.0045f, 0.0035f), 2f, 0f, 4, 7, Color.white, Color.white);
                    }
                }
                Vector3 a = origin + q * new Vector3(x * (width * 0.5f + 0.006f), height * 0.70f, -0.075f), b = origin + q * new Vector3(x * (width * 0.5f + 0.006f), height * 0.70f, 0.075f);
                Vector3[] handle = CaveShapes.Sag(a, b, 0.055f, 9);
                for (int i = 0; i < handle.Length; i++) handle[i] += q * new Vector3(x * 0.028f * Mathf.Sin(i / 8f * Mathf.PI), 0f, 0f);
                cord.AddCord(handle, 0.0085f, 0.0085f, 7, Color.white);
            }
        }

        /// <summary>箱盖上的马灯、搪瓷杯和摊开的手账。</summary>
        void AddCrateTop(CampMeshes m)
        {
            Quaternion q = Quaternion.Euler(0f, -15f, 0f);
            Vector3 top = OnGround(-0.98f, 0.74f, 0.46f);

            Vector3 lamp = top + q * new Vector3(-0.17f, 0f, 0.07f);
            AddLantern(m.Metal, m.Glow, lamp, 1f);
            var go = new GameObject("Camp Lantern Light");
            go.transform.SetParent(camp, false);
            // 离提环远一些，否则提环和灯帽会被照成一团白。
            go.transform.localPosition = lamp + new Vector3(0f, 0.60f, 0f);
            CampLanternLight = go.AddComponent<Light>();
            CampLanternLight.type = LightType.Point;
            CampLanternLight.color = new Color(1f, 0.76f, 0.44f);
            CampLanternLight.range = 7f;
            CampLanternLight.intensity = 1.1f;
            CampLanternLight.shadows = LightShadows.None;

            // 搪瓷杯：白身蓝边。
            Vector3 mug = top + q * new Vector3(0.21f, 0f, 0.12f);
            var enamel = new Color(0.84f, 0.85f, 0.82f);
            var blue = new Color(0.10f, 0.20f, 0.42f);
            m.Props.AddLathe(mug, Quaternion.identity, new[]
            {
                new Vector2(0.001f, 0.001f), new Vector2(0.036f, 0.002f), new Vector2(0.040f, 0.010f), new Vector2(0.041f, 0.070f), new Vector2(0.0435f, 0.076f),
                new Vector2(0.0435f, 0.081f), new Vector2(0.040f, 0.081f), new Vector2(0.038f, 0.060f), new Vector2(0.001f, 0.056f),
            }, 24, new[] { enamel, enamel, enamel, enamel, blue, blue, blue, enamel, new Color(0.20f, 0.11f, 0.06f) });
            var grip = new Vector3[9];
            for (int i = 0; i < grip.Length; i++)
            {
                float a = Mathf.Lerp(-1.35f, 1.35f, i / 8f);
                grip[i] = mug + q * new Vector3(0.040f + Mathf.Cos(a) * 0.024f - 0.006f, 0.041f + Mathf.Sin(a) * 0.026f, 0f);
            }
            m.Props.AddCord(grip, 0.0042f, 0.0042f, 7, enamel);

            // 手账：两页微微拱起，旁边一支铅笔。
            Quaternion open = q * Quaternion.Euler(0f, 24f, 0f);
            Vector3 book = top + q * new Vector3(0.07f, 0f, -0.08f);
            m.Props.AddBevelBox(book + Vector3.up * 0.004f, new Vector3(0.236f, 0.006f, 0.158f), open, 0.002f, Leather * 0.8f);
            for (int side = -1; side <= 1; side += 2)
            {
                int start = m.Props.Vertices.Count;
                for (int j = 0; j <= 12; j++)
                    for (int i = 0; i <= 12; i++)
                    {
                        float u = i / 12f, v = j / 12f - 0.5f;
                        float arch = 0.011f * Mathf.Sin(Mathf.Pow(u, 0.55f) * Mathf.PI * 0.92f) + 0.008f;
                        bool ink = j % 2 == 1 && u > 0.14f && u < 0.86f - 0.3f * CaveShapes.Noise3(j, side * 3f, 1f) && j < 11;
                        m.Props.Vertex(book + open * new Vector3(side * u * 0.111f, arch, v * 0.146f), ink ? new Color(0.44f, 0.41f, 0.38f) : new Color(0.86f, 0.81f, 0.68f), 0.35f * Mathf.Exp(-u * 16f));
                    }
                m.Props.StitchGrid(start, 12, 12, side < 0);
            }
            m.Props.AddTube(book + open * new Vector3(0.02f, 0.024f, 0.05f), book + open * new Vector3(0.10f, 0.023f, -0.055f), 0.0035f, 0.0035f, 6);
        }

        /// <summary>马灯：底座油壶、玻璃罩、四根护条、顶盖和提环。高约 0.27 米。</summary>
        void AddLantern(MeshBuilder iron, MeshBuilder glass, Vector3 at, float scale)
        {
            Color[] white = { Color.white };
            iron.AddLathe(at, Quaternion.identity, Scaled(scale, 0.001f, 0f, 0.058f, 0.002f, 0.064f, 0.012f, 0.062f, 0.040f, 0.044f, 0.054f, 0.036f, 0.062f, 0.001f, 0.064f), 22, white);
            iron.AddLathe(at, Quaternion.identity, Scaled(scale, 0.001f, 0.166f, 0.046f, 0.166f, 0.056f, 0.172f, 0.050f, 0.186f, 0.030f, 0.204f, 0.026f, 0.216f, 0.034f, 0.222f, 0.012f, 0.232f, 0.001f, 0.233f), 22, white);
            // 颜色的 R 是火苗亮芯的宽度，沿高度先宽后尖。
            var core = new Color[9];
            for (int i = 0; i < core.Length; i++)
            {
                float t = i / 8f;
                core[i] = new Color(Mathf.Clamp01(CaveShapes.Smooth(0f, 0.28f, t) * (1f - CaveShapes.Smooth(0.35f, 0.95f, t)) + 0.05f), 0f, 0f).gamma;
            }
            glass.AddLathe(at, Quaternion.identity, Scaled(scale, 0.024f, 0.064f, 0.031f, 0.074f, 0.037f, 0.087f, 0.040f, 0.100f, 0.041f, 0.113f, 0.040f, 0.127f, 0.037f, 0.141f, 0.032f, 0.154f, 0.026f, 0.166f), 28, core);
            for (int k = 0; k < 4; k++)
            {
                float a = k * Mathf.PI * 0.5f + 0.4f;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                iron.AddCord(new[] { at + (d * 0.056f + Vector3.up * 0.044f) * scale, at + (d * 0.060f + Vector3.up * 0.110f) * scale, at + (d * 0.050f + Vector3.up * 0.172f) * scale }, 0.0030f * scale, 0.0030f * scale, 6, Color.white);
            }
            iron.AddRing(at + Vector3.up * (0.112f * scale), 0.058f * scale, 0.0026f * scale, 22);
            iron.AddRing(at + Vector3.up * (0.252f * scale), 0.026f * scale, 0.0030f * scale, 16, Quaternion.Euler(90f, 25f, 0f));
        }

        static Vector2[] Scaled(float scale, params float[] pairs)
        {
            var points = new Vector2[pairs.Length / 2];
            for (int i = 0; i < points.Length; i++) points[i] = new Vector2(pairs[i * 2], pairs[i * 2 + 1]) * scale;
            return points;
        }

        /// <summary>帆布登山包：主袋、顶盖、前袋、侧袋、皮带扣，顶上捆着一卷毯子。</summary>
        void AddBackpack(CampMeshes m, Vector3 at, float yaw)
        {
            Quaternion q = Quaternion.Euler(-9f, yaw, 2f);
            Vector3 P(float x, float y, float z) => at + q * new Vector3(x, y, z);
            var dark = new Color(0.24f, 0.26f, 0.19f);

            m.Rough.AddCushion(P(0f, 0.245f, 0f), q, new Vector3(0.170f, 0.240f, 0.115f), 4.2f, 0f, 30, 60, Canvas, dark, SackBulge);
            m.Rough.AddCushion(P(0f, 0.475f, 0.012f), q * Quaternion.Euler(8f, 0f, 0f), new Vector3(0.180f, 0.052f, 0.135f), 3.6f, 0.2f, 16, 48, Canvas * 1.08f, dark, SackBulge);
            m.Rough.AddCushion(P(0f, 0.185f, 0.125f), q, new Vector3(0.118f, 0.125f, 0.046f), 3.8f, 0f, 18, 44, Canvas * 1.05f, dark, SackBulge);
            for (int side = -1; side <= 1; side += 2)
                m.Rough.AddCushion(P(side * 0.185f, 0.150f, 0.005f), q, new Vector3(0.040f, 0.108f, 0.072f), 3.4f, 0f, 14, 32, Canvas * 0.96f, dark, SackBulge);

            // 两条皮带从顶盖压到前袋。
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 0.066f;
                m.Props.AddCord(new[] { P(x, 0.528f, -0.02f), P(x, 0.522f, 0.09f), P(x, 0.470f, 0.156f), P(x, 0.400f, 0.142f), P(x, 0.315f, 0.158f), P(x, 0.245f, 0.176f) }, 0.0125f, 0.0125f, 8, Leather, 0.26f);
                m.Metal.AddBevelBox(P(x, 0.330f, 0.160f), new Vector3(0.036f, 0.030f, 0.006f), q * Quaternion.Euler(12f, 0f, 0f), 0.002f, Color.white);
                m.Props.AddBevelBox(P(x, 0.330f, 0.1635f), new Vector3(0.024f, 0.018f, 0.004f), q * Quaternion.Euler(12f, 0f, 0f), 0.001f, Leather * 0.7f);
                // 垂在两侧的背带。
                m.Props.AddCord(new[] { P(side * 0.080f, 0.455f, -0.110f), P(side * 0.150f, 0.400f, -0.165f), P(side * 0.185f, 0.250f, -0.160f), P(side * 0.150f, 0.080f, -0.120f) }, 0.022f, 0.016f, 8, Leather * 0.85f, 0.24f);
            }

            // 顶上的毯子卷：两端看得到一圈圈的卷层。
            var blanket = new Color(0.50f, 0.16f, 0.13f);
            Vector3 left = P(-0.215f, 0.590f, 0.005f), right = P(0.215f, 0.590f, 0.005f);
            Quaternion along = Quaternion.FromToRotation(Vector3.up, right - left);
            float span = (right - left).magnitude;
            int start = m.Rough.Vertices.Count;
            const int rows = 34, sides = 34;
            for (int r = 0; r <= rows; r++)
            {
                float t = r / (float)rows;
                float strap = Mathf.Exp(-Mathf.Abs(Mathf.Abs(t - 0.5f) - 0.155f) * 60f);
                float end = Mathf.Sqrt(Mathf.Clamp01(Mathf.Min(t, 1f - t) / 0.03f + 0.55f));
                bool stripe = Mathf.Abs(t - 0.10f) < 0.020f || Mathf.Abs(t - 0.90f) < 0.020f || Mathf.Abs(t - 0.5f) < 0.028f;
                for (int s = 0; s < sides; s++)
                {
                    float a = s * Mathf.PI * 2f / sides;
                    float flap = 0.006f * CaveShapes.Smooth(0.5f, 0.0f, Mathf.Repeat(a / (Mathf.PI * 2f) + 0.1f, 1f));
                    float radius = (0.068f + flap - strap * 0.010f) * end;
                    m.Rough.Vertex(left + (right - left) * t + along * (new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius), stripe ? new Color(0.82f, 0.73f, 0.55f) : blanket, strap * 0.35f);
                }
            }
            m.Rough.StitchRings(start, rows + 1, sides);
            for (int end = 0; end < 2; end++)
            {
                int coil = m.Rough.Vertices.Count;
                const int turns = 7;
                for (int r = 0; r < turns; r++)
                    for (int s = 0; s < sides; s++)
                    {
                        float a = s * Mathf.PI * 2f / sides, k = 0.052f * (1f - r / (float)turns);
                        float inset = r % 2 == 0 ? 0f : 0.007f;
                        m.Rough.Vertex((end == 0 ? left : right) + along * new Vector3(Mathf.Cos(a) * k, end == 0 ? inset : -inset, Mathf.Sin(a) * k), blanket * (r % 2 == 0 ? 1.1f : 0.5f));
                    }
                m.Rough.StitchRings(coil, turns, sides, end == 0);
                m.Rough.CapRing(coil + (turns - 1) * sides, sides, m.Rough.Vertex(end == 0 ? left : right, blanket * 0.5f), end == 1);
            }
            for (int side = -1; side <= 1; side += 2)
                m.Props.AddRing(left + (right - left) * (0.5f + side * 0.155f), 0.060f, 0.0065f, 26, along);
        }

        static float SackBulge(Vector3 d) => (CaveShapes.Noise3(d * 2.3f + Vector3.one * 3f) - 0.5f) * 0.030f + (CaveShapes.Ridge(new Vector3(d.x * 3f, d.y * 7f, d.z * 3f)) - 0.5f) * 0.007f;

        /// <summary>脱在睡袋旁的一双皮靴。</summary>
        void AddBoots(CampMeshes m, float x, float z)
        {
            for (int side = 0; side < 2; side++)
            {
                float px = x - side * 0.135f, pz = z + side * 0.035f;
                Vector3 at = OnGround(px, pz, 0.012f);
                Quaternion q = Quaternion.Euler(0f, 168f + side * 17f, 0f);
                Vector3 P(float a, float b, float c) => at + q * new Vector3(a, b, c);
                Color hide = Leather * (0.92f + side * 0.08f);
                m.Props.AddCushion(P(0f, 0.012f, 0f), q, new Vector3(0.050f, 0.016f, 0.142f), 3.2f, 0f, 8, 30, new Color(0.09f, 0.08f, 0.07f), new Color(0.05f, 0.045f, 0.04f));
                m.Props.AddCushion(P(0f, 0.056f, 0.052f), q, new Vector3(0.046f, 0.044f, 0.086f), 2.7f, 0f, 14, 30, hide, hide * 0.7f);
                // 靴筒：从脚背往上，筒口外翻。
                int start = m.Props.Vertices.Count;
                (float y, float rx, float rz, float dz)[] shaft =
                {
                    (0.020f, 0.043f, 0.078f, -0.050f), (0.070f, 0.045f, 0.074f, -0.050f), (0.115f, 0.042f, 0.058f, -0.066f), (0.170f, 0.044f, 0.057f, -0.074f),
                    (0.225f, 0.049f, 0.062f, -0.078f), (0.240f, 0.053f, 0.066f, -0.079f), (0.238f, 0.044f, 0.056f, -0.078f), (0.120f, 0.034f, 0.046f, -0.068f),
                };
                const int sides = 26;
                for (int r = 0; r < shaft.Length; r++)
                    for (int s = 0; s < sides; s++)
                    {
                        float a = s * Mathf.PI * 2f / sides;
                        float slouch = 1f + 0.05f * Mathf.Sin(shaft[r].y * 90f + a * 2f);
                        m.Props.Vertex(P(Mathf.Cos(a) * shaft[r].rx * slouch, shaft[r].y, Mathf.Sin(a) * shaft[r].rz * slouch + shaft[r].dz), r >= 6 ? hide * 0.35f : r == 5 ? hide * 1.25f : hide, r >= 6 ? 0.7f : 0f);
                    }
                m.Props.StitchRings(start, shaft.Length, sides);
                for (int k = 0; k < 6; k++)
                {
                    float t = k / 5f;
                    Vector3 l = P(-0.024f, 0.100f + t * 0.105f, 0.018f - t * 0.030f + 0.006f), r = P(0.024f, 0.106f + t * 0.105f, 0.018f - t * 0.030f + 0.006f);
                    m.Props.AddCord(new[] { l, (l + r) * 0.5f + q * new Vector3(0f, 0.002f, 0.010f), r }, 0.0032f, 0.0032f, 5, new Color(0.78f, 0.66f, 0.42f));
                }
            }
        }

        // ---- 坐木、柴垛、工具、灯绳 ----

        void AddSeats(CampMeshes m)
        {
            // 半剖的长木：平面朝上，两块石头垫着。
            Vector3 a = OnGround(1.30f, -0.78f, 0.20f), b = OnGround(2.75f, -0.42f, 0.20f);
            Vector3 along = (b - a).normalized;
            Quaternion q = Quaternion.LookRotation(along);
            const int sides = 28, rows = 24;
            int start = m.Props.Vertices.Count;
            for (int r = 0; r <= rows; r++)
            {
                float t = r / (float)rows;
                for (int s = 0; s < sides; s++)
                {
                    float angle = s * Mathf.PI * 2f / sides;
                    float groove = CaveShapes.Noise3(Mathf.Cos(angle) * 4f, t * 5f, Mathf.Sin(angle) * 4f);
                    var p = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * (0.165f * (0.92f + 0.16f * groove));
                    bool flat = p.y > 0.055f;
                    if (flat) p.y = 0.055f + 0.004f * Mathf.Sin(p.x * 110f + CaveShapes.Noise3(p.x * 20f, t * 4f, 1f) * 5f);
                    Color c = flat ? FreshCut * (0.72f + 0.28f * CaveShapes.Noise3(p.x * 60f, t * 6f, 3f)) : Bark * (0.7f + 0.6f * groove);
                    m.Props.Vertex(Vector3.Lerp(a, b, t) + q * p, c, flat ? 0f : 0.25f);
                }
            }
            // 环向与旋转体相反，翻面。
            m.Props.StitchRings(start, rows + 1, sides, true);
            for (int end = 0; end < 2; end++)
            {
                int ring = m.Props.Vertices.Count;
                for (int r = 0; r < 6; r++)
                    for (int s = 0; s < sides; s++)
                    {
                        Vector3 rim = m.Props.Vertices[start + (end == 0 ? 0 : rows * sides) + s], c = end == 0 ? a : b;
                        m.Props.Vertex(Vector3.Lerp(rim, c, r / 5.2f), FreshCut * (r % 2 == 0 ? 0.62f : 0.85f));
                    }
                m.Props.StitchRings(ring, 6, sides, end == 1);
            }
            foreach (float t in new[] { 0.18f, 0.80f })
            {
                Vector3 p = Vector3.Lerp(a, b, t);
                m.Stone.AddBoulder(new Vector3(p.x, CampGround(p.x, p.z) + 0.04f, p.z), new Vector3(0.16f, 0.11f, 0.19f), t * 40f, 12, 18, StoneDark, StoneLight);
            }
            var seat = new GameObject("Log Seat Col");
            seat.transform.SetParent(camp, false);
            seat.transform.localPosition = (a + b) * 0.5f;
            seat.transform.localRotation = q;
            var box = seat.AddComponent<BoxCollider>();
            box.size = new Vector3(0.32f, 0.42f, (b - a).magnitude);
            box.center = new Vector3(0f, -0.12f, 0f);
        }

        void AddFirewood(CampMeshes m)
        {
            // 靠岩壁的柴垛，三层，两侧立桩。
            Vector3 at = OnGround(-2.55f, -1.25f);
            Quaternion q = Quaternion.Euler(0f, 58f, 0f);
            int[] rows = { 6, 5, 4 };
            for (int layer = 0; layer < rows.Length; layer++)
                for (int i = 0; i < rows[layer]; i++)
                {
                    float x = (i - (rows[layer] - 1) * 0.5f) * 0.128f + Range(-0.008f, 0.008f), y = 0.062f + layer * 0.110f, half = Range(0.21f, 0.27f);
                    AddLog(m.Props, at + q * new Vector3(x, y, -half), at + q * new Vector3(x + Range(-0.01f, 0.01f), y, half), Range(0.052f, 0.066f), layer * 10f + i * 1.7f, Bark, Bark);
                }
            AddLocalCollider(camp, "Firewood Col", at + Vector3.up * 0.18f, new Vector3(0.8f, 0.4f, 0.8f));
            // 斧子劈在旁边的木墩上。
            Vector3 stump = OnGround(-1.85f, -1.95f);
            AddLog(m.Props, stump + Vector3.down * 0.05f, stump + Vector3.up * 0.30f, 0.17f, 5f, Bark, Bark);
            Vector3 bite = stump + new Vector3(0.02f, 0.30f, 0f);
            Vector3 grip = bite + new Vector3(0.36f, 0.34f, 0.10f);
            m.Props.AddCord(new[] { bite + new Vector3(-0.02f, 0.055f, 0f), Vector3.Lerp(bite, grip, 0.5f) + new Vector3(0f, 0.035f, 0f), grip }, 0.013f, 0.015f, 9, FreshCut * 0.8f, 0.75f);
            m.Metal.AddBevelBox(bite + new Vector3(-0.005f, 0.035f, 0f), new Vector3(0.050f, 0.110f, 0.024f), Quaternion.Euler(0f, 0f, 40f), 0.008f, Color.white);
            AddLocalCollider(camp, "Stump Col", stump + Vector3.up * 0.15f, new Vector3(0.36f, 0.4f, 0.36f));
        }

        /// <summary>靠在岩壁边的镐、铲和一筐矿石，呼应采矿玩法。</summary>
        void AddMiningTools(CampMeshes m)
        {
            Vector3 wall = CliffPoint(0.552f, 0.05f);
            Vector3 inward = (new Vector3(-1f, 0f, -2f) - Flat(wall)).normalized, side = new Vector3(-inward.z, 0f, inward.x);
            Vector3 World(float across, float outOf, float y)
            {
                Vector3 p = Flat(wall) + inward * outOf + side * across;
                p.y = FloorHeight(p.x, p.z) + y;
                return camp.InverseTransformPoint(p);
            }

            // 鹤嘴镐
            Vector3 foot = World(-0.95f, 1.25f, 0.01f), head = World(-0.80f, 0.70f, 0.92f);
            m.Props.AddCord(new[] { foot, Vector3.Lerp(foot, head, 0.5f), head + (head - foot).normalized * 0.05f }, 0.016f, 0.019f, 10, FreshCut * 0.7f, 0.8f);
            Vector3 across = camp.InverseTransformDirection(side), up = (head - foot).normalized;
            var pick = new Vector3[11];
            for (int i = 0; i < pick.Length; i++)
            {
                float t = i / 10f * 2f - 1f;
                pick[i] = head + across * (t * 0.27f) - up * (t * t * 0.085f);
            }
            m.Metal.AddCord(new[] { pick[5], pick[6], pick[7], pick[8], pick[9], pick[10] }, 0.024f, 0.004f, 8, Color.white, 0.8f);
            m.Metal.AddCord(new[] { pick[5], pick[4], pick[3], pick[2], pick[1], pick[0] }, 0.024f, 0.010f, 8, Color.white, 0.55f);

            // 矿石筐：旧木箱里堆着原石和几块晶体。
            Vector3 box = World(0.55f, 1.15f, -0.01f);
            Quaternion q = Quaternion.Inverse(camp.rotation) * Quaternion.LookRotation(inward) * Quaternion.Euler(0f, 9f, 0f);
            for (int s = -1; s <= 1; s += 2)
                for (int b = 0; b < 3; b++)
                {
                    m.Planks.AddBevelBox(box + q * new Vector3(0f, 0.055f + b * 0.105f, s * 0.20f), new Vector3(0.56f, 0.094f, 0.022f), q * Quaternion.Euler(0f, 0f, Range(-1f, 1f)), 0.004f, Color.white);
                    m.Planks.AddBevelBox(box + q * new Vector3(s * 0.269f, 0.055f + b * 0.105f, 0f), new Vector3(0.022f, 0.094f, 0.38f), q, 0.004f, Color.white);
                }
            for (int i = 0; i < 20; i++)
            {
                float s = Range(0.055f, 0.095f);
                Color c = Color.Lerp(StoneDark, new Color(0.46f, 0.36f, 0.30f), Range(0f, 1f));
                m.Stone.AddBoulder(box + q * new Vector3(Range(-0.21f, 0.21f), 0.23f + Range(0f, 0.12f), Range(-0.14f, 0.14f)), new Vector3(s, s * 0.8f, s * 0.9f), i * 3.7f, 9, 13, c * 0.7f, c);
            }
            var gems = new MeshBuilder(true);
            Color[] tints = { new Color(0.20f, 0.78f, 0.95f), new Color(0.58f, 0.36f, 0.96f), new Color(0.24f, 0.88f, 0.66f) };
            for (int i = 0; i < 5; i++)
                gems.AddCrystalCluster(box + q * new Vector3(Range(-0.18f, 0.18f), 0.34f, Range(-0.10f, 0.10f)), new Vector3(Range(-0.6f, 0.6f), 1f, Range(-0.6f, 0.6f)).normalized, Range(0.09f, 0.15f), 6, rng, tints[i % 3]);
            Quiet(Attach(camp, "Camp Gems", gems, crystalGlow, false));
            AddLocalCollider(camp, "Ore Box Col", box + Vector3.up * 0.18f, new Vector3(0.62f, 0.4f, 0.62f));
        }

        /// <summary>两根木桩之间拉一条绳，挂着三盏小灯和晾着的毛巾。</summary>
        void AddLanternLine(CampMeshes m)
        {
            Vector3 a = OnGround(-2.15f, 1.55f), b = OnGround(-2.75f, -2.35f);
            foreach (Vector3 foot in new[] { a, b })
            {
                AddLog(m.Props, foot + Vector3.down * 0.15f, foot + new Vector3(Range(-0.04f, 0.04f), 2.25f, Range(-0.04f, 0.04f)), 0.040f, foot.z * 3f, Bark, Bark);
                for (int k = 0; k < 8; k++)
                {
                    float r = Range(0.055f, 0.10f), angle = k * 0.785f;
                    m.Stone.AddBoulder(foot + new Vector3(Mathf.Cos(angle) * 0.13f, 0.035f, Mathf.Sin(angle) * 0.13f), new Vector3(r, r * 0.7f, r), k * 5.1f + foot.x, 8, 12, StoneDark, StoneLight);
                }
                for (int k = 0; k < 4; k++) m.Rope.AddRing(foot + Vector3.up * (2.10f + k * 0.018f), 0.043f, 0.0085f, 14);
                AddLocalCollider(camp, "Lantern Pole Col", foot + Vector3.up * 1f, new Vector3(0.16f, 2.2f, 0.16f));
            }
            Vector3[] line = CaveShapes.Sag(a + Vector3.up * 2.12f, b + Vector3.up * 2.12f, 0.24f, 25);
            m.Rope.AddCord(line, 0.0075f, 0.0075f, 6, Color.white);
            foreach (int k in new[] { 4, 12, 20 })
            {
                m.Metal.AddCord(new[] { line[k], line[k] + Vector3.down * 0.07f }, 0.0025f, 0.0025f, 5, Color.white);
                AddLantern(m.Metal, m.Glow, line[k] + Vector3.down * 0.29f, 0.82f);
            }
            // 毛巾搭在绳上，两面下垂。
            var linen = new Color(0.74f, 0.72f, 0.64f);
            var stripe = new Color(0.24f, 0.40f, 0.44f);
            for (int face = 0; face < 2; face++)
            {
                int start = m.Fabric.Vertices.Count;
                Vector3 forward = (line[17] - line[14]).normalized, outward = Vector3.Cross(Vector3.up, forward).normalized;
                for (int j = 0; j <= 30; j++)
                    for (int i = 0; i <= 22; i++)
                    {
                        float u = i / 22f, v = j / 30f * 2f - 1f;
                        float drop = Mathf.Abs(v) * (v > 0f ? 0.46f : 0.34f);
                        float fold = Mathf.Sin(u * 19f + v) * 0.014f * Mathf.Abs(v) + Mathf.Sin(u * 7f) * 0.012f;
                        Vector3 p = Vector3.Lerp(line[14], line[17], u) + Vector3.down * (drop - 0.010f) + outward * (Mathf.Sign(v) * (0.011f + 0.012f * Mathf.Abs(v)) * Mathf.Clamp01(Mathf.Abs(v) * 9f) + fold);
                        bool band = Mathf.Abs(Mathf.Abs(v) - 0.84f) < 0.045f;
                        m.Fabric.Vertex(p + outward * (Mathf.Sign(v) * (face == 0 ? 0.0015f : -0.0015f)), band ? stripe : linen, 0.12f);
                    }
                m.Fabric.StitchGrid(start, 22, 30, face == 1);
            }
        }

        // ---- 钓台旁 ----

        /// <summary>敞口铁皮桶：桶沿、箍、提梁，里面有水。</summary>
        void AddPail(MeshBuilder iron, MeshBuilder cord, Vector3 at)
        {
            iron.AddLathe(at, Quaternion.identity, Scaled(1f, 0.001f, 0.004f, 0.128f, 0.004f, 0.134f, 0.010f, 0.142f, 0.090f, 0.146f, 0.094f, 0.143f, 0.100f, 0.158f, 0.225f, 0.162f, 0.230f, 0.159f, 0.236f,
                0.170f, 0.328f, 0.176f, 0.332f, 0.176f, 0.340f, 0.169f, 0.342f, 0.165f, 0.330f, 0.136f, 0.020f, 0.001f, 0.018f), 30, new[] { Color.white });
            var bail = new Vector3[15];
            for (int i = 0; i < bail.Length; i++)
            {
                float a = Mathf.PI * i / (bail.Length - 1);
                bail[i] = at + new Vector3(0.04f + Mathf.Sin(a) * 0.14f, 0.315f + Mathf.Sin(a) * 0.075f, Mathf.Cos(a) * 0.176f);
            }
            iron.AddCord(bail, 0.0042f, 0.0042f, 7, Color.white);
            cord.AddCord(new[] { bail[6], bail[7], bail[8] }, 0.011f, 0.011f, 8, Color.white);
        }

        /// <summary>钓台根部的木桶、备用绳索、抄网，以及系在一旁的旧木船。</summary>
        /// <summary>
        /// 立在水里的木桩：表面有风干的竖裂纹，水线附近发黑，顶面倒角并露出年轮。
        /// </summary>
        static void AddPost(MeshBuilder m, Vector3 foot, float topY, float radius, float seed)
        {
            const int sides = 28;
            const float step = 0.07f, bevel = 0.012f;
            var dry = new Color(0.47f, 0.37f, 0.26f);
            var soaked = new Color(0.15f, 0.14f, 0.10f);
            var heights = new List<float> { foot.y };
            for (float y = -0.45f; y < topY - bevel - step * 0.4f; y += step) heights.Add(y);
            heights.Add(topY - bevel);
            heights.Add(topY);

            float Edge(float a, float y, out float crack)
            {
                float cos = Mathf.Cos(a), sin = Mathf.Sin(a);
                crack = CaveShapes.Smooth(0.62f, 0.80f, CaveShapes.Noise3(cos * 5.5f + seed, y * 1.1f, sin * 5.5f));
                float lump = CaveShapes.Noise3(cos * 1.3f + seed * 2f, y * 1.7f, sin * 1.3f) - 0.5f;
                return radius * (1f + 0.10f * lump) - crack * 0.0055f;
            }

            int start = m.Vertices.Count;
            for (int r = 0; r < heights.Count; r++)
            {
                float y = heights[r];
                bool top = r == heights.Count - 1;
                for (int s = 0; s < sides; s++)
                {
                    float a = s * Mathf.PI * 2f / sides;
                    float edge = Edge(a, y, out float crack) - (top ? bevel : 0f);
                    float grain = CaveShapes.Noise3(Mathf.Cos(a) * 9f + seed, y * 1.6f, Mathf.Sin(a) * 9f);
                    float damp = CaveShapes.Smooth(0.34f, 0.10f, y + (grain - 0.5f) * 0.16f);
                    Color c = Color.Lerp(dry * (0.72f + 0.50f * grain), soaked, damp * 0.85f) * (top ? 1.15f : 1f);
                    m.Vertex(new Vector3(foot.x + Mathf.Cos(a) * edge, y, foot.z + Mathf.Sin(a) * edge), c, crack * 0.65f);
                }
            }
            m.StitchRings(start, heights.Count, sides);

            // 顶面：年轮和从中心裂开的几道缝。
            const int rings = 9;
            int face = m.Vertices.Count;
            for (int r = 0; r < rings; r++)
            {
                float k = 1f - r / (float)rings;
                for (int s = 0; s < sides; s++)
                {
                    float a = s * Mathf.PI * 2f / sides;
                    float edge = (Edge(a, topY, out _) - bevel) * k;
                    float split = CaveShapes.Smooth(0.66f, 0.82f, CaveShapes.Noise3(Mathf.Cos(a) * 3f + seed, 4f, Mathf.Sin(a) * 3f)) * CaveShapes.Smooth(1f, 0.5f, k);
                    Color c = dry * ((r % 2 == 0 ? 0.92f : 1.20f) * (0.9f + 0.2f * CaveShapes.Noise3(a * 2f, k * 7f, seed)));
                    m.Vertex(new Vector3(foot.x + Mathf.Cos(a) * edge, topY - split * 0.004f, foot.z + Mathf.Sin(a) * edge), c * (1f - 0.55f * split), split * 0.5f);
                }
            }
            m.StitchRings(face, rings, sides);
            m.CapRing(face + (rings - 1) * sides, sides, m.Vertex(new Vector3(foot.x, topY, foot.z), dry * 0.7f), true);
        }

        /// <summary>
        /// 钓台前端的灯臂：横梁穿过灯柱，下面有斜撑，铁箍和链环吊着马灯，伸向湖面一侧。
        /// post 是柱子在钓台面高度的中心，返回灯罩中心。
        /// </summary>
        Vector3 AddLanternArm(MeshBuilder timber, MeshBuilder iron, MeshBuilder glass, Vector3 post)
        {
            const float armY = 1.38f, thick = 0.070f, hang = 0.47f, scale = 1.2f;
            var beam = new Color(0.50f, 0.38f, 0.26f);
            Color[] plain = { Color.white };
            timber.AddBevelBox(post + new Vector3(0f, armY, 0.19f), new Vector3(0.054f, thick, 0.70f), Quaternion.identity, 0.007f, beam);
            // 横梁尾端的木销，卡住不让它从柱子里滑出来。
            timber.AddCord(new[] { post + new Vector3(0f, armY - 0.062f, -0.112f), post + new Vector3(0f, armY + 0.066f, -0.112f) }, 0.0095f, 0.0115f, 10, beam * 0.75f);
            // 斜撑两头都插进木头里。
            Vector3 low = post + new Vector3(0f, armY - 0.36f, 0.045f), high = post + new Vector3(0f, armY - 0.022f, 0.335f);
            timber.AddBevelBox((low + high) * 0.5f, new Vector3(0.040f, 0.046f, (high - low).magnitude), Quaternion.LookRotation(high - low), 0.006f, beam * 0.88f);
            // 柱子上下两道扁铁箍，转角的点写两遍，棱才是硬的。
            foreach (float y in new[] { armY - 0.085f, armY + 0.085f })
                iron.AddLathe(post + Vector3.up * y, Quaternion.identity, Scaled(1f, 0.074f, -0.015f, 0.0865f, -0.015f, 0.0865f, -0.015f, 0.0865f, 0.015f, 0.0865f, 0.015f, 0.074f, 0.015f), 30, plain);
            // 横梁前端的铁套、吊环和链环。
            Vector3 eye = post + new Vector3(0f, armY - thick * 0.5f, hang);
            iron.AddBevelBox(post + new Vector3(0f, armY, hang), new Vector3(0.061f, thick + 0.007f, 0.026f), Quaternion.identity, 0.003f, Color.white);
            iron.AddRing(eye + Vector3.down * 0.010f, 0.013f, 0.0032f, 18, Quaternion.Euler(90f, 0f, 0f));
            iron.AddRing(eye + Vector3.down * 0.032f, 0.013f, 0.0030f, 18, Quaternion.Euler(90f, 90f, 0f));
            iron.AddRing(eye + Vector3.down * 0.053f, 0.013f, 0.0030f, 18, Quaternion.Euler(90f, 0f, 0f));
            Vector3 lamp = eye + Vector3.down * (0.062f + 0.278f * scale);
            AddLantern(iron, glass, lamp, scale);
            return lamp + Vector3.up * (0.113f * scale);
        }

        void BuildJettyClutter()
        {
            var planks = new MeshBuilder(true);
            var iron = new MeshBuilder(true);
            var cord = new MeshBuilder(true);
            var props = new MeshBuilder(true);

            // 橡木桶
            var barrel = new Vector3(2.15f, 0f, -5.0f);
            barrel.y = FloorHeight(barrel.x, barrel.z) - 0.02f;
            int start = props.Vertices.Count;
            const int staves = 18, sides = staves * 4, rows = 18;
            for (int r = 0; r <= rows; r++)
            {
                float t = r / (float)rows;
                float belly = 0.255f + 0.055f * Mathf.Sin(t * Mathf.PI);
                for (int s = 0; s < sides; s++)
                {
                    float a = s * Mathf.PI * 2f / sides;
                    float gap = s % 4 == 0 ? 0.006f : 0f;
                    float tint = 0.75f + 0.4f * CaveShapes.Noise3(s / 4 * 3.1f, 1f, 2f) + 0.14f * CaveShapes.Noise3(s * 1.3f, t * 6f, 4f);
                    props.Vertex(barrel + new Vector3(Mathf.Cos(a) * (belly - gap), t * 0.78f, Mathf.Sin(a) * (belly - gap)), new Color(0.42f, 0.29f, 0.18f) * tint, gap > 0f ? 0.6f : 0f);
                }
            }
            props.StitchRings(start, rows + 1, sides);
            props.AddLathe(barrel, Quaternion.identity, Scaled(1f, 0.256f, 0.780f, 0.238f, 0.782f, 0.236f, 0.752f, 0.001f, 0.750f), 36, new[] { new Color(0.46f, 0.33f, 0.21f) });
            foreach (float t in new[] { 0.06f, 0.25f, 0.75f, 0.94f })
            {
                float r = 0.258f + 0.055f * Mathf.Sin(t * Mathf.PI), y = t * 0.78f;
                iron.AddLathe(barrel, Quaternion.identity, Scaled(1f, r - 0.004f, y - 0.019f, r + 0.003f, y - 0.018f, r + 0.003f, y + 0.018f, r - 0.004f, y + 0.019f), 40, new[] { Color.white });
            }
            AddBoundWall("Cave Barrel Col", barrel + Vector3.up * 0.4f, new Vector3(0.6f, 0.8f, 0.6f));
            // 桶上盘着的绳
            for (int k = 0; k < 5; k++)
                cord.AddRing(barrel + new Vector3(0.01f * Mathf.Sin(k * 2f), 0.768f + k * 0.021f, 0.01f * Mathf.Cos(k * 2f)), 0.150f - (k % 2) * 0.020f, 0.0125f, 30, Quaternion.Euler(k * 1.4f - 2f, k * 50f, 1f));

            // 小木箱
            var crate = new Vector3(2.55f, 0f, -5.75f);
            crate.y = FloorHeight(crate.x, crate.z) - 0.01f;
            AddCrate(planks, iron, cord, crate, Quaternion.Euler(0f, 28f, 0f), 0.52f, 0.34f, 0.38f);
            AddBoundWall("Cave Crate Col", crate + Vector3.up * 0.18f, new Vector3(0.62f, 0.4f, 0.58f));

            // 抄网斜靠在桶边。
            Vector3 grip = barrel + new Vector3(0.56f, 0.02f, 0.42f), neck = barrel + new Vector3(0.12f, 1.02f, 0.20f);
            grip.y = FloorHeight(grip.x, grip.z);
            props.AddCord(new[] { grip, Vector3.Lerp(grip, neck, 0.5f), neck }, 0.014f, 0.012f, 9, FreshCut * 0.75f);
            Quaternion hoop = Quaternion.FromToRotation(Vector3.up, Vector3.Cross((neck - grip).normalized, Vector3.forward).normalized);
            Vector3 centre = neck + (neck - grip).normalized * 0.20f;
            iron.AddRing(centre, 0.20f, 0.0055f, 34, hoop);
            for (int i = 0; i < 22; i++)
            {
                float a = i * Mathf.PI * 2f / 22f;
                Vector3 rim = centre + hoop * new Vector3(Mathf.Cos(a) * 0.20f, 0f, Mathf.Sin(a) * 0.20f);
                for (int twist = -1; twist <= 1; twist += 2)
                {
                    float b = a + twist * 0.85f;
                    Vector3 low = centre + hoop * new Vector3(Mathf.Cos(b) * 0.055f, -0.05f, Mathf.Sin(b) * 0.055f) + Vector3.down * 0.27f;
                    cord.AddCord(CaveShapes.Sag(rim, low, 0.045f, 6), 0.0014f, 0.0014f, 3, Color.white);
                }
            }

            AddRowboat(props, iron, cord);

            Overhead(Spawn("Cave Jetty Props", props, campProp, true));
            Overhead(Spawn("Cave Jetty Crate", planks, wood, true));
            Overhead(Spawn("Cave Jetty Ironwork", iron, metal, true));
            Overhead(Spawn("Cave Jetty Cordage", cord, rope, true));
        }

        /// <summary>半搁在浅滩上的旧木船，船板一条压一条，绳子系在钓台木桩上。</summary>
        void AddRowboat(MeshBuilder m, MeshBuilder iron, MeshBuilder cord)
        {
            var at = new Vector3(4.35f, 0f, -0.55f);
            Quaternion q = Quaternion.Euler(-3.5f, 154f, 5f);
            at.y = 0.24f;
            Vector3 P(float x, float y, float z) => at + q * new Vector3(x, y, z);
            var paint = new Color(0.20f, 0.40f, 0.42f);
            var bare = new Color(0.46f, 0.37f, 0.27f);
            const float half = 1.62f;

            const int stations = 36, strakes = 5, perStrake = 4, girth = strakes * perStrake;
            for (int face = 0; face < 2; face++)
            {
                int start = m.Vertices.Count;
                for (int i = 0; i <= stations; i++)
                {
                    float z = Mathf.Lerp(-half, half, i / (float)stations);
                    for (int g = 0; g <= girth * 2; g++)
                    {
                        float s = g / (float)girth - 1f;
                        float board = Mathf.Abs(s) * strakes, within = board - Mathf.Floor(board);
                        // 上一条船板的下沿压在下一条外面，形成台阶。
                        float lap = face == 0 ? (1f - within) * 0.012f : 0f;
                        Vector3 p = Hull(s, z, face == 0 ? lap : -0.022f);
                        float wear = CaveShapes.Noise3(p.x * 6f, p.y * 14f, p.z * 3f);
                        float tint = 0.82f + 0.3f * CaveShapes.Noise3(Mathf.Floor(board) * 3f + (s > 0f ? 9f : 0f), z * 0.7f, 2f);
                        Color c = face == 1 ? bare * tint : Color.Lerp(paint, bare, CaveShapes.Smooth(0.52f, 0.66f, wear)) * tint;
                        m.Vertex(P(p.x, p.y, p.z), c, face == 1 ? 0.45f * (1f - Mathf.Abs(s)) : 0.35f * CaveShapes.Smooth(0.85f, 1f, within));
                    }
                }
                m.StitchGrid(start, girth * 2, stations, face == 0);
            }
            // 船舷、肋骨、坐板
            for (int side = -1; side <= 1; side += 2)
            {
                var rail = new Vector3[25];
                for (int i = 0; i < rail.Length; i++)
                {
                    Vector3 p = Hull(side, Mathf.Lerp(-half, half, i / 24f), 0f);
                    rail[i] = P(p.x, p.y + 0.006f, p.z);
                }
                m.AddCord(rail, 0.024f, 0.024f, 8, bare * 1.05f);
            }
            for (int i = 1; i < 9; i++)
            {
                float z = Mathf.Lerp(-half, half, i / 9f);
                var rib = new Vector3[17];
                for (int k = 0; k < rib.Length; k++)
                {
                    Vector3 p = Hull(k / 16f * 1.92f - 0.96f, z, -0.030f);
                    rib[k] = P(p.x, p.y, p.z);
                }
                m.AddCord(rib, 0.013f, 0.013f, 6, bare * 0.72f);
            }
            foreach (float z in new[] { -0.92f, 0.02f, 0.94f })
            {
                float w = Mathf.Abs(Hull(1f, z, 0f).x) * 2f - 0.06f;
                m.AddBevelBox(P(0f, 0.115f, z), new Vector3(w, 0.026f, 0.23f), q, 0.006f, bare * 0.95f);
            }
            // 船桨横搁在坐板上
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 grip = P(side * 0.10f, 0.150f, -1.05f), blade = P(side * 0.26f, 0.150f, 0.95f);
                m.AddCord(new[] { grip, Vector3.Lerp(grip, blade, 0.5f), blade }, 0.017f, 0.015f, 8, FreshCut * 0.72f);
                m.AddCushion(blade + (blade - grip).normalized * 0.22f, Quaternion.LookRotation(blade - grip, q * Vector3.up), new Vector3(0.068f, 0.009f, 0.25f), 3.4f, 0f, 8, 24, FreshCut * 0.68f, FreshCut * 0.5f);
            }
            // 船头铁环和缆绳
            Vector3 stem = P(0f, 0.30f, -half + 0.02f);
            iron.AddRing(stem, 0.030f, 0.006f, 14, Quaternion.Euler(90f, 30f, 0f));
            // 系在钓台右侧 z = -0.1 的那根木桩上。
            cord.AddCord(CaveShapes.Sag(stem, new Vector3(1.31f, JettyHeight + 0.20f, -0.1f), 0.20f, 16), 0.0095f, 0.0095f, 6, Color.white);
            for (int k = 0; k < 3; k++) cord.AddRing(new Vector3(1.23f, JettyHeight + 0.17f + k * 0.022f, -0.1f), 0.084f, 0.0105f, 14);

            AddBoundWall("Cave Boat Col", new Vector3(at.x, 0.45f, at.z), new Vector3(1.9f, 1.2f, 3.2f));

            // s 为 -1 到 1（左舷到右舷），返回船体坐标。
            Vector3 Hull(float s, float z, float outward)
            {
                float taper = 1f - Mathf.Pow(Mathf.Abs(z / half), 2.5f);
                float beam = 0.055f + 0.56f * taper;
                float sheer = 0.255f + 0.13f * (z / half) * (z / half);
                float depth = 0.36f * (0.42f + 0.58f * taper);
                float a = Mathf.Abs(s);
                float x = Mathf.Sign(s) * beam * Mathf.Pow(a, 0.72f);
                float y = Mathf.Lerp(sheer - depth, sheer, Mathf.Pow(a, 2.1f));
                var n = new Vector3(Mathf.Sign(s) * Mathf.Pow(a, 0.8f), -(1f - a), 0f).normalized;
                return new Vector3(x, y - 0.06f, z) + n * outward;
            }
        }
    }
}
