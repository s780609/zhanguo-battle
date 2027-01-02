using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core.Campaign
{
    /// <summary>命令。成功回傳 null，不行就回傳給玩家看的理由，而且什麼都沒改。</summary>
    public sealed partial class World
    {
        /* ---- 招募 ---- */

        /// <summary>這座城招不招得了這種兵，不看錢和名額。</summary>
        public string Trains(Town t, string type)
        {
            if (Units.Types[type].Cav && type != Lords.Elite(t.Realm) && t.Camp < 1) return "要先蓋兵營";
            if (type == "ji" || type == "dao" || type == "dun" || type == "nu" || type == "qi" || type == "che") return null;
            if (type != Lords.Elite(t.Realm)) return "本國沒有這種兵";
            return t.Camp < (Of(t.Realm).Has(Laws.Picked) ? 1 : 2) ? Of(t.Realm).Has(Laws.Picked) ? "要先蓋兵營" : "要二級兵營" : Season - t.Taken < 4 ? "剛攻下的城還招不到特色兵" : null;
        }

        private string Working(Town t) => Of(t.Realm).Broke ? "欠著維護費" : Besieged(t) ? "城被圍著" : null;

        /// <summary>現在為什麼不能在這座城招這種兵；null 是可以。</summary>
        public string NoHire(Town t, string type)
        {
            string no = Working(t) ?? Trains(t, type);
            if (no != null) return no;
            if (t.Hired > t.Camp) return "這一季的名額用完了";
            Host[] inside = Inside(t).ToArray();
            if (t.Coming.Count >= (inside.Length == 0 ? Army.MaxUnits : inside.Sum(h => Army.MaxUnits - h.Troops.Count))) return "軍隊已經滿十隊";
            if (t.People < Stay + Army.UnitSize(type)) return $"人口不夠，城裡至少要留 {Stay} 戶";
            return Of(t.Realm).Gold < HireCost(t.Realm, type) ? "金不夠" : null;
        }

        public string Hire(int town, string type)
        {
            Town t = Towns[town]; Realm r = Of(t.Realm);
            string no = NoHire(t, type);
            if (no != null) return no;
            r.Gold -= HireCost(r.Id, type);
            t.People -= Army.UnitSize(type);
            t.Hired++;
            t.Coming.Add(Fresh(type));
            return null;
        }

        /// <summary>解散一隊。在自己的地界裡，人就回那座城種田。</summary>
        public string Dismiss(int host, int troop)
        {
            Host h = Find(host);
            if (TownAt(h) is Town at && Besieged(at)) return "城被圍著";
            Troop t = h.Troops.Find(x => x.Id == troop);
            if (t == null) return "沒有這一隊";
            h.Troops.Remove(t);
            if (Lord(h.Cell) == h.Realm) Towns[T.Region[h.Cell]].People += t.N;
            return null;
        }

        /// <summary>撤掉一支沒有兵的軍隊，把名額還回來。主將回去待命。</summary>
        public string Disband(int host)
        {
            Host h = Find(host);
            if (h.Troops.Count > 0) return "先把兵撥給別的軍隊或解散";
            if (h.Hero != null && Sealed(h.Cell) && h.Cell != CellOf(Seat(h.Realm).Place)) return $"城被圍著，{h.General}出不去";
            Drop(h);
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

        /// <summary>同一個地方的兩支軍隊之間換一隊。帶多少糧過去就是多少，補給照人數平均。</summary>
        public string Shift(int from, int to, int troop)
        {
            Host a = Find(from), b = Find(to);
            if (a.Realm != b.Realm || a.Cell != b.Cell) return "兩支軍隊不在一起";
            if (b.Troops.Count >= Army.MaxUnits) return "軍隊已經滿十隊";
            Troop t = a.Troops.Find(x => x.Id == troop);
            if (t == null) return "沒有這一隊";
            int here = b.Troops.Sum(x => x.N) + b.Guard;
            b.Supply = (b.Supply * here + a.Supply * t.N) / Math.Max(1, here + t.N);
            a.Troops.Remove(t); b.Troops.Add(t);
            b.Points = Math.Min(a.Points, b.Points);      // 不能靠換隊多走一趟
            return null;
        }

        /* ---- 宣戰與停戰 ---- */

        /// <summary>宣戰，下一季才能動手。兩國有約時要 breach 才打：信用當場掉，所有的約作廢。</summary>
        public string Declare(string by, string on, bool breach = false)
        {
            if (by == on || Of(on).Dead) return "不能對這一國宣戰";
            if (AtWar(by, on)) return "已經在打了";
            string vows = Breaks(by, on);
            if (vows != null && !breach) return $"和{Lords.Name(on)}有約：{vows}";
            if (vows != null) { Shame(by, Stain(by, on)); Nudge(on, by, -40); }
            Nudge(on, by, -20);
            if (Leagued(by, on)) Depart(by);
            Pact p = Tie(by, on);
            p.War = p.Since = Season + 1; p.TruceUntil = 0; p.Vassal = null;
            Array.Clear(p.Signed, 0, p.Signed.Length);
            Recall(by, on);
            Tell($"{Lords.Name(by)}{(vows == null ? "" : "毀約，")}向{Lords.Name(on)}宣戰");
            if (Calls.RemoveAll(c => c.Who == by && c.Foe == on) == 0) Summon(on, by);      // 應盟國之請出兵的，不再牽連別國
            Rouse();
            return null;
        }

        /// <summary>雙方同意之後停戰。站在對方地界的軍隊有三季可以走回來。</summary>
        public void Peace(string a, string b) => Peace(a, b, false);
        /// <summary>hush：一次停好幾場仗，外面另外寫一條消息。</summary>
        private void Peace(string a, string b, bool hush)
        {
            Pact p = Tie(a, b);
            p.War = -1; p.TruceUntil = Season + Armistice;
            Nudge(a, b, 10); Nudge(b, a, 10);
            foreach (Host h in Hosts) if (h.Siege >= 0 && !Hostile(h.Realm, Towns[h.Siege].Realm)) Lift(h);
            foreach (Host h in Hosts) if (h.Realm == a || h.Realm == b) h.Route.Clear();
            foreach (string by in new[] { a, b })
            {
                Hero[] held = Heroes.Where(h => !h.Pledge && h.Holder == by && h.Realm == (by == a ? b : a)).ToArray();
                if (held.Length > 0) Tell($"{Lords.Name(by)}放回了{Lords.Name(by == a ? b : a)}的{string.Join("、", held.Select(h => h.Name))}");
                foreach (Hero h in held) Free(h);
            }
            Calls.RemoveAll(c => !Stands(c));
            string giant = a == Player || b == Player ? null : Feared;
            if (!hush) Tell($"{Lords.Name(a)}和{Lords.Name(b)}停戰" + (giant == null || giant == a || giant == b || Kin(a, giant) || Kin(b, giant) ? "" : $"，聯手對付{Lords.Name(giant)}"));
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

        /// <summary>照 path 走，每一步是第幾季走到的，0 是這一季。冬天、主將的智和疾行、路上剩的零頭都算進去；走不到的是 99。</summary>
        public List<int> Pace(Host h, List<int> path, Func<int, Entry> rule)
        {
            var when = new List<int>(); var rest = new List<int>(path);
            double points = h.Points;
            for (int at = h.Cell, n = 0; rest.Count > 0 && n < 99; n++)
            {
                int steps = Marching.Advance(T, at, rest, points, rule, out double left);
                when.AddRange(Enumerable.Repeat(n, steps));
                if (steps > 0) { at = rest[steps - 1]; rest.RemoveRange(0, steps); }
                points = StepsOf(h, Season + n + 1) + Math.Min(left, 50);
            }
            when.AddRange(Enumerable.Repeat(99, rest.Count));
            return when;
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
            t.Stores = Besieged(t) ? Math.Max(1, t.Stores) : MostStores(t);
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
                return Fill(c, h, e, t);
            }
            return null;
        }

        /// <summary>照現在的樣子填好雙方、援軍和城牆。</summary>
        private Clash Fill(Clash c, Host h, Host e, Town t)
        {
            Side field = SideOf(h), other = t != null ? SideOf(t) : SideOf(e);
            c.Sides = c.Kind == ClashKind.Sally || c.Kind == ClashKind.Last ? new[] { other, field } : new[] { field, other };
            c.Level = c.Kind == ClashKind.Storm ? t.Wall : 0;
            c.Wall = c.Kind == ClashKind.Storm ? Rampart[t.Wall] : 1;
            int at = h.Cell, to = t != null ? CellOf(t.Place) : e.Cell;
            Join(c, field, other, at, to); Join(c, other, field, to, at);
            return c;
        }

        /// <summary>h 現在去打 e（野戰）或 t（kind）的話，雙方會是什麼樣子。只拿來算，不會真的打。</summary>
        internal Clash Try(Host h, Host e) => Fill(new Clash { Kind = ClashKind.Field, Host = h.Id, Foe = e.Id, Cell = e.Cell }, h, e, null);
        internal Clash Try(Host h, Town t, ClashKind kind) => Fill(new Clash { Kind = kind, Host = h.Id, Town = t.Place, Cell = CellOf(t.Place) }, h, null, t);

        /// <summary>離戰場多遠聽得到消息，趕得過來（公里）。</summary>
        public const double Hear = 30;

        /// <summary>找 side 的援軍：附近同一國或盟國的軍隊，和對方（連對方的援軍）真的開打了，也沒被圍在城裡。最多一支，挑戰力最大的。at、to 是雙方站在哪一格。</summary>
        private void Join(Clash c, Side side, Side foe, int at, int to)
        {
            bool Friend(string r) => r == side.Realm || (Bound(r, side.Realm, Treaty.Ally) || Leagued(r, side.Realm)) && (r != Player || c.Has(Player));      // 別國自己的仗，不替玩家作主
            Host best = null; double most = 0;
            foreach (Host h in Hosts)
            {
                if (h.Id == c.Host || h.Id == c.Foe || !Friend(h.Realm) || !Hostile(h.Realm, foe.Realm) || foe.Aid != null && !Hostile(h.Realm, foe.Aid.Realm) || Apart(h.Cell, c.Cell) > Hear || h.Supply <= 0) continue;
                if (Towns.Find(t => CellOf(t.Place) == h.Cell) is Town t && (Besieged(t) || t.Place == c.Town)) continue;      // 盟友的城被圍，人在裡面一樣出不來
                double might = Odds.Might(SideOf(h));
                if (h.Troops.Sum(t => t.N) > 0 && (best == null || might > most || might == most && h.Id < best.Id)) { best = h; most = might; }
            }
            if (best == null) return;
            side.Aid = SideOf(best);
            side.Aid.Late = Math.Min(180, 90 + 3 * Apart(best.Cell, c.Cell));
            // 從敵人那邊看：我方在哪個方向，援軍就在哪個方向，差多少角度決定從哪一邊進場
            double Way(int cell) => M.Atan2(cell / T.W - to / T.W, cell % T.W - to % T.W);
            double turn = best.Cell == to ? 0 : Way(best.Cell) - Way(at);
            while (turn > Math.PI) turn -= 2 * Math.PI;
            while (turn < -Math.PI) turn += 2 * Math.PI;
            side.Aid.From = Math.Abs(turn) < Math.PI / 4 + 1e-9 ? Approach.Same : Math.Abs(turn) > Math.PI * 3 / 4 - 1e-9 ? Approach.Behind : turn > 0 ? Approach.Left : Approach.Right;
        }

        /// <summary>軍功爵讓一國的兵戰力多幾成。</summary>
        private double DrillOf(string realm) => (Of(realm)?.Has(Laws.Ranks) == true ? .03 : 0) + (InUnion(realm) && AtWar(realm, Union.Target) ? Fury : 0);
        public Side SideOf(Host h) => new Side { Realm = h.Realm, Hero = h.Hero, General = h.General, Host = h.Id, Guard = h.Guard, Fit = FitOf(h), Low = Math.Max(0, Thin - h.Supply), Drill = DrillOf(h.Realm), Troops = h.Troops.ToList() };

        /// <summary>城這一方：駐軍在前，守軍在後，最多十隊。駐軍沒有主將就聽郡守的；沒有駐軍，由郡守或裨將帶一小隊親衛。</summary>
        public Side SideOf(Town t)
        {
            Host[] inside = Inside(t).OrderByDescending(h => h.Hero != null).ThenByDescending(h => h.Guard).ToArray();
            Host lead = inside.FirstOrDefault();
            Hero by = lead?.Hero ?? t.Keeper;
            return new Side
            {
                Realm = t.Realm, Town = t.Place, Low = !Besieged(t) ? 0 : t.Stores <= 1 ? 20 : t.Stores * 2 < MostStores(t) ? 10 : 0, Drill = DrillOf(t.Realm), Host = lead?.Id ?? -1, Hero = by, General = by?.Name, Guard = lead?.Guard ?? GuardLeast + GuardMost(by?.Skill[Hero.Valor] ?? Hero.Plain) - GuardFull,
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

        /// <summary>敗退：直接回到最近的己方城，回不去就沒了，主將被 by 抓走。by 是 null 就沒有人在追。</summary>
        internal void Flee(Host h, string by)
        {
            Lift(h);
            h.Route.Clear(); h.Points = 0;
            List<int> path = Home(h);
            if (path == null)
            {
                Tell($"{Lords.Name(h.Realm)}的{h.General ?? Clash.Nameless}沒有退路，全軍覆沒");
                if (by != null) Seize(h.Hero, by, 1);
                Drop(h);
            }
            else if (path.Count > 0) h.Cell = path[path.Count - 1];
        }

        /// <summary>把一場仗的結果帶回地圖。</summary>
        public void Settle(Clash c, Outcome o)
        {
            Pending.Remove(c);
            Side lost = c.Sides[o.Won ? 1 : 0], win = c.Sides[o.Won ? 0 : 1];
            int merit = 30 + Math.Min(100, (int)(lost.Worth / 20));
            for (int s = 0; s < 4; s++)
            {
                if (!(c.Army(s) is Side side)) continue;
                bool won = s % 2 == 0 == o.Won;
                bool care = side.Hero?.Trait == Trait.Care;
                bool burst = !won && o.Fled && c.Stakes(side.Realm) && side.Town >= 0;      // 棄城：從圍城的軍隊裡殺出去，只有一半的人衝得出來
                double back = won ? care ? .5 : .3 : o.Fled ? 0 : care ? .25 : .1;
                for (int i = 0; i < side.Troops.Count; i++)
                {
                    Troop t = side.Troops[i];
                    int up = side.Up(t), left = burst ? o.Left[s][i] / 2 : o.Left[s][i];
                    t.N = left + (int)Math.Floor((up - left) * back + 1e-9) + t.N - up;      // 沒上場的人還在
                }
                if (!o.LeadAlive[s] && side.Hero != null)
                {
                    string died = $"{Lords.Name(side.Realm)}的{(side.Hero == Find(side.Host)?.Hero ? "主將" : "郡守")}{side.General}戰死";
                    if (Epoch.Fictional(side.General)) Tell(died); else Mark(died);
                    Bury(side.Hero);
                }
                else Laurel(side.Hero, (won ? merit : 10) / (s < 2 ? 1 : 2));
                foreach (Host h in Hosts.Where(h => h.Id == side.Host || side.Town >= 0 && h.Realm == side.Realm && h.Cell == CellOf(side.Town)).ToArray())
                {
                    if (h.Id == side.Host)
                    {
                        h.Points = 0;
                        if (o.LeadAlive[s]) h.Guard = Math.Max(2, o.Guard[s] + (int)Math.Floor((h.Guard - o.Guard[s]) * back + 1e-9));
                        else h.Guard = GuardLeast;
                    }
                    h.Troops.RemoveAll(t => t.N <= 0);
                    if (h.Id == side.Host && !o.LeadAlive[s] && h.Troops.Count == 0) Drop(h);
                }
            }
            bool falls = lost.Town >= 0 && c.Kind != ClashKind.Sally;
            if (lost.Aid != null && !o.Fled && o.LeadAlive[o.Won ? 3 : 2]) Seize(lost.Aid.Hero, win.Realm, .15);
            if (!o.Fled && o.LeadAlive[o.Won ? 1 : 0] && !(falls && lost.Hero == Towns[lost.Town].Keeper)) Seize(lost.Hero, win.Realm, .15);
            string where = Atlas.Places[Math.Max(0, c.Town >= 0 ? c.Town : T.Region[c.Cell])].Name;
            Tell($"{Lords.Name(win.Realm)}在{where}{(c.Town >= 0 ? "" : "附近")}打敗{Lords.Name(lost.Realm)}");
            if (win.Realm == Player) Won++; else if (lost.Realm == Player) Lost++;
            if (falls) Capture(Towns[lost.Town], win.Realm, Find(win.Host));
            else if (lost.Town < 0 && Find(lost.Host) is Host beaten)
            {
                // 收兵的和開戰前撤退一樣只退半季的路；潰敗的才一路散回城裡
                Leave(beaten);
            }
            if (lost.Aid != null && Find(lost.Aid.Host) is Host friend && Home(friend) != null) Leave(friend);      // 援軍不在追兵面前，沒有退路就留在原地
            void Leave(Host h) { if (!o.Fled || !(Home(h) is List<int> path) || !Back(h, path)) Flee(h, win.Realm); }
        }

        /// <summary>城換主人。by 是進城的軍隊，沒有就是 null。郡守一半跑不掉。</summary>
        public void Capture(Town t, string realm, Host by)
        {
            string old = t.Realm;
            Host[] inside = Inside(t).ToArray();
            foreach (Host h in Hosts) if (h.Siege == t.Place) { h.Siege = -1; h.Route.Clear(); }
            if (Between(old, realm) is Pact p) p.Since = Season;
            Nudge(old, realm, -10);
            for (int k = 0; k < Kinds; k++) t.Level[k] = Math.Max(0, t.Level[k] - 1);
            Laurel(by?.Hero, 40);
            Seize(t.Keeper, realm, .5);
            Pass(t, realm);
            foreach (Troop x in t.Watch) x.N /= 5;
            t.People -= t.People / 10; t.Mood = Native(t) ? 50 : 30;
            if (by != null) by.Cell = CellOf(t.Place);
            if (Capital(t) && Atlas.Natives[t.Place] == old && !Of(old).Minor) Mark($"{Lords.Name(realm)}攻下{Lords.Name(old)}的都城{t.Name}"); else Tell($"{Lords.Name(realm)}攻下{Lords.Name(old)}的{t.Name}");
            if (old == "zhou" && t.Name == "洛陽") Usurp(realm);
            if (!TownsOf(old).Any())
            {
                Of(old).Dead = true;
                foreach (Host h in inside) Seize(h.Hero, realm, 1);
                foreach (Host h in HostsOf(old).ToArray()) Drop(h);
                Fall(old);
                Sever(old);
                if (old == Lords.Rebels) Tell("叛民平定了"); else Mark($"{Lords.Name(old)}亡國");
                return;
            }
            foreach (Host h in inside) Flee(h, realm);
        }
    }
}
