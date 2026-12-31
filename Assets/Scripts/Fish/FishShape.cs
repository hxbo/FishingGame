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
                // ---- 幽谷岩洞专属鱼种外形 ----
                case "blindfish":
                    return new FishShape
                    {
                        Back = 0.135f, Belly = 0.135f, Width = 0.115f, BackPeak = 0.36f, BellyPeak = 0.42f, Stalk = 0.34f, Snout = 0.56f,
                        Head = 0.26f, EyeAt = 0.09f, EyeHeight = 0.25f, EyeSize = 0.008f, MouthLength = 0.04f,
                        Tail = TailStyle.Forked, TailSize = 0.22f, PectoralSize = 0.15f, PelvicAt = 0.42f, PelvicSize = 0.11f,
                        Fins = new[] { Dorsal(0.42f, 0.62f, 0.11f, 0.2f, 0.65f, 0.45f, 12, 0f), Anal(0.64f, 0.88f, 0.095f, 0.15f, 0.4f, 18) },
                        BackColor = Rgb(0xD8A7A8), SideColor = Rgb(0xF0D2D0), BellyColor = Rgb(0xFAF0EE), FinColor = Rgb(0xE8BFC2), IrisColor = Rgb(0xD6A8AA),
                        ScaleRows = 26f, ScaleDepth = 0.45f, Sheen = 0.85f, Gloss = 0.9f, FinOpacity = 0.45f,
                    };
                case "caveloach":
                    return new FishShape
                    {
                        Back = 0.125f, Belly = 0.105f, Width = 0.135f, BackPeak = 0.34f, Stalk = 0.36f, Snout = 0.72f, Nape = 0.10f,
                        Head = 0.28f, EyeAt = 0.11f, EyeHeight = 0.36f, EyeSize = 0.015f, MouthLength = 0.05f, MouthY = -0.008f, MouthSlope = 0.35f,
                        Barbels = new[]
                        {
                            Whisker(0.025f, -20f, 0.045f, 0.0024f, new Vector3(0.75f, -0.55f, 0.2f)),
                            Whisker(0.045f, -15f, 0.065f, 0.0028f, new Vector3(0.85f, -0.5f, -0.3f)),
                        },
                        Tail = TailStyle.Forked, TailSize = 0.21f, PectoralSize = 0.15f, PelvicAt = 0.44f, PelvicSize = 0.10f,
                        Fins = new[] { Dorsal(0.40f, 0.60f, 0.115f, 0.16f, 0.65f, 0.45f, 13, 0.15f), Anal(0.72f, 0.86f, 0.085f, 0.15f, 0.4f, 8) },
                        BackColor = Rgb(0x52461D), SideColor = Rgb(0xDCB24C), BellyColor = Rgb(0xF6E8BE), FinColor = Rgb(0xC98D32), IrisColor = Rgb(0xF2C84B),
                        ScaleRows = 22f, ScaleDepth = 0.9f, Sheen = 0.95f, Gloss = 0.82f, StripeCount = 5f, Stripes = 0.35f, PatternColor = Rgb(0xFFF0A6),
                    };
                case "crystalcat":
                    return new FishShape
                    {
                        Back = 0.09f, Belly = 0.095f, Width = 0.16f, BackPeak = 0.28f, BellyPeak = 0.36f, WidthPeak = 0.20f, Stalk = 0.38f, WidthStalk = 0.15f, Snout = 0.50f, Ridge = 0.05f,
                        Head = 0.27f, GillLift = 0.006f, EyeAt = 0.085f, EyeHeight = 0.42f, EyeSize = 0.013f, MouthLength = 0.06f, MouthY = -0.006f, Gape = 0.16f,
                        Barbels = new[]
                        {
                            Whisker(0.02f, 25f, 0.12f, 0.0032f, new Vector3(0.8f, 0.35f, 0.3f)),
                            Whisker(0.035f, 0f, 0.21f, 0.0042f, new Vector3(1f, 0.02f, -0.25f)),
                            Whisker(0.038f, -50f, 0.13f, 0.0032f, new Vector3(0.6f, -0.75f, -0.15f)),
                        },
                        Tail = TailStyle.Notched, TailSize = 0.16f, PectoralSize = 0.14f, PectoralAngle = -38f, RoundPectoral = true, PelvicAt = 0.48f, PelvicSize = 0.08f,
                        Fins = new[] { Dorsal(0.32f, 0.52f, 0.105f, 0.22f, 0.65f, 0.35f, 10, 0.3f), Dorsal(0.68f, 0.88f, 0.045f, 0.5f, 0.4f, 0.5f, 0, 0f), Anal(0.62f, 0.88f, 0.075f, 0.2f, 0.45f, 18) },
                        BackColor = Rgb(0x132238), SideColor = Rgb(0x285B7E), BellyColor = Rgb(0x9BC7D8), FinColor = Rgb(0x1F4464), IrisColor = Rgb(0x5EE8FF),
                        ScaleRows = 0f, Sheen = 0.75f, Gloss = 0.9f, SpotScale = 24f, Spots = 0.88f, PatternColor = Rgb(0x74F2FF), FinOpacity = 0.78f,
                    };
                case "glowtrout":
                    return new FishShape
                    {
                        Back = 0.105f, Belly = 0.095f, Width = 0.125f, BackPeak = 0.38f, Stalk = 0.38f, Snout = 0.76f,
                        Head = 0.26f, EyeAt = 0.095f, EyeHeight = 0.34f, EyeSize = 0.017f, MouthLength = 0.095f, MouthSlope = 0.24f, Gape = 0.14f,
                        Tail = TailStyle.Notched, TailSize = 0.18f, PectoralSize = 0.125f, PelvicAt = 0.46f, PelvicSize = 0.095f,
                        Fins = new[]
                        {
                            Dorsal(0.42f, 0.57f, 0.095f, 0.18f, 0.65f, 0.4f, 13, 0f),
                            Dorsal(0.76f, 0.84f, 0.038f, 0.5f, 0.4f, 0.4f, 0, 0f),
                            Anal(0.70f, 0.82f, 0.08f, 0.18f, 0.4f, 11),
                        },
                        BackColor = Rgb(0x163842), SideColor = Rgb(0x4CB3C2), BellyColor = Rgb(0xD8F0F2), FinColor = Rgb(0x2E7488), IrisColor = Rgb(0x88F4FF),
                        ScaleRows = 34f, ScaleDepth = 0.7f, Sheen = 0.95f, Gloss = 0.86f, SpotScale = 30f, Spots = 0.8f, StripeCount = 3f, Stripes = 0.35f, PatternColor = Rgb(0xB46EFF),
                    };
                case "abyssaleel":
                    return new FishShape
                    {
                        Back = 0.058f, Belly = 0.056f, Width = 0.095f, BackPeak = 0.26f, BellyPeak = 0.32f, WidthPeak = 0.22f, Stalk = 0.52f, WidthStalk = 0.28f, Snout = 0.62f, WidthSnout = 0.52f, Ridge = 0.08f,
                        Head = 0.20f, GillLift = 0.005f, EyeAt = 0.058f, EyeHeight = 0.36f, EyeSize = 0.011f, MouthLength = 0.085f, MouthSlope = 0.16f, Gape = 0.18f,
                        Barbels = new[]
                        {
                            Whisker(0.015f, 20f, 0.055f, 0.0028f, new Vector3(0.55f, 0.15f, 0.85f)),
                            Whisker(0.03f, -20f, 0.075f, 0.003f, new Vector3(0.75f, -0.35f, -0.45f)),
                        },
                        Tail = TailStyle.Rounded, TailSize = 0.12f, PectoralSize = 0.09f, PectoralAngle = -20f, RoundPectoral = true, PelvicAt = 0.68f, PelvicSize = 0.05f,
                        Fins = new[] { Dorsal(0.24f, 0.97f, 0.068f, 0.32f, 0.55f, 0.7f, 72, 0.12f), Anal(0.48f, 0.97f, 0.052f, 0.3f, 0.65f, 54) },
                        BackColor = Rgb(0x1C142B), SideColor = Rgb(0x4E3272), BellyColor = Rgb(0xB89ED4), FinColor = Rgb(0x8C2C54), IrisColor = Rgb(0xFFAA33),
                        ScaleRows = 0f, Sheen = 0.72f, Gloss = 0.92f, SpotScale = 18f, Spots = 0.65f, PatternColor = Rgb(0xE85A98), FinOpacity = 0.84f,
                    };
                // ---- 新增湖畔与岩洞鱼种外形 ----
                case "grasscarp":
                    return new FishShape
                    {
                        Back = 0.095f, Belly = 0.092f, Width = 0.145f, BackPeak = 0.38f, Stalk = 0.42f, Snout = 0.58f, WidthSnout = 0.52f,
                        Head = 0.23f, EyeAt = 0.09f, EyeHeight = 0.15f, EyeSize = 0.013f, MouthLength = 0.048f, MouthSlope = 0.25f,
                        Tail = TailStyle.Forked, TailSize = 0.20f, PectoralSize = 0.13f, PelvicAt = 0.47f, PelvicSize = 0.10f,
                        Fins = new[] { Dorsal(0.44f, 0.56f, 0.10f, 0.14f, 0.6f, 0.4f, 10, 0f), Anal(0.75f, 0.86f, 0.085f, 0.15f, 0.4f, 9) },
                        BackColor = Rgb(0x3D4A28), SideColor = Rgb(0xA6A668), BellyColor = Rgb(0xEAE7CF), FinColor = Rgb(0x6E6F49),
                        ScaleRows = 11f, ScaleDepth = 1.35f, Sheen = 0.68f,
                    };
                case "bream":
                    return new FishShape
                    {
                        Back = 0.185f, Belly = 0.175f, Width = 0.095f, BackPeak = 0.44f, BellyPeak = 0.46f, Stalk = 0.28f, Snout = 0.62f, Ridge = 0.14f,
                        Head = 0.20f, EyeAt = 0.08f, EyeHeight = 0.12f, EyeSize = 0.017f, MouthLength = 0.036f, MouthSlope = 0.4f,
                        Tail = TailStyle.Forked, TailSize = 0.21f, PectoralSize = 0.13f, PelvicAt = 0.40f, PelvicSize = 0.11f,
                        Fins = new[] { Dorsal(0.44f, 0.57f, 0.115f, 0.12f, 0.65f, 0.35f, 10, 0.1f), Anal(0.62f, 0.88f, 0.095f, 0.10f, 0.35f, 26) },
                        BackColor = Rgb(0x37434B), SideColor = Rgb(0xB4C0C8), BellyColor = Rgb(0xF0F3F5), FinColor = Rgb(0x525E66),
                        ScaleRows = 18f, ScaleDepth = 0.9f, Sheen = 0.92f, Gloss = 0.78f,
                    };
                case "koi":
                    return new FishShape
                    {
                        Back = 0.125f, Belly = 0.115f, Width = 0.155f, BackPeak = 0.36f, Stalk = 0.36f, Snout = 0.62f,
                        Head = 0.24f, EyeAt = 0.095f, EyeHeight = 0.24f, EyeSize = 0.015f, MouthLength = 0.045f, MouthY = -0.008f,
                        Barbels = new[]
                        {
                            Whisker(0.028f, -24f, 0.035f, 0.0024f, new Vector3(0.7f, -0.8f, 0.0f)),
                            Whisker(0.044f, -18f, 0.055f, 0.0028f, new Vector3(0.75f, -0.65f, -0.35f)),
                        },
                        Tail = TailStyle.Forked, TailSize = 0.22f, PectoralSize = 0.165f, RoundPectoral = true, PelvicAt = 0.44f, PelvicSize = 0.12f,
                        Fins = new[] { Dorsal(0.38f, 0.82f, 0.105f, 0.12f, 0.55f, 0.48f, 20, 0f), Anal(0.76f, 0.87f, 0.095f, 0.15f, 0.45f, 7) },
                        BackColor = Rgb(0xE83B1E), SideColor = Rgb(0xF6F2E8), BellyColor = Rgb(0xFFFDF8), FinColor = Rgb(0xF5B542), IrisColor = Rgb(0xF5B030),
                        ScaleRows = 12f, ScaleDepth = 1.15f, Sheen = 0.95f, Gloss = 0.88f, SpotScale = 10f, Spots = 0.85f, PatternColor = Rgb(0xE6341C),
                    };
                case "mandarinfish":
                    return new FishShape
                    {
                        Back = 0.165f, Belly = 0.135f, Width = 0.125f, BackPeak = 0.38f, BellyPeak = 0.42f, Stalk = 0.34f, Snout = 0.82f, Nape = 0.14f,
                        Head = 0.35f, GillLift = 0.010f, EyeAt = 0.13f, EyeHeight = 0.52f, EyeSize = 0.018f, MouthLength = 0.145f, MouthSlope = 0.42f, Gape = 0.20f,
                        Tail = TailStyle.Rounded, TailSize = 0.18f, PectoralSize = 0.145f, RoundPectoral = true, PelvicAt = 0.38f, PelvicSize = 0.12f,
                        Fins = new[] { Dorsal(0.30f, 0.88f, 0.105f, 0.72f, 0.55f, 0.5f, 24, 0.75f), Anal(0.68f, 0.87f, 0.095f, 0.55f, 0.45f, 11) },
                        BackColor = Rgb(0x4E5322), SideColor = Rgb(0xC8B452), BellyColor = Rgb(0xECE5C2), FinColor = Rgb(0x9E8C3B), IrisColor = Rgb(0xE07A28),
                        ScaleRows = 42f, ScaleDepth = 0.55f, Sheen = 0.55f, SpotScale = 15f, Spots = 0.92f, BarCount = 5f, Bars = 0.45f, PatternColor = Rgb(0x2D3014),
                    };
                case "rainbowtrout":
                    return new FishShape
                    {
                        Back = 0.105f, Belly = 0.095f, Width = 0.125f, BackPeak = 0.38f, Stalk = 0.38f, Snout = 0.74f,
                        Head = 0.25f, EyeAt = 0.095f, EyeHeight = 0.32f, EyeSize = 0.016f, MouthLength = 0.09f, MouthSlope = 0.22f, Gape = 0.13f,
                        Tail = TailStyle.Notched, TailSize = 0.185f, PectoralSize = 0.125f, PelvicAt = 0.47f, PelvicSize = 0.095f,
                        Fins = new[]
                        {
                            Dorsal(0.42f, 0.57f, 0.095f, 0.18f, 0.65f, 0.4f, 13, 0f),
                            Dorsal(0.77f, 0.84f, 0.036f, 0.5f, 0.4f, 0.4f, 0, 0f),
                            Anal(0.71f, 0.83f, 0.08f, 0.18f, 0.4f, 11),
                        },
                        BackColor = Rgb(0x2D5748), SideColor = Rgb(0xD98298), BellyColor = Rgb(0xF0F2EE), FinColor = Rgb(0x70847C), IrisColor = Rgb(0xE8D89E),
                        ScaleRows = 34f, ScaleDepth = 0.7f, Sheen = 0.96f, Gloss = 0.85f, SpotScale = 36f, Spots = 0.75f, PatternColor = Rgb(0x202A24),
                    };
                case "sturgeon":
                    return new FishShape
                    {
                        Back = 0.082f, Belly = 0.068f, Width = 0.135f, BackPeak = 0.36f, BellyPeak = 0.38f, WidthPeak = 0.28f, Stalk = 0.22f, WidthStalk = 0.18f, Snout = 0.92f, WidthSnout = 0.72f, Ridge = 0.15f,
                        Head = 0.28f, GillLift = 0.004f, EyeAt = 0.12f, EyeHeight = 0.25f, EyeSize = 0.0085f, MouthLength = 0.06f, MouthY = -0.025f, Gape = 0.07f,
                        Barbels = new[]
                        {
                            Whisker(0.055f, -72f, 0.042f, 0.0024f, new Vector3(0.25f, -0.95f, 0.1f)),
                            Whisker(0.072f, -68f, 0.038f, 0.0022f, new Vector3(0.55f, -0.82f, 0.0f)),
                        },
                        Tail = TailStyle.Shark, TailSize = 0.21f, PectoralSize = 0.165f, PectoralAngle = -38f, PelvicAt = 0.64f, PelvicSize = 0.075f,
                        Fins = new[] { Dorsal(0.72f, 0.84f, 0.075f, 0.22f, 0.55f, 0.3f, 22, 0.2f), Anal(0.76f, 0.86f, 0.065f, 0.2f, 0.35f, 16) },
                        BackColor = Rgb(0x2B3740), SideColor = Rgb(0x6E7E88), BellyColor = Rgb(0xE8E6DC), FinColor = Rgb(0x45545E), IrisColor = Rgb(0xC2B47A),
                        ScaleRows = 8f, ScaleDepth = 1.4f, Sheen = 0.55f, Gloss = 0.72f, StripeCount = 4f, Stripes = 0.45f, PatternColor = Rgb(0xC6CCD0), FinOpacity = 0.92f,
                    };
                case "ghostfish":
                    return new FishShape
                    {
                        Back = 0.115f, Belly = 0.105f, Width = 0.085f, BackPeak = 0.38f, Stalk = 0.32f, Snout = 0.65f,
                        Head = 0.24f, EyeAt = 0.09f, EyeHeight = 0.28f, EyeSize = 0.020f, MouthLength = 0.045f,
                        Tail = TailStyle.Forked, TailSize = 0.23f, PectoralSize = 0.16f, PelvicAt = 0.42f, PelvicSize = 0.11f,
                        Fins = new[] { Dorsal(0.40f, 0.66f, 0.125f, 0.22f, 0.65f, 0.45f, 14, 0f), Anal(0.62f, 0.88f, 0.10f, 0.18f, 0.45f, 18) },
                        BackColor = Rgb(0x74C8E8), SideColor = Rgb(0xD2F4FF), BellyColor = Rgb(0xF4FCFF), FinColor = Rgb(0x9CE2F8), IrisColor = Rgb(0x50E4FF),
                        ScaleRows = 28f, ScaleDepth = 0.35f, Sheen = 1.0f, Gloss = 0.96f, FinOpacity = 0.38f,
                    };
                case "ambercarp":
                    return new FishShape
                    {
                        Back = 0.135f, Belly = 0.120f, Width = 0.155f, BackPeak = 0.35f, Stalk = 0.36f, Snout = 0.60f,
                        Head = 0.25f, EyeAt = 0.095f, EyeHeight = 0.25f, EyeSize = 0.015f, MouthLength = 0.048f, MouthY = -0.008f,
                        Barbels = new[]
                        {
                            Whisker(0.028f, -22f, 0.042f, 0.0026f, new Vector3(0.75f, -0.75f, 0.05f)),
                            Whisker(0.046f, -16f, 0.068f, 0.0030f, new Vector3(0.85f, -0.55f, -0.35f)),
                        },
                        Tail = TailStyle.Forked, TailSize = 0.21f, PectoralSize = 0.155f, PelvicAt = 0.44f, PelvicSize = 0.11f,
                        Fins = new[] { Dorsal(0.37f, 0.84f, 0.105f, 0.12f, 0.55f, 0.48f, 22, 0.08f), Anal(0.76f, 0.87f, 0.09f, 0.15f, 0.45f, 8) },
                        BackColor = Rgb(0x8C3D0C), SideColor = Rgb(0xF0A632), BellyColor = Rgb(0xFCE4A8), FinColor = Rgb(0xD8561A), IrisColor = Rgb(0xFFD85E),
                        ScaleRows = 12f, ScaleDepth = 1.3f, Sheen = 0.96f, Gloss = 0.88f, SpotScale = 18f, Spots = 0.45f, PatternColor = Rgb(0xFFF09A),
                    };
                case "jadeperch":
                    return new FishShape
                    {
                        Back = 0.150f, Belly = 0.130f, Width = 0.145f, BackPeak = 0.37f, Stalk = 0.38f, Snout = 0.72f,
                        Head = 0.31f, GillLift = 0.008f, EyeAt = 0.115f, EyeHeight = 0.46f, EyeSize = 0.017f, MouthLength = 0.115f, MouthSlope = 0.32f, Gape = 0.16f,
                        Tail = TailStyle.Notched, TailSize = 0.18f, PectoralSize = 0.14f, PelvicAt = 0.38f, PelvicSize = 0.11f,
                        Fins = new[]
                        {
                            Dorsal(0.32f, 0.58f, 0.095f, 0.42f, 0.52f, 0.22f, 11, 0.85f),
                            Dorsal(0.60f, 0.84f, 0.09f, 0.22f, 0.58f, 0.35f, 15, 0f),
                            Anal(0.68f, 0.84f, 0.085f, 0.22f, 0.4f, 11),
                        },
                        BackColor = Rgb(0x0E4638), SideColor = Rgb(0x2DB68A), BellyColor = Rgb(0xB8F0D8), FinColor = Rgb(0x187A62), IrisColor = Rgb(0x70FFE2),
                        ScaleRows = 24f, ScaleDepth = 0.95f, Sheen = 0.88f, Gloss = 0.84f, SpotScale = 26f, Spots = 0.78f, PatternColor = Rgb(0x7CFFEE),
                    };
                case "phantomsalmon":
                    return new FishShape
                    {
                        Back = 0.110f, Belly = 0.100f, Width = 0.132f, BackPeak = 0.38f, Stalk = 0.36f, Snout = 0.80f,
                        Head = 0.27f, EyeAt = 0.10f, EyeHeight = 0.35f, EyeSize = 0.016f, MouthLength = 0.11f, MouthSlope = 0.26f, Gape = 0.16f,
                        Tail = TailStyle.Forked, TailSize = 0.20f, PectoralSize = 0.135f, PelvicAt = 0.47f, PelvicSize = 0.10f,
                        Fins = new[]
                        {
                            Dorsal(0.41f, 0.58f, 0.105f, 0.20f, 0.65f, 0.4f, 14, 0f),
                            Dorsal(0.76f, 0.84f, 0.040f, 0.5f, 0.4f, 0.4f, 0, 0f),
                            Anal(0.70f, 0.84f, 0.085f, 0.2f, 0.4f, 13),
                        },
                        BackColor = Rgb(0x141536), SideColor = Rgb(0x3B3E88), BellyColor = Rgb(0x9FA6DC), FinColor = Rgb(0xC92D58), IrisColor = Rgb(0xFF72C6),
                        ScaleRows = 32f, ScaleDepth = 0.75f, Sheen = 0.95f, Gloss = 0.90f, SpotScale = 28f, Spots = 0.92f, PatternColor = Rgb(0x88ECFF),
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
