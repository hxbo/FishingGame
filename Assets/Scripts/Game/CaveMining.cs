using System;
using System.Collections.Generic;
using Fishing.Audio;
using Fishing.Core;
using Fishing.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fishing.Game
{
    public enum ChiselGrade { None, Weak, Miss, Good, Perfect, Shattered }
    public enum ChiselTool { Heavy = 0, Fine = 1 }
    public enum MiningStage { Shell = 0, Cleavage = 1 }

    /// <summary>
    /// 高技术性岩壁采矿系统（「解理寻脉 · 双凿控力 · 应力防裂」）：
    /// 1. 3D 实体裂隙弱点寻点：每处矿脉外围实时生成 3D 发光解理弱点，需将准星对准弱点落凿；
    /// 2. 两阶段真实工艺与双凿切换（右键 / Q）：围岩硬壳期用「重凿」高效破壳，晶簇裸露后切「细凿」精细剥离；
    /// 3. 主动蓄力控力（按住 E 蓄力 → 松开 E 落凿）：控制力度停在金色最佳解理区，力不足效率低、过载会震裂晶脉；
    /// 4. 晶脉震裂应力管理：失误/过载/误用重凿会推高应力，满 100% 矿石震碎缩水；停手缓劲或细凿完美命中可卸力，手法精湛可大幅增重、晋升评级甚至触发品质进阶。
    /// </summary>
    public sealed class CaveMining : MonoBehaviour
    {
        sealed class VeinNode
        {
            public Transform Root;
            public GameObject ShellGo;
            public GameObject GemGo;
            public GameObject WeakSpotGo;
            public MeshFilter GemFilter;
            public MeshRenderer GemRenderer;
            public Material GemMat;
            public Material WeakSpotMat;
            public Mesh RockMesh;
            public Mesh GemMesh;
            public SphereCollider Collider;
            public Vector3 WorldPos;
            public Vector3 Normal;

            public OreInstance Ore;
            public float ShellProgress;   // 0..ShellTarget
            public float ShellTarget;
            public float CleaveProgress;  // 0..CleaveTarget
            public float CleaveTarget;

            public float Integrity = 1f;
            public float Stress;          // 0..1 内部震裂应力
            public float StressPauseTimer;
            public int Combo;
            public int TotalStrikes;
            public int PerfectCount;
            public int AimLockedHits;
            public int MissCount;

            public float WeakAngle;       // 当前 3D 解理弱点在岩脉局部环面上的方位角（弧度）
            public float WeakRadius;      // 弱点距矿脉中心的局部半径
            public Vector3 WeakLocalPos;
            public Vector3 WeakWorldPos;

            public float SweetCenter = 0.56f;
            public float GrowTimer = 1f;

            public bool ActiveToday;
            public bool Mined;
            public float HitShake;
            public float RollDeg;

            public MiningStage Stage => ShellProgress < ShellTarget - 0.001f ? MiningStage.Shell : MiningStage.Cleavage;
            public float TotalProgress
            {
                get
                {
                    float total = ShellTarget + CleaveTarget;
                    if (total <= 0.001f) return 0f;
                    return Mathf.Clamp01((Mathf.Min(ShellProgress, ShellTarget) + Mathf.Min(CleaveProgress, CleaveTarget)) / total);
                }
            }
        }

        sealed class ChipParticle
        {
            public GameObject Go;
            public Vector3 Vel;
            public float Life, MaxLife;
        }

        public CaveBuilder cave;
        public WorldController world;
        public FishingController fishing;
        public CabinSleep sleep;
        public OreInspector inspector;
        public FishingAudio sound;
        public Transform view;
        public Transform rodPivot;
        public Material oreMaterial;
        /// <summary>矿晶用的水晶材质；凿子和碎屑仍用 oreMaterial。</summary>
        public Material gemMaterial;
        public Material rockMaterial;

        public string MiningPrompt { get; private set; } = "";
        public string OreDisplayName { get; private set; } = "";
        public string OreFormLabel { get; private set; } = "";
        public int OreRarity { get; private set; }
        public float MiningProgress { get; private set; }
        public float ShellRatio { get; private set; }
        public float CleaveRatio { get; private set; }
        public MiningStage Stage { get; private set; }
        public ChiselTool CurrentTool { get; private set; } = ChiselTool.Heavy;
        public ChiselTool RecommendedTool => Stage == MiningStage.Shell ? ChiselTool.Heavy : ChiselTool.Fine;
        public bool ToolMatchesStage => CurrentTool == RecommendedTool;
        public bool IsShowingProgress { get; private set; }

        // 高技术采矿核心实时状态（供 HUD 呈现）
        public bool IsTimingActive { get; private set; }
        public bool IsCharging { get; private set; }
        public float ChargePos { get; private set; }
        public float SweetCenter { get; private set; } = 0.56f;
        public float PerfectHalfWidth { get; private set; } = 0.075f;
        public float GoodHalfWidth { get; private set; } = 0.165f;
        public float AimQuality { get; private set; }       // 0..1 对准 3D 解理弱点程度
        public bool AimLocked => AimQuality >= 0.65f;
        public bool HasWeakSpotScreen { get; private set; }
        public Vector2 WeakSpotViewport { get; private set; } // 0..1 屏幕视口坐标（左下为 0,0）
        public float Integrity { get; private set; } = 1f;
        public float Stress { get; private set; }
        public int Combo { get; private set; }
        public ChiselGrade LastGrade { get; private set; }
        public float LastHitPos { get; private set; }
        public float FeedbackTimer { get; private set; }
        public string FeedbackText { get; private set; } = "";

        public int RemainingVeins
        {
            get
            {
                int count = 0;
                foreach (var v in veins) if (v.ActiveToday && !v.Mined) count++;
                return count;
            }
        }

        readonly List<VeinNode> veins = new List<VeinNode>();
        readonly List<ChipParticle> chips = new List<ChipParticle>();
        System.Random rng;
        bool initialized;

        VeinNode activeVein;
        float chargeValue;
        float strikeCooldown;
        float toolSwapAnim;
        float nextRegenCheck = 55f;

        Transform chiselPivot;
        MeshFilter chiselFilter;
        Mesh heavyChiselMesh;
        Mesh fineChiselMesh;
        Mesh weakSpotMesh;
        Material chiselMat;
        float chiselTimer;
        float chiselVisibleTimer;
        Mesh sharedChipMesh;
        Camera viewCam;
        readonly List<Material> tempMats = new List<Material>();

        void Start()
        {
            rng = new System.Random(Environment.TickCount ^ 0x5A3F1);
            nextRegenCheck = NextRegenDelay();
            if (sleep != null) sleep.Slept += OnSlept;
            if (view != null) viewCam = view.GetComponent<Camera>();
            BuildChisel();
            BuildSharedMeshes();
        }

        void OnDestroy()
        {
            if (sleep != null) sleep.Slept -= OnSlept;
            if (heavyChiselMesh != null) Destroy(heavyChiselMesh);
            if (fineChiselMesh != null) Destroy(fineChiselMesh);
            if (weakSpotMesh != null) Destroy(weakSpotMesh);
            if (chiselMat != null) Destroy(chiselMat);
            if (sharedChipMesh != null) Destroy(sharedChipMesh);
            foreach (var v in veins)
            {
                if (v.RockMesh != null) Destroy(v.RockMesh);
                if (v.GemMesh != null) Destroy(v.GemMesh);
                if (v.GemMat != null) Destroy(v.GemMat);
                if (v.WeakSpotMat != null) Destroy(v.WeakSpotMat);
            }
            foreach (var m in tempMats) if (m != null) Destroy(m);
        }

        void BuildChisel()
        {
            if (view == null) return;
            var pivot = new GameObject("Mining Chisel").transform;
            pivot.SetParent(view, false);
            pivot.localPosition = new Vector3(0.22f, -0.18f, 0.36f);
            chiselPivot = pivot;

            heavyChiselMesh = OreVisual.BuildHeavyChiselMesh();
            fineChiselMesh = OreVisual.BuildChiselMesh();
            chiselFilter = pivot.gameObject.AddComponent<MeshFilter>();
            chiselFilter.sharedMesh = heavyChiselMesh;
            var mr = pivot.gameObject.AddComponent<MeshRenderer>();
            if (oreMaterial != null)
            {
                chiselMat = new Material(oreMaterial);
                // 避免溶洞内直照日光把近景钢凿过曝成纯白，呈现深沉厚实的橡木柄与锻钢刃质感
                chiselMat.SetColor("_BaseColor", new Color(0.46f, 0.46f, 0.48f));
                chiselMat.SetFloat("_Smoothness", 0.34f);
                chiselMat.SetFloat("_EmissionStrength", 0.03f);
                mr.sharedMaterial = chiselMat;
            }
            mr.shadowCastingMode = ShadowCastingMode.Off;
            pivot.localScale = Vector3.one * 0.78f;
            pivot.gameObject.SetActive(false);
        }

        void BuildSharedMeshes()
        {
            var cb = new MeshBuilder(true);
            cb.AddColoredRock(Vector3.zero, 0.028f, 1.3f, Color.white);
            sharedChipMesh = cb.ToMesh("OreChip");
            weakSpotMesh = OreVisual.BuildWeakSpotMesh();
        }

        void EnsureVeinsCreated()
        {
            if (initialized || cave == null || cave.OreAnchors.Count == 0) return;
            initialized = true;

            var container = new GameObject("Cave Ore Veins").transform;
            container.SetParent(cave.transform, false);

            for (int i = 0; i < cave.OreAnchors.Count; i++)
            {
                var anchor = cave.OreAnchors[i];
                var root = new GameObject("OreVein_" + i).transform;
                root.SetParent(container, false);
                root.position = anchor.Position;
                root.rotation = Quaternion.LookRotation(anchor.Normal, Vector3.up);

                var shell = new GameObject("RockShell");
                shell.transform.SetParent(root, false);
                Mesh rockMesh = cave.BuildVeinRock(anchor);
                shell.AddComponent<MeshFilter>().sharedMesh = rockMesh;
                var smr = shell.AddComponent<MeshRenderer>();
                smr.sharedMaterial = rockMaterial != null ? rockMaterial : oreMaterial;
                smr.shadowCastingMode = ShadowCastingMode.Off;

                var gem = new GameObject("Crystal");
                gem.transform.SetParent(root, false);
                var gf = gem.AddComponent<MeshFilter>();
                var gr = gem.AddComponent<MeshRenderer>();
                gr.shadowCastingMode = ShadowCastingMode.Off;

                Material gemSource = gemMaterial != null ? gemMaterial : oreMaterial;
                Material gMat = gemSource != null ? new Material(gemSource) : null;
                if (gMat != null) gr.sharedMaterial = gMat;

                // 3D 解理弱点标记（仅在玩家瞄准该矿脉时显现，保持洞壁自然美观）
                var weakGo = new GameObject("WeakSpot");
                weakGo.transform.SetParent(root, false);
                weakGo.AddComponent<MeshFilter>().sharedMesh = weakSpotMesh;
                var wr = weakGo.AddComponent<MeshRenderer>();
                wr.shadowCastingMode = ShadowCastingMode.Off;
                Material wMat = oreMaterial != null ? new Material(oreMaterial) : null;
                if (wMat != null)
                {
                    wMat.SetColor("_BaseColor", new Color(1f, 0.88f, 0.36f));
                    wMat.SetFloat("_EmissionStrength", 1.8f);
                    wr.sharedMaterial = wMat;
                }
                weakGo.SetActive(false);

                var col = root.gameObject.AddComponent<SphereCollider>();
                col.radius = 0.46f;
                col.isTrigger = true;

                veins.Add(new VeinNode
                {
                    Root = root,
                    ShellGo = shell,
                    RockMesh = rockMesh,
                    GemGo = gem,
                    WeakSpotGo = weakGo,
                    GemFilter = gf,
                    GemRenderer = gr,
                    GemMat = gMat,
                    WeakSpotMat = wMat,
                    Collider = col,
                    WorldPos = anchor.Position,
                    Normal = anchor.Normal,
                });
            }

            RefreshAllVeins(false);
        }

        void OnSlept()
        {
            if (!initialized && cave != null) cave.EnsureBuilt();
            EnsureVeinsCreated();
            RefreshAllVeins(true);
            nextRegenCheck = NextRegenDelay();
        }

        void PopulateVein(VeinNode v, float luck, bool animateGrow)
        {
            v.ActiveToday = true;
            v.Mined = false;
            v.Root.gameObject.SetActive(true);
            v.Ore = OreDatabase.Roll(rng, true, luck);
            int r = Mathf.Clamp(v.Ore.Rarity, 0, 5);
            v.ShellProgress = 0f;
            v.ShellTarget = r >= 4 ? 4.0f : r >= 2 ? 3.0f : 2.2f;
            v.CleaveProgress = 0f;
            v.CleaveTarget = r >= 4 ? 4.8f : r >= 2 ? 3.8f : 3.0f;

            v.Integrity = 1f;
            v.Stress = 0f;
            v.StressPauseTimer = 0f;
            v.Combo = 0;
            v.TotalStrikes = 0;
            v.PerfectCount = 0;
            v.AimLockedHits = 0;
            v.MissCount = 0;
            v.HitShake = 0f;
            v.RollDeg = (float)(rng.NextDouble() * 360.0);
            v.GrowTimer = animateGrow ? 0.001f : 1f;

            v.WeakAngle = (float)(rng.NextDouble() * Math.PI * 2.0);
            RelocateWeakSpot(v, true);

            if (v.GemMesh != null) Destroy(v.GemMesh);
            v.GemMesh = OreVisual.BuildVeinMesh(v.Ore);
            v.GemFilter.sharedMesh = v.GemMesh;

            if (v.GemMat != null) v.GemMat.SetFloat("_EmissionStrength", OreVisual.Glow(v.Ore));

            v.ShellGo.SetActive(true);
            v.ShellGo.transform.localScale = animateGrow ? Vector3.one * 0.1f : Vector3.one;

            v.GemGo.SetActive(true);
            v.GemGo.transform.localPosition = Vector3.zero;
            v.GemGo.transform.localRotation = Quaternion.Euler(85f + (float)(rng.NextDouble() * 8.0 - 4.0), 0f, 0f) * Quaternion.Euler(0f, v.RollDeg, 0f);
            v.GemGo.transform.localScale = animateGrow ? Vector3.one * 0.05f : Vector3.one;
            if (v.WeakSpotGo != null) v.WeakSpotGo.SetActive(false);
            v.Collider.enabled = true;
        }

        void RelocateWeakSpot(VeinNode v, bool initial)
        {
            if (!initial)
            {
                float step = Mathf.Deg2Rad * (78f + (float)rng.NextDouble() * 82f) * (rng.NextDouble() < 0.5 ? 1f : -1f);
                v.WeakAngle += step;
            }
            bool shellPhase = v.Stage == MiningStage.Shell;
            // 破壳期弱点在外圈围岩领口，精雕期收紧到晶根解理缝周围
            v.WeakRadius = shellPhase ? (0.17f + (float)rng.NextDouble() * 0.06f) : (0.10f + (float)rng.NextDouble() * 0.055f);
            float zOut = shellPhase ? 0.155f : 0.135f;
            v.WeakLocalPos = new Vector3(Mathf.Cos(v.WeakAngle) * v.WeakRadius, Mathf.Sin(v.WeakAngle) * v.WeakRadius, zOut);
            v.WeakWorldPos = v.Root.TransformPoint(v.WeakLocalPos);

            if (v.WeakSpotGo != null)
            {
                v.WeakSpotGo.transform.localPosition = v.WeakLocalPos;
                v.WeakSpotGo.transform.localRotation = Quaternion.Euler(0f, 0f, v.WeakAngle * Mathf.Rad2Deg);
            }

            // 根据阶段自然设定目标力道区间（重凿破壳偏中强力，细凿精雕偏柔中力）
            v.SweetCenter = shellPhase
                ? 0.56f + (float)rng.NextDouble() * 0.18f
                : 0.42f + (float)rng.NextDouble() * 0.24f;
        }

        /// <summary>刷新岩洞岩壁上的全部矿脉（睡觉醒来后调用）：从 16 处自然岩壁挂点随机激活 9 处，疏密错落。</summary>
        public void RefreshAllVeins(bool notify)
        {
            float luck = fishing != null && fishing.Profile != null ? fishing.Profile.OreLuckBonus : 0f;

            var indices = new List<int>(veins.Count);
            for (int i = 0; i < veins.Count; i++) indices.Add(i);
            for (int i = indices.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (indices[i], indices[j]) = (indices[j], indices[i]);
            }
            int activeCount = Mathf.Min(9, veins.Count);
            var activeSet = new HashSet<int>();
            for (int i = 0; i < activeCount; i++) activeSet.Add(indices[i]);

            for (int i = 0; i < veins.Count; i++)
            {
                var v = veins[i];
                if (!activeSet.Contains(i))
                {
                    v.ActiveToday = false;
                    v.Mined = true;
                    v.Root.gameObject.SetActive(false);
                    v.Collider.enabled = false;
                    continue;
                }
                PopulateVein(v, luck, false);
            }

            if (notify && fishing != null)
                fishing.Notify("清晨 06:15 · 幽谷岩洞岩壁已刷新新的矿脉！");
        }

        /// <summary>不睡觉时的自然矿脉析出：每隔 45~75 秒有小概率在空置岩壁上悄然长出一处新矿脉。</summary>
        void UpdateNaturalRegen(float dt)
        {
            if (!initialized || GameInput.Scripted) return;
            if (sleep != null && sleep.IsSleeping) return;

            nextRegenCheck -= dt;
            if (nextRegenCheck > 0f) return;
            nextRegenCheck = NextRegenDelay();

            if (RemainingVeins >= 12) return;

            var empty = new List<VeinNode>();
            foreach (var v in veins)
                if (!v.ActiveToday || v.Mined) empty.Add(v);
            if (empty.Count == 0) return;

            float luck = fishing != null && fishing.Profile != null ? fishing.Profile.OreLuckBonus : 0f;
            float spawnChance = Mathf.Clamp(0.28f + luck * 0.7f, 0.28f, 0.42f);
            if (rng.NextDouble() > spawnChance) return;

            VeinNode chosen = empty[rng.Next(empty.Count)];
            if (view != null && empty.Count > 1)
            {
                var discreet = empty.FindAll(v => Vector3.Distance(v.WorldPos, view.position) > 4.2f);
                if (discreet.Count > 0) chosen = discreet[rng.Next(discreet.Count)];
            }

            PopulateVein(chosen, luck, true);

            if (world != null && world.CurrentMap == "cave")
            {
                sound?.PlayVeinRegen();
                if (fishing != null && fishing.State == FishingState.Idle)
                    fishing.Notify("岩壁深处传来细微晶鸣，似乎有一处新的矿脉析出了…");
            }
        }

        float NextRegenDelay() => 45f + (float)rng.NextDouble() * 30f;

        void Update()
        {
            float dt = Time.deltaTime;
            UpdateChips(dt);
            UpdateChiselAnimation(dt);
            if (FeedbackTimer > 0f) FeedbackTimer = Mathf.Max(0f, FeedbackTimer - dt);
            if (toolSwapAnim > 0f) toolSwapAnim = Mathf.Max(0f, toolSwapAnim - dt * 3.8f);

            UpdateNaturalRegen(dt);

            if (world == null || world.CurrentMap != "cave")
            {
                ClearPrompt();
                return;
            }

            EnsureVeinsCreated();
            UpdateVeinFeedback(dt);

            if (strikeCooldown > 0f) strikeCooldown -= dt;

            bool busy = (sleep != null && sleep.IsSleeping)
                || (inspector != null && inspector.IsInspecting)
                || (fishing != null && fishing.State != FishingState.Idle)
                || GameInput.Blocked || (GameInput.Scripted && !GameInput.ScriptExplore);

            if (busy || view == null)
            {
                ClearPrompt();
                return;
            }

            VeinNode target = FindLookedVein();
            if (target == null)
            {
                ClearPrompt();
                return;
            }

            if (target != activeVein)
            {
                if (activeVein != null && activeVein.WeakSpotGo != null)
                    activeVein.WeakSpotGo.SetActive(false);
                activeVein = target;
                IsCharging = false;
                chargeValue = 0f;
            }

            // 只要注视着矿脉，就展示手中凿具与该矿脉上的 3D 解理弱点
            chiselVisibleTimer = Mathf.Max(chiselVisibleTimer, 0.25f);
            if (target.WeakSpotGo != null && !target.WeakSpotGo.activeSelf)
                target.WeakSpotGo.SetActive(true);

            // 右键或 Q 一键切换「重凿破壳 / 细凿精雕」
            if (!IsCharging && GameInput.ToolSwitchDown)
            {
                CurrentTool = CurrentTool == ChiselTool.Heavy ? ChiselTool.Fine : ChiselTool.Heavy;
                SyncChiselMesh();
                toolSwapAnim = 1f;
                sound?.PlayToolSwitch(CurrentTool == ChiselTool.Fine);
            }

            int r = target.Ore != null ? Mathf.Clamp(target.Ore.Rarity, 0, 5) : 0;

            // 1. 计算玩家准星与 3D 裂隙弱点的真实空间对准度
            target.WeakWorldPos = target.Root.TransformPoint(target.WeakLocalPos);
            Vector3 toSpot = (target.WeakWorldPos - view.position).normalized;
            float angleDeg = Vector3.Angle(view.forward, toSpot);
            AimQuality = Mathf.Clamp01(1f - (angleDeg - 2.4f) / 7.6f);

            Camera cam = viewCam != null ? viewCam : Camera.main;
            if (cam != null)
            {
                Vector3 vp = cam.WorldToViewportPoint(target.WeakWorldPos);
                HasWeakSpotScreen = vp.z > 0.05f && vp.x >= -0.05f && vp.x <= 1.05f && vp.y >= -0.05f && vp.y <= 1.05f;
                WeakSpotViewport = new Vector2(vp.x, vp.y);
            }
            else
            {
                HasWeakSpotScreen = false;
            }

            // 对准 3D 弱点时甜区宽敞清晰，未对准时甜区大幅收缩（逼真考验寻点精准度）
            float basePerfect = Mathf.Lerp(0.084f, 0.056f, r / 5f);
            float baseGood = Mathf.Lerp(0.185f, 0.132f, r / 5f);
            float aimScale = Mathf.Lerp(0.45f, 1.06f, AimQuality);
            float toolScale = (target.Stage == MiningStage.Cleavage && CurrentTool == ChiselTool.Heavy) ? 0.65f : 1.0f;
            PerfectHalfWidth = basePerfect * aimScale * toolScale;
            GoodHalfWidth = baseGood * Mathf.Lerp(0.68f, 1.04f, AimQuality) * toolScale;

            // 3D 弱点随准星锁定呼吸与变色
            if (target.WeakSpotGo != null)
            {
                float pulse = 1f + 0.12f * Mathf.Sin(Time.time * (AimLocked ? 9f : 4f));
                float shrink = Mathf.Lerp(1.06f, 0.86f, AimQuality);
                target.WeakSpotGo.transform.localScale = Vector3.one * (pulse * shrink);
                if (target.WeakSpotMat != null)
                {
                    Color c = AimLocked ? new Color(1f, 0.94f, 0.45f)
                        : target.Stress > 0.7f ? new Color(1f, 0.42f, 0.30f)
                        : new Color(0.95f, 0.76f, 0.28f);
                    target.WeakSpotMat.SetColor("_BaseColor", c);
                    target.WeakSpotMat.SetFloat("_EmissionStrength", AimLocked ? 2.4f : 1.35f);
                }
            }

            // 2. 更新 HUD 暴露数据
            OreSpecies sp = target.Ore?.Species;
            OreDisplayName = sp != null ? sp.Name : "天然矿石";
            OreFormLabel = target.Ore != null ? target.Ore.FormName : "";
            OreRarity = r;
            Stage = target.Stage;
            ShellRatio = target.ShellTarget > 0f ? Mathf.Clamp01(target.ShellProgress / target.ShellTarget) : 1f;
            CleaveRatio = target.CleaveTarget > 0f ? Mathf.Clamp01(target.CleaveProgress / target.CleaveTarget) : 0f;
            MiningProgress = target.TotalProgress;
            SweetCenter = target.SweetCenter;
            Integrity = target.Integrity;
            Stress = target.Stress;
            Combo = target.Combo;
            IsShowingProgress = true;
            IsTimingActive = true;
            MiningPrompt = target.Stage == MiningStage.Shell
                ? $"[围岩破壳] 对准裂隙按住 E 蓄力「{OreDisplayName}」"
                : $"[解理精雕] 细凿控力剥离「{OreDisplayName}」";

            if (target.GemMat != null && target.Ore != null)
            {
                float baseGlow = OreVisual.Glow(target.Ore);
                float focusBoost = AimLocked ? 0.55f : 0f;
                float chargeBoost = IsCharging ? chargeValue * 0.65f : 0f;
                target.GemMat.SetFloat("_EmissionStrength", baseGlow + focusBoost + chargeBoost);
            }

            // 3. 蓄力控力落凿交互（按住 E 蓄力，松开 E 落凿；自动化脚本单帧触发自动走标准力道）
            if (GameInput.Scripted)
            {
                if (GameInput.InteractDown && strikeCooldown <= 0f)
                {
                    CurrentTool = RecommendedTool;
                    SyncChiselMesh();
                    AimQuality = 1f;
                    StrikeVein(target, target.SweetCenter);
                }
                ChargePos = 0f;
                return;
            }

            if (strikeCooldown <= 0f)
            {
                if (!IsCharging && GameInput.InteractDown)
                {
                    IsCharging = true;
                    chargeValue = 0.04f;
                }
                else if (IsCharging)
                {
                    // 细凿蓄力更线性可控，重凿起势更快、力道更猛
                    float speed = Mathf.Lerp(0.84f, 1.18f, r / 5f) * (CurrentTool == ChiselTool.Heavy ? 1.12f : 0.90f);
                    chargeValue += dt * speed;

                    if (chargeValue >= 1.0f)
                    {
                        // 蓄力过头爆表：自动落下一记过载重击
                        IsCharging = false;
                        StrikeVein(target, 1.0f);
                        chargeValue = 0f;
                    }
                    else if (!GameInput.InteractHeld || GameInput.InteractUp)
                    {
                        float released = chargeValue;
                        IsCharging = false;
                        chargeValue = 0f;
                        StrikeVein(target, released);
                    }
                }
            }
            else if (IsCharging && !GameInput.InteractHeld)
            {
                IsCharging = false;
                chargeValue = 0f;
            }

            ChargePos = IsCharging ? Mathf.Clamp01(chargeValue) : 0f;
        }

        void SyncChiselMesh()
        {
            if (chiselFilter == null) return;
            chiselFilter.sharedMesh = CurrentTool == ChiselTool.Heavy ? heavyChiselMesh : fineChiselMesh;
        }

        void ClearPrompt()
        {
            if (activeVein != null)
            {
                if (!activeVein.Mined && activeVein.GemMat != null && activeVein.Ore != null)
                    activeVein.GemMat.SetFloat("_EmissionStrength", OreVisual.Glow(activeVein.Ore));
                if (activeVein.WeakSpotGo != null)
                    activeVein.WeakSpotGo.SetActive(false);
            }
            activeVein = null;
            IsCharging = false;
            chargeValue = 0f;
            ChargePos = 0f;
            HasWeakSpotScreen = false;
            AimQuality = 0f;
            MiningPrompt = "";
            IsShowingProgress = false;
            IsTimingActive = false;
        }

        VeinNode FindLookedVein()
        {
            VeinNode best = null;
            float bestScore = 0.62f;
            Vector3 eyePos = view.position;
            Vector3 fwd = view.forward;

            foreach (var v in veins)
            {
                if (!v.ActiveToday || v.Mined || v.Root == null) continue;
                Vector3 to = v.WorldPos - eyePos;
                float dist = to.magnitude;
                if (dist > 3.6f || dist < 0.25f) continue;
                float dot = Vector3.Dot(fwd, to / dist);
                if (dot > bestScore)
                {
                    bestScore = dot;
                    best = v;
                }
            }
            return best;
        }

        void StrikeVein(VeinNode v, float force)
        {
            strikeCooldown = CurrentTool == ChiselTool.Heavy ? 0.42f : 0.32f;
            chiselTimer = strikeCooldown;
            chiselVisibleTimer = 2.0f;

            bool shellStage = v.Stage == MiningStage.Shell;
            bool rightTool = (shellStage && CurrentTool == ChiselTool.Heavy) || (!shellStage && CurrentTool == ChiselTool.Fine);
            bool heavyOnCrystal = !shellStage && CurrentTool == ChiselTool.Heavy;
            bool aimGood = AimQuality >= 0.65f;
            bool aimOff = AimQuality < 0.42f;

            float delta = force - v.SweetCenter;
            float absDelta = Mathf.Abs(delta);
            LastHitPos = force;
            FeedbackTimer = 1.45f;
            v.TotalStrikes++;
            v.StressPauseTimer = 0.85f;

            ChiselGrade grade;
            float gain;
            float stressDelta;

            if (absDelta <= PerfectHalfWidth && !heavyOnCrystal)
            {
                grade = ChiselGrade.Perfect;
                v.Combo++;
                v.PerfectCount++;
                if (aimGood) v.AimLockedHits++;

                if (shellStage)
                {
                    gain = rightTool ? 1.85f : 0.85f;
                    stressDelta = aimGood ? 0.04f : 0.14f;
                    v.Integrity = Mathf.Min(1.38f, v.Integrity + (aimGood ? 0.06f : 0.02f));
                    FeedbackText = rightTool
                        ? (aimGood ? $"★ 完美破壳！连击 ×{v.Combo}（高效剥岩 · 完整度提升）" : "★ 精准力道！对准金色裂隙效果更佳")
                        : "★ 细凿精准！硬壳期右键换「重凿」破岩更快";
                }
                else
                {
                    gain = aimGood ? 1.65f : 1.15f;
                    // 细凿精准命中可主动稳脉卸力！
                    stressDelta = aimGood ? -0.18f : -0.06f;
                    v.Integrity = Mathf.Min(1.38f, v.Integrity + (aimGood ? 0.09f : 0.04f));
                    FeedbackText = aimGood
                        ? $"★ 完美解理！连击 ×{v.Combo}（应力 -18% · 净重提升）"
                        : "★ 细凿顺纹！对准裂隙可进一步稳脉升品";
                }
            }
            else if (absDelta <= GoodHalfWidth && !heavyOnCrystal)
            {
                grade = ChiselGrade.Good;
                v.Combo++;
                if (aimGood) v.AimLockedHits++;

                if (shellStage)
                {
                    gain = rightTool ? 1.20f : 0.60f;
                    stressDelta = aimOff ? 0.18f : 0.08f;
                    FeedbackText = !rightTool
                        ? "细凿啃硬壳偏慢 · 右键切「重凿」高效破壳"
                        : (aimOff ? "未对准裂隙 · 破岩震动偏大" : "稳健破壳 · 围岩松动");
                }
                else
                {
                    gain = aimGood ? 1.05f : 0.78f;
                    stressDelta = aimOff ? 0.16f : 0.05f;
                    FeedbackText = aimOff
                        ? "未锁紧解理缝 · 应力微升"
                        : (v.Combo >= 2 ? $"顺纹剥离 · 连击 ×{v.Combo}" : "顺纹剥离 · 完整无损");
                }
            }
            else if (delta < -GoodHalfWidth && !heavyOnCrystal)
            {
                // 蓄力不足（轻敲）——不至于爆震，但效率很低
                grade = ChiselGrade.Weak;
                v.Combo = 0;
                gain = shellStage ? (rightTool ? 0.55f : 0.30f) : 0.45f;
                stressDelta = 0.04f;
                FeedbackText = "力道偏轻 · 长按 E 蓄至金色区间再松手";
            }
            else
            {
                // 过载震裂 或 在裸露晶簇期错用重凿！
                grade = ChiselGrade.Miss;
                v.Combo = 0;
                v.MissCount++;
                gain = heavyOnCrystal ? 0.90f : 0.65f;
                stressDelta = heavyOnCrystal ? 0.36f : (aimOff ? 0.32f : 0.24f);
                float dmg = heavyOnCrystal ? 0.16f : 0.12f;
                v.Integrity = Mathf.Max(0.48f, v.Integrity - dmg);
                FeedbackText = heavyOnCrystal
                    ? "晶簇已裸露！重凿剧震受损 · 快右键切换「细凿」！"
                    : (force >= 0.98f ? "蓄力过载震裂！应力激增 · 完整度下降" : "落凿过重震偏！晶脉应力飙升");
            }

            v.Stress = Mathf.Clamp01(v.Stress + stressDelta);

            // 检查是否震裂爆满（应力 100% → 晶脉当场崩裂！）
            bool shattered = v.Stress >= 0.999f;
            if (shattered)
            {
                grade = ChiselGrade.Shattered;
                v.Integrity = Mathf.Min(v.Integrity, 0.48f);
                FeedbackText = "✖ 应力爆表！晶脉崩裂受损，仅抢救出残矿…";
            }
            else
            {
                if (shellStage)
                {
                    float prev = v.ShellProgress;
                    v.ShellProgress = Mathf.Min(v.ShellTarget, v.ShellProgress + gain);
                    if (prev < v.ShellTarget - 0.001f && v.ShellProgress >= v.ShellTarget - 0.001f)
                    {
                        // 刚好破完围岩，进入解理精雕阶段！
                        FeedbackText = "✦ 围岩已破开！右键切换「细凿」沿裂隙精雕晶簇！";
                        sound?.PlayChiselPerfect(2);
                    }
                }
                else
                {
                    v.CleaveProgress = Mathf.Min(v.CleaveTarget, v.CleaveProgress + gain);
                }
            }

            LastGrade = grade;
            v.HitShake = (grade == ChiselGrade.Perfect || grade == ChiselGrade.Miss || shattered) ? 1.35f : 0.95f;
            float progress = v.TotalProgress;

            // 更新矿脉外观：壳层随破壳进度剥落，晶簇随精雕进度探出
            float shellP = Mathf.Clamp01(v.ShellProgress / Mathf.Max(0.01f, v.ShellTarget));
            float cleaveP = Mathf.Clamp01(v.CleaveProgress / Mathf.Max(0.01f, v.CleaveTarget));
            v.ShellGo.transform.localScale = new Vector3(
                Mathf.Lerp(1f, 0.72f, shellP),
                Mathf.Lerp(1f, 0.72f, shellP),
                Mathf.Lerp(1f, 0.34f, shellP));
            v.GemGo.transform.localScale = Vector3.one * Mathf.Lerp(0.95f, 1.18f, progress);
            v.GemGo.transform.localPosition = new Vector3(0f, 0f, 0.03f * shellP + 0.055f * cleaveP);

            OreSpecies sp = v.Ore?.Species;
            Color sparkCol = shattered ? new Color(0.42f, 0.40f, 0.38f)
                : grade == ChiselGrade.Perfect ? new Color(1f, 0.90f, 0.40f)
                : grade == ChiselGrade.Miss ? new Color(0.55f, 0.46f, 0.42f)
                : (sp != null ? Color.Lerp(sp.PrimaryColor, sp.AccentColor, 0.55f) : Color.white);
            bool completed = shattered || v.CleaveProgress >= v.CleaveTarget - 0.001f;
            int chipCount = completed ? 18 : grade == ChiselGrade.Perfect ? 10 : 6;
            SpawnChips(v.WeakWorldPos, v.Normal, sparkCol, chipCount);

            if (!completed)
            {
                RelocateWeakSpot(v, false);
                if (grade == ChiselGrade.Perfect) sound?.PlayChiselPerfect(v.Combo);
                else if (grade == ChiselGrade.Miss) sound?.PlayStressCrack();
                else if (grade == ChiselGrade.Weak) sound?.PlayChiselMiss();
                else if (CurrentTool == ChiselTool.Heavy) sound?.PlayChiselHeavy(progress);
                else sound?.PlayChiselHit(progress);
                return;
            }

            // ---- 开采结算 ----
            OreInstance ore = v.Ore;
            bool rarityUp = false;
            bool gradeUp = false;
            bool flawlessRed = false;

            if (shattered)
            {
                sound?.PlayStressCrack();
                // 震碎惩戒：非红色品质评级下调一档（红色依规则保持 S 级）
                if (ore.Rarity < (int)Rarity.Red)
                {
                    string g = ore.DisplayGrade;
                    ore.Grade = g == "S" ? "A" : g == "A" ? "B" : "C";
                }
            }
            else
            {
                float perfectRatio = v.TotalStrikes > 0 ? v.PerfectCount / (float)v.TotalStrikes : 0f;
                // 精湛手法奖励 1：高完整度无失误可触发「精雕升品」（品质 +1 档）
                if (v.MissCount == 0 && v.PerfectCount >= 3 && perfectRatio >= 0.45f && ore.Rarity < (int)Rarity.Red)
                {
                    double upChance = Mathf.Clamp(0.40f + perfectRatio * 0.42f, 0.40f, 0.80f);
                    if (rng.NextDouble() < upChance)
                    {
                        ore.Rarity++;
                        if (ore.Rarity >= (int)Rarity.Red) ore.Grade = "S";
                        rarityUp = true;
                    }
                }
                // 精湛手法奖励 2：精准对准弱点且零失误可触发「评级晋升」（C→B→A→S）
                if (v.MissCount == 0 && v.AimLockedHits >= 3 && v.Integrity >= 1.12f && ore.DisplayGrade != "S")
                {
                    ore.Grade = OreDatabase.PromoteGrade(ore.DisplayGrade);
                    gradeUp = true;
                }
                // 顶级红矿无瑕开采奖励：额外完整度溢价（最高 148%）
                if (ore.Rarity >= (int)Rarity.Red && v.MissCount == 0 && v.PerfectCount >= 3 && v.AimLockedHits >= 3)
                {
                    v.Integrity = Mathf.Min(1.48f, v.Integrity + 0.12f);
                    flawlessRed = true;
                }
                sound?.PlayOreBreak(ore.Rarity);
            }

            ore.Carats = (float)Math.Round(Mathf.Max(0.8f, ore.Carats * v.Integrity), 1);
            ore.RecalculatePrice();

            v.Mined = true;
            v.ShellGo.SetActive(false);
            v.GemGo.SetActive(false);
            if (v.WeakSpotGo != null) v.WeakSpotGo.SetActive(false);
            v.Collider.enabled = false;
            chiselVisibleTimer = 0.25f;
            activeVein = null;
            IsTimingActive = false;
            IsCharging = false;
            HasWeakSpotScreen = false;

            if (fishing != null && fishing.Profile != null)
            {
                fishing.Profile.AddOre(ore);
                fishing.Save();
                if (shattered)
                    fishing.Notify($"晶脉震碎！仅抢救出受损「{sp?.Name ?? "矿石"}」（{ore.Carats:F1} 克拉 · {ore.DisplayGrade}级）");
                else if (flawlessRed)
                    fishing.Notify($"★ 传世无瑕！完美采出顶级「{sp?.Name ?? "矿石"}」S级（{ore.Carats:F1} 克拉）！");
                else if (rarityUp && gradeUp)
                    fishing.Notify($"★ 大师精雕！「{sp?.Name ?? "矿石"}」品质进阶且晋升 {ore.DisplayGrade}级（{ore.Carats:F1} 克拉）！");
                else if (rarityUp)
                    fishing.Notify($"★ 精雕升品！「{sp?.Name ?? "矿石"}」完好采出并进阶为更高品质（{ore.Carats:F1} 克拉）！");
                else if (gradeUp)
                    fishing.Notify($"★ 工艺晋级！「{sp?.Name ?? "矿石"}」评级提升至 {ore.DisplayGrade}级（{ore.Carats:F1} 克拉）！");
                else if (v.Integrity >= 1.10f)
                    fishing.Notify($"完美手法！采出高完整度「{sp?.Name ?? "矿石"}」（{ore.Carats:F1} 克拉）");
            }

            if (inspector != null)
                inspector.Open(ore);
            else if (fishing != null)
                fishing.Notify($"成功采出 {sp?.Name ?? "矿石"}（{ore.Carats:F1} 克拉）！");
        }

        void UpdateVeinFeedback(float dt)
        {
            foreach (var v in veins)
            {
                if (!v.ActiveToday || v.Mined || v.GemGo == null) continue;

                // 停手缓劲时，晶脉内部余震应力会缓慢平复
                if (v.StressPauseTimer > 0f)
                {
                    v.StressPauseTimer = Mathf.Max(0f, v.StressPauseTimer - dt);
                }
                else if (v.Stress > 0f)
                {
                    v.Stress = Mathf.Max(0f, v.Stress - dt * 0.14f);
                }

                if (v.GrowTimer < 1f)
                {
                    v.GrowTimer = Mathf.Min(1f, v.GrowTimer + dt * 1.2f);
                    float s = Mathf.SmoothStep(0.05f, 1f, v.GrowTimer);
                    v.ShellGo.transform.localScale = Vector3.one * s;
                    v.GemGo.transform.localScale = Vector3.one * s;
                }

                float shellP = Mathf.Clamp01(v.ShellProgress / Mathf.Max(0.01f, v.ShellTarget));
                float cleaveP = Mathf.Clamp01(v.CleaveProgress / Mathf.Max(0.01f, v.CleaveTarget));
                float baseZ = 0.03f * shellP + 0.055f * cleaveP;

                if (v.HitShake > 0f)
                {
                    v.HitShake = Mathf.Max(0f, v.HitShake - dt * 5f);
                    float s = v.HitShake * 0.024f;
                    v.GemGo.transform.localPosition = new Vector3(
                        Mathf.Sin(Time.time * 95f) * s,
                        Mathf.Cos(Time.time * 78f) * s,
                        baseZ);
                }
                else if (v.Stress > 0.62f)
                {
                    // 高应力临界微震：直观提醒玩家稳住节奏！
                    float t = Mathf.InverseLerp(0.62f, 1f, v.Stress) * 0.008f;
                    v.GemGo.transform.localPosition = new Vector3(
                        Mathf.Sin(Time.time * 130f) * t,
                        Mathf.Cos(Time.time * 115f) * t,
                        baseZ);
                }
                else
                {
                    v.GemGo.transform.localPosition = new Vector3(0f, 0f, baseZ);
                }
            }
        }

        void UpdateChiselAnimation(float dt)
        {
            if (chiselPivot == null) return;
            if (chiselVisibleTimer > 0f) chiselVisibleTimer -= dt;
            bool show = chiselVisibleTimer > 0f && (inspector == null || !inspector.IsInspecting);
            if (chiselPivot.gameObject.activeSelf != show)
                chiselPivot.gameObject.SetActive(show);
            if (!show) return;

            float pullBack = 0f;
            float pitch = 0f;
            float roll = 0f;
            float jitter = 0f;

            if (chiselTimer > 0f)
            {
                float dur = CurrentTool == ChiselTool.Heavy ? 0.42f : 0.32f;
                chiselTimer = Mathf.Max(0f, chiselTimer - dt);
                float u = 1f - chiselTimer / dur;
                pullBack = u < 0.25f ? Mathf.Lerp(-0.07f, 0.16f, u / 0.25f) : Mathf.Lerp(0.16f, 0f, (u - 0.25f) / 0.75f);
                pitch = u < 0.25f ? Mathf.Lerp(-16f, 18f, u / 0.25f) : Mathf.Lerp(18f, 0f, (u - 0.25f) / 0.75f);
            }
            else if (IsCharging)
            {
                // 按住 E 蓄力时，凿子随力道平滑后撤并产生真实发力微颤
                pullBack = -0.10f * chargeValue;
                pitch = -22f * chargeValue;
                if (chargeValue > SweetCenter + GoodHalfWidth * 0.6f)
                    jitter = Mathf.Sin(Time.time * 85f) * 0.005f;
            }

            if (toolSwapAnim > 0f)
                roll = Mathf.Sin(toolSwapAnim * Mathf.PI) * 42f;

            float xOff = CurrentTool == ChiselTool.Heavy ? 0.24f : 0.21f;
            chiselPivot.localPosition = new Vector3(xOff - pullBack * 0.20f + jitter, -0.18f + pullBack * 0.09f, 0.42f + pullBack);
            chiselPivot.localRotation = Quaternion.Euler(pitch - 10f, -20f, 14f + roll);
        }

        void SpawnChips(Vector3 pos, Vector3 normal, Color color, int count)
        {
            Material mat = oreMaterial != null ? new Material(oreMaterial) : null;
            if (mat != null)
            {
                mat.SetColor("_BaseColor", color);
                mat.SetFloat("_EmissionStrength", 0.9f);
                tempMats.Add(mat);
            }

            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("OreChip");
                go.transform.position = pos + UnityEngine.Random.insideUnitSphere * 0.05f;
                go.transform.localScale = Vector3.one * UnityEngine.Random.Range(0.55f, 1.35f);
                go.AddComponent<MeshFilter>().sharedMesh = sharedChipMesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = (i % 3 == 0 && rockMaterial != null) ? rockMaterial : mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;

                Vector3 vel = (normal * UnityEngine.Random.Range(1.0f, 2.6f)
                    + UnityEngine.Random.insideUnitSphere * 1.4f
                    + Vector3.up * UnityEngine.Random.Range(0.8f, 2.2f));
                chips.Add(new ChipParticle { Go = go, Vel = vel, Life = 0f, MaxLife = UnityEngine.Random.Range(0.45f, 0.85f) });
            }
        }

        void UpdateChips(float dt)
        {
            for (int i = chips.Count - 1; i >= 0; i--)
            {
                var c = chips[i];
                c.Life += dt;
                if (c.Life >= c.MaxLife || c.Go == null)
                {
                    if (c.Go != null) Destroy(c.Go);
                    chips.RemoveAt(i);
                    continue;
                }
                c.Vel += Vector3.down * (9.5f * dt);
                c.Go.transform.position += c.Vel * dt;
                c.Go.transform.Rotate(360f * dt, 240f * dt, 0f);
                float fade = 1f - c.Life / c.MaxLife;
                c.Go.transform.localScale = Vector3.one * fade;
            }
        }
    }
}
