using System;
using UnityEngine;

namespace Fishing.Audio
{
    /// <summary>
    /// 全部音效在启动时由代码合成，不依赖外部素材。
    /// 循环音（环境、渔轮、绷线）通过属性控制，单次音效通过方法触发。
    /// </summary>
    public sealed class FishingAudio : MonoBehaviour
    {
        const int Rate = 44100;

        /// <summary>收线速度 0–1。</summary>
        [Range(0f, 1f)] public float reelSpeed;
        /// <summary>出线速度 0–1，刹车打滑时的急促声。</summary>
        [Range(0f, 1f)] public float dragSpeed;
        /// <summary>鱼线张力 0–1，接近断线时发出尖细的绷紧声。</summary>
        [Range(0f, 1f)] public float tension;
        /// <summary>风力 0–1。</summary>
        [Range(0f, 1f)] public float wind = 0.3f;

        AudioSource water, breeze, reel, drag, strain, oneShot;
        AudioClip splash, plop, whoosh, snap, chime;
        System.Random rng;

        void Awake()
        {
            rng = new System.Random(7);

            water = Loop("Water", WaterLoop(), 0.22f);
            breeze = Loop("Wind", WindLoop(), 0f);
            reel = Loop("Reel", ClickLoop("Reel", 22, 2600f, 0.35f), 0f);
            drag = Loop("Drag", ClickLoop("Drag", 46, 3900f, 0.5f), 0f);
            strain = Loop("Strain", StrainLoop(), 0f);

            oneShot = gameObject.AddComponent<AudioSource>();
            oneShot.playOnAwake = false;
            oneShot.spatialBlend = 0f;

            splash = Splash();
            plop = Plop();
            whoosh = Whoosh();
            snap = Snap();
            chime = Chime();
        }

        void Update()
        {
            float blend = 1f - Mathf.Exp(-12f * Time.deltaTime);
            Fade(breeze, Mathf.Lerp(0.05f, 0.35f, wind), Mathf.Lerp(0.85f, 1.2f, wind), blend);
            Fade(reel, reelSpeed > 0.02f ? 0.3f : 0f, Mathf.Lerp(0.6f, 1.5f, reelSpeed), blend);
            Fade(drag, dragSpeed > 0.02f ? 0.4f : 0f, Mathf.Lerp(0.7f, 1.6f, dragSpeed), blend);
            float strained = Mathf.InverseLerp(0.65f, 1f, tension);
            Fade(strain, strained * strained * 0.28f, Mathf.Lerp(0.9f, 1.35f, strained), blend);
        }

        /// <summary>水花声，强度 0–1；越大越响、越低沉。</summary>
        public void PlaySplash(float strength) =>
            Play(splash, Mathf.Lerp(0.15f, 1f, strength), Mathf.Lerp(1.5f, 0.75f, strength));

        /// <summary>浮漂轻点或饵入水。</summary>
        public void PlayPlop(float strength) =>
            Play(plop, Mathf.Lerp(0.2f, 0.8f, strength), Mathf.Lerp(1.3f, 0.8f, strength));

        public void PlayCast(float power) => Play(whoosh, Mathf.Lerp(0.3f, 0.8f, power), Mathf.Lerp(0.85f, 1.25f, power));

        public void PlaySnap() => Play(snap, 0.9f, 1f);

        /// <summary>上鱼提示音，品质越高音调越高。</summary>
        public void PlayCatch(int rarity) => Play(chime, 0.55f, Mathf.Pow(2f, rarity / 12f));

        void Play(AudioClip clip, float volume, float pitch)
        {
            // 轻微随机音高，避免重复感。
            oneShot.pitch = pitch * (0.96f + 0.08f * (float)rng.NextDouble());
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

        // ---- 合成 ----

        AudioClip WaterLoop()
        {
            // 低频水声加上随机的小水泡。
            float[] data = LoopedNoise(8f, 900f, 0.5f);
            for (int n = 0; n < 60; n++)
            {
                int start = rng.Next(data.Length);
                float frequency = Range(350f, 1100f);
                float gain = Range(0.03f, 0.14f);
                int length = (int)(Range(0.03f, 0.09f) * Rate);
                float phase = 0f;
                for (int i = 0; i < length; i++)
                {
                    float t = i / (float)length;
                    phase += 2f * Mathf.PI * frequency * (1f + 0.6f * t) / Rate;
                    data[(start + i) % data.Length] += Mathf.Sin(phase) * Mathf.Sin(Mathf.PI * t) * gain;
                }
            }
            return Clip("Water", data);
        }

        AudioClip WindLoop()
        {
            float[] data = LoopedNoise(10f, 420f, 0.9f);
            for (int i = 0; i < data.Length; i++)
            {
                // 整数个周期，保证循环处连续。
                float t = i / (float)data.Length * 2f * Mathf.PI;
                data[i] *= 0.65f + 0.25f * Mathf.Sin(t * 2f) + 0.1f * Mathf.Sin(t * 5f + 1f);
            }
            return Clip("Wind", data);
        }

        AudioClip ClickLoop(string label, int clicksPerSecond, float frequency, float gain)
        {
            var data = new float[Rate];
            int spacing = Rate / clicksPerSecond;
            for (int c = 0; c < clicksPerSecond; c++)
            {
                // 棘轮的齿并不完全一致。
                float level = gain * Range(0.75f, 1f);
                float tone = frequency * Range(0.95f, 1.05f);
                for (int i = 0; i < spacing; i++)
                {
                    float t = i / (float)Rate;
                    float decay = Mathf.Exp(-t * 420f);
                    data[c * spacing + i] = (Mathf.Sin(2f * Mathf.PI * tone * t) * 0.7f + White() * 0.3f) * decay * level;
                }
            }
            return Clip(label, data);
        }

        AudioClip StrainLoop()
        {
            var data = new float[Rate * 2];
            for (int i = 0; i < data.Length; i++)
            {
                // 频率均为 0.5Hz 的整数倍，2 秒循环无接缝。
                float t = i / (float)Rate * 2f * Mathf.PI;
                float tremble = 0.75f + 0.25f * Mathf.Sin(t * 13f);
                data[i] = (Mathf.Sin(t * 740f) * 0.5f + Mathf.Sin(t * 746.5f) * 0.3f + Mathf.Sin(t * 1483f) * 0.15f) * tremble * 0.6f;
            }
            return Clip("Strain", data);
        }

        AudioClip Splash()
        {
            var data = new float[(int)(Rate * 1.1f)];
            float low = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                float cutoff = Mathf.Lerp(5200f, 700f, Mathf.Clamp01(t * 2.2f));
                low += (White() - low) * Smoothing(cutoff);
                float envelope = Mathf.Clamp01(t * 180f) * (Mathf.Exp(-t * 9f) + 0.3f * Mathf.Exp(-t * 3.2f));
                float thump = Mathf.Sin(2f * Mathf.PI * 85f * t) * Mathf.Exp(-t * 16f) * 0.5f;
                data[i] = low * envelope * 1.5f + thump;
            }
            return Clip("Splash", data);
        }

        AudioClip Plop()
        {
            var data = new float[(int)(Rate * 0.22f)];
            float phase = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)data.Length;
                phase += 2f * Mathf.PI * Mathf.Lerp(320f, 880f, t * t) / Rate;
                data[i] = Mathf.Sin(phase) * Mathf.Clamp01(t * 25f) * Mathf.Exp(-t * 5.5f) * 0.8f;
            }
            return Clip("Plop", data);
        }

        AudioClip Whoosh()
        {
            var data = new float[(int)(Rate * 0.55f)];
            float low = 0f, lower = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)data.Length;
                float bell = Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.7f));
                float noise = White();
                // 两个低通相减得到带通，频率随挥竿速度变化。
                low += (noise - low) * Smoothing(Mathf.Lerp(700f, 3400f, bell));
                lower += (noise - lower) * Smoothing(Mathf.Lerp(200f, 1100f, bell));
                data[i] = (low - lower) * bell * bell * 1.8f;
            }
            return Clip("Whoosh", data);
        }

        AudioClip Snap()
        {
            var data = new float[(int)(Rate * 0.4f)];
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                float crack = White() * Mathf.Exp(-t * 130f);
                float twang = Mathf.Sin(2f * Mathf.PI * (260f + 500f * Mathf.Exp(-t * 28f)) * t) * Mathf.Exp(-t * 13f);
                data[i] = crack * 0.8f + twang * 0.4f;
            }
            return Clip("Snap", data);
        }

        AudioClip Chime()
        {
            var data = new float[(int)(Rate * 1.6f)];
            float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f };
            for (int n = 0; n < notes.Length; n++)
            {
                int start = (int)(n * 0.09f * Rate);
                for (int i = start; i < data.Length; i++)
                {
                    float t = (i - start) / (float)Rate;
                    float angle = 2f * Mathf.PI * notes[n] * t;
                    float envelope = Mathf.Clamp01(t * 200f) * Mathf.Exp(-t * 4f);
                    data[i] += (Mathf.Sin(angle) + 0.25f * Mathf.Sin(angle * 2f)) * envelope * 0.22f;
                }
            }
            // 结尾淡出，避免截断爆音。
            int fade = Rate / 10;
            for (int i = 0; i < fade; i++) data[data.Length - 1 - i] *= i / (float)fade;
            return Clip("Chime", data);
        }

        /// <summary>首尾交叉淡化的低通噪声，可无缝循环。</summary>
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

        static AudioClip Clip(string label, float[] data)
        {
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
