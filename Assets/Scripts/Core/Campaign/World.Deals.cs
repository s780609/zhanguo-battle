using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core.Campaign
{
    /// <summary>可以拿來談的東西。前四種之後的條約雙方都有份；其他是一方給另一方的。</summary>
    public enum Good { Gold, Grain, Town, Truce, Trade, Pass, Ally, Vassal, Hostage, War, Quit, Join }

    /// <summary>提議裡的一條。N 是金額或城的編號；Who 是質子的名字，或要去打哪一國。</summary>
    public sealed class Term
    {
        public Good Kind;
        public int N;
        public string Who;
    }

    /// <summary>一份提議。Both 是雙方約定的，Give 是 From 給 To 的，Take 是 From 向 To 要的。</summary>
    public sealed class Deal
    {
        public string From, To;
        public List<Term> Both = new List<Term>(), Give = new List<Term>(), Take = new List<Term>();
        public bool Has(Good kind) => Both.Concat(Give).Concat(Take).Any(t => t.Kind == kind);
        /// <summary>這一方要給出去的、會拿到的。</summary>
        public List<Term> Out(string side) => side == From ? Give : Take;
        public List<Term> In(string side) => side == From ? Take : Give;
        public string Other(string side) => side == From ? To : From;
    }

    /// <summary>談判：一份提議合不合法、怎麼提、成交後發生什麼事。值不值得在 Regent.Scales.cs。</summary>
    public sealed partial class World
    {
        /// <summary>別國向玩家提的，等玩家答覆。結束這一季還沒答的就算了。</summary>
        public List<Deal> Asks = new List<Deal>();

        /// <summary>送禮每 20 金讓對方的態度多 1，一季最多多這麼多。一金糧算半金。</summary>
        public const int Warmest = 15;
        /// <summary>把人家的故土還回去，態度多多少。</summary>
        private const int Return = 25;

        /* ---- 合不合法 ---- */

        /// <summary>這份提議為什麼不成立；null 是都可以。</summary>
        public string Bars(Deal d)
        {
            string a = d.From, b = d.To;
            if (a == b || Of(a) == null || Of(b) == null || Of(a).Dead || Of(b).Dead) return "沒有可以談的對象";
            Term[] all = d.Both.Concat(d.Give).Concat(d.Take).ToArray();
            if (all.Length == 0) return "還沒有開條件";
            bool truce = d.Both.Any(t => t.Kind == Good.Truce);
            if ((Of(a).Minor || Of(b).Minor) && (all.Length > 1 || !truce)) return "和小國只能談停戰";
            if (d.Both.Any(t => t.Kind < Good.Truce || t.Kind > Good.Ally) || d.Give.Concat(d.Take).Any(t => t.Kind >= Good.Truce && t.Kind <= Good.Ally)) return "這一條放錯地方了";
            if (d.Both.GroupBy(t => t.Kind).Any(g => g.Count() > 1)) return "同一條寫了兩次";
            if (truce && !AtWar(a, b)) return "沒有在打仗";
            if (truce && !Hostile(a, b)) return "還沒開打，下一季才談得了停戰";      // 不然一宣戰就能拿停戰去換錢換地
            if (!truce && AtWar(a, b) && !d.Has(Good.Join)) return "還在打仗，要先停戰";      // 加入合縱，裡面的仗就停了
            string rebel = Union == null ? null : a == Union.Target && InUnion(b) ? b : b == Union.Target && InUnion(a) ? a : null;
            if (rebel != null && !d.Out(rebel).Any(t => t.Kind == Good.Quit) && (truce || d.Has(Good.Pass) || d.Has(Good.Ally) || d.Has(Good.Vassal))) return $"{Lords.Name(rebel)}在合縱裡，要先答應退出";
            if (d.Has(Good.Join))
            {
                if (d.Give.Any(t => t.Kind == Good.Join) && d.Take.Any(t => t.Kind == Good.Join)) return "合縱是一起加入，寫在一邊就好";
                string giant = Union?.Target ?? Feared;
                if (giant != null && all.Any(t => t.Kind == Good.War && t.Who != giant)) return $"合縱是要對付{Lords.Name(giant)}，不能同時去打別國";
            }
            bool bows = d.Has(Good.Vassal);
            foreach (Term t in d.Both)
            {
                if (t.Kind == Good.Truce) continue;
                if (bows && t.Kind != Good.Trade) return "稱臣已經包含借道和同盟";
                string no = NoSign(a, b, TreatyOf(t.Kind), true);
                if (no != null) return no;
            }
            return BarsOf(d, a, b) ?? BarsOf(d, b, a) ?? (d.Give.Any(t => t.Kind == Good.Vassal) && d.Take.Any(t => t.Kind == Good.Vassal) ? "只能有一國稱臣" : null);
        }

        public static Treaty TreatyOf(Good kind) => (Treaty)(kind - Good.Trade);

        /// <summary>by 答應給 to 的這幾條，哪一條做不到。</summary>
        private string BarsOf(Deal d, string by, string to)
        {
            List<Term> gives = d.Out(by);
            if (gives.Where(t => t.Kind != Good.Gold && t.Kind != Good.Grain).GroupBy(t => (t.Kind, t.Kind == Good.Town ? t.N : 0, t.Who)).Any(g => g.Count() > 1)) return "同一條寫了兩次";
            if (gives.Count(t => t.Kind == Good.Hostage) > 1) return "一次送一個質子就夠了";
            if (gives.Any(t => t.Kind <= Good.Grain && t.N <= 0)) return "金和糧要寫多少";
            if (gives.Where(t => t.Kind == Good.Gold).Sum(t => (long)t.N) > Math.Max(0, Of(by).Gold)) return $"{Lords.Name(by)}沒有這麼多金";
            if (gives.Where(t => t.Kind == Good.Grain).Sum(t => (long)t.N) > Of(by).Grain) return $"{Lords.Name(by)}沒有這麼多糧";
            foreach (Term t in gives)
            {
                string no = t.Kind == Good.Town ? NoCede(by, to, t.N) : t.Kind == Good.Vassal ? NoSubmit(by, to, true)
                    : t.Kind == Good.Hostage ? Heroes.Find(h => h.Name == t.Who && h.Realm == by) is Hero h ? NoLodge(h, to, true) is string s ? $"{h.Name}：{s}" : null : "他們國裡沒有這個人"
                    : t.Kind == Good.War ? NoJoin(by, to, t.Who)
                    : t.Kind == Good.Quit ? !InUnion(by) ? $"{Lords.Name(by)}不在合縱裡" : to != Union.Target ? $"只有{Lords.Name(Union.Target)}會要人退出合縱" : null
                    : t.Kind == Good.Join ? NoEnlist(by, to) ?? (Union != null ? null : NoEnlist(to, by) ?? Short(Eager(to).Append(by).Distinct().ToList())) : null;
                if (no != null) return no;
            }
            int ceded = gives.Count(t => t.Kind == Good.Town);
            return ceded > 0 && ceded >= TownsOf(by).Count() ? "不能把城都給光" : null;
        }

        /// <summary>by 為什麼不能把這座城給 to；null 是可以。</summary>
        public string NoCede(string by, string to, int place)
        {
            if (place < 0 || place >= Towns.Count || Towns[place].Realm != by) return $"那不是{Lords.Name(by)}的城";
            Town t = Towns[place];
            if (Capital(t)) return $"{t.Name}是都城，不能給";
            if (Besieged(t)) return $"{t.Name}被圍著，不能給";
            if (TownsOf(by).Count() < 2) return $"{t.Name}是{Lords.Name(by)}最後一座城，不能給";
            return Atlas.Next[place].Any(n => Towns[n].Realm == to) ? null : $"{t.Name}和{Lords.Name(to)}不接壤";
        }

        /// <summary>by 為什麼不能替 to 去打 foe；null 是可以。</summary>
        public string NoJoin(string by, string to, string foe)
        {
            if (foe == null || Of(foe) == null || Of(foe).Dead || foe == by || foe == to) return "沒有可以打的對象";
            if (Of(foe).Minor) return "小國不用找人幫忙打";
            if (AtWar(by, foe)) return $"{Lords.Name(by)}已經在和{Lords.Name(foe)}打了";
            if (Breaks(by, foe) is string vows) return $"{Lords.Name(by)}和{Lords.Name(foe)}有約：{vows}";
            return Kin(to, foe) ? $"{Lords.Name(foe)}是{Lords.Name(to)}的自己人" : null;
        }

        /* ---- 提議與答覆 ---- */

        /// <summary>提議。對方是電腦就當場答，答應就馬上生效；對方是玩家就等玩家看到再答，一國只留最後一件。</summary>
        public string Propose(Deal d)
        {
            string no = Bars(d);
            if (no != null) return no;
            if (d.To != Player) return Regent.Balance(this, d, d.To) < 0 ? $"{Lords.Name(d.To)}不答應" : Seal(d);
            Asks.RemoveAll(x => x.From == d.From);
            Asks.Add(d);
            return null;
        }

        /// <summary>玩家答覆別國的提議。提了以後情況變了，答應也可能不成立，回傳為什麼。</summary>
        public string Answer(Deal d, bool yes) { Asks.Remove(d); return yes ? Seal(d) : null; }

        /// <summary>只談停戰。</summary>
        public string OfferTruce(string by, string to) => Propose(Truce(by, to));
        internal static Deal Truce(string by, string to) => new Deal { From = by, To = to, Both = { new Term { Kind = Good.Truce } } };

        /// <summary>雙方都答應了，照單生效：先停戰、加入合縱（裡面的仗也停了）、簽約，再交東西，最後才向別國開戰。</summary>
        public string Seal(Deal d)
        {
            string no = Bars(d);
            if (no != null) return no;
            foreach (string by in new[] { d.From, d.To })
                if (d.Out(by).Any(t => t.Kind == Good.Quit))
                {
                    Quit(by);
                    Pact p = Tie(d.From, d.To); p.TruceUntil = Math.Max(p.TruceUntil, Season + Armistice);
                }
            if (d.Has(Good.Truce)) Peace(d.From, d.To);
            foreach (string by in new[] { d.From, d.To }) if (d.Out(by).Any(t => t.Kind == Good.Join)) JoinWith(by, d.Other(by));
            foreach (Term t in d.Both) if (t.Kind != Good.Truce) Sign(d.From, d.To, TreatyOf(t.Kind));
            foreach (string by in new[] { d.From, d.To }) if (d.Out(by).Any(t => t.Kind == Good.Vassal)) Submit(by, d.Other(by));
            foreach (string by in new[] { d.From, d.To })
            {
                string to = d.Other(by); int gift = 0;
                foreach (Term t in d.Out(by))
                    switch (t.Kind)
                    {
                        case Good.Gold: Of(by).Gold -= t.N; Of(to).Gold += t.N; gift += t.N; break;
                        case Good.Grain: Of(by).Grain -= t.N; Of(to).Grain += t.N; gift += t.N / 2; break;
                        case Good.Town: Cede(Towns[t.N], to); break;
                        case Good.Hostage: Lodge(Who(t.Who), to); break;
                    }
                if (gift > 0 && d.Both.Count == 0 && d.In(by).Count == 0) Thank(to, by, gift);
            }
            foreach (string by in new[] { d.From, d.To }) foreach (Term t in d.Out(by)) if (t.Kind == Good.War) Declare(by, t.Who);
            return null;
        }

        /// <summary>白收了 by 的禮，to 的態度變好；一季最多好這麼多。</summary>
        private void Thank(string to, string by, int gift)
        {
            Pact p = Tie(to, by); int i = p.A == to ? 0 : 1, more = Math.Min(Warmest - p.Gifts[i], gift / 20);
            if (more <= 0) return;
            p.Gifts[i] += more;
            Nudge(to, by, more);
            if (to == Player || by == Player) Tell($"{Lords.Name(by)}送禮給{Lords.Name(to)}");
        }

        /// <summary>割讓：和和氣氣換主人，建設、人口和民心都留著，駐軍和郡守回自己國。兩國停戰八季，不能賣了馬上搶回來。</summary>
        internal void Cede(Town t, string to)
        {
            string old = t.Realm;
            Host[] inside = Inside(t).ToArray();
            int home = t.Coming.Sum(x => x.N);
            Pass(t, to);
            t.People += home;      // 還沒入伍的新兵回家種田
            foreach (Host h in inside) Flee(h, null);
            Pact p = Tie(old, to); p.TruceUntil = Math.Max(p.TruceUntil, Season + Armistice);
            if (Atlas.Natives[t.Place] == to) Nudge(to, old, Return);
            Tell($"{Lords.Name(old)}把{t.Name}割讓給{Lords.Name(to)}");
        }
    }
}
