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
    /// 自动试玩：FishingGame.exe -selftest 输出目录 [-part float|lure|menu|night|cave] [-map lake|cave] [-fish 鱼种编号 体长厘米]
    /// 用脚本输入走完台钓和路亚流程，保存截图、帧率和报错后退出，使用独立存档。
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class AutoPlay : MonoBehaviour
    {
        const float TimeLimit = 260f;

        static string folder;
        /// <summary>只跑其中一段：float、lure、menu、night 或 cave；为空时按顺序跑前四段。</summary>
        static string part;
        /// <summary>可选指定测试地图："lake" 或 "cave"。</summary>
        static string targetMap;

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

            int mapIndex = Array.IndexOf(args, "-map");
            if (mapIndex >= 0 && mapIndex + 1 < args.Length) targetMap = args[mapIndex + 1];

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
            if (!string.IsNullOrEmpty(targetMap))
            {
                var world = FindAnyObjectByType<WorldController>();
                if (world != null) world.ApplyMapImmediate(targetMap, false);
            }
            log.AppendLine($"{SystemInfo.graphicsDeviceName}, {Screen.width}x{Screen.height}, {SystemInfo.graphicsDeviceType}");

            if (part != null && part != "float" && part != "lure" && part != "menu" && part != "night" && part != "cave")
            {
                Finish("-part 只能是 float、lure、menu、night 或 cave，收到的是“" + part + "”");
                yield break;
            }

            yield return new WaitForSeconds(2.5f);
            if (part == "cave")
            {
                yield return CavePart();
                Finish(null);
                yield break;
            }
            if (part == null || part == "float") yield return FloatPart();
            if (part != "float") EquipLure();
            if (part == null || part == "lure") yield return LurePart();
            if (part == null || part == "menu") yield return MenuPart();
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
        }

        /// <summary>每个页签截一张图。先放进各种品质的鱼，图鉴留几种没钓到的。</summary>
        IEnumerator MenuPart()
        {
            PlayerProfile profile = fishing.Profile;
            var basket = new List<CaughtFish>(profile.Basket);
            var album = new List<AlbumEntry>(profile.Album);
            var ores = new List<OreInstance>(profile.Ores);
            string prevEqOre = profile.EquippedOreUid;
            var sampleRng = new System.Random(42);
            for (int i = 0; i < OreDatabase.All.Count; i++)
                profile.AddOre(OreDatabase.Roll(sampleRng, true, 0.08f));
            if (profile.Ores.Count > 0) profile.EquipOre(profile.Ores[0].Uid);
            for (int i = 0; i < FishDatabase.All.Count; i++)
            {
                FishSpecies species = FishDatabase.All[i];
                if (i % 4 == 3) continue;
                var fish = new FishInstance { Species = species, Rarity = species.MaxRarity, WeightKg = species.MaxKg * 0.6f, LengthCm = species.MaxCm * 0.8f };
                profile.Basket.Add(CaughtFish.From(fish));
                if (profile.Entry(species.Id) == null)
                    profile.Album.Add(new AlbumEntry { SpeciesId = species.Id, Count = i + 1, BestRarity = (int)species.MaxRarity, MinKg = species.MinKg, MaxKg = fish.WeightKg, MinCm = species.MinCm, MaxCm = fish.LengthCm });
            }

            var hud = FindAnyObjectByType<Hud>();
            Check(hud.MissingImages() == "", "界面图片齐全 " + hud.MissingImages());
            yield return Menu();
            for (int i = 0; i < Hud.Tabs.Length; i++)
            {
                hud.ShowTab(i);
                yield return null;
                yield return Shot("40_menu_" + i);
            }
            // 恢复原样，不影响后面的检查。
            profile.Basket.Clear();
            hud.ShowTab(0);
            yield return null;
            yield return Shot("40_menu_empty");
            profile.Basket.AddRange(basket);
            profile.Album.Clear();
            profile.Album.AddRange(album);
            profile.Ores.Clear();
            profile.Ores.AddRange(ores);
            profile.EquipOre(prevEqOre);
            fishing.SyncRodCharm();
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

        /// <summary>溶洞：从钓台走到营地，夜里钻睡袋，醒来走到岩壁挖一处矿。</summary>
        IEnumerator CavePart()
        {
            var world = FindAnyObjectByType<WorldController>();
            var sleep = FindAnyObjectByType<CabinSleep>();
            var mining = FindAnyObjectByType<CaveMining>();
            world.ApplyMapImmediate("cave", false);
            CaveBuilder cave = world.cave;
            Transform body = world.player.transform;
            GameInput.ScriptExplore = true;

            day.hour = 12f;
            yield return new WaitForSeconds(3f);
            yield return Shot("50_cave_spawn");
            yield return LookAt(new Vector3(-2.4f, 1.2f, -8f));
            yield return Shot("51_cave_camp");

            yield return WalkTo(new Vector3(0f, 0f, -5.0f));
            var beside = new Vector3(-2.2f, 0f, -5.4f);
            yield return WalkTo(beside);
            Check(Flat(body.position - beside) < 0.5f, $"从钓台走到睡袋旁，停在 {body.position}");
            yield return LookAt(cave.SleepingBag.position);
            yield return Shot("52_cave_bag_day");
            Check(!sleep.CanSleepNow && sleep.BedPrompt != "", "白天对着睡袋提示不能睡：" + sleep.BedPrompt);

            day.hour = 21.5f;
            yield return new WaitForSeconds(2.5f);
            Check(sleep.CanSleepNow, "夜里对着睡袋可以睡：" + sleep.BedPrompt);
            yield return Shot("53_cave_bag_night");
            yield return Interact();
            float start = Time.time;
            while (sleep.IsSleeping && Time.time - start < 12f) yield return null;
            Check(day.hour > 6f && day.hour < 7f, $"睡到清晨，现在 {day.hour:F2} 点");
            Check(Flat(body.position - cave.WakePosition) < 0.6f, $"醒来站在睡袋边 {body.position}");
            yield return Shot("54_cave_wake");
            yield return WalkTo(beside);
            Check(Flat(body.position - beside) < 0.5f, $"醒来后能走出来，停在 {body.position}");

            // 从近到远找一处走得到的矿脉。
            Transform veins = cave.transform.Find("Cave Ore Veins");
            var targets = new List<Transform>();
            if (veins != null)
                foreach (Transform vein in veins)
                    if (vein.gameObject.activeSelf) targets.Add(vein);
            Check(targets.Count == mining.RemainingVeins && targets.Count > 0, $"今日矿脉 {targets.Count} 处");
            targets.Sort((a, b) => Flat(a.position - body.position).CompareTo(Flat(b.position - body.position)));
            day.hour = 12f;
            bool mined = false;
            foreach (Transform vein in targets)
            {
                yield return WalkTo(vein.position + vein.forward * 1.5f);
                yield return LookAt(vein.position);
                if (mining.MiningPrompt == "") continue;
                yield return Shot("55_cave_vein");
                int before = mining.RemainingVeins, ores = fishing.Profile.Ores.Count;
                for (int hit = 0; hit < 8 && mining.RemainingVeins == before; hit++)
                {
                    yield return Interact();
                    yield return new WaitForSeconds(0.45f);
                }
                mined = mining.RemainingVeins == before - 1 && fishing.Profile.Ores.Count == ores + 1;
                log.AppendLine($"在 {body.position} 开采 {vein.name}，剩 {mining.RemainingVeins} 处，收藏 {fishing.Profile.Ores.Count} 块");
                yield return Shot("56_cave_mined");
                break;
            }
            Check(mined, "走到岩壁挖出一块矿石");
            GameInput.ScriptExplore = false;
        }

        static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        IEnumerator Interact()
        {
            GameInput.ScriptInteract = true;
            yield return null;
            GameInput.ScriptInteract = false;
            yield return null;
        }

        /// <summary>朝目标直走，被障碍物挡住时沿着它滑过去，6 秒走不到就放弃。</summary>
        IEnumerator WalkTo(Vector3 target)
        {
            Transform body = FindAnyObjectByType<PlayerRig>().transform;
            float start = Time.time;
            while (Time.time - start < 6f)
            {
                Vector3 to = target - body.position;
                float left = Flat(to);
                if (left < 0.25f) break;
                Vector3 local = body.InverseTransformDirection(to);
                // 帧率低时一帧能走很远，快到时放慢。
                GameInput.ScriptMove = new Vector2(local.x, local.z).normalized * Mathf.Clamp01(left / 0.8f);
                yield return null;
            }
            GameInput.ScriptMove = Vector2.zero;
            yield return null;
        }

        IEnumerator LookAt(Vector3 target)
        {
            var rig = FindAnyObjectByType<PlayerRig>();
            Vector3 now = rig.view.transform.eulerAngles;
            Vector3 wanted = Quaternion.LookRotation(target - rig.view.transform.position).eulerAngles;
            float perPixel = rig.sensitivity * rig.view.fieldOfView / rig.normalFov;
            yield return LookBy(new Vector2(Mathf.DeltaAngle(now.y, wanted.y), -Mathf.DeltaAngle(now.x, wanted.x)) / perPixel);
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
                    ignoreFramesUntil = Time.realtimeSinceStartup + 0.6f;
                    ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"{label}_5_lift{shots}.png"));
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
