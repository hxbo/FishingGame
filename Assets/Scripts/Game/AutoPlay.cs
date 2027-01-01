using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Fishing.Core;
using Fishing.World;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Fishing.Game
{
    /// <summary>
    /// 自动试玩：FishingGame.exe -selftest 输出目录 [-part float|lure|night|lake] [-fish 鱼种编号 体长厘米] [-offscreen]
    /// 用脚本输入走完台钓和路亚流程，保存截图、帧率和报错后退出，使用独立存档。
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class AutoPlay : MonoBehaviour
    {
        const float TimeLimit = 260f;

        static string folder;
        /// <summary>为空时依次试玩台钓、路亚、夜钓。lake 单独预览湖景。</summary>
        static string part;
        static bool offscreen;

        readonly StringBuilder log = new StringBuilder();
        readonly List<float> frames = new List<float>();
        FishingController fishing;
        DayCycle day;
        bool hold, wasHeld;
        float ignoreFramesUntil = 3f;
        int errors, failures;
        bool finished;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-selftest");
            if (index < 0 || index + 1 >= args.Length) return;

            int partIndex = Array.IndexOf(args, "-part");
            if (partIndex >= 0) part = partIndex + 1 < args.Length ? args[partIndex + 1] : "";
            offscreen = part == "lake" || Array.IndexOf(args, "-offscreen") >= 0;

            int fishIndex = Array.IndexOf(args, "-fish");
            if (fishIndex >= 0 && fishIndex + 2 < args.Length) FishingController.TestFish = MakeFish(args[fishIndex + 1], args[fishIndex + 2]);

            folder = Path.GetFullPath(args[index + 1]);
            Directory.CreateDirectory(folder);
            FishingController.SaveFolder = folder;
            File.Delete(Path.Combine(folder, "profile.json"));
            GameInput.Scripted = true;
            Application.runInBackground = true;
            DontDestroyOnLoad(new GameObject("Auto Play", typeof(AutoPlay)));
        }

        /// <summary>指定体长的鱼，体重按该鱼种的范围折算，用来检查最大和最小的鱼。</summary>
        static FishInstance MakeFish(string id, string length)
        {
            FishSpecies species = FishDatabase.Find(id);
            if (species == null || !float.TryParse(length, out float cm)) throw new ArgumentException("-fish 参数无效：" + id + " " + length);
            float size = Mathf.InverseLerp(species.MinCm, species.MaxCm, cm);
            return new FishInstance { Species = species, Rarity = species.MinRarity, LengthCm = cm, WeightKg = Mathf.Lerp(species.MinKg, species.MaxKg, size * size) };
        }

        void OnEnable() => Application.logMessageReceived += OnLog;
        void OnDisable() => Application.logMessageReceived -= OnLog;

        void OnLog(string message, string stack, LogType type)
        {
            if (type == LogType.Log || type == LogType.Warning) return;
            if (++errors <= 20) log.AppendLine($"{type}: {message}\n{stack}");
        }

        void Update()
        {
            GameInput.ScriptPrimaryDown = hold && !wasHeld;
            GameInput.ScriptPrimaryHeld = hold;
            wasHeld = hold;

            float now = Time.realtimeSinceStartup;
            if (now > ignoreFramesUntil) frames.Add(Time.unscaledDeltaTime);
            if (now > TimeLimit) Finish("超时");
        }

        IEnumerator Start()
        {
            yield return null;
            fishing = FindAnyObjectByType<FishingController>();
            day = FindAnyObjectByType<DayCycle>();
            log.AppendLine($"{SystemInfo.graphicsDeviceName}, {Screen.width}x{Screen.height}, {SystemInfo.graphicsDeviceType}");

            if (part == "lake")
            {
                yield return LakePreview();
                Finish(null);
                yield break;
            }
            if (part != null && part != "float" && part != "lure" && part != "night")
            {
                Finish("-part 只能是 float、lure、night 或 lake，收到的是“" + part + "”");
                yield break;
            }

            yield return new WaitForSeconds(2.5f);
            if (part == null || part == "float") yield return FloatPart();
            if (part != "float") EquipLure();
            if (part == null || part == "lure") yield return LurePart();
            if (part == null || part == "night") yield return NightPart();
            Finish(null);
        }

        IEnumerator LakePreview()
        {
            var camera = fishing.view.GetComponent<Camera>();
            foreach (float hour in new[] { 6.65f, 12f, 17.3f, 22f })
            {
                day.hour = hour;
                // 等待湖面倒影完成一次六面刷新。
                yield return new WaitForSeconds(2.6f);
                Capture("lake_" + (int)hour);
                if (hour == 12f)
                {
                    yield return LookBy(new Vector2(-365f, 68f));
                    float fov = camera.fieldOfView;
                    camera.fieldOfView = 29f;
                    Capture("cave");
                    camera.fieldOfView = fov;
                    yield return LookBy(new Vector2(365f, -68f));
                }
            }
        }

        // 隐藏窗口无法截屏时直接读取相机画面，保留后处理，不含 HUD。
        void Capture(string label)
        {
            ignoreFramesUntil = Time.realtimeSinceStartup + 0.6f;
            string path = Path.Combine(folder, label + ".png");
            if (!offscreen)
            {
                ScreenCapture.CaptureScreenshot(path);
                return;
            }

            var camera = fishing.view.GetComponent<Camera>();
            RenderTexture previous = RenderTexture.active;
            var target = RenderTexture.GetTemporary(Screen.width, Screen.height, 24,
                RenderTextureFormat.Default, RenderTextureReadWrite.Default, 4);
            var pixels = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            try
            {
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, pixels.width, pixels.height), 0, 0);
                File.WriteAllBytes(path, pixels.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                Destroy(pixels);
            }
        }

        IEnumerator FloatPart()
        {
            yield return Shot("01_dawn");
            yield return LookBy(new Vector2(1125f, 0f));
            yield return Shot("02_side");
            yield return LookBy(new Vector2(1125f, 0f));
            yield return Shot("03_shore");
            yield return LookBy(new Vector2(-2250f, 0f));

            yield return CatchFish("float");
        }

        void EquipLure()
        {
            fishing.Profile.Level = 36;
            foreach (string id in new[] { "rod_carbon", "line_gold", "reel_brake" }) fishing.Profile.OwnedGear.Add(id);
            fishing.Profile.Baits.Add(new BaitStack { BaitId = "lure_hunt", Count = 20 });
            bool equipped = fishing.Profile.Equip(GearDatabase.Find(GearDatabase.Rods, "rod_carbon"))
                & fishing.Profile.Equip(GearDatabase.Find(GearDatabase.Lines, "line_gold"))
                & fishing.Profile.Equip(GearDatabase.Find(GearDatabase.Reels, "reel_brake"))
                & fishing.Profile.Equip(GearDatabase.Find(GearDatabase.Baits, "lure_hunt"));
            Check(equipped, "换装路亚");
            fishing.RefreshTackle();
        }

        IEnumerator LurePart()
        {
            day.hour = 12f;
            yield return new WaitForSeconds(5f);
            yield return Shot("20_noon");

            yield return CatchFish("lure");

            yield return Menu();
            yield return Shot("40_menu");
            yield return Menu();
        }

        IEnumerator NightPart()
        {
            day.hour = 17.3f;
            yield return new WaitForSeconds(5f);
            yield return Shot("41_dusk");
            day.hour = 22f;
            yield return new WaitForSeconds(5f);
            yield return Shot("42_night");
            yield return CatchFish("night");
        }

        IEnumerator CatchFish(string label)
        {
            for (int attempt = 1; attempt <= 3; attempt++)
            {
                // 先松开左键，否则上一轮一直按着，这次按下不会被识别。
                hold = false;
                yield return null;
                yield return null;
                hold = true;
                yield return new WaitForSeconds(0.9f);
                yield return Shot(label + "_1_charge");
                hold = false;
                while (fishing.State == FishingState.Charging || fishing.State == FishingState.Flying) yield return null;
                if (fishing.State != FishingState.Waiting)
                {
                    log.AppendLine(label + " 抛竿失败：" + fishing.Message);
                    continue;
                }

                yield return Wait(label);
                if (fishing.State != FishingState.Fighting) continue;
                float turns = fishing.hands.CrankTurns;
                int stored = fishing.Profile.Basket.Count, coins = fishing.Profile.Coins;
                yield return Fight(label);
                turns = fishing.hands.CrankTurns - turns;
                if (fishing.State != FishingState.Showing) continue;

                yield return Lift(label);
                FishInstance fish = fishing.Caught;
                CheckCatch(label, fish, turns, stored, coins);
                log.AppendLine($"{label} 第 {attempt} 次上鱼：{fish.Species.Name} {fish.Rarity} {fish.WeightKg:F2} 公斤 {fish.LengthCm:F0} 厘米");
                hold = true;
                yield return null;
                yield return null;
                hold = false;
                yield return new WaitForSeconds(0.5f);
                Check(fishing.State == FishingState.Idle, label + " 展示后回到待机");
                yield break;
            }
            Check(false, label + " 三次都没有上鱼，最后提示：" + fishing.Message);
        }

        /// <summary>起鱼过程：逐帧记录鱼的移动速度，瞬移会表现为极大的速度。</summary>
        IEnumerator Lift(string label)
        {
            Transform body = fishing.fishVisual.transform;
            Vector3 last = body.position;
            float start = Time.time, fastest = 0f;
            int shots = 0;
            while (Time.time - start < 3f)
            {
                yield return null;
                if (Time.deltaTime > 0f) fastest = Mathf.Max(fastest, Vector3.Distance(body.position, last) / Time.deltaTime);
                last = body.position;
                if (shots < 4 && Time.time - start > 0.15f + shots * 0.28f)
                {
                    shots++;
                    Capture($"{label}_5_lift{shots}");
                }
            }
            Check(fastest < 15f, $"{label} 起鱼过程连续，最快 {fastest:F1} 米/秒");
            yield return Shot(label + "_6_catch");
        }

        void CheckCatch(string label, FishInstance fish, float turns, int stored, int coins)
        {
            float tilt = Vector3.Angle(fishing.fishVisual.transform.forward, Vector3.up);
            Check(tilt < 12f, $"{label} 鱼头朝上竖直悬挂，倾斜 {tilt:F1} 度");

            Vector3 offset = fishing.fishVisual.MouthPosition - fishing.rod.TipPosition;
            float aside = new Vector2(offset.x, offset.z).magnitude;
            Check(offset.y < 0f && aside < 0.2f, $"{label} 鱼挂在竿梢正下方，水平偏差 {aside * 100f:F0} 厘米，线长 {-offset.y:F2} 米");

            Check(turns > 1f, $"{label} 收线时摇把转动 {turns:F1} 圈");

            List<CaughtFish> basket = fishing.Profile.Basket;
            Check(basket.Count == stored + 1 && basket[stored].SpeciesId == fish.Species.Id && fishing.Profile.Coins == coins,
                $"{label} 鱼进了鱼篓且没有自动卖出，现有 {basket.Count} 条");
        }

        IEnumerator Wait(string label)
        {
            bool lure = fishing.Profile.Rod.Method == FishingMethod.Lure;
            float start = Time.time;
            bool shot = false;
            while (fishing.State == FishingState.Waiting)
            {
                float t = Time.time - start;
                if (fishing.Bite.Phase == BitePhase.Biting)
                {
                    hold = false;
                    yield return new WaitForSeconds(0.25f);
                    yield return Shot(label + "_3_bite");
                    GameInput.ScriptSecondary = false;
                    GameInput.ScriptStrike = true;
                    yield return null;
                    yield return null;
                    GameInput.ScriptStrike = false;
                    yield break;
                }
                if (lure) hold = Mathf.Repeat(t, 1.1f) < 0.6f;
                else GameInput.ScriptSecondary = t > 1.5f;
                if (!shot && t > 1.2f)
                {
                    shot = true;
                    yield return Shot(label + "_2_wait");
                }
                yield return null;
            }
            GameInput.ScriptSecondary = false;
            hold = false;
        }

        IEnumerator Fight(string label)
        {
            float start = Time.time, nextDecision = 0f, jumpAt = -1f;
            bool shot = false, jumpShot = false;
            while (fishing.State == FishingState.Fighting)
            {
                FightModel fight = fishing.Fight;
                if (Time.time >= nextDecision)
                {
                    nextDecision = Time.time + 0.25f;
                    bool danger = fight.Tension >= 0.9f || (fight.Phase == FightPhase.Jump && fight.Zone == TensionZone.Red);
                    GameInput.ScriptSecondary = danger;
                    hold = !danger && fight.Tension < 0.72f;
                    GameInput.ScriptMove = new Vector2(-Mathf.Sign(fight.FishSide), 0f);
                }
                // 跃水截图要等鱼升到高处，等待期间仍要继续操作，否则来不及放线。
                if (jumpAt < 0f && fight.Phase == FightPhase.Jump) jumpAt = Time.time;
                if (!shot && Time.time - start > 2.5f)
                {
                    shot = true;
                    yield return Shot(label + "_4_fight");
                }
                else if (!jumpShot && jumpAt >= 0f && Time.time - jumpAt >= 0.35f)
                {
                    jumpShot = true;
                    yield return Shot(label + "_4_jump");
                }
                else if (jumpAt < 0f && Time.time - start > 4f)
                {
                    // 跃水是随机的，迟迟没有发生就主动触发，保证每场都有截图。
                    fight.ForceJump();
                }
                yield return null;
            }
            hold = false;
            GameInput.ScriptSecondary = false;
            GameInput.ScriptMove = Vector2.zero;
            log.AppendLine($"{label} 搏鱼 {Time.time - start:F1} 秒，结果 {fishing.Fight.Outcome}");
        }

        IEnumerator LookBy(Vector2 pixels)
        {
            GameInput.ScriptLook = pixels;
            yield return null;
            GameInput.ScriptLook = Vector2.zero;
            yield return new WaitForSeconds(0.4f);
        }

        IEnumerator Menu()
        {
            GameInput.ScriptMenu = true;
            yield return null;
            GameInput.ScriptMenu = false;
            yield return new WaitForSeconds(0.3f);
        }

        IEnumerator Shot(string label)
        {
            Capture(label);
            yield return null;
            yield return null;
        }

        void Check(bool ok, string label)
        {
            if (!ok) failures++;
            log.AppendLine((ok ? "PASS " : "FAIL ") + label);
        }

        void Finish(string problem)
        {
            if (finished) return;
            finished = true;
            if (problem != null) Check(false, problem + "，当时状态 " + (fishing != null ? fishing.State.ToString() : "未找到主流程"));
            Check(errors == 0, "运行时报错 " + errors + " 条");
            if (frames.Count > 100)
            {
                frames.Sort();
                float sum = 0f;
                foreach (float f in frames) sum += f;
                log.AppendLine($"平均 {frames.Count / sum:F0} 帧，中位 {frames[frames.Count / 2] * 1000f:F1} 毫秒，99% 帧低于 {frames[(int)(frames.Count * 0.99f)] * 1000f:F1} 毫秒，共 {frames.Count} 帧");
            }
            log.AppendLine(failures == 0 ? "RESULT PASS" : "RESULT FAIL " + failures);
            File.WriteAllText(Path.Combine(folder, "result.txt"), log.ToString());
            Application.Quit(failures == 0 ? 0 : 1);
        }
    }
}
