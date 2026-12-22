using System;
using UnityEngine;

namespace Fishing.Tackle
{
    /// <summary>
    /// 第一人称双手：右手固定在握把上，左手捏着摇把随收线转动，不收线时放下。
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
        public Transform rightHand, rightSleeve;
        public Transform leftHand, leftSleeve;
        /// <summary>手腕在各自手部坐标中的位置，衣袖由此接上。</summary>
        public Vector3 rightWrist, leftWrist;

        [Header("镜头坐标")]
        public Vector3 rightElbow = new Vector3(0.42f, -0.5f, -0.05f);
        public Vector3 leftElbow = new Vector3(-0.2f, -0.55f, 0.02f);
        /// <summary>左手放下时的位置，在画面之外。</summary>
        public Vector3 leftRest = new Vector3(-0.1f, -0.66f, 0.35f);

        /// <summary>收线速度 0–1，每帧由主流程写入。</summary>
        [NonSerialized] public float reeling;
        /// <summary>左手是否握着摇把。</summary>
        [NonSerialized] public bool onCrank;

        /// <summary>摇把累计转过的圈数。</summary>
        public float CrankTurns { get; private set; }

        float speed, grip;
        Vector3 spoolRest;

        void Awake() => spoolRest = spool.localPosition;

        // 镜头和鱼竿都在 Update 中移动，这里再让手跟上，避免慢一帧。
        void LateUpdate()
        {
            float dt = Time.deltaTime;
            speed = Mathf.MoveTowards(speed, reeling, dt * 7f);
            CrankTurns += speed * TurnsPerSecond * dt;
            crank.localRotation = Quaternion.Euler(Mathf.Repeat(CrankTurns, 1f) * 360f, 0f, 0f);
            rotor.localRotation = Quaternion.Euler(0f, 0f, Mathf.Repeat(CrankTurns * GearRatio, 1f) * 360f);
            spool.localPosition = spoolRest + Vector3.forward * (Mathf.Sin(CrankTurns * 2.4f) * 0.004f);

            PlaceSleeve(rightSleeve, rightHand.TransformPoint(rightWrist), rightElbow);

            grip = Mathf.MoveTowards(grip, onCrank ? 1f : 0f, dt * 3.2f);
            float blend = Mathf.SmoothStep(0f, 1f, grip);
            Vector3 elbow = view.TransformPoint(leftElbow);
            Vector3 target = Vector3.Lerp(view.TransformPoint(leftRest), knob.position, blend);
            // 手的朝向一半跟着前臂，一半对着渔轮，手腕弯曲不会太生硬。
            Quaternion alongArm = Quaternion.LookRotation(target - elbow, view.up);
            Quaternion facing = view.rotation * Quaternion.Euler(-28f, 14f, 0f);
            leftHand.SetPositionAndRotation(target, Quaternion.Slerp(alongArm, facing, 0.5f));
            PlaceSleeve(leftSleeve, leftHand.TransformPoint(leftWrist), leftElbow);
        }

        void PlaceSleeve(Transform sleeve, Vector3 wrist, Vector3 elbow) =>
            sleeve.SetPositionAndRotation(wrist, Quaternion.LookRotation(view.TransformPoint(elbow) - wrist, view.up));
    }
}
