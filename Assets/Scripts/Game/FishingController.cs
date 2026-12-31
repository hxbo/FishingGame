using System;
using System.IO;
using Fishing.Audio;
using Fishing.Core;
using Fishing.Fish;
using Fishing.Tackle;
using Fishing.World;
using UnityEngine;

namespace Fishing.Game
{
    public enum FishingState { Idle, Charging, Flying, Waiting, Fighting, Showing, ReelingMystery, ShowingMystery }

    /// <summary>钓鱼主流程：蓄力抛竿、等口、提竿、搏鱼、展示渔获。</summary>
    public sealed class FishingController : MonoBehaviour
    {
        const float ChargeSeconds = 1.3f;
        const float JumpSeconds = 0.9f;
        const float RetrieveDistance = 3.5f;
        /// <summary>把鱼从水里提到面前的时间。</summary>
        const float LiftSeconds = 1.25f;
        /// <summary>拟饵从线结到钩尖的长度，路亚时鱼挂在钩上。</summary>
        const float LureLength = 0.1f;

        [Header("场景引用")]
        public Transform view;
        public Transform rodPivot;
        public RodRig rod;
        public FishingLine line;
        public Transform tackle;
        public GameObject floatVisual;
        public GameObject lureVisual;
        public FishVisual fishVisual;
        public HandRig hands;
        public FishingAudio sound;
        public RodCharmRig rodCharm;
        public OreInspector inspector;
        public Material oreMaterial;
        /// <summary>捞起矿石时用的水晶材质；宝箱、漂流瓶和靴子用 oreMaterial。</summary>
        public Material gemMaterial;

        /// <summary>由昼夜系统设置。</summary>
        [NonSerialized] public bool night;
        /// <summary>当前所在钓场："lake" 或 "cave"，由 WorldController 写入。</summary>
        [NonSerialized] public string CurrentMap = "lake";

        public PlayerProfile Profile { get; private set; }
        public FishingState State { get; private set; }
        public BiteModel Bite { get; private set; }
        public FightModel Fight { get; private set; }
        public FishInstance Caught { get; private set; }
        public CatchReport Report { get; private set; }
        public MysteryCatch CaughtMystery { get; private set; }
        public float MysteryDistance { get; private set; }
        /// <summary>抛竿蓄力 0–1。</summary>
        public float Power { get; private set; }
        /// <summary>镜头震动强度 0–1，会自行衰减。</summary>
        public float Shake { get; private set; }
        public string Message { get; private set; } = "";
        public float MessageAge => Time.time - messageTime;
        /// <summary>鱼提到面前后过了多久，起鱼途中为负。</summary>
        public float ShowAge => stateTime - LiftSeconds;

        /// <summary>线在水里时玩家不能走动。</summary>
        public bool LineOut => State != FishingState.Idle && State != FishingState.Charging;

        /// <summary>水花出现时触发：位置、强度 0–1。</summary>
        public event Action<Vector3, float> Splashed;

        System.Random rng;
        FishInstance hooked;
        MysteryCatch pendingMystery;
        Bait bait;

        GameObject mysteryVisual;
        MeshFilter mysteryFilter;
        MeshRenderer mysteryRenderer;
        Mesh mysteryMesh;
        Material mysteryMat, mysteryGemMat;

        float chargeTime, messageTime, stateTime;
        Vector3 flightVelocity, tackleVelocity;
        float flightLeft;
        float bearing, startBearing;
        float jumpTime;
        float rippleTimer;
        float reelInput;
        float wallAvoid;
        Vector3 pose;
        Vector3 rodRestLocalPos;
        Light showLight;

        // 起鱼：出水时的位置和朝向，以及按体长算好的举竿姿势、距离和留线长度。
        Vector3 liftFrom, showPose;
        Quaternion liftRotation;
        float showDistance, hangLength;
        bool clearOfWater;

        /// <summary>自动试玩用的存档目录，平时为空。</summary>
        public static string SaveFolder;
        /// <summary>自动试玩指定要钓上的鱼，平时为空。</summary>
        public static FishInstance TestFish;

        static string SavePath => Path.Combine(SaveFolder ?? Application.persistentDataPath, "profile.json");

        void Awake()
        {
            rng = new System.Random();
            Profile = Load();
            if (rodPivot != null) rodRestLocalPos = rodPivot.localPosition;
        }

        void Start()
        {
            fishVisual.gameObject.SetActive(false);
            CreateShowLight();
            CreateMysteryVisual();
            RefreshTackle();
            tackle.position = rod.TipPosition + Vector3.down * 0.6f;
            Say("按住左键蓄力，松开抛竿");
        }

        void OnDestroy()
        {
            if (mysteryMesh != null) Destroy(mysteryMesh);
            if (mysteryMat != null) Destroy(mysteryMat);
            if (mysteryGemMat != null) Destroy(mysteryGemMat);
        }

        void CreateMysteryVisual()
        {
            mysteryVisual = new GameObject("Mystery Catch Visual");
            mysteryFilter = mysteryVisual.AddComponent<MeshFilter>();
            mysteryRenderer = mysteryVisual.AddComponent<MeshRenderer>();
            mysteryRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (oreMaterial != null)
            {
                mysteryMat = new Material(oreMaterial);
                mysteryRenderer.sharedMaterial = mysteryMat;
            }
            if (gemMaterial != null) mysteryGemMat = new Material(gemMaterial);
            mysteryVisual.SetActive(false);
        }

        /// <summary>展示渔获时的补光。太阳在对岸，鱼朝向玩家的一面总是背光。</summary>
        void CreateShowLight()
        {
            var go = new GameObject("Show Light");
            go.transform.SetParent(view, false);
            go.transform.localPosition = new Vector3(-0.5f, 0.45f, 0f);
            showLight = go.AddComponent<Light>();
            showLight.type = LightType.Point;
            showLight.color = new Color(1f, 0.95f, 0.88f);
            showLight.shadows = LightShadows.None;
            showLight.enabled = false;
        }

        /// <summary>更换装备后调用。</summary>
        public void RefreshTackle()
        {
            bool isFloat = Profile.Rod.Method == FishingMethod.Float;
            floatVisual.SetActive(isFloat);
            lureVisual.SetActive(!isFloat);
            rod.flex = Profile.Rod.Flex;
            SyncRodCharm();
        }

        public void SyncRodCharm()
        {
            if (rodCharm != null && Profile != null)
                rodCharm.SetOre(Profile.EquippedOre);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            stateTime += dt;
            Shake = Mathf.MoveTowards(Shake, 0f, dt * 1.6f);
            reelInput = 0f;
            sound.dragSpeed = 0f;
            sound.tension = 0f;

            switch (State)
            {
                case FishingState.Idle: UpdateIdle(); break;
                case FishingState.Charging: UpdateCharging(dt); break;
                case FishingState.Flying: UpdateFlying(dt); break;
                case FishingState.Waiting: UpdateWaiting(dt); break;
                case FishingState.Fighting: UpdateFighting(dt); break;
                case FishingState.Showing: UpdateShowing(); break;
                case FishingState.ReelingMystery: UpdateReelingMystery(dt); break;
                case FishingState.ShowingMystery: UpdateShowingMystery(); break;
            }

            sound.reelSpeed = reelInput;
            hands.reeling = reelInput;
            hands.onCrank = LineOut && State != FishingState.Flying;
            hands.strain = State == FishingState.Fighting ? Fight.Tension : 0f;
            hands.holdingLine = State == FishingState.Charging;
            hands.releasing = State == FishingState.Flying;
            UpdatePose(dt);
        }

        // ---- 各阶段 ----

        void UpdateIdle()
        {
            HangTackle();
            if (GameInput.InspectDown && inspector != null && Profile.EquippedOre != null)
            {
                inspector.Open(Profile.EquippedOre);
                return;
            }
            if (GameInput.PrimaryDown) Enter(FishingState.Charging);
        }

        void UpdateCharging(float dt)
        {
            HangTackle();
            chargeTime += dt;
            // 蓄满后回落，需要把握松手时机。
            Power = Mathf.PingPong(chargeTime / ChargeSeconds, 1f);
            if (!GameInput.PrimaryHeld) Cast();
        }

        void Cast()
        {
            Vector3 forward = Flat(view.forward);
            float distance = Mathf.Lerp(4f, Profile.Rod.CastDistance, Power);
            Vector3 start = rod.TipPosition;
            Vector3 target = view.position + forward * distance;
            target.y = WaterSurface.Instance.HeightAt(target);

            flightLeft = 0.55f + distance * 0.028f;
            flightVelocity = (target - start) / flightLeft - 0.5f * flightLeft * Physics.gravity;
            tackle.position = start;

            sound.PlayCast(Power);
            rod.Kick(new Vector2(0f, -9f * (0.4f + Power)));
            Enter(FishingState.Flying);
        }

        void UpdateFlying(float dt)
        {
            tackle.position += flightVelocity * dt + 0.5f * dt * dt * Physics.gravity;
            flightVelocity += Physics.gravity * dt;
            flightLeft -= dt;
            line.slack = 0.8f;
            rod.SetLoad(tackle.position, 0.08f);
            if (flightLeft > 0f) return;

            Vector3 p = tackle.position;
            p.y = WaterSurface.Instance.HeightAt(p);
            if (IsLand(p))
            {
                Fail("没抛进水里，换个方向试试");
                return;
            }

            tackle.position = p;
            Splash(p, 0.3f);

            bait = Profile.Bait;
            pendingMystery = !GameInput.Scripted && TestFish == null
                ? MysteryDatabase.TryRoll(rng, Profile.Rod.Method, CurrentMap, Profile.OreLuckBonus)
                : null;
            hooked = TestFish ?? FishDatabase.Roll(rng, Profile.Rod, bait, Profile.Level, night, CurrentMap);
            if (hooked == null)
            {
                Fail("当前等级和鱼竿钓不到这里的鱼");
                return;
            }
            Bite = new BiteModel(rng, hooked, bait);
            Bite.Pulse += OnBitePulse;
            Say(bait.Method == FishingMethod.Float
                ? "右键拉近观察，浮漂完全沉没时按左键提竿"
                : "左键收收停停引鱼，线绷紧时再按一次左键提竿");
            Enter(FishingState.Waiting);
        }

        void UpdateWaiting(float dt)
        {
            bool isLure = bait.Method == FishingMethod.Lure;
            bool strike = GameInput.StrikeDown || (GameInput.PrimaryDown && (!isLure || Bite.Phase == BitePhase.Biting));
            if (strike)
            {
                StrikeResult result = Bite.Strike();
                rod.Kick(new Vector2(0f, 7f));
                if (result == StrikeResult.Hooked)
                {
                    if (pendingMystery != null) StartMysteryReel();
                    else StartFight();
                    return;
                }
                if (result == StrikeResult.TooEarly)
                {
                    LoseBait("提早了，鱼被惊跑了");
                    return;
                }
            }
            if (GameInput.RetrieveDown)
            {
                Enter(FishingState.Idle);
                return;
            }

            if (isLure && Bite.Phase == BitePhase.Waiting && GameInput.PrimaryHeld) reelInput = 1f;
            Bite.Step(dt, reelInput);
            if (Bite.Phase == BitePhase.Missed)
            {
                LoseBait("慢了一步，鱼脱钩了");
                return;
            }

            Vector3 p = tackle.position;
            if (reelInput > 0f)
            {
                Vector3 toPlayer = Flat(view.position - p);
                p += toPlayer * (Profile.Reel.Speed * reelInput * dt);
                if (HorizontalDistance(p) < RetrieveDistance || IsLand(p))
                {
                    Say("饵收回来了，再抛一竿");
                    Enter(FishingState.Idle);
                    return;
                }
            }

            float depth = isLure ? Mathf.Lerp(0.5f, 0.15f, reelInput) : 0.24f * Bite.FloatDip;
            float surface = WaterSurface.Instance.HeightAt(p);
            p.y = isLure ? Mathf.MoveTowards(p.y, surface - depth, dt * 0.6f) : surface - depth;
            tackle.position = p;
            if (!isLure)
            {
                // 浮漂随水面倾斜，下沉时转正。
                Vector3 up = Vector3.Slerp(WaterSurface.Instance.NormalAt(p), Vector3.up, Bite.FloatDip);
                tackle.rotation = Quaternion.FromToRotation(Vector3.up, up);
            }

            bool biting = Bite.Phase == BitePhase.Biting;
            line.slack = biting ? 0.05f : reelInput > 0f ? 0.2f : 0.65f;
            line.tension = biting ? 0.5f : 0f;
            rod.SetLoad(p, biting ? 0.45f : 0.05f + 0.1f * reelInput);
        }

        void StartFight()
        {
            Vector3 offset = tackle.position - view.position;
            startBearing = bearing = Mathf.Atan2(offset.x, offset.z) * Mathf.Rad2Deg;
            jumpTime = -1f;

            if (Fight != null) Fight.Jumped -= OnFishJump;
            Fight = new FightModel(rng, hooked, Profile.Rod, Profile.Line, Profile.Reel, HorizontalDistance(tackle.position));
            Fight.Jumped += OnFishJump;

            // 搏鱼和展示时钓组位于鱼嘴，浮漂会挡住鱼。
            floatVisual.SetActive(false);
            fishVisual.gameObject.SetActive(true);
            fishVisual.Build(hooked.Species.Id, hooked.LengthCm / 100f);
            tackle.rotation = Quaternion.identity;
            Splash(tackle.position, 0.6f);
            Shake = 0.5f;
            Say("中鱼了！左键收线，右键放线，A/D 往鱼的反方向控竿");
            Enter(FishingState.Fighting);
        }

        void UpdateFighting(float dt)
        {
            var input = new FightInput
            {
                Reel = GameInput.PrimaryHeld ? 1f : 0f,
                GiveLine = GameInput.SecondaryHeld,
                RodSide = GameInput.Move.x,
            };
            float before = Fight.Distance;
            Fight.Step(dt, input);
            float speed = dt > 0f ? (Fight.Distance - before) / dt : 0f;

            PlaceFish(dt);

            reelInput = input.GiveLine ? 0f : input.Reel * Mathf.Clamp(1.15f - 0.8f * Fight.Tension, 0.15f, 1f);
            sound.dragSpeed = Mathf.Clamp01(speed / 4f);
            sound.tension = Fight.Tension;
            line.tension = Mathf.Clamp01(Fight.Tension);
            line.slack = Mathf.Clamp01(0.7f - Fight.Tension * 2f);
            rod.SetLoad(tackle.position, Mathf.Clamp01(0.12f + Fight.Tension * 0.85f));
            if (Fight.Zone == TensionZone.Red) Shake = Mathf.Max(Shake, 0.12f + 0.35f * Fight.SnapProgress);

            switch (Fight.Outcome)
            {
                case FightOutcome.Landed: Land(); break;
                case FightOutcome.LineSnapped:
                    sound.PlaySnap();
                    rod.Kick(new Vector2(0f, 12f));
                    Shake = 1f;
                    LoseBait("断线了！张力变红时要按右键放线");
                    break;
                case FightOutcome.HookLost: LoseBait("脱钩了，" + DescribeEscape()); break;
            }
        }

        string DescribeEscape() =>
            Fight.Phase == FightPhase.Jump ? "鱼跃出水面时记得松线" : "线不能松太久";

        void PlaceFish(float dt)
        {
            bool running = Fight.Phase == FightPhase.Run;
            float swimSpeed = running ? 2.6f : 0.7f;
            float turn = Fight.FishSide * swimSpeed / Mathf.Max(Fight.Distance, 3f) * Mathf.Rad2Deg;
            // 快到岸边时，疲惫的鱼被牵到正前方，出水时不会躲在竿身后面或画面外。
            Vector3 ahead = Flat(view.forward);
            float front = Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg - 5f;
            float near = Mathf.InverseLerp(10f, 5f, Fight.Distance) * (1f - Fight.Stamina);
            bearing = Mathf.MoveTowardsAngle(bearing + turn * dt, front, 30f * near * dt);
            bearing = Mathf.Clamp(bearing, startBearing - 35f, startBearing + 35f);

            Vector3 outward = Quaternion.Euler(0f, bearing, 0f) * Vector3.forward;
            Vector3 p = view.position + outward * Fight.Distance;
            float surface = WaterSurface.Instance.HeightAt(p);
            // 体力越低越贴近水面。
            float depth = Mathf.Lerp(0.12f, 0.9f, Fight.Stamina);
            float pitch = 0f;

            if (jumpTime >= 0f)
            {
                float u = jumpTime / JumpSeconds;
                float height = 0.7f + 0.5f * Fight.Fish.Species.Aggression;
                depth = Mathf.Lerp(depth, 0f, Mathf.Sin(u * Mathf.PI)) - 4f * height * u * (1f - u);
                pitch = Mathf.Lerp(-60f, 60f, u);
                jumpTime += dt;
                if (jumpTime >= JumpSeconds)
                {
                    jumpTime = -1f;
                    Splash(Surface(p), 1f);
                    Shake = Mathf.Max(Shake, 0.4f);
                }
            }
            p.y = surface - depth;

            // 冲刺时朝外侧逃，疲劳时被拉向玩家。
            Vector3 right = Quaternion.Euler(0f, bearing, 0f) * Vector3.right;
            Vector3 heading = right * Fight.FishSide + outward * (running ? 0.7f : -0.8f);
            Quaternion rotation = Quaternion.LookRotation(heading.normalized) * Quaternion.Euler(pitch, 0f, 0f);
            Transform body = fishVisual.transform;
            body.rotation = Quaternion.Slerp(body.rotation, rotation, 1f - Mathf.Exp(-6f * dt));
            body.position = p;
            fishVisual.effort = running ? Mathf.Lerp(0.4f, 1f, Fight.Stamina) : jumpTime >= 0f ? 1f : 0.25f;
            fishVisual.curl = jumpTime >= 0f ? Mathf.Sin(jumpTime * 22f) * 0.9f : Fight.FishSide * 0.3f;
            tackle.position = fishVisual.MouthPosition;

            rippleTimer -= dt;
            if (depth < 0.5f && jumpTime < 0f && rippleTimer <= 0f)
            {
                rippleTimer = running ? 0.35f : 0.8f;
                WaterSurface.Instance.AddRipple(p, running ? 0.5f : 0.25f);
            }
        }

        void Land()
        {
            Splash(Surface(tackle.position), 0.8f);
            Caught = hooked;
            Report = Profile.Register(hooked);
            Profile.ConsumeBait();
            Save();
            sound.PlayCatch((int)Caught.Rarity);
            Say("");
            PlanLift();
            Enter(FishingState.Showing);
        }

        /// <summary>按体长算好举竿姿势和留线长度，让整条鱼竖直挂在竿梢下，停在画面中间。</summary>
        void PlanLift()
        {
            float length = Caught.LengthCm / 100f;
            liftFrom = tackle.position;
            liftRotation = fishVisual.transform.rotation;
            clearOfWater = false;
            showDistance = Mathf.Clamp(length * 1.35f, 0.62f, 2.1f);

            // 镜头坐标：竿梢移到画面中线附近，竿身从鱼的右侧经过。
            Vector3 grip = rodPivot.localPosition;
            var reach = new Vector2(-0.04f * showDistance - grip.x, showDistance - grip.z);
            float raise = Mathf.Acos(Mathf.Clamp(reach.magnitude / rod.length, 0.1f, 0.95f));
            showPose = new Vector3(-raise * Mathf.Rad2Deg, Mathf.Atan2(reach.x, reach.y) * Mathf.Rad2Deg, 0f);

            float tipHeight = grip.y + Mathf.Sin(raise) * rod.length;
            hangLength = Mathf.Max(0.25f, tipHeight - length * 0.5f - HookDrop);
        }

        /// <summary>鱼嘴比鱼线末端低多少。</summary>
        float HookDrop => lureVisual.activeSelf ? LureLength : 0f;

        void UpdateShowing()
        {
            float length = Caught.LengthCm / 100f;
            float lift = Mathf.Clamp01(stateTime / LiftSeconds);
            // 先向上提离水面，再荡到身前，避免从码头里穿过。
            float rise = Mathf.SmoothStep(0f, 1f, lift / 0.75f);
            float approach = Mathf.SmoothStep(0f, 1f, (lift - 0.2f) / 0.8f);

            // 离水后像钟摆一样绕竿梢晃几下，逐渐停住。
            float swingTime = Mathf.Max(0f, stateTime - LiftSeconds * 0.6f);
            float swing = Mathf.Min(10f, 8f * showDistance / hangLength) * Mathf.Exp(-1.1f * swingTime);
            Vector3 ahead = Flat(view.forward), side = Vector3.Cross(Vector3.up, ahead);
            Quaternion sway = Quaternion.AngleAxis(swing * Mathf.Sin(swingTime * 3.4f), side)
                * Quaternion.AngleAxis(swing * 0.5f * Mathf.Sin(swingTime * 2.7f), ahead);
            Vector3 down = sway * Vector3.down;

            Vector3 hang = rod.TipPosition + down * hangLength;
            tackle.position = new Vector3(
                Mathf.Lerp(liftFrom.x, hang.x, approach),
                Mathf.Lerp(liftFrom.y, hang.y, rise),
                Mathf.Lerp(liftFrom.z, hang.z, approach));
            tackle.rotation = sway;

            // 头朝上，体侧对着玩家，挂在线上慢慢转。
            Quaternion turn = Quaternion.AngleAxis(Mathf.Sin(stateTime * 0.8f) * 18f, Vector3.up);
            Quaternion upright = sway * Quaternion.LookRotation(Vector3.up, turn * -side);
            Transform body = fishVisual.transform;
            body.rotation = Quaternion.Slerp(liftRotation, upright, Mathf.SmoothStep(0f, 1f, lift / 0.6f));

            // 刚出水时挣扎得厉害，之后偶尔甩几下。
            float struggle = Mathf.Max(1f - stateTime / 2.2f, Mathf.Max(0f, Mathf.Sin(stateTime * 1.7f) - 0.6f) * 2.5f);
            fishVisual.effort = Mathf.Lerp(0.15f, 0.6f, struggle);
            fishVisual.curl = Mathf.Sin(stateTime * 24f) * struggle * 0.6f;
            // 鱼嘴始终对准钩子。
            body.position += tackle.position + down * (HookDrop * rise) - fishVisual.MouthPosition;

            Vector3 tail = body.position - body.forward * (length * 0.5f);
            if (!clearOfWater && tail.y > WaterSurface.Instance.HeightAt(tail))
            {
                clearOfWater = true;
                Splash(Surface(tail), 0.5f);
            }
            reelInput = lift < 0.8f ? 1f : 0f;

            // 补光从左上方照向鱼，距离随体长变化，鱼身亮度保持一致。
            float reach = 0.4f + length * 0.75f;
            Vector3 toLight = (-view.forward - 0.45f * view.right + 0.6f * view.up).normalized;
            showLight.transform.position = body.position + toLight * reach;
            showLight.range = reach * 4f;
            showLight.intensity = (night ? 0.7f : 1.3f) * reach * reach;

            // 鱼的重量把线拉直，大鱼把竿压得更弯。
            line.slack = 0.02f;
            line.tension = 0f;
            rod.SetLoad(tackle.position, Mathf.Min(0.6f, 0.1f + Caught.WeightKg / 60f + 0.25f * (1f - lift)));

            if (lift >= 1f && (GameInput.PrimaryDown || GameInput.StrikeDown)) Enter(FishingState.Idle);
        }

        // ---- 水底奇遇（无拉力平滑打捞与展示） ----

        void StartMysteryReel()
        {
            CaughtMystery = pendingMystery;
            pendingMystery = null;
            MysteryDistance = HorizontalDistance(tackle.position);
            Vector3 offset = tackle.position - view.position;
            bearing = Mathf.Atan2(offset.x, offset.z) * Mathf.Rad2Deg;

            floatVisual.SetActive(false);
            lureVisual.SetActive(false);
            Splash(tackle.position, 0.35f);
            Say("钩住了沉甸甸的东西，但完全没有挣扎……按住左键匀速拉上来！");
            Enter(FishingState.ReelingMystery);
        }

        void UpdateReelingMystery(float dt)
        {
            if (GameInput.RetrieveDown)
            {
                Enter(FishingState.Idle);
                return;
            }

            bool pulling = GameInput.PrimaryHeld;
            if (pulling)
            {
                reelInput = 0.85f;
                float speed = Mathf.Max(Profile.Reel.Speed * 1.45f, 4.4f);
                MysteryDistance = Mathf.Max(0f, MysteryDistance - speed * dt);
            }

            Vector3 outward = Quaternion.Euler(0f, bearing, 0f) * Vector3.forward;
            Vector3 p = view.position + outward * Mathf.Max(MysteryDistance, 1.5f);
            p.y = WaterSurface.Instance.HeightAt(p) - 0.14f;
            tackle.position = p;

            rippleTimer -= dt;
            if (pulling && rippleTimer <= 0f)
            {
                rippleTimer = 0.35f;
                WaterSurface.Instance.AddRipple(p, 0.25f);
            }

            // 完全无张力、无断线风险，竿身只随静重微微下弯。
            line.tension = 0f;
            line.slack = pulling ? 0.12f : 0.45f;
            rod.SetLoad(p, pulling ? 0.15f : 0.06f);

            if (MysteryDistance <= RetrieveDistance) LandMystery();
        }

        void LandMystery()
        {
            MysteryCatch m = CaughtMystery;
            Splash(Surface(tackle.position), 0.55f);
            Profile.MysteryCount++;
            if (m.Coins > 0) Profile.Coins += m.Coins;
            if (!string.IsNullOrEmpty(m.BonusBaitId) && m.BonusBaitCount > 0)
                Profile.GrantBonusBait(m.BonusBaitId, m.BonusBaitCount);
            if (m.Ore != null) Profile.AddOre(m.Ore);
            // 钓到宝箱不扣除鱼饵
            if (m.Kind != MysteryKind.Chest) Profile.ConsumeBait();
            Save();

            sound.PlayMystery((int)m.Rarity, m.Kind == MysteryKind.Boot);
            BuildMysteryMesh(m);

            liftFrom = tackle.position;
            showDistance = 0.68f;
            Vector3 grip = rodPivot.localPosition;
            var reach = new Vector2(-0.04f * showDistance - grip.x, showDistance - grip.z);
            float raise = Mathf.Acos(Mathf.Clamp(reach.magnitude / rod.length, 0.1f, 0.95f));
            showPose = new Vector3(-raise * Mathf.Rad2Deg, Mathf.Atan2(reach.x, reach.y) * Mathf.Rad2Deg, 0f);
            float tipHeight = grip.y + Mathf.Sin(raise) * rod.length;
            hangLength = Mathf.Max(0.28f, tipHeight - 0.06f);

            Say("");
            Enter(FishingState.ShowingMystery);
        }

        void BuildMysteryMesh(MysteryCatch m)
        {
            if (mysteryMesh != null) Destroy(mysteryMesh);
            switch (m.Kind)
            {
                case MysteryKind.Ore:
                    mysteryMesh = OreVisual.BuildOreMesh(m.Ore, 1.05f, false);
                    if (mysteryGemMat != null) mysteryGemMat.SetFloat("_EmissionStrength", OreVisual.Glow(m.Ore));
                    break;
                case MysteryKind.Chest:
                    mysteryMesh = OreVisual.BuildChestMesh(1.05f);
                    if (mysteryMat != null) mysteryMat.SetFloat("_EmissionStrength", 0.22f);
                    break;
                case MysteryKind.Bottle:
                    mysteryMesh = OreVisual.BuildBottleMesh(1.15f);
                    if (mysteryMat != null) mysteryMat.SetFloat("_EmissionStrength", 0.95f);
                    break;
                default:
                    mysteryMesh = OreVisual.BuildBootMesh(1.05f);
                    if (mysteryMat != null) mysteryMat.SetFloat("_EmissionStrength", 0.05f);
                    break;
            }
            mysteryFilter.sharedMesh = mysteryMesh;
            mysteryRenderer.sharedMaterial = m.Kind == MysteryKind.Ore && mysteryGemMat != null ? mysteryGemMat : mysteryMat;
            mysteryVisual.SetActive(true);
        }

        void UpdateShowingMystery()
        {
            float lift = Mathf.Clamp01(stateTime / 1.05f);
            float rise = Mathf.SmoothStep(0f, 1f, lift / 0.75f);
            float approach = Mathf.SmoothStep(0f, 1f, (lift - 0.18f) / 0.82f);

            Vector3 hang = rod.TipPosition + Vector3.down * hangLength;
            tackle.position = new Vector3(
                Mathf.Lerp(liftFrom.x, hang.x, approach),
                Mathf.Lerp(liftFrom.y, hang.y, rise),
                Mathf.Lerp(liftFrom.z, hang.z, approach));

            if (mysteryVisual != null)
            {
                mysteryVisual.transform.position = tackle.position + Vector3.down * 0.06f;
                mysteryVisual.transform.rotation = Quaternion.Euler(10f, stateTime * 48f, 0f);
            }

            Vector3 toLight = (-view.forward - 0.45f * view.right + 0.6f * view.up).normalized;
            showLight.transform.position = tackle.position + toLight * 0.7f;
            showLight.range = 3.2f;
            showLight.intensity = 1.6f;

            line.slack = 0.03f;
            line.tension = 0f;
            rod.SetLoad(tackle.position, 0.10f);
            reelInput = lift < 0.75f ? 0.8f : 0f;

            if (lift < 1f) return;

            if (CaughtMystery != null && CaughtMystery.Ore != null)
            {
                if (GameInput.InteractDown)
                {
                    Profile.EquipOre(CaughtMystery.Ore.Uid);
                    SyncRodCharm();
                    Save();
                    Say($"已将「{CaughtMystery.Name}」挂在鱼竿上！");
                    Enter(FishingState.Idle);
                    return;
                }
                if (GameInput.InspectDown && inspector != null)
                {
                    OreInstance ore = CaughtMystery.Ore;
                    Enter(FishingState.Idle);
                    inspector.Open(ore);
                    return;
                }
            }

            if (GameInput.PrimaryDown || GameInput.StrikeDown) Enter(FishingState.Idle);
        }

        // ---- 辅助 ----

        void Enter(FishingState next)
        {
            State = next;
            stateTime = 0f;
            showLight.enabled = next == FishingState.Showing || next == FishingState.ShowingMystery;
            if (next == FishingState.Charging)
            {
                chargeTime = 0f;
                Power = 0f;
            }
            if (next != FishingState.Idle) return;

            pendingMystery = null;
            fishVisual.gameObject.SetActive(false);
            if (mysteryVisual != null) mysteryVisual.SetActive(false);
            RefreshTackle();
            tackle.SetPositionAndRotation(rod.TipPosition + Vector3.down * 0.6f, Quaternion.identity);
            tackleVelocity = Vector3.zero;
            line.tension = 0f;
            line.ResetLine();
        }

        void LoseBait(string reason)
        {
            Profile.ConsumeBait();
            Save();
            Fail(reason);
        }

        void Fail(string reason)
        {
            Say(reason);
            Enter(FishingState.Idle);
        }

        void HangTackle()
        {
            Vector3 rest = rod.TipPosition + Vector3.down * 0.6f;
            tackle.position = Vector3.SmoothDamp(tackle.position, rest, ref tackleVelocity, 0.12f);
            line.slack = 0.05f;
            rod.SetLoad(tackle.position, 0.04f);
        }

        void UpdatePose(float dt)
        {
            // x 俯仰（负值抬竿），y 左右。
            Vector3 target;
            switch (State)
            {
                case FishingState.Charging: target = new Vector3(Mathf.Lerp(-45f, -115f, Mathf.Clamp01(chargeTime * 2.5f)), 0f, 0f); break;
                case FishingState.Flying: target = new Vector3(-12f, 0f, 0f); break;
                case FishingState.Waiting: target = new Vector3(-24f, 0f, 0f); break;
                case FishingState.Fighting:
                    target = new Vector3(GameInput.SecondaryHeld ? -28f : -52f, GameInput.Move.x * 38f, -GameInput.Move.x * 12f);
                    break;
                case FishingState.Showing:
                case FishingState.ShowingMystery: target = showPose; break;
                case FishingState.ReelingMystery: target = new Vector3(-34f, 0f, 0f); break;
                default: target = new Vector3(-42f, 0f, 0f); break;
            }
            float speed = State == FishingState.Flying ? 16f : 6f;
            pose = Vector3.Lerp(pose, target, 1f - Mathf.Exp(-speed * dt));

            // 鱼竿防穿模：待机靠近木屋墙体、门框、木床、树干或岩壁时，自动顺滑抬高并微收鱼竿。
            float desiredAvoid = 0f;
            if (State == FishingState.Idle && view != null)
            {
                int mask = ~(1 << LayerMask.NameToLayer("Ignore Raycast") | (1 << 4));
                Vector3 rayOrigin = view.position + view.right * 0.16f + Vector3.down * 0.12f;
                Vector3 rodDir = (view.rotation * Quaternion.Euler(pose)) * Vector3.forward;
                if (Physics.SphereCast(rayOrigin, 0.08f, rodDir, out RaycastHit hit, 2.5f, mask, QueryTriggerInteraction.Ignore))
                    desiredAvoid = Mathf.InverseLerp(2.5f, 0.55f, hit.distance);
            }
            wallAvoid = Mathf.Lerp(wallAvoid, desiredAvoid, 1f - Mathf.Exp(-12f * dt));

            Vector3 finalPose = pose + new Vector3(-wallAvoid * 36f, wallAvoid * 12f, 0f);
            rodPivot.localRotation = Quaternion.Euler(finalPose);
            rodPivot.localPosition = rodRestLocalPos + new Vector3(wallAvoid * 0.04f, -wallAvoid * 0.08f, -wallAvoid * 0.16f);
        }

        void OnBitePulse(float strength)
        {
            sound.PlayPlop(strength);
            WaterSurface.Instance.AddRipple(tackle.position, 0.3f + 0.5f * strength);
            rod.Kick(new Vector2(0f, -2.5f * strength));
            if (strength >= 1f) Shake = Mathf.Max(Shake, 0.25f);
        }

        void OnFishJump()
        {
            jumpTime = 0f;
            Splash(Surface(tackle.position), 0.9f);
        }

        void Splash(Vector3 position, float strength)
        {
            WaterSurface.Instance.AddRipple(position, strength);
            sound.PlaySplash(strength);
            Splashed?.Invoke(position, strength);
        }

        public void Notify(string text) => Say(text);

        void Say(string text)
        {
            Message = text;
            messageTime = Time.time;
        }

        /// <summary>该处是陆地、码头或过浅的水。从水面上方 4 米向下探测，避免岩洞高耸穹顶被误判为陆地。</summary>
        static bool IsLand(Vector3 p) =>
            Physics.Raycast(p + Vector3.up * 4f, Vector3.down, out RaycastHit hit, 12f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            && hit.point.y > p.y - 0.25f;

        static Vector3 Surface(Vector3 p)
        {
            p.y = WaterSurface.Instance.HeightAt(p);
            return p;
        }

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 0.0001f ? v.normalized : Vector3.forward;
        }

        float HorizontalDistance(Vector3 p)
        {
            Vector3 d = p - view.position;
            d.y = 0f;
            return d.magnitude;
        }

        // ---- 存档 ----

        public void Save()
        {
            try
            {
                File.WriteAllText(SavePath, JsonUtility.ToJson(Profile, true));
            }
            catch (IOException e)
            {
                Debug.LogWarning("存档失败：" + e.Message);
            }
        }

        static PlayerProfile Load()
        {
            if (!File.Exists(SavePath)) return new PlayerProfile();
            try
            {
                var profile = JsonUtility.FromJson<PlayerProfile>(File.ReadAllText(SavePath));
                if (profile?.Rod != null && profile.Line != null && profile.Reel != null && profile.Bait != null) return profile;
            }
            catch (Exception e) when (e is IOException || e is ArgumentException)
            {
                Debug.LogWarning("存档读取失败：" + e.Message);
            }
            // 保留损坏的存档，方便以后手动恢复。
            File.Copy(SavePath, SavePath + ".bak", true);
            return new PlayerProfile();
        }
    }
}
