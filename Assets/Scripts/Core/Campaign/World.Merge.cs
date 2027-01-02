using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core.Campaign
{
    /// <summary>合軍：走過去會合，把兩支軍隊併成一支，把同兵種的殘隊補滿。都不花錢，也不會少人。</summary>
    public sealed partial class World
    {
        /* ---- 走過去 ---- */

        /// <summary>走到自己的另一支軍隊那裡會合。這一季走不到就接著走，它先走了就追過去。</summary>
        public string Meet(int host, int to)
        {
            Host a = Find(host), b = Find(to);
            if (a == null || b == null || a == b || a.Realm != b.Realm) return "只能和自己的另一支軍隊合軍";
            string no = a.Cell == b.Cell ? null : March(host, b.Cell);
            if (no != null) return no;
            a.Meet = to;
            return null;
        }

        /// <summary>這一國有沒有軍隊已經走到要會合的地方。說過一次就不再說；沒有是 null。</summary>
        public (Host From, Host To)? Met(string realm)
        {
            foreach (Host a in HostsOf(realm))
                if (a.Meet >= 0 && Find(a.Meet) is Host b && b.Cell == a.Cell) { a.Meet = -1; return (a, b); }
            return null;
        }

        /// <summary>要會合的那支軍隊動過了，路線跟著改；沒有了就不追了，照原來的路走完。</summary>
        private void Follow(Host a)
        {
            if (a.Meet < 0) return;
            Host b = Find(a.Meet);
            if (b == null || b.Realm != a.Realm) { a.Meet = -1; return; }
            if (b.Cell == a.Cell || a.Route.Count > 0 && a.Route[a.Route.Count - 1] == b.Cell) return;
            a.Route = Marching.Path(T, a.Cell, b.Cell, RuleFor(a)) ?? new List<int>();
        }

        /* ---- 合在一起 ---- */

        /// <summary>這兩支軍隊現在為什麼不能合；null 是可以。</summary>
        public string Unmerged(Host a, Host b) => a == null || b == null || a == b || a.Realm != b.Realm ? "只能和自己的另一支軍隊合軍" : a.Cell != b.Cell ? "兩支軍隊不在一起" : Pending.Any(c => new[] { c.Host, c.Foe }.Any(i => i == a.Id || i == b.Id)) ? "這一仗還沒打完" : null;

        /// <summary>a 的 n 個人到 b 那裡去：補給照人數平均，兩邊都不能靠這樣多走一趟。要在人過去之前叫。</summary>
        private static void Mix(Host a, Host b, int n)
        {
            if (a == b) return;
            int here = b.Troops.Sum(x => x.N) + b.Guard;
            b.Supply = (b.Supply * here + a.Supply * n) / Math.Max(1, here + n);
            b.Points = Math.Min(a.Points, b.Points);
        }

        /// <summary>整支併進 to。放不下就先把殘隊補滿，還是超過十隊的留在原來的軍隊；併空的那支就沒有了。</summary>
        public string Absorb(int from, int to)
        {
            Host a = Find(from), b = Find(to);
            string no = Unmerged(a, b);
            if (no != null) return no;
            if (a.Troops.Count + b.Troops.Count > Army.MaxUnits && Ragged(a, b)) Mend(from, to);
            else if (b.Troops.Count >= Army.MaxUnits) return $"{b.General ?? Clash.Nameless}的軍隊已經滿 {Army.MaxUnits} 隊了";
            while (a.Troops.Count > 0 && b.Troops.Count < Army.MaxUnits) Shift(from, to, a.Troops[0].Id);
            if (a.Troops.Count == 0) Fold(from, to);
            return null;
        }

        /// <summary>
        /// 沒有兵的 from 收進 to：親衛補過去，多的回去種田；to 沒有主將就由他帶，有的話他回去待命；在圍的城接著圍。
        /// 兩邊都有主將、人又在被圍的城裡，那位出不去，空的軍隊就先留著。
        /// </summary>
        public string Fold(int from, int to)
        {
            Host a = Find(from), b = Find(to);
            string no = Unmerged(a, b);
            if (no != null) return no;
            if (a.Troops.Count > 0) return "先把兵撥給別的軍隊或解散";
            if (b.Hero == null && a.Hero != null) { Hero lead = a.Hero; a.Hero = null; Give(b, lead); }
            if (a.Hero != null && Sealed(a.Cell) && a.Cell != CellOf(Seat(a.Realm).Place)) return $"城被圍著，{a.General}出不去";
            int add = Math.Min(a.Guard, Math.Max(0, GuardMost(b) - b.Guard));
            Mix(a, b, add);
            b.Guard += add;
            if (Lord(a.Cell) == a.Realm) Towns[T.Region[a.Cell]].People += a.Guard - add;
            if (a.Siege >= 0 && b.Siege < 0) { b.Siege = a.Siege; b.Route.Clear(); }
            Drop(a);
            return null;
        }

        /// <summary>兩支軍隊當場換主將。</summary>
        public string Trade(int one, int two)
        {
            Host a = Find(one), b = Find(two);
            string no = Unmerged(a, b);
            if (no != null) return no;
            if (a.Hero == null && b.Hero == null) return "兩邊都沒有主將";
            Hero h = a.Hero;
            Give(a, b.Hero); Give(b, h);
            return null;
        }

        /* ---- 殘隊 ---- */

        /// <summary>同兵種沒滿的有兩隊以上，可以整併。b 可以是 null。</summary>
        public bool Ragged(Host a, Host b) => a.Troops.Concat(b?.Troops ?? new List<Troop>()).Where(t => t.N < t.Full).GroupBy(t => t.Type).Any(g => g.Count() > 1);

        /// <summary>把一隊的人倒進同兵種的另一隊，補到滿；倒光了那一隊就沒有了。</summary>
        public string Pour(int from, int troop, int to, int into)
        {
            Host a = Find(from), b = Find(to);
            string no = a != null && a == b ? null : Unmerged(a, b);
            if (no != null) return no;
            Troop x = a.Troops.Find(t => t.Id == troop), y = b.Troops.Find(t => t.Id == into);
            if (x == null || y == null || x == y) return "沒有這一隊";
            if (x.Type != y.Type) return "兵種不同，不能併隊";
            if (y.N >= y.Full) return "這一隊已經滿了";
            int n = Math.Min(x.N, y.Full - y.N);
            Mix(a, b, n);
            x.N -= n; y.N += n;
            if (x.N == 0) a.Troops.Remove(x);
            return null;
        }

        /// <summary>整併殘隊：每一種兵，人最少的補進人最多的，直到最多剩一隊沒滿。b 是 -1 就只整自己。</summary>
        public string Mend(int a, int b = -1)
        {
            Host one = Find(a), two = b < 0 ? null : Find(b);
            string no = b < 0 ? null : Unmerged(one, two);
            if (no != null) return no;
            if (!Ragged(one, two)) return "沒有可以整併的殘隊";
            while (true)
            {
                var thin = new[] { one, two }.Where(h => h != null).SelectMany(h => h.Troops.Select(t => (Host: h, Troop: t))).Where(x => x.Troop.N < x.Troop.Full).GroupBy(x => x.Troop.Type).FirstOrDefault(g => g.Count() > 1);
                if (thin == null) return null;
                var line = thin.OrderByDescending(x => x.Troop.N).ThenBy(x => x.Troop.Id).ToArray();
                var last = line[line.Length - 1];
                Pour(last.Host.Id, last.Troop.Id, line[0].Host.Id, line[0].Troop.Id);
            }
        }
    }
}
