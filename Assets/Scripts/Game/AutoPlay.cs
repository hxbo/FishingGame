using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Fishing.Core;
using Fishing.World;
using UnityEngine;

namespace Fishing.Game
{
    /// <summary>
    /// 自动试玩：FishingGame.exe -selftest 输出目录
    /// 用脚本输入走完台钓和路亚流程，保存截图、帧率和报错后退出，使用独立存档。
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class AutoPlay : MonoBehaviour
    {
        const float TimeLimit = 260f;

        static string folder;
        /// <summary>只跑其中一段：float、lure 或 night；为空时按顺序全跑。</summary>
        static string part;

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

            folder = Path.GetFullPath(args[index + 1]);
            Directory.CreateDirectory(folder);
            FishingController.SaveFolder = folder;
            File.Delete(Path.Combine(folder, "profile.json"));
            GameInput.Scripted = true;
            Application.runInBackground = true;
            DontDestroyOnLoad(new GameObject("Auto Play", typeof(AutoPlay)));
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

            if (part != null && part != "float" && part != "lure" && part != "night")
            {
                Finish("-part 只能是 float、lure 或 night，收到的是“" + part + "”");
                yield break;
            }

            yield return new WaitForSeconds(2.5f);
            if (part == null || part == "float") yield return FloatPart();
            if (part != "float") EquipLure();
            if (part == null || part == "lure") yield return LurePart();
            if (part == null || part == "night") yield return NightPart();
            Finish(null);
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
                yield return Fight(label);
                if (fishing.State != FishingState.Showing) continue;

                yield return new WaitForSeconds(0.8f);
                yield return Shot(label + "_5_catch");
                FishInstance fish = fishing.Caught;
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
            // 截图本身会卡顿，不计入帧率。
            ignoreFramesUntil = Time.realtimeSinceStartup + 0.6f;
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, label + ".png"));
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
