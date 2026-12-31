using System;
using UnityEngine;

namespace Fishing.Tackle
{
    /// <summary>
    /// 一只手的骨骼。静止姿势就是握紧时的样子，手指弯曲量是相对它的角度：
    /// 负值张开，正值再收紧一点。每根手指有自己的弹簧，动作先后错开，不会像一块板一起动。
    /// </summary>
    public sealed class HandSkeleton : MonoBehaviour
    {
        public const int Thumb = 0, Index = 1, Middle = 2, Ring = 3, Pinky = 4;
        public const int Fingers = 5;
        public const int JointsPerFinger = 3;

        /// <summary>弯曲量分给根部、中间、末端三个关节的比例。</summary>
        static readonly float[] Share = { 0.55f, 1f, 0.6f };
        /// <summary>拇指根部的活动范围小得多。</summary>
        static readonly float[] ThumbShare = { 0.3f, 0.7f, 1f };
        /// <summary>弹簧快慢，食指最灵活，小指最慢。</summary>
        static readonly float[] Response = { 15f, 17f, 14f, 12f, 10.5f };

        [Header("由场景生成器指定")]
        /// <summary>按拇指到小指、根部到末端排列，共 15 个。</summary>
        public Transform[] joints;
        /// <summary>各关节的弯曲轴，手部坐标。</summary>
        public Vector3[] axes;
        /// <summary>手套腕口，跟着前臂转，让手腕弯得自然。</summary>
        public Transform cuff;
        /// <summary>手腕伸直时前臂所在的方向，手部坐标。</summary>
        public Vector3 armDirection;
        /// <summary>衣袖接在腕口骨骼的哪个位置。</summary>
        public Vector3 sleeveAnchor;

        readonly float[] target = new float[Fingers];
        readonly float[] curl = new float[Fingers];
        readonly float[] speed = new float[Fingers];

        /// <summary>手指当前的弯曲量（度）。</summary>
        public float CurlOf(int finger) => curl[finger];

        public void SetCurl(int finger, float degrees) => target[finger] = degrees;

        public void Step(float dt)
        {
            for (int f = 0; f < Fingers; f++)
            {
                // 略欠阻尼的弹簧，到位时有一点点回弹。限制步长，避免卡顿时发散。
                float w = Response[f];
                float left = Mathf.Min(dt, 0.1f);
                while (left > 0f)
                {
                    float h = Mathf.Min(left, 1f / 120f);
                    left -= h;
                    speed[f] += ((target[f] - curl[f]) * w * w - speed[f] * 1.7f * w) * h;
                    curl[f] += speed[f] * h;
                }

                float[] share = f == Thumb ? ThumbShare : Share;
                for (int j = 0; j < JointsPerFinger; j++)
                {
                    int i = f * JointsPerFinger + j;
                    joints[i].localRotation = Quaternion.AngleAxis(curl[f] * share[j], axes[i]);
                }
            }
        }

        /// <summary>手腕向前臂弯过去，返回衣袖口的世界坐标。</summary>
        public Vector3 BendWrist(Vector3 elbow)
        {
            Vector3 toElbow = transform.InverseTransformDirection(elbow - cuff.position);
            Quaternion bend = Quaternion.FromToRotation(armDirection, toElbow);
            cuff.localRotation = Quaternion.Slerp(Quaternion.identity, bend, 0.8f);
            return cuff.TransformPoint(sleeveAnchor);
        }
    }
}
