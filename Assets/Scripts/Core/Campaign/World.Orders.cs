using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core.Campaign
{
    /// <summary>命令。成功回傳 null，不行就回傳給玩家看的理由，而且什麼都沒改。</summary>
    public sealed partial class World
    {
        private static readonly (int Gold, int Seasons)[] Works = { (200, 1), (400, 2), (700, 3) }, Walls = { (150, 1), (350, 2), (600, 3) };

        /// <summary>從 level 級蓋到下一級的花費和季數。</summary>
        public static (int Gold, int Seasons) CostOf(int kind, int level) => (kind == Wall ? Walls : Works)[level];
        public static int LevelOf(Town t, int kind) => kind == Farm ? t.Farm : kind == Camp ? t.Camp : t.Wall;

        /* ---- 招募 ---- */

        /// <summary>這座城招不招得了這種兵，不看錢和名額。</summary>
        public string Trains(Town t, string type)
        {
            if (Units.Types[type].Cav && type != Lords.Elite(t.Realm) && t.Camp < 1) return "要先蓋兵營";
            if (type == "ji" || type == "dao" || type == "dun" || type == "nu" || type == "qi" || type == "che") return null;
            if (type != Lords.Elite(t.Realm)) return "本國沒有這種兵";
            return t.Camp < 2 ? "要二級兵營" : Season - t.Taken < 4 ? "剛攻下的城還招不到特色兵" : null;
        }

        private string Working(Town t) => Of(t.Realm).Broke ? "欠著維護費" : Besieged(t) ? "城被圍著" : null;

        public string Hire(int town, string type)
        {
            Town t = Towns[town]; Realm r = Of(t.Realm);
            string no = Working(t) ?? Trains(t, type);
            if (no != null) return no;
            if (t.Hired > t.Camp) return "這一季的名額用完了";
            Host[] inside = Inside(t).ToArray();
            if (t.Coming.Count >= (inside.Length == 0 ? Army.MaxUnits : inside.Sum(h => Army.MaxUnits - h.Troops.Count))) return "軍隊已經滿十隊";
            if (r.Gold < Army.CostOf(type)) return "金不夠";
            r.Gold -= Army.CostOf(type);
            t.Hired++;
            t.Coming.Add(Fresh(type));
            return null;
        }

        public string Dismiss(int host, int troop)
        {
            Host h = Find(host);
            if (TownAt(h) is Town t && Besieged(t)) return "城被圍著";
            return h.Troops.RemoveAll(x => x.Id == troop) > 0 ? null : "沒有這一隊";
        }

        /// <summary>撤掉一支沒有兵的軍隊，把名額還回來。有名字的主將不能撤，他還會再帶兵。</summary>
        public string Disband(int host)
        {
            Host h = Find(host);
            if (h.Troops.Count > 0) return "先把兵撥給別的軍隊或解散";
            if (h.General != null) return "主將還在，不能撤";
            Lift(h);
            Hosts.Remove(h);
            return null;
        }

        /// <summary>在城裡新立一軍，帶走已經到了的新兵。</summary>
        public string Raise(int town)
        {
            Town t = Towns[town];
            if (Besieged(t)) return "城被圍著";
            if (HostsOf(t.Realm).Count() >= MostHosts(t.Realm)) return $"最多只能有 {MostHosts(t.Realm)} 支軍隊";
            var h = new Host { Id = NextId++, Realm = t.Realm, Cell = CellOf(town), Guard = GuardLeast };
            int ready = Math.Max(0, t.Coming.Count - t.Hired);
            h.Troops.AddRange(t.Coming.Take(ready)); t.Coming.RemoveRange(0, ready);
            Hosts.Add(h);
            return null;
        }

        /// <summary>同一個地方的兩支軍隊之間換一隊。</summary>
        public string Shift(int from, int to, int troop)
        {
            Host a = Find(from), b = Find(to);
            if (a.Realm != b.Realm || a.Cell != b.Cell) return "兩支軍隊不在一起";
            if (b.Troops.Count >= Army.MaxUnits) return "軍隊已經滿十隊";
            Troop t = a.Troops.Find(x => x.Id == troop);
            if (t == null) return "沒有這一隊";
            a.Troops.Remove(t); b.Troops.Add(t);
            b.Points = Math.Min(a.Points, b.Points);      // 不能靠換隊多走一趟
            return null;
        }

        public string Build(int town, int kind)
        {
            Town t = Towns[town]; Realm r = Of(t.Realm);
            string no = Working(t);
            if (no != null) return no;
            if (t.Building != 0) return "這座城正在蓋別的";
            if (LevelOf(t, kind) >= 3) return "已經是最高級";
            (int gold, int seasons) = CostOf(kind, LevelOf(t, kind));
            if (r.Gold < gold) return "金不夠";
            r.Gold -= gold; t.Building = kind; t.Due = Season + seasons;
            return null;
        }

        /* ---- 宣戰與停戰 ---- */

        public string Declare(string by, string on)
        {
            Pact p = Between(by, on);
            if (by == on || Of(on).Dead) return "不能對這一國宣戰";
            if (p?.War >= 0) return "已經在打了";
            if (p != null && Season < p.TruceUntil) return $"停戰還有 {p.TruceUntil - Season} 季";
            if (p == null) Pacts.Add(p = new Pact { A = by, B = on });
            p.War = Season + 1; p.Since = p.War;
            Tell($"{Lords.Name(by)}向{Lords.Name(on)}宣戰");
            return null;
        }

        /// <summary>雙方同意之後停戰。站在對方地界的軍隊有三季可以走回來。</summary>
        public void Peace(string a, string b)
        {
            Pact p = Between(a, b);
            if (p == null) Pacts.Add(p = new Pact { A = a, B = b });
            p.War = -1; p.TruceUntil = Season + 8;
            Offers.Remove(a == Player ? b : a);
            foreach (Host h in Hosts) if (h.Siege >= 0 && !Hostile(h.Realm, Towns[h.Siege].Realm)) Lift(h);
            foreach (Host h in Hosts) if (h.Realm == a || h.Realm == b) h.Route.Clear();
            string giant = a == Player || b == Player ? null : Giant(Huge);
            Tell($"{Lords.Name(a)}和{Lords.Name(b)}停戰" + (giant == null || giant == a || giant == b ? "" : $"，聯手對付{Lords.Name(giant)}"));
        }

        /// <summary>提議停戰。對方是電腦就當場回答；對方是玩家就等玩家看到再答。</summary>
        public string OfferTruce(string by, string to)
        {
            if (!AtWar(by, to)) return "沒有在打";
            if (to == Player) { if (!Offers.Contains(by)) Offers.Add(by); return null; }
            if (!Regent.WantsPeace(this, to, by)) return $"{Lords.Name(to)}不肯停戰";
            Peace(by, to);
            return null;
        }

        /* ---- 移動 ---- */

        /// <summary>現在能不能動，不能就回傳理由。</summary>
        private string Stuck(Host h) => TownAt(h) is Town t && Besieged(t) ? "城被圍著，出不去" : null;

        public string March(int host, int cell)
        {
            Host h = Find(host);
            string no = Stuck(h);
            if (no != null) return no;
            if (cell == h.Cell) { h.Route.Clear(); return null; }
            Func<int, Entry> rule = RuleFor(h);
            List<int> path = double.IsInfinity(T.Cost(cell)) || rule(cell) == Entry.Shut ? null : Marching.Path(T, h.Cell, cell, rule);
            if (path == null) return double.IsInfinity(T.Cost(cell)) ? "那裡走不過去" : Lord(cell) is string l && !Passable(h.Realm, l) ? $"沒有和{Lords.Name(l)}開戰，不能進他們的地界" : "路被擋住了";
            Lift(h);
            h.Route = path;
            Walk(h, rule);
            return null;
        }

        private void Walk(Host h, Func<int, Entry> rule)
        {
            int n = Marching.Advance(T, h.Cell, h.Route, h.Points, rule, out double left);
            h.Points = left;
            bool shut = n < h.Route.Count && rule(h.Route[n]) == Entry.Shut, met = n > 0 && rule(h.Route[n - 1]) == Entry.Stop;
            if (n > 0) { h.Cell = h.Route[n - 1]; h.Route.RemoveRange(0, n); }
            if (shut || met) h.Route.Clear();
        }

        /// <summary>還有路沒走完的軍隊接著走。結束這一季前對自己的國叫一次。</summary>
        public void Continue(string realm)
        {
            foreach (Host h in HostsOf(realm).ToArray())
                if (h.Route.Count > 0) { if (Stuck(h) != null) h.Route.Clear(); else { Lift(h); Walk(h, RuleFor(h)); } }
        }

        /* ---- 交戰與圍城 ---- */

        private string Ready(Host h, int target) => h.Points <= 0 ? "這一季不能再動了" : !Close(target, h.Cell) ? "太遠了，要先走到旁邊" : null;

        public string Attack(int host, int target)
        {
            Host h = Find(host), e = Find(target);
            if (!Hostile(h.Realm, e.Realm)) return "還沒開戰";
            if (TownAt(h) is Town home && Besieged(home)) return e.Siege == home.Place ? Sally(home.Place) : "城被圍著，出不去";
            if (TownAt(e) != null) return "敵軍在城裡，要圍城或強攻";
            string no = Ready(h, e.Cell);
            if (no != null) return no;
            Lift(h);
            h.Points = 0; h.Route.Clear();
            Pending.Add(new Clash { Kind = ClashKind.Field, Host = host, Foe = target, Cell = e.Cell });
            return null;
        }

        public string Besiege(int host, int town)
        {
            Host h = Find(host); Town t = Towns[town];
            int at = CellOf(town);
            if (!Hostile(h.Realm, t.Realm)) return "還沒開戰";
            if (h.Siege == town) return "已經圍著了";
            string no = Stuck(h) ?? Ready(h, at);
            if (no != null) return no;
            if (Hosts.Any(e => e.Cell != at && Hostile(e.Realm, h.Realm) && Close(at, e.Cell))) return "城外還有敵軍";
            Lift(h);
            HashSet<int> zone = ZoneOf(at);
            h.Cell = T.Around(at).Where(c => zone.Contains(c)).OrderBy(c => Apart(c, h.Cell)).ThenBy(c => c).First();
            h.Points = 0; h.Route.Clear(); h.Siege = town;
            return null;
        }

        public string Storm(int host)
        {
            Host h = Find(host);
            if (h.Siege < 0) return "要先圍住城";
            if (Pending.Any(c => c.Host == host)) return "這一季已經打過了";
            Pending.Add(new Clash { Kind = ClashKind.Storm, Host = host, Town = h.Siege, Cell = CellOf(h.Siege) });
            h.Points = 0;
            return null;
        }

        /// <summary>守軍出城打圍城的人，輸了退回城裡。</summary>
        public string Sally(int town)
        {
            Host e = Hosts.Find(h => h.Siege == town);
            if (e == null) return "城沒有被圍";
            if (Inside(Towns[town]).Any(h => h.Points <= 0)) return "這一季不能再動了";
            foreach (Host h in Inside(Towns[town])) h.Points = 0;
            Pending.Add(new Clash { Kind = ClashKind.Sally, Host = e.Id, Town = town, Cell = CellOf(town) });
            return null;
        }

        /// <summary>
        /// 對準一支敵軍（foe）或一座敵城（town），另一個給 -1。打得到就動手：野戰、圍城，已經圍著就是強攻；太遠就先走到旁邊。
        /// </summary>
        public string Strike(int host, int foe, int town)
        {
            Host h = Find(host), e = foe < 0 ? null : Find(foe);
            if (e != null && TownAt(e) is Town inside) { e = null; town = inside.Place; }
            if (!Hostile(h.Realm, e != null ? e.Realm : Towns[town].Realm)) return "還沒開戰";
            if (e == null && h.Siege == town) return Storm(host);
            int goal = e != null ? e.Cell : CellOf(town);
            if (Close(goal, h.Cell) || Stuck(h) != null) return e != null ? Attack(host, foe) : Besiege(host, town);
            Dictionary<int, double> reach = Marching.Reach(T, h.Cell, 5000, RuleFor(h));
            int[] near = ZoneOf(goal).Where(reach.ContainsKey).OrderBy(c => reach[c]).ThenBy(c => c).ToArray();
            return near.Length == 0 ? "過不去：路上隔著沒有開戰的國家或敵軍" : March(host, near[0]);
        }

        /// <summary>解圍。沒有別人在圍，城裡的存糧就補滿。</summary>
        private void Lift(Host h)
        {
            if (h.Siege < 0) return;
            Town t = Towns[h.Siege];
            h.Siege = -1;
            t.Stores = Besieged(t) ? Math.Max(1, t.Stores) : Food[t.Wall];
        }

        /// <summary>下一場待打的仗，雙方兵力照現在的樣子填好。已經打不成的跳過；沒有了是 null。</summary>
        public Clash Next()
        {
            while (Pending.Count > 0)
            {
                Clash c = Pending[0];
                Host h = Find(c.Host), e = Find(c.Foe);
                Town t = c.Town < 0 ? null : Towns[c.Town];
                bool on = h != null && (t != null ? h.Siege == c.Town && Hostile(h.Realm, t.Realm) : e != null && Hostile(h.Realm, e.Realm) && TownAt(e) == null && Close(e.Cell, h.Cell));
                if (!on) { Pending.RemoveAt(0); continue; }
                Side field = SideOf(h), other = t != null ? SideOf(t) : SideOf(e);
                c.Sides = c.Kind == ClashKind.Sally || c.Kind == ClashKind.Last ? new[] { other, field } : new[] { field, other };
                c.Wall = c.Kind == ClashKind.Storm ? Rampart[t.Wall] : 1;
                return c;
            }
            return null;
        }

        public static Side SideOf(Host h) => new Side { Realm = h.Realm, General = h.General, Host = h.Id, Guard = h.Guard, Troops = h.Troops.ToList() };

        /// <summary>城這一方：駐軍在前，守軍在後，最多十隊。沒有駐軍時由裨將帶一小隊親衛。</summary>
        public Side SideOf(Town t)
        {
            Host[] inside = Inside(t).OrderByDescending(h => h.General != null).ThenByDescending(h => h.Guard).ToArray();
            Host lead = inside.FirstOrDefault();
            return new Side
            {
                Realm = t.Realm, Town = t.Place, Host = lead?.Id ?? -1, General = lead?.General, Guard = lead?.Guard ?? GuardLeast,
                Troops = inside.SelectMany(h => h.Troops).Concat(t.Watch.Where(x => x.N > 0)).Take(Army.MaxUnits).ToList(),
            };
        }

        /// <summary>守方在開戰前往最近的己方城退半季的路，一季一次。</summary>
        public string Withdraw(Clash c)
        {
            if (c.Kind == ClashKind.Storm) return "被圍在城裡，退不了";
            Host h = Find(c.Sides[1].Host);
            if (h.Withdrew) return "這一季已經退過一次";
            List<int> path = Home(h);
            if (path == null) return "沒有退路";
            if (!Back(h, path)) return "沒有退路";
            h.Withdrew = true;
            Pending.Remove(c);
            return null;
        }

        /// <summary>沿退路走半季。一格都走不了是 false。</summary>
        private bool Back(Host h, List<int> path)
        {
            int n = Marching.Advance(T, h.Cell, path, Marching.Season / 2, _ => Entry.Free, out double _);
            if (n == 0) return false;
            Lift(h);
            h.Cell = path[n - 1]; h.Points = 0; h.Route.Clear();
            return true;
        }

        /// <summary>退回最近的己方城的路，逃命時不管國界；全被擋住是 null。</summary>
        private List<int> Home(Host h)
        {
            var shut = new HashSet<int>(Hosts.Where(e => Hostile(e.Realm, h.Realm)).Select(e => e.Cell));
            foreach (Town t in Towns) if (Hostile(t.Realm, h.Realm)) shut.Add(CellOf(t.Place));
            Entry Rule(int c) => shut.Contains(c) ? Entry.Shut : Entry.Free;
            var homes = TownsOf(h.Realm).Where(t => !Besieged(t)).Select(t => CellOf(t.Place)).ToArray();
            if (homes.Length == 0) return null;
            Dictionary<int, double> all = Marching.Reach(T, h.Cell, 1e9, Rule);
            int[] open = homes.Where(all.ContainsKey).OrderBy(c => all[c]).ThenBy(c => c).ToArray();
            return open.Length == 0 ? null : Marching.Path(T, h.Cell, open[0], Rule);
        }

        /// <summary>敗退：直接回到最近的己方城，回不去就沒了。</summary>
        private void Flee(Host h)
        {
            Lift(h);
            h.Route.Clear(); h.Points = 0;
            List<int> path = Home(h);
            if (path == null) { Hosts.Remove(h); Tell($"{Lords.Name(h.Realm)}的{h.General ?? Clash.Nameless}沒有退路，全軍覆沒"); }
            else if (path.Count > 0) h.Cell = path[path.Count - 1];
        }

        /// <summary>把一場仗的結果帶回地圖。</summary>
        public void Settle(Clash c, Outcome o)
        {
            Pending.Remove(c);
            for (int s = 0; s < 2; s++)
            {
                Side side = c.Sides[s];
                bool won = s == 0 == o.Won;
                double back = won ? .3 : o.Fled ? 0 : .1;
                for (int i = 0; i < side.Troops.Count; i++) side.Troops[i].N = o.Left[s][i] + (int)Math.Floor((side.Troops[i].N - o.Left[s][i]) * back + 1e-9);
                foreach (Host h in Hosts.Where(h => h.Id == side.Host || side.Town >= 0 && h.Realm == side.Realm && h.Cell == CellOf(side.Town)).ToArray())
                {
                    if (h.Id == side.Host)
                    {
                        h.Points = 0;
                        if (o.LeadAlive[s]) h.Guard = Math.Max(2, o.Guard[s] + (int)Math.Floor((h.Guard - o.Guard[s]) * back + 1e-9));
                        else { if (h.General != null) Tell($"{Lords.Name(h.Realm)}的主將{h.General}戰死"); h.General = null; h.Guard = GuardLeast; }
                    }
                    h.Troops.RemoveAll(t => t.N <= 0);
                    if (h.Id == side.Host && !o.LeadAlive[s] && h.Troops.Count == 0) { Lift(h); Hosts.Remove(h); }
                }
            }
            Side lost = c.Sides[o.Won ? 1 : 0], win = c.Sides[o.Won ? 0 : 1];
            string where = Atlas.Places[Math.Max(0, c.Town >= 0 ? c.Town : T.Region[c.Cell])].Name;
            Tell($"{Lords.Name(win.Realm)}在{where}{(c.Town >= 0 ? "" : "附近")}打敗{Lords.Name(lost.Realm)}");
            if (lost.Town >= 0) { if (c.Kind != ClashKind.Sally) Capture(Towns[lost.Town], win.Realm, Find(win.Host)); }
            else if (Find(lost.Host) is Host beaten)
            {
                // 收兵的和開戰前撤退一樣只退半季的路；潰敗的才一路散回城裡
                if (!o.Fled || !(Home(beaten) is List<int> path) || !Back(beaten, path)) Flee(beaten);
            }
        }

        /// <summary>城換主人。by 是進城的軍隊，沒有就是 null。</summary>
        public void Capture(Town t, string realm, Host by)
        {
            string old = t.Realm;
            Host[] inside = Inside(t).ToArray();
            foreach (Host h in Hosts) if (h.Siege == t.Place) { h.Siege = -1; h.Route.Clear(); }
            if (Between(old, realm) is Pact p) p.Since = Season;
            t.Realm = realm; t.Taken = Season; t.Building = 0; t.Hired = 0; t.Coming.Clear();
            t.Farm = Math.Max(0, t.Farm - 1); t.Camp = Math.Max(0, t.Camp - 1); t.Wall = Math.Max(0, t.Wall - 1);
            t.Stores = Food[t.Wall];
            t.Watch.Clear();
            for (int k = WatchSize(t); k > 0; k--) { Troop x = Fresh(k % 2 == 0 ? "ji" : "nu"); x.N /= 5; t.Watch.Add(x); }
            if (by != null) by.Cell = CellOf(t.Place);
            Tell($"{Lords.Name(realm)}攻下{Lords.Name(old)}的{t.Name}");
            if (!TownsOf(old).Any())
            {
                Of(old).Dead = true;
                foreach (Host h in HostsOf(old).ToArray()) { Lift(h); Hosts.Remove(h); }
                Tell($"{Lords.Name(old)}亡國");
                return;
            }
            foreach (Host h in inside) Flee(h);
        }
    }
}
