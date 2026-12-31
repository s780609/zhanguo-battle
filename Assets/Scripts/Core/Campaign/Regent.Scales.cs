using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core.Campaign
{
    /// <summary>談判的秤：把一份提議裡的每一條換成金，加起來不小於 0 就願意。介面給玩家看的也是這一把。</summary>
    public static partial class Regent
    {
        /// <summary>怎麼補都不會答應。</summary>
        public const int Never = -99999;

        /// <summary>這份提議對 side 值多少金。</summary>
        public static int Balance(World w, Deal d, string side) => Weigh(w, d, side).Sum(x => x.Points);

        /// <summary>這份提議對 side 的好處和壞處，一條一條，單位是金。</summary>
        public static List<(string What, int Points)> Weigh(World w, Deal d, string side)
        {
            var list = new List<(string, int)>();
            string other = d.Other(side), name = Lords.Name(other);
            Realm me = w.Of(side);
            void Add(string what, double points) { int n = (int)Math.Floor(points); if (n != 0) list.Add((what, n)); }
            double peace = d.Has(Good.Truce) ? Math.Floor(Truce(w, side, other)) : 0, word = Word(w, other);
            Add("停戰", peace);
            if (me.Minor || w.Of(other).Minor) return list;

            /* 條約看交情和信用：只會抵掉自己的壞處，不會為了它付錢 */
            double dear = 0; int vows = 0;
            void Vow(string what, double points) { vows++; points = Math.Min(0, Math.Floor(points)); dear += points; Add(what, points); }
            int mind = w.Regard(side, other); bool both = w.Common(side, other);
            foreach (Term t in d.Both)
            {
                if (t.Kind == Good.Trade) Vow("互市", Math.Min(w.Income(side), w.Income(other)) / 20 * 2 + mind * 6 - 160);
                if (t.Kind == Good.Pass) Vow("借道", mind * 5 - 100 + (both ? 100 : 0));
                if (t.Kind == Good.Ally) Vow("同盟", mind * 8 - 280 + (both ? 150 : 0) + (w.Feared != null && w.Feared != side && w.Feared != other ? 200 : 0) - 80 * Wars(w, other).Count(x => !w.Of(x).Minor));
            }
            foreach (Term t in d.Out(side)) if (t.Kind == Good.Vassal) { vows++; Add($"向{name}稱臣", Doomed(w, side, other) ? 100 : -w.Income(side) * 6 - 600); }
            if (vows > 0 && me.Prey == other) Add("另有打算", Never);
            if (vows > 0 && w.Of(other).Trust < World.Fair) { int doubt = (w.Of(other).Trust - World.Fair) * 6 * vows; dear += doubt; Add($"{name}的信用不好", doubt); }
            if (dear < 0 && w.EnvoyOf(other, side) is Hero envoy) Add($"{envoy.Name}來說情", Math.Min(-dear, envoy.Skill[Hero.Wit] * 2));

            /* 拿到的 */
            foreach (Term t in d.In(side))
                switch (t.Kind)
                {
                    case Good.Gold: Add("收到金", t.N); break;
                    case Good.Grain: int fits = Math.Min(t.N, Math.Max(0, w.Barn(side) - me.Grain)); Add("收到糧", fits * .8 + (t.N - fits) * .4); break;      // 裝不下的只能賣掉
                    case Good.Town: Add($"得到{w.Towns[t.N].Name}", Prize(w, w.Towns[t.N], side) * .8 * word); break;
                    case Good.Vassal: Add($"{name}稱臣", Math.Min(Math.Max(0, -peace), Lands(w, other, side) * .25 * word)); break;      // 貢金，加上旁邊少一個敵人。只拿來抵停戰的價錢，平時白送都收，但是不會付錢
                    case Good.Hostage: Add("收到質子", 80); break;
                    case Good.War: Add($"{name}幫忙打{Lords.Name(t.Who)}", w.AtWar(side, t.Who) ? Might(w, other) * .3 : 0); break;
                    case Good.Quit: Add($"{name}退出合縱", 200 + Might(w, other) * .3); break;
                    case Good.Join: Add($"{name}加入合縱", 100 + Might(w, other) * .1); break;
                }
            /* 給出去的 */
            int gold = d.Out(side).Where(t => t.Kind == Good.Gold).Sum(t => t.N), grain = d.Out(side).Where(t => t.Kind == Good.Grain).Sum(t => t.N);
            if (gold > 0) Add(Pays, me.Gold - gold < w.Upkeep(side) / 2 ? Never : -gold - Math.Max(0, gold - me.Gold / 2));
            if (grain > 0) Add("付糧", -1.5 * (grain + 2 * Math.Min(grain, Math.Max(0, w.EatOf(side) * ((World.Autumn - w.Season % 4 + 4) % 4) - (me.Grain - grain)))));
            foreach (Term t in d.Out(side))
                switch (t.Kind)
                {
                    case Good.Town: Add($"讓出{w.Towns[t.N].Name}", -Prize(w, w.Towns[t.N], side) * (Doomed(w, side, other) ? .8 : 1.6)); break;
                    case Good.Hostage: Add($"{t.Who}去當質子", -w.Who(t.Who).Skill.Sum()); break;
                    case Good.War: Add($"出兵打{Lords.Name(t.Who)}", Gets(w, side, t.Who) ? Math.Min(0, -Might(w, t.Who) / Math.Max(1, Might(w, side)) * w.Income(side) * 3 - w.Regard(side, t.Who) * 5) : Never); break;
                    case Good.Quit: Add("退出合縱", -400 - w.Income(side) * 1.5 + mind * 5 - w.Of(other).Gold / 10.0); break;      // 對方越有錢，開的價越高
                    case Good.Join:
                        string giant = w.Union?.Target ?? w.Feared;
                        if (giant == null) break;
                        Add($"聯手對付{Lords.Name(giant)}", Math.Min(0, -150 - w.Regard(side, giant) * 8 + (w.Borders(side, giant) ? 100 : 0) + (w.AtWar(side, giant) ? 300 : 0)));      // 再恨他也不會倒貼錢
                        foreach (string m in w.Union?.Members ?? new List<string> { other }) if (w.AtWar(side, m)) Add($"和{Lords.Name(m)}停戰", Math.Min(0, Truce(w, side, m)));
                        break;
                }
            return list;
        }

        /// <summary>把金改到對方剛好肯：不夠就多給，給太多就少給，還有剩就向對方要。除了金什麼都沒談、或拿出全部的金也不肯，是 null。</summary>
        public static Deal Square(World w, Deal d)
        {
            Deal With(int gold)      // 我們給多少，負的是向對方要
            {
                List<Term> Rest(List<Term> l) => l.Where(t => t.Kind != Good.Gold).ToList();
                var x = new Deal { From = d.From, To = d.To, Both = d.Both.ToList(), Give = Rest(d.Give), Take = Rest(d.Take) };
                if (gold != 0) (gold > 0 ? x.Give : x.Take).Add(Clause(Good.Gold, Math.Abs(gold)));
                return x;
            }
            if (w.Bars(With(0)) != null) return null;
            if (w.Of(d.From).Minor || w.Of(d.To).Minor) return Balance(w, d, d.To) >= 0 ? With(0) : null;      // 小國只談停戰，不收錢
            int no = -Math.Max(0, w.Of(d.To).Gold) - 1, yes = Math.Max(0, w.Of(d.From).Gold);
            if (Balance(w, With(yes), d.To) < 0) return null;
            while (yes - no > 1) { int mid = no + (yes - no) / 2; if (Balance(w, With(mid), d.To) >= 0) yes = mid; else no = mid; }
            return With(yes);
        }

        /// <summary>要付金的那一條叫什麼。要的金太多，改少就好，和「怎麼樣都不肯」不一樣。</summary>
        private const string Pays = "付金";

        /// <summary>給玩家看的答覆：肯不肯、一句話，和把金補到剛好的那一份（不用補、補不了是 null）。</summary>
        public static (bool Yes, string Say, Deal Even) Reply(World w, Deal d)
        {
            if (w.Bars(d) is string no) return (false, no, null);
            if (d.Both.Count == 0 && d.Take.Count == 0 && d.Give.All(t => t.Kind <= Good.Grain)) return (true, "他們會收下", null);
            List<(string What, int Points)> mind = Weigh(w, d, d.To);
            int sum = mind.Sum(x => x.Points);
            Deal even = sum == 0 ? null : Square(w, d);
            if (sum >= 0) return (true, sum == 0 ? "剛好肯" : $"願意，還多 {sum:N0} 金", even);
            if (even != null) return (false, mind.Any(x => x.What == Pays && x.Points <= Never) ? "他們拿不出這麼多金" : $"還差 {-sum:N0} 金", even);
            if (d.Both.Concat(d.Give).Concat(d.Take).All(t => t.Kind == Good.Gold)) return (false, "他們不會白給", null);
            return (false, mind.Any(x => x.What != Pays && x.Points <= Never) ? "怎麼補都不會答應" : "我們的金全拿出來也不夠", null);
        }

        /// <summary>一座城對 realm 值多少金：二十季的收入、建設花掉的一半；自己的故土再加三成。</summary>
        internal static double Prize(World w, Town t, string realm)
        {
            double spent = 0;
            foreach (Work k in Works.All) for (int n = 0; n < t.Level[k.Kind]; n++) spent += k.Steps[n].Gold;
            return (t.People / 16.0 * 20 + spent / 2) * (Atlas.Natives[t.Place] == realm ? 1.3 : 1);
        }

        /// <summary>who 說的話值幾成：信用到 World.Fair 就全信，0 就沒人當真。停戰、割城、稱臣要往後才知道真假，都照這個打折；當場付的金和糧不用。</summary>
        private static double Word(World w, string who) => Math.Min(1, w.Of(who).Trust / (double)World.Fair);

        /// <summary>foe 打進來了多少，0 到 1：站在 side 地界裡、或圍著它的城的兵，有它全部兵力的一半就算 1。</summary>
        private static double Brunt(World w, string side, string foe) =>
            Math.Min(1, 2 * w.HostsOf(foe).Where(h => w.Lord(h.Cell) == side || h.Siege >= 0 && w.Towns[h.Siege].Realm == side).Sum(h => World.Worth(h.Troops, h.Guard)) / Math.Max(1, Might(w, side)));

        /// <summary>
        /// 和 foe 停戰對 side 值多少。想停的看自己剩下的城：越打不過越危險，快亡國時最值錢，但是人打進來多少才肯付多少，
        /// 還要看信不信得過對方；還想打的看對方剩下的城：越有把握越不肯，對方剩得越少，能再拿的也越少。圍著的城另外算。
        /// </summary>
        private static double Truce(World w, string side, string foe)
        {
            if (w.Of(side).Minor) return 100;
            double ratio = Front(w, side, foe) / Math.Max(1, Front(w, foe, side));
            double Sieges(string of, string by) => w.TownsOf(of).Where(t => w.Hosts.Any(h => h.Siege == t.Place && h.Realm == by)).Sum(t => Prize(w, t, side));
            if (WantsPeace(w, side, foe)) return ((200 + Lands(w, side, side) * (Math.Max(0, 1 - ratio) * .5 + (Doomed(w, side, foe) ? .3 : 0))) * Brunt(w, side, foe) + Sieges(side, foe) * .5) * Word(w, foe);
            return -150 - M.Clamp(ratio - .4, 0, 1.5) * Math.Min(w.Income(side) * 1.3, Lands(w, foe, side) * .12) - Sieges(foe, side) * .3;
        }

        /// <summary>who 所有的城對 side 值多少。不看現在收得到多少稅：城被圍著，收入是 0。</summary>
        private static double Lands(World w, string who, string side) => w.TownsOf(who).Sum(t => Prize(w, t, side));

        /// <summary>大軍壓境又打不過，稱臣總比亡國好。只剩兩座城的，不必等到兵也沒了。</summary>
        private static bool Doomed(World w, string side, string foe) => w.AtWar(side, foe) && WantsPeace(w, side, foe) && Brunt(w, side, foe) >= .25 && Might(w, side) < Might(w, foe) * (w.TownsOf(side).Count() <= 2 ? .65 : .35);

        /// <summary>me 的軍隊走不走得到 foe 的城，而且不會太遠。</summary>
        private static bool Gets(World w, string me, string foe)
        {
            Func<int, bool> open = w.Open(me, foe);
            Host best = w.HostsOf(me).OrderByDescending(h => World.Worth(h.Troops, h.Guard)).FirstOrDefault();
            if (best == null) return false;
            Dictionary<int, double> reach = Marching.Reach(T, best.Cell, Far, c => open(c) ? Entry.Free : Entry.Shut);
            return w.TownsOf(foe).Any(t => reach.ContainsKey(World.CellOf(t.Place)));
        }
    }
}
