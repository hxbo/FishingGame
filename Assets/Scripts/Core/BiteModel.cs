using System;

namespace Fishing.Core
{
    public enum BitePhase { Waiting, Nibbling, Biting, Missed }

    public enum StrikeResult { Nothing, TooEarly, Hooked }

    /// <summary>
    /// 从饵入水到提竿的过程。
    /// 台钓：浮漂先轻点几下，完全沉没后才能提竿。
    /// 路亚：用时快时慢的收线吸引鱼，线绷紧后提竿。
    /// </summary>
    public sealed class BiteModel
    {
        readonly Random rng;
        readonly FishingMethod method;
        readonly float attraction;
        readonly float biteWindow;

        float timer;
        float pulseTime;
        float pulseStrength;
        int nibblesLeft;
        float smoothedReel;

        public BitePhase Phase { get; private set; } = BitePhase.Waiting;

        /// <summary>浮漂下沉程度：0 漂浮，1 完全沉没。</summary>
        public float FloatDip { get; private set; }

        /// <summary>路亚时鱼的兴趣，0–1。</summary>
        public float Interest { get; private set; }

        /// <summary>每次试探或咬钩的瞬间触发，参数为强度 0–1，供水花、音效和震动使用。</summary>
        public event Action<float> Pulse;

        public BiteModel(Random rng, FishInstance fish, Bait bait)
        {
            this.rng = rng;
            method = bait.Method;
            attraction = bait.Attraction;
            // 稀有鱼的提竿窗口更短。
            biteWindow = 1.5f - 0.13f * (int)fish.Rarity;
            timer = Range(4f, 11f) / attraction;
            nibblesLeft = rng.Next(1, 4);
        }

        /// <param name="reel">当前收线力度 0–1，仅路亚使用。</param>
        public void Step(float dt, float reel)
        {
            switch (Phase)
            {
                case BitePhase.Waiting:
                    if (method == FishingMethod.Lure) StepLure(dt, reel);
                    else StepFloatWait(dt);
                    break;

                case BitePhase.Nibbling:
                    StepNibble(dt);
                    break;

                case BitePhase.Biting:
                    FloatDip = MoveTowards(FloatDip, 1f, dt * 6f);
                    timer -= dt;
                    if (timer <= 0f)
                    {
                        Phase = BitePhase.Missed;
                        FloatDip = 0f;
                    }
                    break;
            }
        }

        public StrikeResult Strike()
        {
            if (Phase == BitePhase.Biting) return StrikeResult.Hooked;
            if (Phase != BitePhase.Nibbling) return StrikeResult.Nothing;
            Phase = BitePhase.Missed;
            FloatDip = 0f;
            return StrikeResult.TooEarly;
        }

        void StepFloatWait(float dt)
        {
            timer -= dt;
            if (timer > 0f) return;
            Phase = BitePhase.Nibbling;
            StartNibble();
        }

        void StepLure(float dt, float reel)
        {
            // 收线力度与平均值的差距代表节奏变化，匀速或不动效果都差。
            smoothedReel += (reel - smoothedReel) * Math.Min(1f, dt * 1.2f);
            float rhythm = Math.Min(1f, Math.Abs(reel - smoothedReel) * 2f);
            bool moving = smoothedReel > 0.12f;
            float gain = moving ? 0.05f + 0.16f * rhythm : -0.06f;
            Interest = Clamp01(Interest + gain * attraction * dt);
            if (Interest >= 1f) BeginBite();
        }

        void StartNibble()
        {
            nibblesLeft--;
            pulseTime = 0f;
            pulseStrength = Range(0.25f, 0.6f);
            timer = Range(0.7f, 1.7f);
            Pulse?.Invoke(pulseStrength);
        }

        void StepNibble(float dt)
        {
            pulseTime += dt;
            const float duration = 0.45f;
            FloatDip = pulseTime < duration
                ? pulseStrength * (float)Math.Sin(Math.PI * pulseTime / duration)
                : 0f;
            timer -= dt;
            if (timer > 0f) return;
            if (nibblesLeft > 0) StartNibble();
            else BeginBite();
        }

        void BeginBite()
        {
            Phase = BitePhase.Biting;
            timer = biteWindow;
            Pulse?.Invoke(1f);
        }

        float Range(float min, float max) => min + (max - min) * (float)rng.NextDouble();
        static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;

        static float MoveTowards(float from, float to, float step) =>
            Math.Abs(to - from) <= step ? to : from + Math.Sign(to - from) * step;
    }
}
