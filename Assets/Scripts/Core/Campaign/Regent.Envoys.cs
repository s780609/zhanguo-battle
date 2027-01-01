using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core.Campaign
{
    /// <summary>電腦國家的外交：應援、求和、合縱、連橫、簽約、派使者。提議和玩家用同一套，願不願意也是同一把秤（Regent.Scales.cs）。</summary>
    public static partial class Regent
    {
        /// <summary>簽了約至少守這麼多季，才會為了動手先解除。</summary>
        internal const int Keeps = 8;
        /// <summary>同樣的事幾季才問玩家一次：停戰比較急，其他的一年一次。</summary>
        private const int Soon = 2, Yearly = 4;
        /// <summary>說客要跑一陣子：每一國每季只有這麼大的機會去談合縱。</summary>
        private const double Talks = .35;

        private static Term Clause(Good kind, int n = 0) => new Term { Kind = kind, N = n };

        /// <summary>一季的外交。除了應盟國之請出兵，一季最多談成一件。</summary>
        private static void Parley(World w, Realm r)
        {
            foreach (Call c in w.Calls.Where(c => c.Who == r.Id).ToArray())      // 盟國叫就去，除非去了也是白送
                if (Front(w, r.Id, c.Foe) + (w.Leagued(r.Id, c.For) ? 0 : Might(w, c.For)) >= Might(w, c.Foe) * .3) w.Declare(r.Id, c.Foe);
            if (r.Prey != null && (w.Of(r.Prey).Dead || w.AtWar(r.Id, r.Prey) || w.Kin(r.Id, r.Prey) || w.Season >= (w.Between(r.Id, r.Prey)?.TruceUntil ?? 0) + Yearly)) r.Prey = null;
            string[] foes = Wars(w, r.Id).Where(x => WantsPeace(w, r.Id, x)).OrderByDescending(x => Might(w, x)).ToArray();
            foreach (bool free in new[] { true, false }) foreach (string foe in foes) if (Sue(w, r, foe, free)) return;      // 大家都想停的先停，再去求還想打的
            if (Band(w, r) || Split(w, r)) return;
            Cool(w, r);
            Befriend(w, r);
        }

        /// <summary>提出去。對方是玩家時不要季季來問，every 季一次。</summary>
        private static bool Offer(World w, Realm r, Deal d, int every) => (d.To != w.Player || (w.Season + w.Realms.IndexOf(r)) % every == 0) && w.Propose(d) == null;

        /// <summary>對方覺得還差多少，就補多少金。超過 most、或怎麼補都不肯的是 null。</summary>
        private static Deal Fill(World w, Deal d, int most)
        {
            if (w.Bars(d) != null) return null;
            int need = -Balance(w, d, d.To);
            if (need <= 0) return d;
            if (need > most) return null;
            d.Give.Add(Clause(Good.Gold, need));
            return w.Bars(d) == null && Balance(w, d, d.To) >= 0 ? d : null;
        }

        /* ---- 求和 ---- */

        /// <summary>向 foe 求和。free 是只空手問；不然賠錢（最多國庫一半）、割一座城也行，快亡國了連稱臣都行。挑自己最不吃虧的提。</summary>
        private static bool Sue(World w, Realm r, string foe, bool free)
        {
            bool rebel = w.InUnion(r.Id) && w.Union.Target == foe, giant = w.InUnion(foe) && w.Union.Target == r.Id;      // 合縱的一國單獨停戰，就是退出
            var tries = new List<Term[]> { new Term[0] };
            if (!free && !w.Of(foe).Minor)
            {
                Term[] land = w.TownsOf(r.Id).Where(t => w.NoCede(r.Id, foe, t.Place) == null).Select(t => Clause(Good.Town, t.Place)).ToArray();
                tries.AddRange(land.Select(t => new[] { t }));
                if (Doomed(w, r.Id, foe)) { tries.Add(new[] { Clause(Good.Vassal) }); tries.AddRange(land.Select(t => new[] { Clause(Good.Vassal), t })); }
            }
            Deal best = null; int high = 0;
            foreach (Term[] give in tries)
            {
                var d = new Deal { From = r.Id, To = foe, Both = { Clause(Good.Truce) }, Give = give.ToList() };
                if (rebel) d.Give.Add(Clause(Good.Quit));
                if (giant) d.Take.Add(Clause(Good.Quit));
                d = Fill(w, d, free ? 0 : r.Gold / 2);
                if (d == null || Balance(w, d, r.Id) is int worth && (worth < high || worth == high && best != null)) continue;
                best = d; high = Balance(w, d, r.Id);
            }
            return best != null && Offer(w, r, best, Soon);
        }

        /* ---- 合縱連橫 ---- */

        /// <summary>有一國獨大：還沒有合縱就號召，有了就考慮加入；發起的那一國會邀玩家。</summary>
        private static bool Band(World w, Realm r)
        {
            string target = w.Union?.Target ?? w.Feared;
            if (target == null || target == r.Id) return false;
            if (w.InUnion(r.Id)) return w.Union.Members[0] == r.Id && Beg(w, r, Yearly);
            string with = w.Union?.Members[0] ?? w.Great.FirstOrDefault(x => x != r.Id && x != target);
            if (with == null || w.Luck.Next() >= Talks || w.NoEnlist(r.Id, with) != null || Balance(w, World.Invite(with, r.Id), r.Id) < 0) return false;
            if (w.InUnion(w.Player) && w.AtWar(r.Id, w.Player)) return false;      // 一加入仗就停了，要玩家自己點頭：先向他談停戰（Sue），談成了再加入
            if (w.Union != null) return w.Seal(World.Invite(with, r.Id)) == null;
            if (w.Rally(r.Id) != null) return Beg(w, r, Yearly);      // 電腦湊不夠國數，加上玩家也許就夠
            Beg(w, r, 1);
            return true;
        }
        /// <summary>邀玩家一起合縱。</summary>
        private static bool Beg(World w, Realm r, int every) => w.Player != "" && w.NoEnlist(w.Player, r.Id) == null && Offer(w, r, World.Invite(r.Id, w.Player), every);

        /// <summary>被合縱對付、又沒有把握一起打贏，就花錢請最便宜的一國退出，最多花國庫六成，一年一次。</summary>
        private static bool Split(World w, Realm r)
        {
            if (w.Union?.Target != r.Id || Might(w, r.Id) > w.Union.Members.Sum(m => Might(w, m)) * 1.2 || (w.Season + w.Realms.IndexOf(r)) % Yearly != 0) return false;
            Deal best = null; int low = int.MaxValue;
            foreach (string m in w.Union.Members)
            {
                var d = new Deal { From = r.Id, To = m, Take = { Clause(Good.Quit) } };
                if (w.AtWar(r.Id, m)) d.Both.Add(Clause(Good.Truce));
                d = Fill(w, d, r.Gold * 6 / 10);
                if (d == null) continue;
                int price = d.Give.Sum(t => t.N);
                if (price < low) { low = price; best = d; }
            }
            return best != null && w.Propose(best) == null;
        }

        /* ---- 交情 ---- */

        /// <summary>同盟滿了期限而交情冷了，就解除；對方一國獨大了，不等期滿。</summary>
        private static void Cool(World w, Realm r)
        {
            foreach (string o in w.Great.ToArray())
                if (o != r.Id && w.Between(r.Id, o) is Pact p && p.Signed[(int)Treaty.Ally] && (o == w.Feared || w.Season - p.Made >= Keeps && w.Regard(r.Id, o) < 0)) w.Revoke(r.Id, o, Treaty.Ally);
        }

        /// <summary>和談得來的國家互市、結盟，最多兩個盟國。剛停戰、剛解約的不談；坐大的那國不去攀交情，不然就沒有人制得住它。</summary>
        private static bool Befriend(World w, Realm r)
        {
            string threat = Threat(w);
            bool full = w.Great.Count(o => o != r.Id && w.Between(r.Id, o)?.Signed[(int)Treaty.Ally] == true) >= 2;
            foreach (string o in w.Great.Where(o => o != r.Id).OrderByDescending(o => w.Regard(o, r.Id)).ToArray())
            {
                if (o == threat || w.AtWar(r.Id, o) || w.Between(r.Id, o)?.TruceUntil > w.Season) continue;
                foreach (Good kind in full ? new[] { Good.Trade } : new[] { Good.Trade, Good.Ally })
                {
                    if (w.NoSign(r.Id, o, World.TreatyOf(kind)) != null) continue;
                    var d = new Deal { From = r.Id, To = o, Both = { Clause(kind) } };
                    if (w.Bars(d) == null && Balance(w, d, r.Id) >= 0 && Balance(w, d, o) >= 0 && Offer(w, r, d, Yearly)) return true;
                }
            }
            return false;
        }

        /// <summary>閒著的人裡最有智的，派去沒在打仗、也沒打算動手的國家，先挑對我們最有好感的。</summary>
        private static void Embassy(World w, Realm r)
        {
            Hero h = w.HeroesOf(r.Id).Where(x => x.Due < 0 && x.Envoy == null && w.HostOf(x) == null && w.TownOf(x) == null && !w.Homeward(x)).OrderByDescending(x => x.Skill[Hero.Wit]).ThenBy(x => x.Name, StringComparer.Ordinal).FirstOrDefault();
            if (h == null) return;
            foreach (string o in w.Great.Where(o => o != r.Id && o != r.Prey && !w.AtWar(r.Id, o)).OrderByDescending(o => w.Regard(o, r.Id)).ToArray()) if (w.Dispatch(h, o) == null) return;
        }

        /* ---- 變法 ---- */

        /// <summary>推行這一條，一季大概值多少金。</summary>
        internal static double Merits(World w, string realm, int law) { Realm r = w.Of(realm); return Merits(w, r, Laws.Of(law), Read(w, r, Wars(w, realm).Count > 0)); }

        /// <summary>收入、俸祿和維護費照推行以後的樣子直接算一次來比；民心、糧、戰力、忠誠折成金。</summary>
        private static double Merits(World w, Realm r, Law law, Books b)
        {
            Town[] towns = w.TownsOf(r.Id).ToArray(); Host[] hosts = w.HostsOf(r.Id).ToArray(); Troop[] men = hosts.SelectMany(h => h.Troops).ToArray();
            double Sum() => w.Income(r.Id) - w.Upkeep(r.Id) + towns.Sum(t => Calm(w, r, t));
            double was = Sum(), force = World.Worth(men), short_ = Short(w, r) / World.Grains(r).Buy, over = Math.Max(0, Crops(w, r) / 4 - w.EatOf(r.Id));
            r.Done |= 1 << law.Id;
            double gain = Sum() - was;
            r.Done &= ~(1 << law.Id);
            if (law.Loyal != 0) gain -= w.HeroesOf(r.Id).Sum(h => w.Faith(h) + law.Loyal < World.Leaves + 15 ? 20 : 3);
            switch (law.Id)
            {
                case Laws.Till: return gain + Crops(w, r) * .2 / 4 * b.Grain;
                case Laws.Level: return gain + short_ + over * .5 - 2 * towns.Length + (b.Spill > 0 ? Math.Min(w.Barn(r.Id) * .5, b.Spill) * .37 : 0);
                case Laws.Plough: return gain + towns.Sum(t => .3 * t.People * Math.Max(0, 1 - t.People / (double)w.MostPeople(t)) * t.Mood / 60 * .3 * 3 / 16 + 250 * t.Farm * t.People / (double)w.MostPeople(t) / 20);
                case Laws.Ranks: return gain + force * .03 * (hosts.All(h => h.Troops.Count >= 9) ? .5 : .3) * (b.War ? 1.5 : 1) + 2 * hosts.Count(h => h.Hero != null);      // 編制滿了，同樣的兵更能打才更值錢
                case Laws.Rolls: return gain + force * (b.War ? .014 : .005);
                case Laws.Picked:
                    string elite = Lords.Elite(r.Id);
                    bool full = hosts.Length >= w.MostHosts(r.Id) && hosts.All(h => h.Troops.Count >= 9);      // 軍隊到上限了，還養得起一支，錢才有地方花
                    return gain + Math.Max(men.Count(t => t.Type == elite), Army.Count(Army.AutoPicks(r.Id, 1500), elite) * hosts.Length) * Army.CostOf(elite) * .25 / 16 + 6 * towns.Count(t => t.Camp == 1)
                        + (full ? M.Clamp(b.Income - b.Upkeep + r.Gold / 40.0, 0, 350) * .4 : 0);
                case Laws.Riders: return gain + men.Where(t => Units.Types[t.Type].Cav).Sum(t => Army.CostOf(t.Type)) * .2 / 16 + force * .0011;
                case Laws.Merit: return gain + b.Income * .02;
                default: return gain;
            }
        }

        /// <summary>一座城照現在的樣子下去，民心一季值多少金：平常一點一點的，低到鬧盜賊、叛變就差很多。</summary>
        private static double Calm(World w, Realm r, Town t)
        {
            int goal = w.Goal(t); double tax = t.People / 16.0;
            return tax * goal / 200 + goal * .1 - (goal < World.Unrest && !r.Has(Laws.Bail) ? tax * .25 + 10 : 0) - (goal < World.Breaking(r) ? tax * .5 + 40 : 0);
        }

        /// <summary>各國有名的變法。差不多值得的時候，先挑這幾條：商鞅的耕戰和連坐、李悝的平糴、吳起的廢世祿、趙武靈王的胡服。</summary>
        private static readonly Dictionary<string, int[]> Taste = new Dictionary<string, int[]>
        {
            ["qin"] = new[] { Laws.Plough, Laws.Ranks, Laws.Bail }, ["wei"] = new[] { Laws.Level, Laws.Picked }, ["chu"] = new[] { Laws.Merit, Laws.Picked }, ["zhao"] = new[] { Laws.Riders, Laws.Level },
            ["qi"] = new[] { Laws.Merit, Laws.Audit }, ["han"] = new[] { Laws.Counties, Laws.Rolls }, ["yan"] = new[] { Laws.Riders, Laws.Rolls },
        };

        /// <summary>還沒推行的裡面，最值得的是哪一條。正在推行、或這一年民心再掉就有城要叛變的時候是 null。</summary>
        private static (Law Law, double Gain) Reform(World w, Realm r, Books b)
        {
            if (r.Law != 0 || w.TownsOf(r.Id).Any(t => !World.Capital(t) && w.Goal(t) < World.Breaking(r) + World.Upheaval)) return (null, 0);
            return Laws.All.Where(l => !r.Has(l.Id)).Select(l => (l, Merits(w, r, l, b) + (Taste[r.Id].Contains(l.Id) ? 25 : 0))).OrderByDescending(x => x.Item2).FirstOrDefault();
        }
    }
}
