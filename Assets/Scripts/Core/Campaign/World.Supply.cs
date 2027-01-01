using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core.Campaign
{
    /// <summary>補給與糧道：軍隊離家越久越難養，糧道一斷就撐不了幾季。小國的軍隊守在本城，不算。</summary>
    public sealed partial class World
    {
        /// <summary>糧道最長多少公里，照走起來的難度算，山路要折好幾倍。</summary>
        public const double Haul = 450;
        /// <summary>補給低於這個數，就有人餓得上不了場。</summary>
        public const int Thin = 30;

        /// <summary>
        /// 糧道：糧從哪座城來、經過哪些格子（從軍隊走到城，在城裡是空的）、被哪支敵軍截斷。
        /// 只有一條，從最近、沒被圍的城來；路斷了不會自己改道。太遠或沒有路時 From 是 null。
        /// </summary>
        public (Town From, List<int> Path, Host Cut) Line(Host h) => Line(h, h.Cell);

        /// <summary>照最省的路走，繞開敵城，不能借道沒有開戰的大國。敵軍離這條路 25 公里內，又沒有我方的城或軍隊在旁邊牽制，路就斷了。</summary>
        private (Town From, List<int> Path, Host Cut) Line(Host h, int cell)
        {
            Func<int, Entry> rule = RuleFor(h, false);
            (double[] cost, int[] back) = Marching.Web(T, cell, Haul, c => rule(c) == Entry.Free ? Entry.Free : Entry.Shut);
            Town from = TownsOf(h.Realm).Where(t => !Besieged(t) && !double.IsInfinity(cost[CellOf(t.Place)])).OrderBy(t => cost[CellOf(t.Place)]).ThenBy(t => t.Place).FirstOrDefault();
            if (from == null) return (null, null, null);
            var path = new List<int>();
            for (int c = CellOf(from.Place); c != cell; c = back[c]) path.Add(c);
            path.Reverse();
            return (from, path, Hosts.FirstOrDefault(e => Hostile(h.Realm, e.Realm) && e.Troops.Count > 0 && TownAt(e) == null && path.Any(c => Close(e.Cell, c)) && !Close(cell, e.Cell) && !Watched(h.Realm, e.Cell, h)));
        }

        /// <summary>cell 旁邊有沒有 realm 的城（沒被圍）或帶兵的軍隊看著。敵軍站在這種地方會被牽制，截不了糧道。</summary>
        internal bool Watched(string realm, int cell, Host but = null) => TownsOf(realm).Any(t => !Besieged(t) && Close(CellOf(t.Place), cell)) || Hosts.Any(o => o != but && o.Realm == realm && o.Troops.Count > 0 && Close(o.Cell, cell));

        /// <summary>糧從哪座城來。糧道斷了、太遠都是 null。</summary>
        public Town Source(Host h) => Line(h) is var l && l.Cut == null ? l.From : null;
        /// <summary>軍隊要是站在 cell，糧道通不通。</summary>
        public bool Fed(Host h, int cell) => Line(h, cell) is var l && l.From != null && l.Cut == null;

        /// <summary>糧為什麼送不到這支軍隊；送得到、或只是被敵軍截斷，是 null。</summary>
        public string NoRoad(Host h)
        {
            if (Line(h).From != null) return null;
            int[] towns = TownsOf(h.Realm).Where(t => !Besieged(t)).Select(t => CellOf(t.Place)).ToArray();
            if (towns.Length == 0) return "自己的城都被圍著";
            (double[] cost, _) = Marching.Web(T, h.Cell, Haul, _ => Entry.Free);
            return towns.Any(c => !double.IsInfinity(cost[c])) ? "路被別國的地界或敵城擋住" : "離自己的城太遠";
        }

        /// <summary>這一季結束時補給會加減多少。</summary>
        public int Ration(Host h) => Of(h.Realm).Minor ? 0 : TownAt(h) is Town t ? Besieged(t) ? 0 : 100 - h.Supply : Ration(h, h.Cell, Season, Source(h) != null);

        /// <summary>站在 cell、糧道通不通，這一季會加減多少。主將的智和節糧讓人吃得省。</summary>
        internal int Ration(Host h, int cell, int season, bool open)
        {
            bool own = Lord(cell) == h.Realm;
            if (own && open) return Math.Min(50, 100 - h.Supply);
            double eats = own ? 10 : (open ? 15 : 30) + (season % 4 == Winter ? 10 : 0);
            eats *= 1 - Hero.Saves(h.Hero?.Skill[Hero.Wit] ?? Hero.Plain);
            if (h.Hero?.Trait == Trait.Thrift) eats *= 2 / 3.0;
            return -(int)Math.Round(eats, MidpointRounding.AwayFromZero);
        }

        /// <summary>發糧。不夠這一季吃的，每隊逃掉一成；這一季已經因為欠餉或缺糧逃過的不再逃。糧道被截斷，和玩家有關的都說一聲。</summary>
        private void Provision()
        {
            foreach (Host h in Hosts.ToArray())
            {
                Host cut = TownAt(h) == null && !Of(h.Realm).Minor ? Line(h).Cut : null;
                if (cut != null && h.Realm == Player) Tell($"{Named(cut)}截斷了{h.General ?? Clash.Nameless}的糧道");
                else if (cut != null && cut.Realm == Player) Tell($"{cut.General ?? Clash.Nameless}截斷了{Named(h)}的糧道");
                int left = h.Supply + Ration(h);
                h.Supply = Math.Max(0, left);
                if (left >= 0 || Of(h.Realm).Broke || Of(h.Realm).Hungry || h.Troops.Count == 0) continue;
                if (h.Realm == Player) Tell($"{Named(h)}斷糧，士兵逃亡");
                Thinned(h);
            }
        }

        private static string Named(Host h) => $"{Lords.Name(h.Realm)}的{h.General ?? Clash.Nameless}";

        /// <summary>每隊逃掉一成，最少一個人。在外面的軍隊人都走光了，就散了；在城裡的留著番號等新兵。</summary>
        private void Thinned(Host h)
        {
            if (h.Troops.Count == 0) return;
            foreach (Troop t in h.Troops) t.N -= Math.Max(1, t.N / 10);
            h.Troops.RemoveAll(t => t.N <= 0);
            if (h.Troops.Count > 0 || TownAt(h) != null) return;
            Tell($"{Named(h)}全軍散了");
            Drop(h);
        }
    }
}
