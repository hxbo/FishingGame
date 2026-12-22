using System;

namespace Fishing.Core
{
    public enum FightPhase { Run, Rest, Jump }

    public enum FightOutcome { Ongoing, Landed, LineSnapped, HookLost }

    public enum TensionZone { White, Yellow, Red }

    public struct FightInput
    {
        /// <summary>收线力度 0–1。</summary>
        public float Reel;
        /// <summary>是否放线。</summary>
        public bool GiveLine;
        /// <summary>控竿方向：-1 左，1 右。</summary>
        public float RodSide;
    }

    /// <summary>
    /// 搏鱼：鱼在冲刺、休息和跃水之间切换。朝鱼的反方向控竿能加速消耗体力，
    /// 张力过高会断线，长时间松线会脱钩。
    /// </summary>
    public sealed class FightModel
    {
        const float YellowAt = 0.55f;
        const float RedAt = 0.82f;
        const float SnapDelay = 0.6f;
        const float SlackDelay = 2.8f;
        /// <summary>鱼离玩家多近时起鱼。再近就低于画面下边缘，看不到出水。</summary>
        const float LandDistance = 4.5f;
        const float LandStamina = 0.3f;

        readonly Random rng;
        readonly Rod rod;
        readonly Line line;
        readonly Reel reel;
        readonly float maxDistance;

        float phaseTime;
        float targetSide;
        float overload;
        float slack;
        bool jumpPunished;

        public FishInstance Fish { get; }
        public FightPhase Phase { get; private set; }
        public FightOutcome Outcome { get; private set; } = FightOutcome.Ongoing;

        /// <summary>鱼到岸边的距离（米）。</summary>
        public float Distance { get; private set; }

        /// <summary>剩余体力 0–1。</summary>
        public float Stamina { get; private set; } = 1f;

        /// <summary>鱼的游动方向：-1 左，1 右。</summary>
        public float FishSide { get; private set; }

        /// <summary>张力与断线拉力之比，超过 1 会逐渐断线。</summary>
        public float Tension { get; private set; } = 0.4f;

        /// <summary>离断线还有多近，0–1，供警告表现使用。</summary>
        public float SnapProgress => Math.Min(1f, overload / SnapDelay);

        public TensionZone Zone =>
            Tension >= RedAt ? TensionZone.Red : Tension >= YellowAt ? TensionZone.Yellow : TensionZone.White;

        /// <summary>鱼跃出水面时触发。</summary>
        public event Action Jumped;

        public FightModel(Random rng, FishInstance fish, Rod rod, Line line, Reel reel, float startDistance)
        {
            this.rng = rng;
            this.rod = rod;
            this.line = line;
            this.reel = reel;
            Fish = fish;
            Distance = Math.Max(startDistance, LandDistance + 2f);
            maxDistance = Distance + 25f;
            Enter(FightPhase.Run);
        }

        public void Step(float dt, FightInput input)
        {
            if (Outcome != FightOutcome.Ongoing) return;

            StepPhase(dt);

            float turnSpeed = 1.2f + 2f * Fish.Species.Aggression;
            FishSide += (targetSide - FishSide) * Math.Min(1f, dt * turnSpeed);

            float reeling = input.GiveLine ? 0f : Clamp(input.Reel, 0f, 1f);
            // 1 表示完全反向控竿，-1 表示顺着鱼的方向。
            float counter = Clamp(-input.RodSide * FishSide, -1f, 1f);

            StepTension(dt, input, reeling, counter);
            StepStamina(dt, input, reeling, counter);
            StepDistance(dt, input, reeling);
            CheckOutcome(dt, input);
        }

        /// <summary>让鱼立即跃水，仅供自动试玩截图使用。</summary>
        public void ForceJump()
        {
            if (Outcome == FightOutcome.Ongoing && Phase != FightPhase.Jump) Enter(FightPhase.Jump);
        }

        void StepPhase(float dt)
        {
            phaseTime -= dt;
            if (phaseTime > 0f) return;

            if (Phase == FightPhase.Run && Stamina > 0.15f && rng.NextDouble() < Fish.Species.JumpChance)
                Enter(FightPhase.Jump);
            else if (Phase == FightPhase.Rest && Stamina > 0.05f)
                Enter(FightPhase.Run);
            else
                Enter(FightPhase.Rest);
        }

        void Enter(FightPhase next)
        {
            Phase = next;
            float aggression = Fish.Species.Aggression;
            switch (next)
            {
                case FightPhase.Run:
                    phaseTime = Range(1.4f, 3.2f) * (0.8f + 0.5f * aggression);
                    float side = rng.NextDouble() < 0.5 ? -1f : 1f;
                    targetSide = side * Range(0.6f, 1f);
                    break;
                case FightPhase.Rest:
                    phaseTime = Range(1.3f, 2.8f) * (1.3f - 0.5f * aggression);
                    targetSide *= 0.3f;
                    break;
                case FightPhase.Jump:
                    phaseTime = 0.9f;
                    jumpPunished = false;
                    Jumped?.Invoke();
                    break;
            }
        }

        void StepTension(float dt, FightInput input, float reeling, float counter)
        {
            float vigor = 0.3f + 0.7f * Stamina;
            float phaseFactor = Phase == FightPhase.Run ? 1f : Phase == FightPhase.Jump ? 0.85f : 0.45f;
            // 开方压缩差距：小鱼也有手感，装备偏弱时大鱼仍然很危险。
            float ratio = (float)Math.Pow(Fish.PullKg / line.StrengthKg, 0.4);
            float load = 1.2f * ratio * vigor * phaseFactor;

            // 反向控竿能卸力，顺着鱼的方向拉会让张力更高。
            load *= counter < 0f ? 1f - 0.3f * counter : 1f - 0.15f * counter;

            // 收线叠加自身负载，鱼冲刺时硬收最危险。
            float target = load + reeling * (0.16f + 0.6f * load);
            if (input.GiveLine) target *= 0.3f;

            // 刹车削弱高张力峰值。
            if (target > RedAt) target = RedAt + (target - RedAt) * (1f - 0.35f * reel.Drag);

            float response = input.GiveLine ? 6f : 3.2f;
            Tension += (target - Tension) * Math.Min(1f, dt * response);
        }

        void StepStamina(float dt, FightInput input, float reeling, float counter)
        {
            float drain = Phase == FightPhase.Rest ? 0.12f : 0.32f;
            drain += 0.2f * reeling;
            drain *= rod.Control * (1f + 0.8f * Math.Max(0f, counter));
            if (input.GiveLine) drain *= 0.35f;

            float size = 1f + 0.12f * (float)Math.Sqrt(Fish.WeightKg);
            float recovery = Phase == FightPhase.Rest && reeling < 0.1f ? 0.5f : 0f;
            Stamina = Clamp(Stamina + (recovery - drain) * dt / (Fish.Species.Stamina * size), 0f, 1f);
        }

        void StepDistance(float dt, FightInput input, float reeling)
        {
            float swim = Phase == FightPhase.Run ? (1.2f + 1.8f * Fish.Species.Aggression) * (0.2f + 0.8f * Stamina) : 0f;
            if (input.GiveLine) swim = swim * 1.5f + 0.4f;
            float retrieve = reel.Speed * reeling * Clamp(1.15f - 0.8f * Tension, 0.1f, 1f);
            Distance = Clamp(Distance + (swim - retrieve) * dt, LandDistance, maxDistance);
        }

        void CheckOutcome(float dt, FightInput input)
        {
            overload = Tension > 1f
                ? overload + dt * (1f + 2f * (Tension - 1f))
                : Math.Max(0f, overload - dt * 0.8f);
            if (overload >= SnapDelay || Distance >= maxDistance)
            {
                Outcome = FightOutcome.LineSnapped;
                return;
            }

            slack = Tension < 0.07f ? slack + dt : Math.Max(0f, slack - dt * 2f);
            if (slack >= SlackDelay)
            {
                Outcome = FightOutcome.HookLost;
                return;
            }

            // 鱼跃起时线太紧，有一次甩钩判定；及时松线可以避开。
            if (Phase == FightPhase.Jump && !jumpPunished && phaseTime < 0.45f)
            {
                jumpPunished = true;
                if (Tension >= RedAt && !input.GiveLine && rng.NextDouble() < 0.35)
                {
                    Outcome = FightOutcome.HookLost;
                    return;
                }
            }

            if (Distance <= LandDistance && Stamina <= LandStamina) Outcome = FightOutcome.Landed;
        }

        float Range(float min, float max) => min + (max - min) * (float)rng.NextDouble();
        static float Clamp(float v, float min, float max) => v < min ? min : v > max ? max : v;
    }
}
