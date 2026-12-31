using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core.Campaign
{
    /// <summary>
    /// 電腦國家。只用玩家也能用的命令，不多給錢、不偷看。
    /// 每次 Step 走一小步：處理一場仗、理一次國政，或動一支軍隊；中間隨時可以存檔。
    /// </summary>
    public static class Regent
    {
        private static Terrain T => Terrain.Shared;

        /// <summary>走一步。回傳 false 代表輪到玩家、有玩家的仗要打，或這一局結束了。</summary>
        public static bool Step(World w)
        {
            Clash c = w.Next();
            if (c != null)
            {
                Side d = c.Sides[1];
                if (d.Realm != w.Player && d.Host >= 0 && Odds.Chance(c) > .7 && w.Withdraw(c) == null)      // 打不過就先退，退回去先守幾季
                {
                    Host back = w.Hosts.FirstOrDefault(h => h.Id == d.Host);
                    if (back != null) back.Hold = w.Season + 4;
                    return true;
                }
                if (c.Has(w.Player)) return false;
                w.Settle(c, Odds.Roll(c, w.Luck));
                return true;
            }
            if (w.End != Ending.None || w.PlayerTurn) return false;
            if (w.Turn == 0) w.Turn = 1;
            if (w.Turn > w.Realms.Count) { w.EndSeason(); w.Turn = w.Player == "" ? 1 : 0; w.Stage = 0; return true; }
            Realm r = w.Realms[w.Turn - 1];
            if (r.Dead || r.Id == w.Player) { w.Turn++; w.Stage = 0; return true; }
            if (w.Stage == 0) { if (!r.Minor) Court(w, r); w.Stage = 1; return true; }
            Host h = w.HostsOf(r.Id).Where(x => x.Id >= w.Stage).OrderBy(x => x.Id).FirstOrDefault();
            if (h == null) { w.Turn++; w.Stage = 0; return true; }
            w.Stage = h.Id + 1;
            Act(w, h, r.Minor);
            return true;
        }

        /* ---- 國政 ---- */

        private static double Might(World w, string realm) => w.HostsOf(realm).Sum(h => World.Worth(h.Troops, h.Guard)) + w.Income(realm) * .3;
        private static List<string> Wars(World w, string realm) => w.Realms.Where(x => !x.Dead && x.Id != realm && w.AtWar(realm, x.Id)).Select(x => x.Id).ToList();

        /// <summary>realm 願不願意和 foe 停戰：打不過、打了 12 季沒進展、同時和太多國打，或有第三國坐大到八城，得先騰出手來對付它。</summary>
        public static bool WantsPeace(World w, string realm, string foe)
        {
            Pact p = w.Between(realm, foe);
            if (p == null || p.War < 0) return false;
            if (w.Of(realm).Minor || w.Season - p.Since >= 12) return true;
            if (w.Giant(World.Huge) is string giant && giant != realm && giant != foe) return true;
            double mine = Might(w, realm), theirs = Might(w, foe);
            if (mine < theirs * .55) return true;
            List<string> wars = Wars(w, realm).Where(x => !w.Of(x).Minor).ToList();
            return wars.Count > 1 && mine < wars.Sum(x => Might(w, x)) * .7 && theirs >= wars.Max(x => Might(w, x));      // 兩面受敵，先和最強的談
        }

        private static void Court(World w, Realm r)
        {
            List<string> wars = Wars(w, r.Id);
            foreach (string foe in wars) if (WantsPeace(w, r.Id, foe)) w.OfferTruce(r.Id, foe);
            wars = Wars(w, r.Id);
            if (wars.Count == 0 && w.Season >= 2 && w.Luck.Next() < .5) Pounce(w, r.Id);
            Shed(w, r);
            Spend(w, r, Wars(w, r.Id).Count > 0);
        }

        /// <summary>各國的性子：愛不愛打。</summary>
        private static readonly Dictionary<string, double> Bold = new Dictionary<string, double> { ["qin"] = 1.1, ["wei"] = 1.1, ["yan"] = .85, ["han"] = .85 };
        private static double Zeal(string realm) => Bold.TryGetValue(realm, out double z) ? z : 1;

        /// <summary>出兵最遠走幾公里（路上的 100 公里約一季）。再遠的，走到時錢也花光了，家裡還沒人守；只有對付坐大的那國才遠征。</summary>
        private const double Near = 450, Far = 700;
        /// <summary>城最多的那國到了這麼多城，就優先打它。</summary>
        private const int Big = 6;

        /// <summary>挑一國宣戰：值錢、近、守得弱，再偏向坐大的和正在別處打仗的。已經有兩個大國在打的就不湊熱鬧，除非它坐大了。</summary>
        private static void Pounce(World w, string me)
        {
            Host best = w.HostsOf(me).OrderByDescending(h => World.Worth(h.Troops, h.Guard)).FirstOrDefault();
            if (best == null || Weary(best) || World.Worth(best.Troops) < 700) return;
            // 別國的邊界走得到，但不能從中間穿過去
            Dictionary<int, double> reach = Marching.Reach(T, best.Cell, Far, c => w.Passable(me, w.Lord(c)) ? Entry.Free : Entry.Stop);
            var edge = new Dictionary<string, (int Cell, double Cost)>();
            foreach (KeyValuePair<int, double> e in reach)
                if (w.Lord(e.Key) is string lord && lord != me && (!edge.TryGetValue(lord, out var was) || e.Value < was.Cost || e.Value == was.Cost && e.Key < was.Cell)) edge[lord] = (e.Key, e.Value);
            string giant = w.Giant(Big), pick = null; double high = 6;
            foreach (Town t in w.Towns)
            {
                if (t.Realm == me || !edge.TryGetValue(t.Realm, out var from) || w.Between(me, t.Realm) is Pact p && w.Season < p.TruceUntil) continue;
                int at = World.CellOf(t.Place);
                double away = reach.TryGetValue(at, out double straight) ? straight : from.Cost + World.Apart(from.Cell, at) * 1.4, chance = Odds.Chance(World.SideOf(best), w.SideOf(t));
                bool minor = w.Of(t.Realm).Minor, looms = t.Realm == giant;
                if (chance < .6 || away > (looms ? Far : Near)) continue;
                List<string> wars = Wars(w, t.Realm);
                if (!minor && !looms && wars.Count(x => !w.Of(x).Minor) >= 2) continue;
                double score = (minor ? 120 : w.IncomeOf(t)) * chance / (2 + away / 100) * Zeal(me);
                if (!minor)
                {
                    score *= M.Clamp(Might(w, me) / Might(w, t.Realm), .4, 1.6);
                    if (looms) score *= 3;      // 合縱：誰坐大就先打誰
                    if (wars.Count > 0) score *= 1.3;
                }
                if (score > high) { high = score; pick = t.Realm; }
            }
            if (pick != null) w.Declare(me, pick);
        }

        /// <summary>收入加存款付不出這一季的維護費：先遣散最不頂用的，總比欠餉讓全軍逃掉一成好。有城被圍時一個都不放，還要靠他們解圍。</summary>
        private static void Shed(World w, Realm r)
        {
            if (w.TownsOf(r.Id).Any(w.Besieged)) return;
            while (r.Gold + w.Income(r.Id) < w.Upkeep(r.Id))
            {
                (Host h, Troop t) = w.HostsOf(r.Id).SelectMany(h => h.Troops.Select(t => (h, t)))
                    .OrderBy(x => Odds.Might(new Side { Troops = new List<Troop> { x.t } }) / w.KeepOf(r.Id, x.t)).ThenBy(x => x.t.Id).FirstOrDefault();
                if (h == null || w.Dismiss(h.Id, t.Id) != null) return;
            }
        }

        private static void Spend(World w, Realm r, bool war)
        {
            Town[] towns = w.TownsOf(r.Id).Where(t => !w.Besieged(t)).ToArray();
            if (towns.Length == 0 || r.Broke) return;
            Town seat = towns.OrderByDescending(t => t.Camp).ThenByDescending(w.IncomeOf).First();
            Host[] hosts = w.HostsOf(r.Id).ToArray();
            int income = w.Income(r.Id);
            if (hosts.Length == 0 || hosts.Length < w.MostHosts(r.Id) && hosts.All(h => h.Troops.Count >= 9) && w.Upkeep(r.Id) < income * .6) w.Raise(seat.Place);
            if (!war) Improve(w, r, towns, seat);
            double most = income * (war ? .95 : .75);
            foreach (Town t in towns.OrderByDescending(t => w.Inside(t).Any(h => h.Troops.Count < Army.MaxUnits)).ThenByDescending(t => t == seat))
            {
                if (!w.Inside(t).Any() && t != seat) continue;
                for (int i = 0; i < 4; i++)
                {
                    IEnumerable<Troop> here = w.Inside(t).Where(h => h.Troops.Count < Army.MaxUnits).SelectMany(h => h.Troops).Concat(t.Coming);
                    string type = Want(w, t, here.GroupBy(x => x.Type).ToDictionary(g => g.Key, g => g.Count()), r.Gold);
                    if (type == null || w.Upkeep(r.Id) + w.KeepOf(r.Id, new Troop { Type = type, N = Army.UnitSize(type) }) > most || w.Hire(t.Place, type) != null) break;
                }
            }
            if (war) Improve(w, r, towns, seat);
        }

        /// <summary>照預設的完整編制，補還缺的兵種裡最貴的；都不缺就招戟兵和弩兵。</summary>
        private static string Want(World w, Town t, Dictionary<string, int> have, int gold)
        {
            bool Can(string type) => w.Trains(t, type) == null && w.HireCost(t.Realm, type) <= gold;
            foreach (KeyValuePair<string, int> e in Army.AutoPicks(t.Realm, 1500).OrderByDescending(e => Army.CostOf(e.Key)).ThenBy(e => e.Key, StringComparer.Ordinal))
                if (Army.Count(have, e.Key) < e.Value && Can(e.Key)) return e.Key;
            return Army.Count(have, "nu") * 2 < Army.Count(have, "ji") && Can("nu") ? "nu" : Can("ji") ? "ji" : null;
        }

        /// <summary>蓋東西：先農田，錢多了才蓋城牆和兵營。</summary>
        private static void Improve(World w, Realm r, Town[] towns, Town seat)
        {
            int keep = 150;
            foreach (Town t in towns.OrderBy(t => t.Farm).ThenByDescending(w.IncomeOf))
                if (t.Farm < 3 && t.Building == 0 && r.Gold >= World.CostOf(World.Farm, t.Farm).Gold + keep) { w.Build(t.Place, World.Farm); if (t.Farm > 0) break; }
            foreach (Town t in towns.OrderByDescending(w.IncomeOf))
                if (t.Wall < 3 && t.Building == 0 && r.Gold >= World.CostOf(World.Wall, t.Wall).Gold + 500) { w.Build(t.Place, World.Wall); break; }
            if (seat.Camp < 3 && r.Gold >= 1300) w.Build(seat.Place, World.Camp);
        }

        /* ---- 軍隊 ---- */

        /// <summary>還有幾成人。</summary>
        private static double Whole(Host h) => h.Troops.Count == 0 ? 0 : h.Troops.Average(t => t.N / (double)t.Full);
        private static bool Weary(Host h) => h.Troops.Count < 4 || Whole(h) < .7;

        private static void Act(World w, Host h, bool minor)
        {
            Side me = World.SideOf(h);
            Town home = w.TownAt(h);
            if (home != null && w.Besieged(home))
            {
                Host ring = w.Hosts.First(e => e.Siege == home.Place);
                if (Odds.Chance(w.SideOf(home), World.SideOf(ring)) >= .55) w.Sally(home.Place);
                return;
            }
            // 兩軍對峙時你出我回，會每季照樣重來。來回兩趟就放棄，回城守一年
            h.Sway = h.Cell == h.Before && h.Cell != h.Was ? h.Sway + 1 : 0;
            h.Before = h.Was; h.Was = h.Cell;
            if (h.Sway >= 4 && h.Siege < 0)
            {
                h.Sway = 0; h.Aim = -1; h.Hold = w.Season + 4;
                if (home == null) { Retire(w, h); return; }
            }
            bool rest = home != null && w.Season < h.Hold;      // 剛退回來，除非有城被圍，不再出去
            // 身邊的敵軍：打得過就打，打不過就走
            Host[] near = w.Hosts.Where(e => w.Hostile(e.Realm, h.Realm) && w.TownAt(e) == null && World.Close(e.Cell, h.Cell)).OrderByDescending(e => Odds.Chance(me, World.SideOf(e))).ToArray();
            if (!rest && near.Length > 0 && Odds.Chance(me, World.SideOf(near[0])) >= .6 && Odds.Chance(me, Gang(w, h, near[0].Cell, 60)) >= .5 && w.Attack(h.Id, near[0].Id) == null) return;
            if (near.Length > 0 && Odds.Chance(me, World.SideOf(near[near.Length - 1])) < .4 && home == null) { Retire(w, h); return; }
            if (h.Siege >= 0)
            {
                Side wall = w.SideOf(w.Towns[h.Siege]);
                if (Odds.Chance(me, wall, World.Rampart[w.Towns[h.Siege].Wall]) >= .85) w.Storm(h.Id);
                else if (Odds.Chance(me, wall) < .45) Retire(w, h);
                return;
            }
            if (home == null && w.Season < h.Hold) { Retire(w, h); return; }      // 還在撤退的路上，走完再說
            if (minor) { if (home == null) Retire(w, h); return; }
            if (Defend(w, h, me, home)) return;
            if (rest) return;
            if (Weary(h) || home != null && w.Of(h.Realm).Gold > 100 && Whole(h) < .95) { h.Aim = -1; if (home == null) Retire(w, h); return; }
            if (Invade(w, h, me)) return;
            bool turned = home == null && h.Aim >= 0;
            h.Aim = -1;
            if (turned) { Retire(w, h); return; }      // 目標沒了才掉頭的，回去也先守幾季
            Town post = Post(w, h);
            if (post != null && post != home) w.March(h.Id, World.CellOf(post.Place));
        }

        /// <summary>沒事時該待在哪座城。沒滿編的待在原地招兵；滿了就去守邊：挑離敵國近（沒在打仗就看別的大國）、自己也不用走太遠的城，一座城只要一支軍隊守。</summary>
        private static Town Post(World w, Host h)
        {
            Town Stays(Host o) => o.Troops.Count < Army.MaxUnits ? w.TownAt(o) : null;
            if (Stays(h) is Town here) return here;
            List<string> wars = Wars(w, h.Realm);
            Town[] foes = w.Towns.Where(t => t.Realm != h.Realm && (wars.Count > 0 ? wars.Contains(t.Realm) : !w.Of(t.Realm).Minor)).ToArray();
            if (foes.Length == 0) return null;
            Host[] idle = w.HostsOf(h.Realm).Where(o => o == h || o.Aim < 0).OrderBy(o => o.Id).ToArray();
            var kept = new HashSet<Town>(idle.Where(o => o != h).Select(Stays).Where(t => t != null));
            foreach (Host o in idle.Where(o => o == h || Stays(o) == null))      // 照編號各認一座，不要搶同一座
            {
                Town post = w.TownsOf(h.Realm).Where(t => !w.Besieged(t) && !kept.Contains(t)).OrderBy(t => foes.Min(f => Roads[t.Place].Value[f.Place]) + World.Apart(o.Cell, World.CellOf(t.Place)) * .5).ThenBy(t => t.Place).FirstOrDefault();
                if (o == h || post == null) return post;
                kept.Add(post);
            }
            return null;
        }

        /// <summary>每座城到別座城的路程（公里，路上的），不管地界是誰的；太遠的是無限大。用到哪座才算哪座，不要全部擠在同一刻。</summary>
        private static readonly Lazy<double[]>[] Roads = Atlas.Places.Where(p => p.Town).Select(p => new Lazy<double[]>(() =>
        {
            Dictionary<int, double> reach = Marching.Reach(T, World.CellOf(p.Id), 1000, c => Entry.Free);
            return Atlas.Places.Where(q => q.Town).Select(q => reach.TryGetValue(World.CellOf(q.Id), out double d) ? d : double.PositiveInfinity).ToArray();
        })).ToArray();

        /// <summary>自己的城被圍，或有敵軍逼近：能救就去救，打不過就守在城裡。</summary>
        private static bool Defend(World w, Host h, Side me, Town home)
        {
            Host foe = null; double close = 260;
            foreach (Host e in w.Hosts)
            {
                if (!w.Hostile(e.Realm, h.Realm) || w.TownAt(e) != null) continue;
                bool threat = e.Siege >= 0 && w.Towns[e.Siege].Realm == h.Realm || !(home != null && w.Season < h.Hold) && w.TownsOf(h.Realm).Any(t => World.Apart(World.CellOf(t.Place), e.Cell) <= 60);
                double d = World.Apart(e.Cell, h.Cell);
                if (threat && d < close) { close = d; foe = e; }
            }
            if (foe == null) return false;
            if (Odds.Chance(me, Gang(w, h, foe.Cell, 60)) >= .5) return Approach(w, h, foe.Cell) || home != null;
            if (home == null) Retire(w, h);
            return true;
        }

        /// <summary>cell 附近的敵軍全部加起來。幾支軍隊聚在一起時，不能只看其中一支打不打得過。</summary>
        private static Side Gang(World w, Host h, int cell, double r) => new Side { Troops = w.Hosts.Where(e => w.Hostile(e.Realm, h.Realm) && w.TownAt(e) == null && World.Apart(e.Cell, cell) <= r).SelectMany(e => World.SideOf(e).Troops).ToList() };

        private static bool Invade(World w, Host h, Side me)
        {
            Func<int, Entry> rule = w.RuleFor(h);
            if (!w.Towns.Any(t => w.Hostile(h.Realm, t.Realm))) return false;
            Dictionary<int, double> reach = Marching.Reach(T, h.Cell, Far * 1.5, rule);      // 已經在路上的，繞點路也走完
            string giant = w.Giant(Big);
            (int Cell, double Cost) Edge(Town t)
            {
                (int Cell, double Cost) best = (-1, 1e9);
                foreach (int c in World.ZoneOf(World.CellOf(t.Place))) if (reach.TryGetValue(c, out double d) && (d < best.Cost || d == best.Cost && c < best.Cell)) best = (c, d);
                return best;
            }
            if (w.TownAt(h) != null && Odds.Chance(me, Gang(w, h, h.Cell, 150)) < .5) return false;      // 城外有惹不起的敵軍，先不出門
            Town pick = null; int to = -1; double high = 0;
            foreach (Town t in w.Towns)
            {
                if (!w.Hostile(h.Realm, t.Realm)) continue;
                double chance = Odds.Chance(me, w.SideOf(t));
                bool set = h.Aim == t.Place;
                if (chance < (set ? .5 : .6)) continue;
                if (Odds.Chance(me, Gang(w, h, World.CellOf(t.Place), 200)) < .5) continue;
                (int cell, double cost) = Edge(t);
                if (cell < 0 || cost > (t.Realm == giant ? Far : Near) && !set) continue;
                double score = (w.IncomeOf(t) + 40) * chance / (2 + cost / 100) * (set ? 1.6 : 1);
                if (score > high) { high = score; pick = t; to = cell; }
            }
            if (pick == null) return false;
            h.Aim = pick.Place;
            if (World.Close(World.CellOf(pick.Place), h.Cell)) { w.Besiege(h.Id, pick.Place); return true; }
            if (w.March(h.Id, to) != null) return false;
            if (h.Points > 0 && World.Close(World.CellOf(pick.Place), h.Cell)) w.Besiege(h.Id, pick.Place);
            return true;
        }

        /// <summary>走到打得到 cell 的地方。</summary>
        private static bool Approach(World w, Host h, int cell)
        {
            if (World.Close(cell, h.Cell)) return true;
            Dictionary<int, double> reach = Marching.Reach(T, h.Cell, 600, w.RuleFor(h));
            int best = -1;
            foreach (int c in World.ZoneOf(cell)) if (reach.ContainsKey(c) && (best < 0 || reach[c] < reach[best] || reach[c] == reach[best] && c < best)) best = c;
            return best >= 0 && w.March(h.Id, best) == null;
        }

        /// <summary>退回最近、走得到的自己的城。</summary>
        private static void Retire(World w, Host h)
        {
            Dictionary<int, double> reach = Marching.Reach(T, h.Cell, 1500, w.RuleFor(h));
            Town to = w.TownsOf(h.Realm).Where(t => reach.ContainsKey(World.CellOf(t.Place))).OrderBy(t => reach[World.CellOf(t.Place)]).ThenBy(t => t.Place).FirstOrDefault();
            if (to != null) w.March(h.Id, World.CellOf(to.Place));
            h.Hold = w.Season + 4;      // 不要一退回來就又跑出去
        }
    }
}
