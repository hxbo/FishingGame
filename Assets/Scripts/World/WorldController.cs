using System.Collections;
using Fishing.Audio;
using Fishing.Game;
using UnityEngine;

namespace Fishing.World
{
    /// <summary>
    /// 钓场地图管理器：负责在「秋韵湖畔」与「幽谷岩洞」之间平滑切换，
    /// 同步切换地形场景、水体配色、光照雾效、生态活物、睡眠点（木屋床 / 岩洞睡袋）与环境音效。
    /// </summary>
    public sealed class WorldController : MonoBehaviour
    {
        public static readonly string[] MapIds = { "lake", "cave" };
        public static readonly string[] MapNames = { "秋韵湖畔", "幽谷岩洞" };
        public static readonly string[] MapDescriptions =
        {
            "林间秋色湖泊，码头后方有实体小木屋（夜间可在床边睡到天亮）",
            "神秘地下溶洞暗河，盛产 5 种洞穴专属珍稀鱼种，岸边石台配有露营睡袋与篝火",
        };

        public LakeBuilder lake;
        public CaveBuilder cave;
        public DayCycle day;
        public LakeWildlife wildlife;
        public CabinSleep sleep;
        public FishingController fishing;
        public PlayerRig player;
        public FishingAudio sound;
        public Material waterMaterial;

        public string CurrentMap { get; private set; } = "lake";
        public bool IsSwitching { get; private set; }
        public float FadeAlpha { get; private set; }
        public string TransitionLabel { get; private set; } = "";

        static readonly int ShallowId = Shader.PropertyToID("_ShallowColor");
        static readonly int DeepId = Shader.PropertyToID("_DeepColor");

        void Start()
        {
            // 启动时按玩家存档恢复上次所在钓场（自动试玩支持 -map 参数覆盖）
            string target = fishing != null && !string.IsNullOrEmpty(fishing.Profile.CurrentMap)
                ? fishing.Profile.CurrentMap : "lake";
            if (target != "lake" && target != "cave") target = "lake";
            ApplyMapImmediate(target, false);
        }

        public static string DisplayName(string mapId) => mapId == "cave" ? "幽谷岩洞" : "秋韵湖畔";

        public void SwitchTo(string mapId)
        {
            if (IsSwitching || mapId == CurrentMap) return;
            if (fishing != null && fishing.State != FishingState.Idle) return;
            StartCoroutine(SwitchRoutine(mapId));
        }

        public void ApplyMapImmediate(string mapId, bool save = true)
        {
            bool isCave = mapId == "cave";
            CurrentMap = isCave ? "cave" : "lake";

            if (isCave && cave != null) cave.EnsureBuilt();
            if (lake != null) lake.gameObject.SetActive(!isCave);
            if (cave != null) cave.gameObject.SetActive(isCave);

            if (wildlife != null)
            {
                wildlife.gameObject.SetActive(!isCave);
                wildlife.enabled = !isCave;
            }
            if (sound != null) sound.isCave = isCave;
            if (day != null) day.SetCaveMode(isCave, cave);
            if (fishing != null)
            {
                fishing.CurrentMap = CurrentMap;
                fishing.Profile.CurrentMap = CurrentMap;
                if (save) fishing.Save();
            }

            if (waterMaterial != null)
            {
                if (isCave)
                {
                    waterMaterial.SetColor(ShallowId, new Color(0.10f, 0.44f, 0.48f, 1f));
                    waterMaterial.SetColor(DeepId, new Color(0.01f, 0.05f, 0.08f, 1f));
                }
                else
                {
                    waterMaterial.SetColor(ShallowId, new Color(0.20f, 0.42f, 0.38f, 1f));
                    waterMaterial.SetColor(DeepId, new Color(0.015f, 0.07f, 0.085f, 1f));
                }
            }

            if (sleep != null) sleep.SetCaveMode(isCave, cave);

            if (player != null)
            {
                if (isCave && cave != null)
                    player.Teleport(cave.SpawnPosition, cave.SpawnRotation);
                else
                    player.Teleport(new Vector3(0f, LakeBuilder.DockHeight + 0.05f, 4f), Quaternion.identity);
            }
        }

        IEnumerator SwitchRoutine(string mapId)
        {
            IsSwitching = true;
            GameInput.Blocked = true;
            TransitionLabel = "前往 " + DisplayName(mapId) + "…";

            for (float t = 0f; t < 0.45f; t += Time.deltaTime)
            {
                FadeAlpha = Mathf.SmoothStep(0f, 1f, t / 0.45f);
                yield return null;
            }
            FadeAlpha = 1f;

            ApplyMapImmediate(mapId, true);
            yield return new WaitForSeconds(0.25f);

            for (float t = 0f; t < 0.55f; t += Time.deltaTime)
            {
                FadeAlpha = 1f - Mathf.SmoothStep(0f, 1f, t / 0.55f);
                yield return null;
            }
            FadeAlpha = 0f;
            TransitionLabel = "";
            IsSwitching = false;
            GameInput.Blocked = false;
            if (fishing != null)
                fishing.Notify("已抵达 " + DisplayName(mapId) + (mapId == "cave" ? " · 岸边石台有露营睡袋可夜间休息" : ""));
        }
    }
}
