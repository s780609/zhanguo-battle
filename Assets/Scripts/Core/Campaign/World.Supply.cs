using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core.Campaign
{
    /// <summary>補給與糧道：軍隊離家越久越難養，糧道一斷就撐不了幾季。小國的軍隊守在本城，不算。</summary>
    public sealed partial class World
    {
        /// <summary>糧道最長多少公里，照走起來的難度算，山路要折好幾倍。</summary>
        public const double Haul = 300;
        /// <summary>補給低於這個數，就有人餓得上不了場。</summary>
        public const int Thin = 30;

        /// <summary>糧道不能穿過敵人的控制範圍，也不能借道沒有開戰的大國。</summary>
        private Func<int, Entry> HaulRule(Host h)
        {
            Func<int, Entry> rule = RuleFor(h);
            return c => rule(c) == Entry.Free ? Entry.Free : Entry.Shut;
        }

        /// <summary>糧從哪座城來：走得到的、最近的、沒被圍的己方城。糧道斷了是 null。</summary>
        public Town Source(Host h) => Source(h, HaulRule(h));
        private Town Source(Host h, Func<int, Entry> rule)
        {
            Dictionary<int, double> reach = Marching.Reach(T, h.Cell, Haul, rule);
            return TownsOf(h.Realm).Where(t => !Besieged(t) && reach.ContainsKey(CellOf(t.Place))).OrderBy(t => reach[CellOf(t.Place)]).ThenBy(t => t.Place).FirstOrDefault();
        }

        /// <summary>糧道經過的格子，從軍隊到城；在城裡是空的，斷了是 null。</summary>
        public List<int> Haulage(Host h)
        {
            Func<int, Entry> rule = HaulRule(h);
            return Source(h, rule) is Town t ? CellOf(t.Place) == h.Cell ? new List<int>() : Marching.Path(T, h.Cell, CellOf(t.Place), rule) : null;
        }

        /// <summary>這一季結束時補給會加減多少。</summary>
        public int Ration(Host h) => Of(h.Realm).Minor ? 0 : TownAt(h) is Town t ? Besieged(t) ? 0 : 100 - h.Supply : Ration(h, h.Cell, Season, Source(h) != null);

        /// <summary>站在 cell、糧道通不通，這一季會加減多少。主將的智和節糧讓人吃得省。</summary>
        internal int Ration(Host h, int cell, int season, bool open)
        {
            bool own = Lord(cell) == h.Realm;
            if (own && open) return Math.Min(50, 100 - h.Supply);
            double eats = own ? 10 : (open ? 15 : 30) + (season % 4 == Winter ? 10 : 0);
            eats *= 1 - ((h.Hero?.Skill[Hero.Wit] ?? Hero.Plain) - Hero.Plain) / 200.0;
            if (h.Hero?.Trait == Trait.Thrift) eats *= 2 / 3.0;
            return -(int)Math.Round(eats, MidpointRounding.AwayFromZero);
        }

        /// <summary>發糧。不夠這一季吃的，每隊逃掉一成；這一季已經因為欠餉或缺糧逃過的不再逃。</summary>
        private void Provision()
        {
            foreach (Host h in Hosts.ToArray())
            {
                int left = h.Supply + Ration(h);
                h.Supply = Math.Max(0, left);
                if (left >= 0 || Of(h.Realm).Broke || Of(h.Realm).Hungry || h.Troops.Count == 0) continue;
                string who = $"{Lords.Name(h.Realm)}的{h.General ?? Clash.Nameless}";
                if (h.Realm == Player) Tell($"{who}斷糧，士兵逃亡");
                Thinned(h);
                if (h.Troops.Count > 0) continue;
                Tell($"{who}斷糧，全軍散了");
                Drop(h);
            }
        }

        /// <summary>每隊逃掉一成，最少一個人。</summary>
        private static void Thinned(Host h) { foreach (Troop t in h.Troops) t.N -= Math.Max(1, t.N / 10); h.Troops.RemoveAll(t => t.N <= 0); }
    }
}
