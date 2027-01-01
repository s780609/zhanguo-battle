using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Zhanguo.Core.Campaign
{
    /// <summary>電腦怎麼用計：成了值多少金、失手要賠多少。划算的話，用計就和守城一樣是一件差事，派最合適的人去。</summary>
    public static partial class Regent
    {
        /// <summary>用計以後，手上至少還要有這麼多金。</summary>
        private const int Reserve = 100;
        /// <summary>去一趟，前後大概有這麼多季不能做別的事。</summary>
        private const double Absent = 3;

        /// <summary>多想看那一國倒楣，0 到 1：正在打的、坐大的、打算動手的，再來是積怨已深的。自己人和沒有過節的都是 0。</summary>
        private static double Malice(World w, string realm, string at) =>
            at == realm || w.Of(at).Dead || w.Of(at).Minor || w.Kin(realm, at) ? 0 : w.AtWar(realm, at) ? 1 : at == w.Feared ? .9 : at == w.Of(realm).Prey ? .8 : w.Regard(realm, at) <= -30 ? .6 : 0;

        /// <summary>忠誠只剩這麼多的人，有幾成會走：到 50 才招攬得動，低於 30 自己就會走。還很忠心的，少一點也沒有用。</summary>
        private static double Restive(int loyal) => M.Clamp((World.Restless + 10 - loyal) / 40.0, 0, 1);

        /// <summary>這個人對用他的國家值多少金：肯付贖金，就是因為值得更多。</summary>
        private static double Dear(Hero h) => World.Price(h) * 2.0;

        /// <summary>h 這一計成了，對他的國家值多少金。</summary>
        internal static double Spite(World w, Hero h, string at, int plot, string aim)
        {
            string me = h.Realm; double malice = Malice(w, me, at); int bite = Plots.Bite(plot, h.Skill[Hero.Wit]);
            switch (plot)
            {
                case Plots.Divide: Hero x = w.Who(aim); return malice * Dear(x) * (Restive(Math.Max(0, x.Loyal - bite)) - Restive(x.Loyal));
                case Plots.Court: return Dear(w.Who(aim)) * (1 + malice);      // 我們多一個人，他們少一個人
                case Plots.Rumor:
                    Town t = w.Towns[int.Parse(aim, CultureInfo.InvariantCulture)];
                    return malice * -Heart(w, t, -bite) + (w.Topples(t, bite) ? Prize(w, t, me) * (Atlas.Natives[t.Place] == me ? 1 : .3 * malice) : 0);      // 叛變了，我們的故土就回來了
                case Plots.Discord:
                    if (w.Kin(me, aim)) return 0;
                    bool allied = w.Between(at, aim) is Pact p && p.Signed[(int)Treaty.Ally], cold = Math.Min(w.Regard(at, aim), w.Regard(aim, at)) < bite;      // 交情冷了，同盟就會解除
                    return malice * (bite * 3 + (allied ? Might(w, aim) * (cold ? .2 : .05) : 0));
                default: return 0;
            }
        }

        /// <summary>派 h 去用這一計，平均能賺多少金：成的機會乘上好處，扣掉帶去的金；失手的話，人有一半被關起來，兩國還會結怨。</summary>
        private static double Stake(World w, Hero h, string at, int plot, string aim, int price)
        {
            double odds = w.Likely(h, at, plot, aim) / 100.0;
            return odds * Spite(w, h, at, plot, aim) - price - (1 - odds) * (World.Price(h) * .4 + (w.AtWar(h.Realm, at) ? 0 : 60));
        }

        /// <summary>h 最該去用的一計，和平均能賺多少金；沒有划算的是 0。</summary>
        private static (string At, int Plot, string Aim, double Worth) Ploy(World w, Realm r, Hero h)
        {
            (string At, int Plot, string Aim, double Worth) best = default;
            if (r.Gold < Reserve) return best;
            foreach (string at in w.Great.Where(o => Malice(w, r.Id, o) > 0))
            {
                if (h.Envoy != at && w.Heroes.Any(x => x.Envoy == at && x.Realm == r.Id)) continue;
                for (int plot = Plots.Divide; plot <= Plots.Discord; plot++)
                    foreach (string aim in w.Aims(r.Id, at, plot))
                    {
                        if (w.NoAim(r.Id, at, plot, aim, false) != null) continue;
                        int price = w.PriceOf(at, plot, aim);
                        if (r.Gold - price < Reserve) continue;
                        double worth = Stake(w, h, at, plot, aim, price);
                        if (worth > best.Worth) best = (at, plot, aim, worth);
                    }
            }
            return best;
        }

        /// <summary>派他去用計。身上有差事、或不在都城的，先叫他回來，下一季再看。</summary>
        private static bool Plot(World w, Hero h, string at, int plot, string aim)
        {
            if (w.NoSpy(h, at) == null) return w.Scheme(h, at, plot, aim) == null;
            return w.Homeward(h) || w.Appoint(h, -1, -1) == null;
        }
    }
}
