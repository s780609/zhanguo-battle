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

        private static readonly Color Vermilion = Kit.Hex(0xa42e1a);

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

        private void ShowKeys()
        {
            bool on = keys.resolvedStyle.display == DisplayStyle.None;
            Visible(keys, on);
            keys.Clear();
            VisualElement b = Quiet(keys);
            b.style.width = Length.Percent(100); b.style.maxWidth = 430;
            b.style.backgroundColor = Kit.Hex(0x1b0f0e, .95f);
            Pad(b, 12, 16);
            Round(b, 8);
            Rows(b, game.War != null ? WorldHow : How);
        }

        private Label Para(VisualElement parent, string text, float size = 16, float after = 12)
        {
            Label p = Text(parent, text, size, plain);
            p.style.whiteSpace = WhiteSpace.Normal;
            p.style.marginBottom = after;
            return p;
        }

        /// <summary>換一頁：標題、內文，下面一排按鈕，第一個是主要動作。</summary>
        private VisualElement Page(string title, string text, bool small, params (string Text, Action Do)[] buttons)
        {
            if (page != null && pageTitle == title) page.Clear();      // 同一頁只是改了選項，不用換頁
            else Turn(title, small);
            float size = small ? 34 : 68;
            Label h = Text(page, title, size, serif);
            h.style.marginBottom = small ? 6 : 10;
            if (!string.IsNullOrEmpty(text)) Para(page, text);
            VisualElement body = Quiet(page);
            body.style.flexShrink = 0;
            VisualElement pair = null;
            for (int i = 0; i < buttons.Length; i++)
            {
                bool half = small && i > 0 && (i % 2 == 0 || i + 1 < buttons.Length);      // 小頁的次要按鈕兩個一排
                if (half && i % 2 == 1) pair = Row(page);
                Button b = Btn(half ? pair : page, buttons[i].Text, buttons[i].Do);
                b.style.marginTop = 8;
                if (half) { b.style.flexGrow = 1; b.style.flexBasis = 0; if (i % 2 == 0) b.style.marginLeft = 8; }
                if (i > 0) continue;
                b.style.backgroundColor = Cinnabar;
                Border(b, 1, Kit.Hex(0xf08a5c));
                b.style.fontSize = 19;
                b.style.minHeight = 52;
            }
            VisualElement tones = Row(page);      // 兩個開關並排，選項多的頁才放得下
            tones.style.marginTop = 8;
            Switch(tones, "音效", () => game.Sounds.On, v => game.Sounds.On = v);
            Switch(tones, "音樂", () => game.Sounds.Music, v => game.Sounds.Music = v).style.marginLeft = 8;
            NoOrders();
            return body;
        }

        /// <summary>開著選單時，戰鬥中的介面都收起來。</summary>
        private void NoOrders()
        {
            Show(top, false, .2f);
            Show(hud, false, .2f);
            Visible(info, false);
            Visible(keys, false);
            OpenCity(null);
        }

        private Button Switch(VisualElement on, string name, Func<bool> now, Action<bool> set)
        {
            Button b = null;
            void Text() => b.text = $"{name}：{(now() ? "開" : "關")}";
            b = Btn(on, "", () => { set(!now()); game.Save(); Text(); });
            b.style.flexGrow = 1; b.style.flexBasis = 0;
            b.style.backgroundColor = Color.clear;
            Text();
            return b;
        }

        /// <summary>主選單：一卷竹簡，一支一個選項。背後放魏軍走進馬陵道的短片。</summary>
        public void Menu()
        {
            game.Roll();
            Unfurl("戰國", ("realm", RealmMenu), ("theater", game.Venture), ("free", Fresh), ("maling", Story), ("motto", null), ("keys", HowTo), ("quit", game.Quit));
        }

        private void Story() => Unfurl("馬陵之戰", ("story-1", null), ("story-2", null), ("story-3", null), ("story-4", null), ("ambush", game.Ambush), ("back", Menu));

        /// <summary>操作說明：一塊漆板，和竹簡旁的題板同樣的框。</summary>
        private void HowTo()
        {
            Leave();
            pageTitle = "操作說明";
            sheet = Quiet(menus);
            Fill(sheet);
            sheet.style.alignItems = Align.Center;
            sheet.style.justifyContent = Justify.Center;
            sheet.style.backgroundColor = new Color(0, 0, 0, .34f);
            page = Quiet(sheet);
            page.style.backgroundColor = Kit.Hex(0x1c100d, .95f);
            page.style.width = 620;
            Border(page, 2, Vermilion);
            Round(page, 7);
            Pad(page, 5, 5);
            VisualElement inner = Quiet(page);
            Border(inner, 1, Vermilion);
            Round(inner, 4);
            Pad(inner, 16, 30);
            Label h = Text(inner, "操作說明", 32, serif);
            h.style.color = Gilt;
            h.style.unityTextAlign = TextAnchor.MiddleCenter;
            h.style.marginBottom = 8;
            Rows(inner, How);
            Button b = Btn(inner, "返回", Menu);
            b.style.marginTop = 14;
            b.style.width = 200;
            b.style.alignSelf = Align.Center;
            Show(sheet, true, .3f);
            Show(page, true, .34f, false, 22);
            NoOrders();
        }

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

        private Button Choice(VisualElement row, string text, bool on, Color? ground, Action click)
        {
            Button b = Btn(row, text, click);
            b.style.flexGrow = 1; b.style.flexBasis = 0;
            b.style.marginLeft = b.style.marginRight = 2;
            Pad(b, 0, 0);
            Font(b, ground != null ? serif : bold, ground != null ? 20 : 16);
            b.style.color = on && ground == null ? Lacquer : Color.white;
            b.style.backgroundColor = ground ?? (on ? Gilt : Lacquer2);
            Border(b, 2, on ? Color.white : Color.clear);
            return b;
        }

        private VisualElement Line(VisualElement body, string label)
        {
            VisualElement r = Row(body);
            r.style.alignItems = Align.Center;
            Text(r, label, 16, bold).style.width = 42;
            return r;
        }

        /// <summary>重新抽一支敵軍、一張地圖，再進選單。</summary>
        internal void Fresh() { game.Pick.Draw = UnityEngine.Random.Range(1, int.MaxValue); Redraw(); }

        private void Redraw() { game.Pick.Ground = UnityEngine.Random.Range(1, int.MaxValue); Setup(); }

        private static string Listing(string id, Dictionary<string, int> army) => string.Join("、", Army.Roster(id).Where(t => Army.Count(army, t) > 0).Select(t => $"{Units.Types[t].Name} {army[t]}"));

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

            VisualElement body = Page("自由會戰", null, true, ("開戰", game.Begin), ("編制部隊", Enlist), ("返回", Menu));
            void Nations(string label, bool own)
            {
                VisualElement r = Line(body, label);
                foreach (string id in States.Order)
                {
                    Button n = Choice(r, States.All[id].Name, id == (own ? c.A : c.B), Kit.Hex(Palette.Of[id].Ui), () => { ChooseNation(id, own); Setup(); });
                    if (own || id != c.A) continue;
                    n.SetEnabled(false);
                    n.style.opacity = .25f;
                }
                State s = own ? a : b;
                Label p = Para(body, $"{Tint(s.Trait)}　{s.Text}", 14, 9);
                p.style.marginTop = 4;
                p.style.minHeight = 41;
            }
            Nations("我方", true);
            Nations("敵方", false);
            void Fit() { if (c.Own && c.Army.Sum(Army.CostOf) > c.Purse(0)) game.SetArmy(null); }      // 錢變少了，裝不下就回到預設編制
            VisualElement modes = Line(body, "打法");
            foreach ((string id, string name) in new[] { ("field", "野戰"), ("storm", "攻城"), ("guard", "守城") }) Choice(modes, name, id == c.Mode, null, () => { c.Mode = id; Fit(); Redraw(); });
            modes.style.marginBottom = 6;
            VisualElement maps = Line(body, c.Siege ? "城牆" : "地圖");
            if (c.Siege) foreach ((int v, string name) in new[] { (1, "小城"), (2, "大城"), (3, "國都") }) Choice(maps, name, v == c.Wall, null, () => { c.Wall = v; Fit(); Redraw(); });
            else
            {
                Choice(maps, "隨機", c.Map == Game.Choice.Any, null, () => { c.Map = Game.Choice.Any; Redraw(); });
                foreach (string id in Core.Map.Fields) Choice(maps, Core.Map.All[id].Name, id == c.Map, null, () => { c.Map = id; Redraw(); });
            }
            Core.Map map = Core.Map.Of(c.Field);
            VisualElement drawn = Row(body);
            drawn.style.alignItems = Align.Center;
            Label about = Para(drawn, c.Siege ? $"{Tint($"牆高 {map.Fort.Top:0.#} 公尺")}　{(c.Mode == "storm" ? SiegeText : GuardText)}" : $"{Tint(map.Name)}　{map.Text}{WoodText}", 14, 9);
            about.style.marginTop = 4;
            about.style.flexGrow = about.style.flexShrink = 1;
            about.style.flexBasis = 0;
            Button other = Btn(drawn, "換一張", Redraw);
            other.style.marginLeft = 8;
            other.style.flexShrink = 0;
            VisualElement money = Line(body, "軍費");
            foreach (int v in Army.Budgets)
                Choice(money, $"{v:N0} 金", v == c.Budget, null, () =>
                {
                    c.Budget = v;
                    Fit();
                    Setup();
                });
            VisualElement hard = Line(body, "敵將");
            foreach ((Skill v, string name) in new[] { (Skill.Easy, "平庸"), (Skill.Normal, "老練"), (Skill.Hard, "名將") }) Choice(hard, name, v == c.Skill, null, () => { c.Skill = v; Setup(); });
            VisualElement help = Line(body, "援軍");
            foreach ((int v, string name) in new[] { (0, "沒有"), (1, "我方"), (2, "敵方"), (3, "雙方") }) Choice(help, name, v == c.Relief, null, () => { c.Relief = v; Setup(); });
            string list = Listing(c.A, mine);
            Para(body, (list.Length > 0 ? list : "只帶主將隊") + $"。花了 {Army.CostOf(mine):N0} 金。\n" + (c.Siege ? $"{(c.Mode == "guard" ? "攻城的敵軍" : "守城的敵軍")}軍費 {c.Purse(1):N0} 金" : "敵軍用同樣的軍費") + $"：{Listing(c.B, game.FoeArmy())}。", 14, 2).style.marginTop = 4;
        }

        private void ChooseNation(string id, bool own)
        {
            Choice c = game.Pick;
            if (!own) { c.B = id; return; }
            if (id == c.B) c.B = c.A;
            if (id != c.A) game.SetArmy(null);
            c.A = id;
        }

        /// <summary>橫的寬頁：標題列右邊寫 note，按鈕排成一列。給部隊牌用。</summary>
        private VisualElement Board(string title, string note, params (string Text, Action Do)[] buttons)
        {
            if (page != null && pageTitle == title) page.Clear(); else Turn(title, true);
            page.style.maxWidth = 900;
            VisualElement head = Row(page);
            head.style.justifyContent = Justify.SpaceBetween;
            head.style.alignItems = Align.FlexEnd;
            head.style.marginBottom = 8;
            Text(head, title, 32, serif);
            Text(head, note, 17, bold).style.marginBottom = 5;
            VisualElement body = Quiet(page);
            body.style.flexShrink = 0;
            VisualElement acts = Row(page);
            acts.style.justifyContent = Justify.Center;
            acts.style.marginTop = 10; acts.style.marginBottom = 4;
            for (int i = 0; i < buttons.Length; i++)
            {
                Button b = Btn(acts, buttons[i].Text, buttons[i].Do);
                b.style.width = 190;
                b.style.marginLeft = b.style.marginRight = 6;
                if (i > 0) continue;
                b.style.backgroundColor = Cinnabar;
                Border(b, 1, Kit.Hex(0xf08a5c));
            }
            return body;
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

            VisualElement body = Board("編制部隊", $"剩 {Tint($"{left:N0} 金")}　已編 {Tint($"{n}／{Army.MaxUnits}")} 隊", ("完成", Setup), ("預設編制", () => { game.SetArmy(null); lastPick = null; Enlist(); }));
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
