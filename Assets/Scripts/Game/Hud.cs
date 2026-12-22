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

        static readonly string[] RarityNames = { "普通", "优良", "稀有", "史诗", "传说", "典藏" };
        static readonly Color[] RarityColors =
        {
            new Color(0.88f, 0.9f, 0.9f), new Color(0.42f, 0.85f, 0.42f), new Color(0.35f, 0.65f, 1f),
            new Color(0.74f, 0.45f, 1f), new Color(1f, 0.78f, 0.25f), new Color(1f, 0.3f, 0.26f),
        };

        public FishingController fishing;
        public DayCycle day;

        GUIStyle text;
        GUIStyle button;
        float width;
        bool menuOpen;
        bool paused;
        int tab;
        Vector2 scroll;

        void Awake() => GameInput.Blocked = false;

        void Start() => ApplyCursor();

        void OnApplicationFocus(bool focused)
        {
            if (focused || GameInput.Scripted) return;
            paused = !menuOpen;
            ApplyCursor();
        }

        void Update()
        {
            if (GameInput.MenuDown && (menuOpen || fishing.State == FishingState.Idle))
            {
                menuOpen = !menuOpen;
                paused = false;
                ApplyCursor();
            }
            else if (GameInput.CancelDown)
            {
                if (menuOpen) menuOpen = false;
                else paused = true;
                ApplyCursor();
            }
        }

        void ApplyCursor()
        {
            bool free = menuOpen || paused;
            GameInput.Blocked = free;
            if (GameInput.Scripted) return;
            Cursor.lockState = free ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = free;
        }

        void OnGUI()
        {
            if (text == null)
            {
                text = new GUIStyle(GUI.skin.label) { richText = false, wordWrap = false };
                button = new GUIStyle(GUI.skin.button) { fontSize = 20 };
            }
            float scale = Screen.height / DesignHeight;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            width = Screen.width / scale;

            DrawStatus();
            if (menuOpen)
            {
                DrawMenu();
                return;
            }

            switch (fishing.State)
            {
                case FishingState.Idle: DrawCrosshair(); break;
                case FishingState.Charging: DrawPower(); break;
                case FishingState.Waiting: DrawWaiting(); break;
                case FishingState.Fighting: DrawFight(); break;
                case FishingState.Showing: DrawCatch(); break;
            }
            DrawMessage();
            if (paused) DrawPaused();
        }

        // ---- 常驻信息 ----

        void DrawStatus()
        {
            PlayerProfile p = fishing.Profile;
            Box(new Rect(32, 32, 330, 156), Panel, 10);
            Label(new Rect(52, 42, 200, 36), "钓鱼等级 " + p.Level, 26, Color.white);
            Label(new Rect(180, 42, 162, 36), Currency + " " + p.Coins, 22, Warning, TextAnchor.MiddleRight);
            Bar(new Rect(52, 84, 290, 8), p.Experience / (float)PlayerProfile.ExperienceFor(p.Level), Accent);
            int count = p.BaitCount(p.Bait);
            Label(new Rect(52, 98, 290, 26), p.Rod.Name, 18, Muted);
            Label(new Rect(52, 124, 290, 26), p.Bait.Name + "  ×" + (count == int.MaxValue ? "∞" : count.ToString()), 18, RarityColors[(int)p.Bait.Tier]);
            string basket = p.Basket.Count == 0 ? "鱼篓 空" : $"鱼篓 {p.Basket.Count} 条   可卖 {p.BasketValue} {Currency}";
            Label(new Rect(52, 150, 290, 26), basket, 18, Muted);

            int minutes = Mathf.FloorToInt(day.hour * 60f);
            string weather = day.Mist > 0.45f ? "有雾" : day.water.windStrength > 0.6f ? "有风" : "平静";
            Label(new Rect(width - 432, 36, 400, 36), $"{minutes / 60:00}:{minutes % 60:00}  {weather}", 26, Color.white, TextAnchor.MiddleRight);
            if (p.Level >= p.LevelCap && p.Level < PlayerProfile.MaxLevel)
                Label(new Rect(width - 732, 72, 700, 30), p.CertificationHint, 18, Warning, TextAnchor.MiddleRight);
            if (fishing.State == FishingState.Idle && !menuOpen)
                Label(new Rect(width - 432, 1020, 400, 30), "Tab 鱼篓与装备    Esc 暂停", 18, Muted, TextAnchor.MiddleRight);
        }

        void DrawCrosshair() => Box(new Rect(width * 0.5f - 3, DesignHeight * 0.5f - 3, 6, 6), new Color(1, 1, 1, 0.7f), 3);

        void DrawMessage()
        {
            float alpha = Mathf.Clamp01(MessageSeconds - fishing.MessageAge);
            if (string.IsNullOrEmpty(fishing.Message) || alpha <= 0f) return;
            var rect = new Rect(width * 0.5f - 400, 770, 800, 48);
            Box(rect, Fade(Panel, alpha), 24);
            Label(rect, fishing.Message, 24, new Color(1, 1, 1, alpha), TextAnchor.MiddleCenter);
        }

        void DrawPaused()
        {
            Box(new Rect(0, 0, width, DesignHeight), new Color(0, 0, 0, 0.55f), 0);
            Label(new Rect(0, 460, width, 70), "已暂停操作", 48, Color.white, TextAnchor.MiddleCenter);
            Label(new Rect(0, 535, width, 40), "点击画面继续", 24, Muted, TextAnchor.MiddleCenter);
            if (GUI.Button(new Rect(width * 0.5f - 90, 600, 180, 48), "退出游戏", button))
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
            var card = new Rect(width - 480 + 500 * hidden, 290, 420, 430);
            Box(card, Panel, 14);
            Box(new Rect(card.x, card.y, 6, card.height), color, 0);

            float x = card.x + 34, w = card.width - 64;
            Label(new Rect(x, 308, w, 30), RarityNames[(int)fish.Rarity], 22, color);
            Label(new Rect(x, 338, w, 60), fish.Species.Name, 44, Color.white);
            Row(x, 414, w, "重量", $"{fish.WeightKg:F2} 公斤");
            Row(x, 454, w, "体长", $"{fish.LengthCm:F1} 厘米");
            Row(x, 494, w, "估价", $"{report.Value} {Currency}");
            Row(x, 534, w, "经验", $"+{report.Experience}");

            string badge = report.NewSpecies ? "图鉴新鱼种！" : report.WeightRecord ? "刷新最大重量纪录！" : "";
            Label(new Rect(x, 580, w, 34), badge, 24, Warning);
            string progress = report.LevelsGained > 0 ? "升级！当前 " + fishing.Profile.Level + " 级"
                : report.CertificationBlocked ? "完成考核后才能继续升级" : "";
            Label(new Rect(x, 616, w, 34), progress, 22, Accent);
            Label(new Rect(x, 668, w, 30), "已放进鱼篓    左键 继续", 18, Muted);
        }

        void Row(float x, float y, float w, string name, string value)
        {
            Label(new Rect(x, y, w, 34), name, 22, Muted);
            Label(new Rect(x, y, w, 34), value, 24, Color.white, TextAnchor.MiddleRight);
        }

        // ---- 鱼篓、装备与图鉴 ----

        void DrawMenu()
        {
            Box(new Rect(0, 0, width, DesignHeight), new Color(0, 0, 0, 0.45f), 0);
            var panel = new Rect(width * 0.5f - 560, 180, 1120, 780);
            Box(panel, new Color(0.04f, 0.06f, 0.07f, 0.94f), 14);

            string[] tabs = { "鱼篓", "鱼竿", "鱼线", "渔轮", "鱼饵", "图鉴" };
            int next = GUI.Toolbar(new Rect(panel.x + 30, panel.y + 26, 800, 50), tab, tabs, button);
            if (next != tab)
            {
                tab = next;
                scroll = Vector2.zero;
            }
            Label(new Rect(panel.xMax - 270, panel.y + 26, 240, 50), "Tab 关闭", 20, Muted, TextAnchor.MiddleRight);

            var area = new Rect(panel.x + 30, panel.y + 100, panel.width - 60, panel.height - 130);
            switch (tab)
            {
                case 0: DrawBasket(area); break;
                case 1: DrawGear(area, GearDatabase.Rods); break;
                case 2: DrawGear(area, GearDatabase.Lines); break;
                case 3: DrawGear(area, GearDatabase.Reels); break;
                case 4: DrawGear(area, GearDatabase.Baits); break;
                default: DrawAlbum(area); break;
            }
        }

        void DrawBasket(Rect area)
        {
            const float row = 72f, header = 70f;
            PlayerProfile p = fishing.Profile;
            if (p.Basket.Count == 0)
            {
                Label(area, "鱼篓是空的，钓到的鱼会放在这里", 24, Muted, TextAnchor.MiddleCenter);
                return;
            }

            Label(new Rect(area.x + 20, area.y, 600, 48), $"{p.Basket.Count} 条鱼，共值 {p.BasketValue} {Currency}", 24, Color.white);
            if (GUI.Button(new Rect(area.xMax - 194, area.y, 150, 48), "全部卖出", button))
            {
                p.SellAll();
                fishing.Save();
                return;
            }

            var list = new Rect(area.x, area.y + header, area.width, area.height - header);
            float w = area.width - 24;
            scroll = GUI.BeginScrollView(list, scroll, new Rect(0, 0, w, p.Basket.Count * row));
            int sold = -1;
            for (int i = 0; i < p.Basket.Count; i++)
            {
                // 最近钓到的排在最上面。
                int index = p.Basket.Count - 1 - i;
                CaughtFish fish = p.Basket[index];
                float y = i * row;
                Box(new Rect(0, y, w, row - 10), new Color(1, 1, 1, 0.05f), 8);
                Label(new Rect(20, y, 260, row - 10), FishDatabase.Find(fish.SpeciesId)?.Name ?? "未知的鱼", 24, RarityColors[fish.Rarity]);
                Label(new Rect(290, y, 340, row - 10), $"{fish.WeightKg:F2} 公斤   {fish.LengthCm:F1} 厘米", 20, Color.white);
                Label(new Rect(w - 420, y, 230, row - 10), $"{fish.Price} {Currency}", 22, Warning, TextAnchor.MiddleRight);
                if (GUI.Button(new Rect(w - 170, y + 9, 150, 44), "卖出", button)) sold = index;
            }
            GUI.EndScrollView();
            if (sold < 0) return;
            p.Sell(sold);
            fishing.Save();
        }

        void DrawGear<T>(Rect area, IReadOnlyList<T> items) where T : GearItem
        {
            const float row = 92f;
            PlayerProfile p = fishing.Profile;
            scroll = GUI.BeginScrollView(area, scroll, new Rect(0, 0, area.width - 24, items.Count * row));
            for (int i = 0; i < items.Count; i++)
            {
                GearItem item = items[i];
                float y = i * row, w = area.width - 24;
                bool unlocked = p.Level >= item.UnlockLevel;
                Box(new Rect(0, y, w, row - 10), new Color(1, 1, 1, 0.05f), 8);
                Label(new Rect(20, y + 8, 400, 34), item.Name, 24, unlocked ? Color.white : Muted);
                Label(new Rect(20, y + 42, 640, 30), Describe(item), 18, Muted);

                var action = new Rect(w - 170, y + 17, 150, 48);
                if (!unlocked)
                {
                    Label(action, item.UnlockLevel + " 级解锁", 20, Muted, TextAnchor.MiddleCenter);
                    continue;
                }

                bool equipped = item.Id == p.RodId || item.Id == p.LineId || item.Id == p.ReelId || item.Id == p.BaitId;
                if (equipped) Label(action, "使用中", 20, Accent, TextAnchor.MiddleCenter);
                else if (p.Owns(item))
                {
                    GUI.enabled = !(item is Bait own) || own.Method == p.Rod.Method;
                    if (GUI.Button(action, "使用", button) && p.Equip(item)) Changed();
                    GUI.enabled = true;
                }

                bool sellable = item is Bait ? item.Price > 0 : !p.Owns(item);
                if (!sellable) continue;
                int count = item is Bait ? BaitPack : 1;
                int cost = item.Price * count;
                GUI.enabled = p.Coins >= cost;
                var buy = new Rect(w - 360, y + 17, 175, 48);
                if (GUI.Button(buy, (count > 1 ? "买 " + count + " 个  " : "购买  ") + cost, button) && p.Buy(item, count)) Changed();
                GUI.enabled = true;
            }
            GUI.EndScrollView();
        }

        void Changed()
        {
            fishing.RefreshTackle();
            fishing.Save();
        }

        string Describe(GearItem item)
        {
            switch (item)
            {
                case Rod rod:
                    return $"{(rod.Method == FishingMethod.Float ? "台钓" : "路亚")}   最大鱼重 {rod.MaxFishKg:F0} 公斤   抛投 {rod.CastDistance:F0} 米   控鱼 {rod.Control:F2}";
                case Line line: return $"断线拉力 {line.StrengthKg:F0} 公斤";
                case Reel reel: return $"收线 {reel.Speed:F1} 米/秒   刹车 {reel.Drag * 100f:F0}%";
                case Bait bait:
                    int count = fishing.Profile.BaitCount(bait);
                    return $"{(bait.Method == FishingMethod.Float ? "台钓" : "路亚")}   {RarityNames[(int)bait.Tier]}   库存 {(count == int.MaxValue ? "不限" : count.ToString())}";
                default: return "";
            }
        }

        void DrawAlbum(Rect area)
        {
            const float row = 82f;
            IReadOnlyList<FishSpecies> all = FishDatabase.All;
            scroll = GUI.BeginScrollView(area, scroll, new Rect(0, 0, area.width - 24, all.Count * row));
            for (int i = 0; i < all.Count; i++)
            {
                FishSpecies species = all[i];
                AlbumEntry entry = fishing.Profile.Entry(species.Id);
                float y = i * row, w = area.width - 24;
                Box(new Rect(0, y, w, row - 10), new Color(1, 1, 1, 0.05f), 8);
                string method = species.Method == FishingMethod.Float ? "台钓" : "路亚";
                if (entry == null)
                {
                    Label(new Rect(20, y, 300, row - 10), "？？？", 24, Muted);
                    Label(new Rect(330, y, w - 350, row - 10), $"{method}   {species.MinLevel} 级起出现", 20, Muted);
                    continue;
                }
                Label(new Rect(20, y, 300, row - 10), species.Name, 26, RarityColors[entry.BestRarity]);
                Label(new Rect(330, y, w - 350, row - 10),
                    $"钓获 {entry.Count}   重量 {entry.MinKg:F2}–{entry.MaxKg:F2} 公斤   体长 {entry.MinCm:F0}–{entry.MaxCm:F0} 厘米", 20, Color.white);
            }
            GUI.EndScrollView();
        }

        // ---- 绘制基础 ----

        void Label(Rect rect, string value, int size, Color color, TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            if (string.IsNullOrEmpty(value)) return;
            text.fontSize = size;
            text.alignment = anchor;
            // 投影保证在明亮水面上也能看清。
            text.normal.textColor = text.hover.textColor = new Color(0, 0, 0, color.a * 0.6f);
            GUI.Label(new Rect(rect.x + 1.5f, rect.y + 1.5f, rect.width, rect.height), value, text);
            text.normal.textColor = text.hover.textColor = color;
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

        static Color Fade(Color color, float alpha)
        {
            color.a *= alpha;
            return color;
        }
    }
}
