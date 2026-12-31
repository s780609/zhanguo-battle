using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using Zhanguo.Core.Campaign;

namespace Zhanguo.Game
{
    /// <summary>談判的介面：三欄是我們給的、雙方約定的、他們給的，底下是對方心裡的秤。秤和電腦用的是同一把（Regent.Weigh）。</summary>
    internal sealed partial class Hud
    {
        /// <summary>正在擬的那一份。</summary>
        private Deal draft;
        /// <summary>打開的是哪一張清單，例如挑城；沒有是 null。</summary>
        private string picking;

        /* ---- 寫出一份提議 ---- */

        /// <summary>一條寫成一句話，by 是給的那一方。</summary>
        private string Clause(Term t, string by, string to)
        {
            switch (t.Kind)
            {
                case Good.Gold: return $"{t.N:N0} 金";
                case Good.Grain: return $"{t.N:N0} 糧";
                case Good.Town: return $"{Era.Towns[t.N].Name}　{Worth(Era.Towns[t.N])}";
                case Good.Truce: return $"停戰。{World.Armistice} 季之內互不宣戰。";
                case Good.Vassal: return $"{(by == Me ? "我們向他們" : "他們向我們")}稱臣，每季交出城收入的 {World.Tithe}%，現在是 {Era.Income(by) * World.Tithe / 100} 金";
                case Good.Hostage: return $"{t.Who}去當質子，{World.Term} 季後回來";
                case Good.War: return $"向{Lords.Name(t.Who)}宣戰";
                case Good.Quit: return "退出合縱" + (by == Me ? "，信用少 15" : "");
                case Good.Join:
                    string giant = Era.Union?.Target ?? Era.Feared;
                    string[] ends = (Era.Union?.Members ?? Era.Eager(to).Append(to)).Where(m => m != by && Era.AtWar(by, m)).Distinct().ToArray();
                    return "加入合縱" + (giant == null ? "" : $"，對付{Lords.Name(giant)}") + (Era.Union == null ? "" : $"。已經有{Us(Era.Union.Members)}") + (ends.Length == 0 ? "" : $"。和{Us(ends)}的仗會停下來");
                default: return $"{World.Treaties[(int)World.TreatyOf(t.Kind)]}。{Meaning(World.TreatyOf(t.Kind), by == Me ? to : by)}";
            }
        }

        private string Worth(Town t) => $"{t.People:N0} 戶，每季 {Era.IncomeOf(t)} 金";

        /// <summary>別國的提議，一條一條寫出來。</summary>
        private void Clauses(VisualElement b, Deal d)
        {
            string other = d.Other(Me);
            void Group(string title, List<Term> list, string by)
            {
                if (list.Count == 0) return;
                Heading(b, title);
                foreach (Term t in list) Para(b, Clause(t, by, d.Other(by)), 16, 4);
            }
            Group("約定", d.Both, Me);
            Group("他們給我們", d.In(Me), other);
            Group("他們要我們", d.Out(Me), Me);
            if (d.Has(Good.Truce)) Para(b, "停戰後，在對方地界的軍隊要在三季內走回來。", 14, 0).style.opacity = .8f;
            else if (d.Has(Good.Town)) Para(b, $"割讓以後，兩國 {World.Armistice} 季之內互不宣戰。", 14, 0).style.opacity = .8f;
        }

        /* ---- 擬一份提議 ---- */

        /// <summary>和這一國談。還在打仗的，先把停戰放上去。</summary>
        internal void ShowDeal(string id, Deal with = null)
        {
            draft = with ?? new Deal { From = Me, To = id };
            picking = null;
            if (with == null && Era.AtWar(Me, id))
            {
                draft.Both.Add(new Term { Kind = Good.Truce });
                foreach (string by in new[] { Me, id }) if (Era.InUnion(by) && Era.Union.Target == draft.Other(by)) draft.Out(by).Add(new Term { Kind = Good.Quit });      // 合縱的一國單獨停戰，一定要先退出
            }
            Haggle();
        }

        /// <summary>照正在擬的那一份重畫。</summary>
        private void Haggle()
        {
            string id = draft.To, name = Lords.Name(id);
            List<(string What, int Points)> mind = Era.Bars(draft) == null ? Regent.Weigh(Era, draft, id) : new List<(string, int)>();
            (bool yes, string answer, Deal even) = Regent.Reply(Era, draft);
            VisualElement b = Form($"和{name}談判", 1020, ("提出", Offer), ("返回", () => ShowCourts(id)));
            Enable((Button)sheetBox[sheetBox.childCount - 1][0], MyTurn && yes);
            VisualElement three = Row(b);
            VisualElement Column(string title, float wide)
            {
                VisualElement c = Quiet(three);
                c.pickingMode = PickingMode.Position;
                c.style.height = 316;
                if (wide > 0) { c.style.width = wide; c.style.marginLeft = c.style.marginRight = 18; } else { c.style.flexGrow = 1; c.style.flexBasis = 0; }
                Heading(c, title);
                return Scroller(c, "談" + title);
            }
            Gives(Column("我們給", 0), Me, id);
            Vows(Column("約定", 290), id);
            Gives(Column($"{name}給", 0), id, Me);

            Heading(b, $"{name}心裡的帳");
            VisualElement two = Row(b), left = Quiet(two), right = Quiet(two);
            left.style.flexGrow = 1; left.style.flexBasis = 0; left.style.marginRight = 24;
            left.style.flexDirection = FlexDirection.Row; left.style.flexWrap = Wrap.Wrap; left.style.alignContent = Align.FlexStart;
            left.style.minHeight = 84;
            right.style.width = 270;
            foreach ((string what, int points) in mind)
            {
                Label l = Text(left, $"{what} {(points <= Regent.Never ? Alarm("不可能") : points < 0 ? Alarm(Signed(points)) : Signed(points))}", 15, plain);
                l.style.marginRight = 20; l.style.marginBottom = 4;
            }
            Para(right, yes ? answer : Alarm(answer), 18, 4).style.unityTextAlign = TextAnchor.MiddleCenter;
            if (yes && draft.Both.Count == 0 && draft.Take.Count == 0 && draft.Give.All(t => t.Kind <= Good.Grain)) Para(right, $"只給不要就是送禮。每 20 金讓他們的態度多 1，一季最多多 {World.Warmest}。", 14, 0).style.opacity = .8f;
            else if (even != null || yes) Mini(right, "把金補到剛好", MyTurn && even != null, () => { draft = even; Haggle(); });
        }

        private void Offer()
        {
            string id = draft.To;
            if (!game.Did(Era.Propose(draft))) return;
            draft = null;
            ShowCourts(id);
            RealmSay($"{Lords.Name(id)}答應了。");
        }

        /// <summary>雙方約定的：停戰、互市、借道、同盟。簽不了的寫原因。</summary>
        private void Vows(VisualElement c, string id)
        {
            foreach (Good kind in new[] { Good.Truce, Good.Trade, Good.Pass, Good.Ally })
            {
                if (kind == Good.Truce && !Era.AtWar(Me, id)) continue;
                Good one = kind;
                bool on = draft.Both.Any(t => t.Kind == kind);
                string no = kind == Good.Truce ? null : Era.NoSign(Me, id, World.TreatyOf(kind), true);
                VisualElement r = Row(c);
                r.style.alignItems = Align.Center;
                r.style.marginBottom = 7;
                Button b = Mini(r, kind == Good.Truce ? "停戰" : World.Treaties[(int)World.TreatyOf(kind)], on || no == null, () => { if (draft.Both.RemoveAll(t => t.Kind == one) == 0) draft.Both.Add(new Term { Kind = one }); Haggle(); });
                b.style.width = 58; b.style.marginRight = 9;
                Pressed(b, on);
                Label l = Text(r, no ?? (kind == Good.Truce ? $"{World.Armistice} 季之內互不宣戰。" : Meaning(World.TreatyOf(kind), id)), 14, plain);
                l.style.flexGrow = 1; l.style.flexShrink = 1; l.style.flexBasis = 0;
                l.style.whiteSpace = WhiteSpace.Normal;
                l.style.opacity = no == null ? 1 : .6f;
            }
            if (draft.Has(Good.Town) && !draft.Has(Good.Truce)) Para(c, $"有城換主人，兩國 {World.Armistice} 季之內互不宣戰。", 14, 0);
        }

        /// <summary>一方給出去的：金、糧、城、質子、出兵、稱臣、合縱。</summary>
        private void Gives(VisualElement c, string by, string to)
        {
            List<Term> list = draft.Out(by);
            Purse(c, "金", Good.Gold, list, Era.Of(by).Gold);
            Purse(c, "糧", Good.Grain, list, Era.Of(by).Grain);

            // 選好的寫出來，旁邊可以拿掉；按鈕打開清單再挑一個
            void Pick(Good kind, string title, string none, bool more, IEnumerable<(string Text, Term What)> options)
            {
                foreach (Term t in list.Where(t => t.Kind == kind).ToArray())
                {
                    Term one = t;
                    VisualElement r = Row(c);
                    r.style.alignItems = Align.Center;
                    r.style.marginBottom = 3;
                    Label l = Text(r, Clause(t, by, to), 15, plain);
                    l.style.flexGrow = 1; l.style.flexShrink = 1; l.style.flexBasis = 0;
                    l.style.whiteSpace = WhiteSpace.Normal;
                    Mini(r, "拿掉", true, () => { list.Remove(one); Haggle(); });
                }
                if (!more) return;
                string key = by + kind;
                Button b = Mini(c, picking == key ? "收起" : title, true, () => { picking = picking == key ? null : key; Haggle(); });
                b.style.marginBottom = 4;
                if (picking != key) return;
                (string, Term)[] all = options.ToArray();
                if (all.Length == 0) Para(c, none, 14, 6).style.opacity = .75f;
                foreach ((string text, Term what) in all)
                {
                    Button o = Mini(c, text, true, () => { list.Add(what); picking = null; Haggle(); });
                    o.style.backgroundColor = Color.clear;
                    o.style.unityTextAlign = TextAnchor.MiddleLeft;
                    o.style.marginLeft = 12; o.style.marginBottom = 2;
                }
            }
            Pick(Good.Town, "加一座城", "沒有能給的城：要和對方接壤，不能是都城，也不能被圍著。", true, Era.TownsOf(by).Where(t => Era.NoCede(by, to, t.Place) == null && !list.Any(x => x.Kind == Good.Town && x.N == t.Place))
                .Select(t => ($"{t.Name}　{Worth(t)}", new Term { Kind = Good.Town, N = t.Place })));
            Pick(Good.Hostage, "送一個人當質子", "沒有能送的人：要閒在都城裡。一國最多一個質子在對方那裡。", list.All(t => t.Kind != Good.Hostage), Era.HeroesOf(by).Where(h => Era.NoLodge(h, to, true) == null)
                .OrderBy(h => h.Skill.Sum()).Select(h => ($"{h.Name}　{Skilled(h)}", new Term { Kind = Good.Hostage, Who = h.Name })));
            Pick(Good.War, "出兵打一國", "沒有能打的：已經在打、有約在身，或是對方的自己人。", true, Era.Great.Where(o => Era.NoJoin(by, to, o) == null && !list.Any(x => x.Kind == Good.War && x.Who == o))
                .Select(o => ($"{Lords.Name(o)}　國力 {Era.Power(o):N0}", new Term { Kind = Good.War, Who = o })));

            VisualElement flags = Row(c);
            flags.style.flexWrap = Wrap.Wrap;
            string why = null;
            void Flag(Good kind, string text, string no)
            {
                bool on = list.Any(t => t.Kind == kind);
                Button b = Mini(flags, text, on || no == null, () => { if (list.RemoveAll(t => t.Kind == kind) == 0) list.Add(new Term { Kind = kind }); Haggle(); });
                b.style.marginRight = 5;
                Pressed(b, on);
                if (!on && no != null) why = no;
            }
            Flag(Good.Vassal, "稱臣", Era.NoSubmit(by, to, true));
            string giant = Era.Union?.Target ?? Era.Feared;
            if (Era.InUnion(by) && to == giant) Flag(Good.Quit, "退出合縱", null);
            else if (giant != null && by != giant && to != giant && !Era.Leagued(by, to)) Flag(Good.Join, "加入合縱", Era.NoEnlist(by, to));
            if (why != null) Para(c, why + "。", 13, 0).style.opacity = .6f;
        }

        /// <summary>金或糧那一行：一次加減 50 或 500，最多到手上有的。</summary>
        private void Purse(VisualElement c, string name, Good kind, List<Term> list, int most)
        {
            int now = list.Where(t => t.Kind == kind).Sum(t => t.N);
            VisualElement r = Row(c);
            r.style.alignItems = Align.Center;
            r.style.marginBottom = 4;
            Label k = Text(r, name, 16, bold);
            k.style.color = Gilt; k.style.width = 22;
            void Step(int by)
            {
                int then = Mathf.Clamp(now + by, 0, Mathf.Max(0, most));
                Button b = Mini(r, Signed(by), then != now, () => { list.RemoveAll(t => t.Kind == kind); if (then > 0) list.Add(new Term { Kind = kind, N = then }); Haggle(); });
                Pad(b, 2, 5);
                b.style.width = 46; b.style.marginLeft = 2;
            }
            Step(-500); Step(-50);
            VisualElement mid = Quiet(r);
            mid.style.flexGrow = 1;
            Label v = Text(mid, $"{now:N0}", 17, bold), has = Text(mid, $"有 {Mathf.Max(0, most):N0}", 12, plain);
            v.style.unityTextAlign = has.style.unityTextAlign = TextAnchor.MiddleCenter;
            has.style.opacity = .6f;
            Step(50); Step(500);
        }
    }
}
