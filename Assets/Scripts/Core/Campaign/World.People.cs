using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core.Campaign
{
    /// <summary>人口、賦稅、收入、糧。人口的單位是戶，和兵數一樣是縮小的：一個兵就是一戶。</summary>
    public sealed partial class World
    {
        /// <summary>幾戶一季付 1 金田賦。</summary>
        private const double Hearth = 16;
        /// <summary>招兵、補員都要給城裡留這麼多戶。</summary>
        public const int Stay = 600;
        /// <summary>民心低於這個數，城外就鬧盜賊。</summary>
        public const int Unrest = 30;
        public static readonly string[] Taxes = { "輕稅", "中稅", "重稅" };
        private static readonly double[] Rate = { .75, 1, 1.3 };

        public static bool Capital(Town t) => Atlas.Places[t.Place].Kind == PlaceKind.Capital;
        /// <summary>最多住多少戶；PlainPeople 是一塊農田都沒有的時候。</summary>
        public int MostPeople(Town t) => PlainPeople(t) + Acres(Of(t.Realm)) * t.Farm;
        public static int PlainPeople(Town t) => Capital(t) ? 5000 : 2400;
        /// <summary>一級農田多養多少戶。</summary>
        internal static int Acres(Realm r) => r.Has(Laws.Plough) ? 750 : 500;
        public bool Bandits(Town t) => t.Mood < Unrest && Of(t.Realm) is Realm r && !r.Minor && !r.Has(Laws.Bail);
        /// <summary>攻下來沒多久，賦稅和秋收都只有一半。</summary>
        public bool Raw(Town t) => Season - t.Taken < (Of(t.Realm).Has(Laws.Counties) ? 2 : 4);

        public string SetTax(string realm, int tax)
        {
            if (tax < 0 || tax >= Taxes.Length) return "沒有這一檔";
            Of(realm).Tax = tax;
            return null;
        }

        /* ---- 收入 ---- */

        /// <summary>通往別國、而且沒在和它打仗的路有幾條。</summary>
        public int Routes(Town t) => Atlas.Next[t.Place].Count(n => Towns[n].Realm != t.Realm && !AtWar(t.Realm, Towns[n].Realm));

        /// <summary>國太大，錢在路上就少了：超過六城，每多一座少 2%，最多三成。官署管得住自己那座城。</summary>
        public int Graft(string realm) => Math.Max(0, Math.Min(30, (TownsOf(realm).Count() - 6) * 2)) / (Of(realm).Has(Laws.Counties) ? 2 : 1);

        public int IncomeOf(Town t) => Tally(t, null, t.Keeper);
        /// <summary>換這個人來守，一季會有多少收入。只是問問看，不會真的換。</summary>
        public int IncomeOf(Town t, Hero by) => Tally(t, null, by);
        public int Income(string realm) => TownsOf(realm).Sum(IncomeOf);
        /// <summary>如果改收這一檔的稅，一季會有多少收入。只是問問看，不會真的改。</summary>
        public int IncomeAt(string realm, int tax)
        {
            Realm r = Of(realm); int was = r.Tax;
            r.Tax = tax;
            int gold = Income(realm);
            r.Tax = was;
            return gold;
        }
        /// <summary>一座城一季的收入，一項一項怎麼來的，加起來就是 IncomeOf。被圍的城沒有收入。</summary>
        public List<(string What, int Gold)> Earn(Town t) { var list = new List<(string, int)>(); Tally(t, list, t.Keeper); return list; }

        private int Tally(Town t, List<(string What, int Gold)> list, Hero by)
        {
            if (Besieged(t)) return 0;
            Realm r = Of(t.Realm);
            double sum = 0; int shown = 0;
            void Add(double gold, string what)      // 先加起來再取整數，每一行才會剛好加成總數
            {
                sum += gold;
                int now = (int)Math.Floor(sum + 1e-9);
                if (list != null && now != shown) list.Add((what, now - shown));
                shown = now;
            }
            if (r.Minor) Add(60, "小國");
            else
            {
                double land = t.People / Hearth;
                Add(land, "田賦");
                Add(r.Has(Laws.Fields) ? land * .12 : 0, "廢井田");
                Add(land * (Rate[r.Tax] - 1), Taxes[r.Tax]);
                double market = t.Level[Market] * (t.People / 90.0 + (t.Level[Market] > 0 ? Routes(t) * 6 : 0));
                Add(market, "市");
                Add(r.Has(Laws.Plough) ? -market * .15 : 0, "抑商");
                Yield site = SiteOf(t);
                Add(Running(t, site) * (site == Yield.Salt ? 40 : site == Yield.Iron ? 20 : site == Yield.Horse || site == Yield.Wood ? 15 : 0), site == Yield.None ? null : Works.Sites[site].Name);
                Add(sum * (t.Mood - 60) / 200, "民心");
                if (by != null)
                {
                    Add(sum * Hero.Yields(by.Skill[Hero.Rule]) * Weight(r), "郡守");
                    if (by.Trait == Trait.Trade) Add(sum * .1, "理財");
                }
                else if (r.Has(Laws.Counties)) Add(-sum * .06, "沒有郡守");
            }
            if (Raw(t)) Add(-sum / 2, "剛攻下");
            if (Bandits(t)) Add(-sum * .25, "盜賊");
            if (!r.Minor) Add(-sum * Graft(t.Realm) / 100 * (3 - t.Level[Office]) / 3, "貪耗");
            return shown;
        }

        /* ---- 養兵的錢 ---- */

        /// <summary>步兵、車騎各便宜百分之幾：全國最高的一座冶鐵坊，車騎再加上最高的一座馬廄。</summary>
        public (int Foot, int Horse) Savings(string realm)
        {
            int smith = 0, stable = 0; bool pasture = false;
            foreach (Town t in Towns)
            {
                if (t.Realm != realm) continue;
                smith = Math.Max(smith, t.Level[Smith]); stable = Math.Max(stable, t.Level[Stable]);
                pasture = pasture || Running(t, Yield.Horse) > 0;
            }
            return (smith * 5, smith * 5 + (pasture ? stable * 10 : 0));
        }
        private static int Cut((int Foot, int Horse) save, string type) => 100 - (Units.Types[type].Cav ? save.Horse : save.Foot);
        /// <summary>這種建設在這一國做什麼用。重農抑商、材官選練會改掉農田、兵營的說明。</summary>
        public static string Gives(Realm r, int kind)
        {
            string plain = Works.Of(kind).Gives;
            return kind == Farm ? plain.Replace("500", $"{Acres(r)}") : kind == Camp && r.Has(Laws.Picked) ? plain.Replace("一級有騎兵和戰車，二級有", "一級有騎兵、戰車和") : plain;
        }
        /// <summary>法令讓郡守的效果變成幾倍。</summary>
        public static int Weight(Realm r) => r.Has(Laws.Audit) ? 2 : 1;
        /// <summary>法令讓招募、維護的價錢變成幾倍。</summary>
        internal static double Asking(Realm r, string type) => (r.Has(Laws.Riders) && Units.Types[type].Cav ? .8 : 1) * (r.Has(Laws.Picked) && type == Lords.Elite(r.Id) ? .75 : 1);
        internal static double Feeding(Realm r, string type) => (r.Has(Laws.Riders) && Units.Types[type].Cav ? .8 : 1) * (1 + (r.Has(Laws.Ranks) ? .05 : 0) + (r.Has(Laws.Picked) ? .03 : 0));
        private static int Keep((int Foot, int Horse) save, Troop t, Realm r) => (int)Math.Ceiling(Units.Cost[t.Type].Keep * t.N / (double)t.Full * Cut(save, t.Type) / 100 * Feeding(r, t.Type) - 1e-9);
        public int HireCost(string realm, string type) => (int)(Army.CostOf(type) * Cut(Savings(realm), type) / 100.0 * Asking(Of(realm), type) + 1e-9);
        /// <summary>一隊一季的維護費，照現有人數算。</summary>
        public int KeepOf(string realm, Troop t) => Keep(Savings(realm), t, Of(realm));
        /// <summary>一季的維護費，加上武將的俸祿。小國的軍隊守在本城，不用付。</summary>
        public int Upkeep(string realm)
        {
            Realm r = Of(realm);
            if (r.Minor) return 0;
            (int, int) save = Savings(realm);
            return Salary(realm) + HostsOf(realm).SelectMany(h => h.Troops).Concat(TownsOf(realm).SelectMany(t => t.Coming)).Sum(t => Keep(save, t, r));
        }

        /* ---- 糧 ---- */

        /// <summary>秋天那一季的編號：一年只收這一次。</summary>
        public const int Autumn = 2, Winter = 3;
        /// <summary>一隊滿編一季吃多少。</summary>
        private const double Meal = 8;

        /// <summary>這座城秋天收多少糧。小國自己吃掉了，不算。</summary>
        public int CropOf(Town t)
        {
            if (Of(t.Realm).Minor || Besieged(t)) return 0;
            double grain = t.People / 25.0 * (1 + .25 * t.Farm) + 60 * Running(t, Yield.Grain);
            return (int)(grain * (Raw(t) ? .5 : 1) * (Bandits(t) ? .6 : 1) * (t.Keeper?.Trait == Trait.Till ? 1.2 : 1) * (Of(t.Realm).Has(Laws.Till) ? 1.2 : 1) * (1 + Of(t.Realm).Yield / 100.0) + 1e-9);
        }
        /// <summary>軍隊一季吃多少糧，照現有人數算。</summary>
        public int EatOf(string realm) => Of(realm).Minor ? 0
            : HostsOf(realm).Sum(h => h.Guard / 10) + (int)Math.Ceiling(HostsOf(realm).SelectMany(h => h.Troops).Concat(TownsOf(realm).SelectMany(t => t.Coming)).Sum(t => Meal * t.N / t.Full) - 1e-9);
        /// <summary>撐到下一次秋收還差多少糧，夠吃就是 0。秋天是先收糧再吃。</summary>
        public int Lacks(string realm) => Math.Max(0, EatOf(realm) * ((Autumn - Season % 4 + 4) % 4) - Of(realm).Grain);
        /// <summary>國庫最多存多少糧，再多就賣掉。</summary>
        public int Barn(string realm) => (200 + TownsOf(realm).Sum(t => 50 + 150 * t.Level[Granary])) * (Of(realm).Has(Laws.Level) ? 3 : 2) / 2;
        /// <summary>買一糧、賣一糧各是多少金。</summary>
        public static (double Buy, double Sell) Grains(Realm r) => r.Has(Laws.Level) ? (1, 1) : (2, .5);

        /// <summary>這一季結算會怎麼變，一項一項列出來，加起來就是實際的變動。補員和開工的錢另外算。</summary>
        public List<(string What, int Gold, int Grain)> Ledger(string realm) { var book = new List<(string, int, int)>(); Reckon(Of(realm), book); return book; }

        /// <summary>帳上這一項不是進出，是付不出的部分：國庫最少是 0，差的這些要靠士兵逃亡抵掉。</summary>
        public static bool Shortfall(string what) => what == "欠餉" || what == "缺糧";

        /// <summary>這一季結算金和糧各會變多少。付不出、不夠吃時，和國庫加起來是負的，差多少就負多少。</summary>
        public (int Gold, int Grain) Change(string realm)
        {
            var book = Ledger(realm).Where(l => !Shortfall(l.What)).ToList();
            return (book.Sum(l => l.Gold), book.Sum(l => l.Grain));
        }

        private (int Gold, int Grain, bool Broke, bool Hungry) Reckon(Realm r, List<(string What, int Gold, int Grain)> book)
        {
            int gold = r.Gold, grain = r.Grain; bool broke = false, hungry = false;
            void Line(string what, int g, int f) { gold += g; grain += f; if (book != null && (g != 0 || f != 0)) book.Add((what, g, f)); }
            if (book == null) gold += Income(r.Id);
            else foreach (IGrouping<string, (string What, int Gold)> g in TownsOf(r.Id).SelectMany(Earn).GroupBy(e => e.What)) Line(g.Key, g.Sum(e => e.Gold), 0);
            foreach ((string what, int due) in Dealings(r.Id)) Line(what, due, 0);
            int wage = Salary(r.Id);
            Line("養兵", wage - Upkeep(r.Id), 0);
            Line("俸祿", -wage, 0);
            if (!r.Minor)
            {
                (double dear, double cheap) = Grains(r);
                if (r.Has(Laws.Level)) Line("平糴", -2 * TownsOf(r.Id).Count(), 0);
                if (Season % 4 == Autumn) Line("秋收", 0, TownsOf(r.Id).Sum(CropOf));
                Line("軍糧", 0, -EatOf(r.Id));
                if (grain < 0) { int buy = Math.Min(-grain, (int)(Math.Max(0, gold) / dear)); Line("買糧", (int)(-buy * dear), buy); }
                if (grain < 0) { hungry = true; Line("缺糧", 0, -grain); }
                int extra = grain - Barn(r.Id);
                if (extra > 0) Line("賣糧", (int)(extra * cheap), -extra);
            }
            if (gold < 0) { broke = true; Line("欠餉", -gold, 0); }
            return (gold, grain, broke, hungry);
        }

        /* ---- 人口 ---- */

        /// <summary>春天結算一次：住得下就慢慢長，民心好長得快；養不起的，一年走掉四分之一。</summary>
        private void Grow(Town t)
        {
            if (Season % 4 != 0 || Besieged(t)) return;
            int most = MostPeople(t);
            t.People += t.People > most ? -(int)Math.Ceiling((t.People - most) / 4.0) : (int)(t.People * .3 * (1 - t.People / (double)most) * t.Mood / 60 * (Of(t.Realm).Has(Laws.Plough) ? 1.3 : 1) + 1e-9);
        }
    }
}
