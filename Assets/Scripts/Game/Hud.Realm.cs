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
    /// <summary>大地圖的介面：上方國情、左側的軍隊、城名、各種表單。城和國庫在 Hud.Town.cs。命令一律交給 World，被拒時把它給的理由照著說。</summary>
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
        private Town shown;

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
            crownText.style.marginRight = 14;
            MakePurse(crown);
            purse = Text(crown, "", 16, bold);
            purse.style.marginLeft = 10;
            purse.style.flexGrow = 1;
            void Tool(string text, Action click)
            {
                Button b = Btn(crown, text, () => { if (game.OnMap) click(); });
                b.style.minHeight = 36;
                b.style.marginLeft = 6;
            }
            Tool("武將", () => ShowHeroes());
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
            side.style.maxHeight = Length.Percent(90);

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

            MakeNote();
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
            Visible(note, false);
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
            ("山路與樹林", "走得慢。高山過不去，只能走隘口；大河要從渡口過"), ("圍城", "城裡的糧食吃完，守軍就得出城決戰或開城投降"), ("糧", "每年秋天收一次，軍隊每季都要吃，存不夠就得花錢買"),
            ("民心", "低於 30 鬧盜賊，低於 20 又沒有軍隊守著就叛變。減稅、官署和駐軍都有用"), ("資源地", "鹽場、鐵山這些在城外，敵軍站在旁邊就停產"), ("武將", "每年春天有人來求見。主將能統會勇，軍隊就更能打；郡守會治理，城就多收錢、民心更高"), ("補給", "離開自己的地界，補給每季會少，冬天更多；見底時士兵會逃亡"), ("糧道", "選軍隊看得到綠色點線。敵軍站到旁邊就斷，貼住牠或趕走牠才會通；敵軍的也能這樣截"),
            ("稱霸", "佔 16 座城，其中有自己和另外兩國的都城，連續四季"),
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
            sayLeft = text == null ? 0 : 3.5f + text.Length * .06f;
            realmSay.text = text ?? "";
            Visible(realmSay, text != null);
            realmSay.BringToFront();      // 開著表單時也看得到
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
                string bad = siege ? $"圍，糧 {t.Stores} 季" : t.Realm != Me ? null : Era.Shaky(t) ? "快叛變" : Era.Bandits(t) ? "盜賊" : null;
                s.Box.text = bad == null ? t.Name : $"{t.Name}　{bad}";
                Border(s.Box, 1, t.Place == game.PickedTown ? Color.white : bad != null ? Kit.Hex(0xff6a3a) : capital ? Gilt : Color.clear);
                s.On = game.OnScreen(game.View.At(p.X, p.Z + 7), out s.At) && s.At.y > 50 && (d < 900 || capital || t.Realm == Me || siege);
                float wide = 16 * s.Box.text.Length + 16;
                var r = new Rect(s.At.x - wide / 2, s.At.y, wide, 24);
                if (s.On && taken.Any(o => o.Overlaps(r))) s.On = false;
                if (s.On) taken.Add(r);
                Visible(s.Box, s.On);
                if (!s.On) continue;
                s.Box.style.translate = new Translate(s.At.x - (float.IsNaN(s.Box.resolvedStyle.width) ? wide : s.Box.resolvedStyle.width) / 2, s.At.y);
            }
            Yields(d, taken);
            // 軍旗底下寫人數
            var seen = new HashSet<int>();
            foreach ((int id, Vector3 foot, float _) in game.View.Banners)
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
                bool on = d < 760 && game.OnScreen(foot, out Vector2 at) && at.y > 50;
                game.OnScreen(foot, out at);
                Visible(l, on);
                if (!on) continue;
                l.text = $"{h.Troops.Sum(t => t.N) + h.Guard}{(h.Realm == Me && h.Supply < World.Thin ? Alarm("　缺糧") : "")}";
                l.style.color = h.Realm == Me ? Gilt : Era.Hostile(Me, h.Realm) ? Kit.Hex(0xff9a7a) : Pale;
                l.style.translate = Era.TownAt(h) != null ? new Translate(at.x + 14, at.y - 20) : new Translate(at.x - 12, at.y + 3);      // 在城裡時放旗子旁邊，不蓋住城名
            }
            foreach (int id in hostSigns.Keys.Where(k => !seen.Contains(k)).ToList()) { hostSigns[id].RemoveFromHierarchy(); hostSigns.Remove(id); }
        }

        public int TownLabelAt(Vector2 p)
        {
            foreach (KeyValuePair<int, Sign> s in townSigns)
                if (s.Value.On && Mathf.Abs(p.x - s.Value.At.x) < s.Value.Box.resolvedStyle.width / 2 && p.y > s.Value.At.y && p.y < s.Value.At.y + 24) return s.Key;
            return -1;
        }

        private readonly Dictionary<int, Sign> yieldSigns = new Dictionary<int, Sign>();

        /// <summary>拉近時，資源地上面一塊小牌寫一個字。停產是紅邊，還沒開發的暗一點。</summary>
        private void Yields(float d, List<Rect> taken)
        {
            List<Rect> flags = game.View.Banners.Select(b => game.FlagBox(b.Foot, b.High)).Where(r => r != null).Select(r => r.Value).ToList();
            foreach (KeyValuePair<int, (Yield Kind, double X, double Z)> y in Atlas.Sites)
            {
                if (!yieldSigns.TryGetValue(y.Key, out Sign s))
                {
                    yieldSigns[y.Key] = s = new Sign { Box = Text(signs, Works.Sites[y.Value.Kind].Sign, 15, serif) };
                    s.Box.style.position = Position.Absolute;
                    s.Box.style.left = s.Box.style.top = 0;
                    s.Box.style.width = s.Box.style.height = YieldSign;
                    Pad(s.Box, 0, 0);
                    s.Box.style.unityTextAlign = TextAnchor.MiddleCenter;
                    Round(s.Box, 3);
                }
                s.On = d < 520 && game.OnScreen(game.View.At(y.Value.X, y.Value.Z, 1.6), out s.At) && s.At.y > 90;
                s.At.y -= YieldSign + 4;
                var r = new Rect(s.At.x - YieldSign / 2, s.At.y, YieldSign, YieldSign);
                if (s.On && flags.Any(f => f.Overlaps(r)) && game.OnScreen(game.View.At(y.Value.X, y.Value.Z, 0), out Vector2 foot)) { s.At.y = foot.y + 24; r.y = s.At.y; }      // 有軍隊站在這裡，牌子移到腳下，不擋住軍旗
                if (s.On && taken.Any(o => o.Overlaps(r))) s.On = false;
                if (s.On) taken.Add(r);
                Visible(s.Box, s.On);
                if (!s.On) continue;
                Town t = Era.Towns[y.Key];
                bool open = t.Level[World.Site] > 0, halted = open && Era.Halted(t), picked = game.PickedTown == t.Place && tile == World.Site;
                s.Box.style.backgroundColor = open ? Kit.Hex(0x5a1c12, .95f) : Kit.Hex(0x1c1211, .72f);
                s.Box.style.color = open ? Gilt : Kit.Hex(0xb9a88a);
                Border(s.Box, picked || halted ? 2 : 1, picked ? Color.white : halted ? Kit.Hex(0xff5a2a) : open ? Gilt : Rim);
                s.Box.style.translate = new Translate(r.x, r.y);
            }
        }

        private const float YieldSign = 24;

        /// <summary>指到哪座城的資源地小牌，沒有是 -1。</summary>
        public int YieldAt(Vector2 p)
        {
            foreach (KeyValuePair<int, Sign> s in yieldSigns)
                if (s.Value.On && Mathf.Abs(p.x - s.Value.At.x) < YieldSign / 2 + 2 && p.y > s.Value.At.y - 2 && p.y < s.Value.At.y + YieldSign + 2) return s.Key;
            return -1;
        }

        /// <summary>翻到這座城的資源地那塊牌子。</summary>
        public void ShowYield() { hiring = false; tile = World.Site; razing = false; RealmRefresh(); }

        /* ---- 國情與左側 ---- */

        public void RealmRefresh()
        {
            if (game.Era == null) return;
            crownText.text = $"{Lords.Name(Me)}　{Era.Date}";
            foreach ((Button box, Func<string> say) in chips) box.text = say();
            purse.text = Era.Streak > 0 && !Era.Onward ? Tint($"霸業 {Era.Streak}／4 季") : "";
            Visible(note, false);
            side.Clear();
            Host h = game.Chosen;
            Town t = game.ChosenTown;
            Visible(side, h != null || t != null);
            if (t == null || t != shown) { shown = t; tile = -1; razing = false; }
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
            VisualElement body = Scroller(side, "側" + title);      // 城裡停了好幾支軍隊時會比螢幕長
            Pad(body, 8, 12);
            return body;
        }

        private VisualElement Fact(VisualElement body, string name, string value)
        {
            VisualElement r = Row(body);
            Pad(r, 2, 0);
            Label k = Text(r, name, 15, bold);
            k.style.color = Gilt; k.style.width = 62;
            Label v = Text(r, value, 15, plain);
            v.style.flexShrink = 1; v.style.whiteSpace = WhiteSpace.Normal;
            return r;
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

        private void HostPanel(Host h)
        {
            bool mine = h.Realm == Me;
            string general = h.General ?? Clash.Nameless;
            VisualElement body = Head(h.Realm, general + (h.General != null && Roster.Fictional(h.General) ? "（虛構）" : ""), $"{Lords.Name(h.Realm)}　{h.Troops.Sum(t => t.N) + h.Guard} 人");
            Leader(body, "主將", h.Hero, "沒有主將，裨將帶著");
            Fact(body, "位置", (Era.TownAt(h) is Town at ? at.Name + "城裡" : ZhanguoGame.LandName(h.Cell)) + (h.Siege >= 0 ? $"，正在圍{Era.Towns[h.Siege].Name}" : ""));
            if (mine)
            {
                Fact(body, "行軍", h.Points <= 0 ? "這一季不能再動" : $"還能走 {Math.Round(h.Points)}／{Math.Round(Era.StepsOf(h, Era.Season))}{(Era.Season % 4 == World.Winter ? "，冬天走得慢" : "")}{(h.Route.Count > 0 ? "，路還沒走完" : "")}");
                if (!Era.Of(Me).Minor) Supplies(body, h);
                Fact(body, "維護", $"每季 {h.Troops.Sum(t => Era.KeepOf(h.Realm, t))} 金，全國的軍隊吃 {Era.EatOf(Me)} 糧");
            }
            else if (Era.Hostile(Me, h.Realm) && !Era.Of(h.Realm).Minor && Era.TownAt(h) == null) Fact(body, "糧道", Road(h).Text);
            Fact(body, "親衛", $"{h.Guard}／{World.GuardMost(h)} 人");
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
            Act(h.Hero == null ? "派主將" : "換主將", true, () => ShowPick(h, null));
            if (h.Hero != null) Act("看主將", true, () => ShowHeroes(h.General));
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
            Acts = buttons;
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

        /// <summary>最近一張表單的按鈕，發佈前的檢查拿來按。</summary>
        internal (string Text, Action Do)[] Acts;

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
            List<(string Text, Action See)> left = Reminders();
            if (left.Count == 0) { game.EndSeason(); return; }
            VisualElement b = Form("結束這一季？", 500, ("結束這一季", game.EndSeason), ("再看看", CloseSheet));
            foreach ((string text, Action see) in left)
            {
                VisualElement r = Row(b);
                r.style.alignItems = Align.Center;
                r.style.marginBottom = 8;
                Label l = Text(r, text, 16, plain);
                l.style.whiteSpace = WhiteSpace.Normal;
                l.style.flexGrow = 1; l.style.flexShrink = 1; l.style.flexBasis = 0; l.style.marginRight = 10;
                Mini(r, "去看", true, () => { CloseSheet(); see(); });
            }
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
            foreach (Realm r in Era.Realms.Where(r => !r.Dead || r.Id != Lords.Rebels).OrderBy(r => r.Dead).ThenBy(r => r.Minor).ThenBy(r => rank.IndexOf(r.Id)))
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

        internal void ShowRealmKeys()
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
            // 自己的事先說，其他的最多三條
            string[] all = Era.News.Where(n => n.Season >= Era.Season - 1).Select(n => n.Text).Reverse().ToArray(), names = Era.TownsOf(Me).Select(t => t.Name).Concat(Era.HeroesOf(Me).Select(h => h.Name)).Append(Lords.Name(Me)).ToArray();
            string[] news = all.Where(Ours).Take(4).Concat(all.Where(n => !Ours(n)).Take(3)).Take(5).ToArray();
            bool Ours(string n) => n.StartsWith("秋收") || names.Any(n.Contains);
            if (Era.Offers.Count > 0)
            {
                // 先看上一季出了什麼事，再決定要不要停戰；答完再問下一國
                string one = Era.Offers[0];
                void Answer(bool yes) { if (yes) Era.Peace(Me, one); else Era.Offers.Remove(one); CloseSheet(); game.Did(null); SeasonNews(null); }
                VisualElement b = Form($"{Lords.Name(one)}提議停戰", 460, ("答應", () => Answer(true)), ("拒絕", () => Answer(false)));
                foreach (string n in news) Para(b, n, 15, 3);
                Para(b, "停戰後八季之內互不宣戰，在對方地界的軍隊要在三季內走回來。", 16, 0).style.marginTop = news.Length > 0 ? 10 : 0;
                return;
            }
            RealmSay(string.Join("\n", news.Prepend(Era.Date)));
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
                Label by = Para(half, Captain(o), 14, 0);
                by.style.marginTop = 4;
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
            if (Sway(c, me) is string sway) Para(b, sway + "。", 14, 0).style.unityTextAlign = TextAnchor.MiddleCenter;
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
            string general = Roster.Chief(eraRealm);
            Label p = Para(b, $"{Tint(s.Trait)}　{s.Text}\n開局 {Atlas.Start350[eraRealm].Length} 城：{string.Join("、", Atlas.Start350[eraRealm])}。主將{general}{(Roster.Fictional(general) ? "（虛構）" : "")}。", 14, 9);
            p.style.marginTop = 4;
            VisualElement hard = Line(b, "敵將");
            foreach ((Skill v, string name) in new[] { (Skill.Easy, "平庸"), (Skill.Normal, "老練"), (Skill.Hard, "名將") }) Choice(hard, name, v == eraSkill, null, () => { eraSkill = v; RealmMenu(); });
        }
    }
}
