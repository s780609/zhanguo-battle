using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;
using static Zhanguo.Tests.WorldTests;

namespace Zhanguo.Tests
{
    /// <summary>人口、稅、市、冶鐵坊、貪耗：錢是怎麼來的。</summary>
    public class PeopleTests
    {
        private static World Open(string player = "qin") => Bare(player);
        private static int Total(World w, Town t) => w.Earn(t).Sum(e => e.Gold);

        [Test]
        public void Every_realm_opens_with_the_income_of_the_first_release()
        {
            World w = Open();
            Assert.That(new[] { "qin", "wei", "han", "zhao", "qi", "yan", "chu", "song" }.Select(w.Income), Is.EqualTo(new[] { 610, 730, 610, 610, 610, 490, 850, 60 }));
            foreach (Town t in w.Towns)
            {
                Assert.That(t.People, Is.EqualTo(World.Capital(t) ? 4000 : 1920), t.Name); Assert.That(t.Mood, Is.EqualTo(60));
                Assert.That(t.People, Is.LessThan(World.MostPeople(t)));
            }
        }

        [Test]
        public void Every_line_of_the_income_adds_up_to_the_total()
        {
            World w = Open();
            Town y = At(w, "安邑");
            y.People = 2137; y.Level[World.Market] = 2; y.Level[World.Site] = 1; y.Mood = 47;
            var cases = new List<(string Name, Action Set)>
            {
                ("平常", () => { }), ("輕稅", () => w.SetTax("wei", 0)), ("重稅", () => w.SetTax("wei", 2)), ("剛攻下", () => y.Taken = w.Season), ("盜賊", () => y.Mood = 17), ("民心高", () => { y.Mood = 93; y.Taken = -99; }),
                ("十二城", () => { foreach (string n in new[] { "宜陽", "平陽", "上黨", "晉陽", "離石", "咸陽", "商" }) At(w, n).Realm = "wei"; }), ("官署", () => y.Level[World.Office] = 2),
            };
            int last = -1;
            foreach ((string name, Action set) in cases)
            {
                set();
                Assert.That(Total(w, y), Is.EqualTo(w.IncomeOf(y)), name); Assert.That(w.IncomeOf(y), Is.GreaterThan(0).And.Not.EqualTo(last), name);
                Assert.That(w.Earn(y).Select(e => e.What).Distinct().Count(), Is.EqualTo(w.Earn(y).Count), name);
                last = w.IncomeOf(y);
            }
            foreach (Town t in w.Towns) Assert.That(Total(w, t), Is.EqualTo(w.IncomeOf(t)), t.Name);
            First(w, "qin").Siege = y.Place;
            Assert.That(w.IncomeOf(y), Is.Zero); Assert.That(w.Earn(y), Is.Empty);
        }

        [Test]
        public void Tax_rates_change_the_land_tax()
        {
            World w = Open(); Town y = At(w, "雍");
            Assert.That(w.IncomeOf(y), Is.EqualTo(120));
            Assert.That(w.SetTax("qin", 2), Is.Null); Assert.That(w.IncomeOf(y), Is.EqualTo(156));
            Assert.That(w.SetTax("qin", 0), Is.Null); Assert.That(w.IncomeOf(y), Is.EqualTo(90));
            Assert.That(w.SetTax("qin", 3), Is.Not.Null); Assert.That(Of(w, "qin").Tax, Is.Zero);
        }

        [Test]
        public void Mood_banditry_and_new_conquests_scale_the_income()
        {
            World w = Open(); Town y = At(w, "雍");
            y.Mood = 100; Assert.That(w.IncomeOf(y), Is.EqualTo(144));
            y.Mood = 30; Assert.That(w.IncomeOf(y), Is.EqualTo(102)); Assert.That(w.Bandits(y), Is.False);
            y.Mood = 29; Assert.That(w.Bandits(y)); Assert.That(w.IncomeOf(y), Is.EqualTo((int)(120 * .845 * .75)));
            y.Mood = 60;
            foreach (int since in new[] { 0, 3, 4 }) { y.Taken = 10; w.Season = 10 + since; Assert.That(w.IncomeOf(y), Is.EqualTo(since < 4 ? 60 : 120)); }
        }

        [Test]
        public void Markets_live_on_people_and_roads_to_realms_at_peace()
        {
            World w = Open();
            Town z = At(w, "新鄭"), d = At(w, "狄道");
            Assert.That(w.Routes(z), Is.EqualTo(4), "洛陽、大梁、陳，還有穿過方城的宛");
            Assert.That(w.Routes(d), Is.Zero, "只通往自己的雍");
            z.Level[World.Market] = 1; d.Level[World.Market] = 2;
            Assert.That(w.IncomeOf(z), Is.EqualTo((int)(250 + 4000 / 90.0 + 24))); Assert.That(w.IncomeOf(d), Is.EqualTo(120 + 1920 * 2 / 90));
            w.Declare("han", "chu");
            Assert.That(w.Routes(z), Is.EqualTo(2)); Assert.That(w.IncomeOf(z), Is.EqualTo((int)(250 + 4000 / 90.0 + 12)));
        }

        [TestCase("安邑", 40)] [TestCase("少梁", 20)] [TestCase("狄道", 15)] [TestCase("商", 15)] [TestCase("鄴", 0)]
        public void Sites_pay_by_the_season(string town, int gold)
        {
            World w = Open(); Town t = At(w, town);
            for (int level = 0; level < 3; level++) { t.Level[World.Site] = level; Assert.That(w.IncomeOf(t), Is.EqualTo(120 + gold * level)); }
        }

        /// <summary>牌子上寫的金額要和真的收到的一樣。</summary>
        [TestCase("安邑")] [TestCase("少梁")] [TestCase("狄道")] [TestCase("商")]
        public void The_words_on_a_site_say_what_it_pays(string town)
        {
            World w = Open(); Town t = At(w, town);
            int Pay(int level) { t.Level[World.Site] = level; return w.IncomeOf(t) - 120; }
            Assert.That(Works.Sites[World.SiteOf(t)].Gives, Does.Contain($"每季 {Pay(1)}、{Pay(2)} 金"));
        }

        [Test]
        public void Only_the_best_smithy_and_stable_make_soldiers_cheaper()
        {
            World w = Open();
            var ji = new Troop { Type = "ji", N = 80 }; var che = new Troop { Type = "che", N = 12 };
            Assert.That((w.HireCost("qin", "ji"), w.HireCost("qin", "che"), w.KeepOf("qin", ji), w.KeepOf("qin", che)), Is.EqualTo((100, 250, 20, 70)));
            At(w, "雍").Level[World.Smith] = 1; At(w, "咸陽").Level[World.Smith] = 2;
            Assert.That((w.HireCost("qin", "ji"), w.HireCost("qin", "che"), w.KeepOf("qin", ji), w.KeepOf("qin", che)), Is.EqualTo((90, 225, 18, 63)));
            At(w, "商").Level[World.Stable] = 2;
            Assert.That((w.HireCost("qin", "ji"), w.HireCost("qin", "che"), w.KeepOf("qin", che)), Is.EqualTo((90, 225, 63)), "沒有馬場，馬廄沒有用");
            At(w, "狄道").Level[World.Site] = 1;
            Assert.That((w.HireCost("qin", "ji"), w.HireCost("qin", "che"), w.KeepOf("qin", che)), Is.EqualTo((90, 175, 49)));
            Assert.That(w.HireCost("wei", "ji"), Is.EqualTo(100));
            Of(w, "qin").Gold = 90;
            Assert.That(w.Hire(At(w, "雍").Place, "ji"), Is.Null); Assert.That(Of(w, "qin").Gold, Is.Zero);
        }

        [Test]
        public void Big_realms_lose_gold_to_graft_unless_they_have_offices()
        {
            World w = Open();
            Assert.That(w.Graft("chu"), Is.Zero, "六城以內沒有貪耗");
            foreach (string n in new[] { "宜陽", "平陽", "上黨", "新鄭" }) At(w, n).Realm = "chu";
            Assert.That(w.Graft("chu"), Is.EqualTo(8));
            Town t = At(w, "上庸");
            Assert.That(w.IncomeOf(t), Is.EqualTo((int)(120 * .92)));
            t.Level[World.Office] = 1; Assert.That(w.IncomeOf(t), Is.EqualTo((int)(120 * (1 - .08 * 2 / 3))));
            t.Level[World.Office] = 3; Assert.That(w.IncomeOf(t), Is.EqualTo(120));
            foreach (Town x in w.Towns) x.Realm = "chu";
            Assert.That(w.Graft("chu"), Is.EqualTo(30), "最多三成");
        }

        [Test]
        public void People_grow_in_spring_up_to_what_the_fields_can_feed()
        {
            World w = Open(); Town y = At(w, "雍"), x = At(w, "咸陽"), s = At(w, "商");
            y.Farm = 2; s.People = 2800;
            Assert.That((World.MostPeople(y), World.MostPeople(x), World.MostPeople(s)), Is.EqualTo((3400, 5000, 2400)));
            Assert.That(w.Season % 4, Is.Zero);
            w.EndSeason();
            Assert.That(x.People, Is.EqualTo(4000 + 240)); Assert.That(y.People, Is.EqualTo(1920 + (int)(1920 * .3 * (1 - 1920 / 3400.0))));
            Assert.That(s.People, Is.EqualTo(2700), "養不起的，一年走掉四分之一");
            int[] after = w.Towns.Select(t => t.People).ToArray();
            for (int i = 0; i < 3; i++) { w.EndSeason(); Assert.That(w.Towns.Select(t => t.People), Is.EqualTo(after), "其他三季不長"); }
        }

        [Test]
        public void Soldiers_come_out_of_the_population_and_go_back_to_it()
        {
            World w = Open(); Town y = At(w, "雍"); Of(w, "qin").Gold = 5000;
            Assert.That(w.Hire(y.Place, "ji"), Is.Null);
            Assert.That(y.People, Is.EqualTo(1920 - 80));
            y.Hired = 0; y.People = 679;
            Assert.That(w.Hire(y.Place, "ji"), Does.Contain("戶"));
            y.People = 680;
            Assert.That(w.Hire(y.Place, "ji"), Is.Null); Assert.That(y.People, Is.EqualTo(600));

            Host h = First(w, "qin"); Town x = At(w, "咸陽");
            h.Troops = new List<Troop> { new Troop { Id = 9000, Type = "ji", N = 40 }, new Troop { Id = 9001, Type = "ji", N = 80 } };
            w.Season = 1;
            w.EndSeason();
            Assert.That(h.Troops[0].N, Is.EqualTo(56)); Assert.That(x.People, Is.EqualTo(4000 - 16));
            Assert.That(w.Dismiss(h.Id, 9001), Is.Null); Assert.That(x.People, Is.EqualTo(4000 - 16 + 80));
            x.People = 605;
            w.EndSeason();
            Assert.That(h.Troops[0].N, Is.EqualTo(61), "只剩五戶可以徵"); Assert.That(x.People, Is.EqualTo(600));
            h.Cell = Array.IndexOf(Terrain.Shared.Region, -1);
            w.Dismiss(h.Id, 9000); Assert.That(w.Towns.Sum(t => t.People), Is.EqualTo(w.Towns.Where(t => t != x).Sum(t => t.People) + 600), "在荒野解散，人就散了");
        }

        [Test]
        public void A_tenth_of_the_people_are_lost_when_a_town_falls()
        {
            World w = Open(); Town y = At(w, "雍");
            w.Capture(y, "shu", null);
            Assert.That(y.People, Is.EqualTo(1728));
        }
    }
}
