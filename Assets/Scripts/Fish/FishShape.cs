using System;
using UnityEngine;

namespace Fishing.Fish
{
    public enum TailStyle { Forked, Notched, Rounded, Shark }

    /// <summary>背部或腹部中线上的一片鳍。位置 0 为吻端，1 为尾柄末端。</summary>
    public struct FinSpec
    {
        public bool Top;
        public float From, To;
        public float Height;
        /// <summary>最高处在鳍上的位置，0 为前缘。</summary>
        public float Crest;
        /// <summary>前缘和后缘的高度，相对最高处。</summary>
        public float Front, Rear;
        /// <summary>鳍条向后倾斜的程度。</summary>
        public float Sweep;
        public int Rays;
        /// <summary>前部硬棘所占的比例。</summary>
        public float Spiny;
    }

    /// <summary>一根触须，左右成对生成。</summary>
    public struct Barbel
    {
        public float At;
        /// <summary>根部在身体截面上的角度，-90 为腹部，0 为侧面。</summary>
        public float Angle;
        public float Length;
        public float Thickness;
        public Vector3 Direction;
    }

    /// <summary>
    /// 一种鱼的身体结构。长度均以全长（含尾鳍）为 1 计，
    /// 沿身体的位置统一用 0（吻端）到 1（尾柄末端）表示。
    /// </summary>
    public sealed class FishShape
    {
        // 轮廓
        public float Back = 0.12f, Belly = 0.12f, Width = 0.14f;
        public float BackPeak = 0.36f, BellyPeak = 0.42f, WidthPeak = 0.28f;
        /// <summary>吻部形状：越小越钝，越大越尖。</summary>
        public float Snout = 0.62f, WidthSnout = 0.6f;
        public float SnoutY;
        /// <summary>尾柄高度，相对最高处。</summary>
        public float Stalk = 0.3f, WidthStalk = 0.16f;
        /// <summary>额头内凹的程度。</summary>
        public float Nape;
        /// <summary>背部收窄成脊的程度。</summary>
        public float Ridge = 0.25f;

        // 头部
        public float Head = 0.25f;
        public float GillLift = 0.006f;
        public bool GillSlits;
        public float EyeAt = 0.1f, EyeHeight = 0.35f, EyeSize = 0.017f;
        public float MouthLength = 0.05f, MouthY = -0.004f, MouthSlope = 0.25f, Gape = 0.12f;
        public Barbel[] Barbels = Array.Empty<Barbel>();
        /// <summary>象鼻鱼下颌的长吻突，0 为没有。</summary>
        public float Trunk;

        // 鳍
        public TailStyle Tail = TailStyle.Forked;
        public float TailSize = 0.18f;
        public FinSpec[] Fins = Array.Empty<FinSpec>();
        public float PectoralSize = 0.12f, PectoralAngle = -35f;
        public float PelvicAt = 0.42f, PelvicSize = 0.09f;
        public bool RoundPectoral;
        /// <summary>鳍膜的不透明度，鲨鱼的鳍是实心的。</summary>
        public float FinOpacity = 0.6f;

        // 外观
        public Color BackColor, SideColor, BellyColor, FinColor;
        public Color IrisColor = Rgb(0xC9A24A);
        /// <summary>从腹到背的鳞片行数，0 为无鳞。</summary>
        public float ScaleRows = 24f;
        public float ScaleDepth = 1f;
        /// <summary>鳞片的金属光泽和虹彩。</summary>
        public float Sheen = 0.5f;
        /// <summary>皮肤湿滑程度。</summary>
        public float Gloss = 0.72f;
        public float StripeCount, Stripes;
        public float BarCount, Bars;
        public float SpotScale = 20f, Spots;
        public Color PatternColor = Rgb(0x1C2220);

        public float BodyLength => 1f - TailSize;
        public float Z(float s) => 0.5f - s * BodyLength;
        public float Axis(float s) => SnoutY * (1f - Mathf.SmoothStep(0f, 1f, s / 0.3f));
        public float HalfWidth(float s) => Width * 0.5f * Outline(s, WidthPeak, WidthSnout, WidthStalk);
        public float Bottom(float s) => Belly * Outline(s, BellyPeak, Snout, Stalk);

        public float Top(float s)
        {
            float d = (s - 0.12f) / 0.07f;
            return Back * Outline(s, BackPeak, Snout, Stalk) * (1f - Nape * Mathf.Exp(-d * d));
        }

        /// <summary>吻端收圆，最高处平滑过渡到尾柄。</summary>
        static float Outline(float s, float peak, float snout, float stalk)
        {
            if (s < peak) return Mathf.Pow(Mathf.Sin(Mathf.Max(s, 0f) / peak * Mathf.PI * 0.5f), snout);
            return Mathf.Lerp(1f, stalk, Mathf.SmoothStep(0f, 1f, (s - peak) / (1f - peak)));
        }

        public static FishShape For(string speciesId)
        {
            switch (speciesId)
            {
                case "tilapia":
                    return new FishShape
                    {
                        Back = 0.165f, Belly = 0.145f, Width = 0.135f, BackPeak = 0.34f, BellyPeak = 0.4f, Stalk = 0.36f, Nape = 0.05f,
                        Head = 0.29f, EyeAt = 0.12f, EyeHeight = 0.36f, EyeSize = 0.02f, MouthLength = 0.05f,
                        Tail = TailStyle.Notched, TailSize = 0.18f, PectoralSize = 0.17f, PelvicAt = 0.36f, PelvicSize = 0.12f,
                        Fins = new[] { Dorsal(0.28f, 0.88f, 0.085f, 0.78f, 0.45f, 0.45f, 28, 0.6f), Anal(0.66f, 0.88f, 0.085f, 0.6f, 0.4f, 13) },
                        BackColor = Rgb(0x4A5148), SideColor = Rgb(0x9AA293), BellyColor = Rgb(0xD6D6C6), FinColor = Rgb(0x6F7466),
                        ScaleRows = 17f, BarCount = 8f, Bars = 0.32f,
                    };
                case "crucian":
                    return new FishShape
                    {
                        Back = 0.165f, Belly = 0.135f, Width = 0.15f, BackPeak = 0.38f, Stalk = 0.36f,
                        Head = 0.26f, EyeAt = 0.09f, EyeSize = 0.017f, MouthLength = 0.035f,
                        TailSize = 0.2f, PectoralSize = 0.12f, PelvicAt = 0.42f, PelvicSize = 0.1f,
                        Fins = new[] { Dorsal(0.38f, 0.82f, 0.095f, 0.14f, 0.6f, 0.55f, 19, 0.06f), Anal(0.74f, 0.86f, 0.08f, 0.15f, 0.45f, 8) },
                        BackColor = Rgb(0x4C4A33), SideColor = Rgb(0xB3A878), BellyColor = Rgb(0xE6DFC6), FinColor = Rgb(0x77735A),
                        ScaleRows = 14f, Sheen = 0.65f,
                    };
                case "carp":
                    return new FishShape
                    {
                        Back = 0.135f, Belly = 0.115f, Width = 0.155f, BackPeak = 0.36f, Stalk = 0.38f, Snout = 0.68f,
                        Head = 0.27f, EyeAt = 0.11f, EyeSize = 0.014f, MouthLength = 0.045f, MouthY = -0.01f, MouthSlope = 0.45f,
                        Barbels = new[]
                        {
                            Whisker(0.03f, -25f, 0.028f, 0.0022f, new Vector3(0.7f, -0.8f, -0.1f)),
                            Whisker(0.045f, -20f, 0.045f, 0.0028f, new Vector3(0.7f, -0.7f, -0.4f)),
                        },
                        TailSize = 0.19f, PectoralSize = 0.13f, PelvicAt = 0.44f, PelvicSize = 0.1f,
                        Fins = new[] { Dorsal(0.38f, 0.84f, 0.09f, 0.1f, 0.55f, 0.5f, 22, 0.05f), Anal(0.77f, 0.87f, 0.09f, 0.15f, 0.45f, 7) },
                        BackColor = Rgb(0x453A20), SideColor = Rgb(0xB18A45), BellyColor = Rgb(0xE8D9AE), FinColor = Rgb(0x8A5B35),
                        ScaleRows = 12f, ScaleDepth = 1.25f, Sheen = 0.7f,
                    };
                case "bighead":
                    return new FishShape
                    {
                        Back = 0.12f, Belly = 0.135f, Width = 0.17f, BackPeak = 0.34f, BellyPeak = 0.36f, WidthPeak = 0.24f, Stalk = 0.32f, Snout = 0.5f, WidthSnout = 0.5f,
                        SnoutY = 0.012f, Head = 0.36f, GillLift = 0.009f, EyeAt = 0.1f, EyeHeight = -0.28f, EyeSize = 0.012f,
                        MouthLength = 0.08f, MouthY = 0.004f, MouthSlope = 0.55f, Gape = 0.18f,
                        TailSize = 0.19f, PectoralSize = 0.17f, PectoralAngle = -50f, PelvicAt = 0.47f, PelvicSize = 0.1f,
                        Fins = new[] { Dorsal(0.52f, 0.63f, 0.1f, 0.15f, 0.6f, 0.4f, 9, 0f), Anal(0.7f, 0.87f, 0.09f, 0.12f, 0.3f, 14) },
                        BackColor = Rgb(0x2D312C), SideColor = Rgb(0x7E8378), BellyColor = Rgb(0xD2D0C2), FinColor = Rgb(0x4A4C45),
                        ScaleRows = 46f, ScaleDepth = 0.6f, SpotScale = 13f, Spots = 0.6f,
                    };
                case "blackcarp":
                    return new FishShape
                    {
                        Back = 0.105f, Belly = 0.1f, Width = 0.15f, BackPeak = 0.38f, Stalk = 0.42f, Snout = 0.66f,
                        Head = 0.24f, EyeAt = 0.1f, EyeHeight = 0.2f, EyeSize = 0.012f, MouthLength = 0.05f, MouthSlope = 0.3f,
                        TailSize = 0.19f, PectoralSize = 0.13f, PelvicAt = 0.48f, PelvicSize = 0.1f,
                        Fins = new[] { Dorsal(0.45f, 0.57f, 0.1f, 0.15f, 0.6f, 0.4f, 9, 0f), Anal(0.74f, 0.86f, 0.085f, 0.15f, 0.4f, 10) },
                        BackColor = Rgb(0x121517), SideColor = Rgb(0x3C4246), BellyColor = Rgb(0xA3A49C), FinColor = Rgb(0x1E2123),
                        ScaleRows = 13f, ScaleDepth = 1.2f, Sheen = 0.45f,
                    };
                case "rubyfish":
                    return new FishShape
                    {
                        Back = 0.14f, Belly = 0.125f, Width = 0.125f, BackPeak = 0.34f, Stalk = 0.4f, Snout = 0.7f,
                        Head = 0.29f, EyeAt = 0.13f, EyeHeight = 0.4f, EyeSize = 0.022f, MouthLength = 0.06f,
                        Tail = TailStyle.Rounded, TailSize = 0.19f, PectoralSize = 0.14f, PelvicAt = 0.36f, PelvicSize = 0.13f,
                        Fins = new[] { Dorsal(0.28f, 0.9f, 0.08f, 0.82f, 0.5f, 0.4f, 25, 0.6f), Anal(0.64f, 0.9f, 0.09f, 0.7f, 0.35f, 11) },
                        BackColor = Rgb(0x7D1218), SideColor = Rgb(0xD8303A), BellyColor = Rgb(0xF2875E), FinColor = Rgb(0xB8242E), IrisColor = Rgb(0xE05A3A),
                        ScaleRows = 15f, Sheen = 0.9f, SpotScale = 34f, Spots = 0.75f, PatternColor = Rgb(0x6FD6E8),
                    };
                case "elephantnose":
                    return new FishShape
                    {
                        Back = 0.105f, Belly = 0.1f, Width = 0.085f, BackPeak = 0.4f, BellyPeak = 0.44f, Stalk = 0.16f, Snout = 0.55f, Ridge = 0.1f,
                        Head = 0.2f, EyeAt = 0.075f, EyeHeight = 0.2f, EyeSize = 0.01f, MouthLength = 0.02f, Gape = 0.05f, Trunk = 0.075f,
                        TailSize = 0.15f, PectoralSize = 0.13f, PectoralAngle = -10f, PelvicAt = 0.4f, PelvicSize = 0.07f,
                        Fins = new[] { Dorsal(0.62f, 0.86f, 0.085f, 0.08f, 0.35f, 0.5f, 26, 0f), Anal(0.55f, 0.86f, 0.09f, 0.08f, 0.35f, 32) },
                        BackColor = Rgb(0x17151A), SideColor = Rgb(0x35303A), BellyColor = Rgb(0x4B4550), FinColor = Rgb(0x2A2630), IrisColor = Rgb(0x6A6470),
                        ScaleRows = 34f, ScaleDepth = 0.6f, Sheen = 0.55f, BarCount = 3.2f, Bars = 0.4f, PatternColor = Rgb(0xB9B2C0),
                    };
                case "mullet":
                    return new FishShape
                    {
                        Back = 0.085f, Belly = 0.095f, Width = 0.13f, BackPeak = 0.36f, Stalk = 0.42f, Snout = 0.52f, WidthSnout = 0.45f, Ridge = 0.05f,
                        Head = 0.24f, EyeAt = 0.08f, EyeHeight = 0.18f, EyeSize = 0.016f, MouthLength = 0.035f,
                        TailSize = 0.2f, PectoralSize = 0.12f, PectoralAngle = 15f, PelvicAt = 0.38f, PelvicSize = 0.09f,
                        Fins = new[]
                        {
                            Dorsal(0.45f, 0.55f, 0.075f, 0.2f, 0.7f, 0.15f, 4, 1f), Dorsal(0.71f, 0.82f, 0.075f, 0.15f, 0.55f, 0.3f, 9, 0f),
                            Anal(0.7f, 0.83f, 0.075f, 0.15f, 0.35f, 10),
                        },
                        BackColor = Rgb(0x42525A), SideColor = Rgb(0xB4C0C2), BellyColor = Rgb(0xF0F0EA), FinColor = Rgb(0x7C878A),
                        ScaleRows = 15f, Sheen = 0.9f, StripeCount = 7f, Stripes = 0.3f,
                    };
                case "zander":
                    return new FishShape
                    {
                        Back = 0.09f, Belly = 0.085f, Width = 0.115f, BackPeak = 0.36f, Stalk = 0.38f, Snout = 0.82f, WidthSnout = 0.7f, Nape = 0.06f,
                        Head = 0.29f, EyeAt = 0.11f, EyeHeight = 0.5f, EyeSize = 0.017f, MouthLength = 0.13f, MouthY = -0.002f, MouthSlope = 0.17f, Gape = 0.13f,
                        Tail = TailStyle.Notched, TailSize = 0.17f, PectoralSize = 0.11f, PelvicAt = 0.36f, PelvicSize = 0.1f,
                        Fins = new[]
                        {
                            Dorsal(0.31f, 0.58f, 0.085f, 0.35f, 0.5f, 0.25f, 14, 1f), Dorsal(0.62f, 0.87f, 0.075f, 0.12f, 0.5f, 0.35f, 21, 0f),
                            Anal(0.66f, 0.81f, 0.075f, 0.15f, 0.4f, 12),
                        },
                        BackColor = Rgb(0x44492F), SideColor = Rgb(0xA2A074), BellyColor = Rgb(0xEAE6D3), FinColor = Rgb(0x8C8659), IrisColor = Rgb(0xC9CDB0),
                        ScaleRows = 38f, ScaleDepth = 0.8f, BarCount = 8f, Bars = 0.55f, SpotScale = 26f, Spots = 0.3f,
                    };
                case "stripedbass":
                    return new FishShape
                    {
                        Back = 0.115f, Belly = 0.105f, Width = 0.13f, BackPeak = 0.38f, Stalk = 0.36f, Snout = 0.72f,
                        Head = 0.29f, EyeAt = 0.1f, EyeHeight = 0.42f, EyeSize = 0.016f, MouthLength = 0.1f, MouthSlope = 0.3f, Gape = 0.14f,
                        TailSize = 0.18f, PectoralSize = 0.12f, PelvicAt = 0.36f, PelvicSize = 0.1f,
                        Fins = new[]
                        {
                            Dorsal(0.36f, 0.58f, 0.08f, 0.35f, 0.5f, 0.2f, 9, 1f), Dorsal(0.62f, 0.82f, 0.08f, 0.12f, 0.6f, 0.3f, 13, 0f),
                            Anal(0.68f, 0.83f, 0.08f, 0.15f, 0.35f, 11),
                        },
                        BackColor = Rgb(0x33433D), SideColor = Rgb(0xBCC5BD), BellyColor = Rgb(0xF2F1EA), FinColor = Rgb(0x6D7770),
                        ScaleRows = 27f, Sheen = 0.85f, StripeCount = 9f, Stripes = 0.85f,
                    };
                case "culter":
                    return new FishShape
                    {
                        Back = 0.062f, Belly = 0.12f, Width = 0.085f, BackPeak = 0.45f, BellyPeak = 0.4f, Stalk = 0.4f, Snout = 0.75f, SnoutY = 0.03f, Nape = 0.1f,
                        Head = 0.22f, EyeAt = 0.075f, EyeHeight = 0.05f, EyeSize = 0.019f, MouthLength = 0.05f, MouthY = 0.004f, MouthSlope = 1.3f, Gape = 0.12f,
                        TailSize = 0.2f, PectoralSize = 0.14f, PectoralAngle = -45f, PelvicAt = 0.42f, PelvicSize = 0.09f,
                        Fins = new[] { Dorsal(0.52f, 0.61f, 0.095f, 0.12f, 0.6f, 0.3f, 8, 0f), Anal(0.64f, 0.9f, 0.08f, 0.08f, 0.3f, 25) },
                        BackColor = Rgb(0x51615F), SideColor = Rgb(0xCDD6D5), BellyColor = Rgb(0xF6F6F2), FinColor = Rgb(0x868F8E), IrisColor = Rgb(0xD9DCCB),
                        ScaleRows = 36f, ScaleDepth = 0.7f, Sheen = 1f, Gloss = 0.8f,
                    };
                case "bichir":
                    return new FishShape
                    {
                        Back = 0.055f, Belly = 0.055f, Width = 0.105f, BackPeak = 0.3f, BellyPeak = 0.34f, WidthPeak = 0.24f, Stalk = 0.62f, WidthStalk = 0.35f, Snout = 0.5f, WidthSnout = 0.5f, Ridge = 0f,
                        Head = 0.19f, GillLift = 0.004f, EyeAt = 0.05f, EyeHeight = 0.35f, EyeSize = 0.009f, MouthLength = 0.07f, MouthSlope = 0.12f,
                        Barbels = new[] { Whisker(0.012f, 25f, 0.018f, 0.0025f, new Vector3(0.35f, 0.1f, 1f)) },
                        Tail = TailStyle.Rounded, TailSize = 0.1f, PectoralSize = 0.085f, PectoralAngle = -15f, RoundPectoral = true, PelvicAt = 0.72f, PelvicSize = 0.05f,
                        Fins = Finlets(9, 0.36f, 0.97f, 0.045f),
                        BackColor = Rgb(0x33372A), SideColor = Rgb(0x7F805F), BellyColor = Rgb(0xD0CAA6), FinColor = Rgb(0x6A6A4C),
                        ScaleRows = 20f, ScaleDepth = 1.3f, Sheen = 0.6f, SpotScale = 22f, Spots = 0.7f, FinOpacity = 0.8f,
                    };
                case "clarias":
                    return new FishShape
                    {
                        Back = 0.07f, Belly = 0.075f, Width = 0.15f, BackPeak = 0.26f, BellyPeak = 0.36f, WidthPeak = 0.17f, Stalk = 0.42f, WidthStalk = 0.12f, Snout = 0.46f, WidthSnout = 0.36f, Ridge = 0f,
                        Head = 0.25f, GillLift = 0.005f, EyeAt = 0.07f, EyeHeight = 0.45f, EyeSize = 0.0075f, MouthLength = 0.05f, MouthY = -0.006f, MouthSlope = 0.05f, Gape = 0.16f,
                        Barbels = new[]
                        {
                            Whisker(0.015f, 40f, 0.1f, 0.0035f, new Vector3(0.7f, 0.45f, 0.35f)),
                            Whisker(0.03f, 5f, 0.19f, 0.0045f, new Vector3(1f, 0.05f, -0.25f)),
                            Whisker(0.035f, -45f, 0.13f, 0.0035f, new Vector3(0.65f, -0.7f, -0.2f)),
                            Whisker(0.03f, -70f, 0.09f, 0.003f, new Vector3(0.3f, -0.9f, -0.1f)),
                        },
                        Tail = TailStyle.Rounded, TailSize = 0.11f, PectoralSize = 0.09f, PectoralAngle = -40f, RoundPectoral = true, PelvicAt = 0.52f, PelvicSize = 0.06f,
                        Fins = new[] { Dorsal(0.32f, 0.97f, 0.055f, 0.3f, 0.5f, 0.7f, 66, 0f), Anal(0.55f, 0.97f, 0.045f, 0.3f, 0.7f, 50) },
                        BackColor = Rgb(0x25241E), SideColor = Rgb(0x5A574A), BellyColor = Rgb(0xC9C3B0), FinColor = Rgb(0x3E3B32), IrisColor = Rgb(0x9A8A5A),
                        ScaleRows = 0f, Sheen = 0.1f, Gloss = 0.88f, SpotScale = 11f, Spots = 0.55f, FinOpacity = 0.85f,
                    };
                case "grouper":
                    return new FishShape
                    {
                        Back = 0.135f, Belly = 0.125f, Width = 0.17f, BackPeak = 0.36f, BellyPeak = 0.36f, Stalk = 0.42f, Snout = 0.66f, WidthSnout = 0.55f,
                        Head = 0.36f, GillLift = 0.009f, EyeAt = 0.12f, EyeHeight = 0.55f, EyeSize = 0.016f, MouthLength = 0.14f, MouthY = -0.004f, MouthSlope = 0.32f, Gape = 0.2f,
                        Tail = TailStyle.Rounded, TailSize = 0.17f, PectoralSize = 0.15f, RoundPectoral = true, PelvicAt = 0.4f, PelvicSize = 0.11f,
                        Fins = new[] { Dorsal(0.32f, 0.9f, 0.085f, 0.8f, 0.55f, 0.6f, 26, 0.5f), Anal(0.7f, 0.88f, 0.085f, 0.55f, 0.5f, 11) },
                        BackColor = Rgb(0x2F3B27), SideColor = Rgb(0x71894A), BellyColor = Rgb(0xC2CC8E), FinColor = Rgb(0x4F6236), IrisColor = Rgb(0xD98A3A),
                        ScaleRows = 40f, ScaleDepth = 0.6f, Sheen = 0.35f, SpotScale = 30f, Spots = 0.95f, BarCount = 5f, Bars = 0.3f, FinOpacity = 0.85f,
                    };
                case "shark":
                    return new FishShape
                    {
                        Back = 0.085f, Belly = 0.075f, Width = 0.135f, BackPeak = 0.38f, BellyPeak = 0.36f, WidthPeak = 0.3f, Stalk = 0.24f, WidthStalk = 0.2f, Snout = 0.78f, WidthSnout = 0.62f, Ridge = 0.1f,
                        Head = 0.27f, GillLift = 0f, GillSlits = true, EyeAt = 0.1f, EyeHeight = 0.15f, EyeSize = 0.0095f, IrisColor = Rgb(0x5B6468),
                        MouthLength = 0.11f, MouthY = -0.022f, MouthSlope = 0.2f, Gape = 0.08f,
                        Tail = TailStyle.Shark, TailSize = 0.22f, PectoralSize = 0.2f, PectoralAngle = -35f, PelvicAt = 0.68f, PelvicSize = 0.06f,
                        Fins = new[]
                        {
                            Dorsal(0.38f, 0.52f, 0.12f, 0.3f, 0f, 0.05f, 0, 0f, 0.75f), Dorsal(0.82f, 0.88f, 0.03f, 0.3f, 0f, 0.1f, 0, 0f, 0.8f),
                            Anal(0.8f, 0.87f, 0.035f, 0.3f, 0.1f, 0),
                        },
                        BackColor = Rgb(0x434E58), SideColor = Rgb(0x7D8991), BellyColor = Rgb(0xECEEEC), FinColor = Rgb(0x58636C),
                        ScaleRows = 0f, Sheen = 0.05f, Gloss = 0.6f, FinOpacity = 1f,
                    };
                default:
                    return new FishShape
                    {
                        Fins = new[] { Dorsal(0.42f, 0.62f, 0.09f, 0.15f, 0.6f, 0.4f, 12, 0f), Anal(0.72f, 0.86f, 0.08f, 0.15f, 0.4f, 10) },
                        BackColor = Rgb(0x4A5250), SideColor = Rgb(0x9CA6A0), BellyColor = Rgb(0xE0E2D8), FinColor = Rgb(0x707873),
                    };
            }
        }

        static FinSpec Dorsal(float from, float to, float height, float crest, float front, float rear, int rays, float spiny, float sweep = 0.45f) =>
            new FinSpec { Top = true, From = from, To = to, Height = height, Crest = crest, Front = front, Rear = rear, Rays = rays, Spiny = spiny, Sweep = sweep };

        static FinSpec Anal(float from, float to, float height, float crest, float rear, int rays) =>
            new FinSpec { From = from, To = to, Height = height, Crest = crest, Front = 0.45f, Rear = rear, Rays = rays, Sweep = 0.6f };

        /// <summary>多鳍鱼背上一排独立的小鳍，外加一片臀鳍。</summary>
        static FinSpec[] Finlets(int count, float from, float to, float height)
        {
            var fins = new FinSpec[count + 1];
            float step = (to - from) / count;
            for (int i = 0; i < count; i++)
            {
                float start = from + i * step;
                fins[i] = Dorsal(start, start + step * 0.85f, height, 0.15f, 0.7f, 0.15f, 4, 0.25f, 0.8f);
            }
            fins[count] = Anal(0.84f, 0.94f, height, 0.3f, 0.4f, 9);
            return fins;
        }

        static Barbel Whisker(float at, float angle, float length, float thickness, Vector3 direction) =>
            new Barbel { At = at, Angle = angle, Length = length, Thickness = thickness, Direction = direction.normalized };

        static Color Rgb(int hex) =>
            new Color(((hex >> 16) & 255) / 255f, ((hex >> 8) & 255) / 255f, (hex & 255) / 255f);
    }
}
