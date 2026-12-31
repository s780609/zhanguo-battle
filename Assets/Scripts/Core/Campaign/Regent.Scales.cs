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
            if (d.Has(Good.Truce)) Add("停戰", Truce(w, side, other));
            if (me.Minor || w.Of(other).Minor) return list;

            /* 條約看交情和信用：只會抵掉自己的壞處，不會為了它付錢 */
            double dear = 0; int vows = 0;
            void Vow(string what, double points) { vows++; points = Math.Min(0, Math.Floor(points)); dear += points; Add(what, points); }
            int mind = w.Regard(side, other); bool both = w.Common(side, other);
            foreach (Term t in d.Both)
            {
                if (t.Kind == Good.Trade) Vow("互市", Math.Min(w.Income(side), w.Income(other)) / 20 * 8 + mind * 4 - 40);
                if (t.Kind == Good.Pass) Vow("借道", mind * 5 - 100 + (both ? 100 : 0));
                if (t.Kind == Good.Ally) Vow("同盟", mind * 8 - 280 + (both ? 150 : 0) + (w.Feared != null && w.Feared != side && w.Feared != other ? 200 : 0) - 80 * Wars(w, other).Count(x => !w.Of(x).Minor));
            }
            foreach (Term t in d.Out(side)) if (t.Kind == Good.Vassal) { vows++; Add($"向{name}稱臣", Doomed(w, side, other) ? w.Income(side) * 2 : -w.Income(side) * 6 - 600); }
            if (vows > 0 && w.Of(other).Trust < World.Fair) { int doubt = (w.Of(other).Trust - World.Fair) * 6 * vows; dear += doubt; Add($"{name}的信用不好", doubt); }
            if (dear < 0 && w.EnvoyOf(other, side) is Hero envoy) Add($"{envoy.Name}來說情", Math.Min(-dear, envoy.Skill[Hero.Wit] * 2));

            /* 拿到的 */
            foreach (Term t in d.In(side))
                switch (t.Kind)
                {
                    case Good.Gold: Add("收到金", t.N); break;
                    case Good.Grain: int fits = Math.Min(t.N, Math.Max(0, w.Barn(side) - me.Grain)); Add("收到糧", fits * .8 + (t.N - fits) * .4); break;      // 裝不下的只能賣掉
                    case Good.Town: Add($"得到{w.Towns[t.N].Name}", Prize(w, w.Towns[t.N], side) * .8); break;
                    case Good.Vassal: Add($"{name}稱臣", w.Income(other) * World.Tithe / 100 * 10); break;
                    case Good.Hostage: Add("收到質子", 80); break;
                    case Good.War: Add($"{name}幫忙打{Lords.Name(t.Who)}", w.AtWar(side, t.Who) ? Might(w, other) * .3 : 0); break;
                    case Good.Quit: Add($"{name}退出合縱", 200 + Might(w, other) * .3); break;
                    case Good.Join: Add($"{name}加入合縱", 100 + Might(w, other) * .1); break;
                }
            /* 給出去的 */
            int gold = d.Out(side).Where(t => t.Kind == Good.Gold).Sum(t => t.N), grain = d.Out(side).Where(t => t.Kind == Good.Grain).Sum(t => t.N);
            if (gold > 0) Add("付金", me.Gold - gold < w.Upkeep(side) / 2 ? Never : -gold - Math.Max(0, gold - me.Gold / 2));
            if (grain > 0) Add("付糧", -1.5 * (grain + 2 * Math.Min(grain, Math.Max(0, w.EatOf(side) * ((World.Autumn - w.Season % 4 + 4) % 4) - (me.Grain - grain)))));
            foreach (Term t in d.Out(side))
                switch (t.Kind)
                {
                    case Good.Town: Add($"讓出{w.Towns[t.N].Name}", -Prize(w, w.Towns[t.N], side) * 1.6); break;
                    case Good.Hostage: Add($"{t.Who}去當質子", -w.Who(t.Who).Skill.Sum()); break;
                    case Good.War: Add($"出兵打{Lords.Name(t.Who)}", Gets(w, side, t.Who) ? Math.Min(0, -Might(w, t.Who) / Math.Max(1, Might(w, side)) * w.Income(side) * 3 - w.Regard(side, t.Who) * 5) : Never); break;
                    case Good.Quit: Add("退出合縱", -400 - w.Income(side) * 1.5 + mind * 5); break;
                    case Good.Join:
                        string giant = w.Union?.Target ?? w.Feared;
                        if (giant == null) break;
                        Add($"聯手對付{Lords.Name(giant)}", -150 - w.Regard(side, giant) * 8 + (w.Borders(side, giant) ? 100 : 0) + (w.AtWar(side, giant) ? 300 : 0));
                        foreach (string m in w.Union?.Members ?? new List<string> { other }) if (w.AtWar(side, m)) Add($"和{Lords.Name(m)}停戰", Math.Min(0, Truce(w, side, m)));
                        break;
                }
            return list;
        }

        /// <summary>一座城對 realm 值多少金：二十季的收入、建設花掉的一半；自己的故土再加三成。</summary>
        internal static double Prize(World w, Town t, string realm)
        {
            double spent = 0;
            foreach (Work k in Works.All) for (int n = 0; n < t.Level[k.Kind]; n++) spent += k.Steps[n].Gold;
            return (t.People / 16.0 * 20 + spent / 2) * (Atlas.Natives[t.Place] == realm ? 1.3 : 1);
        }

        /// <summary>和 foe 停戰對 side 值多少：打不下去的越危險越值錢；還想打的，越有把握越不肯。</summary>
        private static double Truce(World w, string side, string foe)
        {
            if (w.Of(side).Minor) return 100;
            double ratio = Front(w, side, foe) / Math.Max(1, Front(w, foe, side)), income = w.Income(side);
            double Sieges(string of, string by) => w.TownsOf(of).Where(t => w.Hosts.Any(h => h.Siege == t.Place && h.Realm == by)).Sum(t => Prize(w, t, side)) / 2;
            return WantsPeace(w, side, foe) ? 200 + Math.Max(0, 1 - ratio) * income * 6 + Sieges(side, foe) : -150 - M.Clamp(ratio - .4, 0, 2.5) * income * 3 - Sieges(foe, side);
        }

        /// <summary>打不過了，稱臣總比亡國好。</summary>
        private static bool Doomed(World w, string side, string foe) => w.AtWar(side, foe) && WantsPeace(w, side, foe) && Might(w, side) < Might(w, foe) * .35;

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
