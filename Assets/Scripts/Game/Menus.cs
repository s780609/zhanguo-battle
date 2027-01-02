using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using Zhanguo.Art;
using Zhanguo.Core;

namespace Zhanguo.Game
{
    /// <summary>主選單、選國家與地圖、編制部隊、戰果。</summary>
    internal sealed partial class Hud
    {
        private const string SiegeText = "用雲梯上牆、衝車撞門，擊潰守軍，或佔住城裡的鼓臺四十五秒。十五分鐘打不下來就算輸。",
            GuardText = "人比對方少，但有城牆可守。守住牆頭和城門，撐十五分鐘或打退敵軍就贏。";
        private const string WoodText = "樹林走得進去：車騎慢一半、衝鋒打折，步兵稍慢，射進去的箭擋掉四成多。";

        private VisualElement menus, page;
        private string pageTitle;
        private string lastPick;
        private void MakeMenus()
        {
            menus = Add(root, new VisualElement());      // 蓋住整個畫面，開著選單時點不到戰場
            Fill(menus);
        }

        private static readonly (string, string)[] How = { ("左鍵、拖框", "選取部隊，Shift 加選，Ctrl+A 全選"), ("點頭上的旗", "點敵人的旗進攻，點自己的旗選隊"), ("右鍵", "移動或進攻，Shift 排多個目的地"), ("連按兩下右鍵", "這一趟用跑的，跑步耗體力"), ("右鍵拖曳", "拉出陣線的寬度和朝向"), ("WASD、QE", "移動、旋轉視角，滾輪縮放，中鍵轉動"), ("1–9", "選隊伍，連按兩下飛過去"), ("空白鍵", "暫停，暫停時也能下令"), ("牌上方的小選項", "選到部隊才出現，按一下開，再按一下關：跑步 R、固守 H、弓弩避敵 F"), ("地上的虛線圈", "弓弩的射程。指著敵人的弓弩隊也看得到"), ("攻城", "點城牆就爬雲梯，點城門就撞門。馬不上牆，等城門開了再進城"), ("援軍", "上方寫著還有幾秒、從哪一邊來，到了就歸你指揮"), ("沒下命令時", "部隊長會自己迎敵、支援友軍，打完歸位"), ("F11", "全螢幕、視窗") };

        private void Rows(VisualElement parent, IEnumerable<(string, string)> rows)
        {
            foreach ((string a, string b) in rows)
            {
                VisualElement r = Row(parent);
                r.style.paddingTop = r.style.paddingBottom = 3;
                Label k = Text(r, a, 15, bold), v = Text(r, b, 15, plain);
                k.style.width = 118;
                k.style.color = Gilt;
                v.style.flexShrink = 1;
                v.style.whiteSpace = WhiteSpace.Normal;
            }
        }

        private Label Para(VisualElement parent, string text, float size = 16, float after = 12)
        {
            Label p = Text(parent, text, size, plain);
            p.style.whiteSpace = WhiteSpace.Normal;
            p.style.marginBottom = after;
            return p;
        }

        /// <summary>換一頁：標題、內文，最底下一排按鈕，第一個是主要動作（右下角），最後一個是返回（左下角，Esc 也是它）。</summary>
        private VisualElement Page(string title, string text, bool small, params (string Text, Action Do)[] buttons) => Page(title, text, small ? 720 : 560, false, buttons);

        private VisualElement Page(string title, string text, float wide, bool low, (string Text, Action Do)[] buttons)
        {
            if (page != null && pageTitle == title) page.Clear();      // 同一頁只是改了選項，不用換頁
            else Turn(title, wide, low);
            escape = buttons[buttons.Length - 1].Do;
            Label h = Text(page, title, wide < 600 ? 42 : 32, serif);
            h.style.color = Gilt;
            h.style.unityTextAlign = TextAnchor.MiddleCenter;
            h.style.marginBottom = 8;
            if (!string.IsNullOrEmpty(text)) Para(page, text);
            VisualElement body = Quiet(page);
            body.style.flexShrink = 0;
            Feet(page, buttons);
            NoOrders();
            return body;
        }

        /// <summary>開著選單時，戰鬥中的介面都收起來。</summary>
        private void NoOrders()
        {
            Show(top, false, .2f);
            Show(hud, false, .2f);
            Visible(info, false);
            OpenCity(null);
        }

        /// <summary>主選單：一卷竹簡，一支一個選項。背後放魏軍走進馬陵道的短片。</summary>
        public void Menu()
        {
            game.Roll();
            Unfurl("戰國", ("realm", RealmMenu), ("theater", game.Venture), ("free", Fresh), ("maling", Story), ("keys", HowTo), ("settings", Settings), ("quit", game.Quit));
        }

        private void Story() => Unfurl("馬陵之戰", ("story-1", null), ("story-2", null), ("story-3", null), ("story-4", null), ("ambush", game.Ambush), ("back", Menu));

        /// <summary>戰鬥停下來，攤開同一卷竹簡。大地圖上打的仗不能重來，只能撤。</summary>
        internal void Halt()
        {
            if (game.Phase != Phase.Play) return;
            game.Controls.Cancel();
            game.Paused = true;
            string away = game.W.Fort?.Holder == 0 || game.AtStake ? "abandon" : "retreat";
            if (game.InClash) Unfurl("暫停", ("resume", Resume), ("keys", HowTo), ("settings", Settings), (away, () => { Resume(); game.RetreatClash(); }));
            else Unfurl("暫停", ("resume", Resume), ("keys", HowTo), ("settings", Settings), ("again", game.Begin), ("leave", Menu));
        }

        /// <summary>選單蓋在打到一半的戰場上，或大地圖上。</summary>
        internal bool Halted => sheet != null && game.Phase != Phase.Title;

        /// <summary>操作說明和設定，主選單和戰鬥中都叫得出來，從哪裡來就回哪裡去。</summary>
        private Action Origin => game.Phase == Phase.Play ? (Action)Halt : game.Phase == Phase.Map ? ShowRealmMenu : Menu;

        private void HowTo()
        {
            (string, string)[] how = game.Phase == Phase.Map ? RealmHow : game.War != null && game.Phase == Phase.Play ? WorldHow : How;
            VisualElement two = Row(Page("操作說明", null, 1000, false, new[] { ("返回", Origin) }));
            for (int i = 0, half = (how.Length + 1) / 2; i < 2; i++)
            {
                VisualElement c = Quiet(two);
                c.style.flexGrow = 1; c.style.flexBasis = 0;
                c.style.marginRight = i == 0 ? 30 : 0;
                Rows(c, how.Skip(i * half).Take(half));
            }
        }

        private void Settings()
        {
            VisualElement b = Page("設定", null, 620, false, new[] { ("返回", Origin) });
            void Pair(string name, string yes, string no, bool now, Action<bool> set)
            {
                VisualElement r = Line(b, name);
                r.style.marginBottom = 8;
                foreach (bool v in new[] { true, false }) Choice(r, v ? yes : no, v == now, null, () => { set(v); game.Save(); Settings(); });
            }
            Pair("音效", "開", "關", game.Sounds.On, v => game.Sounds.On = v);
            Pair("音樂", "開", "關", game.Sounds.Music, v => game.Sounds.Music = v);
            Pair("畫質", "高", "低", game.High, v => game.SetQuality(v));
            bool full = Screen.fullScreen;
            Pair("畫面", "全螢幕", "視窗", wide ?? full, v => { if (v == full) return; wide = v; game.FullScreen(); });
            wide = null;      // 切換要等下一幀才算數，先照按下去的那個畫
            Para(b, "低畫質會關掉調色、樹影和腳邊的密草，畫面不順時再用。F11 也能切換全螢幕。", 14, 0).style.marginTop = 6;
        }

        private bool? wide;

        public void Result(string title, string text, List<(string, string)> rows)
        {
            VisualElement b = Page(title, text, false, ("再打一次", game.Begin), game.Scen.Field ? ("換一場", (Action)Fresh) : ("主選單", Menu));
            Rows(b, rows);
            b.style.marginBottom = 6;
        }

        /// <summary>照目前的選擇重新排出兩軍。</summary>
        private Dictionary<string, int> Muster2(Action then)
        {
            Dictionary<string, int> mine = game.MyArmy();
            game.Load(game.Compose(mine), then);
            game.Save();
            return mine;
        }

        /// <summary>一個選項：竹片；給了國色就是染色的漆塊。on 是現在選的這個。</summary>
        private Button Choice(VisualElement row, string text, bool on, Color? ground, Action click)
        {
            Button b = Btn(row, text, click);
            b.style.flexGrow = 1; b.style.flexBasis = 0;
            b.style.marginLeft = b.style.marginRight = 2;
            b.style.minHeight = 42;
            Pad(b, 0, 2);
            Font(b, serif, ground != null ? 21 : 17);
            ((Key)b).Grain = row.childCount;
            if (!(ground is Color c)) { Slat(b, on); return b; }
            Color dim = c * .5f;
            dim.a = 1;
            ((Key)b).Wear(TrimSheet.Dye, on ? c * 1.15f : dim, on ? c * 1.25f : c, on ? Color.white : new Color(1, 1, 1, .62f));
            b.style.height = 44;
            b.style.borderBottomWidth = 3;
            b.style.borderBottomColor = on ? Gilt : Color.clear;
            return b;
        }

        private VisualElement Line(VisualElement body, string label)
        {
            VisualElement r = Row(body);
            r.style.alignItems = Align.Center;
            r.style.marginBottom = 4;
            Label l = Text(r, label, 16, bold);
            l.style.width = 46;
            l.style.color = Gilt;
            return r;
        }

        /// <summary>重新抽一支敵軍、一張地圖，再進選單。</summary>
        internal void Fresh() { game.Pick.Draw = UnityEngine.Random.Range(1, int.MaxValue); Redraw(); }

        private void Redraw() { game.Pick.Ground = UnityEngine.Random.Range(1, int.MaxValue); Setup(); }

        private void Setup()
        {
            Choice c = game.Pick;
            State a = States.All[c.A], b = States.All[c.B];
            Dictionary<string, int> mine = Muster2(() =>
            {
                Unit u = game.Mine.FirstOrDefault(v => v.Type == a.Elite) ?? game.Mine.First();
                double yaw = Math.PI + .55, k = 5;
                game.Look(u.Cx + Math.Sin(yaw) * k, u.Cz + Math.Cos(yaw) * k, u.T.Cav ? 34 : 27, yaw);
            });

            VisualElement body = Page("自由會戰", null, 1040, false, new (string, Action)[] { ("開戰", game.Begin), ("返回", Menu) });
            void Fit() { if (c.Own && c.Army.Sum(Army.CostOf) > c.Purse(0)) game.SetArmy(null); }      // 錢變少了，裝不下就回到預設編制

            // 上半：兩軍對看，左邊是我、右邊是敵
            VisualElement two = Row(body);
            int rows = Math.Max(2, (Math.Max(mine.Values.Sum(), game.FoeArmy().Values.Sum()) + 7) / 7);      // 加上主將，一排七張
            void Camp(bool own)
            {
                VisualElement half = Quiet(two);
                half.style.flexGrow = 1; half.style.flexBasis = 0;
                half.style.marginRight = own ? 26 : 0;
                State s = own ? a : b;
                VisualElement r = Line(half, own ? "我方" : "敵方");
                foreach (string id in States.Order)
                {
                    Button n = Choice(r, States.All[id].Name, id == (own ? c.A : c.B), Kit.Hex(Palette.Of[id].Ui), () => { ChooseNation(id, own); Setup(); });
                    if (own || id != c.A) continue;
                    n.SetEnabled(false);
                    n.style.opacity = .25f;
                }
                Label p = Para(half, $"{Tint(s.Trait)}　{s.Text}", 14, 4);
                p.style.marginTop = 2;
                p.style.height = 41;
                Dictionary<string, int> army = own ? mine : game.FoeArmy();
                VisualElement cards = Row(half);
                cards.style.flexWrap = Wrap.Wrap;
                cards.style.height = rows * 88;      // 自己會換行的東西，版面會先當成很窄來量，不寫死就留下一大塊空白
                cards.style.alignContent = Align.FlexStart;
                void One(string type, string name, string foot)
                {
                    Card k = MakeCard(cards, own ? c.A : c.B, type, name, 56);
                    Margin(k.Box, 2);
                    k.Foot.text = foot;
                    k.Box.pickingMode = own ? PickingMode.Position : PickingMode.Ignore;
                    if (own) k.Box.clicked += Enlist;
                }
                One(CardSheet.General, s.General, "主將");
                foreach (string t in Army.Roster(own ? c.A : c.B)) for (int i = 0; i < Army.Count(army, t); i++) One(t, Units.Types[t].Name, $"{Army.UnitSize(t)}");
                VisualElement foot = Row(half);
                foot.style.alignItems = Align.Center;
                foot.style.marginTop = 4;
                if (own)
                {
                    Text(foot, $"花了 {Army.CostOf(mine):N0}／{c.Purse(0):N0} 金", 15, bold).style.flexGrow = 1;
                    Btn(foot, "編制部隊", Enlist).style.minWidth = 150;
                    return;
                }
                Label l = Text(foot, "敵將", 16, bold);
                l.style.width = 46;
                l.style.color = Gilt;
                foreach ((Skill v, string name) in new[] { (Skill.Easy, "平庸"), (Skill.Normal, "老練"), (Skill.Hard, "名將") }) Choice(foot, name, v == c.Skill, null, () => { c.Skill = v; Setup(); });
            }
            Camp(true);
            Camp(false);

            // 下半：在哪裡打、怎麼打，左邊是這張戰場的地圖
            Heading(body, "戰場");
            Core.Map map = Core.Map.Of(c.Field);
            VisualElement land = Row(body);
            VisualElement pic = Quiet(land);
            pic.style.width = 182; pic.style.height = 210;
            pic.style.flexShrink = 0;
            pic.style.marginRight = 18;
            Border(pic, 2, Kit.Hex(0x8a6a35));
            Chart(pic, map);
            void Start(bool own)
            {
                VisualElement d = Quiet(pic);      // 兩軍從哪裡出發
                d.style.position = Position.Absolute;
                d.style.left = Length.Percent(36); d.style.width = Length.Percent(28); d.style.height = 9;
                if (own) d.style.bottom = Length.Percent(c.Siege ? 22 : 27); else d.style.top = Length.Percent(c.Siege ? 22 : 27);
                d.style.backgroundColor = Kit.Hex(Palette.Of[own ? c.A : c.B].Ui);
                Border(d, 1, Color.white);
            }
            Start(true); Start(false);
            VisualElement how = Quiet(land);
            how.style.flexGrow = 1; how.style.flexBasis = 0;
            VisualElement modes = Line(how, "打法");
            foreach ((string id, string name) in new[] { ("field", "野戰"), ("storm", "攻城"), ("guard", "守城") }) Choice(modes, name, id == c.Mode, null, () => { c.Mode = id; Fit(); Redraw(); });
            VisualElement maps = Line(how, c.Siege ? "城牆" : "地圖");
            if (c.Siege) foreach ((int v, string name) in new[] { (1, "小城"), (2, "大城"), (3, "國都") }) Choice(maps, name, v == c.Wall, null, () => { c.Wall = v; Fit(); Redraw(); });
            else
            {
                Choice(maps, "隨機", c.Map == Game.Choice.Any, null, () => { c.Map = Game.Choice.Any; Redraw(); });
                foreach (string id in Core.Map.Fields) Choice(maps, Core.Map.All[id].Name, id == c.Map, null, () => { c.Map = id; Redraw(); });
            }
            Btn(maps, "換一張", Redraw).style.marginLeft = 8;
            VisualElement money = Line(how, "軍費");
            foreach (int v in Army.Budgets) Choice(money, $"{v:N0} 金", v == c.Budget, null, () => { c.Budget = v; Fit(); Setup(); });
            VisualElement help = Line(how, "援軍");
            foreach ((int v, string name) in new[] { (0, "沒有"), (1, "我方"), (2, "敵方"), (3, "雙方") }) Choice(help, name, v == c.Relief, null, () => { c.Relief = v; Setup(); });
            Para(how, c.Siege ? $"{Tint($"牆高 {map.Fort.Top:0.#} 公尺")}　{(c.Mode == "storm" ? SiegeText : GuardText)}" : $"{Tint(map.Name)}　{map.Text}{WoodText}", 13.5f, 0);
        }

        private void ChooseNation(string id, bool own)
        {
            Choice c = game.Pick;
            if (!own) { c.B = id; return; }
            if (id == c.B) c.B = c.A;
            if (id != c.A) game.SetArmy(null);
            c.A = id;
        }

        /// <summary>一條小標題，兩邊拉出金線。</summary>
        private void Heading(VisualElement parent, string text)
        {
            VisualElement r = Row(parent);
            r.style.alignItems = Align.Center;
            r.style.marginTop = 6; r.style.marginBottom = 7;
            void Line()
            {
                VisualElement l = Quiet(r);
                l.style.flexGrow = 1; l.style.height = 1;
                l.style.backgroundColor = Gilt;
                l.style.opacity = .5f;
            }
            Line();
            Label t = Text(r, text, 17, serif);
            t.style.color = Gilt;
            t.style.marginLeft = t.style.marginRight = 14;
            Line();
        }

        private static string Stats(string type)
        {
            UnitType u = Units.Types[type];
            return $"{Army.UnitSize(type)} {(u.Big ? "車" : u.Cav ? "騎" : "人")}　攻擊 {u.Atk}　防禦 {u.Def}　減傷 {Math.Round(u.Armor * 100)}%　速度 {u.Speed}{(u.Range > 0 ? $"　射程 {u.Range}" : "")}";
        }

        /// <summary>編制部隊：上排點一張招一隊，下排點一張退掉。</summary>
        private void Enlist()
        {
            Choice c = game.Pick;
            // 鏡頭對著陣後，讓整支軍隊落在面板上方
            Dictionary<string, int> mine = Muster2(() => game.Look(0, game.W.Men.Where(m => m.U.Side == 0).Min(m => m.Z) + 90, 100, 0));
            int left = c.Purse(0) - Army.CostOf(mine), n = mine.Values.Sum();
            State s = States.All[c.A];
            void Change(string t, int d)
            {
                Dictionary<string, int> next = game.MyArmy();
                next[t] = Math.Max(0, Army.Count(next, t) + d);
                game.SetArmy(next);
                lastPick = t;
                Enlist();
            }

            VisualElement body = Page("編制部隊", null, 980, true, new (string, Action)[] { ("完成", Setup), ("預設編制", () => { game.SetArmy(null); lastPick = null; Enlist(); }), ("返回", Setup) });
            Label sum = Para(body, $"剩 {Tint($"{left:N0} 金")}　已編 {Tint($"{n}／{Army.MaxUnits}")} 隊", 17, 0);
            sum.style.unityTextAlign = TextAnchor.MiddleCenter;
            Heading(body, "招募");
            VisualElement hire = Row(body);
            hire.style.justifyContent = Justify.Center;
            Label tip = null;
            void Tell(string t) => tip.text = t == null ? "點上面的牌招一隊，點下面的牌退掉。開戰後步兵排前、弓弩在後、車騎在兩翼，佈陣可以再調。\n " : $"{Tint(Units.Types[t].Name)}　{Units.About[t]}\n{Stats(t)}";
            foreach (string type in Army.Roster(c.A))
            {
                string t = type;
                int have = Army.Count(mine, t);
                Card k = MakeCard(hire, c.A, t, Units.Types[t].Name, 104);
                k.Box.style.marginLeft = k.Box.style.marginRight = 6;
                k.Foot.text = $"{Army.CostOf(t)} 金";
                k.Corner.text = have > 0 ? $"×{have}" : "";
                Font(k.Corner, bold, 16);
                k.Corner.style.backgroundColor = Cinnabar;
                Pad(k.Corner, 0, 5);
                Border(k.Corner, 1, Gilt);
                Round(k.Corner, 9);
                Visible(k.Corner, have > 0);
                bool can = n < Army.MaxUnits && Army.CostOf(t) <= left;      // 錢不夠或滿了：變暗，但還看得清楚是什麼兵
                k.Box.SetEnabled(can);
                k.Box.style.opacity = can ? 1 : .72f;
                if (!can) k.Foot.style.color = Kit.Hex(0xff9a7a);
                k.Box.clicked += () => Change(t, 1);
                k.Box.RegisterCallback<PointerEnterEvent>(_ => { k.Choose(true, false); Tell(t); });
                k.Box.RegisterCallback<PointerLeaveEvent>(_ => k.Choose(false));
            }
            tip = Para(body, "", 14, 0);
            tip.style.marginTop = 9;
            tip.style.minHeight = 40;
            tip.style.unityTextAlign = TextAnchor.MiddleCenter;
            Tell(lastPick != null && Army.Roster(c.A).Contains(lastPick) ? lastPick : null);

            Heading(body, "我的軍隊");
            VisualElement own = Row(body);
            own.style.justifyContent = Justify.Center;
            Card Mine(string type, string name, string foot)
            {
                Card k = MakeCard(own, c.A, type, name, 66);
                k.Box.style.marginLeft = k.Box.style.marginRight = 2;
                k.Foot.text = foot;
                return k;
            }
            Mine(CardSheet.General, s.General, "主將");      // 主將隊不花錢，也不能退
            if (s.Extra) Mine("ji", "後戟", "免費");
            foreach (string type in Army.Roster(c.A))
            {
                string t = type;
                for (int i = 0; i < Army.Count(mine, t); i++)
                {
                    Card k = Mine(t, Units.Types[t].Name, $"{Army.UnitSize(t)} {(Units.Types[t].Big ? "車" : Units.Types[t].Cav ? "騎" : "人")}");
                    k.Box.clicked += () => Change(t, -1);
                    k.Box.RegisterCallback<PointerEnterEvent>(_ => { k.Choose(true, false); k.Foot.text = "退掉"; Tell(t); });
                    k.Box.RegisterCallback<PointerLeaveEvent>(_ => { k.Choose(false); k.Foot.text = $"{Army.UnitSize(t)} {(Units.Types[t].Big ? "車" : Units.Types[t].Cav ? "騎" : "人")}"; });
                }
            }
            for (int i = n; i < Army.MaxUnits; i++)      // 還能編幾隊
            {
                VisualElement e = Quiet(own);
                e.style.width = 58; e.style.height = 66;      // 和牌身一樣大的空位
                e.style.marginLeft = e.style.marginRight = 6;
                e.style.marginTop = StyleKeyword.Auto; e.style.marginBottom = 2;
                e.style.backgroundColor = Kit.Hex(0x0e0907, .5f);
                Border(e, 1, Rim);
                Round(e, 5);
            }
        }

        /// <summary>自動檢查用：直接打開編制頁。</summary>
        internal void ShowEnlist() => Enlist();
    }
}
