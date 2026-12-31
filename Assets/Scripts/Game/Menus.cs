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
        private const string WoodText = "樹林走得進去：車騎慢一半、衝鋒打折，步兵稍慢，射進去的箭擋掉四成多。";

        private VisualElement menus, page;
        private string lastPick;
        private Button go;      // 這一頁的主要動作

        private void MakeMenus()
        {
            menus = Add(root, new VisualElement());
            Fill(menus);
            menus.style.alignItems = Align.Center;
            menus.style.justifyContent = Justify.FlexEnd;
            Pad(menus, 16, 16);
            page = Quiet(menus);
            page.style.width = Length.Percent(100); page.style.maxWidth = 460;
        }

        private static readonly (string, string)[] How = { ("左鍵、拖框", "選取部隊，Shift 加選，Ctrl+A 全選"), ("點頭上的旗", "點敵人的旗進攻，點自己的旗選隊"), ("右鍵", "移動或進攻，Shift 排多個目的地"), ("連按兩下右鍵", "用跑的。R 鍵切換走和跑，跑步耗體力"), ("右鍵拖曳", "拉出陣線的寬度和朝向"), ("WASD、QE", "移動、旋轉視角，滾輪縮放，中鍵轉動"), ("1–9", "選隊伍，連按兩下飛過去"), ("空白鍵、H", "暫停，固守"), ("F11", "全螢幕、視窗") };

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
            Rows(b, How);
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
            page.Clear();
            menus.style.backgroundImage = small ? Fade(.22f, .88f, .4f) : Fade(.25f, .82f, .6f);
            float size = small ? 34 : 68;
            Label h = Text(page, title, size, serif);
            h.style.marginBottom = small ? 6 : 10;
            if (!string.IsNullOrEmpty(text)) Para(page, text);
            VisualElement body = Quiet(page);
            body.style.flexShrink = 0;
            for (int i = 0; i < buttons.Length; i++)
            {
                Button b = Btn(page, buttons[i].Text, buttons[i].Do);
                b.style.marginTop = 8;
                if (i > 0) continue;
                go = b;
                b.style.backgroundColor = Cinnabar;
                Border(b, 1, Kit.Hex(0xf08a5c));
                b.style.fontSize = 19;
                b.style.minHeight = 52;
            }
            Switch("音效", () => game.Sounds.On, v => game.Sounds.On = v);
            Switch("音樂", () => game.Sounds.Music, v => game.Sounds.Music = v);
            Visible(menus, true);
            Visible(top, false);
            Visible(hud, false);
            Visible(info, false);
            Visible(keys, false);
            return body;
        }

        private void Switch(string name, Func<bool> now, Action<bool> set)
        {
            Button b = null;
            void Text() => b.text = $"{name}：{(now() ? "開" : "關")}";
            b = Btn(page, "", () => { set(!now()); game.Save(); Text(); });
            b.style.marginTop = 8;
            b.style.backgroundColor = Color.clear;
            Text();
        }

        private void Note(string more = "")
        {
            Label n = Para(page, "兩軍人數是縮小後的遊戲設定，不是史料數字。" + more, 13, 0);
            n.style.marginTop = 10;
            n.style.opacity = .75f;
        }

        public void Menu()
        {
            game.Load(Army.Maling(), () => game.Look(2, -66, 62, .55));
            VisualElement b = Page("戰國", null, false, ("自由會戰", Fresh), ("馬陵之戰", Story), ("離開遊戲", game.Quit));
            Rows(b, How);
            b.style.marginBottom = 6;
            Note("第 " + Application.version + " 版。音效和音樂改自 0 A.D.（Wildfire Games），授權 CC BY-SA 3.0。");
        }

        private void Story()
        {
            Page("馬陵之戰", "公元前 341 年，魏將龐涓率精銳日夜追趕齊軍，黃昏時走進馬陵山道。你指揮孫臏埋伏在兩側的齊軍。等他們走得夠深，再下令放箭。", false, ("開始埋伏", game.Begin), ("返回", Menu));
            Note();
        }

        public void Result(string title, string text, List<(string, string)> rows)
        {
            VisualElement b = Page(title, text, false, ("再打一次", game.Begin), game.Scen.Field ? ("換一場", (Action)Fresh) : ("主選單", Menu));
            Rows(b, rows);
            b.style.marginBottom = 6;
        }

        /// <summary>按了開戰，可是戰場還沒準備好。</summary>
        public void Wait() { go.text = "準備中…"; Enable(go, false); }

        /// <summary>照目前的選擇重新排出兩軍。</summary>
        private Dictionary<string, int> Muster2(Action then)
        {
            Dictionary<string, int> mine = game.MyArmy();
            Scenario sc = Army.Field(game.Pick.A, game.Pick.B, game.Pick.Map, game.Pick.Budget, mine, game.FoeArmy());
            sc.Skill = game.Pick.Skill;
            game.Load(sc, then);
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

        /// <summary>重新抽一支敵軍，再進選單。</summary>
        private void Fresh() { game.Pick.Draw = UnityEngine.Random.Range(1, int.MaxValue); Setup(); }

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
            VisualElement maps = Line(body, "地圖");
            foreach (string id in Core.Map.Fields) Choice(maps, Core.Map.All[id].Name, id == c.Map, null, () => { c.Map = id; Setup(); });
            Para(body, Core.Map.All[c.Map].Text + WoodText, 14, 9).style.marginTop = 4;
            VisualElement money = Line(body, "軍費");
            foreach (int v in Army.Budgets)
                Choice(money, $"{v:N0} 金", v == c.Budget, null, () =>
                {
                    c.Budget = v;
                    if (c.Own && c.Army.Sum(Army.CostOf) > v) game.SetArmy(null);
                    Setup();
                });
            VisualElement hard = Line(body, "敵將");
            foreach ((Skill v, string name) in new[] { (Skill.Easy, "平庸"), (Skill.Normal, "老練"), (Skill.Hard, "名將") }) Choice(hard, name, v == c.Skill, null, () => { c.Skill = v; Setup(); });
            string list = Listing(c.A, mine);
            Para(body, (list.Length > 0 ? list : "只帶主將隊") + $"。花了 {Army.CostOf(mine):N0} 金。\n敵軍用同樣的軍費：{Listing(c.B, game.FoeArmy())}。", 14, 2).style.marginTop = 4;
        }

        private void ChooseNation(string id, bool own)
        {
            Choice c = game.Pick;
            if (!own) { c.B = id; return; }
            if (id == c.B) c.B = c.A;
            if (id != c.A) game.SetArmy(null);
            c.A = id;
        }

        private void Enlist()
        {
            Choice c = game.Pick;
            // 鏡頭對著陣後，讓整支軍隊落在面板上方
            Dictionary<string, int> mine = Muster2(() => game.Look(0, game.W.Men.Where(m => m.U.Side == 0).Min(m => m.Z) + 90, 100, 0));
            int left = c.Budget - Army.CostOf(mine), n = mine.Values.Sum();
            State s = States.All[c.A];

            VisualElement body = Page("編制部隊", null, true, ("完成", Setup), ("預設編制", () => { game.SetArmy(null); lastPick = null; Enlist(); }));
            Para(body, $"剩 {Tint($"{left:N0} 金")}，已編 {Tint($"{n}／{Army.MaxUnits}")} 隊。{s.General}的主將隊不花錢{(s.Extra ? "，另有一隊不花錢的後戟" : "")}。", 14, 8);
            foreach (string t in Army.Roster(c.A))
            {
                UnitType u = Units.Types[t];
                int have = Army.Count(mine, t);
                VisualElement r = Row(body);
                r.style.alignItems = Align.Center;
                r.style.marginBottom = 3;
                Label name = Text(r, u.Name, 17, bold);
                name.style.width = 44;
                if (t == s.Elite) name.style.color = Gilt;
                Label about = Text(r, $"{Army.CostOf(t)} 金・{Army.UnitSize(t)} {(u.Big ? "車" : u.Cav ? "騎" : "人")}", 13, plain);
                about.style.flexGrow = 1;
                about.style.opacity = .8f;
                void Step(string text, int d, bool on)
                {
                    Button b = Btn(r, text, () =>
                    {
                        Dictionary<string, int> next = game.MyArmy();
                        next[t] = Math.Max(0, Army.Count(next, t) + d);
                        game.SetArmy(next);
                        lastPick = t;
                        Enlist();
                    });
                    b.style.width = 44;
                    b.style.minHeight = 34;
                    b.style.fontSize = 20;
                    Pad(b, 0, 0);
                    Enable(b, on);
                }
                Step("−", -1, have > 0);
                Label count = Text(r, have.ToString(), 18, bold);
                count.style.width = 40;
                count.style.unityTextAlign = TextAnchor.MiddleCenter;
                Step("＋", 1, n < Army.MaxUnits && Army.CostOf(t) <= left);
            }
            Label tip = Para(body, lastPick != null && Army.Roster(c.A).Contains(lastPick) ? $"{Tint(Units.Types[lastPick].Name)}　{Units.About[lastPick]}" : "點加減號配兵。開戰後步兵排前、弓弩在後、車騎在兩翼，佈陣可以再調。", 14, 2);
            tip.style.marginTop = 8;
            tip.style.minHeight = 41;
        }
    }
}
