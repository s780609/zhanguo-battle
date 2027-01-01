using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;
using static Zhanguo.Tests.WorldTests;

namespace Zhanguo.Tests
{
    /// <summary>變法：怎麼推行，和十二條法令各自做到了說明上寫的。</summary>
    public class LawTests
    {
        /// <summary>秦只有這幾條法令的局面。</summary>
        private static World With(params int[] laws) { World w = Open(); w.Of("qin").Done = laws.Sum(l => 1 << l); return w; }
        /// <summary>沒有這一條和有這一條，同一件事各是多少。</summary>
        private static (double Off, double On) Both(int law, Func<World, double> what) => (what(With()), what(With(law)));
        private static int Mood(World w, string town = "雍") => w.Goal(At(w, town));
        private static Town Xian(World w) => At(w, "咸陽");

        /* ---- 推行 ---- */

        [Test]
        public void A_reform_costs_gold_takes_a_year_and_upsets_people_meanwhile()
        {
            World w = Open(); Realm q = w.Of("qin"); q.Done = 0; q.Gold = 5000; int calm = Mood(w);
            Assert.That(w.LawCost("qin"), Is.EqualTo(400)); Assert.That(w.Enact("qin", Laws.Fields), Is.Null);
            Assert.That((q.Gold, q.Law, q.LawDue, q.Has(Laws.Fields), Mood(w)), Is.EqualTo((4600, Laws.Fields, 4, false, calm - 5))); Assert.That(w.Causes(At(w, "雍")), Does.Contain(("正在變法", -5)));
            Assert.That(w.Enact("qin", Laws.Till), Does.Contain("廢井田"), "一次只能推一條");
            for (int i = 0; i < 4; i++) { Assert.That(q.Has(Laws.Fields), Is.False, $"第 {i} 季"); w.EndSeason(); }
            Assert.That((q.Has(Laws.Fields), q.Law, w.LawCost("qin")), Is.EqualTo((true, 0, 550))); Assert.That(w.News.Any(n => n.Text.Contains("秦") && n.Text.Contains("廢井田"))); Assert.That(w.Causes(At(w, "雍")).Any(c => c.Why == "正在變法"), Is.False);
            Assert.That(w.Enact("qin", Laws.Fields), Is.Not.Null, "已經推行過"); q.Gold = 549; Assert.That(w.Enact("qin", Laws.Till), Does.Contain("金")); Assert.That(q.Gold, Is.EqualTo(549));
            q.Gold = 5000; q.Broke = true; Assert.That(w.Enact("qin", Laws.Till), Is.Not.Null); Assert.That(w.Enact("song", Laws.Till), Is.Not.Null, "小國"); Assert.That(w.Enact("qin", 0), Is.Not.Null); Assert.That(w.Enact("qin", 13), Is.Not.Null);
        }

        [Test]
        public void Each_realm_starts_with_the_laws_it_is_known_for()
        {
            World w = Open(); string Of(string r) => string.Join(" ", Laws.All.Where(l => w.Of(r).Has(l.Id)).Select(l => l.Name));
            Assert.That(States.Order.Select(r => Lords.Name(r) + Of(r)), Is.EquivalentTo(new[] { "秦什伍編戶", "魏盡地力", "楚郡縣", "齊平糴", "韓循名責實", "趙材官選練", "燕" }));
            Assert.That(Laws.All.Select(l => l.Id), Is.EqualTo(Enumerable.Range(1, 12))); Assert.That(Laws.All.GroupBy(l => l.Branch).Select(g => (g.Key, g.Count())), Is.EqualTo(new[] { ("農", 4), ("兵", 4), ("法", 4) }));
            foreach (Law l in Laws.All) Assert.That(new[] { l.Name, l.Gives, l.Costs, l.Note }, Is.All.Not.Empty);
            // 亡了再復國，從頭來過
            w.Of("han").Law = Laws.Till; w.Of("han").LawDue = 3; foreach (Town t in w.TownsOf("han").ToArray()) w.Capture(t, "qin", null);
            Assert.That((w.Of("han").Dead, World.LawsOf(w.Of("han")).Count(), w.Of("han").Law), Is.EqualTo((true, 1, 0)), "亡了還查得到推行過幾條，結局要寫");
            At(w, "上黨").Mood = 3; w.EndSeason(); Assert.That((w.Of("han").Dead, w.Of("han").Done, w.Of("han").Law), Is.EqualTo((false, 0, 0)));
        }

        /* ---- 農 ---- */

        [Test]
        public void Till_the_land()
        {
            (double off, double on) = Both(Laws.Till, w => w.CropOf(Xian(w))); Assert.That(on, Is.EqualTo(off * 1.2).Within(1));
            Assert.That(Both(Laws.Till, w => Mood(w)) is var m && m.On - m.Off == -3);
        }

        [Test]
        public void Buy_dear_harvests_and_sell_cheap_ones()
        {
            Assert.That(Both(Laws.Level, w => w.Barn("qin")), Is.EqualTo((400.0, 600.0)));
            (int Gold, int Grain) Book(World w, string what) => w.Ledger("qin").Where(l => l.What == what).Select(l => (l.Gold, l.Grain)).FirstOrDefault();
            World a = With(), b = With(Laws.Level); a.Of("qin").Grain = b.Of("qin").Grain = 0; int eat = a.EatOf("qin");
            Assert.That((Book(a, "買糧"), Book(b, "買糧")), Is.EqualTo(((-2 * eat, eat), (-eat, eat)))); Assert.That((Book(a, "平糴"), Book(b, "平糴")), Is.EqualTo(((0, 0), (-8, 0))), "四座城，每座 2 金");
            a.Of("qin").Grain = 400 + eat + 100; b.Of("qin").Grain = 600 + eat + 100; Assert.That((Book(a, "賣糧"), Book(b, "賣糧")), Is.EqualTo(((50, -100), (100, -100))));
        }

        [Test]
        public void Break_up_the_well_fields()
        {
            World w = With(Laws.Fields); Assert.That(w.Earn(Xian(w)), Does.Contain(("廢井田", 30)), "田賦 250 的一成二"); Assert.That(w.IncomeOf(Xian(w)), Is.GreaterThan(With().IncomeOf(Xian(w)) + 25));
            Assert.That(Both(Laws.Fields, v => v.Faith(v.Who("公子虔"))) is var m && m.On - m.Off == -6);
        }

        [Test]
        public void Farmers_before_merchants()
        {
            double Born(World w) { Town t = At(w, "雍"); int was = t.People; w.EndSeason(); return t.People - was; }
            (double off, double on) = Both(Laws.Plough, Born); Assert.That(on, Is.EqualTo(off * 1.3).Within(2));
            Assert.That(Both(Laws.Plough, w => w.PriceOf(At(w, "雍"), World.Farm).Gold), Is.EqualTo((200.0, 150.0))); Assert.That(Both(Laws.Plough, w => w.PriceOf(At(w, "雍"), World.Wall).Gold), Is.EqualTo((150.0, 150.0)));
            double Market(World w) { Town t = At(w, "雍"); int was = w.IncomeOf(t); t.Level[World.Market] = 3; return w.IncomeOf(t) - was; }
            (off, on) = Both(Laws.Plough, Market); Assert.That(on, Is.EqualTo(off * .85).Within(2));
            int Room(World w, int farm) { Town t = At(w, "雍"); t.Level[World.Farm] = farm; return w.MostPeople(t); }
            Assert.That(Both(Laws.Plough, w => Room(w, 0)), Is.EqualTo((2400.0, 2400.0))); Assert.That(Both(Laws.Plough, w => Room(w, 2)), Is.EqualTo((3400.0, 3900.0)), "一級農田多住 750 戶，本來是 500");
        }

        /* ---- 兵 ---- */

        [Test]
        public void Rank_for_merit()
        {
            World a = With(), b = With(Laws.Ranks);
            foreach (bool led in new[] { true, false }) { if (!led) First(a, "qin").Hero = First(b, "qin").Hero = null; Assert.That(Odds.Edge(b.SideOf(First(b, "qin")), 0, 1) - Odds.Edge(a.SideOf(First(a, "qin")), 0, 1), Is.EqualTo(.03).Within(1e-9)); }
            Assert.That(Odds.Edge(b.SideOf(At(b, "雍")), 1, 1), Is.EqualTo(1.03).Within(1e-9), "守城也算"); Assert.That(Odds.Edge(b.SideOf(First(b, "wei")), 0, 1), Is.EqualTo(Odds.Edge(a.SideOf(First(a, "wei")), 0, 1)), "別國的不算");
            double Pay(World w) => w.Upkeep("qin") - w.Salary("qin"); Assert.That(Pay(b) / Pay(a), Is.InRange(1.03, 1.09));
            int Won(World w) { Hero h = w.Who("商鞅"); int was = h.Merit; Town t = At(w, "少梁"); Host x = w.HostOf(h) ?? First(w, "qin"); x.Hero = h; w.Declare("qin", "wei"); w.Season = 1; w.Capture(t, "qin", x); return h.Merit - was; }
            Assert.That((Won(With()), Won(With(Laws.Ranks))), Is.EqualTo((40, 60)));
        }

        [Test]
        public void Register_every_household_by_fives()
        {
            int Filled(World w) { Host h = First(w, "qin"); h.Cell = World.CellOf(Xian(w).Place); w.Of("qin").Gold = 5000; Troop t = h.Troops[0]; t.N = t.Full / 4; int was = t.N; w.EndSeason(); return t.N - was; }
            (double off, double on) = Both(Laws.Rolls, w => Filled(w)); Assert.That(on, Is.EqualTo(off * 1.5).Within(1)); Assert.That(Both(Laws.Rolls, w => Mood(w)) is var m && m.On - m.Off == -4);
        }

        [Test]
        public void Pick_and_drill_the_best_men()
        {
            string Trains(World w) { Town t = At(w, "雍"); t.Camp = 1; return w.Trains(t, "ruishi"); }
            Assert.That((Trains(With()), Trains(With(Laws.Picked))), Is.EqualTo(("要二級兵營", (string)null)));
            Assert.That(Both(Laws.Picked, w => w.HireCost("qin", "ruishi")), Is.EqualTo((195.0, 146.0))); Assert.That(Both(Laws.Picked, w => w.HireCost("qin", "ji")) is var j && j.On == j.Off);
            double Pay(World w) => w.Upkeep("qin") - w.Salary("qin"); (double off, double on) = Both(Laws.Picked, Pay); Assert.That(on / off, Is.InRange(1.015, 1.07));
            Assert.That(Both(Laws.Picked, w => w.MostHosts("qin")), Is.EqualTo((3.0, 4.0)), "多帶一支軍隊");
        }

        [Test]
        public void Dress_like_the_hu_and_shoot_from_horseback()
        {
            Troop Horse(World w, string type) => new Troop { Id = 9999, Type = type, N = Army.UnitSize(type) };
            foreach (string type in new[] { "qi", "che" })
            {
                (double off, double on) = Both(Laws.Riders, w => w.HireCost("qin", type)); Assert.That(on, Is.EqualTo(off * .8).Within(1), type);
                (off, on) = Both(Laws.Riders, w => w.KeepOf("qin", Horse(w, type))); Assert.That(on, Is.EqualTo(off * .8).Within(1), type);
            }
            Assert.That(Both(Laws.Riders, w => w.HireCost("qin", "ji")) is var j && j.On == j.Off); Assert.That(Both(Laws.Riders, w => w.StepsOf(First(w, "qin"), 0)) is var s && s.On - s.Off == 5); Assert.That(Both(Laws.Riders, w => Mood(w)) is var m && m.On - m.Off == -3);
        }

        /* ---- 法 ---- */

        [Test]
        public void Punish_the_whole_five_for_one()
        {
            World a = With(), b = With(Laws.Bail); At(a, "雍").Mood = At(b, "雍").Mood = 25; Assert.That((a.Bandits(At(a, "雍")), b.Bandits(At(b, "雍"))), Is.EqualTo((true, false))); Assert.That(Mood(b) - Mood(a), Is.EqualTo(-5));
            bool Rises(int mood, params int[] laws) { World w = With(laws); Town t = At(w, "宜陽"); t.Realm = "qin"; t.Taken = 0; w.Of("qin").Tax = 2; t.Mood = mood; w.EndSeason(); return t.Realm != "qin"; }
            Assert.That((Rises(17), Rises(17, Laws.Bail), Rises(12, Laws.Bail)), Is.EqualTo((true, false, true)));
            At(b, "商").Mood = 30; b.Of("qin").Tax = 2; b.Of("qin").Broke = b.Of("qin").Hungry = true; Assert.That(b.Goal(At(b, "商")), Is.LessThan(12)); Assert.That(b.Shaky(At(b, "商")), "照這樣下去還是會叛變");
        }

        [Test]
        public void Counties_and_commanderies()
        {
            World Big(params int[] laws) { World w = With(laws); foreach (Town t in w.Towns.Where(t => t.Realm != "qin" && !World.Capital(t)).Take(12).ToArray()) t.Realm = "qin"; return w; }
            Assert.That((Big().Graft("qin"), Big(Laws.Counties).Graft("qin")), Is.EqualTo((20, 10)));
            foreach ((int since, bool half) in new[] { (0, true), (1, true), (2, false), (3, false) }) { World w = With(Laws.Counties); Town t = At(w, "雍"); w.Season = 10; t.Taken = 10 - since; Assert.That(w.Earn(t).Any(e => e.What == "剛攻下"), Is.EqualTo(half), $"{since} 季"); w.Of("qin").Done = 0; Assert.That(w.Earn(t).Any(e => e.What == "剛攻下")); }
            World c = With(Laws.Counties); Town y = At(c, "雍"); y.Keeper = null; Assert.That(c.Earn(y), Does.Contain(("沒有郡守", -8))); y.Keeper = c.Who("公子虔"); Assert.That(c.Earn(y).Any(e => e.What == "沒有郡守"), Is.False);
        }

        [Test]
        public void Hold_officers_to_their_titles()
        {
            double Gain(World w) { Town t = At(w, "雍"); t.Keeper = null; int was = w.IncomeOf(t); Hero h = w.Who("公子虔"); h.Skill[Hero.Rule] = 80; return w.IncomeOf(t, h) - was; }
            (double off, double on) = Both(Laws.Audit, Gain); Assert.That(on, Is.EqualTo(off * 2).Within(1));
            int Favor(World w) { Town t = At(w, "雍"); t.Keeper = null; int was = w.Goal(t); t.Keeper = w.Who("公子虔"); t.Keeper.Skill[Hero.Rule] = 80; return w.Goal(t) - was; }
            Assert.That(Both(Laws.Audit, w => Favor(w)), Is.EqualTo((4.0, 8.0))); Assert.That(Both(Laws.Audit, w => w.Salary("qin") / (double)w.HeroesOf("qin").Count()), Is.EqualTo((14.0, 20.0)));
        }

        [Test]
        public void No_more_hereditary_salaries()
        {
            Assert.That(Both(Laws.Merit, w => w.Salary("qin") / (double)w.HeroesOf("qin").Count()), Is.EqualTo((14.0, 7.0))); World both = With(Laws.Merit, Laws.Audit); Assert.That(both.Salary("qin") / (double)both.HeroesOf("qin").Count(), Is.EqualTo(10));
            Assert.That(Both(Laws.Merit, w => w.PriceOf(At(w, "雍"), World.Farm).Gold), Is.EqualTo((200.0, 180.0))); Assert.That(Both(Laws.Merit, v => v.Faith(v.Who("公子虔"))) is var m && m.On - m.Off == -8);
        }

        [Test]
        public void What_a_building_is_for_is_told_the_way_the_laws_have_it()
        {
            string Farm(World w) => World.Gives(w.Of("qin"), World.Farm); string Camp(World w) => World.Gives(w.Of("qin"), World.Camp);
            Assert.That(Farm(With()), Does.Contain("多住 500 戶")); Assert.That(Farm(With(Laws.Plough)), Does.Contain("多住 750 戶").And.Not.Contain("500"));
            Assert.That(Camp(With()), Does.Contain("二級有本國的特色兵")); Assert.That(Camp(With(Laws.Picked)), Does.Contain("一級有騎兵、戰車和本國的特色兵").And.Not.Contain("二級"));
            foreach (Work k in Works.All) Assert.That(World.Gives(With().Of("qin"), k.Kind), Is.EqualTo(k.Gives), k.Name);
            // 說的和做的一樣
            foreach (int law in new[] { 0, Laws.Plough })
            {
                World w = law == 0 ? With() : With(law); Town t = Xian(w); int was = w.MostPeople(t); t.Level[World.Farm]++; Assert.That(Farm(w), Does.Contain($"多住 {w.MostPeople(t) - was} 戶"));
            }
            foreach (int law in new[] { 0, Laws.Picked })
            {
                World w = law == 0 ? With() : With(law); Town t = Xian(w); w.Of("qin").Gold = 9000; t.Level[World.Camp] = 1; Assert.That(w.NoHire(t, Lords.Elite("qin")) == null, Is.EqualTo(law != 0));
            }
        }

        [Test]
        public void What_a_governor_is_worth_doubles_with_the_law()
        {
            Assert.That(Hero.Gives(Hero.Rule, 94, 2), Is.EqualTo("守城收入多 18.8%，民心多 8")); Assert.That(Hero.Gives(Hero.Lead, 74, 2), Is.EqualTo(Hero.Gives(Hero.Lead, 74)), "帶兵不受影響");
            Assert.That((World.Weight(With().Of("qin")), World.Weight(With(Laws.Audit).Of("qin"))), Is.EqualTo((1, 2)));
        }
    }
}
