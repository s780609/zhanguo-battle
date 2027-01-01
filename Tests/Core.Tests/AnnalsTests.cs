using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;
using static Zhanguo.Tests.WorldTests;

namespace Zhanguo.Tests
{
    /// <summary>逐年的紀錄、大事年表和戰績：結局畫面全靠這些。</summary>
    public class AnnalsTests
    {
        private static string[] Epics(World w) => w.Epic.Select(e => e.Text).ToArray();

        [Test]
        public void Every_spring_the_towns_of_each_realm_are_written_down()
        {
            World w = Open("yan");
            Year first = w.Years.Single();
            Assert.That(first.Season, Is.EqualTo(0));
            Assert.That(first.Towns, Is.EqualTo(States.Order.Select(r => w.TownsOf(r).Count()).Append(w.Towns.Count(t => Lords.IsMinor(t.Realm))).ToArray())); Assert.That(first.Towns.Sum(), Is.EqualTo(40));
            Peaceful(w, 3); Assert.That(w.Years.Count, Is.EqualTo(1), "一年一筆");
            w.Capture(At(w, "睢陽"), "qi", null); w.Capture(At(w, "宜陽"), "qin", null);
            Assert.That(w.Census().Towns[System.Array.IndexOf(States.Order, "qin")], Is.EqualTo(first.Towns[System.Array.IndexOf(States.Order, "qin")] + 1), "現在的樣子隨時問得到");
            w.EndSeason();
            Assert.That(w.Years.Select(y => y.Season), Is.EqualTo(new[] { 0, 4 }));
            Year next = w.Years[1]; int Of(Year y, string r) => y.Towns[System.Array.IndexOf(States.Order, r)];
            Assert.That((Of(next, "qin") - Of(first, "qin"), Of(next, "han") - Of(first, "han"), Of(next, "qi") - Of(first, "qi"), next.Towns[7] - first.Towns[7]), Is.EqualTo((1, -1, 1, -1)));
        }

        [Test]
        public void The_last_line_of_the_annals_is_always_how_things_stand_now()
        {
            int qin = System.Array.IndexOf(States.Order, "qin"); World w = Open("qin"); Peaceful(w, 4); w.Affair = null; Assert.That(w.Years.Last().Season, Is.EqualTo(4)); int had = w.Years.Last().Towns[qin];
            Assert.That(w.Annals().Select(y => (y.Season, y.Towns[qin])), Is.EqualTo(w.Years.Select(y => (y.Season, y.Towns[qin])))); w.Capture(At(w, "宜陽"), "qin", null);
            Assert.That(w.Annals().Select(y => y.Season), Is.EqualTo(new[] { 0, 4 })); Assert.That(w.Annals().Last().Towns[qin], Is.EqualTo(had + 1), "同一個春天打下來的也要算");
            Peaceful(w, 1); Assert.That(w.Annals().Select(y => y.Season), Is.EqualTo(new[] { 0, 4, 5 })); foreach (Town t in w.TownsOf("qin").ToArray()) w.Capture(t, "wei", null); Assert.That((w.End, w.Annals().Last().Towns[qin]), Is.EqualTo((Ending.Fallen, 0)));
            w = Open("qin"); int start = w.Years[0].Towns[qin]; w.Capture(At(w, "宜陽"), "qin", null); Assert.That((w.Annals().First().Towns[qin], w.Annals().Last().Towns[qin]), Is.EqualTo((start, start + 1)), "開局的樣子不能跟著變");
        }

        [Test]
        public void A_very_long_game_keeps_the_whole_curve_but_not_every_year()
        {
            World w = Open(); w.Years.Clear();
            for (int i = 0; i < 200; i++) w.Years.Add(new Year { Season = i * 4, Towns = w.Census().Towns });
            w.Season = 799; w.EndSeason();
            Assert.That(w.Years.Count, Is.InRange(100, 102)); Assert.That((w.Years.First().Season, w.Years.Last().Season), Is.EqualTo((0, 800)));
            Assert.That(w.Years.Select(y => y.Season), Is.Ordered.And.Unique);
        }

        [Test]
        public void Great_events_go_into_the_chronicle_and_small_ones_do_not()
        {
            World w = Open("yan");
            w.Capture(At(w, "宜陽"), "qin", null); Assert.That(w.Epic, Is.Empty, "攻下普通的城不算大事"); Assert.That(w.News.Last().Text, Does.Contain("宜陽"));
            w.Capture(At(w, "大梁"), "qin", null); Assert.That(Epics(w), Is.EqualTo(new[] { "秦攻下魏的都城大梁" })); Assert.That(w.News.Last().Text, Is.EqualTo("秦攻下魏的都城大梁"), "大事也是消息");
            w.Season = 5; foreach (string n in Atlas.Start350["han"]) if (At(w, n).Realm == "han") w.Capture(At(w, n), "wei", null);
            Assert.That(w.Epic.Last(), Is.EqualTo((5, "韓亡國"))); Assert.That(Epics(w), Does.Contain("魏攻下韓的都城新鄭"));
            w.Capture(At(w, "洛陽"), "qin", null); Assert.That(Epics(w).Any(t => t.StartsWith("秦滅周")));
            At(w, "上黨").Mood = 3; foreach (Host h in w.HostsOf("wei")) h.Cell = World.CellOf(Atlas.Of("安邑").Id); w.EndSeason(); Assert.That(Epics(w).Last(), Does.Contain("韓復國"));
            Assert.That(w.Submit("yan", "zhao"), Is.Null); Assert.That(Epics(w).Last(), Is.EqualTo("燕向趙稱臣"));
        }

        [Test]
        public void One_realm_looming_and_the_league_against_it_are_great_events()
        {
            World w = LeagueTests.Loom(); Assert.That(Epics(w).Single(), Does.StartWith("秦一國獨大"));
            foreach (string r in States.Order) if (r != "qin") w.Nudge(r, "qin", -60);
            Assert.That(w.Rally("wei"), Is.Null); Assert.That(Epics(w).Last(), Does.Contain("合縱"));
        }

        [Test]
        public void The_death_of_a_man_from_the_histories_is_a_great_event()
        {
            World w = Open("yan"); w.Declare("qi", "wei"); w.Season++;
            Host p = w.HostOf(w.Who("龐涓")), t = w.HostOf(w.Who("田忌")); Clash Meet(Host a, Host b) => new Clash { Kind = ClashKind.Field, Host = a.Id, Foe = b.Id, Cell = b.Cell, Sides = new[] { w.SideOf(a), w.SideOf(b) } };
            Clash c = Meet(t, p); Outcome o = SiegeTests.Fight(c, true, .9, .5); o.LeadAlive[1] = false; w.Settle(c, o);
            Assert.That(Epics(w).Single(), Is.EqualTo("魏的主將龐涓戰死"));
            // 虛構的人不進年表
            Hero nobody = w.Invent("wei"); Host other = w.HostsOf("wei").First(); other.Hero = nobody; nobody.Realm = "wei";
            c = Meet(t, other); o = SiegeTests.Fight(c, true, .9, .5); o.LeadAlive[1] = false; w.Settle(c, o);
            Assert.That(w.Epic.Count, Is.EqualTo(1)); Assert.That(w.News.Any(n => n.Text.Contains(nobody.Name)));
        }

        [Test]
        public void The_chronicle_never_grows_past_two_hundred_lines()
        {
            World w = Open("yan"); Town d = At(w, "大梁");
            for (int i = 0; i < 460; i++) w.Capture(d, i % 2 == 0 ? "qin" : "wei", null);
            Assert.That(w.Epic.Count, Is.EqualTo(200)); Assert.That(SaveFile.Read(SaveFile.Write(w), out string why), Is.Not.Null, why);
        }

        [Test]
        public void The_players_own_record_counts_only_the_players_battles()
        {
            World w = Open("qin"); w.Declare("qin", "wei"); w.Declare("qi", "zhao"); w.Season++;
            Clash Meet(string a, string b) { Host x = First(w, a), y = First(w, b); return new Clash { Kind = ClashKind.Field, Host = x.Id, Foe = y.Id, Cell = y.Cell, Sides = new[] { w.SideOf(x), w.SideOf(y) } }; }
            Clash c = Meet("qin", "wei"); w.Settle(c, SiegeTests.Fight(c, true, .9, .5)); Assert.That((w.Won, w.Lost), Is.EqualTo((1, 0)));
            c = Meet("qin", "wei"); w.Settle(c, SiegeTests.Fight(c, false, .5, .9)); Assert.That((w.Won, w.Lost), Is.EqualTo((1, 1)));
            c = Meet("wei", "qin"); w.Settle(c, SiegeTests.Fight(c, false, .5, .9)); Assert.That((w.Won, w.Lost), Is.EqualTo((2, 1)), "守方打贏也算");
            c = Meet("qi", "zhao"); w.Settle(c, SiegeTests.Fight(c, true, .9, .5)); Assert.That((w.Won, w.Lost), Is.EqualTo((2, 1)));
            w.Capture(At(w, "少梁"), "qin", null); w.Capture(At(w, "睢陽"), "qi", null); Assert.That((w.Took, w.Gave), Is.EqualTo((1, 0)));
            w.Capture(At(w, "商"), "chu", null); Assert.That((w.Took, w.Gave), Is.EqualTo((1, 1)));
            At(w, "雍").Mood = 2; foreach (Host h in w.HostsOf("qin")) h.Cell = World.CellOf(Atlas.Of("咸陽").Id); w.Peace("qin", "wei"); w.EndSeason(); Assert.That(At(w, "雍").Realm, Is.EqualTo(Lords.Rebels)); Assert.That((w.Took, w.Gave), Is.EqualTo((1, 2)), "叛變也是丟");
        }

        [Test]
        public void The_most_deserving_man_is_remembered_after_he_dies()
        {
            World w = Open("qi"); Assert.That((w.Star, w.StarMerit), Is.EqualTo(((string)null, 0)));
            w.Declare("qi", "wei"); w.Season++; Host t = w.HostOf(w.Who("田忌")), p = w.HostOf(w.Who("龐涓"));
            Clash c = new Clash { Kind = ClashKind.Field, Host = t.Id, Foe = p.Id, Cell = p.Cell, Sides = new[] { w.SideOf(t), w.SideOf(p) } }; w.Settle(c, SiegeTests.Fight(c, true, .9, .5));
            int merit = w.Who("田忌").Merit; Assert.That(merit, Is.GreaterThan(30)); Assert.That((w.Star, w.StarMerit), Is.EqualTo(("田忌", merit)), "別國的龐涓不算");
            Peaceful(w, 1); Assert.That(w.Star, Is.EqualTo("田忌"), "郡守一季 5 點，還沒追上");
            c = new Clash { Kind = ClashKind.Field, Host = p.Id, Foe = t.Id, Cell = t.Cell, Sides = new[] { w.SideOf(p), w.SideOf(t) } }; Outcome o = SiegeTests.Fight(c, true, .9, .5); o.LeadAlive[1] = false; w.Settle(c, o);
            Assert.That(w.Who("田忌"), Is.Null); Assert.That((w.Star, w.StarMerit), Is.EqualTo(("田忌", merit)));
        }

        /* ---- 結語 ---- */

        private static World Ended(string me, Ending how, int began = 350)
        {
            World w = World.Open(me, 7, began); w.Season = 50;
            switch (how)
            {
                case Ending.Fallen: foreach (Town t in w.TownsOf(me).ToArray()) w.Capture(t, me == "yan" ? "qi" : "yan", null); break;
                case Ending.Unified: foreach (Town t in w.Towns.Where(t => t.Realm != me).ToArray()) w.Capture(t, me, null); break;
                case Ending.Hegemon: w.Streak = 4; break;
                case Ending.TimeUp: w.Season = 120; break;
            }
            Assert.That(w.End, Is.EqualTo(how)); return w;
        }

        [Test]
        public void Every_realm_has_its_own_last_words_for_every_ending()
        {
            var all = new HashSet<string>();
            foreach (Ending how in new[] { Ending.Fallen, Ending.Unified, Ending.Hegemon, Ending.TimeUp })
                foreach (string me in States.Order)
                {
                    (string title, string text) = Epilogue.Of(Ended(me, how)); Assert.That(title.Length, Is.InRange(2, 4)); Assert.That(text.Length, Is.InRange(40, 130), text);
                    Assert.That(text, Does.Contain(Lords.Name(me))); Assert.That(text, Does.Contain("真正的歷史").And.Contain("前 "), "都和真正的歷史對照"); Assert.That(all.Add(text), $"{me} {how} 和別的一樣");
                }
            World still = Open("qin"); Assert.That(Epilogue.Of(still), Is.EqualTo(((string)null, (string)null)), "還沒結束");
        }

        [Test]
        public void The_second_opening_has_its_own_last_words()
        {
            var old = new HashSet<string>(Epoch.All[0].Rose.Values.Concat(Epoch.All[0].Then.Values).Concat(Epoch.All[0].Fell.Values.Select(v => v.How))); var all = new HashSet<string>();
            foreach (Ending how in new[] { Ending.Fallen, Ending.Unified, Ending.Hegemon, Ending.TimeUp })
                foreach (string me in States.Order)
                {
                    string text = Epilogue.Of(Ended(me, how, 286)).Text; Assert.That(text.Length, Is.InRange(40, 130), text); Assert.That(text, Does.Contain("真正的歷史").And.Contain("前 ")); Assert.That(all.Add(text), text);
                    Assert.That(old.Where(text.Contains), Is.Empty, "不能講前 350 年那一局的話");
                }
            Assert.That(Epilogue.Of(Ended("qin", Ending.Unified, 286)).Text, Does.Contain("早了 53 年"), "第 50 季是前 274 年");
            Assert.That(Epilogue.Of(Ended("chu", Ending.TimeUp, 286)).Text, Does.Contain("前 256 年"));
        }

        [Test]
        public void The_last_words_count_the_years()
        {
            Assert.That(Epilogue.Of(Ended("qin", Ending.Unified)).Text, Does.Contain("早了 117 年"), "前 338 年統一，秦王政是前 221 年");      // 第 50 季是前 338 年
            Assert.That(Epilogue.Of(Ended("han", Ending.Fallen)).Text, Does.Contain("前 230 年").And.Contain("早了 108 年"));
            World late = Ended("han", Ending.Fallen); late.Season = 520; Assert.That(Epilogue.Of(late).Text, Does.Contain("晚了 10 年"), "繼續打下去，撐得比真正的韓國久");
            World w = Ended("zhao", Ending.TimeUp); Assert.That(Epilogue.Of(w).Text, Does.Contain($"{w.TownsOf("zhao").Count()} 城").And.Contain($"第 {w.Ranking().IndexOf("zhao") + 1}"));
            World tie = Ended("yan", Ending.Hegemon); tie.Onward = true; Assert.That(Epilogue.Of(tie).Title, Is.Null, "選了繼續打下去就還沒完");
        }
    }
}
