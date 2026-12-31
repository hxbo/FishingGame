using System;
using UnityEngine;

namespace Fishing.Tackle
{
    /// <summary>
    /// 第一人称双手：右手固定在握把上，左手捏着摇把随收线转动，不收线时放下。
    /// 手指、手腕和前臂各有各的节奏：握力随鱼线张力变化，抛竿时食指勾线再弹开，
    /// 左手伸向摇把时先张开再合拢，转动时手腕跟着翻转。
    /// 渔轮的摇把和转子也在这里驱动，保证手和零件同步。
    /// </summary>
    public sealed class HandRig : MonoBehaviour
    {
        /// <summary>全速收线时摇把每秒圈数。</summary>
        const float TurnsPerSecond = 2.2f;
        /// <summary>摇把转一圈，转子转的圈数。</summary>
        const float GearRatio = 5.2f;

        [Header("由场景生成器指定")]
        public Transform view;
        /// <summary>摇把转轴，绕本地 X 旋转。</summary>
        public Transform crank;
        /// <summary>摇把末端的握球。</summary>
        public Transform knob;
        /// <summary>转子，绕本地 Z 旋转。</summary>
        public Transform rotor;
        /// <summary>线杯，收线时前后往复。</summary>
        public Transform spool;
        public HandSkeleton rightHand, leftHand;
        public Transform rightSleeve, leftSleeve;

        [Header("镜头坐标")]
        /// <summary>鱼竿放平时右肘的位置，抬竿后会下沉。</summary>
        public Vector3 rightElbow = new Vector3(0.37f, -0.28f, -0.2f);
        public Vector3 leftElbow = new Vector3(-0.2f, -0.55f, 0.02f);
        /// <summary>左手放下时的位置，在画面之外。</summary>
        public Vector3 leftRest = new Vector3(-0.1f, -0.66f, 0.35f);

        /// <summary>收线速度 0–1，每帧由主流程写入。</summary>
        [NonSerialized] public float reeling;
        /// <summary>左手是否握着摇把。</summary>
        [NonSerialized] public bool onCrank;
        /// <summary>鱼线张力 0–1，越大握得越紧，接近断线时手会发抖。</summary>
        [NonSerialized] public float strain;
        /// <summary>抛竿蓄力：右手食指勾住鱼线。</summary>
        [NonSerialized] public bool holdingLine;
        /// <summary>钓组在空中：食指松开，让线放出去。</summary>
        [NonSerialized] public bool releasing;

        /// <summary>摇把累计转过的圈数。</summary>
        public float CrankTurns { get; private set; }

        float clock, speed, grip, squeeze, regrip = -1f, nextRegrip = 4f;
        Vector3 spoolRest;
        bool ready;
        // 前臂比手慢半拍，用弹簧跟随。
        Vector3 rightArm, rightArmSpeed, leftArm, leftArmSpeed;

        // 镜头和鱼竿都在 Update 中移动，这里再让手跟上，避免慢一帧。
        void LateUpdate() => Step(Time.deltaTime);

        /// <summary>推进一帧。编辑器里的手部预览也调用它，看到的就是游戏里的姿势。</summary>
        public void Step(float dt)
        {
            if (!ready)
            {
                ready = true;
                spoolRest = spool.localPosition;
                rightArm = rightElbow;
                leftArm = leftElbow;
            }
            clock += dt;
            speed = Mathf.MoveTowards(speed, reeling, dt * 7f);
            squeeze = Mathf.Lerp(squeeze, Mathf.Clamp01(strain), 1f - Mathf.Exp(-9f * dt));
            CrankTurns += speed * TurnsPerSecond * dt;
            crank.localRotation = Quaternion.Euler(Mathf.Repeat(CrankTurns, 1f) * 360f, 0f, 0f);
            rotor.localRotation = Quaternion.Euler(0f, 0f, Mathf.Repeat(CrankTurns * GearRatio, 1f) * 360f);
            spool.localPosition = spoolRest + Vector3.forward * (Mathf.Sin(CrankTurns * 2.4f) * 0.004f);

            MoveRight(dt);
            MoveLeft(dt);
        }

        void MoveRight(float dt)
        {
            // 平时松松搭着，吃力时握紧；每隔几秒从小指到食指依次松一下再握住。
            float loose = 1f - Mathf.Clamp01(squeeze * 1.6f + (holdingLine || releasing ? 0.7f : 0f));
            if (regrip < 0f && clock > nextRegrip && loose > 0.6f) regrip = 0f;
            if (regrip >= 0f)
            {
                regrip += dt;
                if (regrip > 1.3f)
                {
                    regrip = -1f;
                    nextRegrip = clock + 5f + 5f * Mathf.PerlinNoise(clock * 0.37f, 3.7f);
                }
            }

            for (int f = HandSkeleton.Index; f <= HandSkeleton.Pinky; f++)
            {
                float curl = -loose * (1.2f + 1.6f * Drift(f * 7.1f, 0.35f));
                if (regrip >= 0f) curl -= 15f * loose * Pulse((regrip - (HandSkeleton.Pinky - f) * 0.13f) / 0.7f);
                curl += Tremor(f) * 1.5f;
                rightHand.SetCurl(f, curl);
            }
            if (holdingLine) rightHand.SetCurl(HandSkeleton.Index, -26f);
            else if (releasing) rightHand.SetCurl(HandSkeleton.Index, -48f);

            // 拇指始终压着握把，只有很小的起伏。
            float thumb = -loose * 1.5f * Mathf.Max(0f, Drift(51f, 0.5f));
            if (releasing) thumb = -2f;
            rightHand.SetCurl(HandSkeleton.Thumb, thumb + Tremor(9f));
            rightHand.Step(dt);

            // 抬竿时手肘内收下沉，压竿时外展；收线时跟着轻轻晃。
            float raise = Mathf.DeltaAngle(0f, rightHand.transform.parent.localEulerAngles.x) / -60f;
            float beat = CrankTurns * Mathf.PI * 2f;
            Vector3 elbow = rightElbow + new Vector3(-0.03f * raise, -0.17f * raise, 0.02f * raise)
                + speed * new Vector3(0.003f * Mathf.Sin(beat), 0.004f * Mathf.Cos(beat), 0f)
                + new Vector3(0f, 0.005f * Mathf.Sin(clock * 1.4f), 0f);
            rightArm = Vector3.SmoothDamp(rightArm, elbow, ref rightArmSpeed, 0.12f, 100f, Mathf.Max(dt, 1e-4f));
            PlaceSleeve(rightSleeve, rightHand, view.TransformPoint(rightArm));
        }

        void MoveLeft(float dt)
        {
            grip = Mathf.MoveTowards(grip, onCrank ? 1f : 0f, dt * 2.6f);
            float travel = Mathf.SmoothStep(0f, 1f, grip / 0.82f);

            float beat = CrankTurns * Mathf.PI * 2f, turning = Mathf.Clamp01(speed * 2f) * travel;
            Vector3 orbit = view.InverseTransformVector(knob.position - crank.position);
            Vector3 arm = leftElbow + 0.3f * travel * new Vector3(0f, orbit.y, orbit.z)
                + new Vector3(0f, 0.004f * Mathf.Sin(clock * 1.4f + 0.7f), 0f);
            leftArm = Vector3.SmoothDamp(leftArm, arm, ref leftArmSpeed, 0.08f, 100f, Mathf.Max(dt, 1e-4f));
            Vector3 elbow = view.TransformPoint(leftArm);

            // 从下方外侧绕上来，张着手靠近握球，而不是直线滑过去。
            Vector3 target = Vector3.Lerp(view.TransformPoint(leftRest), knob.position, travel);
            float detour = Mathf.Sin(travel * Mathf.PI);
            target += view.TransformDirection(new Vector3(-0.055f, 0.01f, -0.03f)) * detour;

            // 手的朝向一半跟着前臂，一半对着渔轮。
            Quaternion alongArm = Quaternion.LookRotation(target - elbow, view.up);
            Quaternion facing = view.rotation * Quaternion.Euler(-28f, 14f, 0f);
            Quaternion rotation = Quaternion.Slerp(alongArm, facing, 0.5f);
            // 推过顶点时手腕前压，拉回来时后仰，同时小幅翻转。
            rotation *= Quaternion.Euler(
                turning * 11f * Mathf.Sin(beat + 0.5f) + 14f * detour,
                turning * 6f * Mathf.Cos(beat),
                turning * 8f * Mathf.Sin(beat - 0.6f) + 2f * Drift(33f, 0.4f) - 16f * detour);
            leftHand.transform.SetPositionAndRotation(target, rotation);

            // 快碰到时才合拢，食指和拇指先到，其余手指依次跟上。
            float still = 1f - turning;
            for (int f = 0; f < HandSkeleton.Fingers; f++)
            {
                float late = f == HandSkeleton.Thumb ? 0.02f : 0.045f * (f - 1);
                float open = 1f - Mathf.SmoothStep(0f, 1f, (grip - 0.72f - late) / 0.14f);
                // 完全放下时手也是半松的，不会张成一把叉子。
                float reach = Mathf.Lerp(0.45f, 1f, Mathf.Sin(Mathf.Clamp01(grip / 0.8f) * Mathf.PI * 0.5f));
                float curl = -open * reach * (f == HandSkeleton.Thumb ? 20f : 30f - 3f * f);

                // 转动时指腹在握球上滚，几根手指轮流用力。
                curl += turning * (f == HandSkeleton.Thumb ? 3f : 4.5f) * (Mathf.Sin(beat + f * 0.9f) - 0.8f);
                if (f >= HandSkeleton.Ring) curl -= still * travel * (4f + 4f * Drift(f * 5.3f + 80f, 0.4f));
                curl += Tremor(f + 20f) * travel;
                leftHand.SetCurl(f, curl);
            }
            leftHand.Step(dt);
            PlaceSleeve(leftSleeve, leftHand, elbow);
        }

        /// <summary>接近断线时的颤抖。</summary>
        float Tremor(float seed) => Mathf.Max(0f, squeeze - 0.6f) * 2.5f * Mathf.Sin(clock * 47f + seed * 2.1f) * (0.6f + 0.4f * Mathf.Sin(clock * 13f + seed));

        /// <summary>缓慢的随机漂移，-1 到 1。</summary>
        float Drift(float seed, float rate) => Mathf.PerlinNoise(seed, clock * rate) * 2f - 1f;

        static float Pulse(float t) => t <= 0f || t >= 1f ? 0f : Mathf.Sin(t * Mathf.PI);

        void PlaceSleeve(Transform sleeve, HandSkeleton hand, Vector3 elbow)
        {
            Vector3 wrist = hand.BendWrist(elbow);
            sleeve.SetPositionAndRotation(wrist, Quaternion.LookRotation(elbow - wrist, view.up));
        }
    }
}
