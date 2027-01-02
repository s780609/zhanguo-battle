using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using Zhanguo.Art;
using Zhanguo.Core;
using Zhanguo.Core.Theater;

namespace Zhanguo.Game
{
    /// <summary>一張天下才有的介面：上方的季節和國庫、城的名牌和面板、消息、拉遠時的大軍旗。</summary>
    internal sealed partial class Hud
    {
        private static readonly (string, string)[] WorldHow =
        {
            ("滾輪", "往裡推到看得見士兵，往外拉到看得見三座城，都是同一塊地"), ("城的名牌", "點一下打開城的面板：建設、招兵、看守軍"), ("左鍵、拖框", "選取部隊，Shift 加選，Ctrl+A 全選"),
            ("右鍵", "走到那裡或進攻。點自己的城就進城駐守，點敵人的城就到城門外紮營"), ("大軍旗", "拉遠時一面旗是一支軍隊，點一下整支選起來，點敵人的就是進攻"),
            ("倍速", "1、5、20 倍。碰上敵軍會自動放慢"), ("攻城", "步兵在城下停一會兒就會造好雲梯和衝車，再按「全軍攻城」"), ("補人", "殘兵回到自己的城裡，會慢慢補滿，要花金和人"),
            ("右鍵拖曳", "拉出陣線的寬度和朝向"), ("WASD、QE", "移動、旋轉視角，中鍵轉動"), ("空白鍵", "暫停，暫停時也能下令"), ("勝負", "三座城都拿下就贏，咸陽丟了就輸"),
        };

        private sealed class Plate { public City City; public Button Box; public Label Name, Note; public VisualElement Fill; public string Said; }
        private sealed class Banner { public VisualElement Box, Cloth; public Label Word, Count; public Rect At; public Vector2 Spot; public bool On; public readonly List<Unit> Units = new List<Unit>(); }
        private sealed class Notice { public News News; public Button Box; public float Until; }

        private readonly Button[] paces = new Button[3];
        private readonly List<Plate> plates = new List<Plate>();
        private readonly List<Banner> hosts = new List<Banner>();
        private readonly List<Notice> notices = new List<Notice>();
        private VisualElement plateLayer, warBar, yearFill, cityBox, newsBox, buildFill, hireFill;
        private Label warDate, warGold, warHost, cityMeans;
        private War platesOf;
        private int cityOpen = -1;
        private string citySaid;

        private void MakeTheater()
        {
            plateLayer = Quiet(root);
            Fill(plateLayer);
            plateLayer.style.overflow = Overflow.Hidden;
            newsBox = Quiet(root);
            newsBox.style.position = Position.Absolute;
            newsBox.style.right = 12; newsBox.style.top = 96; newsBox.style.width = 264;
            cityBox = Add(root, new VisualElement());
            cityBox.style.position = Position.Absolute;
            cityBox.style.right = 12; cityBox.style.top = 84; cityBox.style.width = 330;
            cityBox.style.backgroundColor = Kit.Hex(0x1b0f0e, .95f);
            cityBox.style.overflow = Overflow.Hidden;
            Border(cityBox, 1, Rim);
            Round(cityBox, 7);
            Visible(cityBox, false);
        }

        private void MakeWarBar()
        {
            warBar = Quiet(top);
            top.Insert(0, warBar);
            warBar.style.backgroundColor = Glass;
            Round(warBar, 6);
            Pad(warBar, 7, 16);
            VisualElement r = Row(warBar);
            r.style.alignItems = Align.Center;
            warDate = Text(r, "", 16, bold);
            warGold = Text(r, "", 16, bold);
            warGold.style.color = Gilt;
            warHost = Text(r, "", 16, bold);
            warGold.style.marginLeft = warHost.style.marginLeft = 24;
            VisualElement line = Quiet(warBar);
            line.style.height = 3; line.style.marginTop = 5;
            line.style.backgroundColor = Kit.Hex(0x0e0907, .8f);
            yearFill = Quiet(line);
            yearFill.style.height = 3;
            yearFill.style.backgroundColor = Gilt;
            Visible(warBar, false);
        }

        /* ---- 每 0.1 秒 ---- */

        private void RefreshWar()
        {
            War war = game.War;
            bool on = war != null;
            Visible(warBar, on); Visible(meter, !on); Visible(fast, !on);
            for (int i = 0; i < paces.Length; i++) { Visible(paces[i], on); if (on) Pressed(paces[i], !game.Paused && game.Rate == ZhanguoGame.Paces[i]); }
            Visible(newsBox, on && cityOpen < 0);
            if (!on) return;
            warDate.text = Wide(war.Date);
            yearFill.style.width = Length.Percent((float)war.Part * 100);
            double income = war.Cities.Where(c => c.Side == 0 && !c.Threat).Sum(c => c.Gold);
            warGold.text = $"金 {Math.Floor(war.Gold[0]):0}<size=13> 每季 +{income:0}</size>";
            warHost.text = $"{war.Count(0)} / {War.Most} 隊<size=13> {war.Field.Alive[0]} 人</size>";
            if (notices.RemoveAll(n => { bool old = Time.unscaledTime > n.Until; if (old) n.Box.RemoveFromHierarchy(); return old; }) > 0) newsBox.MarkDirtyRepaint();
            CityPanel();
        }

        private string WarHint()
        {
            if (game.Paused) return "暫停中，可以照常下令。";
            if (game.Besieged is { } c && game.MayCharge) return game.W.Gate.Free ? null : c.Craft > 0 ? $"步兵正在造雲梯和衝車，{c.Craft:P0}。城下的步兵不要走開。" : game.W.Engines.Count > 0 && game.W.Ladders.Count == 0 && !game.Attacked ? "器械造好了。按「全軍攻城」，或自己派隊伍點城牆、點城門。" : null;
            return null;
        }

        private string Besieging(Battle w)
        {
            City c = game.War.Cities.FirstOrDefault(o => o.Fort == w.Fort);
            return c == null ? "" : c.Name;
        }

        /// <summary>剛開始的幾句話。</summary>
        internal void Brief()
        {
            platesOf = null;
            cityOpen = -1;
            notices.Clear();
            newsBox.Clear();
            game.Tell("你是秦國。滾輪往外拉就看得到整塊地，往裡推看得見士兵。點「咸陽」的名牌可以建設和招兵；出兵拿下少梁、安邑，就贏了。", 14);
        }

        /// <summary>右邊記一條消息，點了飛過去。</summary>
        internal void Chronicle(News n)
        {
            Button b = Btn(newsBox, n.Text, () => game.GoTo(n.X, n.Z));
            Font(b, n.Urgent ? bold : plain, 14);
            b.style.minHeight = 32;
            b.style.marginBottom = 4;
            b.style.whiteSpace = WhiteSpace.Normal;
            b.style.unityTextAlign = TextAnchor.MiddleLeft;
            b.style.backgroundColor = Kit.Hex(n.Urgent ? 0x5a1a12 : 0x1b0f0e, .88f);
            notices.Add(new Notice { News = n, Box = b, Until = Time.unscaledTime + (n.Urgent ? 60 : 30) });
            while (notices.Count > 6) { notices[0].Box.RemoveFromHierarchy(); notices.RemoveAt(0); }
        }

        /* ---- 城的面板 ---- */

        internal void OpenCity(City c)
        {
            cityOpen = c?.Id ?? -1;
            citySaid = null;
            if (c == null) { Visible(cityBox, false); return; }
            Visible(newsBox, false);
            game.MessageTime = 0;      // 中間那句話會蓋到面板
            CityPanel();
        }

        /// <summary>面板上的字有變才重建，不然按到一半的鈕會不見；一直在跑的數字另外更新。</summary>
        private void CityPanel()
        {
            War war = game.War;
            if (cityOpen < 0 || war == null || game.Phase != Phase.Play) { Visible(cityBox, false); return; }
            City c = war.Cities[cityOpen];
            bool mine = c.Side == 0;
            Work[] works = { Work.Farm, Work.Camp, Work.Market, Work.Wall };
            List<string> roster = Army.Roster(war.States[c.Side]).ToList();
            List<Unit> inside = war.Field.Units.Where(u => u.Side == c.Side && u.Live && war.Inside(u) == c).ToList();
            string now = $"{c.Id}{c.Side}{c.Threat}{c.Fort.Level}{string.Join(",", c.Built)}{c.Building?.Work}{string.Join(",", c.Hiring.Select(j => j.Type))}{inside.Count}"
                + (mine ? string.Join("|", works.Select(w => war.CantBuild(c, w))) + string.Join("|", roster.Select(t => war.CantHire(c, t))) : $"{game.Picked.Count > 0}");
            Visible(cityBox, true);
            cityBox.style.maxHeight = root.layout.height - 84 - 190;      // 底下留給部隊卡片，放不下就用捲的
            if (now != citySaid) { citySaid = now; BuildPanel(war, c, mine, works, roster, inside); }
            if (!mine) return;
            cityMeans.text = c.Threat ? "敵軍在城下：不能收稅、建設、招兵。" : $"每季收 {c.Gold:0} 金，添 {c.Births:0} 人\n可以徵 {Math.Floor(c.People):0} 人（最多 {c.Most:0}）";
            if (c.Building != null) buildFill.style.width = Length.Percent((float)c.Building.Part * 100);
            if (c.Hiring.Count > 0) hireFill.style.width = Length.Percent((float)c.Hiring[0].Part * 100);
        }

        private VisualElement Meter(VisualElement on)
        {
            VisualElement b = Quiet(on);
            b.style.height = 5; b.style.marginTop = 3; b.style.marginBottom = 4;
            b.style.backgroundColor = Kit.Hex(0x0e0907);
            VisualElement f = Quiet(b);
            f.style.height = 5;
            f.style.backgroundColor = Gilt;
            return f;
        }

        private void BuildPanel(War war, City c, bool mine, Work[] works, List<string> roster, List<Unit> inside)
        {
            cityBox.Clear();
            VisualElement head = Row(cityBox);
            head.style.justifyContent = Justify.SpaceBetween;
            head.style.alignItems = Align.Center;
            head.style.backgroundColor = Kit.Hex(Palette.Of[war.States[c.Side]].Ui);
            Pad(head, 4, 12);
            Text(head, $"{c.Name}　<size=14>{war.Field.Sc.Names[c.Side]}國　{"零一二三"[c.Fort.Level]}級城牆</size>", 22, serif).style.color = Color.white;
            Button close = Btn(head, "關閉", () => OpenCity(null));
            Font(close, bold, 14);
            close.style.minHeight = 30;
            close.style.backgroundColor = Color.clear;
            VisualElement body = Scroller(cityBox, "city" + c.Id);
            Pad(body, 8, 12);
            if (!mine)
            {
                int men = inside.Sum(u => u.Men.Count);
                Label p = Para(body, men == 0 ? "城裡沒有守軍。" : $"城裡有 {inside.Count} 隊守軍，{men} 人。", 15, 6);
                Para(body, "把步兵帶到城門外，停一會兒就會造好雲梯和衝車，然後攻城。佔住城裡的鼓臺四十五秒，或打散守軍，城就是你的。", 14, 8);
                Button go = Btn(body, game.Picked.Count > 0 ? "選取的隊伍去圍城" : "先選隊伍，再來圍城", () => { List<Unit> us = game.Picked; if (us.Count > 0) { war.Camp(us, c); game.PingAt(c.Fort.Gate, c.Fort.ZOf(135)); } });
                Enable(go, game.Picked.Count > 0);
                return;
            }
            cityMeans = Para(body, "", 14, 6);

            foreach (Work w in works)
            {
                VisualElement r = Row(body);
                r.style.alignItems = Align.Center;
                r.style.marginTop = 3;
                VisualElement words = Quiet(r);
                words.style.flexGrow = 1; words.style.flexShrink = 1; words.style.flexBasis = 0;
                words.style.marginRight = 8;
                int level = c.Level(w);
                Text(words, $"{Prices.Names[(int)w]}　{(level == 0 ? "還沒有" : "零一二三"[level] + "級")}", 15, bold);
                Label about = Text(words, Prices.Gives[(int)w], 12, plain);
                about.style.whiteSpace = WhiteSpace.Normal;
                about.style.opacity = .8f;
                (int Gold, double Time)? next = Prices.Next(w, level);
                bool rising = c.Building != null && c.Building.Work == w;
                string cant = war.CantBuild(c, w);
                Button b = Btn(r, rising ? "正在蓋" : next == null ? "滿級" : $"{(level == 0 ? "蓋" : "升級")} {next.Value.Gold} 金", () => { if (war.Build(c, w)) { game.Sounds.Tap("reed"); citySaid = null; CityPanel(); } });
                Font(b, bold, 14);
                b.style.minHeight = 34; b.style.width = 104;
                b.tooltip = cant ?? "";
                Enable(b, cant == null);
                if (rising) buildFill = Meter(body);
                else if (cant != null && next != null && c.Building == null) { b.text = cant; Font(b, plain, 13); }
            }

            Label hire = Text(body, $"招兵　<size=13>現有 {war.Count(0)} 隊，最多 {War.Most} 隊</size>", 15, bold);
            hire.style.marginTop = 10;
            VisualElement grid = Row(body);
            grid.style.flexWrap = Wrap.Wrap;
            foreach (string t in roster)
            {
                string cant = war.CantHire(c, t);
                Button b = Btn(grid, $"{Units.Types[t].Name}\n<size=12>{(cant ?? $"{Prices.Hire(t)} 金 {Prices.Men(t)} 人")}</size>", () => { if (war.Hire(c, t)) { game.Sounds.Tap("reed"); citySaid = null; CityPanel(); } });
                Font(b, bold, 15);
                b.style.width = 91; b.style.minHeight = 44;
                Pad(b, 2, 2);
                b.style.marginTop = 4; b.style.marginRight = 4;
                Enable(b, cant == null);
            }
            if (c.Hiring.Count > 0)
            {
                Label q = Text(body, "練兵中：" + string.Join("、", c.Hiring.Select(j => Units.Types[j.Type].Name)), 13, plain);
                q.style.marginTop = 6;
                hireFill = Meter(body);
            }
            if (inside.Count == 0) return;
            Button all = Btn(body, $"選取城裡的 {inside.Count} 隊", () => game.Only(war.Field.Units.Where(u => u.Side == 0 && u.Live && war.Inside(u) == c)));
            all.style.marginTop = 8;
            all.style.minHeight = 36;
        }

        /* ---- 城的名牌 ---- */

        private void Plates(float w, float h)
        {
            War war = game.War;
            bool on = war != null && game.Phase == Phase.Play;
            Visible(plateLayer, on);
            if (!on) return;
            if (platesOf != war)
            {
                platesOf = war;
                plateLayer.Clear();
                plates.Clear();
                foreach (City c in war.Cities)
                {
                    var p = new Plate { City = c };
                    City city = c;
                    p.Box = Btn(plateLayer, "", () => OpenCity(cityOpen == city.Id ? null : city));
                    p.Box.style.position = Position.Absolute;
                    p.Box.style.left = p.Box.style.top = 0;
                    p.Box.style.width = 112;
                    p.Box.style.alignItems = Align.Center;
                    p.Box.style.justifyContent = Justify.Center;
                    Pad(p.Box, 1, 2);
                    p.Box.RegisterCallback<WheelEvent>(e => game.Controls.Wheel(e.mousePosition, e.delta.y));      // 指著名牌也能推進去
                    p.Name = Text(p.Box, c.Name, 20, serif);
                    p.Name.style.color = Color.white;
                    p.Note = Text(p.Box, "", 11, bold);
                    p.Note.style.color = Color.white;
                    p.Fill = Quiet(p.Box);
                    p.Fill.style.position = Position.Absolute;
                    p.Fill.style.left = p.Fill.style.bottom = 0;
                    p.Fill.style.height = 3;
                    p.Fill.style.backgroundColor = Gilt;
                    plates.Add(p);
                }
            }
            foreach (Plate p in plates)
            {
                City c = p.City;
                // 拉近時牌子掛在城樓上方，拉遠時浮在城的正上方
                float far = Mathf.InverseLerp(150, 700, (float)game.Rig.D);
                bool seen = game.ToScreen(c.X, 34 + game.Rig.D * .03, M.Mix(c.Fort.Z, c.Z, far), out Vector2 at) && at.x > -40 && at.x < w + 40 && at.y > 20 && at.y < h;
                Visible(p.Box, seen);
                if (!seen) continue;
                p.Box.style.backgroundColor = Kit.Hex(Palette.Of[game.War.States[c.Side]].Ui);
                Border(p.Box, 2, c.Threat ? Mathf.Sin(Time.unscaledTime * 6) > 0 ? Cinnabar : Color.white : cityOpen == c.Id ? Color.white : Gilt);
                string note = c.Siege ? c.Side == 0 ? "敵軍攻城" : "正在攻城" : c.Threat ? "兵臨城下" : c.Side != 0 ? "" : c.Building != null ? $"蓋{Prices.Names[(int)c.Building.Work]}" : c.Hiring.Count > 0 ? "練兵" : "";
                if (note != p.Said) { p.Said = note; p.Note.text = note; Visible(p.Note, note.Length > 0); }
                float tall = note.Length > 0 ? 60 : 44;      // 兩行字要高一點，不然第二行會被切掉
                p.Box.style.height = p.Box.style.minHeight = tall;
                p.Box.style.translate = new Translate(at.x - 56, at.y - tall);
                double share = c.Siege ? c.Craft : c.Side != 0 ? 0 : c.Building != null ? c.Building.Part : c.Hiring.Count > 0 ? c.Hiring[0].Part : 0;
                p.Fill.style.width = Length.Percent((float)share * 100);
            }
        }

        /* ---- 大軍旗 ---- */

        /// <summary>拉遠時，同一邊靠在一起的隊伍合成一面旗。</summary>
        private void Hosts(float w, float h)
        {
            foreach (Banner b in hosts) { b.On = false; b.Units.Clear(); }
            if (game.War != null && game.Phase == Phase.Play && game.Rig.D > ZhanguoGame.Afar)
            {
                int n = 0;
                foreach (Unit u in game.W.Units)
                {
                    if (u.Men.Count == 0 || !game.ToScreen(u.Cx, 8, u.Cz, out Vector2 at) || at.x < -30 || at.x > w + 30 || at.y < 60 || at.y > h) continue;
                    Banner b = null;
                    for (int i = 0; i < n; i++) if (hosts[i].Units[0].Side == u.Side && (hosts[i].Spot - at).sqrMagnitude < 52 * 52) { b = hosts[i]; break; }
                    if (b == null)
                    {
                        if (n == hosts.Count) hosts.Add(Hoist());
                        b = hosts[n++];
                        b.Spot = at;
                        b.On = true;
                    }
                    b.Units.Add(u);
                }
            }
            foreach (Banner b in hosts)
            {
                Visible(b.Box, b.On);
                if (!b.On) continue;
                Unit lead = b.Units.FirstOrDefault(u => u.General != null) ?? b.Units[0];
                bool chosen = b.Units.Any(game.Selected.Contains);
                b.At = new Rect(b.Spot.x - 27, b.Spot.y - 62, 54, 62);
                b.Box.style.translate = new Translate(b.At.x, b.At.y);
                b.Cloth.style.backgroundColor = Kit.Hex(Palette.Of[lead.State].Ui);
                Border(b.Cloth, chosen ? 3 : 2, chosen ? Kit.Hex(0xffe9a8) : lead.Side == 1 ? Kit.Hex(0xe8432a) : Kit.Hex(0x140b0a, .8f));
                b.Word.text = (lead.General ?? game.Scen.Names[lead.Side]).Substring(0, 1);
                b.Count.text = (b.Units.Any(u => u.Busy > 2) ? "交戰 " : "") + b.Units.Sum(u => u.Men.Count);
            }
        }

        private Banner Hoist()
        {
            var b = new Banner { Box = Quiet(tagLayer) };
            b.Box.style.position = Position.Absolute;
            b.Box.style.left = b.Box.style.top = 0;
            b.Box.style.width = 54; b.Box.style.height = 62;
            b.Box.style.alignItems = Align.Center;
            VisualElement pole = Quiet(b.Box);
            pole.style.position = Position.Absolute;
            pole.style.left = 3; pole.style.top = -4;
            pole.style.width = 4; pole.style.height = 66;
            pole.style.backgroundColor = Kit.Hex(0xc9a24e);
            b.Cloth = Quiet(b.Box);
            b.Cloth.style.width = 46; b.Cloth.style.height = 40;
            b.Cloth.style.marginLeft = 6;
            b.Cloth.style.justifyContent = Justify.Center;
            b.Word = Text(b.Cloth, "", 27, serif);
            b.Word.style.color = Color.white;
            b.Word.style.unityTextAlign = TextAnchor.MiddleCenter;
            b.Count = Text(b.Box, "", 12, bold);
            b.Count.style.color = Color.white;
            b.Count.style.backgroundColor = Kit.Hex(0x140b0a, .78f);
            b.Count.style.marginTop = 2; b.Count.style.marginLeft = 6;
            Pad(b.Count, 0, 4);
            Round(b.Count, 3);
            return b;
        }

        /// <summary>這一隊現在併在哪一面大旗底下，沒有併就是 null。</summary>
        internal List<Unit> Host(Unit u) => hosts.FirstOrDefault(b => b.On && b.Units.Contains(u))?.Units;

        /* ---- 勝負 ---- */

        internal void WarResult(bool win, List<(string, string)> rows)
        {
            VisualElement b = Page(win ? "河西歸秦" : "咸陽失守", win ? "三座城都插上了秦國的旗。" : "魏軍進了咸陽。下次多留幾隊守城，或早一點回援。", false, ("再打一次", game.Begin), ("繼續玩下去", game.CarryOn), ("主選單", Menu));
            Rows(b, rows);
            b.style.marginBottom = 6;
        }
    }
}
