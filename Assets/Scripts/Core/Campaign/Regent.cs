using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core.Campaign
{
    /// <summary>
    /// 電腦國家。只用玩家也能用的命令，不多給錢、不偷看。
    /// 每次 Step 走一小步：處理一場仗、理一次國政（Regent.Court.cs），或動一支軍隊；中間隨時可以存檔。
    /// </summary>
    public static partial class Regent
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

        /* ---- 軍隊 ---- */

        /// <summary>還有幾成人。</summary>
        private static double Whole(Host h) => h.Troops.Count == 0 ? 0 : h.Troops.Average(t => t.N / (double)t.Full);
        private static bool Weary(Host h) => h.Troops.Count < 4 || Whole(h) < .7;

        private static void Act(World w, Host h, bool minor)
        {
            Side me = w.SideOf(h);
            Town home = w.TownAt(h);
            if (home != null && w.Besieged(home))
            {
                Host ring = w.Hosts.First(e => e.Siege == home.Place);
                if (Odds.Chance(w.Try(ring, home, ClashKind.Sally)) >= .55) w.Sally(home.Place);
                return;
            }
            if (!minor && Gather(w, h)) return;
            // 兩軍對峙時你出我回，會每季照樣重來。來回兩趟就放棄，回城守一年，這一年連別的城被圍也不去
            h.Sway = h.Cell == h.Before && h.Cell != h.Was ? h.Sway + 1 : 0;
            h.Before = h.Was; h.Was = h.Cell;
            if (h.Sway >= 4 && h.Siege < 0)
            {
                h.Sway = 0; h.Aim = -1; h.Hold = w.Season + 8;
                if (home == null) { Retire(w, h); return; }
            }
            bool rest = home != null && w.Season < h.Hold;      // 剛退回來，除非有城被圍，不再出去
            // 身邊的敵軍：打得過就打，打不過就走
            Host[] near = w.Hosts.Where(e => w.Hostile(e.Realm, h.Realm) && w.TownAt(e) == null && World.Close(e.Cell, h.Cell)).OrderByDescending(e => Odds.Chance(w.Try(h, e))).ToArray();
            if (!rest && near.Length > 0 && w.Try(h, near[0]) is Clash go && Odds.Chance(go) >= .6 && Odds.Chance(go.Sides[0], Gang(w, h, near[0].Cell, 60)) >= .5 && w.Attack(h.Id, near[0].Id) == null) return;
            if (near.Length > 0 && Odds.Chance(w.Try(h, near[near.Length - 1])) < .4 && home == null) { Retire(w, h); return; }
            if (h.Siege >= 0)
            {
                Town t = w.Towns[h.Siege];
                double storm = Odds.Chance(w.Try(h, t, ClashKind.Storm));
                bool failing = Lasts(w, h, new List<int>(), t.Stores) < 0, starving = failing && h.Supply + w.Ration(h) < World.Thin;      // 等不到城裡先斷糧；趁還走得回去時決定
                if (storm >= (starving ? .5 : .85)) w.Storm(h.Id);
                else if (failing && Clear(w, h, me)) return;
                else if (starving || 1 - Odds.Chance(w.Try(h, t, ClashKind.Last)) < .45) Retire(w, h);
                return;
            }
            if (home == null && w.Season < h.Hold) { Retire(w, h); return; }      // 還在撤退的路上，走完再說
            if (minor) { if (home == null) Retire(w, h); return; }
            if (home != null && h.Hold > w.Season + 4) return;
            if (Defend(w, h, me, home) || home == null && Clear(w, h, me)) return;
            if (rest || home != null && h.Supply < 60) return;      // 糧還沒補滿，下一季再走
            if (Weary(h) || home != null && w.Of(h.Realm).Gold > 100 && Whole(h) < .95) { h.Aim = -1; if (home == null) Retire(w, h); return; }
            if (Invade(w, h, me)) return;
            bool turned = home == null && h.Aim >= 0;
            h.Aim = -1;
            if (turned) { Retire(w, h); return; }      // 目標沒了才掉頭的，回去也先守幾季
            Town post = Post(w, h);
            if (post != null && post != home) w.March(h.Id, World.CellOf(post.Place));
        }

        /// <summary>和同一個地方的自己人合軍：有一邊打殘了，合起來（殘隊先補滿）又不超過十隊。完整的軍隊不合，少一支就少守一座城。回傳 h 自己是不是沒有了。</summary>
        private static bool Gather(World w, Host h)
        {
            foreach (Host o in w.HostsOf(h.Realm).Where(o => o != h && o.Cell == h.Cell).OrderBy(o => o.Id).ToArray())
            {
                if (!Weary(h) && !Weary(o) || !Fits(h, o)) continue;
                bool stay = h.Siege >= 0 != o.Siege >= 0 ? h.Siege >= 0 : (h.Hero?.Skill[Hero.Lead] ?? 0) != (o.Hero?.Skill[Hero.Lead] ?? 0) ? (h.Hero?.Skill[Hero.Lead] ?? 0) > (o.Hero?.Skill[Hero.Lead] ?? 0) : h.Id < o.Id;
                if (w.Absorb(stay ? o.Id : h.Id, stay ? h.Id : o.Id) != null) continue;
                w.Mend(stay ? h.Id : o.Id);      // 騰出來的位子可以再招兵
                if (!stay && w.Hosts.All(x => x != h)) return true;
            }
            return false;
        }

        /// <summary>兩支軍隊的殘隊都補滿以後，放不放得進一支。</summary>
        private static bool Fits(Host a, Host b) => a.Troops.Concat(b.Troops).GroupBy(t => t.Type).Sum(g => (g.Sum(t => t.N) + g.First().Full - 1) / g.First().Full) <= Army.MaxUnits;

        /// <summary>
        /// 沒事時該待在哪座城。沒滿編的待在原地招兵；滿了就去守邊：挑離敵國近（沒在打仗就看別的大國）、自己也不用走太遠的城，
        /// 沒人駐守就會叛變的城當成近兩百公里。一座城只要一支軍隊守。
        /// </summary>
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
                Town post = w.TownsOf(h.Realm).Where(t => !w.Besieged(t) && !kept.Contains(t)).OrderBy(t => foes.Min(f => Roads[t.Place].Value[f.Place]) + World.Apart(o.Cell, World.CellOf(t.Place)) * .5 - (Restless(w, t) ? 200 : 0)).ThenBy(t => t.Place).FirstOrDefault();
                if (o == h || post == null) return post;
                kept.Add(post);
            }
            return null;
        }

        /// <summary>沒有軍隊駐守就會一路掉到叛變的城。</summary>
        private static bool Restless(World w, Town t) => !(World.Native(t) && World.Capital(t)) && w.Causes(t).Where(c => c.Why != "駐軍").Sum(c => c.Points) < World.Breaking(w.Of(t.Realm));

        /// <summary>每座城到別座城的路程（公里，路上的），不管地界是誰的；太遠的是無限大。用到哪座才算哪座，不要全部擠在同一刻。</summary>
        private static readonly Lazy<double[]>[] Roads = Atlas.Places.Where(p => p.Town).Select(p => new Lazy<double[]>(() =>
        {
            Dictionary<int, double> reach = Marching.Reach(T, World.CellOf(p.Id), 1000, c => Entry.Free);
            return Atlas.Places.Where(q => q.Town).Select(q => reach.TryGetValue(World.CellOf(q.Id), out double d) ? d : double.PositiveInfinity).ToArray();
        })).ToArray();

        /// <summary>自己的城被圍，或有敵軍逼近：去打最近而且打得過的，都打不過就守在城裡。</summary>
        private static bool Defend(World w, Host h, Side me, Town home)
        {
            var foes = new List<(double Far, Host Foe)>();
            foreach (Host e in w.Hosts)
            {
                double d = World.Apart(e.Cell, h.Cell);
                if (d >= 260 || !w.Hostile(e.Realm, h.Realm) || w.TownAt(e) != null) continue;
                if (e.Siege >= 0 && w.Towns[e.Siege].Realm == h.Realm || !(home != null && w.Season < h.Hold) && w.TownsOf(h.Realm).Any(t => World.Apart(World.CellOf(t.Place), e.Cell) <= 60 || t.Level[World.Site] > 0 && w.Harries(e, t))) foes.Add((d, e));
            }
            if (foes.Count == 0) return false;
            foreach ((double _, Host foe) in foes.OrderBy(f => f.Far).ThenBy(f => f.Foe.Id)) if (Odds.Chance(me, Gang(w, h, foe.Cell, 60)) >= .5) return Approach(w, h, foe.Cell) || home != null;
            foreach ((double _, Host foe) in foes.OrderBy(f => f.Far).ThenBy(f => f.Foe.Id)) if (foe.Siege >= 0 && Raid(w, h, me, foe)) return true;
            if (home == null) Retire(w, h);
            return true;
        }

        /// <summary>糧道被截斷，又打得過截的人，就回頭去趕走牠。</summary>
        private static bool Clear(World w, Host h, Side me) => w.Line(h).Cut is Host foe && Odds.Chance(me, Gang(w, h, foe.Cell, 60)) >= .55 && Approach(w, h, foe.Cell);

        /// <summary>打不過正在圍城的敵軍，就繞到背後，在離牠的大軍夠遠的地方站到糧道上，截住了就守著。別的軍隊截住了不用再去，自己快斷糧了也不去。</summary>
        private static bool Raid(World w, Host h, Side me, Host foe)
        {
            (Town from, List<int> road, Host cut) = w.Line(foe);
            if (from == null || cut != null && cut != h || h.Supply + w.Ration(h) < World.Thin) return false;
            bool Safe(int c) => !w.Watched(foe.Realm, c) && Odds.Chance(me, Gang(w, h, c, 60)) >= .5;
            if (cut == h && Safe(h.Cell)) return true;
            Dictionary<int, double> reach = Marching.Reach(T, h.Cell, Math.Min(300, Marching.Season * w.Towns[foe.Siege].Stores), w.RuleFor(h));      // 城撐不到那時候就不用去
            foreach (int c in road.Where(reach.ContainsKey).OrderBy(c => reach[c]).ThenBy(c => c)) if (Safe(c)) return w.March(h.Id, c) == null;
            return false;
        }

        /// <summary>cell 附近的敵軍全部加起來。幾支軍隊聚在一起時，不能只看其中一支打不打得過。</summary>
        private static Side Gang(World w, Host h, int cell, double r) => new Side { Troops = w.Hosts.Where(e => w.Hostile(e.Realm, h.Realm) && w.TownAt(e) == null && World.Apart(e.Cell, cell) <= r).SelectMany(e => w.SideOf(e).Troops).ToList() };

        private static bool Invade(World w, Host h, Side me)
        {
            Func<int, Entry> rule = w.RuleFor(h);
            if (!w.Towns.Any(t => w.Hostile(h.Realm, t.Realm))) return false;
            Dictionary<int, double> reach = Marching.Reach(T, h.Cell, Far * 1.5, rule);      // 已經在路上的，繞點路也走完
            string giant = Threat(w);
            bool Fed(Town t, int cell)      // 走過去再圍到它斷糧，補給撐不撐得住；一到就打得下來的不用等
            {
                int wait = Odds.Chance(me, w.SideOf(t), World.Rampart[t.Wall]) >= .85 ? 1 : w.MostStores(t);
                return Lasts(w, h, Marching.Path(T, h.Cell, cell, rule), wait) >= (h.Aim == t.Place ? 0 : 10);
            }
            (int Cell, double Cost) Edge(Town t)
            {
                (int Cell, double Cost) best = (-1, 1e9);
                foreach (int c in World.ZoneOf(World.CellOf(t.Place))) if (reach.TryGetValue(c, out double d) && (d < best.Cost || d == best.Cost && c < best.Cell)) best = (c, d);
                return best;
            }
            if (w.TownAt(h) != null && Odds.Chance(me, Gang(w, h, h.Cell, 150)) < .5) return false;      // 城外有惹不起的敵軍，先不出門
            var list = new List<(Town Town, int Cell, double Score)>();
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
                list.Add((t, cell, score));
            }
            (Town pick, int to, double _) = list.OrderByDescending(x => x.Score).ThenBy(x => x.Town.Place).FirstOrDefault(x => Fed(x.Town, x.Cell));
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

        /// <summary>退回最近、走得到的自己的城。別的殘軍在哪座城，多走一點也去那裡合軍。</summary>
        private static void Retire(World w, Host h)
        {
            Dictionary<int, double> reach = Marching.Reach(T, h.Cell, 1500, w.RuleFor(h));
            bool Friend(Town t) => w.HostsOf(h.Realm).Any(o => o != h && o.Cell == World.CellOf(t.Place) && (Weary(h) || Weary(o)) && Fits(h, o));
            Town to = w.TownsOf(h.Realm).Where(t => reach.ContainsKey(World.CellOf(t.Place))).OrderBy(t => reach[World.CellOf(t.Place)] - (Friend(t) ? 60 : 0)).ThenBy(t => t.Place).FirstOrDefault();
            if (to != null) w.March(h.Id, World.CellOf(to.Place));
            h.Hold = Math.Max(h.Hold, w.Season + 4);      // 不要一退回來就又跑出去
        }
    }
}
