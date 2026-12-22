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
    public enum FishingState { Idle, Charging, Flying, Waiting, Fighting, Showing }

    /// <summary>钓鱼主流程：蓄力抛竿、等口、提竿、搏鱼、展示渔获。</summary>
    public sealed class FishingController : MonoBehaviour
    {
        const float ChargeSeconds = 1.3f;
        const float JumpSeconds = 0.9f;
        const float RetrieveDistance = 3.5f;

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

        /// <summary>由昼夜系统设置。</summary>
        [NonSerialized] public bool night;

        public PlayerProfile Profile { get; private set; }
        public FishingState State { get; private set; }
        public BiteModel Bite { get; private set; }
        public FightModel Fight { get; private set; }
        public FishInstance Caught { get; private set; }
        public CatchReport Report { get; private set; }
        /// <summary>抛竿蓄力 0–1。</summary>
        public float Power { get; private set; }
        /// <summary>镜头震动强度 0–1，会自行衰减。</summary>
        public float Shake { get; private set; }
        public string Message { get; private set; } = "";
        public float MessageAge => Time.time - messageTime;

        /// <summary>线在水里时玩家不能走动。</summary>
        public bool LineOut => State != FishingState.Idle && State != FishingState.Charging;

        /// <summary>水花出现时触发：位置、强度 0–1。</summary>
        public event Action<Vector3, float> Splashed;

        System.Random rng;
        FishInstance hooked;
        Bait bait;

        float chargeTime, messageTime, stateTime;
        Vector3 flightVelocity, tackleVelocity;
        float flightLeft;
        float bearing, startBearing;
        float jumpTime;
        float rippleTimer;
        float reelInput;
        Vector3 pose;
        Light showLight;

        /// <summary>自动试玩用的存档目录，平时为空。</summary>
        public static string SaveFolder;

        static string SavePath => Path.Combine(SaveFolder ?? Application.persistentDataPath, "profile.json");

        void Awake()
        {
            rng = new System.Random();
            Profile = Load();
        }

        void Start()
        {
            fishVisual.gameObject.SetActive(false);
            CreateShowLight();
            RefreshTackle();
            tackle.position = rod.TipPosition + Vector3.down * 0.6f;
            Say("按住左键蓄力，松开抛竿");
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
            }

            sound.reelSpeed = reelInput;
            UpdatePose(dt);
        }

        // ---- 各阶段 ----

        void UpdateIdle()
        {
            HangTackle();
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
            hooked = FishDatabase.Roll(rng, Profile.Rod, bait, Profile.Level, night);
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
                    StartFight();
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
            bearing = Mathf.Clamp(bearing + turn * dt, startBearing - 35f, startBearing + 35f);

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
            Enter(FishingState.Showing);
            // 鱼从水里瞬间移到眼前，先摆好位置再重置鱼线，否则旧的线形会挤成折角。
            UpdateShowing();
            line.ResetLine();
        }

        void UpdateShowing()
        {
            // 大鱼放远一些，保证整条鱼都在画面里。
            float length = Caught.LengthCm / 100f;
            Transform body = fishVisual.transform;
            body.position = view.position + view.forward * (0.55f + length * 1.1f) - view.up * (0.05f + length * 0.08f);
            body.rotation = view.rotation * Quaternion.Euler(0f, 90f + Mathf.Sin(stateTime * 0.8f) * 18f, 0f);
            fishVisual.effort = 0.35f;
            // 偶尔挣扎几下。
            float struggle = Mathf.Max(0f, Mathf.Sin(stateTime * 1.7f) - 0.6f) * 2.5f;
            fishVisual.curl = Mathf.Sin(stateTime * 24f) * struggle * 0.6f;

            // 补光从左上方照向鱼，距离随体长变化，鱼身亮度保持一致。
            float reach = 0.4f + length * 0.75f;
            Vector3 toLight = (-view.forward - 0.45f * view.right + 0.6f * view.up).normalized;
            showLight.transform.position = body.position + toLight * reach;
            showLight.range = reach * 4f;
            showLight.intensity = (night ? 0.7f : 1.3f) * reach * reach;

            tackle.position = fishVisual.MouthPosition;
            line.slack = 0.3f;
            line.tension = 0f;
            rod.SetLoad(tackle.position, 0.15f);

            if (stateTime > 0.6f && (GameInput.PrimaryDown || GameInput.StrikeDown)) Enter(FishingState.Idle);
        }

        // ---- 辅助 ----

        void Enter(FishingState next)
        {
            State = next;
            stateTime = 0f;
            showLight.enabled = next == FishingState.Showing;
            if (next == FishingState.Charging)
            {
                chargeTime = 0f;
                Power = 0f;
            }
            if (next != FishingState.Idle) return;

            fishVisual.gameObject.SetActive(false);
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
                default: target = new Vector3(-42f, 0f, 0f); break;
            }
            float speed = State == FishingState.Flying ? 16f : 6f;
            pose = Vector3.Lerp(pose, target, 1f - Mathf.Exp(-speed * dt));
            rodPivot.localRotation = Quaternion.Euler(pose);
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

        void Say(string text)
        {
            Message = text;
            messageTime = Time.time;
        }

        /// <summary>该处是陆地、码头或过浅的水。</summary>
        static bool IsLand(Vector3 p) =>
            Physics.Raycast(p + Vector3.up * 30f, Vector3.down, out RaycastHit hit, 60f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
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
