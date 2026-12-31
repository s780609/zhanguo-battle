using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core.Campaign
{
    /// <summary>電腦國家的國政：宣戰與求和、定稅、招兵、蓋東西。</summary>
    public static partial class Regent
    {
        /* ---- 和戰 ---- */

        internal static double Might(World w, string realm) => w.HostsOf(realm).Sum(h => World.Worth(h.Troops, h.Guard)) + w.Income(realm) * .3;
        /// <summary>me 打 foe 的這一邊有多少兵：自己人也在打它的都算，各打各的算一半。</summary>
        private static double Front(World w, string me, string foe) => Might(w, me) + w.Great.Where(o => o != me && o != foe && w.AtWar(o, foe) && !w.AtWar(o, me)).Sum(o => Might(w, o) * (w.Kin(o, me) ? 1 : .5));
        private static List<string> Wars(World w, string realm) => w.Realms.Where(x => !x.Dead && x.Id != realm && w.AtWar(realm, x.Id)).Select(x => x.Id).ToList();

        /// <summary>realm 願不願意和 foe 停戰：打不過、打了 12 季沒進展、同時和太多國打，或有第三國獨大，得先騰出手來對付它。</summary>
        public static bool WantsPeace(World w, string realm, string foe)
        {
            Pact p = w.Between(realm, foe);
            if (p == null || p.War < 0) return false;
            if (w.Of(realm).Minor || w.Season - p.Since >= 12) return true;
            if (Wary(w, realm) && w.Feared != foe && !w.Of(foe).Minor) return true;
            double mine = Might(w, realm), theirs = Might(w, foe);
            if (Front(w, realm, foe) < Front(w, foe, realm) * .55) return true;
            if (w.InUnion(realm) && w.Union.Target == foe) return false;
            List<string> wars = Wars(w, realm).Where(x => !w.Of(x).Minor).ToList();
            return wars.Count > 1 && mine < wars.Sum(x => Might(w, x)) * .7 && theirs >= wars.Max(x => Might(w, x));      // 兩面受敵，先和最強的談
        }

        /// <summary>現在去打 foe，一開戰就得求和。合縱的國家會跟進，所以算大家加起來的。</summary>
        private static bool Vain(World w, string me, string foe) => Math.Max(Front(w, me, foe), w.InUnion(me) && w.Union.Target == foe ? w.Union.Members.Sum(m => Might(w, m)) : 0) < Front(w, foe, me) * .55;
        /// <summary>有別國獨大，而且自己沒有跟它站在一起：先不要和其他大國打。</summary>
        private static bool Wary(World w, string realm) => w.Feared != null && w.Feared != realm && !w.Kin(realm, w.Feared);

        private static void Court(World w, Realm r)
        {
            Parley(w, r);
            if (Wars(w, r.Id).Count == 0 && w.Season >= 2 && w.Luck.Next() < .5) Pounce(w, r);
            bool war = Wars(w, r.Id).Count > 0;
            Council(w, r);
            Embassy(w, r);
            Levy(w, r, war);
            Shed(w, r);
            Spend(w, r, war);
        }

        /// <summary>各國的性子：愛不愛打。</summary>
        private static readonly Dictionary<string, double> Bold = new Dictionary<string, double> { ["qin"] = 1.1, ["wei"] = 1.1, ["yan"] = .85, ["han"] = .85 };
        private static double Zeal(string realm) => Bold.TryGetValue(realm, out double z) ? z : 1;

        /// <summary>出兵最遠走幾公里（路上的 100 公里約一季）。再遠的，走到時錢也花光了，家裡還沒人守；只有對付坐大的那國才遠征。</summary>
        private const double Near = 450, Far = 700;
        /// <summary>城最多的那國到了這麼多城，就優先打它。</summary>
        private const int Big = 6;

        /// <summary>最該先對付的那一國：合縱的對象、一國獨大的，再來是城最多的。</summary>
        private static string Threat(World w) => w.Union?.Target ?? w.Feared ?? w.Giant(Big);

        /// <summary>
        /// 挑一國宣戰：值錢、近、守得弱，再偏向坐大的和正在別處打仗的。已經有兩個大國在打的就不湊熱鬧，除非它坐大了。
        /// 有約在身的，守滿期限以後先解除，等能打了再打，絕不背約。
        /// </summary>
        private static void Pounce(World w, Realm r)
        {
            string me = r.Id;
            if (r.Prey != null && w.Season < w.Between(me, r.Prey)?.TruceUntil) return;      // 已經盯上一國了，等到能打的時候
            Host best = w.HostsOf(me).OrderByDescending(h => World.Worth(h.Troops, h.Guard)).FirstOrDefault();
            if (best == null || Weary(best) || World.Worth(best.Troops) < 700) return;
            // 別國的邊界走得到，但不能從中間穿過去
            Func<int, bool> open = w.Open(me);
            Dictionary<int, double> reach = Marching.Reach(T, best.Cell, Far, c => open(c) ? Entry.Free : Entry.Stop);
            var edge = new Dictionary<string, (int Cell, double Cost)>();
            foreach (KeyValuePair<int, double> e in reach)
                if (w.Lord(e.Key) is string lord && lord != me && (!edge.TryGetValue(lord, out var was) || e.Value < was.Cost || e.Value == was.Cost && e.Key < was.Cell)) edge[lord] = (e.Key, e.Value);
            string giant = Threat(w), pick = null; double high = 6;
            bool top = w.Feared == me || w.Season >= 48 && w.Lead().Who == me;
            foreach (Town t in w.Towns)
            {
                if (t.Realm == me || !edge.TryGetValue(t.Realm, out var from)) continue;
                Pact p = w.Between(me, t.Realm);
                bool bound = p != null && p.Signed.Any(s => s);
                if (w.Kin(me, t.Realm) || p != null && w.Season < p.TruceUntil || bound && w.Season - p.Made < Keeps) continue;
                if (t.Realm == "zhou" && w.Son == null && !top) continue;      // 滅周會讓天下都不服，還沒有稱雄的本錢就不要碰
                int at = World.CellOf(t.Place);
                double away = reach.TryGetValue(at, out double straight) ? straight : from.Cost + World.Apart(from.Cell, at) * 1.4, chance = Odds.Chance(w.SideOf(best), w.SideOf(t));
                bool minor = w.Of(t.Realm).Minor, looms = t.Realm == giant;
                if (!looms && (w.InUnion(me) || Wary(w, me) && !minor)) continue;      // 有共同的強敵，不去惹別的大國；合縱了就專心對付它
                if (chance < .6 || away > (looms ? Far : Near) || Vain(w, me, t.Realm)) continue;
                List<string> wars = Wars(w, t.Realm);
                if (!minor && !looms && wars.Count(x => !w.Of(x).Minor) >= 2) continue;
                double score = (minor ? 120 : w.IncomeOf(t)) * chance / (2 + away / 100) * Zeal(me);
                if (!minor)
                {
                    score *= M.Clamp(Might(w, me) / Might(w, t.Realm), .4, 1.6);
                    if (looms) score *= 3;      // 合縱：誰坐大就先打誰
                    if (wars.Count > 0) score *= 1.3;
                    if (t.Realm == r.Prey) score *= 1.5;
                    if (bound) score *= .6;
                }
                if (score > high) { high = score; pick = t.Realm; }
            }
            if (pick == null) return;
            r.Prey = null;
            if (w.Breaks(me, pick) == null) { w.Declare(me, pick); return; }
            for (int t = 0; t < World.Treaties.Length; t++) w.Revoke(me, pick, (Treaty)t);
            r.Prey = pick;
        }

        /* ---- 錢糧 ---- */

        /// <summary>理財時反覆要用的數字，理一次國政算一次。</summary>
        private sealed class Books
        {
            public int Income, Upkeep, Smith, Stable;
            /// <summary>車騎的維護費；一份糧值幾金：不夠吃就得花錢買，吃不完只能賣掉。</summary>
            public double Horse, Grain;
            /// <summary>倉庫裝不下、之後又要花錢買回來的糧。</summary>
            public double Spill;
            public bool War;
            /// <summary>每座城離敵國多近：1 是前線，0 是內地。</summary>
            public Dictionary<Town, double> Danger = new Dictionary<Town, double>();
        }

        private static Books Read(World w, Realm r, bool war)
        {
            Town[] towns = w.TownsOf(r.Id).ToArray();
            var b = new Books { Income = Earns(w, r), Upkeep = w.Upkeep(r.Id), War = war, Smith = towns.Max(t => t.Level[World.Smith]), Stable = towns.Max(t => t.Level[World.Stable]) };
            b.Horse = w.HostsOf(r.Id).SelectMany(h => h.Troops).Where(t => Units.Types[t.Type].Cav).Sum(t => w.KeepOf(r.Id, t));
            double crop = Crops(w, r), eat = w.EatOf(r.Id) * 4.0;
            (double dear, double cheap) = World.Grains(r);
            b.Grain = crop < eat ? dear : crop < eat * 1.25 ? 1 : cheap;
            b.Spill = Math.Min(crop, eat * .75) - w.Barn(r.Id);
            List<string> wars = Wars(w, r.Id);
            Town[] foes = w.Towns.Where(t => t.Realm != r.Id && (wars.Contains(t.Realm) || !w.Of(t.Realm).Minor)).ToArray();
            foreach (Town t in towns)
            {
                double near = foes.Length == 0 ? 1e9 : foes.Min(f => Roads[t.Place].Value[f.Place] * (wars.Contains(f.Realm) ? 1 : 1.6));
                b.Danger[t] = M.Clamp(1.25 - near / 400, 0, 1);
            }
            return b;
        }

        /// <summary>城的收入，加上互市和貢金。</summary>
        private static int Earns(World w, Realm r) => w.Income(r.Id) + w.Dealings(r.Id).Sum(d => d.Gold);
        /// <summary>平常一年收多少糧，不管這一刻有沒有被圍、被騷擾。</summary>
        private static double Crops(World w, Realm r) => w.TownsOf(r.Id).Sum(t => t.People / 25.0 * (1 + .25 * t.Farm) + (World.SiteOf(t) == Yield.Grain ? 60 * t.Level[World.Site] : 0)) * (r.Has(Laws.Till) ? 1.2 : 1);

        /// <summary>這一季要花多少金買糧。</summary>
        private static int Bread(World w, Realm r) => (int)Math.Ceiling(World.Grains(r).Buy * Math.Max(0, w.EatOf(r.Id) - r.Grain - (w.Season % 4 == World.Autumn ? w.TownsOf(r.Id).Sum(w.CropOf) : 0)));
        /// <summary>照平常的收成，養現在的兵平均一季還要花多少金買糧。</summary>
        private static double Short(World w, Realm r) => Math.Max(0, w.EatOf(r.Id) - Crops(w, r) / 4) * World.Grains(r).Buy;

        /// <summary>定稅：有城快叛變就減，快付不出錢、民心又還撐得住就加。</summary>
        private static void Levy(World w, Realm r, bool war)
        {
            int[] mood = new int[World.Taxes.Length];
            for (int tax = 0; tax < mood.Length; tax++)
            {
                w.SetTax(r.Id, tax);
                mood[tax] = w.TownsOf(r.Id).Where(t => !World.Native(t) || !World.Capital(t)).Select(t => Math.Max(w.Goal(t), t.Mood - 12)).DefaultIfEmpty(100).Min();
            }
            w.SetTax(r.Id, 1);
            bool poor = r.Gold + 2 * Earns(w, r) < 2 * w.Upkeep(r.Id) + 2 * Bread(w, r) + (war ? 200 : 0);
            w.SetTax(r.Id, mood[1] < World.Breaking(r) + 4 ? 0 : poor && mood[2] >= World.Unrest ? 2 : 1);
        }

        /// <summary>收入加存款付不出這一季的維護費和軍糧：先遣散最不頂用的，總比讓全軍逃掉一成好。有城被圍時一個都不放，還要靠他們解圍。</summary>
        private static void Shed(World w, Realm r)
        {
            if (w.TownsOf(r.Id).Any(w.Besieged)) return;
            while (r.Gold + Earns(w, r) < w.Upkeep(r.Id) + Bread(w, r))
            {
                (Host h, Troop t) = w.HostsOf(r.Id).SelectMany(h => h.Troops.Select(t => (h, t)))
                    .OrderBy(x => Odds.Might(new Side { Troops = new List<Troop> { x.t } }) / (w.KeepOf(r.Id, x.t) + 8)).ThenBy(x => x.t.Id).FirstOrDefault();
                if (h == null || w.Dismiss(h.Id, t.Id) != null) return;
            }
        }

        private static void Spend(World w, Realm r, bool war)
        {
            Town[] towns = w.TownsOf(r.Id).Where(t => !w.Besieged(t)).ToArray();
            if (towns.Length == 0 || r.Broke) return;
            Town seat = towns.OrderByDescending(t => t.Camp).ThenByDescending(w.IncomeOf).First();
            Host[] hosts = w.HostsOf(r.Id).ToArray();
            Books b = Read(w, r, war);
            double most = b.Income * (war ? .95 : .65) + Math.Max(0, r.Gold - 800) / 12.0;      // 存款多就多養一點，分三年花
            if (hosts.Length == 0 || hosts.Length < w.MostHosts(r.Id) && hosts.All(h => h.Troops.Count >= 9) && b.Upkeep + Short(w, r) < most - 100) w.Raise(seat.Place);
            int purse = r.Gold > Rich ? 2400 : 1500;
            foreach (Host h in hosts) if (purse > 1500 && h.Troops.Count >= Army.MaxUnits && w.TownAt(h) is Town at && !w.Besieged(at)) Better(w, r, h, at, purse);
            Improve(w, r, towns, b, 150, war ? Quick : Worthy);      // 太平時先蓋東西再招兵；打仗時只有回本快的先蓋
            foreach (Town t in towns.OrderByDescending(t => w.Inside(t).Any(h => h.Troops.Count < Army.MaxUnits)).ThenByDescending(t => t == seat))
            {
                if (!w.Inside(t).Any() && t != seat) continue;
                for (int i = 0; i < 4; i++)
                {
                    IEnumerable<Troop> here = w.Inside(t).Where(h => h.Troops.Count < Army.MaxUnits).SelectMany(h => h.Troops).Concat(t.Coming);
                    string type = Want(w, t, here.GroupBy(x => x.Type).ToDictionary(g => g.Key, g => g.Count()), r.Gold, purse);
                    if (type == null || w.Upkeep(r.Id) + Short(w, r) + w.KeepOf(r.Id, new Troop { Type = type, N = Army.UnitSize(type) }) > most || w.Hire(t.Place, type) != null) break;
                }
            }
            if (war) Improve(w, r, towns, b, 300, Worthy);
        }

        /// <summary>存了這麼多錢就換好一點的兵。</summary>
        private const int Rich = 1500;

        /// <summary>軍隊滿了、錢還很多：把 h 裡多出來最便宜的一隊，換成 at 城招得到、編制裡還缺的最貴的一隊。一季一隊。</summary>
        private static void Better(World w, Realm r, Host h, Town at, int purse)
        {
            Dictionary<string, int> want = Army.AutoPicks(r.Id, purse), have = h.Troops.GroupBy(t => t.Type).ToDictionary(g => g.Key, g => g.Count());
            Troop old = h.Troops.Where(t => have[t.Type] > Army.Count(want, t.Type)).OrderBy(t => Army.CostOf(t.Type)).ThenBy(t => t.Id).FirstOrDefault();
            string type = want.Where(e => Army.Count(have, e.Key) < e.Value && w.Trains(at, e.Key) == null).OrderByDescending(e => Army.CostOf(e.Key)).ThenBy(e => e.Key, StringComparer.Ordinal).Select(e => e.Key).FirstOrDefault();
            if (old == null || type == null || Army.CostOf(type) <= Army.CostOf(old.Type) || at.Hired > at.Camp || at.People < World.Stay + Army.UnitSize(type)) return;
            w.Dismiss(h.Id, old.Id); w.Hire(at.Place, type);
        }

        /// <summary>照 purse 那麼多錢的完整編制，補還缺的兵種裡最貴的；都不缺就招戟兵和弩兵。</summary>
        private static string Want(World w, Town t, Dictionary<string, int> have, int gold, int purse)
        {
            bool Can(string type) => w.Trains(t, type) == null && w.HireCost(t.Realm, type) <= gold;
            foreach (KeyValuePair<string, int> e in Army.AutoPicks(t.Realm, purse).OrderByDescending(e => Army.CostOf(e.Key)).ThenBy(e => e.Key, StringComparer.Ordinal))
                if (Army.Count(have, e.Key) < e.Value && Can(e.Key)) return e.Key;
            return Army.Count(have, "nu") * 2 < Army.Count(have, "ji") && Can("nu") ? "nu" : Can("ji") ? "ji" : null;
        }

        /* ---- 蓋東西 ---- */

        /// <summary>一季賺的除以花費。低於 Worthy 回本太慢，不蓋；高於 Quick 的十季左右就回本，打仗時也先蓋。</summary>
        private const double Worthy = .018, Quick = .1;

        /// <summary>每座城的每一種建設、和最值得的那條法令，都估一季值多少金，除以花費，從最划算的開始做，低於 least 的不做，手上至少留 keep 金。最划算的暫時買不起就先存錢，不拿去買差很多的。</summary>
        private static void Improve(World w, Realm r, Town[] towns, Books b, int keep, double least)
        {
            foreach (Town t in towns)      // 重複的冶鐵坊、馬廄佔著格子沒有用，拆掉
                foreach (int k in new[] { World.Smith, World.Stable })
                    if (w.Filled(t) >= World.Slots(t) && t.Level[k] > 0 && towns.Any(o => o != t && (o.Level[k] > t.Level[k] || o.Level[k] == t.Level[k] && o.Place < t.Place))) w.Raze(t.Place, k);
            var all = towns.Where(t => t.Building == 0 && t.Queue.Count == 0).SelectMany(t => Works.All.Where(k => w.Bars(t, k.Kind) == null).Select(k => (Town: t, k.Kind, w.PriceOf(t, k.Kind).Gold)))
                .Select(x => (x.Town, x.Kind, x.Gold, Score: Gain(w, x.Town, x.Kind, b) / x.Gold)).ToList();
            (Law law, double gain) = Reform(w, r, b);
            if (law != null) all.Add((null, law.Id, w.LawCost(r.Id), gain / w.LawCost(r.Id)));
            all = all.OrderByDescending(x => x.Score).ThenBy(x => x.Town?.Place ?? -1).ToList();
            double floor = least; bool smith = false, stable = false;
            foreach ((Town t, int kind, int gold, double score) in all)
            {
                if (score < floor) break;
                if (t != null && (t.Building != 0 || kind == World.Smith && smith || kind == World.Stable && stable)) continue;
                if (r.Gold - gold < keep) { floor = Math.Max(floor, score * .7); continue; }
                if (t == null) { w.Enact(r.Id, kind); continue; }
                w.Build(t.Place, kind);
                smith |= kind == World.Smith; stable |= kind == World.Stable;
            }
        }

        /// <summary>把 kind 再蓋一級，一季大概值多少金。守城和民心也折成金來比。</summary>
        private static double Gain(World w, Town t, int kind, Books b)
        {
            int next = t.Level[kind] + 1;
            double people = t.People, rate = .7 + t.Mood / 200.0, danger = b.Danger[t];
            switch (kind)
            {
                case World.Farm:
                    double most = w.MostPeople(t), room = World.Acres(w.Of(t.Realm)), more = .3 * people * people * room / (most * (most + room)) * t.Mood / 60;      // 每年多長幾戶
                    return more * 3 / 16 * rate + people / 100 / 4 * b.Grain;
                case World.Market: return (people / 90 + w.Routes(t) * 6) * rate;
                case World.Smith: return next > b.Smith ? b.Upkeep * .065 * (World.SiteOf(t) == Yield.Iron ? 1.15 : 1) : 0;
                case World.Stable: return next > b.Stable ? b.Horse * .13 : 0;
                case World.Office:
                    int goal = w.Goal(t);
                    return people / 16 * (.04 + w.Graft(t.Realm) / 300.0) + (goal < World.Unrest ? people / 16 * .25 + (goal < World.Breaking(w.Of(t.Realm)) ? 40 : 10) : 0);
                case World.Wall: return danger * (b.War ? 1 : .5) * (8 + w.IncomeOf(t) * .1);
                case World.Granary: return (b.Spill > 0 ? Math.Min(150, b.Spill) * .37 : 0) + danger * (b.War ? 6 : 3);
                case World.Camp: return danger * (b.War ? 16 : 9) * (t.Camp == 0 ? 1.3 : 1) * (w.Inside(t).Any() ? 1.5 : 1);
                default:
                    switch (World.SiteOf(t))
                    {
                        case Yield.Salt: return 40 * rate;
                        case Yield.Iron: return 20 * rate + (t.Level[World.Smith] == 2 && t.Level[World.Site] == 0 ? b.Upkeep * .05 : 0);
                        case Yield.Horse: return 15 * rate + (b.Stable == 0 ? b.Horse * .06 : 0);
                        case Yield.Wood: return 15 * rate + b.Income * .015;
                        default: return 15 * b.Grain;
                    }
            }
        }
    }
}
