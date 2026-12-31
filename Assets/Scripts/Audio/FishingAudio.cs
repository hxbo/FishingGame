using System;
using UnityEngine;

namespace Fishing.Audio
{
    /// <summary>
    /// 全程序化高拟真音效合成器（零外部素材）：
    /// 使用带通滤波器、Minnaert 气泡物理模型、金属模态共振与柔和起止包络，
    /// 彻底消除生硬的“啪啪啪”脉冲杂音，呈现自然形象的湖水、渔轮、抛竿、凿矿、宝箱与生态音效。
    /// </summary>
    public sealed class FishingAudio : MonoBehaviour
    {
        const int Rate = 44100;

        /// <summary>收线速度 0–1。</summary>
        [Range(0f, 1f)] public float reelSpeed;
        /// <summary>出线速度 0–1，刹车打滑时的急促声。</summary>
        [Range(0f, 1f)] public float dragSpeed;
        /// <summary>鱼线张力 0–1，接近断线时发出紧绷提示音。</summary>
        [Range(0f, 1f)] public float tension;
        /// <summary>风力 0–1。</summary>
        [Range(0f, 1f)] public float wind = 0.3f;
        /// <summary>白天权重 0（深夜）– 1（白天），由 DayCycle 写入。</summary>
        [Range(0f, 1f)] public float dayFactor = 1f;
        /// <summary>是否处于地下岩洞：开启溶洞回声滴水与篝火微响，减弱户外风声与鸟鸣。</summary>
        public bool isCave;

        AudioSource water, breeze, crickets, campfire, reel, drag, strain, oneShot, natureShot;
        AudioClip splash, plop, whoosh, snap, chime, treasureChime, chiselHit, chiselPerfect, chiselMiss, oreBreak, bootSquelch, toolSwitch, stressCrack;
        AudioClip[] birds;
        AudioClip[] frogs;
        AudioClip[] caveDrips;
        float nextBirdTime, nextFrogTime, nextDripTime;
        System.Random rng;

        void Awake()
        {
            rng = new System.Random(17);

            water = Loop("Water", WaterLoop(), 0.24f);
            breeze = Loop("Wind", WindLoop(), 0f);
            crickets = Loop("Crickets", CricketLoop(), 0f);
            campfire = Loop("Campfire", CampfireLoop(), 0f);
            reel = Loop("Reel", ReelWhirrLoop(), 0f);
            drag = Loop("Drag", DragZingLoop(), 0f);
            strain = Loop("Strain", StrainLoop(), 0f);

            oneShot = gameObject.AddComponent<AudioSource>();
            oneShot.playOnAwake = false;
            oneShot.spatialBlend = 0f;

            var natGo = new GameObject("Audio Nature");
            natGo.transform.SetParent(transform, false);
            natureShot = natGo.AddComponent<AudioSource>();
            natureShot.playOnAwake = false;
            natureShot.spatialBlend = 0f;

            splash = Splash();
            plop = Plop();
            whoosh = Whoosh();
            snap = Snap();
            chime = Chime();
            treasureChime = TreasureChime();
            chiselHit = ChiselHit();
            chiselPerfect = ChiselPerfect();
            chiselMiss = ChiselMiss();
            oreBreak = OreBreak();
            bootSquelch = BootSquelch();
            toolSwitch = ToolSwitchClip();
            stressCrack = StressCrackClip();

            birds = new[]
            {
                BirdCall(2600f, 3380f, 2, 0.14f),
                BirdCall(3050f, 2380f, 3, 0.11f),
                BirdCall(2150f, 2900f, 2, 0.17f),
                BirdCall(3300f, 3880f, 4, 0.085f),
            };
            frogs = new[]
            {
                FrogCroak(195f, 0.17f),
                FrogCroak(155f, 0.22f),
            };
            caveDrips = new[]
            {
                CaveDrip(980f),
                CaveDrip(1260f),
                CaveDrip(780f),
            };
            nextBirdTime = 2.5f;
            nextFrogTime = 4.0f;
            nextDripTime = 2.2f;
        }

        void Update()
        {
            float blend = 1f - Mathf.Exp(-10f * Time.deltaTime);
            Fade(water, isCave ? 0.17f : 0.24f, isCave ? 0.88f : 1f, blend * 0.4f);
            Fade(breeze, isCave ? 0.02f : Mathf.Lerp(0.05f, 0.28f, wind), Mathf.Lerp(0.86f, 1.18f, wind), blend);
            float night = isCave ? 0f : Mathf.SmoothStep(0.42f, 0.05f, dayFactor);
            Fade(crickets, night * 0.095f * (1f - wind * 0.45f), 1f, blend * 0.3f);
            Fade(campfire, isCave ? 0.11f : 0f, 1f, blend * 0.3f);

            // 顺滑渔轮轴承微旋声 & 刹车出线“滋——”金属棘轮声
            Fade(reel, reelSpeed > 0.02f ? Mathf.Lerp(0.14f, 0.28f, reelSpeed) : 0f, Mathf.Lerp(0.75f, 1.32f, reelSpeed), blend);
            Fade(drag, dragSpeed > 0.02f ? Mathf.Lerp(0.16f, 0.34f, dragSpeed) : 0f, Mathf.Lerp(0.82f, 1.48f, dragSpeed), blend);

            float strained = Mathf.InverseLerp(0.65f, 1f, tension);
            Fade(strain, strained * strained * 0.22f, Mathf.Lerp(0.92f, 1.30f, strained), blend);

            float now = Time.time;
            if (isCave)
            {
                if (now >= nextDripTime)
                {
                    nextDripTime = now + Range(2.8f, 6.4f);
                    natureShot.panStereo = Range(-0.82f, 0.82f);
                    natureShot.pitch = Range(0.88f, 1.16f);
                    natureShot.PlayOneShot(caveDrips[rng.Next(caveDrips.Length)], Range(0.10f, 0.20f));
                }
            }
            else
            {
                if (dayFactor > 0.22f && now >= nextBirdTime)
                {
                    nextBirdTime = now + Range(4.5f, 11.0f);
                    natureShot.panStereo = Range(-0.72f, 0.72f);
                    natureShot.pitch = Range(0.92f, 1.10f);
                    natureShot.PlayOneShot(birds[rng.Next(birds.Length)], Range(0.06f, 0.13f) * dayFactor);
                }
                if (night > 0.25f && now >= nextFrogTime)
                {
                    nextFrogTime = now + Range(5.8f, 13.5f);
                    natureShot.panStereo = Range(-0.8f, 0.8f);
                    natureShot.pitch = Range(0.88f, 1.12f);
                    natureShot.PlayOneShot(frogs[rng.Next(frogs.Length)], Range(0.05f, 0.11f) * night);
                }
            }
        }

        /// <summary>水花声，强度 0–1；柔和逼真的破水+水沫+落滴层次。</summary>
        public void PlaySplash(float strength) =>
            Play(splash, Mathf.Lerp(0.22f, 0.85f, strength), Mathf.Lerp(1.25f, 0.82f, strength));

        /// <summary>浮漂轻点或饵入水的“咕咚”气泡入水声。</summary>
        public void PlayPlop(float strength) =>
            Play(plop, Mathf.Lerp(0.24f, 0.78f, strength), Mathf.Lerp(1.22f, 0.84f, strength));

        /// <summary>远处野生鱼跃水的轻微水花声。</summary>
        public void PlayDistantPlop(float proximity)
        {
            natureShot.panStereo = Range(-0.6f, 0.6f);
            natureShot.pitch = Range(0.86f, 1.14f);
            natureShot.PlayOneShot(plop, Mathf.Clamp01(proximity) * 0.16f);
        }

        public void PlayCast(float power) => Play(whoosh, Mathf.Lerp(0.32f, 0.82f, power), Mathf.Lerp(0.88f, 1.22f, power));

        public void PlaySnap() => Play(snap, 0.82f, 1f);

        /// <summary>上鱼提示音：温润马林巴/钢片琴琶音，品质越高音调越清亮。</summary>
        public void PlayCatch(int rarity) => Play(chime, 0.56f, Mathf.Pow(2f, rarity / 12f));

        /// <summary>重凿破岩：厚重钢凿劈石的沉稳回响。</summary>
        public void PlayChiselHeavy(float progress) => Play(chiselHit, 0.80f, Mathf.Lerp(0.72f, 0.88f, progress));

        /// <summary>凿子顺纹敲击岩壁：清脆“叮当”钢凿敲石 + 细碎石粒滚落。</summary>
        public void PlayChiselHit(float progress) => Play(chiselHit, 0.68f, Mathf.Lerp(0.96f, 1.24f, progress));

        /// <summary>切换重凿/细凿时的清脆金属工具碰击声。</summary>
        public void PlayToolSwitch(bool fine) => Play(toolSwitch, 0.52f, fine ? 1.26f : 0.84f);

        /// <summary>岩体应力过高或震碎时的脆裂喀嚓声。</summary>
        public void PlayStressCrack() => Play(stressCrack, 0.78f, 1.0f);

        /// <summary>精准命中完美晶隙：清澈水晶钟鸣共鸣音，连击越高音阶越扬。</summary>
        public void PlayChiselPerfect(int combo) =>
            Play(chiselPerfect, 0.76f, Mathf.Pow(2f, Mathf.Min(combo, 6) / 12f));

        /// <summary>敲偏岩壁时的低沉闷石磕击声（无刺耳杂音）。</summary>
        public void PlayChiselMiss() => Play(chiselMiss, 0.68f, 0.96f);

        /// <summary>岩洞岩壁自然析出新矿脉时的空灵远距晶鸣。</summary>
        public void PlayVeinRegen()
        {
            natureShot.panStereo = Range(-0.65f, 0.65f);
            natureShot.pitch = Range(1.10f, 1.28f);
            natureShot.PlayOneShot(chiselPerfect, 0.24f);
        }

        /// <summary>矿石成功采出：岩壳裂开碎石滚落 + 清脆晶莹和弦。</summary>
        public void PlayOreBreak(int rarity)
        {
            Play(oreBreak, 0.78f, Mathf.Lerp(0.96f, 1.24f, rarity / 5f));
        }

        /// <summary>水底奇遇音效（旧皮靴用搞笑“咕叽”湿滑声，宝箱/漂流瓶/原矿用金币叮当+温暖礼音）。</summary>
        public void PlayMystery(int rarity, bool isBoot)
        {
            if (isBoot) Play(bootSquelch, 0.76f, 1f);
            else Play(treasureChime, 0.68f, Mathf.Pow(2f, Mathf.Min(rarity, 5) / 16f));
        }

        void Play(AudioClip clip, float volume, float pitch)
        {
            oneShot.pitch = pitch * (0.97f + 0.06f * (float)rng.NextDouble());
            oneShot.PlayOneShot(clip, volume);
        }

        static void Fade(AudioSource source, float volume, float pitch, float blend)
        {
            source.volume = Mathf.Lerp(source.volume, volume, blend);
            source.pitch = Mathf.Lerp(source.pitch, pitch, blend);
        }

        AudioSource Loop(string label, AudioClip clip, float volume)
        {
            var child = new GameObject("Audio " + label);
            child.transform.SetParent(transform, false);
            var source = child.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.volume = volume;
            source.spatialBlend = 0f;
            source.Play();
            return source;
        }

        // ---- 高拟真物理/模态音效合成 ----

        /// <summary>轻柔舒缓的湖畔波浪拍岸循环（双层缓慢起伏浪声，绝无突发“啪”声）。</summary>
        AudioClip WaterLoop()
        {
            const float secs = 10f;
            float[] baseBed = LoopedNoise(secs, 320f, 0.34f);
            float[] lapLayer = LoopedNoise(secs, 880f, 0.26f);
            var data = new float[baseBed.Length];

            for (int i = 0; i < data.Length; i++)
            {
                float u = i / (float)data.Length * 2f * Mathf.PI;
                // 缓慢呼吸般的轻浪起伏（每 5 秒和 3.3 秒交错轻轻拍打木桩与鹅卵石）
                float waveA = 0.55f + 0.45f * Mathf.Sin(u * 2f);
                float waveB = 0.50f + 0.50f * Mathf.Sin(u * 3f + 1.4f);
                float lap = Mathf.Pow(waveB, 2.2f);
                data[i] = baseBed[i] * (0.72f + 0.28f * waveA) + lapLayer[i] * lap * 0.65f;
            }
            return Clip("Water", data, false);
        }

        /// <summary>林间柔风呼吸循环。</summary>
        AudioClip WindLoop()
        {
            float[] data = LoopedNoise(10f, 360f, 0.78f);
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)data.Length * 2f * Mathf.PI;
                data[i] *= 0.62f + 0.26f * Mathf.Sin(t * 2f) + 0.12f * Mathf.Sin(t * 3f + 0.9f);
            }
            return Clip("Wind", data, false);
        }

        /// <summary>溶洞营地温暖篝火轻柔木柴微响循环。</summary>
        AudioClip CampfireLoop()
        {
            const float secs = 6f;
            float[] rumble = LoopedNoise(secs, 180f, 0.38f);
            float[] hiss = LoopedNoise(secs, 1600f, 0.12f);
            var data = new float[rumble.Length];
            for (int i = 0; i < data.Length; i++)
            {
                float u = i / (float)data.Length * 2f * Mathf.PI;
                float flicker = 0.72f + 0.28f * Mathf.Sin(u * 5f + 0.4f) * Mathf.Sin(u * 11f);
                data[i] = rumble[i] * flicker + hiss[i] * 0.45f;
            }
            // 点缀几声极轻柔的炭火微爆（非刺耳，带柔和木质共鸣）
            for (int n = 0; n < 14; n++)
            {
                int start = rng.Next(data.Length);
                int len = (int)(0.018f * Rate);
                float freq = Range(1400f, 2800f);
                float gain = Range(0.05f, 0.13f);
                float phase = 0f;
                for (int i = 0; i < len; i++)
                {
                    float t = i / (float)len;
                    phase += 2f * Mathf.PI * freq / Rate;
                    float env = Mathf.Sin(Mathf.PI * t) * Mathf.Exp(-t * 4f);
                    data[(start + i) % data.Length] += Mathf.Sin(phase) * env * gain;
                }
            }
            return Clip("Campfire", data, false);
        }

        /// <summary>丝滑顺畅的纺车轮收线轴承声（柔和齿轮嗡鸣 + 无缝过线丝声，彻底告别“啪啪啪”）。</summary>
        AudioClip ReelWhirrLoop()
        {
            const float secs = 1.5f;
            float[] hiNoise = LoopedNoise(secs, 1450f, 0.36f);
            float[] loNoise = LoopedNoise(secs, 420f, 0.36f);
            int len = hiNoise.Length;
            var data = new float[len];

            for (int i = 0; i < len; i++)
            {
                float u = i / (float)len * 2f * Mathf.PI;
                // 全整数周期谐波，循环首尾相位 100% 连续无爆点
                float turnMod = 0.74f + 0.26f * Mathf.Sin(u * 4f);
                float gearPulse = 0.82f + 0.18f * Mathf.Sin(u * 36f);
                float bearing = (Mathf.Sin(u * 510f) * 0.22f + Mathf.Sin(u * 1020f) * 0.10f) * gearPulse;
                float lineSilk = (hiNoise[i] - loNoise[i] * 0.65f) * 0.45f;
                data[i] = (bearing + lineSilk) * turnMod * 0.62f;
            }
            return Clip("ReelWhirr", data, false);
        }

        /// <summary>真实纺车轮泄力刹车出线声：清脆连绵的金属棘轮“滋——！”共鸣。</summary>
        AudioClip DragZingLoop()
        {
            const float secs = 1.0f;
            int len = (int)(Rate * secs);
            var data = new float[len];
            const int teeth = 58; // 每秒 58 齿细腻金属棘轮，连成清亮“滋——”声而非离散拍打
            int step = len / teeth;

            for (int c = 0; c < teeth; c++)
            {
                float toneA = Range(3150f, 3420f);
                float toneB = toneA * 1.51f;
                float amp = Range(0.24f, 0.34f);
                int start = c * step;
                int dur = Mathf.Min(step + 60, len - start);
                for (int i = 0; i < dur; i++)
                {
                    float t = i / (float)Rate;
                    // 1.2ms 柔起包络避免数字爆音，紧跟清脆铃片衰落
                    float attack = Mathf.Clamp01(t / 0.0012f);
                    float decay = Mathf.Exp(-t * 210f);
                    float ring = Mathf.Sin(2f * Mathf.PI * toneA * t) * 0.65f + Mathf.Sin(2f * Mathf.PI * toneB * t) * 0.35f;
                    data[(start + i) % len] += ring * attack * decay * amp;
                }
            }
            return Clip("DragZing", data, false);
        }

        /// <summary>鱼线紧绷预警：细微弦乐般的绷紧泛音颤鸣。</summary>
        AudioClip StrainLoop()
        {
            var data = new float[Rate * 2];
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate * 2f * Mathf.PI;
                float tremble = 0.78f + 0.22f * Mathf.Sin(t * 9f);
                data[i] = (Mathf.Sin(t * 620f) * 0.45f + Mathf.Sin(t * 624.5f) * 0.30f + Mathf.Sin(t * 1246f) * 0.12f) * tremble * 0.52f;
            }
            return Clip("Strain", data, false);
        }

        /// <summary>柔和的夏夜虫鸣无缝循环。</summary>
        AudioClip CricketLoop()
        {
            const float secs = 4f;
            var data = new float[(int)(Rate * secs)];
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                float phrase = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(2f * Mathf.PI * 0.75f * t)), 3f);
                float pulse = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 22f * t);
                float carrier = Mathf.Sin(2f * Mathf.PI * 3980f * t) * 0.65f + Mathf.Sin(2f * Mathf.PI * 4120f * t) * 0.35f;
                data[i] = carrier * phrase * pulse * 0.28f;
            }
            return Clip("Crickets", data, false);
        }

        /// <summary>清脆柔和的多音节林间鸟鸣。</summary>
        AudioClip BirdCall(float fStart, float fEnd, int notes, float noteSec)
        {
            float gap = noteSec * 0.6f;
            float total = notes * (noteSec + gap) + 0.08f;
            var data = new float[(int)(Rate * total)];
            for (int n = 0; n < notes; n++)
            {
                int offset = (int)(n * (noteSec + gap) * Rate);
                int len = (int)(noteSec * Rate);
                float phase = 0f;
                float shift = 1f + (n % 2 == 0 ? 0f : 0.08f);
                for (int i = 0; i < len && offset + i < data.Length; i++)
                {
                    float u = i / (float)len;
                    float freq = Mathf.Lerp(fStart, fEnd, Mathf.SmoothStep(0f, 1f, u)) * shift;
                    freq += Mathf.Sin(u * Mathf.PI * 6f) * 80f;
                    phase += 2f * Mathf.PI * freq / Rate;
                    float env = Mathf.Sin(Mathf.PI * u) * Mathf.Pow(1f - u * 0.4f, 0.7f);
                    data[offset + i] += (Mathf.Sin(phase) * 0.8f + Mathf.Sin(phase * 2f) * 0.16f) * env * 0.52f;
                }
            }
            return Clip("Bird", data);
        }

        /// <summary>逼真溶洞滴水声（Minnaert 气泡升调 + 两重空谷回声）。</summary>
        AudioClip CaveDrip(float baseFreq)
        {
            var data = new float[(int)(Rate * 0.85f)];
            void AddDrop(float delay, float gain, float pitch)
            {
                int start = (int)(delay * Rate);
                int len = (int)(0.16f * Rate);
                float phase = 0f;
                for (int i = 0; i < len && start + i < data.Length; i++)
                {
                    float t = i / (float)Rate;
                    // 真实水滴入池：短促上滑气泡共鸣音“叮咚”
                    float freq = baseFreq * pitch * (1f + 0.95f * Mathf.Clamp01(t * 22f));
                    phase += 2f * Mathf.PI * freq / Rate;
                    float env = Mathf.Clamp01(t / 0.004f) * Mathf.Exp(-t * 24f);
                    data[start + i] += Mathf.Sin(phase) * env * gain;
                }
            }
            AddDrop(0f, 0.62f, 1f);
            AddDrop(0.21f, 0.25f, 0.99f);
            AddDrop(0.44f, 0.10f, 0.98f);
            return Clip("CaveDrip", data);
        }

        /// <summary>柔和低沉的远岸蛙鸣（两声短促共振）。</summary>
        AudioClip FrogCroak(float baseFreq, float dur)
        {
            var data = new float[(int)(Rate * (dur * 2.5f))];
            for (int n = 0; n < 2; n++)
            {
                int offset = (int)(n * dur * 1.25f * Rate);
                int len = (int)(dur * Rate);
                float phase = 0f;
                for (int i = 0; i < len && offset + i < data.Length; i++)
                {
                    float u = i / (float)len;
                    float freq = baseFreq * Mathf.Lerp(0.88f, 1.18f, u);
                    phase += 2f * Mathf.PI * freq / Rate;
                    float rib = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 34f * u * dur);
                    float env = Mathf.Sin(Mathf.PI * u);
                    data[offset + i] += (Mathf.Sin(phase) * 0.65f + Mathf.Sin(phase * 2.02f) * 0.35f) * rib * env * 0.48f;
                }
            }
            return Clip("Frog", data);
        }

        /// <summary>形象逼真的水花溅落声：空腔入水“噗通” + 带通水沫飞溅 + 串串回落水珠。</summary>
        AudioClip Splash()
        {
            var data = new float[(int)(Rate * 1.15f)];
            float lp = 0f, hp = 0f, cavityPhase = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                // 1. 柔和圆润的入水空腔波（绝非生硬拍桌声）
                float cavityFreq = Mathf.Lerp(175f, 68f, Mathf.Clamp01(t * 7f));
                cavityPhase += 2f * Mathf.PI * cavityFreq / Rate;
                float plunge = Mathf.Sin(cavityPhase) * Mathf.Clamp01(t / 0.012f) * Mathf.Exp(-t * 14f) * 0.42f;

                // 2. 带通滤波的水沫泡沫涌起与回落（350Hz~2600Hz）
                float n = White();
                float hiCut = Mathf.Lerp(2600f, 750f, Mathf.Clamp01(t * 1.6f));
                lp += (n - lp) * Smoothing(hiCut);
                hp += (lp - hp) * Smoothing(280f);
                float sprayEnv = Mathf.Clamp01(t / 0.028f) * (0.68f * Mathf.Exp(-t * 5.2f) + 0.32f * Mathf.Exp(-t * 2.4f));
                float spray = (lp - hp) * sprayEnv * 1.15f;

                data[i] = plunge + spray;
            }

            // 3. 10 颗细腻回落水珠气泡（“咕噜、叮咚”）
            for (int d = 0; d < 10; d++)
            {
                float delay = Range(0.08f, 0.62f);
                int start = (int)(delay * Rate);
                int len = (int)(Range(0.045f, 0.095f) * Rate);
                float f0 = Range(420f, 1250f);
                float gain = Range(0.07f, 0.16f) * (1f - delay * 0.9f);
                float phase = 0f;
                for (int i = 0; i < len && start + i < data.Length; i++)
                {
                    float u = i / (float)len;
                    phase += 2f * Mathf.PI * (f0 * (1f + 1.35f * u * u)) / Rate;
                    float env = Mathf.Sin(Mathf.PI * u) * Mathf.Exp(-u * 2.4f);
                    data[start + i] += Mathf.Sin(phase) * env * gain;
                }
            }
            return Clip("Splash", data);
        }

        /// <summary>真实浮漂轻点/鱼饵落水“咕咚”气泡声（Minnaert 气泡共鸣 + 轻微水纹）。</summary>
        AudioClip Plop()
        {
            var data = new float[(int)(Rate * 0.28f)];
            float phase = 0f, lp = 0f, k = Smoothing(1100f);
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                float u = i / (float)data.Length;
                // 前 18ms 短促下潜低音，随后清脆上挑气泡音“咕—咚”
                float freq = t < 0.025f
                    ? Mathf.Lerp(260f, 210f, t / 0.025f)
                    : Mathf.Lerp(280f, 760f, Mathf.Pow((t - 0.025f) / 0.255f, 1.5f));
                phase += 2f * Mathf.PI * freq / Rate;
                float bubble = Mathf.Sin(phase) * Mathf.Clamp01(t / 0.008f) * Mathf.Exp(-t * 16f) * 0.72f;

                lp += (White() - lp) * k;
                float ripple = lp * Mathf.Clamp01(t / 0.015f) * Mathf.Exp(-t * 22f) * 0.24f;
                data[i] = bubble + ripple;
            }
            return Clip("Plop", data);
        }

        /// <summary>碳素鱼竿挥杆破风“咻——”声（带细微导环出线气鸣）。</summary>
        AudioClip Whoosh()
        {
            var data = new float[(int)(Rate * 0.56f)];
            float lp = 0f, hp = 0f, lineLp = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float u = i / (float)data.Length;
                float bell = Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.72f));
                float n = White();
                lp += (n - lp) * Smoothing(Mathf.Lerp(620f, 2900f, bell));
                hp += (lp - hp) * Smoothing(Mathf.Lerp(220f, 950f, bell));
                float rodAir = (lp - hp) * bell * bell * 1.55f;

                // 抛竿后半段轻柔的鱼线滑出风声
                float zipEnv = Mathf.SmoothStep(0.35f, 0.62f, u) * (1f - Mathf.SmoothStep(0.68f, 1f, u));
                lineLp += (n - lineLp) * Smoothing(3600f);
                float lineZip = (n - lineLp) * zipEnv * 0.14f;
                data[i] = rodAir + lineZip;
            }
            return Clip("Whoosh", data);
        }

        /// <summary>绷紧鱼线崩断声：清脆弹弦“崩—嗡”回弹音（无爆音）。</summary>
        AudioClip Snap()
        {
            var data = new float[(int)(Rate * 0.45f)];
            float phase = 0f, lp = 0f, k = Smoothing(2600f);
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                float freq = 190f + 680f * Mathf.Exp(-t * 22f);
                phase += 2f * Mathf.PI * freq / Rate;
                float attack = Mathf.Clamp01(t / 0.002f);
                float twang = (Mathf.Sin(phase) * 0.65f + Mathf.Sin(phase * 2.02f) * 0.25f) * attack * Mathf.Exp(-t * 10.5f);
                lp += (White() - lp) * k;
                float whip = lp * attack * Mathf.Exp(-t * 48f) * 0.55f;
                data[i] = (twang + whip) * 0.85f;
            }
            return Clip("Snap", data);
        }

        /// <summary>上鱼收获提示音：温暖清澈的木琴/钢片琴五声音阶琶音。</summary>
        AudioClip Chime()
        {
            var data = new float[(int)(Rate * 1.55f)];
            float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f }; // C5-E5-G5-C6
            for (int n = 0; n < notes.Length; n++)
            {
                int start = (int)(n * 0.085f * Rate);
                for (int i = start; i < data.Length; i++)
                {
                    float t = (i - start) / (float)Rate;
                    float w = 2f * Mathf.PI * notes[n] * t;
                    float env = Mathf.Clamp01(t / 0.008f) * Mathf.Exp(-t * 4.2f);
                    float tone = Mathf.Sin(w) * 0.75f + Mathf.Sin(w * 2f) * 0.18f * Mathf.Exp(-t * 7f) + Mathf.Sin(w * 3f) * 0.07f * Mathf.Exp(-t * 14f);
                    data[i] += tone * env * 0.24f;
                }
            }
            return Clip("Chime", data);
        }

        /// <summary>水底宝藏/漂流瓶/原矿收获音效：清脆金币叮当声 + 梦幻竖琴和弦。</summary>
        AudioClip TreasureChime()
        {
            var data = new float[(int)(Rate * 1.45f)];
            // 1. 几声逼真的铜钱/鳞币碰撞清脆“叮铃当啷”
            float[] coinTimes = { 0.01f, 0.065f, 0.125f, 0.18f };
            float[] coinFreqs = { 3520f, 4186f, 3951f, 4698f };
            for (int c = 0; c < coinTimes.Length; c++)
            {
                int start = (int)(coinTimes[c] * Rate);
                for (int i = start; i < data.Length; i++)
                {
                    float t = (i - start) / (float)Rate;
                    if (t > 0.35f) break;
                    float env = Mathf.Clamp01(t / 0.002f) * Mathf.Exp(-t * 18f);
                    float metallic = Mathf.Sin(2f * Mathf.PI * coinFreqs[c] * t) * 0.65f
                        + Mathf.Sin(2f * Mathf.PI * coinFreqs[c] * 1.48f * t) * 0.35f;
                    data[i] += metallic * env * 0.18f;
                }
            }
            // 2. 随后绽放明亮温暖的宝藏琶音
            float[] notes = { 587.33f, 739.99f, 880f, 1174.66f, 1479.98f }; // D5-F#5-A5-D6-F#6
            for (int n = 0; n < notes.Length; n++)
            {
                int start = (int)((0.14f + n * 0.072f) * Rate);
                for (int i = start; i < data.Length; i++)
                {
                    float t = (i - start) / (float)Rate;
                    float w = 2f * Mathf.PI * notes[n] * t;
                    float env = Mathf.Clamp01(t / 0.007f) * Mathf.Exp(-t * 3.8f);
                    data[i] += (Mathf.Sin(w) * 0.80f + Mathf.Sin(w * 2f) * 0.20f * Mathf.Exp(-t * 8f)) * env * 0.20f;
                }
            }
            return Clip("TreasureChime", data);
        }

        /// <summary>切换重凿/细凿时的短促钢具轻碰声。</summary>
        AudioClip ToolSwitchClip()
        {
            var data = new float[(int)(Rate * 0.14f)];
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                float env = Mathf.Clamp01(t / 0.002f) * Mathf.Exp(-t * 36f);
                float tone = Mathf.Sin(2f * Mathf.PI * 1920f * t) * 0.55f
                    + Mathf.Sin(2f * Mathf.PI * 3340f * t) * 0.35f;
                data[i] = tone * env * 0.55f;
            }
            return Clip("ToolSwitch", data);
        }

        /// <summary>晶脉应力过高震裂时的脆石喀嚓裂纹声。</summary>
        AudioClip StressCrackClip()
        {
            var data = new float[(int)(Rate * 0.42f)];
            float lp = 0f, hp = 0f, kHi = Smoothing(4200f), kLo = Smoothing(750f);
            float[] cracks = { 0.005f, 0.065f, 0.14f };
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                float n = White();
                lp += (n - lp) * kHi;
                hp += (lp - hp) * kLo;
                float env = 0f;
                for (int c = 0; c < cracks.Length; c++)
                {
                    float dt = t - cracks[c];
                    if (dt > 0f) env += Mathf.Clamp01(dt / 0.002f) * Mathf.Exp(-dt * (28f + c * 6f)) * (1f - c * 0.22f);
                }
                float brittle = Mathf.Sin(2f * Mathf.PI * 1420f * t) * 0.22f + Mathf.Sin(2f * Mathf.PI * 2680f * t) * 0.16f;
                data[i] = ((lp - hp) * 0.85f + brittle) * Mathf.Clamp01(env) * 0.82f;
            }
            return Clip("StressCrack", data);
        }

        /// <summary>顺纹凿石声：清脆铁锤敲钢凿“叮！” + 石屑飞溅细碎滚落（柔和起音无“啪”感）。</summary>
        AudioClip ChiselHit()
        {
            int length = (int)(0.34f * Rate);
            var data = new float[length];
            float lp = 0f, hp = 0f;
            float kHi = Smoothing(3100f), kLo = Smoothing(950f);

            for (int i = 0; i < length; i++)
            {
                float t = i / (float)Rate;
                float attack = Mathf.Clamp01(t / 0.0025f);
                // 真实钢凿清脆“叮”金属模态泛音
                float metal = (Mathf.Sin(2f * Mathf.PI * 2460f * t) * 0.48f
                    + Mathf.Sin(2f * Mathf.PI * 3920f * t) * 0.30f
                    + Mathf.Sin(2f * Mathf.PI * 5740f * t) * 0.16f) * attack * Mathf.Exp(-t * 22f);

                // 带通石质碎裂感（避免低频拍打感）
                float n = White();
                lp += (n - lp) * kHi;
                hp += (lp - hp) * kLo;
                float chip = (lp - hp) * attack * Mathf.Exp(-t * 38f) * 0.42f;
                data[i] = (metal + chip) * 0.72f;
            }

            // 敲击后 3 颗细碎小石子滚落轻响
            for (int p = 0; p < 3; p++)
            {
                int start = (int)(Range(0.07f, 0.22f) * Rate);
                int dur = (int)(0.032f * Rate);
                float f = Range(1650f, 2900f);
                for (int i = 0; i < dur && start + i < length; i++)
                {
                    float t = i / (float)Rate;
                    float env = Mathf.Clamp01(t / 0.002f) * Mathf.Exp(-t * 95f);
                    data[start + i] += Mathf.Sin(2f * Mathf.PI * f * t) * env * 0.14f;
                }
            }
            return Clip("ChiselHit", data);
        }

        /// <summary>精准命中完美晶隙：清澈水晶钟鸣共鸣（空灵清越，一听就爽）。</summary>
        AudioClip ChiselPerfect()
        {
            int length = (int)(0.58f * Rate);
            var data = new float[length];
            // 纯净大调水晶钟泛音列（A6-E7-A7-C#8 柔化比例）
            float[] freqs = { 1318.5f, 1975.5f, 2637.0f, 3322.4f };
            for (int i = 0; i < length; i++)
            {
                float t = i / (float)Rate;
                float attack = Mathf.Clamp01(t / 0.0035f);
                float shimmer = 0f;
                for (int n = 0; n < freqs.Length; n++)
                {
                    float vibrato = 1f + 0.003f * Mathf.Sin(2f * Mathf.PI * 6f * t);
                    shimmer += Mathf.Sin(2f * Mathf.PI * freqs[n] * vibrato * t) * Mathf.Exp(-t * (6.2f + n * 3.2f)) * (0.34f / (1f + n * 0.45f));
                }
                data[i] = shimmer * attack * 0.82f;
            }
            return Clip("ChiselPerfect", data);
        }

        /// <summary>敲偏岩壁：厚重闷石“咚闷”磕石声 + 轻微砾石滑落。</summary>
        AudioClip ChiselMiss()
        {
            int length = (int)(0.26f * Rate);
            var data = new float[length];
            float lp = 0f, k = Smoothing(520f), phase = 0f;
            for (int i = 0; i < length; i++)
            {
                float t = i / (float)Rate;
                float attack = Mathf.Clamp01(t / 0.005f);
                phase += 2f * Mathf.PI * Mathf.Lerp(155f, 72f, Mathf.Clamp01(t / 0.15f)) / Rate;
                lp += (White() - lp) * k;
                float thud = Mathf.Sin(phase) * attack * Mathf.Exp(-t * 20f) * 0.52f;
                float gravel = lp * attack * Mathf.Exp(-t * 26f) * 0.48f;
                data[i] = (thud + gravel) * 0.78f;
            }
            return Clip("ChiselMiss", data);
        }

        /// <summary>矿石成功采出：岩缝清脆崩裂 + 碎石滚落 + 水晶风铃和弦绽放。</summary>
        AudioClip OreBreak()
        {
            int length = (int)(1.05f * Rate);
            var data = new float[length];
            float lp = 0f, hp = 0f;
            float kHi = Smoothing(2200f), kLo = Smoothing(520f);
            float[] notes = { 880f, 1108.73f, 1318.5f, 1760f, 2217.46f }; // A5-C#6-E6-A6-C#7

            for (int i = 0; i < length; i++)
            {
                float t = i / (float)Rate;
                float n = White();
                lp += (n - lp) * kHi;
                hp += (lp - hp) * kLo;
                float crumble = (lp - hp) * Mathf.Clamp01(t / 0.01f) * Mathf.Exp(-t * 9.5f) * 0.34f;

                float crystal = 0f;
                for (int k = 0; k < notes.Length; k++)
                {
                    float start = 0.04f + k * 0.055f;
                    if (t < start) continue;
                    float u = t - start;
                    float env = Mathf.Clamp01(u / 0.005f) * Mathf.Exp(-u * 4.5f);
                    crystal += (Mathf.Sin(2f * Mathf.PI * notes[k] * u) * 0.8f + Mathf.Sin(4f * Mathf.PI * notes[k] * u) * 0.2f * Mathf.Exp(-u * 10f)) * env * 0.21f;
                }
                data[i] = crumble + crystal;
            }
            return Clip("OreBreak", data);
        }

        /// <summary>搞笑旧皮靴彩蛋：湿漉漉“咕叽”冒泡声 + 俏皮滑稽下行滑音。</summary>
        AudioClip BootSquelch()
        {
            int length = (int)(0.52f * Rate);
            var data = new float[length];
            float p1 = 0f, p2 = 0f, lp = 0f, k = Smoothing(650f);
            for (int i = 0; i < length; i++)
            {
                float t = i / (float)Rate;
                // 前半段湿靴滴水“咕叽”，后半段经典滑稽下行“哇哦～”
                float wobble = 1f + 0.14f * Mathf.Sin(2f * Mathf.PI * 18f * t);
                float f1 = Mathf.Lerp(420f, 145f, Mathf.SmoothStep(0f, 1f, t / 0.44f)) * wobble;
                p1 += 2f * Mathf.PI * f1 / Rate;
                p2 += 2f * Mathf.PI * (f1 * 1.5f) / Rate;

                lp += (White() - lp) * k;
                float env = Mathf.Clamp01(t / 0.025f) * Mathf.Exp(-t * 5.2f);
                float comical = (Mathf.Sin(p1) * 0.58f + Mathf.Sin(p2) * 0.22f) * env;
                float wet = lp * Mathf.Clamp01(t / 0.015f) * Mathf.Exp(-t * 14f) * 0.35f;
                data[i] = (comical + wet) * 0.72f;
            }
            return Clip("BootSquelch", data);
        }

        float[] LoopedNoise(float seconds, float cutoff, float peak)
        {
            int length = (int)(seconds * Rate), overlap = Rate / 2;
            var raw = new float[length + overlap];
            float a = 0f, b = 0f, k = Smoothing(cutoff);
            for (int i = 0; i < raw.Length; i++)
            {
                a += (White() - a) * k;
                b += (a - b) * k;
                raw[i] = b;
            }

            var data = new float[length];
            Array.Copy(raw, data, length);
            for (int i = 0; i < overlap; i++)
            {
                float t = i / (float)overlap;
                data[i] = raw[i] * Mathf.Sqrt(t) + raw[length + i] * Mathf.Sqrt(1f - t);
            }

            float max = 0.0001f;
            foreach (float v in data) max = Mathf.Max(max, Mathf.Abs(v));
            for (int i = 0; i < length; i++) data[i] *= peak / max;
            return data;
        }

        /// <summary>生成 AudioClip；对一次性音效自动加 2ms 起止防爆音微淡入淡出。</summary>
        static AudioClip Clip(string label, float[] data, bool applyEdgeFade = true)
        {
            if (applyEdgeFade)
            {
                int fadeIn = Mathf.Min(88, data.Length / 10);   // ~2ms
                int fadeOut = Mathf.Min(440, data.Length / 6);  // ~10ms
                for (int i = 0; i < fadeIn; i++) data[i] *= i / (float)fadeIn;
                for (int i = 0; i < fadeOut; i++) data[data.Length - 1 - i] *= i / (float)fadeOut;
            }
            for (int i = 0; i < data.Length; i++) data[i] = Mathf.Clamp(data[i], -1f, 1f);
            var clip = AudioClip.Create(label, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static float Smoothing(float cutoff) => 1f - Mathf.Exp(-2f * Mathf.PI * cutoff / Rate);
        float White() => (float)(rng.NextDouble() * 2.0 - 1.0);
        float Range(float min, float max) => min + (max - min) * (float)rng.NextDouble();
    }
}
