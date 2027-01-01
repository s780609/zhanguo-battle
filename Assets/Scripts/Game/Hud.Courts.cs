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
    /// <summary>外交的介面：各國一覽、和一國的邦交、使者、合縱、宣戰，還有別國來提議時的表單。談判的秤在 Hud.Deals.cs。</summary>
    internal sealed partial class Hud
    {
        /// <summary>外交那張表點到的國家。</summary>
        private string court;

        /// <summary>要按兩次的按鈕：第一次換成 really 那行字，再按才真的做。key 是哪一件事，redraw 重畫這張表。</summary>
        private Button Twice(VisualElement row, string key, string text, string really, Action act, Action redraw) =>
            Mini(row, doomed == key ? really : text, MyTurn, () => { bool sure = doomed == key; doomed = sure ? null : key; if (sure) act(); else redraw(); });

        /// <summary>國名的色塊。</summary>
        private Label Crest(VisualElement row, string id, float size, float wide)
        {
            Label n = Text(row, Lords.Name(id), size, serif);
            n.style.width = wide;
            n.style.backgroundColor = Kit.Hex(RealmProps.Dye(id));
            n.style.color = Color.white;
            n.style.unityTextAlign = TextAnchor.MiddleCenter;
            Pad(n, 2, 2);
            Round(n, 3);
            return n;
        }

        private static string Names(IEnumerable<string> realms) => string.Join("、", realms.Select(Lords.Name));
        /// <summary>國名，自己寫「我們」。</summary>
        private string Us(IEnumerable<string> realms) => string.Join("、", realms.Select(o => o == Me ? "我們" : Lords.Name(o)));

        private static string Mood(int n) => n <= -30 ? Alarm(Signed(n)) : n >= 30 ? Tint(Signed(n)) : Signed(n);

        /// <summary>兩國的關係，一行寫完。</summary>
        private string Standing(string id)
        {
            if (Era.AtWar(Me, id)) return Alarm(Era.Hostile(Me, id) ? "交戰中" : "已宣戰，下一季開打");
            Pact p = Era.Between(Me, id);
            var list = new List<string>();
            if (p?.Vassal == id) list.Add("臣國");
            if (p?.Vassal == Me) list.Add("宗主");
            if (Era.Leagued(Me, id)) list.Add("合縱");
            if (p != null) foreach (Treaty t in new[] { Treaty.Ally, Treaty.Pass, Treaty.Trade }) if (p.Signed[(int)t]) list.Add(World.Treaties[(int)t]);
            if (p != null && Era.Season < p.TruceUntil) list.Add($"停戰 {p.TruceUntil - Era.Season} 季");
            return list.Count == 0 ? "和平" : string.Join("、", list);
        }

        /// <summary>城和軍隊面板裡，和那一國的關係。</summary>
        private void Relation(VisualElement body, string id)
        {
            if (id == Me) return;
            Fact(body, "關係", Standing(id) + (Era.Of(id).Minor ? "" : $"　對我們 {Mood(Era.Regard(id, Me))}"));
            VisualElement row = Row(body);
            row.style.marginTop = 6;
            Mini(row, "外交", true, () => ShowCourts(id)).style.marginRight = 5;
            Overture(row, id);
        }

        /// <summary>宣戰，或打仗時談停戰。</summary>
        private void Overture(VisualElement row, string id)
        {
            if (!Era.AtWar(Me, id)) Mini(row, "宣戰", MyTurn, () => AskWar(id));
            else if (!Era.Hostile(Me, id)) Mini(row, "下一季才能談停戰", false, () => { });
            else if (Era.Of(id).Minor) Mini(row, "提議停戰", MyTurn, () => { if (game.Did(Era.OfferTruce(Me, id))) { RealmSay($"{Lords.Name(id)}答應停戰，{World.Armistice} 季之內互不宣戰。"); if (Modal) ShowCourts(id); } });
            else Mini(row, "談停戰", MyTurn, () => ShowDeal(id));
        }

        /* ---- 一覽 ---- */

        /// <summary>外交：左邊各國，右邊點到的那一國。</summary>
        internal void ShowCourts(string id = null)
        {
            if (id != null) court = id;
            List<string> rank = Era.Ranking();
            Realm[] great = Era.Realms.Where(r => !r.Dead && !r.Minor).OrderBy(r => rank.IndexOf(r.Id)).ToArray(), small = Era.Realms.Where(r => !r.Dead && r.Minor).ToArray();
            Realm on = great.Concat(small).FirstOrDefault(r => r.Id == court) ?? great.FirstOrDefault(r => r.Id != Me && Era.Asks.Any(d => d.From == r.Id)) ?? great.FirstOrDefault(r => r.Id != Me) ?? great[0];
            court = on.Id;
            VisualElement b = Form("外交", 980, ("關閉", CloseSheet));
            Omen(b);
            VisualElement two = Row(b), left = Quiet(two), right = Quiet(two);
            left.style.width = 440; left.style.marginRight = 24;
            left.style.height = right.style.height = 470;
            right.style.flexGrow = 1; right.style.flexBasis = 0;
            left.pickingMode = right.pickingMode = PickingMode.Position;
            VisualElement list = Scroller(left, "外交");
            float[] wide = { 52, 34, 62, 62 };
            void Head(params string[] cells)
            {
                VisualElement r = Row(list);
                r.style.marginTop = 6;
                Pad(r, 0, 7);
                for (int i = 0; i < cells.Length; i++)
                {
                    Label l = Text(r, cells[i], 13, bold);
                    l.style.color = Gilt;
                    if (i >= wide.Length) continue;
                    l.style.width = wide[i];
                    l.style.marginRight = i == 0 ? 10 : 6;
                    if (i > 0) l.style.unityTextAlign = TextAnchor.MiddleRight;
                }
            }
            void Line(Realm r)
            {
                string one = r.Id;
                Button l = Btn(list, "", () => { doomed = null; ShowCourts(one); });
                l.style.flexDirection = FlexDirection.Row;
                l.style.alignItems = Align.Center;
                l.style.minHeight = 34;
                l.style.backgroundColor = r == on ? Lacquer2 : Color.clear;
                Border(l, 1, r == on ? Gilt : Color.clear);
                Pad(l, 2, 6);
                l.style.unityTextAlign = TextAnchor.MiddleLeft;
                Crest(l, one, 16, wide[0]).style.marginRight = 10;
                void Cell(string text, float w)
                {
                    Label c = Text(l, text, 15, plain);
                    c.style.width = w; c.style.marginRight = 6;
                    c.style.unityTextAlign = TextAnchor.MiddleRight;
                }
                Cell($"{Era.TownsOf(one).Count()}", wide[1]);
                Cell($"{Era.Power(one):N0}", wide[2]);
                Cell(one == Me || r.Minor ? "" : Mood(Era.Regard(one, Me)), wide[3]);
                Label tie = Text(l, one == Me ? "我國" : Era.Asks.Any(d => d.From == one) ? Tint("有提議") : Standing(one), 14, plain);
                tie.style.flexGrow = 1; tie.style.flexShrink = 1; tie.style.marginLeft = 8;
                tie.style.overflow = Overflow.Hidden;
            }
            Head("", "城", "國力", "對我們", "　邦交");
            foreach (Realm r in great) Line(r);
            if (small.Length > 0) Head("小國", "", "", "", "");
            foreach (Realm r in small) Line(r);
            string[] gone = Era.Realms.Where(r => r.Dead && r.Id != Lords.Rebels).Select(r => r.Id).ToArray();
            if (gone.Length > 0) { Label l = Para(list, $"已經亡了：{Names(gone)}", 14, 0); l.style.marginTop = 6; l.style.opacity = .7f; }
            Court(Scroller(right, "國" + on.Id), on);
        }

        /// <summary>天下大勢那一條：有沒有誰獨大、有沒有合縱，和這時能做的事。</summary>
        private void Omen(VisualElement b)
        {
            VisualElement r = Row(b);
            r.style.alignItems = Align.Center;
            r.style.marginBottom = 8;
            r.style.backgroundColor = Lacquer2;
            Pad(r, 7, 12);
            Round(r, 4);
            League u = Era.Union;
            (string top, double times) = Era.Lead();
            string fear = Era.Feared, text;
            string Us(string id) => id == Me ? "我國" : Lords.Name(id);
            if (u != null)
                text = $"{Tint("合縱")}　{Names(u.Members)}聯手對付{Us(u.Target)}。" + (u.Calm > 0 ? $"{Us(u.Target)}已經不算獨大，再 {World.Calmed - u.Calm} 季就散。" : u.Target == Me ? "可以找其中一國談，請它退出。" : "");
            else if (fear != null)
                text = $"{Tint("獨大")}　{Us(fear)}的國力是第二名的 {times:0.0} 倍，各國都有戒心。" + (fear == Me ? "他們隨時可能合縱對付我們。" : Era.NoRally(Me) is string no ? no + "。" : $"我們號召的話，{Names(Era.Eager(Me))}肯加入。");
            else
                text = $"{Tint("天下")}　國力第一的是{Us(top)}，是第二名的 {times:0.0} 倍。到 {World.Looms} 倍又有 {World.Vast} 座城，就是一國獨大，各國可能合縱對付它。";
            Label l = Para(r, text, 15, 0);
            l.style.flexGrow = 1; l.style.flexShrink = 1; l.style.flexBasis = 0; l.style.marginRight = 10;
            if (u == null && fear != null && fear != Me) Mini(r, "號召合縱", MyTurn && Era.NoRally(Me) == null, () => AskUnion());
            if (u == null || u.Target == Me) return;
            if (Era.InUnion(Me)) Twice(r, "退出合縱", "退出合縱", "真的退出，信用少 15", () => { game.Did(Era.Quit(Me)); ShowCourts(); }, () => ShowCourts());
            else Mini(r, "加入", MyTurn, () => { if (Era.NoEnlist(Me, u.Members[0]) is string no) RealmSay(no); else AskUnion(); });
        }

        /// <summary>號召或加入合縱以前，把要做的事說清楚。</summary>
        private void AskUnion()
        {
            League u = Era.Union;
            string foe = Lords.Name(u?.Target ?? Era.Feared);
            string[] with = (u?.Members ?? Era.Eager(Me)).ToArray(), fights = with.Where(m => Era.AtWar(Me, m)).ToArray();
            void Go()
            {
                string no = u == null ? Era.Rally(Me) : Era.Propose(new Deal { From = Me, To = u.Members[0], Give = { new Term { Kind = Good.Join } } });
                if (game.Did(no)) { RealmSay($"和{Names(with)}合縱，對付{foe}。"); ShowCourts(); }
            }
            VisualElement b = Form(u == null ? $"號召合縱，對付{foe}？" : $"加入合縱，對付{foe}？", 540, (u == null ? "號召" : "加入", Go), ("算了", () => ShowCourts()));
            Para(b, $"一起合縱的：{Names(with)}。彼此不打仗，軍隊可以互相借道。{(fights.Length > 0 ? $"和{Names(fights)}正在打的仗會停下來。" : "")}", 16, 6);
            Para(b, $"其中一國和{foe}開戰，其他國兩季內要跟著出兵。和{foe}打的時候，軍隊的戰力多 {World.Fury * 100:0}%。", 16, 6);
            Para(b, $"自己退出，或該出兵的時候不出兵，信用少 15，{World.Shut} 季內不能再加入。{foe}不再獨大以後 {World.Calmed} 季，合縱就散。", 16, 0);
        }

        /* ---- 一國 ---- */

        private void Court(VisualElement body, Realm r)
        {
            string id = r.Id, name = Lords.Name(id);
            VisualElement top = Row(body);
            top.style.alignItems = Align.Center;
            Crest(top, id, 28, 62).style.marginRight = 12;
            Text(top, $"{Era.TownsOf(id).Count()} 城　國力 {Era.Power(id):N0}　{Era.HostsOf(id).Sum(h => h.Troops.Sum(t => t.N) + h.Guard):N0} 人", 16, plain);
            if (id == Me) { Home(body, r); return; }

            Heading(body, "邦交");
            Bonds(body, r);
            if (!r.Minor)
            {
                Heading(body, "態度");
                int now = Era.Regard(id, Me), goal = Era.Leaning(id, Me);
                Fact(body, "對我們", Mood(now) + (goal == now ? "" : $"，會慢慢{(goal > now ? "升" : "掉")}到 {Signed(goal)}"));
                Para(body, string.Join("、", Era.Motives(id, Me).Select(m => $"{m.Why} {Signed(m.Points)}")), 13, 4).style.opacity = .8f;
                Fact(body, "信用", $"{name} {Faithful(r.Trust)}　我們 {Faithful(Era.Of(Me).Trust)}");
                if (Mathf.Min(r.Trust, Era.Of(Me).Trust) < World.Fair) Para(body, $"低於 {World.Fair}，別人就不太敢和他簽約。每兩季回 1 點。", 13, 4).style.opacity = .8f;
                Heading(body, "來往");
                Affairs(body, r);
            }
            VisualElement acts = Row(body);
            acts.style.marginTop = 10;
            bool asks = Era.Asks.Any(d => d.From == id);
            if (asks) Mini(acts, "看他們的提議", MyTurn, () => { Deal d = Era.Asks.Find(x => x.From == id); Era.Asks.Remove(d); Era.Asks.Insert(0, d); AskDeal(new string[0]); }).style.marginRight = 6;
            if (!r.Minor && !Era.AtWar(Me, id)) Mini(acts, "談判", MyTurn, () => ShowDeal(id)).style.marginRight = 6;
            Overture(acts, id);
        }

        private static string Faithful(int trust) => trust < World.Fair ? Alarm($"{trust}") : $"{trust}";

        /// <summary>我國自己的那一頁。</summary>
        private void Home(VisualElement body, Realm r)
        {
            Heading(body, "我國");
            Fact(body, "信用", $"{Faithful(r.Trust)}　{(r.Trust < World.Fair ? $"低於 {World.Fair}，別國就不太敢和我們簽約。" : "")}每兩季回 1 點，毀約就掉。");
            Circle(body, Me);
            foreach ((string what, int gold) in Era.Dealings(Me)) Fact(body, what, $"每季 {Signed(gold)} 金");
        }

        /// <summary>和這一國之間的約，一條一行，能解除的旁邊有按鈕。</summary>
        private void Bonds(VisualElement body, Realm r)
        {
            string id = r.Id, name = Lords.Name(id);
            Pact p = Era.Between(Me, id);
            VisualElement Bond(string what, string more)
            {
                VisualElement l = Row(body);
                l.style.alignItems = Align.Center;
                l.style.minHeight = 34;
                Label k = Text(l, what, 15, bold);
                k.style.width = 62; k.style.color = Gilt;
                Label v = Text(l, more, 15, plain);
                v.style.flexGrow = 1; v.style.flexShrink = 1; v.style.flexBasis = 0; v.style.marginRight = 8;
                v.style.whiteSpace = WhiteSpace.Normal;
                return l;
            }
            if (Era.AtWar(Me, id)) { Bond("交戰", Era.Hostile(Me, id) ? "可以進對方的地界攻打。" : "下一季開打。"); return; }
            void Redraw() => ShowCourts(id);
            void Order(string no, string done) { if (game.Did(no)) RealmSay(done); ShowCourts(id); }
            int lines = 0;
            if (p != null && Era.Season < p.TruceUntil) { Bond("停戰", $"還有 {p.TruceUntil - Era.Season} 季，期滿以前宣戰算毀約。"); lines++; }
            if (Era.Leagued(Me, id)) { Bond("合縱", $"聯手對付{Lords.Name(Era.Union.Target)}。"); lines++; }
            // 他們正等著我們出兵，這時候解約就是見死不救；要解約的正是該打的那一國，解了也還是可以馬上打
            bool waiting = Era.Calls.Any(c => c.Who == Me && c.For == id), foe = Era.Calls.Any(c => c.Who == Me && c.Foe == id || c.Who == id && c.Foe == Me);
            string late = Alarm($"他們正在等我們出兵，現在不管就是見死不救，信用少 {World.Failing}。"), after = foe ? "" : $"{World.Parting} 季內不能向他們宣戰。";
            if (p?.Vassal == id) { Twice(Bond("臣國", $"每季向我們交 {Era.Tribute(id)} 金。被攻打時我們要出兵。{(waiting ? late : "")}"), "放手" + id, "放手", "真的放手", () => Order(Era.Unbind(Me, id), waiting ? $"我們沒有出兵，{name}不再向我們稱臣。" : $"{name}不用再向我們稱臣。{World.Parting} 季內不能向他們宣戰。"), Redraw); lines++; }
            if (p?.Vassal == Me) { Twice(Bond("宗主", $"每季向他們交 {Era.Tribute(Me)} 金。我們被攻打時，他們要出兵。自己脫離的話，他們可以馬上來打。"), "脫離" + id, "脫離", "真的脫離，信用少 40", () => Order(Era.Unbind(Me, id), $"我們不再向{name}稱臣。"), Redraw); lines++; }
            foreach (Treaty t in new[] { Treaty.Ally, Treaty.Pass, Treaty.Trade })
            {
                if (p == null || !p.Signed[(int)t]) continue;
                Treaty one = t;
                string what = World.Treaties[(int)t];
                bool fail = waiting && t == Treaty.Ally;
                Twice(Bond(what, (t == Treaty.Trade && Era.TradeOf(Me, id) == 0 ? "兩國不再接壤，現在沒有收入。" : Meaning(t, id)) + (fail ? late : "")), what + id, "解除", "真的解除", () => Order(Era.Revoke(Me, id, one), fail ? $"我們沒有出兵，{name}和我們絕交。" : $"解除了和{name}的{what}。{after}"), Redraw);
                lines++;
            }
            if (lines == 0) Para(body, r.Minor ? "沒有往來。小國不簽約，只有打和不打。" : "還沒有約。沒有借道，軍隊不能進對方的地界。", 15, 2);
        }

        /// <summary>這個約做什麼用。</summary>
        private string Meaning(Treaty t, string id) => t == Treaty.Trade ? $"兩國每季各賺 {Era.TradeWorth(Me, id)} 金。" : t == Treaty.Pass ? "軍隊可以走對方的地界，糧也運得到。" : "一國被攻打，另一國兩季內要出兵。可以互相借道。";

        /// <summary>這一國在和誰打、和誰是自己人。</summary>
        private void Circle(VisualElement body, string id)
        {
            string[] foes = Era.Realms.Where(o => !o.Dead && Era.AtWar(id, o.Id)).Select(o => o.Id).ToArray(), allies = Era.Great.Where(o => o != id && Era.Between(id, o)?.Signed[(int)Treaty.Ally] == true).ToArray(), below = Era.VassalsOf(id).ToArray();
            if (foes.Length > 0) Fact(body, "交戰", Us(foes));
            if (allies.Length > 0) Fact(body, "盟國", Us(allies));
            if (Era.LordOf(id) is string lord) Fact(body, "宗主", Us(new[] { lord }));
            if (below.Length > 0) Fact(body, "臣國", Us(below));
            Realm r = Era.Of(id);
            if (r.Done != 0 || r.Law != 0) Fact(body, "法令", string.Join("、", World.LawsOf(r).Select(l => l.Name)) + (r.Law == 0 ? "" : $"{(r.Done == 0 ? "" : "，")}正在推行{Laws.Of(r.Law).Name}"));
        }

        /// <summary>他們和別國的關係，還有使者和質子。</summary>
        private void Affairs(VisualElement body, Realm r)
        {
            string id = r.Id, name = Lords.Name(id);
            Circle(body, id);
            Hero mine = Era.Heroes.Find(h => h.Realm == Me && h.Envoy == id), theirs = Era.EnvoyOf(id, Me);
            VisualElement l = Row(body);
            l.style.alignItems = Align.Center;
            bool busy = mine != null && mine.Plot != 0;
            Fact(l, "使者", mine == null ? "我們沒有人在那裡" : busy ? $"{mine.Name}去{Era.Deed(id, mine.Plot, mine.Aim)}，下一季見分曉" : $"{mine.Name}{(mine.Due >= 0 ? "在路上，下一季到" : $"在{name}，{Sent(mine)}")}").style.flexGrow = 1;
            if (busy) Mini(l, "取消", MyTurn, () => { int gold = mine.Purse; if (game.Did(Era.CallOff(mine))) RealmSay($"計不做了，{mine.Name}帶著的 {gold:N0} 金拿回來了。"); ShowCourts(id); }).style.marginRight = 6;
            else if (Shady(id)) Mini(l, Era.AtWar(Me, id) ? "派人潛入" : "用計", MyTurn, () => ShowPlots(id)).style.marginRight = 6;
            if (mine != null) Mini(l, "召回", MyTurn, () => { if (game.Did(Era.Appoint(mine, -1, -1))) RealmSay($"{mine.Name}動身回來。"); ShowCourts(id); });
            else if (!Era.AtWar(Me, id)) Mini(l, "派人", MyTurn, () => ShowEnvoys(id));
            if (theirs != null) Fact(body, "", $"他們派{theirs.Name}在我國");
            foreach (Hero h in Era.Heroes.Where(h => h.Pledge && (h.Realm == Me && h.Holder == id || h.Realm == id && h.Holder == Me)))
                Fact(body, "質子", $"{(h.Realm == Me ? "我們的" : "他們的")}{h.Name}在{(h.Holder == Me ? "我國" : name)}，還有 {Stay(h)} 季");
        }

        private int Stay(Hero h) => Math.Max(0, World.Term - (Era.Season - h.Since));

        /// <summary>這個人當使者有多大用處。</summary>
        private static string Sent(Hero h) => $"態度多 {h.Skill[Hero.Wit] / 5}，談約時抵 {h.Skill[Hero.Wit] * 2} 金";

        /// <summary>挑一個人去當使者。</summary>
        private void ShowEnvoys(string id)
        {
            VisualElement b = Form($"派誰去{Lords.Name(id)}？", 760, ("返回", () => ShowCourts(id)));
            Hero[] all = Era.HeroesOf(Me).OrderByDescending(h => h.Skill[Hero.Wit]).ThenBy(h => h.Name, StringComparer.Ordinal).ToArray();
            if (all.Length == 0) { Para(b, "沒有可以派的人。每年春天會有人來求見。", 16, 0); return; }
            Para(b, "使者看的是智。他在那裡，對方的態度會慢慢變好，簽約也比較好談。兩國開戰，他就回來。", 15, 2);
            HeroHead(b, "", "");
            foreach (Hero x in all)
            {
                Hero h = x;
                VisualElement r = Row(b);
                r.style.alignItems = Align.Center;
                HeroLine(r, h, Sent(h), false, () => ShowHeroes(h.Name)).style.flexGrow = 1;
                Button go = Mini(r, "派去", MyTurn, () => { if (game.Did(Era.Dispatch(h, id))) { RealmSay($"{h.Name}出使{Lords.Name(id)}，下一季到。"); ShowCourts(id); } });
                go.style.marginLeft = 8; go.style.width = 72;
            }
        }

        /// <summary>邦交裡該提醒的：等著我們出兵的、可以號召合縱的。</summary>
        private IEnumerable<(string Text, Action See)> Envoys()
        {
            foreach (Call c in Era.Calls.Where(c => c.Who == Me))
            {
                string foe = c.Foe;
                yield return ($"{Lords.Name(c.For)}請我們出兵打{Lords.Name(foe)}，{(c.Until <= Era.Season ? "這一季是最後期限" : $"還有 {c.Until - Era.Season} 季")}。不去就失信於人", () => ShowCourts(foe));
            }
            if (Era.Union == null && Era.Feared != null && Era.Feared != Me && Era.NoRally(Me) == null) yield return ($"{Lords.Name(Era.Feared)}一國獨大，可以號召合縱：{Names(Era.Eager(Me))}肯加入", () => ShowCourts());
        }

        /* ---- 宣戰 ---- */

        internal void AskWar(string id)
        {
            string name = Lords.Name(id), vows = Era.Breaks(Me, id);
            VisualElement b = Form($"向{name}宣戰？", 520, (vows == null ? "宣戰" : "毀約宣戰", () => { if (game.Did(Era.Declare(Me, id, vows != null))) CloseSheet(); }), ("算了", CloseSheet));
            Para(b, "下一季才能開打，對方這一季就會知道。開戰後兩國的軍隊可以互相進入地界。", 16, 6);
            if (vows != null)
            {
                int trust = Era.Of(Me).Trust, left = trust - Era.Stain(Me, id);
                Para(b, Alarm($"這是毀約：{vows}。") + (left < trust ? $"信用從 {trust} 掉到 {left}，別國會更不敢和我們簽約。" : "") + $"先解除條約，等停戰期滿再打（剛解除的也要等 {World.Parting} 季），就不算毀約。", 16, 6);
            }
            string[] ask = Era.Calls.Where(c => c.Who == Me && c.Foe == id).Select(c => c.For).ToArray();
            if (ask.Length > 0) Para(b, $"這是應{Names(ask)}之請出兵，不會再牽連別國。", 16, 6);
            string[] come = ask.Length > 0 ? new string[0] : Era.Backers(id, Me).ToArray(), join = Era.InUnion(Me) && Era.Union.Target == id ? Era.Union.Members.Where(m => m != Me && !Era.AtWar(m, id)).ToArray() : new string[0], foes = Era.Realms.Where(r => !r.Dead && r.Id != Me && Era.AtWar(Me, r.Id)).Select(r => r.Id).ToArray();
            if (come.Length > 0) Para(b, Alarm($"{Names(come)}有義務幫{name}，兩季內會來打我們。"), 16, 6);
            if (join.Length > 0) Para(b, $"合縱的{Names(join)}兩季內會跟著出兵。", 16, 6);
            foreach (Hero h in Era.Heroes.Where(h => h.Pledge && h.Realm == Me && h.Holder == id)) Para(b, Alarm($"{h.Name}在那裡當質子，會變成俘虜。"), 16, 6);
            if (foes.Length > 0) Para(b, $"現在已經和{Names(foes)}交戰。", 16, 0);
        }

        /* ---- 別國的提議 ---- */

        /// <summary>先看上一季出了什麼事，再決定要不要答應；答完再問下一國。</summary>
        private void AskDeal(string[] news)
        {
            if (Era.Asks.Count == 0) { CloseSheet(); return; }
            Deal d = Era.Asks[0];
            string name = Lords.Name(d.From);
            void Say(bool yes) { string no = Era.Answer(d, yes); CloseSheet(); game.Did(no); AskDeal(new string[0]); }
            VisualElement b = Form(d.Take.Any(t => t.Kind == Good.Join) ? $"{name}邀我們合縱" : d.Has(Good.Join) ? $"{name}想加入合縱" : d.Has(Good.Quit) ? $"{name}要我們退出合縱" : d.Has(Good.Truce) ? $"{name}提議停戰" : d.Has(Good.Ally) ? $"{name}想和我們結盟" : $"{name}的提議", 540, ("答應", () => Say(true)), ("拒絕", () => Say(false)));
            foreach (string n in news) Para(b, n, 15, 3);
            if (news.Length > 0) Para(b, "", 6, 0);
            Clauses(b, d);
        }
    }
}
