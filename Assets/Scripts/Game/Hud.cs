using System;
using System.Collections.Generic;
using Fishing.Core;
using Fishing.World;
using UnityEngine;

namespace Fishing.Game
{
    /// <summary>全部界面：状态栏、蓄力、张力、渔获卡片、商店和图鉴。按 1080p 设计并自动缩放。</summary>
    public sealed class Hud : MonoBehaviour
    {
        const float DesignHeight = 1080f;
        const float MessageSeconds = 6f;
        const int BaitPack = 10;
        const string Currency = "鳞币";

        static readonly Color Panel = new Color(0.04f, 0.06f, 0.07f, 0.78f);
        static readonly Color Track = new Color(1f, 1f, 1f, 0.14f);
        static readonly Color Accent = new Color(0.36f, 0.85f, 0.67f);
        static readonly Color Warning = new Color(1f, 0.8f, 0.25f);
        static readonly Color Danger = new Color(1f, 0.26f, 0.2f);
        static readonly Color Muted = new Color(1f, 1f, 1f, 0.6f);
        /// <summary>面板上的黄铜色和暖白色，与木纹底图搭配。</summary>
        static readonly Color Brass = new Color(0.86f, 0.64f, 0.32f);
        static readonly Color Cream = new Color(0.97f, 0.93f, 0.85f);
        static readonly Color Faded = new Color(0.97f, 0.9f, 0.78f, 0.62f);
        static readonly Color Slot = new Color(0f, 0f, 0f, 0.42f);

        public static readonly string[] Tabs = { "鱼篓", "矿石", "鱼竿", "鱼线", "渔轮", "鱼饵", "图鉴" };

        static readonly string[] RarityNames = { "普通", "优良", "稀有", "史诗", "传说", "典藏" };
        static readonly Color[] RarityColors =
        {
            new Color(0.88f, 0.9f, 0.9f), new Color(0.42f, 0.85f, 0.42f), new Color(0.35f, 0.65f, 1f),
            new Color(0.74f, 0.45f, 1f), new Color(1f, 0.78f, 0.25f), new Color(1f, 0.3f, 0.26f),
        };

        public FishingController fishing;
        public DayCycle day;
        public CabinSleep cabinSleep;
        public WorldController world;
        public CaveMining mining;
        public OreInspector inspector;
        /// <summary>鱼种、装备和界面图片，按名字查找，由 IconBaker 生成。</summary>
        public Texture2D[] images;

        readonly Dictionary<string, Texture2D> imageByName = new Dictionary<string, Texture2D>();
        GUIStyle text;
        GUISkin skin;
        float width;
        bool menuOpen;
        bool paused;
        int tab;
        Vector2 scroll;
        string confirmSellOreUid;
        bool confirmSellFromInspector;

        void Awake()
        {
            GameInput.Blocked = false;
            foreach (Texture2D image in images)
                if (image != null) imageByName[image.name] = image;
        }

        /// <summary>切换到某个页签，自动试玩截图时使用。</summary>
        public void ShowTab(int index)
        {
            tab = index;
            scroll = Vector2.zero;
            confirmSellOreUid = null;
        }

        /// <summary>缺少的图片名，齐全时为空。新增鱼种或装备后忘了重新生成图片，自动试玩会报出来。</summary>
        public string MissingImages()
        {
            var names = new List<string> { "ui_panel", "ui_card", "ui_basket", "ui_coin", "ui_ore", "mystery_boot", "mystery_bottle", "mystery_chest" };
            foreach (FishSpecies species in FishDatabase.All) names.Add(species.Id);
            foreach (OreSpecies ore in OreDatabase.All) names.Add(ore.Id);
            foreach (GearItem item in GearDatabase.Rods) names.Add(item.Id);
            foreach (GearItem item in GearDatabase.Lines) names.Add(item.Id);
            foreach (GearItem item in GearDatabase.Reels) names.Add(item.Id);
            foreach (GearItem item in GearDatabase.Baits) names.Add(item.Id);
            return string.Join(" ", names.FindAll(name => !imageByName.ContainsKey(name)));
        }

        void Start() => ApplyCursor();

        void OnApplicationFocus(bool focused)
        {
            if (focused || GameInput.Scripted) return;
            paused = !menuOpen;
            ApplyCursor();
        }

        void Update()
        {
            if (GameInput.FullscreenDown) ToggleFullscreen();
            if ((cabinSleep != null && cabinSleep.IsSleeping) || (world != null && world.IsSwitching)) return;
            if (confirmSellFromInspector && (inspector == null || !inspector.IsInspecting))
            {
                confirmSellOreUid = null;
                confirmSellFromInspector = false;
            }
            if (!string.IsNullOrEmpty(confirmSellOreUid) && GameInput.CancelDown)
            {
                confirmSellOreUid = null;
                confirmSellFromInspector = false;
                return;
            }
            if (inspector != null && inspector.IsInspecting) return;

            if (GameInput.MapDown && !menuOpen && !paused && fishing.State == FishingState.Idle && world != null)
            {
                string next = world.CurrentMap == "cave" ? "lake" : "cave";
                world.SwitchTo(next);
                return;
            }

            if (GameInput.MenuDown && (menuOpen || fishing.State == FishingState.Idle))
            {
                menuOpen = !menuOpen;
                paused = false;
                confirmSellOreUid = null;
                ApplyCursor();
            }
            else if (GameInput.CancelDown)
            {
                if (menuOpen)
                {
                    menuOpen = false;
                    confirmSellOreUid = null;
                }
                else paused = true;
                ApplyCursor();
            }
        }

        void ApplyCursor()
        {
            bool busy = (cabinSleep != null && cabinSleep.IsSleeping) || (world != null && world.IsSwitching);
            bool free = menuOpen || paused;
            GameInput.Blocked = free || busy;
            if (GameInput.Scripted) return;
            Cursor.lockState = free ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = free;
        }

        void OnGUI()
        {
            if (text == null)
            {
                text = new GUIStyle(GUI.skin.label) { richText = false, wordWrap = false };
                CreateSkin();
            }
            GUI.skin = skin;
            float scale = Screen.height / DesignHeight;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            width = Screen.width / scale;

            DrawStatus();
            if (inspector != null && inspector.IsInspecting)
            {
                DrawInspector();
                DrawOreSellConfirm();
                return;
            }
            if (menuOpen)
            {
                DrawMenu();
                DrawOreSellConfirm();
                return;
            }

            switch (fishing.State)
            {
                case FishingState.Idle: DrawCrosshair(); break;
                case FishingState.Charging: DrawPower(); break;
                case FishingState.Waiting: DrawWaiting(); break;
                case FishingState.Fighting: DrawFight(); break;
                case FishingState.Showing: DrawCatch(); break;
                case FishingState.ReelingMystery: DrawReelingMystery(); break;
                case FishingState.ShowingMystery: DrawMysteryCatch(); break;
            }
            DrawMessage();
            DrawBedPrompt();
            DrawMiningPrompt();
            if (paused) DrawPaused();
            DrawSleepOverlay();
        }

        // ---- 常驻信息 ----

        void DrawStatus()
        {
            PlayerProfile p = fishing.Profile;
            Box(new Rect(32, 32, 356, 176), Panel, 12);
            Label(new Rect(52, 42, 200, 36), "钓鱼等级 " + p.Level, 26, Color.white);
            Coins(new Rect(200, 42, 168, 36), p.Coins, 22);
            Bar(new Rect(52, 84, 316, 8), p.Experience / (float)PlayerProfile.ExperienceFor(p.Level), Accent);

            int count = p.BaitCount(p.Bait);
            Picture(new Rect(52, 106, 112, 84), p.Bait.Id, RarityColors[(int)p.Bait.Tier], 8);
            Label(new Rect(178, 102, 200, 28), p.Bait.Name + "  ×" + (count == int.MaxValue ? "∞" : count.ToString()), 19, RarityColors[(int)p.Bait.Tier]);
            Label(new Rect(178, 130, 200, 26), p.Rod.Name, 18, Muted);
            Draw(new Rect(176, 158, 32, 32), "ui_basket", Color.white);
            Label(new Rect(214, 160, 170, 28), p.Basket.Count == 0 ? "空" : $"{p.Basket.Count} 条  值 {p.BasketValue}", 18, Muted);

            int minutes = Mathf.FloorToInt(day.hour * 60f);
            string mapLabel = world != null ? WorldController.DisplayName(world.CurrentMap) : "秋韵湖畔";
            string weather = world != null && world.CurrentMap == "cave" ? "地下溶洞"
                : day.Mist > 0.45f ? "有雾" : day.water.windStrength > 0.6f ? "有风" : "平静";
            Label(new Rect(width - 520, 36, 488, 36), $"{mapLabel} · {minutes / 60:00}:{minutes % 60:00}  {weather}", 25, Color.white, TextAnchor.MiddleRight);
            if (p.Level >= p.LevelCap && p.Level < PlayerProfile.MaxLevel)
                Label(new Rect(width - 732, 72, 700, 30), p.CertificationHint, 18, Warning, TextAnchor.MiddleRight);
            if (fishing.State == FishingState.Idle && !menuOpen)
            {
                string extra = p.EquippedOre != null ? "F 检视挂坠    " : "";
                Label(new Rect(width - 820, 1020, 788, 30), extra + "Space 跳跃    Tab 鱼篓与矿石    M 切换钓场    Esc 暂停", 18, Muted, TextAnchor.MiddleRight);
            }
        }

        void DrawCrosshair()
        {
            float cx = width * 0.5f, cy = DesignHeight * 0.5f;
            if (mining != null && mining.IsTimingActive && !menuOpen && !paused)
            {
                bool locked = mining.AimLocked;
                Color dotCol = locked ? Warning : new Color(1f, 1f, 1f, 0.85f);
                Box(new Rect(cx - 3, cy - 3, 6, 6), dotCol, 3);

                // 3D 解理弱点在屏幕上的动态追踪框：准星对准时自动收束变金
                if (mining.HasWeakSpotScreen)
                {
                    float wx = mining.WeakSpotViewport.x * width;
                    float wy = (1f - mining.WeakSpotViewport.y) * DesignHeight;
                    float pulse = locked ? 0f : Mathf.Sin(Time.time * 6f) * 2.5f;
                    float r = (locked ? 15f : 23f) + pulse;
                    Color ringCol = locked ? Fade(Warning, 0.95f)
                        : mining.Stress > 0.72f ? Fade(Danger, 0.85f)
                        : Fade(Warning, 0.65f);
                    Frame(new Rect(wx - r, wy - r, r * 2f, r * 2f), ringCol, r);
                    // 细微瞄准十字刻线
                    Box(new Rect(wx - r - 6f, wy - 1f, 7f, 2f), ringCol, 1);
                    Box(new Rect(wx + r - 1f, wy - 1f, 7f, 2f), ringCol, 1);
                    Box(new Rect(wx - 1f, wy - r - 6f, 2f, 7f), ringCol, 1);
                    Box(new Rect(wx - 1f, wy + r - 1f, 2f, 7f), ringCol, 1);
                }
                return;
            }
            Box(new Rect(cx - 3, cy - 3, 6, 6), new Color(1, 1, 1, 0.7f), 3);
        }

        void DrawBedPrompt()
        {
            if (cabinSleep == null || cabinSleep.IsSleeping || menuOpen || paused) return;
            if (string.IsNullOrEmpty(cabinSleep.BedPrompt)) return;
            var rect = new Rect(width * 0.5f - 260, 620, 520, 48);
            Box(rect, Panel, 24);
            Label(rect, cabinSleep.BedPrompt, 22, cabinSleep.CanSleepNow ? Cream : Muted, TextAnchor.MiddleCenter);
        }

        void DrawMiningPrompt()
        {
            if (mining == null || menuOpen || paused) return;
            if (string.IsNullOrEmpty(mining.MiningPrompt)) return;
            if (cabinSleep != null && !string.IsNullOrEmpty(cabinSleep.BedPrompt)) return;

            var rect = new Rect(width * 0.5f - 320, 756, 640, 212);
            Box(rect, Panel, 18);

            Color rarityCol = RarityColors[Mathf.Clamp(mining.OreRarity, 0, RarityColors.Length - 1)];
            Color borderCol = mining.Stress >= 0.75f ? Danger : rarityCol;
            Frame(rect, Fade(borderCol, 0.62f), 18);

            float x = rect.x + 24, w = rect.width - 48;

            // Row 1: 矿石名 + 真实晶形 + 阶段徽章 / 完整度与连击
            bool shellStage = mining.Stage == MiningStage.Shell;
            string stageTag = shellStage ? "阶段 1/2 围岩破壳" : "阶段 2/2 解理精雕";
            string title = $"{mining.OreDisplayName} · {mining.OreFormLabel}";
            Label(new Rect(x, rect.y + 10, 290, 30), title, 21, Cream);

            var badgeRect = new Rect(x + 250, rect.y + 12, 152, 26);
            Color stageCol = shellStage ? new Color(0.92f, 0.66f, 0.28f) : Accent;
            Box(badgeRect, Fade(stageCol, 0.22f), 8);
            Label(badgeRect, stageTag, 15, stageCol, TextAnchor.MiddleCenter);

            int integrityPct = Mathf.RoundToInt(mining.Integrity * 100f);
            Color intCol = integrityPct >= 108 ? Warning : integrityPct < 85 ? Danger : Accent;
            string stat = mining.Combo >= 2
                ? $"连击 ×{mining.Combo} · 完整度 {integrityPct}%"
                : $"完整度 {integrityPct}%";
            Label(new Rect(x + w - 210, rect.y + 10, 210, 30), stat, 18, intCol, TextAnchor.MiddleRight);

            // Row 2: 双凿切换栏（重凿 / 细凿）+ 3D 解理弱点锁紧状态
            bool isHeavy = mining.CurrentTool == ChiselTool.Heavy;
            var heavyRect = new Rect(x, rect.y + 48, 128, 28);
            var fineRect = new Rect(x + 136, rect.y + 48, 128, 28);
            Box(heavyRect, isHeavy ? Fade(shellStage ? Warning : Danger, 0.30f) : new Color(1f, 1f, 1f, 0.07f), 8);
            Box(fineRect, !isHeavy ? Fade(!shellStage ? Accent : Warning, 0.30f) : new Color(1f, 1f, 1f, 0.07f), 8);
            if (isHeavy) Frame(heavyRect, Fade(shellStage ? Warning : Danger, 0.85f), 8);
            else Frame(fineRect, Fade(!shellStage ? Accent : Warning, 0.85f), 8);
            Label(heavyRect, shellStage ? "重凿 · 推荐" : "重凿 · 破壳", 15, isHeavy ? Color.white : Muted, TextAnchor.MiddleCenter);
            Label(fineRect, !shellStage ? "细凿 · 推荐" : "细凿 · 精雕", 15, !isHeavy ? Color.white : Muted, TextAnchor.MiddleCenter);

            string switchTip = mining.ToolMatchesStage ? "右键/Q 切凿" : (shellStage ? "右键/Q 换重凿！" : "右键/Q 换细凿！");
            Color switchCol = mining.ToolMatchesStage ? Muted : Warning;
            Label(new Rect(x + 272, rect.y + 48, 130, 28), switchTip, 15, switchCol);

            string aimText = mining.AimLocked ? "● 已锁紧解理弱点" : "○ 请将准星对准金色裂隙";
            Color aimCol = mining.AimLocked ? Warning : Faded;
            Label(new Rect(x + w - 210, rect.y + 48, 210, 28), aimText, 16, aimCol, TextAnchor.MiddleRight);

            // Row 3: 主动蓄力控力轨道（绿区=顺纹安全，金区=完美解理，红区=过载震裂）
            var track = new Rect(x, rect.y + 86, w, 26);
            Box(track, new Color(1f, 1f, 1f, 0.11f), 8);

            float gLeft = Mathf.Clamp01(mining.SweetCenter - mining.GoodHalfWidth);
            float gRight = Mathf.Clamp01(mining.SweetCenter + mining.GoodHalfWidth);
            float pLeft = Mathf.Clamp01(mining.SweetCenter - mining.PerfectHalfWidth);
            float pRight = Mathf.Clamp01(mining.SweetCenter + mining.PerfectHalfWidth);

            // 红区（右侧蓄力过载区）
            if (gRight < 0.99f)
                Box(new Rect(track.x + track.width * gRight, track.y + 3, track.width * (1f - gRight), track.height - 6),
                    Fade(Danger, 0.34f), 4);
            // 绿区（顺纹剥离区）
            Box(new Rect(track.x + track.width * gLeft, track.y + 2, track.width * (gRight - gLeft), track.height - 4),
                Fade(Accent, 0.48f), 6);
            // 金区（最佳解理甜区）
            Box(new Rect(track.x + track.width * pLeft, track.y + 1, track.width * (pRight - pLeft), track.height - 2),
                Fade(Warning, 0.92f), 5);

            // 上一次落凿位置残影（辅助手感记忆）
            if (mining.FeedbackTimer > 0.35f && mining.LastHitPos > 0.01f)
            {
                float lx = track.x + track.width * Mathf.Clamp01(mining.LastHitPos);
                Color lastCol = mining.LastGrade == ChiselGrade.Perfect ? Warning
                    : (mining.LastGrade == ChiselGrade.Miss || mining.LastGrade == ChiselGrade.Shattered) ? Danger : Accent;
                Box(new Rect(lx - 2, track.y + 2, 4, track.height - 4), Fade(lastCol, 0.65f), 2);
            }

            // 实时蓄力填充 + 锋利游标针
            if (mining.IsCharging && mining.ChargePos > 0.005f)
            {
                float fillW = track.width * Mathf.Clamp01(mining.ChargePos);
                Color fillCol = mining.ChargePos > gRight ? Danger
                    : (mining.ChargePos >= pLeft && mining.ChargePos <= pRight) ? Warning : Color.white;
                Box(new Rect(track.x, track.y + 3, fillW, track.height - 6), Fade(fillCol, 0.35f), 5);
                Box(new Rect(track.x + fillW - 3, track.y - 4, 6, track.height + 8), fillCol, 3);
            }
            else
            {
                Label(track, "按住 E 蓄力 → 金色区间松开落凿", 15, new Color(1f, 1f, 1f, 0.65f), TextAnchor.MiddleCenter);
            }

            // Row 4: 左半两阶段进度（破壳 + 精雕），右半晶脉震裂应力条
            float halfW = (w - 22f) * 0.5f;
            float row4Y = rect.y + 122;

            Label(new Rect(x, row4Y, 100, 20), "围岩破壳", 14, shellStage ? Warning : Muted);
            Label(new Rect(x + halfW * 0.52f, row4Y, 100, 20), "解理精雕", 14, !shellStage ? Accent : Muted);
            float subW = (halfW - 8f) * 0.5f;
            Bar(new Rect(x, row4Y + 22, subW, 8), mining.ShellRatio, new Color(0.92f, 0.66f, 0.28f));
            Bar(new Rect(x + subW + 8f, row4Y + 22, subW, 8), mining.CleaveRatio, rarityCol);

            float sx = x + halfW + 22f;
            int stressPct = Mathf.RoundToInt(mining.Stress * 100f);
            Color stressCol = stressPct >= 72 ? Danger : stressPct >= 45 ? Warning : Accent;
            string stressTitle = stressPct >= 72 ? $"晶脉应力 {stressPct}%（停手缓劲 / 细凿卸力！）" : $"晶脉震裂应力 {stressPct}%";
            Label(new Rect(sx, row4Y, halfW, 20), stressTitle, 14, stressCol);
            Bar(new Rect(sx, row4Y + 22, halfW, 8), mining.Stress, stressCol);

            // Row 5: 实时评价或简洁提示
            string hint = mining.FeedbackTimer > 0f && !string.IsNullOrEmpty(mining.FeedbackText)
                ? mining.FeedbackText
                : (!mining.AimLocked
                    ? "先移动鼠标将准星对准矿脉上的金色裂隙点，甜区更宽且不易震裂"
                    : (shellStage ? "围岩包裹期：用「重凿」按住 E 蓄力至金区松开高效破壳"
                        : "晶簇裸露期：切「细凿」控力精雕可卸除应力并触发升品/晋级"));
            Color hintCol = mining.FeedbackTimer > 0f
                ? (mining.LastGrade == ChiselGrade.Perfect ? Warning
                    : (mining.LastGrade == ChiselGrade.Miss || mining.LastGrade == ChiselGrade.Shattered) ? Danger : Accent)
                : Muted;
            Label(new Rect(x, rect.y + 166, w, 32), hint, 17, hintCol, TextAnchor.MiddleCenter);
        }

        void DrawReelingMystery()
        {
            var box = new Rect(width * 0.5f - 240, 862, 480, 86);
            Box(box, Panel, 12);
            Label(new Rect(box.x + 24, box.y + 12, box.width - 48, 32), "水底奇遇 · 无拉力打捞中", 21, Accent);
            Label(new Rect(box.x + 24, box.y + 12, box.width - 48, 32), $"{fishing.MysteryDistance:F1} 米", 22, Color.white, TextAnchor.MiddleRight);
            Label(new Rect(box.x + 24, box.y + 46, box.width - 48, 28), "感觉沉甸甸但没有挣扎，按住左键匀速拉上来", 18, Muted);
            Label(new Rect(0, 1020, width, 30), "按住左键 匀速收线    R 放弃收回", 18, Muted, TextAnchor.MiddleCenter);
        }

        void DrawMysteryCatch()
        {
            MysteryCatch m = fishing.CaughtMystery;
            if (m == null) return;
            Color color = RarityColors[(int)m.Rarity];
            float age = fishing.ShowAge + 0.2f;
            if (age < 0f) return;
            float hidden = 1f - Mathf.SmoothStep(0f, 1f, age / 0.25f);
            var card = new Rect(width - 490 + 510 * hidden, 200, 430, 610);
            Box(card, Panel, 14);
            Picture(new Rect(card.x + 12, card.y + 12, card.width - 24, 190), m.Id, color, 10);

            float x = card.x + 32, y = card.y, w = card.width - 64;
            Label(new Rect(x, y + 210, w, 30), RarityNames[(int)m.Rarity] + " · " + m.Subtitle, 20, color);
            Label(new Rect(x, y + 238, w, 56), m.Name, 40, Color.white);
            Box(new Rect(x, y + 298, w, 2), Fade(color, 0.5f), 0);

            GUIStyle wrap = new GUIStyle(text) { fontSize = 20, wordWrap = true, alignment = TextAnchor.UpperLeft };
            wrap.normal.textColor = Cream;
            GUI.Label(new Rect(x, y + 314, w, 120), m.Story, wrap);

            if (m.Coins > 0)
            {
                Row(x, y + 436, w, "收获鳞币", "");
                Coins(new Rect(x, y + 436, w, 34), m.Coins, 24);
            }
            if (m.Ore != null)
            {
                Row(x, y + 436, w, "估值", $"{m.Ore.Price} {Currency}");
                Row(x, y + 474, w, "鱼竿挂坠加成", $"奇遇/高品 +{m.Ore.LuckBonus * 100f:F0}%");
                Label(new Rect(x, y + 522, w, 28), "已收入矿石收藏（Tab → 矿石）", 18, Accent);
                Label(new Rect(x, y + 556, w, 30), "E 挂上鱼竿    F 360°检视    左键 继续", 18, Warning);
            }
            else
            {
                string extra = !string.IsNullOrEmpty(m.BonusBaitId) && m.BonusBaitCount > 0
                    ? $"已发放 {m.BonusBaitCount} 份高级鱼饵到背包" + (m.Kind == MysteryKind.Chest ? "（宝箱不消耗鱼饵）" : "")
                    : (m.Kind == MysteryKind.Chest ? "已自动领取奖励（宝箱不消耗鱼饵）" : "已自动领取奖励");
                Label(new Rect(x, y + 486, w, 30), extra, 19, Accent);
                Label(new Rect(x, y + 556, w, 30), "左键 / 空格 继续", 18, Muted);
            }
        }

        void DrawInspector()
        {
            OreInstance ore = inspector.CurrentOre;
            if (ore == null) return;
            OreSpecies sp = ore.Species;
            Color color = RarityColors[Mathf.Clamp(ore.Rarity, 0, RarityColors.Length - 1)];
            PlayerProfile p = fishing.Profile;
            bool equipped = p.EquippedOreUid == ore.Uid;

            var card = new Rect(width - 470, 175, 420, 680);
            Box(card, Panel, 16);
            Frame(card, Fade(color, 0.78f), 16);

            float x = card.x + 30, y = card.y, w = card.width - 60;
            string grade = ore.DisplayGrade;
            string topBadge = RarityNames[Mathf.Clamp(ore.Rarity, 0, 5)] + "矿石 · " + grade + "级";
            Label(new Rect(x, y + 24, w, 30), topBadge, 20, color);
            Label(new Rect(x, y + 56, w, 56), sp != null ? sp.Name : "天然矿石", 40, Color.white);
            Box(new Rect(x, y + 118, w, 2), Fade(color, 0.55f), 0);

            Row(x, y + 132, w, "评级", "");
            Label(new Rect(x, y + 132, w, 34), grade + " 级", 25, GradeColor(grade), TextAnchor.MiddleRight);
            Row(x, y + 170, w, "形态", ore.FormName);
            Row(x, y + 208, w, "净重", $"{ore.Carats:F1} 克拉");
            Row(x, y + 246, w, "来源", string.IsNullOrEmpty(ore.Source) ? "未知" : ore.Source);
            Row(x, y + 284, w, "估值", "");
            Coins(new Rect(x, y + 284, w, 34), ore.Price, 24);
            Row(x, y + 322, w, "挂竿加成", $"奇遇/高品 +{ore.LuckBonus * 100f:F0}%");

            GUIStyle wrap = new GUIStyle(text) { fontSize = 18, wordWrap = true, alignment = TextAnchor.UpperLeft };
            wrap.normal.textColor = Faded;
            GUI.Label(new Rect(x, y + 368, w, 84), sp != null ? sp.Description : "", wrap);

            bool locked = !string.IsNullOrEmpty(confirmSellOreUid);
            if (Button(new Rect(x, y + 468, w, 50), equipped ? "✓ 已挂在鱼竿上（点击取下）" : "挂在鱼竿上（作为挂坠）", !locked, !equipped))
            {
                p.EquipOre(equipped ? "" : ore.Uid);
                fishing.SyncRodCharm();
                fishing.Save();
                fishing.Notify(equipped ? "已从鱼竿取下矿石挂坠" : $"已将「{sp?.Name}」挂在鱼竿上！");
            }
            if (Button(new Rect(x, y + 532, w, 46), $"卖出此矿石（+{ore.Price} {Currency}）", !locked))
            {
                if (ore.Rarity >= (int)Rarity.Gold)
                {
                    confirmSellOreUid = ore.Uid;
                    confirmSellFromInspector = true;
                }
                else
                {
                    p.SellOre(ore.Uid);
                    fishing.SyncRodCharm();
                    fishing.Save();
                    inspector.Close();
                    return;
                }
            }
            if (Button(new Rect(x, y + 592, w, 46), "收起（Esc）", !locked))
            {
                confirmSellOreUid = null;
                inspector.Close();
                return;
            }

            Label(new Rect(0, 1016, width - 480, 34), "左键拖动 360° 旋转欣赏    滚轮 缩放    Esc 收起", 20, Cream, TextAnchor.MiddleCenter);
        }

        static Color GradeColor(string grade)
        {
            switch (grade)
            {
                case "S": return new Color(1f, 0.78f, 0.22f);
                case "A": return new Color(0.76f, 0.50f, 1f);
                case "B": return new Color(0.38f, 0.86f, 0.68f);
                default: return new Color(0.80f, 0.84f, 0.86f);
            }
        }

        void DrawOreSellConfirm()
        {
            if (string.IsNullOrEmpty(confirmSellOreUid)) return;
            PlayerProfile p = fishing.Profile;
            OreInstance ore = p.Ores?.Find(o => o.Uid == confirmSellOreUid);
            if (ore == null)
            {
                confirmSellOreUid = null;
                return;
            }

            OreSpecies sp = ore.Species;
            int rIdx = Mathf.Clamp(ore.Rarity, 0, RarityColors.Length - 1);
            Color rCol = RarityColors[rIdx];
            string rName = RarityNames[rIdx];
            bool isEq = p.EquippedOreUid == ore.Uid;

            // 全屏半透明遮罩并吞掉底层误触点击
            var screen = new Rect(0, 0, width, DesignHeight);
            Box(screen, new Color(0f, 0f, 0f, 0.66f), 0);

            var modal = new Rect(width * 0.5f - 270, DesignHeight * 0.5f - 175, 540, 350);
            Box(modal, new Color(0.06f, 0.07f, 0.08f, 0.96f), 16);
            Frame(modal, Fade(rCol, 0.9f), 16);

            float x = modal.x + 28, w = modal.width - 56;
            Label(new Rect(x, modal.y + 20, w, 36), $"⚠ 确认卖出{rName}矿石？", 28, rCol, TextAnchor.MiddleCenter);
            Box(new Rect(x, modal.y + 64, w, 2), Fade(rCol, 0.45f), 0);

            Picture(new Rect(x, modal.y + 80, 128, 104), ore.SpeciesId, rCol, 10);
            Label(new Rect(x + 144, modal.y + 82, w - 144, 34), sp != null ? sp.Name : "珍稀矿石", 25, Color.white);
            Label(new Rect(x + 144, modal.y + 116, w - 144, 28), $"{rName} · {ore.DisplayGrade}级 · {ore.FormName} · {ore.Carats:F1}克拉", 17, rCol);
            Coins(new Rect(x + 144, modal.y + 148, w - 144, 32), ore.Price, 22, false);

            string warn = isEq
                ? $"该矿石极其珍稀且正挂在鱼竿上，卖出后将无法找回！"
                : $"这是一颗极其珍稀的「{rName}」品质矿石，卖出后将无法找回！";
            Label(new Rect(x, modal.y + 202, w, 46), warn, 19, Cream, TextAnchor.MiddleCenter);

            float btnW = (w - 20f) * 0.5f;
            if (Button(new Rect(x, modal.y + 266, btnW, 52), "取消保留", true, true))
            {
                confirmSellOreUid = null;
                return;
            }
            if (Button(new Rect(x + btnW + 20f, modal.y + 266, btnW, 52), $"确认卖出 (+{ore.Price})"))
            {
                p.SellOre(ore.Uid);
                fishing.SyncRodCharm();
                fishing.Save();
                bool closeInsp = confirmSellFromInspector;
                confirmSellOreUid = null;
                confirmSellFromInspector = false;
                if (closeInsp && inspector != null) inspector.Close();
                return;
            }

            if (Event.current.type == EventType.MouseDown) Event.current.Use();
        }

        void DrawSleepOverlay()
        {
            float a = 0f;
            string caption = "";
            if (cabinSleep != null && cabinSleep.FadeAlpha > 0.005f)
            {
                a = cabinSleep.FadeAlpha;
                caption = cabinSleep.SleepCaption;
            }
            else if (world != null && world.FadeAlpha > 0.005f)
            {
                a = world.FadeAlpha;
                caption = world.TransitionLabel;
            }
            if (a <= 0.005f) return;
            Box(new Rect(0, 0, width, DesignHeight), new Color(0.01f, 0.015f, 0.025f, a), 0);
            if (!string.IsNullOrEmpty(caption))
                Label(new Rect(0, 490, width, 70), caption, 34, new Color(0.97f, 0.93f, 0.85f, a), TextAnchor.MiddleCenter);
        }

        void DrawMessage()
        {
            float alpha = Mathf.Clamp01(MessageSeconds - fishing.MessageAge);
            if (string.IsNullOrEmpty(fishing.Message) || alpha <= 0f) return;
            float y = (mining != null && mining.IsTimingActive && !menuOpen && !paused) ? 694f : 770f;
            var rect = new Rect(width * 0.5f - 400, y, 800, 48);
            Box(rect, Fade(Panel, alpha), 24);
            Label(rect, fishing.Message, 24, new Color(1, 1, 1, alpha), TextAnchor.MiddleCenter);
        }

        static void ToggleFullscreen()
        {
            if (Screen.fullScreenMode == FullScreenMode.Windowed)
            {
                Resolution native = Screen.currentResolution;
                Screen.SetResolution(native.width, native.height, FullScreenMode.FullScreenWindow);
            }
            else
            {
                int w = Mathf.Max(1280, Mathf.RoundToInt(Screen.currentResolution.width * 0.75f));
                int h = Mathf.Max(720, Mathf.RoundToInt(Screen.currentResolution.height * 0.75f));
                Screen.SetResolution(w, h, FullScreenMode.Windowed);
            }
        }

        void DrawPaused()
        {
            Box(new Rect(0, 0, width, DesignHeight), new Color(0, 0, 0, 0.55f), 0);
            Label(new Rect(0, 440, width, 70), "已暂停操作", 48, Color.white, TextAnchor.MiddleCenter);
            Label(new Rect(0, 515, width, 40), "点击画面继续（F11 切换全屏）", 24, Muted, TextAnchor.MiddleCenter);
            bool isWindowed = Screen.fullScreenMode == FullScreenMode.Windowed;
            if (world != null && fishing.State == FishingState.Idle)
            {
                string nextMap = world.CurrentMap == "cave" ? "lake" : "cave";
                if (Button(new Rect(width * 0.5f - 110, 566, 220, 48), "前往 " + WorldController.DisplayName(nextMap), true, true))
                {
                    paused = false;
                    ApplyCursor();
                    world.SwitchTo(nextMap);
                    return;
                }
            }
            if (Button(new Rect(width * 0.5f - 110, 628, 220, 48), isWindowed ? "切换全屏" : "切换窗口"))
            {
                ToggleFullscreen();
                return;
            }
            if (Button(new Rect(width * 0.5f - 110, 690, 220, 48), "退出游戏"))
            {
                fishing.Save();
                Application.Quit();
                return;
            }
            if (Event.current.type != EventType.MouseDown) return;
            // OnGUI 晚于 Update，这次点击不会误触发抛竿。
            Event.current.Use();
            paused = false;
            ApplyCursor();
        }

        // ---- 钓鱼过程 ----

        void DrawPower()
        {
            var rect = new Rect(width * 0.5f - 160, 640, 320, 14);
            Color color = Color.Lerp(Accent, Warning, fishing.Power);
            Bar(rect, fishing.Power, color);
            float meters = Mathf.Lerp(4f, fishing.Profile.Rod.CastDistance, fishing.Power);
            Label(new Rect(rect.x, 660, rect.width, 34), $"{meters:F0} 米", 24, Color.white, TextAnchor.MiddleCenter);
        }

        void DrawWaiting()
        {
            BiteModel bite = fishing.Bite;
            bool lure = fishing.Profile.Rod.Method == FishingMethod.Lure;
            if (lure)
            {
                var rect = new Rect(width * 0.5f - 130, 900, 260, 8);
                Label(new Rect(rect.x, 866, rect.width, 30), "鱼的兴趣", 18, Muted, TextAnchor.MiddleCenter);
                Bar(rect, bite.Interest, Accent);
                if (bite.Phase == BitePhase.Biting)
                    Label(new Rect(0, 560, width, 70), "线绷紧了！", 46, Warning, TextAnchor.MiddleCenter);
            }
            Label(new Rect(0, 1020, width, 30), lure ? "左键 收线 / 提竿    R 收回" : "右键 观察    左键 提竿    R 收回", 18, Muted, TextAnchor.MiddleCenter);
        }

        void DrawFight()
        {
            FightModel fight = fishing.Fight;
            Color zone = fight.Zone == TensionZone.Red ? Danger : fight.Zone == TensionZone.Yellow ? Warning : Color.white;

            if (fight.Zone == TensionZone.Red)
            {
                float pulse = 0.12f + 0.3f * fight.SnapProgress + 0.06f * Mathf.Sin(Time.time * 18f);
                DrawEdges(new Color(1f, 0.1f, 0.05f, pulse));
            }

            var bar = new Rect(width * 0.5f - 260, 880, 520, 18);
            // 渔轮会转到这块界面后面，加底板保证文字清楚。
            Box(new Rect(bar.x - 24, 834, bar.width + 48, 126), Panel, 12);
            Label(new Rect(bar.x, 842, 260, 34), "鱼线张力", 20, Muted);
            Label(new Rect(bar.x + 260, 842, 260, 34), $"{fight.Distance:F1} 米", 24, Color.white, TextAnchor.MiddleRight);
            // 条的满格略高于断线阈值，刻度线标出危险区。
            const float full = 1.15f;
            Bar(bar, fight.Tension / full, zone);
            Box(new Rect(bar.x + bar.width * 0.82f / full, bar.y - 5, 3, 28), Danger, 0);

            Label(new Rect(bar.x, 906, 260, 28), "鱼的体力", 18, Muted);
            Bar(new Rect(bar.x, 938, bar.width, 8), fight.Stamina, Accent);

            if (fight.Zone == TensionZone.Red)
                Label(new Rect(0, 590, width, 60), "右键放线！", 42, Danger, TextAnchor.MiddleCenter);
            else if (fight.Phase == FightPhase.Jump)
                Label(new Rect(0, 590, width, 60), "跃水！", 42, Warning, TextAnchor.MiddleCenter);
            else if (fight.Phase == FightPhase.Run && Mathf.Abs(fight.FishSide) > 0.3f)
                Label(new Rect(0, 600, width, 50), fight.FishSide > 0f ? "◀ A 向左控竿" : "D 向右控竿 ▶", 32, Color.white, TextAnchor.MiddleCenter);
            else if (fight.Phase == FightPhase.Rest)
                Label(new Rect(0, 600, width, 50), "鱼累了，快收线", 30, Accent, TextAnchor.MiddleCenter);

            Label(new Rect(0, 1020, width, 30), "左键 收线    右键 放线    A/D 控竿", 18, Muted, TextAnchor.MiddleCenter);
        }

        void DrawEdges(Color color)
        {
            const float size = 26f;
            Box(new Rect(0, 0, width, size), color, 0);
            Box(new Rect(0, DesignHeight - size, width, size), color, 0);
            Box(new Rect(0, size, size, DesignHeight - size * 2), color, 0);
            Box(new Rect(width - size, size, size, DesignHeight - size * 2), color, 0);
        }

        void DrawCatch()
        {
            FishInstance fish = fishing.Caught;
            CatchReport report = fishing.Report;
            Color color = RarityColors[(int)fish.Rarity];
            // 起鱼时先看鱼，挂稳后卡片再从右侧滑入。
            if (fishing.ShowAge < 0f) return;
            float hidden = 1f - Mathf.SmoothStep(0f, 1f, fishing.ShowAge / 0.25f);
            var card = new Rect(width - 480 + 500 * hidden, 200, 420, 610);
            Box(card, Panel, 14);
            Picture(new Rect(card.x + 12, card.y + 12, card.width - 24, 190), fish.Species.Id, color, 10);

            float x = card.x + 34, y = card.y, w = card.width - 68;
            Label(new Rect(x, y + 210, w, 30), RarityNames[(int)fish.Rarity], 22, color);
            Label(new Rect(x, y + 238, w, 60), fish.Species.Name, 44, Color.white);
            Box(new Rect(x, y + 304, w, 2), Fade(color, 0.5f), 0);
            Row(x, y + 318, w, "重量", $"{fish.WeightKg:F2} 公斤");
            Row(x, y + 356, w, "体长", $"{fish.LengthCm:F1} 厘米");
            Row(x, y + 394, w, "估价", "");
            Coins(new Rect(x, y + 394, w, 34), report.Value, 24);
            Row(x, y + 432, w, "经验", $"+{report.Experience}");

            string badge = report.NewSpecies ? "图鉴新鱼种！" : report.WeightRecord ? "刷新最大重量纪录！" : "";
            Label(new Rect(x, y + 476, w, 34), badge, 24, Warning);
            string progress = report.LevelsGained > 0 ? "升级！当前 " + fishing.Profile.Level + " 级"
                : report.CertificationBlocked ? "完成考核后才能继续升级" : "";
            Label(new Rect(x, y + 510, w, 34), progress, 22, Accent);
            Draw(new Rect(x - 4, y + 556, 36, 36), "ui_basket", Color.white);
            Label(new Rect(x + 40, y + 559, w - 40, 30), "已放进鱼篓    左键 继续", 18, Muted);
        }

        void Row(float x, float y, float w, string name, string value)
        {
            Label(new Rect(x, y, w, 34), name, 22, Muted);
            Label(new Rect(x, y, w, 34), value, 24, Color.white, TextAnchor.MiddleRight);
        }

        // ---- 鱼篓、装备与图鉴 ----

        void DrawMenu()
        {
            Box(new Rect(0, 0, width, DesignHeight), new Color(0, 0, 0, 0.5f), 0);
            var panel = new Rect(width * 0.5f - 560, 150, 1120, 800);
            if (!Draw(panel, "ui_panel", Color.white, ScaleMode.StretchToFill)) Box(panel, new Color(0.04f, 0.06f, 0.07f, 0.94f), 14);

            PlayerProfile p = fishing.Profile;
            string oreIcon = p.EquippedOre != null ? p.EquippedOre.SpeciesId
                : (p.Ores != null && p.Ores.Count > 0 ? p.Ores[p.Ores.Count - 1].SpeciesId : "ui_ore");
            string[] pictures = { "ui_basket", oreIcon, p.RodId, p.LineId, p.ReelId, p.BaitId, p.Album.Count > 0 ? p.Album[p.Album.Count - 1].SpeciesId : "carp" };
            for (int i = 0; i < Tabs.Length; i++)
                if (Tab(new Rect(panel.x + 32 + i * 124, panel.y + 32, 118, 60), Tabs[i], pictures[i], i == tab) && i != tab) ShowTab(i);
            Coins(new Rect(panel.xMax - 204, panel.y + 32, 164, 34), p.Coins, 24);
            if (world != null && fishing.State == FishingState.Idle)
            {
                string nextMap = world.CurrentMap == "cave" ? "lake" : "cave";
                if (Button(new Rect(panel.xMax - 196, panel.y + 62, 160, 34), "前往" + WorldController.DisplayName(nextMap), true, true))
                {
                    menuOpen = false;
                    ApplyCursor();
                    world.SwitchTo(nextMap);
                    return;
                }
            }
            else
            {
                Label(new Rect(panel.xMax - 204, panel.y + 66, 164, 26), "Tab 关闭", 17, Faded, TextAnchor.MiddleRight);
            }
            Box(new Rect(panel.x + 36, panel.y + 104, panel.width - 72, 2), Fade(Brass, 0.45f), 0);

            var area = new Rect(panel.x + 40, panel.y + 122, panel.width - 72, panel.height - 154);
            switch (tab)
            {
                case 0: DrawBasket(area); break;
                case 1: DrawOres(area); break;
                case 2: DrawGear(area, GearDatabase.Rods); break;
                case 3: DrawGear(area, GearDatabase.Lines); break;
                case 4: DrawGear(area, GearDatabase.Reels); break;
                case 5: DrawGear(area, GearDatabase.Baits); break;
                default: DrawAlbum(area); break;
            }
        }

        bool Tab(Rect rect, string label, string picture, bool selected)
        {
            bool hover = rect.Contains(Event.current.mousePosition);
            Box(rect, selected ? Fade(Brass, 0.30f) : new Color(0f, 0f, 0f, hover ? 0.22f : 0.38f), 10);
            Frame(rect, Fade(Brass, selected ? 1f : hover ? 0.6f : 0.25f), 10);
            Draw(new Rect(rect.x + 6, rect.y + 8, 52, rect.height - 16), picture, new Color(1f, 1f, 1f, selected || hover ? 1f : 0.75f));
            Label(new Rect(rect.x + 60, rect.y, rect.width - 64, rect.height), label, 19, selected ? Cream : Faded);
            return GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        /// <summary>把列表排成卡片网格，只画看得见的。</summary>
        void Grid(Rect area, int count, int columns, float height, Action<int, Rect> draw)
        {
            const float gap = 14f, bar = 20f;
            float cell = (area.width - bar - gap * (columns - 1)) / columns, row = height + gap;
            int rows = (count + columns - 1) / columns;
            scroll = GUI.BeginScrollView(area, scroll, new Rect(0, 0, area.width - bar, rows * row - gap));
            for (int i = 0; i < count; i++)
            {
                var rect = new Rect(i % columns * (cell + gap), i / columns * row, cell, height);
                if (rect.yMax >= scroll.y && rect.y <= scroll.y + area.height) draw(i, rect);
            }
            GUI.EndScrollView();
        }

        void DrawBasket(Rect area)
        {
            const float header = 76f;
            PlayerProfile p = fishing.Profile;
            if (p.Basket.Count == 0)
            {
                Draw(new Rect(area.x, area.y + 110, area.width, 260), "ui_basket", new Color(1f, 1f, 1f, 0.9f));
                Label(new Rect(area.x, area.y + 390, area.width, 40), "鱼篓还是空的", 28, Cream, TextAnchor.MiddleCenter);
                Label(new Rect(area.x, area.y + 430, area.width, 34), "钓到的鱼会放在这里，随时可以卖掉", 20, Faded, TextAnchor.MiddleCenter);
                return;
            }

            Draw(new Rect(area.x, area.y - 6, 68, 68), "ui_basket", Color.white);
            Label(new Rect(area.x + 82, area.y, 300, 32), $"{p.Basket.Count} 条鱼", 25, Cream);
            Label(new Rect(area.x + 82, area.y + 31, 400, 26), $"全部卖出可得 {p.BasketValue} {Currency}", 18, Faded);
            if (Button(new Rect(area.xMax - 180, area.y + 6, 160, 46), "全部卖出", true, true))
            {
                p.SellAll();
                fishing.Save();
                return;
            }

            int sold = -1;
            Grid(new Rect(area.x, area.y + header, area.width, area.height - header), p.Basket.Count, 4, 246, (i, card) =>
            {
                // 最近钓到的排在最前面。
                int index = p.Basket.Count - 1 - i;
                CaughtFish fish = p.Basket[index];
                Color color = RarityColors[fish.Rarity];
                float x = card.x + 14, w = card.width - 28;
                Card(card, color);
                Picture(new Rect(card.x + 6, card.y + 6, card.width - 12, 124), fish.SpeciesId, color, 8);
                Label(new Rect(x, card.y + 134, w, 32), FishDatabase.Find(fish.SpeciesId)?.Name ?? "未知的鱼", 22, Cream);
                Label(new Rect(x, card.y + 134, w, 32), RarityNames[fish.Rarity], 17, color, TextAnchor.MiddleRight);
                Label(new Rect(x, card.y + 165, w, 26), $"{fish.WeightKg:F2} 公斤    {fish.LengthCm:F1} 厘米", 17, Faded);
                Coins(new Rect(x, card.y + 198, w - 88, 36), fish.Price, 21, false);
                if (Button(new Rect(card.xMax - 90, card.y + 198, 78, 36), "卖出")) sold = index;
            });
            if (sold < 0) return;
            p.Sell(sold);
            fishing.Save();
        }

        void DrawOres(Rect area)
        {
            const float header = 76f;
            PlayerProfile p = fishing.Profile;
            if (p.Ores == null || p.Ores.Count == 0)
            {
                Draw(new Rect(area.x, area.y + 110, area.width, 240), "ui_ore", new Color(1f, 1f, 1f, 0.9f));
                Label(new Rect(area.x, area.y + 370, area.width, 40), "还没有收藏到矿石", 28, Cream, TextAnchor.MiddleCenter);
                Label(new Rect(area.x, area.y + 414, area.width, 34), "前往「幽谷岩洞」按 E 用凿子开采岩壁矿脉（睡醒刷新），或垂钓打捞水底原矿", 20, Faded, TextAnchor.MiddleCenter);
                return;
            }

            OreInstance eq = p.EquippedOre;
            Draw(new Rect(area.x, area.y - 4, 64, 64), eq != null ? eq.SpeciesId : "ui_ore", Color.white);
            Label(new Rect(area.x + 78, area.y, 440, 32), $"{p.Ores.Count} 颗矿石收藏", 24, Cream);
            string eqText = eq != null
                ? $"当前鱼竿挂坠：{eq.Species?.Name}（{RarityNames[Mathf.Clamp(eq.Rarity, 0, 5)]} · 奇遇/高品 +{eq.LuckBonus * 100f:F0}%）"
                : "未挂装鱼竿挂坠 · 可选择任意矿石挂在鱼竿上或 360° 检视";
            Label(new Rect(area.x + 78, area.y + 32, 680, 26), eqText, 18, eq != null ? Accent : Faded);
            if (eq != null && Button(new Rect(area.xMax - 144, area.y + 10, 126, 40), "取下挂坠"))
            {
                p.EquipOre("");
                fishing.SyncRodCharm();
                fishing.Save();
                return;
            }

            string toInspect = null, toEquip = null, toSell = null;
            bool dialogOpen = !string.IsNullOrEmpty(confirmSellOreUid);
            Grid(new Rect(area.x, area.y + header, area.width, area.height - header), p.Ores.Count, 4, 272, (i, card) =>
            {
                int index = p.Ores.Count - 1 - i;
                OreInstance ore = p.Ores[index];
                OreSpecies sp = ore.Species;
                Color color = RarityColors[Mathf.Clamp(ore.Rarity, 0, 5)];
                bool isEq = p.EquippedOreUid == ore.Uid;
                float x = card.x + 12, w = card.width - 24;

                Card(card, isEq ? Accent : color);
                Picture(new Rect(card.x + 6, card.y + 6, card.width - 12, 118), ore.SpeciesId, color, 8);
                string grade = ore.DisplayGrade;
                Box(new Rect(card.x + 12, card.y + 12, 42, 26), new Color(0.05f, 0.06f, 0.08f, 0.82f), 6);
                Label(new Rect(card.x + 12, card.y + 12, 42, 26), grade + "级", 16, GradeColor(grade), TextAnchor.MiddleCenter);
                if (isEq) Label(new Rect(card.x + 12, card.y + 12, card.width - 24, 24), "★ 挂竿", 15, Accent, TextAnchor.MiddleRight);

                Label(new Rect(x, card.y + 128, w, 30), sp != null ? sp.Name : "矿石", 21, Cream);
                Label(new Rect(x, card.y + 128, w, 30), RarityNames[Mathf.Clamp(ore.Rarity, 0, 5)], 17, color, TextAnchor.MiddleRight);
                Label(new Rect(x, card.y + 158, w, 24), $"{ore.Carats:F1} 克拉 · {ore.FormName}", 15, Faded);
                Coins(new Rect(x, card.y + 184, w, 28), ore.Price, 19, false);

                float bw = (w - 12f) / 3f;
                if (Button(new Rect(x, card.y + 220, bw, 38), "检视", !dialogOpen)) toInspect = ore.Uid;
                if (Button(new Rect(x + bw + 6f, card.y + 220, bw, 38), isEq ? "取下" : "挂竿", !dialogOpen, !isEq)) toEquip = isEq ? "" : ore.Uid;
                if (Button(new Rect(x + (bw + 6f) * 2f, card.y + 220, bw, 38), "卖出", !dialogOpen)) toSell = ore.Uid;
            });

            if (dialogOpen) return;
            if (toInspect != null && inspector != null)
            {
                OreInstance target = p.Ores.Find(o => o.Uid == toInspect);
                if (target != null)
                {
                    menuOpen = false;
                    ApplyCursor();
                    inspector.Open(target);
                }
            }
            else if (toEquip != null)
            {
                p.EquipOre(toEquip);
                fishing.SyncRodCharm();
                fishing.Save();
            }
            else if (toSell != null)
            {
                OreInstance target = p.Ores.Find(o => o.Uid == toSell);
                if (target != null && target.Rarity >= (int)Rarity.Gold)
                {
                    confirmSellOreUid = target.Uid;
                    confirmSellFromInspector = false;
                }
                else
                {
                    p.SellOre(toSell);
                    fishing.SyncRodCharm();
                    fishing.Save();
                }
            }
        }

        void DrawGear<T>(Rect area, IReadOnlyList<T> items) where T : GearItem
        {
            PlayerProfile p = fishing.Profile;
            Grid(area, items.Count, 1, 118, (i, row) =>
            {
                GearItem item = items[i];
                bool unlocked = p.Level >= item.UnlockLevel;
                bool equipped = item.Id == p.RodId || item.Id == p.LineId || item.Id == p.ReelId || item.Id == p.BaitId;
                Color color = item is Bait tier ? RarityColors[(int)tier.Tier] : Color.Lerp(RarityColors[0], Brass, 0.45f);

                Card(row, equipped ? Accent : Brass);
                var picture = new Rect(row.x + 8, row.y + 8, 182, row.height - 16);
                Picture(picture, item.Id, unlocked ? color : new Color(0.45f, 0.45f, 0.45f), 8, unlocked ? Color.white : new Color(0.35f, 0.35f, 0.35f, 0.9f));
                Label(new Rect(row.x + 210, row.y + 10, 420, 36), item.Name, 25, unlocked ? Cream : Faded);
                Stats(new Rect(row.x + 210, row.y + 54, 460, 52), item);

                var action = new Rect(row.xMax - 140, row.y + 36, 122, 46);
                if (!unlocked)
                {
                    Label(new Rect(row.xMax - 200, row.y, 182, row.height), item.UnlockLevel + " 级解锁", 20, Faded, TextAnchor.MiddleRight);
                    return;
                }

                if (equipped) Label(action, "✓ 使用中", 20, Accent, TextAnchor.MiddleCenter);
                else if (p.Owns(item))
                {
                    bool fits = !(item is Bait own) || own.Method == p.Rod.Method;
                    if (Button(action, "使用", fits) && p.Equip(item)) Changed();
                }

                bool sellable = item is Bait ? item.Price > 0 : !p.Owns(item);
                if (!sellable) return;
                int count = item is Bait ? BaitPack : 1;
                int cost = item.Price * count;
                var buy = new Rect(row.xMax - (item is Bait ? 312 : 178), row.y + 36, 160, 46);
                if (Button(buy, "", p.Coins >= cost, true) && p.Buy(item, count)) Changed();
                Label(new Rect(buy.x + 14, buy.y, 70, buy.height), count > 1 ? "买" + count + "个" : "购买", 19, p.Coins >= cost ? Cream : Faded);
                Coins(new Rect(buy.x + 60, buy.y, buy.width - 74, buy.height), cost, 19, true, p.Coins >= cost ? 1f : 0.5f);
            });
        }

        void Changed()
        {
            fishing.RefreshTackle();
            fishing.Save();
        }

        /// <summary>属性条，满格是同类装备里的最高值。</summary>
        void Stats(Rect rect, GearItem item)
        {
            int column = 0;
            void Stat(string name, string value, float part)
            {
                const float w = 142f;
                var cell = new Rect(rect.x + column++ * (w + 16f), rect.y, w, rect.height);
                Label(new Rect(cell.x, cell.y, w, 28), name, 17, Faded);
                Label(new Rect(cell.x, cell.y, w, 28), value, 17, Cream, TextAnchor.MiddleRight);
                if (part >= 0f) Bar(new Rect(cell.x, cell.y + 34, w, 6), part, Brass);
            }

            switch (item)
            {
                case Rod rod:
                    Stat("最大鱼重", $"{rod.MaxFishKg:F0} 公斤", rod.MaxFishKg / Best(GearDatabase.Rods, r => r.MaxFishKg));
                    Stat("抛投", $"{rod.CastDistance:F0} 米", rod.CastDistance / Best(GearDatabase.Rods, r => r.CastDistance));
                    Stat("控鱼", $"{rod.Control:F2}", rod.Control / Best(GearDatabase.Rods, r => r.Control));
                    Label(new Rect(rect.x + 250, rect.y - 42, 200, 32), MethodName(rod.Method), 18, Faded, TextAnchor.MiddleRight);
                    break;
                case Line line:
                    Stat("断线拉力", $"{line.StrengthKg:F0} 公斤", line.StrengthKg / Best(GearDatabase.Lines, l => l.StrengthKg));
                    break;
                case Reel reel:
                    Stat("收线", $"{reel.Speed:F1} 米/秒", reel.Speed / Best(GearDatabase.Reels, r => r.Speed));
                    Stat("刹车", $"{reel.Drag * 100f:F0}%", reel.Drag / Best(GearDatabase.Reels, r => r.Drag));
                    break;
                case Bait bait:
                    int count = fishing.Profile.BaitCount(bait);
                    Label(new Rect(rect.x, rect.y, 60, 28), RarityNames[(int)bait.Tier], 18, RarityColors[(int)bait.Tier]);
                    Label(new Rect(rect.x + 60, rect.y, 60, 28), MethodName(bait.Method), 18, Faded);
                    Label(new Rect(rect.x + 120, rect.y, 200, 28), "库存 " + (count == int.MaxValue ? "不限" : count.ToString()), 18, Cream);
                    break;
            }
        }

        static float Best<T>(IReadOnlyList<T> items, Func<T, float> value)
        {
            float best = 0f;
            foreach (T item in items) best = Mathf.Max(best, value(item));
            return best;
        }

        static string MethodName(FishingMethod method) => method == FishingMethod.Float ? "台钓" : "路亚";

        void DrawAlbum(Rect area)
        {
            IReadOnlyList<FishSpecies> all = FishDatabase.All;
            PlayerProfile p = fishing.Profile;
            Label(new Rect(area.x, area.y - 4, 400, 32), $"已发现 {p.Album.Count} / {all.Count} 种", 21, Cream);
            Bar(new Rect(area.x + 230, area.y + 9, area.width - 250, 8), p.Album.Count / (float)all.Count, Brass);

            Grid(new Rect(area.x, area.y + 40, area.width, area.height - 40), all.Count, 3, 252, (i, card) =>
            {
                FishSpecies species = all[i];
                AlbumEntry entry = p.Entry(species.Id);
                float x = card.x + 16, w = card.width - 32;
                var picture = new Rect(card.x + 6, card.y + 6, card.width - 12, 146);
                string habitat = WorldController.DisplayName(species.Habitat);
                if (entry == null)
                {
                    // 没钓到的只露出剪影。
                    Card(card, new Color(0.5f, 0.5f, 0.5f));
                    Picture(picture, species.Id, new Color(0.4f, 0.42f, 0.44f), 8, new Color(0f, 0f, 0f, 0.62f));
                    Label(new Rect(x, card.y + 158, w, 34), "？？？", 23, Faded);
                    Label(new Rect(x, card.y + 158, w, 34), habitat, 16, species.Habitat == "cave" ? Accent : Faded, TextAnchor.MiddleRight);
                    Label(new Rect(x, card.y + 192, w, 26), $"{MethodName(species.Method)}    {species.MinLevel} 级起出现", 17, Faded);
                    return;
                }
                Color color = RarityColors[entry.BestRarity];
                Card(card, color);
                Picture(picture, species.Id, color, 8);
                Label(new Rect(x, card.y + 158, w, 34), species.Name, 23, Cream);
                Label(new Rect(x, card.y + 158, w, 34), $"{habitat} · 钓获 {entry.Count}", 16, color, TextAnchor.MiddleRight);
                Label(new Rect(x, card.y + 191, w, 26), "重量", 17, Faded);
                Label(new Rect(x, card.y + 191, w, 26), $"{entry.MinKg:F2}–{entry.MaxKg:F2} 公斤", 17, Cream, TextAnchor.MiddleRight);
                Label(new Rect(x, card.y + 217, w, 26), "体长", 17, Faded);
                Label(new Rect(x, card.y + 217, w, 26), $"{entry.MinCm:F0}–{entry.MaxCm:F0} 厘米", 17, Cream, TextAnchor.MiddleRight);
            });
        }

        // ---- 绘制基础 ----

        /// <summary>滚动条换成细的黄铜色，其余沿用默认皮肤。</summary>
        void CreateSkin()
        {
            skin = Instantiate(GUI.skin);
            Texture2D Solid(Color color)
            {
                var texture = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
                texture.SetPixel(0, 0, color);
                texture.Apply();
                return texture;
            }
            GUIStyle track = skin.verticalScrollbar, thumb = skin.verticalScrollbarThumb;
            track.normal.background = Solid(new Color(0f, 0f, 0f, 0.35f));
            track.fixedWidth = 10f;
            track.border = track.padding = new RectOffset();
            track.margin = new RectOffset(4, 0, 0, 0);
            thumb.normal.background = thumb.hover.background = thumb.active.background = Solid(Fade(Brass, 0.75f));
            thumb.fixedWidth = 10f;
            thumb.border = thumb.padding = new RectOffset();
        }

        bool Draw(Rect rect, string name, Color color, ScaleMode mode = ScaleMode.ScaleToFit)
        {
            if (!imageByName.TryGetValue(name, out Texture2D image)) return false;
            GUI.DrawTexture(rect, image, mode, true, 0f, color, 0f, 0f);
            return true;
        }

        /// <summary>带衬底的图片，衬底颜色表示品质。</summary>
        void Picture(Rect rect, string name, Color color, float radius, Color? tint = null)
        {
            Color water = Color.Lerp(new Color(0.24f, 0.42f, 0.48f), color, 0.5f);
            if (imageByName.TryGetValue("ui_card", out Texture2D backing))
                GUI.DrawTexture(rect, backing, ScaleMode.StretchToFill, true, 0f, water, 0f, radius);
            Draw(new Rect(rect.x + 8, rect.y + 6, rect.width - 16, rect.height - 12), name, tint ?? Color.white);
        }

        static void Card(Rect rect, Color color)
        {
            bool hover = rect.Contains(Event.current.mousePosition);
            Box(rect, Slot, 12);
            Frame(rect, Fade(color, hover ? 0.95f : 0.38f), 12);
        }

        /// <summary>硬币图标加数字。right 为真时靠右对齐。</summary>
        void Coins(Rect rect, int amount, int size, bool right = true, float alpha = 1f)
        {
            string value = amount.ToString();
            text.fontSize = size;
            float written = text.CalcSize(new GUIContent(value)).x, icon = size * 1.2f, x = right ? rect.xMax - written - icon - 4f : rect.x;
            Draw(new Rect(x, rect.y + (rect.height - icon) * 0.5f, icon, icon), "ui_coin", new Color(1f, 1f, 1f, alpha));
            Label(new Rect(x + icon + 4f, rect.y, written + 4f, rect.height), value, size, Fade(Warning, alpha));
        }

        bool Button(Rect rect, string label, bool enabled = true, bool strong = false)
        {
            bool hover = enabled && rect.Contains(Event.current.mousePosition);
            Color face = strong ? new Color(0.50f, 0.32f, 0.12f) : new Color(0.24f, 0.19f, 0.14f);
            if (hover) face = Color.Lerp(face, Brass, 0.4f);
            Box(rect, enabled ? face : new Color(0.16f, 0.14f, 0.12f, 0.8f), 8);
            Frame(rect, Fade(Brass, enabled ? 0.8f : 0.25f), 8);
            Label(rect, label, 20, enabled ? Cream : Faded, TextAnchor.MiddleCenter);
            return GUI.Button(rect, GUIContent.none, GUIStyle.none) && enabled;
        }

        void Label(Rect rect, string value, int size, Color color, TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            if (string.IsNullOrEmpty(value)) return;
            text.fontSize = size;
            text.alignment = anchor;
            // 投影保证在明亮水面上也能看清。
            text.normal.textColor = text.hover.textColor = new Color(0, 0, 0, color.a * 0.6f);
            GUI.Label(new Rect(rect.x + 1.5f, rect.y + 1.5f, rect.width, rect.height), value, text);
            // 线性空间下文字颜色会被多转换一次而变暗，先补回来，和色块保持一致。
            text.normal.textColor = text.hover.textColor = color.gamma;
            GUI.Label(rect, value, text);
        }

        static void Bar(Rect rect, float value, Color color)
        {
            float radius = rect.height * 0.5f;
            Box(rect, Track, radius);
            float filled = rect.width * Mathf.Clamp01(value);
            if (filled > 1f) Box(new Rect(rect.x, rect.y, filled, rect.height), color, Mathf.Min(radius, filled * 0.5f));
        }

        static void Box(Rect rect, Color color, float radius) =>
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, color, 0f, radius);

        /// <summary>一圈细边框。</summary>
        static void Frame(Rect rect, Color color, float radius) =>
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, color, 1.5f, radius);

        static Color Fade(Color color, float alpha)
        {
            color.a *= alpha;
            return color;
        }
    }
}
