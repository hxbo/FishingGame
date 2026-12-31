using System;
using System.Collections;
using Fishing.World;
using UnityEngine;

namespace Fishing.Game
{
    /// <summary>
    /// 湖畔小木屋木床 & 岩洞营地睡袋交互：
    /// 湖畔靠近自动轻推木门，岩洞中靠近睡袋休息；均严格限制仅夜晚（19:00 至次日 05:30）允许按 E 睡到清晨 06:15 并自动保存。
    /// </summary>
    public sealed class CabinSleep : MonoBehaviour
    {
        public LakeBuilder lake;
        public CaveBuilder cave;
        public DayCycle day;
        public FishingController fishing;
        public PlayerRig player;
        public Transform view;

        public bool IsSleeping { get; private set; }
        public float FadeAlpha { get; private set; }
        public string SleepCaption { get; private set; } = "";
        public string BedPrompt { get; private set; } = "";
        public bool CanSleepNow { get; private set; }

        /// <summary>睡醒至清晨 06:15 时触发，用于刷新岩洞矿脉等每日世界状态。</summary>
        public event Action Slept;

        bool caveMode;
        float doorAngle = 14f;

        public void SetCaveMode(bool isCave, CaveBuilder caveBuilder)
        {
            caveMode = isCave;
            if (caveBuilder != null) cave = caveBuilder;
            BedPrompt = "";
            CanSleepNow = false;
        }

        Transform ActiveBed => caveMode ? cave?.SleepingBag : lake?.CabinBed;

        void Update()
        {
            if (!caveMode) UpdateDoor();

            Transform bed = ActiveBed;
            if (IsSleeping || bed == null || day == null || fishing == null || view == null)
            {
                BedPrompt = "";
                CanSleepNow = false;
                return;
            }

            if (fishing.State != FishingState.Idle || GameInput.Blocked || GameInput.Scripted && !GameInput.ScriptExplore)
            {
                BedPrompt = "";
                CanSleepNow = false;
                return;
            }

            if (IsLookingAt(bed))
            {
                CanSleepNow = day.CanSleep;
                string spot = caveMode ? "钻进睡袋" : "睡觉";
                BedPrompt = CanSleepNow
                    ? $"按 E {spot}（睡到清晨 06:15）"
                    : (caveMode ? "天还亮着，只有晚上（19:00 后）才能在睡袋休息" : "天还亮着，只有晚上（19:00 后）才能睡觉");

                if (GameInput.InteractDown)
                {
                    if (CanSleepNow) StartCoroutine(SleepRoutine());
                    else fishing.Notify("现在是白天，只有晚上（19:00 后）才能睡觉");
                }
            }
            else
            {
                BedPrompt = "";
                CanSleepNow = false;
            }
        }

        void UpdateDoor()
        {
            if (lake == null || lake.CabinDoorPivot == null || player == null) return;
            Vector3 doorCenter = lake.CabinDoorPivot.TransformPoint(new Vector3(0.58f, 1.0f, 0f));
            Vector2 delta = new Vector2(player.transform.position.x - doorCenter.x, player.transform.position.z - doorCenter.z);
            float dist = delta.magnitude;
            // 提前在 2.9m 自动平稳开启木门，防止门扇与玩家穿模或顶人
            float target = dist < 2.9f ? 96f : dist > 4.0f ? 14f : doorAngle;
            doorAngle = Mathf.Lerp(doorAngle, target, 1f - Mathf.Exp(-7f * Time.deltaTime));
            lake.CabinDoorPivot.localRotation = Quaternion.Euler(0f, doorAngle, 0f);
        }

        bool IsLookingAt(Transform bed)
        {
            Vector3 bedPos = bed.position;
            Vector3 toBed = bedPos - view.position;
            float dist = toBed.magnitude;
            if (dist > 3.5f) return false;

            if (Physics.Raycast(view.position, view.forward, out RaycastHit hit, 3.6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && hit.transform == bed)
                return true;

            return dist < 2.7f && Vector3.Dot(view.forward, toBed / Mathf.Max(dist, 0.001f)) > 0.42f;
        }

        IEnumerator SleepRoutine()
        {
            IsSleeping = true;
            BedPrompt = "";
            GameInput.Blocked = true;
            SleepCaption = caveMode ? "钻进温暖的睡袋，在溶洞篝火旁休整到天亮…" : "夜深了，休息到天亮…";

            for (float t = 0f; t < 0.9f; t += Time.deltaTime)
            {
                FadeAlpha = Mathf.SmoothStep(0f, 1f, t / 0.9f);
                yield return null;
            }
            FadeAlpha = 1f;

            day.SleepUntilMorning(6.25f);
            Slept?.Invoke();
            fishing.Save();
            if (player != null)
            {
                if (caveMode && cave != null) player.Teleport(cave.WakePosition, cave.WakeRotation);
                else if (lake != null) player.Teleport(lake.CabinWakePosition, lake.CabinWakeRotation);
            }
            SleepCaption = "清晨 06:15 · 新的一天开始了";
            yield return new WaitForSeconds(0.9f);

            for (float t = 0f; t < 1.0f; t += Time.deltaTime)
            {
                FadeAlpha = 1f - Mathf.SmoothStep(0f, 1f, t / 1.0f);
                yield return null;
            }
            FadeAlpha = 0f;
            SleepCaption = "";
            IsSleeping = false;
            GameInput.Blocked = false;
            fishing.Notify("睡了个好觉，清晨 06:15，适合出钓！");
        }
    }
}
