using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;
using static Zhanguo.Tests.WorldTests;

namespace Zhanguo.Tests
{
    /// <summary>民心：怎麼來的、怎麼變，低到底就叛變；亡了的國會復國。</summary>
    public class MoodTests
    {
        private static World Open(string player = "qin") => Bare(player);
        private static int Points(World w, Town t, string why) => w.Causes(t).Where(c => c.Why == why).Sum(c => c.Points);
        private static int Goal(World w, string town) => w.Goal(At(w, town));

        [Test]
        public void Every_cause_of_the_mood_is_listed_and_adds_up()
        {
            World w = Open(); Town y = At(w, "雍"), x = At(w, "咸陽"); First(w, "qin").Cell = World.CellOf(At(w, "商").Place);
            Assert.That((w.Goal(y), w.Goal(x)), Is.EqualTo((60, 65)));
            w.SetTax("qin", 0); Assert.That(w.Goal(y), Is.EqualTo(72)); w.SetTax("qin", 2); Assert.That(w.Goal(y), Is.EqualTo(36)); w.SetTax("qin", 1);
            y.Level[World.Office] = 2; Assert.That(w.Goal(y), Is.EqualTo(72)); y.Level[World.Office] = 0;
            Assert.That(Goal(w, "商"), Is.EqualTo(70), "有軍隊駐守"); Assert.That(Points(w, At(w, "商"), "駐軍"), Is.EqualTo(10));
            y.People = 2640; Assert.That(w.Goal(y), Is.EqualTo(50), "比住得下的多一成"); y.People = 5000; Assert.That(w.Goal(y), Is.EqualTo(40)); y.People = 1920;
            Of(w, "qin").Broke = true; Assert.That(w.Goal(y), Is.EqualTo(50)); Of(w, "qin").Hungry = true; Assert.That(w.Goal(y), Is.EqualTo(30)); Of(w, "qin").Broke = Of(w, "qin").Hungry = false;
            First(w, "wei").Siege = y.Place; Assert.That(w.Goal(y), Is.EqualTo(50)); First(w, "wei").Siege = -1;
            foreach (Town t in w.Towns) Assert.That(M.Clamp(w.Causes(t).Sum(c => c.Points), 0, 100), Is.EqualTo(w.Goal(t)));
        }

        [Test]
        public void New_subjects_resent_the_conqueror_for_years_and_every_other_conquest_makes_it_worse()
        {
            World w = Open(); w.Season = 40;
            w.Capture(At(w, "宜陽"), "qin", null);
            Assert.That(At(w, "宜陽").Mood, Is.EqualTo(30)); Assert.That(Goal(w, "宜陽"), Is.EqualTo(30)); Assert.That(Goal(w, "雍"), Is.EqualTo(60), "舊土不受影響");
            w.Season = 45; Assert.That(Goal(w, "宜陽"), Is.EqualTo(40), "每季回 2");
            w.Capture(At(w, "少梁"), "qin", null); w.Capture(At(w, "平陽"), "qin", null);
            Assert.That(Goal(w, "宜陽"), Is.EqualTo(20)); Assert.That(Goal(w, "少梁"), Is.EqualTo(10));
            w.Season = 52; Assert.That(Points(w, At(w, "宜陽"), "連年用兵"), Is.EqualTo(-20), "別的城攻下還不滿八季"); w.Season = 53; Assert.That(Points(w, At(w, "宜陽"), "連年用兵"), Is.Zero);
            w.Season = 55; Assert.That(Goal(w, "少梁"), Is.EqualTo(50)); Assert.That(Goal(w, "宜陽"), Is.EqualTo(60));
            w.Capture(At(w, "少梁"), "wei", null);
            Assert.That(At(w, "少梁").Mood, Is.EqualTo(50), "收復自己的故土"); Assert.That(Goal(w, "少梁"), Is.EqualTo(60));
        }

        [Test]
        public void The_mood_walks_towards_its_goal_a_quarter_at_a_time()
        {
            World w = Open(); Town y = At(w, "雍");
            foreach ((int from, int to) in new[] { (60, 60), (59, 60), (52, 54), (40, 45), (20, 26), (62, 61), (80, 75), (100, 94) })
            {
                y.Mood = from; y.People = 1920; w.Season = 1;
                w.EndSeason();
                Assert.That(y.Mood, Is.EqualTo(to), $"從 {from} 起");
            }
            Assert.That(At(w, "睢陽").Mood, Is.EqualTo(60), "小國的不變");
        }

        /// <summary>秦一年內連下幾城，都不駐軍，走過 n 季。</summary>
        private static World Blitz(Action<World> then, int towns = 3, int n = 14)
        {
            World w = Open("yan"); w.Hosts.RemoveAll(h => h.Realm != "qin"); First(w, "qin").Troops.Clear();
            foreach (Realm r in w.Realms) r.Gold = 100000;
            foreach (string town in new[] { "宜陽", "少梁", "平陽", "雕陰", "安邑" }.Take(towns)) { w.Capture(At(w, town), "qin", null); w.EndSeason(); }
            then(w);
            for (int i = 0; i < n; i++) { foreach (Realm r in w.Realms) r.Grain = 500; w.EndSeason(); }
            return w;
        }
        private static int Lost(World w) => w.News.Count(n => n.Text.StartsWith("秦的") && n.Text.Contains("叛"));

        [Test]
        public void Taking_too_much_too_fast_ends_in_revolt_unless_it_is_held_down_or_bought_off()
        {
            Assert.That(Lost(Blitz(w => { })), Is.GreaterThan(0), "不駐軍、不減稅");
            Assert.That(Lost(Blitz(w => w.SetTax("qin", 0))), Is.Zero, "三座：減稅就撐得過去"); Assert.That(Lost(Blitz(w => w.SetTax("qin", 0), 5)), Is.GreaterThan(0), "五座：光減稅不夠");
            Assert.That(Lost(Blitz(w => { foreach (Town t in w.TownsOf("qin")) t.Level[World.Office] = 2; })), Is.Zero, "官署也管用");
            Assert.That(Lost(Blitz(w => w.SetTax("qin", 2))), Is.GreaterThan(Lost(Blitz(w => { }))), "重稅更糟");
            Assert.That(Lost(Blitz(w => { foreach (Town t in w.TownsOf("qin").ToArray()) w.Hosts.Add(new Host { Id = w.NextId++, Realm = "qin", Cell = World.CellOf(t.Place), Guard = 8, Troops = { new Troop { Id = w.NextId++, Type = "ji", N = 80 } } }); })), Is.Zero, "每座城都有駐軍");
        }

        [Test]
        public void An_army_without_soldiers_holds_nothing_down()
        {
            World w = Open(); Town y = At(w, "雍"); Host q = First(w, "qin"); q.Cell = World.CellOf(y.Place);
            Assert.That(Points(w, y, "駐軍"), Is.EqualTo(10));
            q.Troops.Clear(); Assert.That(Points(w, y, "駐軍"), Is.Zero, "只剩主將的親衛"); y.Mood = 2; w.SetTax("qin", 2);
            Assert.That(w.Goal(y), Is.GreaterThan(World.Revolt), "目標沒有低到會叛變"); Assert.That(w.Shaky(y), "可是民心已經見底，這一季就會叛"); w.EndSeason();
            Assert.That(y.Realm, Is.EqualTo(Lords.Rebels));
        }

        [Test]
        public void A_general_left_without_soldiers_gets_out_of_a_town_in_revolt()
        {
            World w = Open(); Town y = At(w, "雍"); Host q = First(w, "qin"); q.Cell = World.CellOf(y.Place); q.Troops.Clear(); y.Mood = 2;
            w.EndSeason();
            Assert.That(y.Realm, Is.EqualTo(Lords.Rebels));
            Assert.That(w.Hosts, Does.Contain(q)); Assert.That(q.Cell, Is.Not.EqualTo(World.CellOf(y.Place)), "不能和叛民待在同一座城裡");
            Assert.That(w.TownAt(q)?.Realm, Is.EqualTo("qin")); Assert.That(q.Guard, Is.Positive);
        }

        [Test]
        public void A_small_town_does_not_gain_people_by_rebelling()
        {
            World w = Open(); Town y = At(w, "雍"); y.Mood = 2; y.People = 450; w.Season = 1; First(w, "qin").Cell = World.CellOf(Atlas.Of("咸陽").Id);
            w.EndSeason();
            Assert.That(y.Realm, Is.EqualTo(Lords.Rebels)); Assert.That(y.People, Is.EqualTo(450)); Assert.That(w.HostsOf(Lords.Rebels).Single().Troops.Count, Is.EqualTo(3));
        }

        [Test]
        public void A_town_in_revolt_goes_back_to_its_old_master()
        {
            World w = Open("yan"); Town y = At(w, "宜陽"); w.Capture(y, "qin", null);
            y.Level[World.Market] = 2; y.Mood = 13; y.People = 1700;
            foreach (Host h in w.HostsOf("han").ToArray()) w.Hosts.Remove(h);
            w.EndSeason();
            Assert.That(y.Realm, Is.EqualTo("han")); Assert.That(y.Mood, Is.EqualTo(60)); Assert.That(y.Level[World.Market], Is.EqualTo(2), "自己人回來，東西沒壞");
            Assert.That(w.AtWar("qin", "han"), Is.False, "韓還在，要不要為它開戰由雙方自己決定");
            Host up = w.HostsOf("han").Single();
            Assert.That(w.TownAt(up), Is.SameAs(y)); Assert.That(up.Troops.Select(t => t.Type), Is.EqualTo(new[] { "ji", "ji", "nu" })); Assert.That(up.General, Is.Null);
            Assert.That(y.Watch.Count, Is.EqualTo(2)); Assert.That(y.Watch.All(t => t.N == t.Full));
            Assert.That(w.News.Any(n => n.Text.Contains("宜陽") && n.Text.Contains("韓")));
        }

        [Test]
        public void A_fallen_state_rises_again_and_is_at_war_at_once()
        {
            World w = Open("yan");
            foreach (string n in Atlas.Start350["han"].Reverse()) w.Capture(At(w, n), "wei", null);
            Assert.That(Of(w, "han").Dead);
            foreach (Host h in w.Hosts.Where(h => h.Realm == "wei").ToArray()) h.Cell = World.CellOf(Atlas.Of("大梁").Id);
            Town y = At(w, "上黨"); y.Mood = 3; Of(w, "han").Gold = 77; Of(w, "han").Broke = true;
            w.EndSeason();
            Realm han = Of(w, "han");
            Assert.That(han.Dead, Is.False); Assert.That(y.Realm, Is.EqualTo("han")); Assert.That((han.Broke, han.Tax), Is.EqualTo((false, 1))); Assert.That(han.Gold, Is.EqualTo(300)); Assert.That(han.Grain, Is.EqualTo(300));
            Assert.That(w.HostsOf("han").Count(), Is.EqualTo(1));
            Assert.That(w.Hostile("wei", "han")); Assert.That(w.News.Any(n => n.Text.Contains("韓復國")));
            Assert.That(SaveFile.Read(SaveFile.Write(w), out string why), Is.Not.Null, why);
            w.Turn = 1; w.Stage = 0; w.Player = "";
            for (int until = w.Season + 6; w.Season < until && w.End == Ending.None;) Regent.Step(w);      // 復國後各國照常輪流
        }

        [Test]
        public void A_realms_own_town_turns_rebel_and_can_be_won_back()
        {
            World w = Open(); Town y = At(w, "雍"); Realm rebels = Of(w, Lords.Rebels);
            Assert.That((rebels.Dead, rebels.Minor, w.Realms.Count), Is.EqualTo((true, true, 17)));
            Assert.That(w.Declare("qin", Lords.Rebels), Is.Not.Null, "平時沒有叛民");
            y.Mood = 2; First(w, "qin").Cell = World.CellOf(Atlas.Of("咸陽").Id);
            w.EndSeason();
            Assert.That(y.Realm, Is.EqualTo(Lords.Rebels)); Assert.That(rebels.Dead, Is.False); Assert.That(w.Hostile("qin", Lords.Rebels)); Assert.That(Lords.Name(Lords.Rebels), Is.EqualTo("叛民"));
            Assert.That(SaveFile.Write(SaveFile.Read(SaveFile.Write(w), out _)), Is.EqualTo(SaveFile.Write(w)));
            Host q = First(w, "qin"), rose = w.HostsOf(Lords.Rebels).Single();
            foreach (Clash c in new[] { new Clash { Kind = ClashKind.Field, Host = q.Id, Foe = rose.Id, Cell = q.Cell } }) { c.Sides = new[] { w.SideOf(q), w.SideOf(y) }; Assert.That(Odds.Chance(c), Is.GreaterThan(.6), "正常的軍隊打得贏"); }
            w.EndTurn(); RegentTests.Run(w);
            Assert.That(y.Realm, Is.EqualTo(Lords.Rebels), "叛民守著，不會自己散掉");
            w.Capture(y, "qin", q);
            Assert.That(rebels.Dead); Assert.That(y.Mood, Is.EqualTo(50)); Assert.That(w.HostsOf(Lords.Rebels), Is.Empty); Assert.That(w.News.Last().Text, Is.EqualTo("叛民平定了"), "不說亡國");
        }

        [TestCase(false)] [TestCase(true)]
        public void Every_town_that_turns_rebel_is_at_war_with_its_old_lord(bool truce)
        {
            // 叛民已經有城了，另一國的城才自立：一樣要和原主打，就算之前停過戰
            World w = Open(); At(w, "鄴").Mood = 2; w.EndSeason();
            Assert.That(At(w, "鄴").Realm, Is.EqualTo(Lords.Rebels)); Assert.That(w.AtWar("qin", Lords.Rebels), Is.False);
            if (truce) { w.Declare("qin", Lords.Rebels); w.Peace("qin", Lords.Rebels); }
            At(w, "雍").Mood = 2; First(w, "qin").Cell = World.CellOf(Atlas.Of("咸陽").Id); w.EndSeason();
            Assert.That(At(w, "雍").Realm, Is.EqualTo(Lords.Rebels)); Assert.That(w.Hostile("qin", Lords.Rebels));
            int since = w.Between("wei", Lords.Rebels).War; At(w, "少梁").Mood = 2; First(w, "wei").Cell = World.CellOf(Atlas.Of("大梁").Id); w.HostsOf("wei").Last().Cell = World.CellOf(Atlas.Of("大梁").Id); w.EndSeason();
            Assert.That(At(w, "少梁").Realm, Is.EqualTo(Lords.Rebels)); Assert.That(w.Between("wei", Lords.Rebels).War, Is.EqualTo(since), "本來就在打，不用重新開戰");
        }

        [Test]
        public void Capitals_last_towns_garrisoned_and_besieged_towns_do_not_revolt()
        {
            World w = Open("yan"); First(w, "qin").Cell = World.CellOf(Atlas.Of("雍").Id);
            foreach (string n in Atlas.Start350["qin"]) At(w, n).Mood = 0;
            At(w, "商").Mood = 60; First(w, "wei").Siege = At(w, "狄道").Place; w.Pacts.Add(new Pact { A = "wei", B = "qin", War = 0 });
            w.EndSeason();
            Assert.That(Atlas.Start350["qin"].Select(n => At(w, n).Realm), Is.All.EqualTo("qin"));
            World v = Open("yan"); foreach (string n in new[] { "武陽", "薊" }) v.Capture(At(v, n), "qi", null);
            v.Hosts.RemoveAll(h => h.Realm == "yan"); At(v, "孤竹").Mood = 0;
            v.EndSeason();
            Assert.That(At(v, "孤竹").Realm, Is.EqualTo("yan"), "最後一城");
        }

        [Test]
        public void A_revolt_against_the_player_does_not_break_the_turn()
        {
            World w = Open("qin"); Town y = At(w, "商"); y.Mood = 1; First(w, "qin").Cell = World.CellOf(Atlas.Of("咸陽").Id);
            w.Build(y.Place, World.Farm); w.Build(y.Place, World.Wall); w.Hire(y.Place, "ji");
            w.EndTurn(); RegentTests.Run(w);
            Assert.That(y.Realm, Is.EqualTo(Lords.Rebels)); Assert.That(w.PlayerTurn); Assert.That((y.Building, y.Queue.Count, y.Coming.Count), Is.EqualTo((0, 0, 0)));
            Assert.That(w.End, Is.EqualTo(Ending.None));
            w.EndTurn(); RegentTests.Run(w); Assert.That(w.PlayerTurn);
        }

        [Test]
        public void Towns_about_to_revolt_are_pointed_out_in_time()
        {
            World w = Open(); Town y = WorldTests.At(w, "鄴"), x = WorldTests.At(w, "咸陽");
            y.Realm = "qin"; y.Taken = w.Season; y.Mood = 30; w.SetTax("qin", 2);
            w.Hosts.RemoveAll(h => h.Cell == World.CellOf(y.Place));
            Assert.That(w.Goal(y), Is.LessThan(World.Revolt)); Assert.That(w.Shaky(y));
            y.Mood = 50; Assert.That(w.Shaky(y), Is.False, "還早"); y.Mood = 30;
            Host h = First(w, "qin"); int was = h.Cell; h.Cell = World.CellOf(y.Place); Assert.That(w.Shaky(y), Is.False, "有軍隊守著"); h.Cell = was;
            w.SetTax("qin", 0); Assert.That(w.Goal(y), Is.GreaterThanOrEqualTo(World.Revolt)); Assert.That(w.Shaky(y), Is.False);
            x.Mood = 5; Assert.That(w.Shaky(x), Is.False, "都城不叛");
        }

        [Test]
        public void A_town_that_will_revolt_at_the_end_of_this_season_is_pointed_out_even_while_its_mood_climbs()
        {
            World w = Open(); Town y = At(w, "雍"); Host q = First(w, "qin"); q.Cell = World.CellOf(Atlas.Of("咸陽").Id);
            Assert.That(w.Goal(y), Is.GreaterThan(World.Unrest), "照理會慢慢好起來");
            y.Mood = 14; Assert.That((w.Rises(y), w.Shaky(y)), Is.EqualTo((false, false)), "剛好撐得過去");
            y.Mood = 13; Assert.That((w.Rises(y), w.Shaky(y)), Is.EqualTo((true, true)), "剛中了流言，等不到好起來");
            q.Cell = World.CellOf(y.Place); Assert.That((w.Rises(y), w.Shaky(y)), Is.EqualTo((false, false)), "有軍隊守著"); q.Cell = World.CellOf(Atlas.Of("咸陽").Id);
            w.EndSeason(); Assert.That(y.Realm, Is.EqualTo(Lords.Rebels));
        }
    }
}
