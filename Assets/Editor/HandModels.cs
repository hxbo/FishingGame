using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace Fishing.EditorTools
{
    /// <summary>
    /// 生成戴半指钓鱼手套的双手和衣袖，带骨骼权重。
    /// 手掌和指骨按真人比例搭建，再让手指自动合拢到握把或摇把上，得到握紧的静止姿势。
    /// 手套和五根裸指各自提取成独立曲面，手指活动时不会互相粘连。
    /// 由 SceneBuilder 烘焙成资源；缝线、布纹、指纹和指甲由 Hand.shader 逐像素绘制。
    /// </summary>
    public static class HandModels
    {
        const float GloveCell = 0.0017f;
        const float SkinCell = 0.0012f;
        /// <summary>手套布料厚度。</summary>
        const float Cloth = 0.0012f;
        /// <summary>软木握把半径，与 SceneBuilder.BuildRod 一致。</summary>
        const float GripRadius = 0.016f;
        /// <summary>摇把握球半径，与 SceneBuilder.BuildReel 一致。</summary>
        const float KnobRadius = 0.012f;
        /// <summary>轮脚在竿身上的位置，从中指和无名指之间穿过。</summary>
        const float ReelFoot = 0.1f;

        public const int PalmBone = 0, CuffBone = 16, BoneCount = 17;

        /// <summary>烘焙结果。骨骼静止时都没有旋转，位置在手部坐标中。</summary>
        public sealed class Baked
        {
            public Mesh Mesh;
            /// <summary>0 手掌，1–15 从拇指到小指每指三节，16 腕口。</summary>
            public Vector3[] Joints;
            public Vector3[] Axes;
            public Vector3 ArmDirection;
            public Vector3 SleeveAnchor;
        }

        /// <summary>手掌坐标系：X 朝拇指一侧，Y 朝手背，Z 朝指尖，原点在手腕。</summary>
        struct Frame
        {
            public Vector3 Origin, X, Y, Z;
            public Vector3 At(float x, float y, float z) => Origin + X * x + Y * y + Z * z;
            public Vector3 At(Vector3 p) => At(p.x, p.y, p.z);

            public Vector3 Local(Vector3 p)
            {
                p -= Origin;
                return new Vector3(Vector3.Dot(p, X), Vector3.Dot(p, Y), Vector3.Dot(p, Z));
            }
        }

        struct Capsule
        {
            public Vector3 A, B;
            public float Ra, Rb;

            public Capsule(Vector3 a, Vector3 b, float ra, float rb)
            {
                A = a;
                B = b;
                Ra = ra;
                Rb = rb;
            }

            public float Distance(Vector3 p)
            {
                Vector3 ab = B - A, ap = p - A;
                float t = Mathf.Clamp01(Vector3.Dot(ap, ab) / Mathf.Max(ab.sqrMagnitude, 1e-10f));
                return (ap - ab * t).magnitude - Mathf.Lerp(Ra, Rb, t);
            }
        }

        // ---- 手指 ----

        /// <summary>三节指骨。沿手指的位置用 0（根部）到 3（指尖）表示，整数处是关节。</summary>
        sealed class Finger
        {
            public readonly Vector3[] P = new Vector3[4];
            /// <summary>每节的弯曲轴和指背方向。</summary>
            public readonly Vector3[] Axis = new Vector3[3];
            public readonly Vector3[] Up = new Vector3[3];
            public float Radius;
            /// <summary>手套指口的位置。</summary>
            public float Cut;

            public Vector3 Direction(int segment) => (P[segment + 1] - P[segment]).normalized;

            public Vector3 Point(float along)
            {
                int i = Mathf.Clamp((int)along, 0, 2);
                return Vector3.LerpUnclamped(P[i], P[i + 1], along - i);
            }

            /// <summary>各处的粗细。c 为朝向指背的程度，1 指背，-1 指腹。</summary>
            float Thickness(float s, float c)
            {
                float r = Curve(Girth, s);
                float square = c * c;
                if (c > 0f)
                {
                    // 指背：关节处隆起，两节之间和指甲处较平。
                    r += square * (0.06f * Bell(s - 1f, 0.17f) + 0.04f * Bell(s - 2f, 0.15f) - 0.04f * Bell(s - 1.5f, 0.2f) - 0.09f * Mathf.SmoothStep(0f, 1f, (s - 2.35f) / 0.4f));
                }
                else
                {
                    // 指腹：每节一个肉垫，关节处是褶痕。
                    r += square * (0.06f * Bell(s - 0.5f, 0.25f) + 0.07f * Bell(s - 1.5f, 0.22f) + 0.1f * Bell(s - 2.6f, 0.26f)
                        - 0.07f * Bell(s - 1f, 0.07f) - 0.06f * Bell(s - 2f, 0.07f));
                }
                return r * Radius;
            }

            public float Skin(Vector3 p) => Distance(p, 0, 3, 0f, 0.0028f, out _, out _);

            /// <summary>手套的指套，在指口处平切并有一圈略厚的包边。</summary>
            public float Tube(Vector3 p)
            {
                float edge = PastCut(p);
                float hem = Mathf.SmoothStep(0f, 1f, (edge + 0.0052f) / 0.0009f) * 0.0008f;
                float d = Distance(p, 0, (int)Cut + 1, Cloth + hem, 0.0045f, out _, out _);
                return -Blend(-d, -edge, 0.0014f);
            }

            /// <summary>越过指口平面多远，负值在手套里。</summary>
            public float PastCut(Vector3 p) => Vector3.Dot(p - Point(Cut), Direction((int)Cut));

            public float Distance(Vector3 p, int from, int to, float extra, float blend, out float along, out float dorsal)
            {
                float result = float.MaxValue, nearest = float.MaxValue;
                along = dorsal = 0f;
                for (int i = from; i < to; i++)
                {
                    Vector3 ab = P[i + 1] - P[i], ap = p - P[i];
                    float t = Mathf.Clamp01(Vector3.Dot(ap, ab) / ab.sqrMagnitude);
                    Vector3 radial = ap - ab * t;
                    float length = radial.magnitude;
                    float c = length > 1e-6f ? Vector3.Dot(radial, Up[i]) / length : 0f;
                    float d = length - Thickness(i + t, c) - extra;
                    if (d < nearest)
                    {
                        nearest = d;
                        along = i + t;
                        dorsal = c;
                    }
                    result = i == from ? d : Blend(result, d, blend);
                }
                return result;
            }

            static readonly Vector2[] Girth =
            {
                new Vector2(0f, 1.06f), new Vector2(0.5f, 0.98f), new Vector2(0.82f, 0.96f), new Vector2(1f, 1f), new Vector2(1.2f, 0.94f),
                new Vector2(1.5f, 0.89f), new Vector2(1.8f, 0.88f), new Vector2(2f, 0.91f), new Vector2(2.2f, 0.87f), new Vector2(2.6f, 0.84f), new Vector2(3f, 0.7f),
            };
        }

        /// <summary>按弯曲角度摆出一根手指。</summary>
        static void Bend(Finger finger, Vector3 root, Vector3 forward, Vector3 axis, float[] lengths, float a, float b, float c)
        {
            float total = 0f;
            finger.P[0] = root;
            for (int i = 0; i < 3; i++)
            {
                total += i == 0 ? a : i == 1 ? b : c;
                Vector3 d = Quaternion.AngleAxis(total, axis) * forward;
                finger.P[i + 1] = finger.P[i] + d * lengths[i];
                finger.Axis[i] = axis;
                finger.Up[i] = Vector3.Cross(d, axis);
            }
        }

        /// <summary>掌指关节位置、三节长度、粗细，均为手掌坐标（米），顺序为食指到小指。</summary>
        static readonly Vector3[] Knuckles =
        {
            new Vector3(0.0265f, 0.0030f, 0.088f), new Vector3(0.0055f, 0.0060f, 0.090f),
            new Vector3(-0.0150f, 0.0035f, 0.084f), new Vector3(-0.0325f, -0.0015f, 0.074f),
        };
        static readonly float[][] Phalanges =
        {
            new[] { 0.042f, 0.025f, 0.0175f }, new[] { 0.046f, 0.029f, 0.0180f },
            new[] { 0.042f, 0.027f, 0.0180f }, new[] { 0.033f, 0.020f, 0.0160f },
        };
        static readonly float[] Radii = { 0.0093f, 0.0095f, 0.0089f, 0.0079f };
        static readonly Vector3 ThumbRoot = new Vector3(0.021f, -0.010f, 0.020f);
        static readonly float[] ThumbBones = { 0.044f, 0.032f, 0.0215f };
        const float ThumbRadius = 0.0112f;

        /// <summary>手指在掌面内偏转后的朝向。正值偏向小指一侧。</summary>
        static Vector3 Aim(Frame palm, float deviation) => Quaternion.AngleAxis(deviation, Vector3.Cross(palm.X, palm.Z)) * palm.Z;

        // ---- 两只手的姿势 ----

        /// <summary>
        /// 右手握竿，坐标与鱼竿一致：+Z 为竿身。竿从掌根斜穿到食指根部，拇指搭在上方，
        /// 四指依次合拢到贴住握把，再沿竿身平移，让轮脚正好从中指和无名指之间穿过。
        /// </summary>
        public static Baked Right()
        {
            // 掌骨与竿身的夹角，以及手掌贴在竿身的哪一侧（0 度为右侧，90 度为上方）。
            const float slant = 40f * Mathf.Deg2Rad, around = 8f * Mathf.Deg2Rad;
            var outward = new Vector3(Mathf.Cos(around), Mathf.Sin(around), 0f);
            var wrap = new Vector3(Mathf.Sin(around), -Mathf.Cos(around), 0f);
            var palm = new Frame
            {
                X = Vector3.forward * Mathf.Sin(slant) - wrap * Mathf.Cos(slant),
                Y = outward,
                Z = Vector3.forward * Mathf.Cos(slant) + wrap * Mathf.Sin(slant),
            };
            // 握把中心到掌骨平面的距离，再让它从食指根部前方经过。
            Vector3 contact = palm.X * Knuckles[0].x + palm.Z * (Knuckles[0].z + 0.006f);
            palm.Origin = outward * 0.0285f - contact;
            palm.Origin.z = 0f;

            float[] deviation = { 9f, 14f, 23f, 25f };
            float[] looseness = { 0.0004f, 0f, 0f, 0.0002f };
            var fingers = new Finger[5];
            for (int i = 0; i < 4; i++)
            {
                var finger = new Finger { Radius = Radii[i], Cut = 0.62f };
                Vector3 forward = Aim(palm, deviation[i]);
                WrapAroundGrip(finger, palm.At(Knuckles[i]), forward, Vector3.Cross(forward, -palm.Y), Phalanges[i], looseness[i]);
                fingers[i + 1] = finger;
            }

            float shift = ReelFoot - 0.5f * (UnderGrip(fingers[2]) + UnderGrip(fingers[3]));
            palm.Origin.z += shift;
            for (int i = 1; i < 5; i++)
                for (int j = 0; j < 4; j++) fingers[i].P[j].z += shift;

            // 拇指沿竿身上方向前伸，指腹压住握把。
            Vector3 root = palm.At(ThumbRoot);
            fingers[0] = Thumb(root,
                Around(66f, GripRadius + 0.0165f, root.z + 0.036f),
                Around(88f, GripRadius + 0.0118f, root.z + 0.067f),
                Around(101f, GripRadius + 0.0088f, root.z + 0.092f),
                p => new Vector3(-p.x, -p.y, 0f));

            return Bake("Right Hand", palm, fingers, p => new Vector2(p.x, p.y).magnitude - GripRadius);
        }

        /// <summary>
        /// 左手捏住摇把握球，原点为握球中心，+Z 指向指尖，掌心朝 +X。
        /// 拇指、食指和中指三点捏住，无名指和小指松松地收着。
        /// </summary>
        public static Baked Left()
        {
            Vector3 z = new Vector3(0.16f, -0.05f, 1f).normalized;
            Vector3 y = Vector3.ProjectOnPlane(new Vector3(-0.94f, 0.34f, 0f), z).normalized;
            var palm = new Frame { X = Vector3.Cross(y, z), Y = y, Z = z };
            if (palm.X.y < 0f) palm.X = -palm.X;
            palm.Origin = new Vector3(-0.036f, 0.016f, -0.034f) - (palm.X * Knuckles[0].x + y * Knuckles[0].y + z * Knuckles[0].z);

            float reach = KnobRadius + 0.0072f;
            var fingers = new Finger[5];
            fingers[1] = Pinch(palm, 0, new Vector3(-0.24f, 0.30f, 0.92f).normalized * reach);
            fingers[2] = Pinch(palm, 1, new Vector3(-0.38f, -0.62f, 0.68f).normalized * reach);
            for (int i = 2; i < 4; i++)
            {
                var finger = new Finger { Radius = Radii[i], Cut = 0.62f };
                Vector3 forward = Aim(palm, i == 2 ? 1f : 5f);
                float extra = i == 2 ? 0f : 6f;
                Bend(finger, palm.At(Knuckles[i]), forward, Vector3.Cross(forward, -palm.Y), Phalanges[i], 64f + extra, 82f + extra, 40f);
                fingers[i + 1] = finger;
            }

            Vector3 root = palm.At(ThumbRoot);
            Vector3 tip = new Vector3(-0.10f, 0.50f, -0.86f).normalized * (KnobRadius + 0.0084f);
            fingers[0] = Thumb(root,
                Vector3.Lerp(root, tip, 0.45f) + new Vector3(0.001f, 0.011f, 0f),
                Vector3.Lerp(root, tip, 0.78f) + new Vector3(-0.001f, 0.011f, 0f),
                tip, p => -p + new Vector3(0f, -0.02f, 0f));

            return Bake("Left Hand", palm, fingers, p => p.magnitude - KnobRadius);
        }

        /// <summary>从根部开始逐节弯曲，直到这一节碰到握把。</summary>
        static void WrapAroundGrip(Finger finger, Vector3 root, Vector3 forward, Vector3 axis, float[] lengths, float loose)
        {
            float[] limit = { 82f, 100f, 62f };
            var angle = new float[3];
            for (int joint = 0; joint < 3; joint++)
            {
                float touch = GripRadius + finger.Radius * (joint == 2 ? 0.86f : 0.95f) + loose;
                for (; angle[joint] < limit[joint]; angle[joint] += 0.25f)
                {
                    Bend(finger, root, forward, axis, lengths, angle[0], angle[1], angle[2]);
                    bool hit = false;
                    for (float t = 0.3f; t <= 1f && !hit; t += 0.05f)
                    {
                        Vector3 p = Vector3.Lerp(finger.P[joint], finger.P[joint + 1], t);
                        hit = new Vector2(p.x, p.y).magnitude < touch;
                    }
                    if (hit) break;
                }
            }
            Bend(finger, root, forward, axis, lengths, angle[0], angle[1], angle[2]);
        }

        /// <summary>手指绕到握把正下方时，在竿身上的位置。</summary>
        static float UnderGrip(Finger finger)
        {
            Vector3 lowest = finger.P[0];
            for (float s = 0f; s <= 3f; s += 0.02f)
            {
                Vector3 p = finger.Point(s);
                if (p.y < lowest.y) lowest = p;
            }
            return lowest.z;
        }

        /// <summary>让指尖落在目标点上。末节弯曲跟着中节走，这样指尖到指根的距离只取决于中节，可以直接求解。</summary>
        static Finger Pinch(Frame palm, int index, Vector3 target)
        {
            var finger = new Finger { Radius = Radii[index], Cut = 0.62f };
            float[] bones = Phalanges[index];
            Vector3 root = palm.At(Knuckles[index]), delta = target - root;
            float ahead = Vector3.Dot(delta, palm.Z), side = Vector3.Dot(delta, palm.X), depth = -Vector3.Dot(delta, palm.Y);
            float reach = Mathf.Sqrt(ahead * ahead + side * side);

            // 掌指关节伸直时指尖的位置：x 向前，y 向掌心。
            Vector2 Tip(float bend)
            {
                float b = bend * Mathf.Deg2Rad, c = b * 1.55f;
                return new Vector2(bones[0] + bones[1] * Mathf.Cos(b) + bones[2] * Mathf.Cos(c), bones[1] * Mathf.Sin(b) + bones[2] * Mathf.Sin(c));
            }

            float low = 0f, high = 110f, wanted = delta.magnitude;
            for (int i = 0; i < 40; i++)
            {
                float middle = 0.5f * (low + high);
                if (Tip(middle).magnitude > wanted) low = middle;
                else high = middle;
            }
            Vector2 tip = Tip(low);
            float knuckle = (Mathf.Atan2(depth, reach) - Mathf.Atan2(tip.y, tip.x)) * Mathf.Rad2Deg;
            Vector3 forward = Aim(palm, Mathf.Atan2(-side, ahead) * Mathf.Rad2Deg);
            Bend(finger, root, forward, Vector3.Cross(forward, -palm.Y), bones, knuckle, low, low * 0.55f);

            float error = Vector3.Distance(finger.P[3], target) * 1000f;
            Debug.Log($"[HandModels] 捏合手指 {index + 1}：弯曲 {knuckle:F0}/{low:F0}/{low * 0.55f:F0} 度，误差 {error:F1} 毫米");
            if (error > 1f) Debug.LogWarning($"[HandModels] 手指 {index + 1} 够不到目标");
            return finger;
        }

        /// <summary>拇指按给定的关节方向摆放，骨长不变。palmar 给出指腹朝向。</summary>
        static Finger Thumb(Vector3 root, Vector3 middle, Vector3 last, Vector3 tip, Func<Vector3, Vector3> palmar)
        {
            var finger = new Finger { Radius = ThumbRadius, Cut = 1.5f };
            Vector3[] aims = { middle, last, tip };
            finger.P[0] = root;
            for (int i = 0; i < 3; i++)
            {
                Vector3 d = (aims[i] - finger.P[i]).normalized;
                finger.P[i + 1] = finger.P[i] + d * ThumbBones[i];
                Vector3 pad = Vector3.ProjectOnPlane(palmar(finger.P[i + 1]), d).normalized;
                finger.Axis[i] = Vector3.Cross(d, pad);
                finger.Up[i] = -pad;
            }
            return finger;
        }

        /// <summary>绕竿身一圈的位置，0 度在右侧，90 度在上方。</summary>
        static Vector3 Around(float degrees, float radius, float z)
        {
            float a = degrees * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, z);
        }

        // ---- 手套 ----

        /// <summary>手套外形，在手掌坐标中计算。</summary>
        sealed class Glove
        {
            public Frame Palm;
            public Finger[] Fingers;
            readonly List<Capsule> hand = new List<Capsule>();
            readonly Capsule[] thenar;

            /// <summary>腕带的范围，手掌坐标 Z。</summary>
            const float StrapFrom = -0.0065f, StrapTo = 0.0125f;

            public Glove(Frame palm, Finger[] fingers)
            {
                Palm = palm;
                Fingers = fingers;
                float[] carpal = { 0.0125f, 0.0045f, -0.0045f, -0.0125f };
                for (int i = 0; i < 4; i++)
                {
                    var wrist = new Vector3(carpal[i], 0f, 0.012f);
                    // 握拳时掌骨头会从手背顶出来。
                    hand.Add(new Capsule(wrist, Knuckles[i] + new Vector3(0f, 0.0006f, -0.002f), 0.0135f, 0.0112f - 0.0006f * i));
                    if (i > 0) hand.Add(new Capsule(Knuckles[i - 1] * 0.86f, Knuckles[i] * 0.86f, 0.0112f, 0.0108f));
                }
                // 掌心、小鱼际。
                hand.Add(new Capsule(new Vector3(0.004f, -0.006f, 0.030f), new Vector3(0.002f, -0.005f, 0.070f), 0.0125f, 0.0115f));
                hand.Add(new Capsule(new Vector3(-0.016f, -0.009f, 0.016f), new Vector3(-0.028f, -0.008f, 0.054f), 0.0135f, 0.0118f));
                // 手腕：两根并排，截面略扁。
                hand.Add(new Capsule(new Vector3(0.0045f, 0f, -0.022f), new Vector3(0.0060f, 0f, 0.014f), 0.0168f, 0.0182f));
                hand.Add(new Capsule(new Vector3(-0.0045f, 0f, -0.022f), new Vector3(-0.0060f, 0f, 0.014f), 0.0168f, 0.0182f));

                // 大鱼际和虎口随拇指走。
                Vector3 root = palm.Local(fingers[0].P[0]), joint = palm.Local(fingers[0].P[1]);
                thenar = new[]
                {
                    new Capsule(Vector3.Lerp(root, new Vector3(0.006f, -0.004f, 0.012f), 0.4f), joint, 0.0165f, 0.0128f),
                    new Capsule(Vector3.Lerp(root, joint, 0.55f), Vector3.Lerp(root, Knuckles[0], 0.62f), 0.0098f, 0.0098f),
                };
            }

            float Body(Vector3 q)
            {
                float d = hand[0].Distance(q);
                for (int i = 1; i < hand.Count; i++) d = Blend(d, hand[i].Distance(q), 0.011f);
                foreach (Capsule c in thenar) d = Blend(d, c.Distance(q), 0.014f);
                return d - Cloth;
            }

            /// <summary>指节护垫的强度 0–1：手背上四块圆角软垫。</summary>
            public float Pad(Vector3 q)
            {
                if (q.y < 0f) return 0f;
                float best = 0f;
                for (int i = 0; i < 4; i++)
                {
                    Vector3 k = Knuckles[i];
                    float x = Mathf.Abs(q.x - k.x * 0.97f) / 0.0076f, z = Mathf.Abs(q.z - k.z + 0.007f) / 0.0125f;
                    float shape = Mathf.Pow(x * x * x + z * z * z, 1f / 3f);
                    best = Mathf.Max(best, 1f - Mathf.SmoothStep(0f, 1f, (shape - 0.82f) / 0.24f));
                }
                return best * Mathf.SmoothStep(0f, 1f, q.y / 0.006f);
            }

            /// <summary>腕带的强度 0–1，以及手背一侧搭扣叠起来的那一截。</summary>
            public float Strap(Vector3 q, out float tab)
            {
                float inside = Mathf.Min(q.z - StrapFrom, StrapTo - q.z);
                float band = Mathf.SmoothStep(0f, 1f, (inside + 0.0004f) / 0.001f);
                tab = band * Mathf.SmoothStep(0f, 1f, (0.007f - q.x + 0.0004f) / 0.001f) * Mathf.SmoothStep(0f, 1f, q.y / 0.004f);
                return band;
            }

            /// <summary>布料堆起的皱褶：手腕上方、虎口和手背。</summary>
            static float Folds(Vector3 q)
            {
                float wrist = Bell(q.z - 0.026f, 0.012f) * Mathf.Sin(q.z * 640f + 1.1f * Mathf.Sin(q.x * 130f + 0.6f) + q.y * 60f);
                float web = Bell(q.x - 0.030f, 0.013f) * Bell(q.z - 0.052f, 0.022f) * Mathf.Sin((q.z - q.x * 0.7f) * 720f + q.y * 90f);
                float back = Bell(q.z - 0.055f, 0.016f) * Mathf.Sin(q.z * 330f + q.x * 210f + 0.8f * Mathf.Sin(q.x * 170f));
                return 0.00036f * wrist + 0.00026f * web + 0.00016f * back;
            }

            public float Distance(Vector3 p) => Shape(p, true);

            /// <summary>没有褶皱的外形，拼缝据此定位，不会被褶皱带成锯齿。</summary>
            public float Smooth(Vector3 p) => Shape(p, false);

            float Shape(Vector3 p, bool folds)
            {
                Vector3 q = Palm.Local(p);
                float d = Body(q);

                float tubes = float.MaxValue;
                for (int i = 0; i < 5; i++) tubes = Blend(tubes, Fingers[i].Tube(p), 0.0016f);
                d = Blend(d, tubes, 0.007f);

                float strap = Strap(q, out float tab);
                if (folds) d += Folds(q) * (1f - strap);
                return d - 0.0013f * Pad(q) - 0.0014f * strap - 0.0011f * tab;
            }

            public Bounds Bounds()
            {
                var bounds = new Bounds(Palm.Origin, Vector3.zero);
                void Add(Vector3 p, float r) => bounds.Encapsulate(new Bounds(p, Vector3.one * (r * 2f)));
                foreach (Capsule c in hand)
                {
                    Add(Palm.At(c.A), c.Ra + 0.006f);
                    Add(Palm.At(c.B), c.Rb + 0.006f);
                }
                foreach (Capsule c in thenar)
                {
                    Add(Palm.At(c.A), c.Ra + 0.006f);
                    Add(Palm.At(c.B), c.Rb + 0.006f);
                }
                foreach (Finger finger in Fingers)
                    for (float s = 0f; s <= finger.Cut; s += 0.1f) Add(finger.Point(s), finger.Radius + 0.006f);
                return bounds;
            }

            // ---- 骨骼权重和表面数据 ----

            /// <summary>按离各骨骼的远近分配权重，指根附近平滑过渡。</summary>
            public void Weigh(Vector3 p, float[] weights)
            {
                Array.Clear(weights, 0, weights.Length);
                Vector3 q = Palm.Local(p);
                float palm = float.MaxValue;
                foreach (Capsule c in hand) palm = Mathf.Min(palm, c.Distance(q));

                const float soft = 0.0032f;
                float Near(float d) => Mathf.Exp(-Mathf.Max(d, -0.02f) / soft);
                float cuff = Mathf.SmoothStep(0f, 1f, (0.016f - q.z) / 0.024f);
                weights[PalmBone] = Near(palm) * (1f - cuff);
                weights[CuffBone] = Near(palm) * cuff;

                for (int f = 0; f < 5; f++)
                {
                    Finger finger = Fingers[f];
                    for (int j = 0; j <= (int)finger.Cut; j++)
                    {
                        // 起点向前错开，关节处由相邻两根骨骼共同带动。
                        Vector3 a = Vector3.Lerp(finger.P[j], finger.P[j + 1], f == 0 && j == 0 ? 0.35f : 0.22f), b = finger.P[j + 1];
                        weights[1 + f * 3 + j] = Near(new Capsule(a, b, finger.Radius, finger.Radius).Distance(p));
                    }
                }
            }

            /// <summary>
            /// 最近的一条缝线：x 为到缝线的带符号距离，y 为沿缝线的长度（米），z 为布料绷紧程度。
            /// 同时给出掌心皮革、深色饰件的比例。
            /// </summary>
            public Vector4 Seams(Vector3 p, Vector3 normal, float[] weights, out float leather, out float trim)
            {
                Vector3 q = Palm.Local(p);
                float strap = Strap(q, out float tab), pad = Pad(q);

                Vector3 up = Palm.Y * (weights[PalmBone] + weights[CuffBone]);
                for (int f = 0; f < 5; f++)
                    for (int j = 0; j < 3; j++) up += Fingers[f].Up[j] * weights[1 + f * 3 + j];
                float facing = Vector3.Dot(normal, up.normalized);

                // 掌心皮革与手背布料的拼缝。
                float side = (facing + 0.2f) * 0.012f;
                float along = q.z;
                // 腕带以下是和手背一样的布料，没有拼缝。
                leather = (1f - Mathf.SmoothStep(0f, 1f, (side + 0.0006f) / 0.0012f)) * Mathf.SmoothStep(0f, 1f, (q.z - StrapTo) / 0.001f);
                float seam = strap > 0.5f || q.z < StrapTo ? 1f : side;

                void Consider(float distance, float length)
                {
                    if (Mathf.Abs(distance) >= Mathf.Abs(seam)) return;
                    seam = distance;
                    along = length;
                }

                // 手背三道装饰线，从指缝收向手腕。
                if (facing > 0.35f && strap < 0.5f)
                {
                    for (int i = 0; i < 3; i++)
                    {
                        Vector3 gap = 0.5f * (Knuckles[i] + Knuckles[i + 1]);
                        float t = Mathf.InverseLerp(0.030f, gap.z - 0.014f, q.z);
                        float outside = Mathf.Max(0.030f - q.z, q.z - (gap.z - 0.014f));
                        if (outside > 0f) continue;
                        Consider(q.x - gap.x * Mathf.Lerp(0.55f, 0.95f, t), q.z);
                    }
                }

                // 指口包边内侧的一圈线。
                float hem = 0f;
                for (int f = 0; f < 5; f++)
                {
                    Finger finger = Fingers[f];
                    if (finger.Tube(p) > 0.0016f) continue;
                    float edge = finger.PastCut(p);
                    hem = Mathf.Max(hem, Mathf.SmoothStep(0f, 1f, (edge + 0.0050f) / 0.0008f));
                    int j = (int)finger.Cut;
                    Vector3 radial = Vector3.ProjectOnPlane(p - finger.Point(finger.Cut), finger.Direction(j));
                    float angle = Mathf.Atan2(Vector3.Dot(radial, finger.Axis[j]), Vector3.Dot(radial, finger.Up[j]));
                    Consider(edge + 0.0066f, angle * finger.Radius * 1.1f);
                }

                trim = Mathf.Max(Mathf.Max(strap, pad), hem);
                leather *= 1f - trim;
                // 搭扣边缘的车线。
                if (strap > 0.5f && q.y > 0f) Consider(q.x - 0.0052f, q.z);
                return new Vector4(Mathf.Clamp(seam, -0.02f, 0.02f), along, tab, 0f);
            }
        }

        // ---- 组合成网格 ----

        sealed class Surface
        {
            public readonly List<Vector3> Vertices = new List<Vector3>();
            public readonly List<Vector3> Normals = new List<Vector3>();
            /// <summary>r 皮肤，g 深色饰件，b 掌心皮革，a 环境遮蔽。</summary>
            public readonly List<Color> Masks = new List<Color>();
            /// <summary>皮肤：指甲坐标 xy、朝向指背的程度、沿手指的位置。手套：见 Glove.Seams。</summary>
            public readonly List<Vector4> Details = new List<Vector4>();
            /// <summary>静止时的位置，布纹和褶皱据此绘制，手指活动时不会滑动。</summary>
            public readonly List<Vector4> Rest = new List<Vector4>();
            public readonly List<BoneWeight> Weights = new List<BoneWeight>();
            public readonly List<int> Triangles = new List<int>();
        }

        /// <param name="held">握着的物体的距离场，用来计算接触处的遮蔽。</param>
        static Baked Bake(string label, Frame palm, Finger[] fingers, Func<Vector3, float> held)
        {
            var glove = new Glove(palm, fingers);
            float Everything(Vector3 p)
            {
                float d = Mathf.Min(glove.Distance(p), held(p));
                for (int i = 0; i < 5; i++) d = Mathf.Min(d, fingers[i].Skin(p));
                return d;
            }

            var surface = new Surface();
            var weights = new float[BoneCount];

            Extract(glove.Distance, glove.Bounds(), GloveCell, surface, (p, n) =>
            {
                glove.Weigh(p, weights);
                BoneWeight bones = Strongest(weights);
                Vector4 detail = glove.Seams(p, Gradient(glove.Smooth, p), weights, out float leather, out float trim);
                surface.Masks.Add(new Color(0f, trim, leather, Occlusion(Everything, p, n)));
                surface.Details.Add(detail);
                surface.Weights.Add(bones);
            });

            for (int f = 0; f < 5; f++)
            {
                Finger finger = fingers[f];
                int first = 1 + f * 3;
                // 裸指从指口内侧一点开始，断面藏在手套里。
                float start = finger.Cut - 0.22f;
                Vector3 cut = finger.Point(start), direction = finger.Direction((int)start);
                // 截断平面只对根部有效，弯过去的指尖可能落在平面后面。
                float Clipped(Vector3 p)
                {
                    finger.Distance(p, 0, 3, 0f, 0.0028f, out float along, out _);
                    float skin = finger.Skin(p);
                    return along < (int)start + 1 ? -Blend(-skin, -Vector3.Dot(cut - p, direction), 0.001f) : skin;
                }

                var bounds = new Bounds(cut, Vector3.zero);
                for (float s = start; s <= 3f; s += 0.05f) bounds.Encapsulate(new Bounds(finger.Point(s), Vector3.one * (finger.Radius * 2f + 0.008f)));

                Vector3 last = finger.Direction(2), up = finger.Up[2], side = Vector3.Cross(up, last);
                float nailWidth = finger.Radius * (f == 0 ? 0.72f : 0.68f), nailLength = finger.Radius * (f == 0 ? 0.80f : 0.78f);
                Vector3 nail = finger.P[3] - last * (finger.Radius * 0.12f);

                Extract(Clipped, bounds, SkinCell, surface, (p, n) =>
                {
                    finger.Distance(p, 0, 3, 0f, 0.0028f, out float along, out float dorsal);
                    Array.Clear(weights, 0, weights.Length);
                    float middle = Mathf.SmoothStep(0f, 1f, (along - 0.76f) / 0.48f), end = Mathf.SmoothStep(0f, 1f, (along - 1.76f) / 0.48f);
                    weights[first] = 1f - middle;
                    weights[first + 1] = middle * (1f - end);
                    weights[first + 2] = middle * end;

                    Vector3 r = p - nail;
                    surface.Masks.Add(new Color(1f, 0f, 0f, Occlusion(Everything, p, n)));
                    surface.Details.Add(new Vector4(Vector3.Dot(r, side) / nailWidth, -Vector3.Dot(r, last) / nailLength, along > 2f ? Vector3.Dot(n, up) : dorsal, along));
                    surface.Weights.Add(Strongest(weights));
                });
            }

            var joints = new Vector3[BoneCount];
            var axes = new Vector3[BoneCount];
            for (int f = 0; f < 5; f++)
            {
                for (int j = 0; j < 3; j++)
                {
                    joints[1 + f * 3 + j] = fingers[f].P[j];
                    axes[1 + f * 3 + j] = fingers[f].Axis[j];
                }
            }
            joints[CuffBone] = palm.At(0f, 0f, 0.003f);
            axes[PalmBone] = axes[CuffBone] = palm.X;

            var bind = new Matrix4x4[BoneCount];
            for (int i = 0; i < BoneCount; i++) bind[i] = Matrix4x4.Translate(-joints[i]);

            var mesh = new Mesh { name = label };
            if (surface.Vertices.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(surface.Vertices);
            mesh.SetNormals(surface.Normals);
            mesh.SetColors(ToBytes(surface.Masks));
            mesh.SetUVs(0, surface.Details);
            mesh.SetUVs(1, surface.Rest);
            mesh.boneWeights = surface.Weights.ToArray();
            mesh.bindposes = bind;
            mesh.SetTriangles(surface.Triangles, 0);
            mesh.RecalculateBounds();
            Debug.Log($"[HandModels] {label}：{surface.Vertices.Count} 个顶点，手腕 {palm.Origin * 1000f} 毫米");

            return new Baked
            {
                Mesh = mesh, Joints = joints, Axes = axes, ArmDirection = -palm.Z,
                SleeveAnchor = palm.At(0f, 0f, -0.0075f) - joints[CuffBone],
            };
        }

        static List<Color32> ToBytes(List<Color> colors)
        {
            var bytes = new List<Color32>(colors.Count);
            foreach (Color c in colors) bytes.Add(c);
            return bytes;
        }

        /// <summary>沿法线多个距离上被遮挡的程度。</summary>
        static float Occlusion(Func<Vector3, float> scene, Vector3 p, Vector3 n)
        {
            float near = Mathf.Clamp01(scene(p + n * 0.004f) / 0.004f);
            float middle = Mathf.Clamp01(scene(p + n * 0.011f) / 0.011f);
            float far = Mathf.Clamp01(scene(p + n * 0.026f) / 0.026f);
            return near * 0.35f + middle * 0.35f + far * 0.3f;
        }

        static BoneWeight Strongest(float[] weights)
        {
            int[] index = new int[4];
            float[] value = new float[4];
            for (int i = 0; i < weights.Length; i++)
            {
                for (int k = 0; k < 4; k++)
                {
                    if (weights[i] <= value[k]) continue;
                    for (int m = 3; m > k; m--)
                    {
                        value[m] = value[m - 1];
                        index[m] = index[m - 1];
                    }
                    value[k] = weights[i];
                    index[k] = i;
                    break;
                }
            }
            float sum = value[0] + value[1] + value[2] + value[3];
            return new BoneWeight
            {
                boneIndex0 = index[0], boneIndex1 = index[1], boneIndex2 = index[2], boneIndex3 = index[3],
                weight0 = value[0] / sum, weight1 = value[1] / sum, weight2 = value[2] / sum, weight3 = value[3] / sum,
            };
        }

        // ---- 衣袖 ----

        /// <summary>前臂衣袖，原点在袖口，+Z 指向手肘。袖口有罗纹收边，近手腕处堆着皱褶。</summary>
        public static Mesh Sleeve()
        {
            const int sides = 64;
            const float length = 0.55f, hem = 0.017f;
            var profile = new List<Vector2>
            {
                new Vector2(0.022f, 0.0235f), new Vector2(0.008f, 0.0262f), new Vector2(0.0008f, 0.0272f), new Vector2(0f, 0.0282f), new Vector2(0.0008f, 0.0292f),
            };
            for (float z = 0.003f; z < 0.16f; z += 0.0024f) profile.Add(new Vector2(z, 0f));
            for (int i = 0; i <= 26; i++) profile.Add(new Vector2(Mathf.Lerp(0.162f, length, i / 26f), 0f));
            const int inner = 5;

            // 尖锐的褶峰、圆缓的褶谷，比正弦更像布。
            float Fold(float x)
            {
                float s = Mathf.Abs(Mathf.Sin(x));
                return 1f - Mathf.Sqrt(s) * 1.35f;
            }

            float Radius(float z, float angle, out float height)
            {
                float t = z / length;
                float loose = Mathf.SmoothStep(0f, 1f, (z - hem) / 0.02f);
                float wide = Mathf.Lerp(0.0296f, 0.053f, Mathf.Pow(Mathf.Clamp01((z - hem * 0.5f) / length), 0.72f)) + 0.0022f * loose;
                float around = 0.8f * Mathf.Sin(angle * 2f + 0.6f) + 0.5f * Mathf.Sin(angle * 3f - 1.1f);
                // 袖口上方挤在一起，向手肘逐渐拉开变成斜褶。
                float bunched = Fold(z * 96f + around + 0.25f * Mathf.Sin(angle * 5f)) * Mathf.Exp(-Mathf.Max(0f, z - 0.03f) / 0.075f);
                float slanted = Fold(z * 34f + angle * 1f + around * 0.7f) * Mathf.SmoothStep(0f, 1f, (z - 0.05f) / 0.1f) * (0.6f + 0.4f * Mathf.Sin(angle + 2f));
                height = loose * (0.0017f * bunched + 0.0021f * slanted);
                // 罗纹收边。
                float rib = (1f - loose) * 0.00035f * Mathf.Cos(angle * 44f) * Mathf.SmoothStep(0f, 1f, z / 0.002f);
                return wide + height + rib - 0.003f * t;
            }

            int rings = profile.Count;
            var vertices = new Vector3[rings * (sides + 1)];
            var masks = new Color[vertices.Length];
            var details = new Vector4[vertices.Length];
            var rest = new Vector4[vertices.Length];
            var triangles = new List<int>();
            for (int i = 0, v = 0; i < rings; i++)
            {
                float z = profile[i].x;
                for (int s = 0; s <= sides; s++, v++)
                {
                    float angle = s % sides * Mathf.PI * 2f / sides, height = 0f;
                    float r = i < inner ? profile[i].y : Radius(z, angle, out height);
                    vertices[v] = new Vector3(Mathf.Cos(angle) * r, Mathf.Sin(angle) * r, z);

                    float trim = i < inner ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (z - hem) / 0.0014f);
                    float shade = i < inner ? 0.25f + 0.15f * i : Mathf.Clamp01(0.86f + height * 160f);
                    masks[v] = new Color(0f, trim, 0f, shade);
                    // 收边上方一圈车线，底部一条拼缝。
                    float ring = z - hem - 0.0035f, under = (Mathf.DeltaAngle(angle * Mathf.Rad2Deg, 268f) * Mathf.Deg2Rad) * r;
                    details[v] = z < hem + 0.012f || Mathf.Abs(under) > 0.012f
                        ? new Vector4(Mathf.Clamp(ring, -0.02f, 0.02f), s / (float)sides * Mathf.PI * 2f * r, 0f, 0f)
                        : new Vector4(under, z, 0f, 0f);
                    rest[v] = new Vector4(vertices[v].x, vertices[v].y, vertices[v].z + 1f, 0f);
                    if (i == rings - 1 || s == sides) continue;
                    int next = v + sides + 1;
                    triangles.AddRange(new[] { v, v + 1, next, v + 1, next + 1, next });
                }
            }

            var mesh = new Mesh { name = "Sleeve", vertices = vertices };
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            Vector3[] normals = mesh.normals;
            for (int i = 0; i < rings; i++)
            {
                int a = i * (sides + 1), b = a + sides;
                normals[a] = normals[b] = (normals[a] + normals[b]).normalized;
            }
            if (normals[rings / 2 * (sides + 1)].x < 0f)
            {
                triangles.Reverse();
                mesh.SetTriangles(triangles, 0);
                for (int i = 0; i < normals.Length; i++) normals[i] = -normals[i];
            }
            mesh.normals = normals;
            mesh.SetColors(ToBytes(new List<Color>(masks)));
            mesh.SetUVs(0, details);
            mesh.SetUVs(1, rest);
            mesh.RecalculateBounds();
            return mesh;
        }

        // ---- 数学 ----

        /// <summary>平滑并集，两个曲面相交处圆滑过渡。</summary>
        static float Blend(float a, float b, float k)
        {
            float h = Mathf.Max(k - Mathf.Abs(a - b), 0f) / k;
            return Mathf.Min(a, b) - h * h * k * 0.25f;
        }

        static float Bell(float x, float width)
        {
            float t = x / width;
            return Mathf.Exp(-t * t);
        }

        static float Curve(Vector2[] keys, float x)
        {
            if (x <= keys[0].x) return keys[0].y;
            for (int i = 1; i < keys.Length; i++)
                if (x <= keys[i].x) return Mathf.Lerp(keys[i - 1].y, keys[i].y, Mathf.SmoothStep(0f, 1f, (x - keys[i - 1].x) / (keys[i].x - keys[i - 1].x)));
            return keys[keys.Length - 1].y;
        }

        // ---- 提取表面 ----

        /// <summary>从距离场提取曲面并追加到 surface，每个顶点调用一次 describe 写入其余数据。</summary>
        static void Extract(Func<Vector3, float> field, Bounds bounds, float cell, Surface surface, Action<Vector3, Vector3> describe)
        {
            Vector3 origin = bounds.min;
            int nx = Mathf.CeilToInt(bounds.size.x / cell) + 1;
            int ny = Mathf.CeilToInt(bounds.size.y / cell) + 1;
            int nz = Mathf.CeilToInt(bounds.size.z / cell) + 1;
            int Index(int x, int y, int z) => x + nx * (y + ny * z);

            var samples = new float[nx * ny * nz];
            Parallel.For(0, nz, z =>
            {
                for (int y = 0; y < ny; y++)
                    for (int x = 0; x < nx; x++)
                        samples[Index(x, y, z)] = field(origin + new Vector3(x, y, z) * cell);
            });

            var cells = new int[samples.Length];
            var vertices = new List<Vector3>();
            var corner = new float[8];
            for (int z = 0; z < nz; z++)
            {
                for (int y = 0; y < ny; y++)
                {
                    for (int x = 0; x < nx; x++)
                    {
                        int id = Index(x, y, z);
                        cells[id] = -1;
                        if (x == nx - 1 || y == ny - 1 || z == nz - 1) continue;
                        for (int c = 0; c < 8; c++) corner[c] = samples[Index(x + (c & 1), y + ((c >> 1) & 1), z + ((c >> 2) & 1))];

                        Vector3 sum = Vector3.zero;
                        int count = 0;
                        for (int c = 0; c < 8; c++)
                        {
                            for (int axis = 1; axis <= 4; axis <<= 1)
                            {
                                if ((c & axis) != 0) continue;
                                float a = corner[c], b = corner[c | axis];
                                if (a < 0f == b < 0f) continue;
                                sum += Vector3.Lerp(Corner(c), Corner(c | axis), a / (a - b));
                                count++;
                            }
                        }
                        if (count == 0) continue;
                        cells[id] = vertices.Count;
                        vertices.Add(origin + (new Vector3(x, y, z) + sum / count) * cell);
                    }
                }
            }

            var points = vertices.ToArray();
            var normals = new Vector3[points.Length];
            Parallel.For(0, points.Length, i =>
            {
                Vector3 p = points[i];
                for (int n = 0; n < 2; n++) p -= Gradient(field, p) * field(p);
                points[i] = p;
                normals[i] = Gradient(field, p);
            });

            var triangles = new List<int>();
            void Quad(int a, int b, int c, int d)
            {
                if (a < 0 || b < 0 || c < 0 || d < 0) return;
                Vector3 face = Vector3.Cross(points[c] - points[a], points[d] - points[b]);
                Vector3 outward = normals[a] + normals[b] + normals[c] + normals[d];
                if (Vector3.Dot(face, outward) >= 0f) triangles.AddRange(new[] { a, b, c, a, c, d });
                else triangles.AddRange(new[] { a, c, b, a, d, c });
            }
            for (int z = 1; z < nz - 1; z++)
            {
                for (int y = 1; y < ny - 1; y++)
                {
                    for (int x = 1; x < nx - 1; x++)
                    {
                        bool inside = samples[Index(x, y, z)] < 0f;
                        if (inside != samples[Index(x + 1, y, z)] < 0f)
                            Quad(cells[Index(x, y - 1, z - 1)], cells[Index(x, y, z - 1)], cells[Index(x, y, z)], cells[Index(x, y - 1, z)]);
                        if (inside != samples[Index(x, y + 1, z)] < 0f)
                            Quad(cells[Index(x - 1, y, z - 1)], cells[Index(x, y, z - 1)], cells[Index(x, y, z)], cells[Index(x - 1, y, z)]);
                        if (inside != samples[Index(x, y, z + 1)] < 0f)
                            Quad(cells[Index(x - 1, y - 1, z)], cells[Index(x, y - 1, z)], cells[Index(x, y, z)], cells[Index(x - 1, y, z)]);
                    }
                }
            }

            Smooth(field, points, triangles, 2);
            Parallel.For(0, points.Length, i => normals[i] = Gradient(field, points[i]));

            int first = surface.Vertices.Count;
            for (int i = 0; i < points.Length; i++)
            {
                Vector3 p = points[i];
                surface.Vertices.Add(p);
                surface.Normals.Add(normals[i]);
                surface.Rest.Add(new Vector4(p.x, p.y, p.z, 0f));
                describe(p, normals[i]);
            }
            foreach (int t in triangles) surface.Triangles.Add(first + t);
        }

        /// <summary>切向平滑后贴回曲面，消除网格噪点而不损失轮廓。</summary>
        static void Smooth(Func<Vector3, float> field, Vector3[] points, List<int> triangles, int passes)
        {
            var sum = new Vector3[points.Length];
            var count = new int[points.Length];
            for (int pass = 0; pass < passes; pass++)
            {
                Array.Clear(sum, 0, sum.Length);
                Array.Clear(count, 0, count.Length);
                for (int i = 0; i < triangles.Count; i += 3)
                {
                    int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                    sum[a] += points[b] + points[c]; count[a] += 2;
                    sum[b] += points[a] + points[c]; count[b] += 2;
                    sum[c] += points[a] + points[b]; count[c] += 2;
                }
                Parallel.For(0, points.Length, i =>
                {
                    if (count[i] == 0) return;
                    Vector3 p = Vector3.Lerp(points[i], sum[i] / count[i], 0.42f);
                    points[i] = p - Gradient(field, p) * field(p);
                });
            }
        }

        static Vector3 Corner(int c) => new Vector3(c & 1, (c >> 1) & 1, (c >> 2) & 1);

        static Vector3 Gradient(Func<Vector3, float> field, Vector3 p)
        {
            const float e = 0.0004f;
            return new Vector3(
                field(p + Vector3.right * e) - field(p + Vector3.left * e),
                field(p + Vector3.up * e) - field(p + Vector3.down * e),
                field(p + Vector3.forward * e) - field(p + Vector3.back * e)).normalized;
        }
    }
}
