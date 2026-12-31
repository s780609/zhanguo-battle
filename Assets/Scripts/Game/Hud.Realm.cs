using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using Zhanguo.Art;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;

namespace Zhanguo.Game
{
    /// <summary>大地圖的介面：上方國情、左側城或軍隊、城名、各種表單。命令一律交給 World，被拒時把它給的理由照著說。</summary>
    internal sealed partial class Hud
    {
        private VisualElement realm, signs, crown, side, sheetBack, sheetBox;
        private Label crownText, purse, realmSay, hint;
        private Button endSeason;
        private float sayLeft;
        private readonly Dictionary<int, Sign> townSigns = new Dictionary<int, Sign>();
        private readonly Dictionary<int, Label> hostSigns = new Dictionary<int, Label>();
        private Vector2? point;
        private bool confirmed;
        private int sure = -1;      // 解散要按兩次，第一次記住是哪一隊

        private sealed class Sign { public Label Box; public Vector2 At; public bool On; public string Realm; }

        private World Era => game.Era;
        private string Me => game.Era.Player;

        /// <summary>有表單蓋在地圖上，要先處理。</summary>
        public bool Modal => sheetBack.style.display == DisplayStyle.Flex;

        /* ---- 建立 ---- */

        private void MakeRealm()
        {
            realm = Quiet(root);
            Fill(realm);
            VisualElement land = Add(realm, new VisualElement());      // 收所有沒點到介面的指標
            Fill(land);
            Vector2 from = default, last = default;
            int held = -1;
            bool dragged = false;
            land.RegisterCallback<PointerDownEvent>(e =>
            {
                if (!game.OnMap || held >= 0) return;
                held = e.button; from = last = e.position; dragged = false;
                land.CapturePointer(e.pointerId);
            });
            void Up(int pointer, Vector2 at)
            {
                int was = held;
                held = -1;
                land.ReleasePointer(pointer);
                if (dragged || was < 0 || !game.OnMap || Modal) return;
                if (was == 0) game.MapPick(at); else if (was == 1) game.MapOrder(at);
            }
            land.RegisterCallback<PointerMoveEvent>(e =>
            {
                Vector2 at = e.position;
                point = at;
                if (held < 0) return;
                if (!dragged && (at - from).magnitude < 5) return;
                dragged = true;
                if (held == 2) game.Bird.Turn(at.x - last.x, at.y - last.y);
                last = at;
                if ((e.pressedButtons & 1 << held) == 0) Up(e.pointerId, at);
            });
            land.RegisterCallback<PointerUpEvent>(e => { if (e.button == held) Up(e.pointerId, e.position); });
            land.RegisterCallback<PointerCancelEvent>(_ => held = -1);
            land.RegisterCallback<PointerLeaveEvent>(_ => point = null);
            land.RegisterCallback<WheelEvent>(e => game.MapWheel(e.localMousePosition, e.delta.y));

            signs = Quiet(realm);
            Fill(signs);
            signs.style.overflow = Overflow.Hidden;

            crown = Row(realm);
            crown.pickingMode = PickingMode.Position;
            crown.style.position = Position.Absolute;
            crown.style.left = crown.style.right = crown.style.top = 0;
            crown.style.alignItems = Align.Center;
            crown.style.backgroundColor = Glass;
            crown.style.borderBottomWidth = 2;
            crown.style.borderBottomColor = Rim;
            Pad(crown, 6, 14);
            crownText = Text(crown, "", 20, serif);
            crownText.style.color = Gilt;
            purse = Text(crown, "", 16, plain);
            purse.style.marginLeft = 26;
            purse.style.flexGrow = 1;
            void Tool(string text, Action click)
            {
                Button b = Btn(crown, text, () => { if (game.OnMap) click(); });
                b.style.minHeight = 36;
                b.style.marginLeft = 6;
            }
            Tool("列國", ShowRealms);
            Tool("大事", ShowNews);
            Tool("操作說明", ShowRealmKeys);
            Tool("選單", ShowRealmMenu);

            side = Add(realm, new VisualElement());
            side.style.position = Position.Absolute;
            side.style.left = 12; side.style.top = 64; side.style.width = 348;
            side.style.backgroundColor = Glass;
            Border(side, 1, Rim);
            Round(side, 6);
            side.style.overflow = Overflow.Hidden;

            endSeason = Btn(realm, "結束這一季", AskEndSeason);
            endSeason.style.position = Position.Absolute;
            endSeason.style.right = 18; endSeason.style.bottom = 18;
            endSeason.style.backgroundColor = Cinnabar;
            Border(endSeason, 1, Kit.Hex(0xf08a5c));
            endSeason.style.fontSize = 20;
            endSeason.style.minHeight = 56;
            endSeason.style.width = 210;

            realmSay = Text(realm, "", 16, plain);
            realmSay.style.position = Position.Absolute;
            realmSay.style.left = Length.Percent(30); realmSay.style.right = Length.Percent(30); realmSay.style.top = 66;
            realmSay.style.backgroundColor = Kit.Hex(0x1b0f0e, .9f);
            realmSay.style.whiteSpace = WhiteSpace.Normal;
            realmSay.style.unityTextAlign = TextAnchor.MiddleCenter;
            Round(realmSay, 6);
            Pad(realmSay, 8, 14);
            hint = Text(realm, "", 14, bold);
            hint.style.position = Position.Absolute;
            hint.style.left = hint.style.top = 0;
            hint.style.backgroundColor = Kit.Hex(0x140b0a, .84f);
            Round(hint, 4);
            Pad(hint, 4, 8);

            sheetBack = Add(realm, new VisualElement());
            Fill(sheetBack);
            sheetBack.style.backgroundColor = Kit.Hex(0x0c0605, .35f);
            sheetBack.style.alignItems = Align.Center;
            sheetBack.style.justifyContent = Justify.Center;
            sheetBox = Add(sheetBack, new VisualElement());
            sheetBox.style.backgroundColor = Kit.Hex(0x1b0f0e, .96f);
            sheetBox.style.maxHeight = Length.Percent(86);
            Border(sheetBox, 2, Rim);
            Round(sheetBox, 8);
            Pad(sheetBox, 16, 22);
            Visible(sheetBack, false);
            Visible(realm, false);
        }

        public void RealmOn(bool on)
        {
            Visible(realm, on);
            Visible(tagLayer, !on);
            if (!on) return;
            fadings.RemoveAll(f => f.E == top || f.E == hud);
            foreach (VisualElement e in new[] { top, hud, info, keys, box }) Visible(e, false);
            CloseSheet();
            side.Clear();
            Visible(side, false);
            RealmSay(null);
        }

        public void CloseMenus() => NoPages();

        /// <summary>切換畫面：去大地圖或回選單時只寫國號和一行字。</summary>
        public void Drape(string text, params string[] realms)
        {
            veilArms.Clear();
            foreach (string id in realms)
            {
                VisualElement b = Quiet(veilArms);
                b.style.width = b.style.height = 104;
                b.style.marginLeft = b.style.marginRight = 14;
                b.style.backgroundColor = Kit.Hex(RealmProps.Dye(id));
                b.style.alignItems = Align.Center;
                b.style.justifyContent = Justify.Center;
                Border(b, 2, Gilt);
                Round(b, 6);
                Label l = Text(b, Lords.Name(id), Lords.Name(id).Length > 1 ? 42 : 62, serif);
                l.style.color = Color.white;
            }
            veilPlace.text = text;
            (string what, string does) = RealmHow[UnityEngine.Random.Range(0, RealmHow.Length)];
            veilTip.text = $"{Tint(what)}　{does}";
            foreach (VisualElement e in veil.Children()) e.style.visibility = Visibility.Visible;
        }

        private static readonly (string, string)[] RealmHow =
        {
            ("左鍵", "選城或軍隊"), ("右鍵", "選到的軍隊走過去；點敵軍進攻，點敵城圍城，圍住後再點是強攻"), ("金線", "這一季走得到的範圍，偏紅的地方一進去就會被敵人纏住"),
            ("WASD、QE", "移動、旋轉視角，滾輪縮放，中鍵轉動"), ("Tab", "下一支還沒動的軍隊"), ("Enter", "結束這一季"), ("宣戰", "要等下一季才能動手。沒有開戰不能進大國的地界"),
            ("山路與樹林", "走得慢。高山過不去，只能走隘口；大河要從渡口過"), ("圍城", "城裡的糧食吃完，守軍就得出城決戰或開城投降"), ("稱霸", "佔 16 座城，其中有自己和另外兩國的都城，連續四季"),
        };

        /* ---- 每幀 ---- */

        public void RealmFrame()
        {
            if ((sayLeft -= Time.unscaledDeltaTime) <= 0) Visible(realmSay, false);
            Signs();
            string h = point != null && game.OnMap && !Modal ? game.Hint(point.Value) : null;
            Visible(hint, h != null);
            if (h != null)
            {
                hint.text = h;
                hint.style.translate = new Translate(point.Value.x + 18, point.Value.y + 14);
            }
            endSeason.text = game.Thinking ? (Era.Turn > 0 && Era.Turn <= Era.Realms.Count ? $"{Lords.Name(Era.Realms[Era.Turn - 1].Id)}正在行動" : "行動中") : "結束這一季";
            Enable(endSeason, !game.Thinking);
        }

        public void RealmSay(string text)
        {
            sayLeft = text == null ? 0 : 4.5f;
            realmSay.text = text ?? "";
            Visible(realmSay, text != null);
        }

        /// <summary>城名貼在城下面。擠在一起時都城優先，拉遠時只留都城和自己的城。</summary>
        private void Signs()
        {
            float d = (float)game.Bird.D;
            var taken = new List<Rect>();
            foreach (Town t in Era.Towns.OrderByDescending(t => (t.Place == game.PickedTown ? 4 : 0) + (Atlas.Places[t.Place].Kind == PlaceKind.Capital ? 2 : 0) + (t.Realm == Me ? 1 : 0)).ThenBy(t => t.Place))
            {
                if (!townSigns.TryGetValue(t.Place, out Sign s))
                {
                    townSigns[t.Place] = s = new Sign { Box = Text(signs, t.Name, 15, bold) };
                    s.Box.style.position = Position.Absolute;
                    s.Box.style.left = s.Box.style.top = 0;
                    s.Box.style.color = Color.white;
                    s.Box.style.unityTextAlign = TextAnchor.MiddleCenter;
                    Pad(s.Box, 1, 7);
                    Round(s.Box, 3);
                }
                if (s.Realm != t.Realm) { s.Realm = t.Realm; s.Box.style.backgroundColor = Kit.Hex(RealmProps.Dye(t.Realm), .9f); }
                Place p = Atlas.Places[t.Place];
                bool capital = p.Kind == PlaceKind.Capital, siege = Era.Besieged(t);
                s.Box.text = siege ? $"{t.Name}　圍，糧 {t.Stores} 季" : t.Name;
                Border(s.Box, 1, t.Place == game.PickedTown ? Color.white : siege ? Kit.Hex(0xff6a3a) : capital ? Gilt : Color.clear);
                s.On = game.OnScreen(game.View.At(p.X, p.Z + 7), out s.At) && s.At.y > 50 && (d < 900 || capital || t.Realm == Me || siege);
                float wide = 16 * s.Box.text.Length + 16;
                var r = new Rect(s.At.x - wide / 2, s.At.y, wide, 24);
                if (s.On && taken.Any(o => o.Overlaps(r))) s.On = false;
                if (s.On) taken.Add(r);
                Visible(s.Box, s.On);
                if (!s.On) continue;
                s.Box.style.translate = new Translate(s.At.x - (float.IsNaN(s.Box.resolvedStyle.width) ? wide : s.Box.resolvedStyle.width) / 2, s.At.y);
            }
            // 人數寫在軍旗底下，不蓋住旗面。壓到城名或別的人數就挪到它右邊同一排
            var seen = new HashSet<int>();
            foreach ((int id, Vector2 at, bool on) in game.View.Banners.Select(b => { bool ok = game.OnScreen(b.Foot, out Vector2 p); return (b.Host, At: p, On: ok && d < 760 && p.y > 50); }).OrderBy(b => b.At.x))
            {
                Host h = Era.Find(id);
                if (h == null) continue;
                seen.Add(id);
                if (!hostSigns.TryGetValue(id, out Label l))
                {
                    hostSigns[id] = l = Text(signs, "", 13, bold);
                    l.style.position = Position.Absolute;
                    l.style.left = l.style.top = 0;
                    l.style.backgroundColor = Kit.Hex(0x140b0a, .72f);
                    Pad(l, 0, 4);
                    Round(l, 3);
                }
                Visible(l, on);
                if (!on) continue;
                l.text = $"{h.Troops.Sum(t => t.N) + h.Guard}";
                l.style.color = h.Realm == Me ? Gilt : Era.Hostile(Me, h.Realm) ? Kit.Hex(0xff9a7a) : Pale;
                var r = new Rect(at.x - 12, at.y + 3, Or(l.resolvedStyle.width, 8 * l.text.Length + 8), Or(l.resolvedStyle.height, 20));
                for (int i = 0, o; i < 8 && (o = taken.FindIndex(t => t.Overlaps(r))) >= 0; i++) r.position = new Vector2(taken[o].xMax + 3, taken[o].center.y - r.height / 2);
                taken.Add(r);
                l.style.translate = new Translate(r.x, r.y);
            }
            foreach (int id in hostSigns.Keys.Where(k => !seen.Contains(k)).ToList()) { hostSigns[id].RemoveFromHierarchy(); hostSigns.Remove(id); }
        }

        /// <summary>還沒排版過的元件量不到大小，先用估的。</summary>
        private static float Or(float size, float guess) => size > 1 ? size : guess;

        /// <summary>點到哪支軍隊的人數，沒有是 -1。</summary>
        public int HostLabelAt(Vector2 p)
        {
            foreach (KeyValuePair<int, Label> s in hostSigns) if (s.Value.style.display != DisplayStyle.None && s.Value.worldBound.Contains(p)) return s.Key;
            return -1;
        }

        public int TownLabelAt(Vector2 p)
        {
            foreach (KeyValuePair<int, Sign> s in townSigns)
                if (s.Value.On && Mathf.Abs(p.x - s.Value.At.x) < s.Value.Box.resolvedStyle.width / 2 && p.y > s.Value.At.y && p.y < s.Value.At.y + 24) return s.Key;
            return -1;
        }

        /* ---- 國情與左側 ---- */

        public void RealmRefresh()
        {
            if (game.Era == null) return;
            Realm r = Era.Of(Me);
            int gain = Era.Income(Me), keep = Era.Upkeep(Me), net = gain - keep;
            crownText.text = $"{Lords.Name(Me)}　{Era.Date}";
            purse.text = $"{Tint("金")} {r.Gold:N0}　{(net >= 0 ? "+" : "−")}{Math.Abs(net):N0}（收入 {gain:N0}，維護 {keep:N0}）　{Tint("城")} {Era.TownsOf(Me).Count()}　{Tint("軍")} {Era.HostsOf(Me).Count()}／{Era.MostHosts(Me)}{(r.Broke ? "　<color=#FF9A7A>欠著維護費，招不了兵</color>" : "")}{(Era.Streak > 0 && !Era.Onward ? $"　{Tint($"霸業 {Era.Streak}／4 季")}" : "")}";
            side.Clear();
            Host h = game.Chosen;
            Town t = game.ChosenTown;
            Visible(side, h != null || t != null);
            if (h != null) HostPanel(h); else if (t != null) TownPanel(t);
        }

        private VisualElement Head(string id, string title, string right)
        {
            VisualElement head = Row(side);
            head.style.justifyContent = Justify.SpaceBetween;
            head.style.alignItems = Align.Center;
            head.style.backgroundColor = Kit.Hex(RealmProps.Dye(id));
            Pad(head, 7, 12);
            Text(head, title, 20, serif).style.color = Color.white;
            Text(head, right, 15, bold).style.color = Color.white;
            VisualElement body = Quiet(side);
            Pad(body, 8, 12);
            return body;
        }

        private void Fact(VisualElement body, string name, string value)
        {
            VisualElement r = Row(body);
            Pad(r, 2, 0);
            Label k = Text(r, name, 15, bold);
            k.style.color = Gilt; k.style.width = 62;
            Label v = Text(r, value, 15, plain);
            v.style.flexShrink = 1; v.style.whiteSpace = WhiteSpace.Normal;
        }

        private Button Mini(VisualElement parent, string text, bool on, Action click)
        {
            Button b = Btn(parent, text, click);
            b.style.minHeight = 32;
            b.style.fontSize = 14;
            Pad(b, 2, 9);
            Enable(b, on);
            return b;
        }

        private bool MyTurn => !game.Thinking && game.Asked == null;

        private void Relation(VisualElement body, string id)
        {
            if (id == Me) return;
            Fact(body, "關係", Standing(id));
            VisualElement row = Row(body);
            row.style.marginTop = 6;
            if (Era.AtWar(Me, id)) Mini(row, "提議停戰", MyTurn, () => Truce(id)); else Mini(row, "宣戰", MyTurn, () => AskWar(id));
        }

        private string Standing(string id)
        {
            Pact p = Era.Between(Me, id);
            return Era.Hostile(Me, id) ? "交戰中" : Era.AtWar(Me, id) ? "已宣戰，下一季開打" : p != null && Era.Season < p.TruceUntil ? $"停戰，還有 {p.TruceUntil - Era.Season} 季" : "和平";
        }

        private void Truce(string id)
        {
            string no = Era.OfferTruce(Me, id);
            if (game.Did(no)) RealmSay($"{Lords.Name(id)}答應停戰，八季之內互不宣戰。");
            if (Modal) ShowRealms();
        }

        private static string Count(IEnumerable<Troop> ts) => string.Join("、", ts.GroupBy(t => t.Type).Select(g => $"{Units.Types[g.Key].Name} {g.Count()} 隊")) is string s && s.Length > 0 ? s : "沒有";

        private void TownPanel(Town t)
        {
            Place p = Atlas.Places[t.Place];
            bool mine = t.Realm == Me;
            VisualElement body = Head(t.Realm, t.Name, Lords.Name(t.Realm) + (p.Kind == PlaceKind.Capital ? "　都城" : ""));
            Fact(body, "收入", $"每季 {Era.IncomeOf(t)} 金{(Era.Besieged(t) ? "（被圍）" : Era.Season - t.Taken < 4 ? "（剛攻下，減半）" : "")}");
            Fact(body, "城牆", $"{t.Wall} 級，存糧 {t.Stores} 季");
            Fact(body, "守軍", Count(t.Watch.Where(x => x.N > 0)));
            foreach (Host h in Era.Inside(t))
            {
                Host one = h;
                Mini(body, $"城裡的軍隊：{h.General ?? Clash.Nameless}　{h.Troops.Sum(x => x.N) + h.Guard} 人", true, () => game.PickHost(one.Id)).style.marginTop = 4;
            }
            if (!mine) { Relation(body, t.Realm); return; }

            Heading(body, "建設");
            foreach ((int kind, string name, string gives) in new[] { (World.Farm, "農田", "多收金"), (World.Camp, "兵營", "招騎兵、特色兵"), (World.Wall, "城牆", "多撐幾季") })
            {
                int k = kind, level = World.LevelOf(t, kind);
                VisualElement r = Row(body);
                r.style.alignItems = Align.Center;
                r.style.marginBottom = 4;
                Text(r, $"{name} {level} 級", 15, bold).style.width = 78;
                Label g = Text(r, gives, 14, plain);
                g.style.flexGrow = 1; g.style.opacity = .8f;
                if (t.Building == kind) { Text(r, $"施工中，還要 {Math.Max(1, t.Due - Era.Season)} 季", 14, bold).style.color = Gilt; continue; }
                if (level >= 3) { Text(r, "最高", 14, bold).style.color = Gilt; continue; }
                (int gold, int seasons) = World.CostOf(kind, level);
                Mini(r, $"{gold} 金　{seasons} 季", MyTurn && t.Building == 0 && Era.Of(Me).Gold >= gold, () => game.Did(Era.Build(t.Place, k)));
            }

            Heading(body, "招募");
            VisualElement hire = Row(body);
            hire.style.flexWrap = Wrap.Wrap;
            string look = Lords.Look(Me, null);
            Label tip = null;
            foreach (string type in Army.Roster(Me).Where(x => x != null))
            {
                string one = type, no = Era.Trains(t, type) ?? (Era.Of(Me).Gold < Army.CostOf(type) ? "金不夠" : t.Hired > t.Camp ? "這一季的名額用完了" : null);
                Card c = MakeCard(hire, look, type, Units.Types[type].Name, 58);
                Margin(c.Box, 2);
                c.Foot.text = $"{Army.CostOf(type)}";
                if (no != null) c.Foot.style.color = Kit.Hex(0xff9a7a);
                c.Box.SetEnabled(MyTurn);
                c.Box.style.opacity = no == null ? 1 : .55f;
                c.Box.clicked += () => game.Did(Era.Hire(t.Place, one));
                c.Box.RegisterCallback<PointerEnterEvent>(_ => tip.text = $"{Tint(Units.Types[one].Name)}　{no ?? Units.About[one]}");
            }
            tip = Para(body, $"一季招 {t.Camp + 1} 隊，下一季到。{(t.Coming.Count > 0 ? "等著編入：" + Count(t.Coming) + "。" : "")}", 14, 2);
            tip.style.minHeight = 38;
            Mini(body, "在這裡新立一軍", MyTurn, () => { if (game.Did(Era.Raise(t.Place))) game.PickHost(Era.Hosts[Era.Hosts.Count - 1].Id); }).style.marginTop = 4;
        }

        private void HostPanel(Host h)
        {
            bool mine = h.Realm == Me;
            string general = h.General ?? Clash.Nameless;
            VisualElement body = Head(h.Realm, general + (h.General != null && Lords.Fictional(h.General) ? "（虛構）" : ""), $"{Lords.Name(h.Realm)}　{h.Troops.Sum(t => t.N) + h.Guard} 人");
            Fact(body, "位置", (Era.TownAt(h) is Town at ? at.Name + "城裡" : ZhanguoGame.LandName(h.Cell)) + (h.Siege >= 0 ? $"，正在圍{Era.Towns[h.Siege].Name}" : ""));
            if (mine)
            {
                Fact(body, "行軍", h.Points <= 0 ? "這一季不能再動" : $"還能走 {Math.Round(h.Points)}／{Marching.Season}{(h.Route.Count > 0 ? "，路還沒走完" : "")}");
                Fact(body, "維護", $"每季 {h.Troops.Sum(World.KeepOf)} 金");
            }
            Fact(body, "親衛", $"{h.Guard} 人");
            VisualElement row = Row(body);
            row.style.flexWrap = Wrap.Wrap;
            row.style.marginTop = 4;
            string look = Lords.Look(h.Realm, null);
            Host other = mine ? Era.HostsOf(Me).FirstOrDefault(o => o != h && o.Cell == h.Cell) : null;
            foreach (Troop t in h.Troops)
            {
                Troop one = t;
                Card c = MakeCard(row, look, t.Type, Units.Types[t.Type].Name, 58);
                Margin(c.Box, 2);
                c.Foot.text = $"{t.N}";
                c.Bars(-1, t.N / (float)t.Full);
                c.Choose(sure == t.Id, false);
                if (mine && MyTurn) c.Box.clicked += () => { sure = sure == one.Id ? -1 : one.Id; RealmRefresh(); };
            }
            if (!mine) { Relation(body, h.Realm); return; }
            VisualElement acts = Row(body);
            acts.style.flexWrap = Wrap.Wrap;
            acts.style.marginTop = 6;
            void Act(string text, bool on, Action click) { Button b = Mini(acts, text, on && MyTurn, click); b.style.marginRight = 5; b.style.marginBottom = 4; }
            Troop pick = h.Troops.Find(t => t.Id == sure);
            if (pick != null)
            {
                string name = Units.Types[pick.Type].Name;
                if (other != null) Act($"{name}撥給{other.General ?? Clash.Nameless}", true, () => { sure = -1; game.Did(Era.Shift(h.Id, other.Id, pick.Id)); });
                Act($"解散{name}", true, () => { sure = -1; game.Did(Era.Dismiss(h.Id, pick.Id)); });
            }
            if (h.Siege >= 0) Act("強攻", true, () => game.Did(Era.Storm(h.Id)));
            if (h.Troops.Count == 0 && h.General == null) Act("撤掉這支軍隊", true, () => game.Did(Era.Disband(h.Id)));
            if (h.Route.Count > 0) Act("停下", true, () => game.Did(Era.March(h.Id, h.Cell)));
            if (Era.TownAt(h) is Town home)
            {
                if (Era.Besieged(home)) Act("出城決戰", h.Points > 0, () => game.Did(Era.Sally(home.Place)));
                Act("看這座城", true, () => game.PickTown(home.Place));
            }
            Act("下一支", true, game.NextHost);
        }

        /* ---- 表單 ---- */

        private VisualElement Form(string title, float wide, params (string Text, Action Do)[] buttons)
        {
            sheetBox.Clear();
            sheetBox.style.width = wide;
            Label h = Text(sheetBox, title, 30, serif);
            h.style.color = Gilt;
            h.style.marginBottom = 8;
            var body = Add(sheetBox, new ScrollView(ScrollViewMode.Vertical));
            body.style.flexShrink = 1;
            body.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            VisualElement acts = Row(sheetBox);
            acts.style.justifyContent = Justify.Center;
            acts.style.marginTop = 12;
            for (int i = 0; i < buttons.Length; i++)
            {
                Button b = Btn(acts, buttons[i].Text, buttons[i].Do);
                b.style.marginLeft = b.style.marginRight = 5;
                b.style.flexGrow = 1; b.style.flexBasis = 0;
                if (i > 0) continue;
                b.style.backgroundColor = Cinnabar;
                Border(b, 1, Kit.Hex(0xf08a5c));
            }
            Visible(sheetBack, true);
            return body.contentContainer;
        }

        public void CloseSheet() { Visible(sheetBack, false); confirmed = false; }

        /// <summary>Esc：先關表單，再取消選取，都沒有就開選單。有仗要決定時不能關。</summary>
        public void RealmEscape()
        {
            if (Modal) { if (game.Asked == null && Era.End == Ending.None) CloseSheet(); }
            else if (game.PickedHost >= 0 || game.PickedTown >= 0) game.PickNone();
            else ShowRealmMenu();
        }

        /// <summary>結束前提醒還沒做的事；沒有要提醒的就直接結束。</summary>
        public void AskEndSeason()
        {
            if (!game.OnMap || game.Thinking || Modal && !confirmed) return;
            var left = new List<string>();
            Host[] idle = game.Idle.Where(h => h.Troops.Count > 0 && Era.Realms.Any(r => !r.Dead && Era.AtWar(Me, r.Id))).ToArray();
            if (idle.Length > 0) left.Add($"{idle.Length} 支軍隊還沒動：{string.Join("、", idle.Select(h => h.General ?? Clash.Nameless))}");
            Town[] bare = Era.TownsOf(Me).Where(t => t.Building == 0 && !Era.Besieged(t) && new[] { World.Farm, World.Camp, World.Wall }.Any(k => World.LevelOf(t, k) < 3 && World.CostOf(k, World.LevelOf(t, k)).Gold <= Era.Of(Me).Gold)).ToArray();
            if (bare.Length > 0) left.Add($"{bare.Length} 座城沒在蓋東西：{string.Join("、", bare.Select(t => t.Name))}");
            Town[] ringed = Era.TownsOf(Me).Where(Era.Besieged).ToArray();
            if (ringed.Length > 0) left.Add("被圍的城：" + string.Join("、", ringed.Select(t => $"{t.Name}（糧 {t.Stores} 季）")));
            if (Era.Offers.Count > 0) left.Add($"{string.Join("、", Era.Offers.Select(Lords.Name))}提議停戰，還沒答覆");
            if (left.Count == 0) { game.EndSeason(); return; }
            VisualElement b = Form("結束這一季？", 460, ("結束這一季", game.EndSeason), ("再看看", CloseSheet));
            foreach (string s in left) Para(b, s, 16, 8);
        }

        private void AskWar(string id)
        {
            VisualElement b = Form($"向{Lords.Name(id)}宣戰？", 460, ("宣戰", () => { if (game.Did(Era.Declare(Me, id))) CloseSheet(); }), ("算了", CloseSheet));
            Para(b, "下一季才能開打，對方這一季就會知道。開戰後兩國的軍隊可以互相進入地界。", 16, 6);
            string[] foes = Era.Realms.Where(r => !r.Dead && r.Id != Me && Era.AtWar(Me, r.Id)).Select(r => Lords.Name(r.Id)).ToArray();
            if (foes.Length > 0) Para(b, $"現在已經和{string.Join("、", foes)}交戰。", 16, 0);
        }

        private void ShowRealms()
        {
            VisualElement b = Form("列國", 620, ("關閉", CloseSheet));
            List<string> rank = Era.Ranking();
            foreach (Realm r in Era.Realms.OrderBy(r => r.Dead).ThenBy(r => r.Minor).ThenBy(r => rank.IndexOf(r.Id)))
            {
                string id = r.Id;
                VisualElement row = Row(b);
                row.style.alignItems = Align.Center;
                Pad(row, 3, 0);
                row.style.minHeight = 38;
                Label n = Text(row, Lords.Name(id), 18, serif);
                n.style.width = 58; n.style.marginRight = 12;
                n.style.backgroundColor = Kit.Hex(RealmProps.Dye(id));
                n.style.color = Color.white;
                n.style.unityTextAlign = TextAnchor.MiddleCenter;
                Pad(n, 2, 2);
                Round(n, 3);
                Label about = Text(row, r.Dead ? "已亡" : $"{Era.TownsOf(id).Count()} 城　{Era.HostsOf(id).Sum(h => h.Troops.Sum(t => t.N) + h.Guard)} 人　{(id == Me ? "我國" : Standing(id))}", 15, plain);
                about.style.flexGrow = 1;
                if (r.Dead || id == Me) continue;
                if (Era.Offers.Contains(id)) Mini(row, "接受停戰", MyTurn, () => { Era.Peace(Me, id); game.Did(null); ShowRealms(); });
                else if (Era.AtWar(Me, id)) Mini(row, "提議停戰", MyTurn, () => Truce(id));
                else Mini(row, "宣戰", MyTurn, () => AskWar(id));
            }
        }

        private void ShowNews()
        {
            VisualElement b = Form("大事", 560, ("關閉", CloseSheet));
            foreach ((int season, string text) in Enumerable.Reverse(Era.News)) Para(b, $"{Tint($"前 {350 - season / 4} 年{"春夏秋冬"[season % 4]}")}　{text}", 15, 5);
            if (Era.News.Count == 0) Para(b, "還沒有大事。", 15, 0);
        }

        private void ShowRealmKeys()
        {
            VisualElement b = Form("操作說明", 600, ("關閉", CloseSheet));
            Rows(b, RealmHow);
        }

        private void ShowRealmMenu()
        {
            VisualElement b = Form("選單", 360, ("繼續", CloseSheet));
            void Item(string text, Action click) { Button o = Btn(b, text, click); o.style.marginTop = 8; }
            Item("存檔", () => ShowSaves(true));
            Item("讀檔", () => ShowSaves(false));
            Item("音效：" + (game.Sounds.On ? "開" : "關"), () => { game.Sounds.On = !game.Sounds.On; game.Save(); ShowRealmMenu(); });
            Item("音樂：" + (game.Sounds.Music ? "開" : "關"), () => { game.Sounds.Music = !game.Sounds.Music; game.Save(); ShowRealmMenu(); });
            Item(Screen.fullScreen ? "視窗" : "全螢幕", game.FullScreen);
            Item("回主選單", () =>
            {
                Form("回主選單？", 420, ("回主選單", game.ToMenu), ("取消", ShowRealmMenu));
                Para(sheetBox.Q<ScrollView>().contentContainer, "這一季開始後做的事，沒有存檔就會不見。", 16, 0);
            });
        }

        private void ShowSaves(bool write)
        {
            bool fromMap = game.Phase == Phase.Map;
            VisualElement b = fromMap ? Form(write ? "存到哪裡？" : "讀哪一份？", 560, ("返回", ShowRealmMenu)) : Page("讀檔", null, true, ("返回", RealmMenu));
            if (write && !MyTurn) { Para(b, "各國行動時不能存檔。", 16, 0); return; }
            foreach (SaveSlots.Entry e in game.Saves.List())
            {
                SaveSlots.Entry one = e;
                if (e.Empty && !write || e.Auto && (write || e.Empty)) continue;
                string label = e.Auto ? "自動" : "欄位 " + e.Name.Substring(4);
                string text = e.Empty ? "（空）" : e.Broken ?? $"{Lords.Name(e.Player)}　{e.Date}　{e.When.ToLocalTime():MM/dd HH:mm}";
                Button o = Btn(b, $"{label}　{text}", () =>
                {
                    string no = write ? game.Saves.Save(one.Name, Era) : game.LoadEra(one.Name);
                    if (no == null && write) { CloseSheet(); RealmSay("存好了。"); }
                    else if (no != null && fromMap) RealmSay(no);
                });
                o.style.marginTop = 5;
                o.style.unityTextAlign = TextAnchor.MiddleLeft;
                if (e.Broken != null && !write) Enable(o, false);
            }
            if (!write && game.Saves.List().All(e => e.Empty)) Para(b, "還沒有存檔。", 16, 0);
        }

        /// <summary>換季的消息：上一季發生了什麼、誰提議停戰。</summary>
        public void SeasonNews(string bad)
        {
            if (bad != null) { VisualElement x = Form("自動存檔沒有成功", 460, ("知道了", () => { CloseSheet(); SeasonNews(null); })); Para(x, bad, 16, 0); return; }
            string[] news = Era.News.Where(n => n.Season >= Era.Season - 1).Select(n => n.Text).Reverse().Take(3).ToArray();
            foreach (string id in Era.Offers.ToArray())
            {
                string one = id;
                VisualElement b = Form($"{Lords.Name(id)}提議停戰", 460, ("答應", () => { Era.Peace(Me, one); game.Did(null); CloseSheet(); }), ("拒絕", () => { Era.Offers.Remove(one); CloseSheet(); }));
                Para(b, "停戰後八季之內互不宣戰，在對方地界的軍隊要在三季內走回來。", 16, 0);
                return;
            }
            RealmSay(news.Length > 0 ? $"{Era.Date}。" + string.Join("；", news) + "。" : Era.Date);
        }

        /* ---- 交戰 ---- */

        public void AskClash(Clash c)
        {
            int me = c.Sides[0].Realm == Me ? 0 : 1;
            Town t = c.Town < 0 ? null : Era.Towns[c.Town];
            string where = t != null ? t.Name : ZhanguoGame.LandName(c.Cell);
            string title = c.Kind == ClashKind.Storm ? me == 0 ? $"強攻{where}" : $"敵軍強攻{where}" : c.Kind == ClashKind.Sally ? $"{where}守軍出城" : c.Kind == ClashKind.Last ? $"{where}糧盡，守軍出城決戰" : me == 0 ? "進攻敵軍" : "敵軍來襲";
            var buttons = new List<(string, Action)> { ("自動結算", game.RollClash) };
            if (c.ByHand) buttons.Insert(0, ("親自指揮", game.FightClash));
            if (me == 1 && c.Kind != ClashKind.Storm) buttons.Add(("撤退", game.LeaveClash));
            VisualElement b = Form(title, 720, buttons.ToArray());
            game.See(c.Cell);
            Para(b, $"{Tint("戰場")}　{Core.Map.Of(c.Field).Name}，{(t != null ? t.Name + "城外" : where)}{(c.ByHand ? "" : "。強攻目前只能自動結算")}{(c.Wall > 1 ? $"。守軍有城牆，戰力算 {c.Wall:0.0} 倍" : "")}", 15, 10);
            VisualElement two = Row(b);
            foreach (int s in new[] { me, 1 - me })
            {
                Side o = c.Sides[s];
                VisualElement half = Quiet(two);
                half.style.flexGrow = 1; half.style.flexBasis = 0;
                half.style.marginRight = s == me ? 12 : 0;
                VisualElement head = Row(half);
                head.style.justifyContent = Justify.SpaceBetween;
                head.style.backgroundColor = Kit.Hex(RealmProps.Dye(o.Realm));
                Pad(head, 5, 10);
                Text(head, $"{Lords.Name(o.Realm)}　{o.General ?? Clash.Nameless}", 17, bold).style.color = Color.white;
                Text(head, $"{o.Troops.Sum(x => x.N) + o.Guard} 人", 15, bold).style.color = Color.white;
                VisualElement cardsRow = Row(half);
                cardsRow.style.flexWrap = Wrap.Wrap;
                cardsRow.style.marginTop = 4;
                foreach (Troop x in o.Troops)
                {
                    Card k = MakeCard(cardsRow, Lords.Look(o.Realm, null), x.Type, Units.Types[x.Type].Name, 58);
                    Margin(k.Box, 2);
                    k.Box.pickingMode = PickingMode.Ignore;
                    k.Foot.text = $"{x.N}";
                    k.Bars(-1, x.N / (float)x.Full);
                }
            }
            double win = me == 0 ? Odds.Chance(c) : 1 - Odds.Chance(c);
            Label l = Para(b, $"自動結算的勝算約 {Tint($"{Math.Round(win * 100)}%")}", 18, 0);
            l.style.marginTop = 10;
            l.style.unityTextAlign = TextAnchor.MiddleCenter;
        }

        public void ClashNews(string title, string text, List<(string, string)> rows)
        {
            VisualElement b = Form(title, 460, ("知道了", CloseSheet));
            Para(b, text, 16, 8);
            Rows(b, rows);
        }

        /// <summary>自動檢查用：等於按下「回大地圖」。</summary>
        internal Action PressBack;

        /// <summary>戰場打完的戰果頁，按了回大地圖。</summary>
        public void ClashResult(string title, string text, List<(string, string)> rows, Action back)
        {
            PressBack = back;
            VisualElement b = Page(title, text, false, ("回大地圖", back));
            Rows(b, rows);
            b.style.marginBottom = 6;
        }

        public void RealmEnd(Ending e)
        {
            string name = Lords.Name(Me);
            (string title, string text) = e == Ending.Unified ? ("一統天下", $"六國已滅，天下歸{name}。") : e == Ending.Hegemon ? ("稱霸", $"{name}號令諸侯，列國不敢不從。") : e == Ending.Fallen ? ("亡國", $"{name}的社稷到此為止。") : ("三十年", $"三十年過去，天下還沒有共主。{name}排在第 {Math.Max(1, Era.Ranking().IndexOf(Me) + 1)}。");
            var buttons = new List<(string, Action)> { ("回主選單", game.ToMenu) };
            if (e == Ending.Hegemon || e == Ending.TimeUp) buttons.Add(("繼續打下去", () => { Era.Onward = true; CloseSheet(); game.Resume(); }));
            VisualElement b = Form(title, 520, buttons.ToArray());
            Para(b, text, 18, 8);
            Rows(b, Era.Ranking().Select(id => (Lords.Name(id), $"{Era.TownsOf(id).Count()} 城")));
        }

        /* ---- 開新局 ---- */

        private string eraRealm = "qin";
        private Skill eraSkill = Skill.Normal;

        private void RealmMenu()
        {
            SaveSlots.Entry last = game.LastSave();
            var buttons = new List<(string, Action)>();
            if (last != null) buttons.Add(($"繼續　{Lords.Name(last.Player)}　{last.Date}", () => game.LoadEra(last.Name)));
            buttons.Add(("開新局", () => game.NewEra(eraRealm, eraSkill)));
            if (last != null) buttons.Add(("讀檔", () => ShowSaves(false)));
            buttons.Add(("返回", Menu));
            VisualElement b = Page("大戰略", "公元前 350 年，商鞅正在秦國變法。選一國，治城、招兵、行軍，直到稱霸。", true, buttons.ToArray());
            VisualElement r = Line(b, "國家");
            foreach (string id in States.Order) { string one = id; Choice(r, States.All[id].Name, id == eraRealm, Kit.Hex(Palette.Of[id].Ui), () => { eraRealm = one; RealmMenu(); }); }
            State s = States.All[eraRealm];
            string general = Lords.Generals[eraRealm];
            Label p = Para(b, $"{Tint(s.Trait)}　{s.Text}\n開局 {Atlas.Start350[eraRealm].Length} 城：{string.Join("、", Atlas.Start350[eraRealm])}。主將{general}{(Lords.Fictional(general) ? "（虛構）" : "")}。", 14, 9);
            p.style.marginTop = 4;
            VisualElement hard = Line(b, "敵將");
            foreach ((Skill v, string name) in new[] { (Skill.Easy, "平庸"), (Skill.Normal, "老練"), (Skill.Hard, "名將") }) Choice(hard, name, v == eraSkill, null, () => { eraSkill = v; RealmMenu(); });
        }
    }
}
