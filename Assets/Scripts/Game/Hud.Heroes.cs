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
    /// <summary>用人的介面：武將的名單和一個人的詳細、替一支軍隊或一座城挑人、關著的人怎麼處置，還有軍隊的主將和補給。</summary>
    internal sealed partial class Hud
    {
        /// <summary>名單上點到的人。</summary>
        private string chosen;
        /// <summary>罷歸和處死要按兩次，第一次記住是誰。</summary>
        private string doomed;

        /* ---- 小東西 ---- */

        private readonly Dictionary<string, float> scrolled = new Dictionary<string, float>();

        /// <summary>可以捲的一欄。id 相同就當同一欄，重畫之後停在原來的地方。</summary>
        private VisualElement Scroller(VisualElement parent, string id)
        {
            var s = Add(parent, new ScrollView(ScrollViewMode.Vertical));
            s.style.flexShrink = 1;
            Dress(s);
            float was = scrolled.TryGetValue(id, out float y) ? y : 0;
            void Back(GeometryChangedEvent e)      // 第一次排好版面，才知道可以捲多長
            {
                s.contentContainer.UnregisterCallback<GeometryChangedEvent>(Back);
                s.verticalScroller.value = was;
                s.verticalScroller.valueChanged += v => scrolled[id] = v;
            }
            s.contentContainer.RegisterCallback<GeometryChangedEvent>(Back);
            return s.contentContainer;
        }

        /// <summary>只能上下捲，捲軸換成漆色的細條，不用內建的白色那種。</summary>
        private static void Dress(ScrollView s)
        {
            s.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            Scroller bar = s.verticalScroller;
            bar.style.width = 12;
            bar.style.backgroundColor = Color.clear;
            Border(bar, 0, Color.clear);
            Visible(bar.lowButton, false);
            Visible(bar.highButton, false);
            bar.slider.style.marginTop = bar.slider.style.marginBottom = 0;      // 兩頭的箭頭拿掉了，軌道補滿
            bar.slider.style.width = 12;
            void Paint(string part, float left, float wide, Color c)
            {
                VisualElement e = bar.slider.Q(className: "unity-base-slider__" + part);
                if (e == null) return;
                e.style.left = left; e.style.width = wide; e.style.marginLeft = 0;
                e.style.backgroundColor = c;
                Border(e, 0, Color.clear);
                Round(e, wide / 2);
            }
            Paint("tracker", 5, 4, Lacquer2);
            Paint("dragger", 3, 8, Rim);
            Paint("dragger-border", 3, 8, Color.clear);
        }

        private static string Skilled(Hero h) => string.Join("　", Hero.Skills.Select((n, i) => $"{n} {h.Skill[i]}"));
        private static string Native(Hero h) => (h.Home == "zhou" ? "周" : Lords.Name(h.Home) + "國") + "人";
        private string Loyalty(Hero h) => h.Loyal <= World.Restless ? Alarm($"{h.Loyal}") : $"{h.Loyal}";

        /// <summary>這個人現在在做什麼。</summary>
        private string Post(Hero h)
        {
            if (h.Pledge) return h.Holder == Me ? $"{Lords.Name(h.Realm)}國的質子" : $"在{Lords.Name(h.Holder)}當質子";
            if (h.Holder != null) return h.Holder == Me ? $"關著，{Lords.Name(h.Realm)}國的" : $"被{Lords.Name(h.Holder)}關著";
            if (h.Realm != Me) return "來求見";
            if (h.Plot != 0) return Era.Deed(h.Envoy, h.Plot, h.Aim) + "，下一季見分曉";
            if (h.Envoy != null) return $"出使{Lords.Name(h.Envoy)}" + (h.Due >= 0 ? "，下一季到" : "");
            if (h.Due >= 0) return h.ToHost >= 0 ? "去接軍隊，下一季到" : $"去{Era.Towns[h.ToTown].Name}，下一季到";
            if (Era.HostOf(h) is Host a) return "帶兵，" + (Era.TownAt(a) is Town at ? $"在{at.Name}" : a.Siege >= 0 ? $"在圍{Era.Towns[a.Siege].Name}" : "在外面");
            return Era.TownOf(h) is Town t ? $"守{t.Name}" : Era.Homeward(h) ? "回都城的路上" : "閒著";
        }

        /// <summary>一條橫條。</summary>
        private static void Gauge(VisualElement parent, float wide, float share, Color c)
        {
            VisualElement back = Quiet(parent), on = Quiet(back);
            if (wide > 0) back.style.width = wide; else back.style.flexGrow = 1;
            back.style.height = 7;
            back.style.backgroundColor = Kit.Hex(0x3a2420);
            Round(back, 3);
            on.style.height = 7;
            on.style.width = Length.Percent(Mathf.Clamp01(share) * 100);
            on.style.backgroundColor = c;
            Round(on, 3);
        }

        /// <summary>名單的一行：名字、四項能力、在做什麼、最後一欄。</summary>
        private VisualElement HeroLine(VisualElement parent, Hero h, string last, bool on, Action click)
        {
            Button r = Btn(parent, "", click);
            r.style.flexDirection = FlexDirection.Row;
            r.style.alignItems = Align.Center;
            r.style.minHeight = 30;
            r.style.backgroundColor = on ? Lacquer2 : Color.clear;
            Border(r, 1, on ? Gilt : Color.clear);
            Pad(r, 1, 6);
            r.style.unityTextAlign = TextAnchor.MiddleLeft;      // 按鈕裡的字預設置中，對不齊上面的標題
            Text(r, h.Name, 15, bold).style.width = 74;
            foreach (int n in h.Skill)
            {
                Label l = Text(r, $"{n}", 14, n >= 60 ? bold : plain);
                l.style.width = 30;
                l.style.color = n >= 75 ? Gilt : Pale;
                l.style.opacity = n >= 45 ? 1 : .6f;
            }
            Label post = Text(r, Post(h), 14, plain);
            post.style.flexGrow = 1; post.style.flexShrink = 1; post.style.overflow = Overflow.Hidden;
            Label end = Text(r, last, 14, bold);
            end.style.unityTextAlign = TextAnchor.MiddleRight;
            return r;
        }

        private void HeroHead(VisualElement parent, string title, string last)
        {
            VisualElement r = Row(parent);
            r.style.alignItems = Align.FlexEnd;
            r.style.marginTop = 8;
            Pad(r, 0, 7);
            void Cell(string text, float wide) { Label l = Text(r, text, 13, bold); l.style.color = Gilt; if (wide > 0) l.style.width = wide; else l.style.flexGrow = 1; }
            Cell(title, 74);
            foreach (string n in Hero.Skills) Cell(n, 30);
            Cell("差事", 0);
            Text(r, last, 13, bold).style.color = Gilt;
        }

        /* ---- 武將的名單 ---- */

        internal void ShowHeroes(string name = null)
        {
            if (name != null) chosen = name;
            Hero[] mine = Era.HeroesOf(Me).OrderBy(h => Era.HostOf(h) != null ? 0 : Era.TownOf(h) != null ? 1 : 2).ThenByDescending(h => h.Skill.Sum()).ThenBy(h => h.Name, StringComparer.Ordinal).ToArray(), guests = Era.Guests(Me).ToArray();
            Hero[] lost = Era.Heroes.Where(h => !h.Pledge && h.Realm == Me && h.Holder != null).ToArray(), held = Era.Heroes.Where(h => !h.Pledge && h.Holder == Me).ToArray(), pledged = Era.Heroes.Where(h => h.Pledge && (h.Realm == Me || h.Holder == Me)).ToArray();
            Hero[] all = mine.Concat(guests).Concat(pledged).Concat(held).Concat(lost).ToArray();
            Hero on = all.FirstOrDefault(h => h.Name == chosen) ?? all.FirstOrDefault();
            chosen = on?.Name;
            VisualElement two = Row(Form("武將", 930, ("關閉", CloseSheet)));
            VisualElement left = Quiet(two), right = Quiet(two);
            left.style.width = 440; left.style.marginRight = 24;
            left.style.height = right.style.height = 520;
            right.style.flexGrow = 1; right.style.flexBasis = 0;
            left.pickingMode = right.pickingMode = PickingMode.Position;
            VisualElement list = Scroller(left, "武將");
            void Group(string title, Hero[] who, string last, Func<Hero, string> say)
            {
                if (who.Length == 0) return;
                HeroHead(list, title, last);
                foreach (Hero h in who) { string one = h.Name; HeroLine(list, h, say(h), h == on, () => { doomed = null; ShowHeroes(one); }); }
            }
            Group("我國", mine, "忠誠", Loyalty);
            Group("來求見", guests, "費用", h => $"{World.Fee(h)} 金");
            Group("質子", pledged, "還有", h => $"{Stay(h)} 季");
            Group("關在別國", lost, "贖金", h => $"{World.Price(h)} 金");
            Group("關在我國", held, "肯歸順", h => $"{Math.Round(Era.Sway(h) * 100)}%");
            if (on == null) Para(right, "現在一個人也沒有。每年春天會有人來求見。", 16, 0); else Person(Scroller(right, "人" + on.Name), on);
        }

        /// <summary>一個人的詳細，和能對他做的事。</summary>
        private void Person(VisualElement body, Hero h)
        {
            bool mine = h.Realm == Me && h.Holder == null;
            VisualElement top = Row(body);
            top.style.alignItems = Align.FlexEnd;
            Label name = Text(top, h.Name, 28, serif);
            name.style.color = Gilt; name.style.marginRight = 12;
            Text(top, $"{Native(h)}，{Era.AgeOf(h)} 歲{(h.Level > 0 ? $"，{h.Level} 級" : "")}", 15, plain).style.marginBottom = 4;
            Label note = Para(body, Era.Epoch.Who(h.Name)?.Note ?? "虛構的人物。", 14, 8);
            note.style.opacity = .85f;

            for (int i = 0; i < 4; i++)
            {
                int k = i, n = h.Skill[i];
                VisualElement r = Row(body);
                r.style.alignItems = Align.Center;
                r.style.minHeight = 28;
                Label a = Text(r, Hero.Skills[i], 16, bold);
                a.style.color = Gilt; a.style.width = 24;
                Gauge(r, 88, n / (float)Hero.Best, Gilt);
                Label v = Text(r, $"{n}", 16, bold);
                v.style.width = 34; v.style.marginLeft = 9;
                Label gives = Text(r, Hero.Gives(i, n, World.Weight(Era.Of(h.Realm == "" ? Me : h.Realm))), 14, plain);
                gives.style.flexGrow = 1; gives.style.flexShrink = 1; gives.style.whiteSpace = WhiteSpace.Normal;
                if (mine && h.Spare > 0) Mini(r, "加 5", MyTurn && n < Hero.Best, () => { game.Did(Era.Train(h, k)); ShowHeroes(); });
            }
            if (h.Trait != Trait.None) Fact(body, "特性", $"{Tint(Traits.Name(h.Trait))}，{Traits.Gives(h.Trait)}").style.marginTop = 4;
            Fact(body, "差事", Post(h));
            if (h.Realm != "") Fact(body, "功勞", h.Level >= Hero.Top ? $"{h.Merit}，已經升到頂" : $"{h.Merit}，到 {World.Need(h.Level)} 升 {h.Level + 1} 級" + (mine && h.Spare > 0 ? Tint("。可以挑一項能力加 5") : ""));
            if (mine)
            {
                int goal = Era.Faith(h);
                Fact(body, "忠誠", Loyalty(h) + (goal == h.Loyal ? "" : $"，會{(goal > h.Loyal ? "升" : "掉")}到 {goal}") + (h.Loyal < World.Leaves ? Alarm("。春天可能會走，別國也可能來招攬") : h.Loyal <= World.Restless ? Alarm("。別國可能來招攬") : ""));
                Para(body, string.Join("、", Era.Bonds(h).Select(b => $"{b.Why} {Signed(b.Points)}")), 13, 4).style.opacity = .75f;
            }

            VisualElement acts = Row(body);
            acts.style.flexWrap = Wrap.Wrap;
            acts.style.marginTop = 8;
            Button Act(string text, bool on, Action click) { Button b = Mini(acts, text, on && MyTurn, click); b.style.marginRight = 6; b.style.marginBottom = 5; return b; }
            // 下命令，成了就說 done，然後重畫這張表
            void Order(string no, string done) { doomed = null; if (game.Did(no)) RealmSay(done); ShowHeroes(); }
            void Sure(string text, string really, Func<string> order, string done) { Button b = Twice(acts, h.Name + text, text, really, () => Order(order(), done), () => ShowHeroes()); b.style.marginRight = 6; b.style.marginBottom = 5; }
            string more = null;
            if (mine)
            {
                bool busy = h.Due >= 0 || h.Envoy != null || Era.HostOf(h) != null || Era.TownOf(h) != null;
                Act(busy ? "換差事" : "派差事", true, () => ShowPosts(h));
                if (busy) Act("召回", true, () => Order(Era.Appoint(h, -1, -1), Era.Homeward(h) ? $"{h.Name}動身回都城，下一季到。" : $"{h.Name}在都城待命。"));
                Act($"賞 {World.Prize} 金", h.Gift != Era.Season && Era.Of(Me).Gold >= World.Prize, () => Order(Era.Reward(h), $"{h.Name}領了賞，忠誠多 10。"));
                Sure("罷歸", $"真的讓{h.Name}走", () => Era.Release(h), $"{h.Name}離開了。");
                more = $"每季俸祿 {World.WageOf(Era.Of(Me))} 金。派去別的地方，或從別的地方召回，都要下一季才到。";
            }
            else if (h.Visit == Me)
            {
                Act($"錄用　{World.Fee(h)} 金", Era.Of(Me).Gold >= World.Fee(h), () => Order(Era.Recruit(Me, h), $"{h.Name}替我國做事了，派個差事給他吧。"));
                more = $"之後每季俸祿 {World.WageOf(Era.Of(Me))} 金。明年春天以前沒有錄用，他就去別的國家。";
            }
            else if (h.Pledge) more = $"{(h.Holder == Me ? $"{Lords.Name(h.Realm)}送來的" : $"我們送去{Lords.Name(h.Holder)}的")}質子，還有 {Stay(h)} 季就回去，這段時間收下他的那一國態度多 10。送他去的那一國先動手，他就成了俘虜；收下他的那一國先動手，他就回家。";
            else if (h.Holder == Me)
            {
                Act($"勸降　{Math.Round(Era.Sway(h) * 100)}%", h.Asked != Era.Season, () => Order(Era.Persuade(h), $"{h.Name}歸順了。"));
                Act($"要贖金　{World.Price(h)} 金", true, () => Order(Era.Ransom(h), $"{Lords.Name(h.Realm)}付了贖金，{h.Name}回去了。"));
                Sure("處死", $"真的處死{h.Name}", () => Era.Execute(h), $"{h.Name}死了。");
                more = "勸降一季一次，關得越久越肯。停戰的時候會放人。處死會讓替我國做事的同鄉寒心。";
            }
            else
            {
                Act($"付贖金　{World.Price(h)} 金", Era.Of(Me).Gold >= World.Price(h), () => Order(Era.Ransom(h), $"{h.Name}回來了。"));
                more = $"關得越久，越可能歸順{Lords.Name(h.Holder)}。兩國停戰的時候也會放人。";
            }
            Para(body, more, 13, 0).style.opacity = .75f;
        }

        /* ---- 派差事 ---- */

        private void Send(Hero h, Host a, Town t)
        {
            string no = Era.Appoint(h, a?.Id ?? -1, t?.Place ?? -1);
            if (!game.Did(no)) return;
            CloseSheet();
            RealmSay(h.Due >= 0 ? $"{h.Name}上路了，下一季到任。" : a != null ? $"{h.Name}接下這支軍隊。" : $"{h.Name}當了{t.Name}的郡守。");
        }

        /// <summary>一支軍隊或一座城換這個人來，會好多少。</summary>
        private string Gain(Hero h, Host a, Town t)
        {
            string trait = h.Trait == Trait.None ? "" : $"，{Traits.Name(h.Trait)}";
            if (a != null) { double p = Math.Round(Odds.Better(a, h) * 100); return (p == 0 ? "和裨將差不多" : $"戰力{(p > 0 ? "多" : "少")} {Math.Abs(p)}%") + trait; }
            return $"收入多 {Era.IncomeOf(t, h) - Era.IncomeOf(t, null)} 金，民心多 {Hero.Favor(h.Skill[Hero.Rule]) * World.Weight(Era.Of(Me)) + (h.Trait == Trait.Heart ? 8 : 0)}{trait}";
        }

        /// <summary>替這個人挑差事。</summary>
        private void ShowPosts(Hero h)
        {
            VisualElement b = Form($"派{h.Name}去哪裡？", 780, ("返回", () => ShowHeroes(h.Name)));
            Para(b, Skilled(h) + (h.Trait == Trait.None ? "" : $"　{Tint(Traits.Name(h.Trait))}，{Traits.Gives(h.Trait)}"), 15, 4);
            VisualElement Line(string name, string now, string gain, bool here, Action go)
            {
                VisualElement r = Row(b);
                r.style.alignItems = Align.Center;
                Pad(r, 2, 0);
                Text(r, name, 15, bold).style.width = 200;
                Text(r, now, 14, plain).style.width = 190;
                Text(r, gain, 14, plain).style.flexGrow = 1;
                if (go != null) Mini(r, here ? "在這裡" : "派去", !here && MyTurn, go);
                return r;
            }
            Heading(b, "帶兵");
            foreach (Host x in Era.HostsOf(Me))
            {
                Host a = x;
                Line((Era.TownAt(a) is Town at ? $"在{at.Name}" : ZhanguoGame.LandName(a.Cell)) + $"，{a.Troops.Sum(t => t.N) + a.Guard} 人", a.Hero == null ? "裨將帶著" : $"{a.General}帶著", Gain(h, a, null), a.Hero == h || h.ToHost == a.Id, () => Send(h, a, null));
            }
            Heading(b, "出使");
            string[] bars = Era.Great.Where(Shady).Select(o => Era.NoSpy(h, o)).ToArray();
            if (bars.Length > 0 && bars.All(n => n != null)) Para(b, $"現在不能派{h.Name}去用計：{bars[0]}。", 13, 2).style.opacity = .75f;
            foreach (string x in Era.Great.Where(o => o != Me))
            {
                string to = x;
                Hero there = Era.Heroes.Find(o => o.Envoy == to && o.Realm == Me);
                bool war = Era.AtWar(Me, to);
                VisualElement r = Line($"{Lords.Name(to)}　對我們 {Mood(Era.Regard(to, Me))}", war ? "在打仗，只能潛入" : there == null ? "沒有使者" : $"{there.Name}在那裡", war ? "" : Sent(h), there == h, war ? (Action)null : () => { if (game.Did(Era.Dispatch(h, to))) { CloseSheet(); RealmSay($"{h.Name}出使{Lords.Name(to)}，下一季到。"); } });
                if (Shady(to)) Mini(r, "用計", MyTurn && Era.NoSpy(h, to) == null, () => ShowPlots(to, h.Name)).style.marginLeft = 6;
            }
            Heading(b, "守城");
            foreach (Town x in Era.TownsOf(Me).OrderByDescending(t => Era.IncomeOf(t, h) - Era.IncomeOf(t, null)).ThenBy(t => t.Place))
            {
                Town t = x;
                Line(t.Name, t.Keeper == null ? "沒有郡守" : $"郡守{t.Keeper.Name}", Gain(h, null, t), t.Keeper == h || h.ToTown == t.Place, () => Send(h, null, t));
            }
        }

        /// <summary>替這支軍隊（a）或這座城（t）挑人，另一個是 null。</summary>
        internal void ShowPick(Host a, Town t)
        {
            Hero now = a != null ? a.Hero : t.Keeper;
            VisualElement b = Form(a != null ? "誰來帶這支軍隊？" : $"誰來守{t.Name}？", 760, ("返回", CloseSheet));
            Hero[] all = Era.HeroesOf(Me).ToArray();
            if (all.Length == 0) { Para(b, "沒有可以派的人。每年春天會有人來求見。", 16, 0); return; }
            HeroHead(b, "", "");
            foreach (Hero x in all.OrderByDescending(h => a != null ? Odds.Better(a, h) : h.Skill[Hero.Rule] + (h.Trait == Trait.Heart || h.Trait == Trait.Trade ? 20 : 0)).ThenBy(h => h.Name, StringComparer.Ordinal))
            {
                Hero h = x;
                bool here = h == now || (a != null ? h.ToHost == a.Id : h.ToTown == t.Place);
                VisualElement r = Row(b);
                r.style.alignItems = Align.Center;
                HeroLine(r, h, Gain(h, a, t), here, () => ShowHeroes(h.Name)).style.flexGrow = 1;
                Button go = Mini(r, here ? "在這裡" : "派來", !here && MyTurn, () => Send(h, a, t));
                go.style.marginLeft = 8; go.style.width = 72;
            }
            if (now != null) Mini(b, a != null ? $"召回{now.Name}，交給裨將帶" : $"召回{now.Name}", MyTurn, () => { if (game.Did(Era.Appoint(now, -1, -1))) CloseSheet(); }).style.marginTop = 8;
        }

        /* ---- 結束這一季之前 ---- */

        /// <summary>用人的事裡該提醒的。每季都會念的只有真的能做點什麼的。</summary>
        private IEnumerable<(string Text, Action See)> Staff()
        {
            Hero[] mine = Era.HeroesOf(Me).ToArray();
            string Some(IEnumerable<Hero> who) { string[] n = who.Select(h => h.Name).ToArray(); return string.Join("、", n.Take(4)) + (n.Length > 4 ? $"等 {n.Length} 人" : ""); }
            Hero[] spare = mine.Where(h => h.Spare > 0).ToArray();
            if (spare.Length > 0) yield return ($"{Some(spare)}升級了，可以挑一項能力加 5", () => ShowHeroes(spare[0].Name));
            Hero[] idle = mine.Where(h => h.Due < 0 && h.Envoy == null && Era.HostOf(h) == null && Era.TownOf(h) == null).ToArray();
            if (idle.Length > 0 && (Era.HostsOf(Me).Any(h => h.Hero == null && h.Troops.Count > 0) || Era.TownsOf(Me).Any(t => t.Keeper == null && mine.All(h => h.ToTown != t.Place)))) yield return ($"閒著的人：{Some(idle)}。還有軍隊沒有主將，或城沒有郡守", () => ShowHeroes(idle[0].Name));
            Hero[] guests = Era.Guests(Me).Where(h => h.Since == Era.Season && World.Fee(h) <= Era.Of(Me).Gold).ToArray();
            if (guests.Length > 0) yield return ($"有人來求見：{Some(guests)}", () => ShowHeroes(guests[0].Name));
            Hero[] sour = mine.Where(h => h.Loyal < 40 && Era.Faith(h) < 40).ToArray();
            if (sour.Length > 0) yield return ($"忠誠很低：{Some(sour)}。低於 {World.Leaves}，春天就可能走", () => ShowHeroes(sour[0].Name));
            Hero[] held = Era.Heroes.Where(h => h.Holder == Me && !h.Pledge && h.Asked != Era.Season).ToArray();
            if (held.Length > 0) yield return ($"這一季還沒勸降：{Some(held)}", () => ShowHeroes(held[0].Name));
        }

        /* ---- 左側面板用的 ---- */

        /// <summary>主將或郡守那一行，指著看每一項有什麼用。</summary>
        private void Leader(VisualElement body, string title, Hero h, string none)
        {
            if (h == null) { Fact(body, title, none); return; }
            Explain(Fact(body, title, Skilled(h) + (h.Trait == Trait.None ? "" : $"　{Tint(Traits.Name(h.Trait))}")), h.Name, null,
                string.Join("\n", Enumerable.Range(0, 4).Select(i => $"{Hero.Skills[i]}：{Hero.Gives(i, h.Skill[i], World.Weight(Era.Of(h.Realm)))}")) + (h.Trait == Trait.None ? "" : $"\n{Traits.Name(h.Trait)}：{Traits.Gives(h.Trait)}"));
        }

        /// <summary>補給：剩多少、這一季會加減多少、糧從哪裡來。</summary>
        private void Supplies(VisualElement body, Host h)
        {
            int change = Era.Ration(h);
            Town at = Era.TownAt(h);
            (string where, bool bad) = at != null ? (Era.Besieged(at) ? "吃城裡的存糧" : "在城裡補滿", false) : Road(h);
            bad |= h.Supply + change < World.Thin;
            string text = $"{h.Supply}{(change == 0 ? "" : $"（{Signed(change)}）")}　{where}{(h.Supply + change < 0 ? "，士兵會逃亡" : "")}";
            VisualElement r = Fact(body, "補給", bad ? Alarm(text) : text);
            VisualElement bar = Row(body);
            bar.style.marginLeft = 62; bar.style.marginBottom = 3;
            Gauge(bar, 0, h.Supply / 100f, h.Supply < World.Thin ? Warn : Gilt);
            Explain(r, "補給", null, $"在城裡一季補滿，在自己的地界一季加 50。到了外面一季少 15，冬天再少 10；糧送不到，一季少 30。低於 {World.Thin}，有人餓得上不了場，其他人開戰時士氣也低；見底了，每季逃掉一成人。\n糧道是地圖上那條點線，最長 {World.Haul:0} 公里。敵軍站到旁邊就斷；派軍隊貼住他們，或把他們趕走，才會再通。");
        }

        /// <summary>城外的軍隊，糧從哪裡來；第二個是糧送不送得到。</summary>
        private (string Text, bool Bad) Road(Host h)
        {
            (Town from, _, Host cut) = Era.Line(h);
            return from == null ? (Era.NoRoad(h) + "，糧送不到", true) : cut != null ? ($"從{from.Name}來的糧道被{Lords.Name(cut.Realm)}的{cut.General ?? Clash.Nameless}截斷", true) : ($"糧從{from.Name}來", false);
        }

        /// <summary>交戰表單上這一方的主將，和餓著的人。</summary>
        private string Captain(Side s)
        {
            string text = s.Hero == null ? "裨將領兵" : $"統 {s.Hero.Skill[Hero.Lead]}　勇 {s.Hero.Skill[Hero.Valor]}{(s.Hero.Trait == Trait.None ? "" : "　" + Tint(Traits.Name(s.Hero.Trait)))}";
            int idle = s.Troops.Sum(t => t.N - s.Up(t));
            return text + (idle > 0 ? Alarm($"　糧不夠，{idle} 人上不了場") : "") + (s.Low > 0 ? Alarm($"　{(s.Town >= 0 ? "被圍久了" : "餓著肚子")}，士氣少 {s.Low:0}") : "");
        }

        /// <summary>主將讓兩邊的戰力差多少，沒有差就是 null。</summary>
        private static string Sway(Clash c, int me)
        {
            var list = new List<string>();
            foreach (int s in new[] { me, 1 - me })
            {
                string whose = s == me ? "我軍" : "敵軍";
                double p = Math.Round(Odds.Lift(c.Sides[s], s, c.Wall) * 100, 1), law = Math.Round(c.Sides[s].Drill * 100, 1);
                if (p != 0) list.Add($"{c.Sides[s].General}讓{whose}戰力{(p > 0 ? "多" : "少")} {Math.Abs(p):0.#}%");
                if (law > 0) list.Add($"{whose}操練有素、士氣高，戰力多 {law:0.#}%");
            }
            return list.Count == 0 ? null : string.Join("，", list);
        }
    }
}
