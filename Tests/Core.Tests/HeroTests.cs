using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;
using static Zhanguo.Tests.WorldTests;

namespace Zhanguo.Tests
{
    /// <summary>武將：名冊、差事、能力、功勞、忠誠、戰死與被俘。</summary>
    public class HeroTests
    {
        private static Hero Who(World w, string name) => w.Who(name) ?? throw new AssertionException($"沒有{name}");

        [Test]
        public void The_roster_is_complete_and_every_name_is_unique()
        {
            foreach (Epoch era in Epoch.All)
            {
                Assert.That(era.People.Select(e => e.Name).Distinct().Count(), Is.EqualTo(era.People.Length));
                foreach (Roster.Entry e in era.People)
                {
                    string who = $"{era.Year} {e.Name}";
                    Assert.That(e.Name.Length, Is.InRange(2, 4), who); Assert.That(e.Name, Does.Not.Contain(" ")); Assert.That(e.Name, Is.Not.EqualTo(Clash.Nameless));
                    Assert.That(States.Order, Does.Contain(e.At), who); Assert.That(Atlas.Start350.ContainsKey(e.Home), who);
                    Assert.That(e.Skill.Length, Is.EqualTo(4), who); Assert.That(e.Skill, Is.All.InRange(1, 100), who);
                    Assert.That((e.Base, e.Year <= era.Year && e.Year > era.Year - 31), Is.EqualTo((era.Year, true)), who); Assert.That(e.Age, Is.InRange(15, 65), who);
                    Assert.That(e.Note, Does.StartWith("虛構").Or.Contain("《"), who + "：史書人物要寫出處，不然就寫虛構");
                    Assert.That(era.Fictional(e.Name), Is.EqualTo(e.Note.StartsWith("虛構")), who);
                    if (e.Post != null) Assert.That(e.Year, Is.EqualTo(era.Year), who);
                    if (e.Post != null && e.Post != Roster.Army && e.Post != Roster.Border && e.Post != Roster.Wild) Assert.That(era.Towns[e.At], Does.Contain(e.Post), who);
                }
                foreach (string id in States.Order)
                {
                    Assert.That(era.People.Count(e => e.At == id && e.Post == Roster.Army), Is.EqualTo(1), $"{era.Year} {id} 的主將"); Assert.That(era.People.Count(e => e.At == id && e.Post == Roster.Border), Is.EqualTo(era.Outposts.Count(o => o.Realm == id)), $"{era.Year} {id} 的邊將");
                    Assert.That(era.People.Count(e => e.At == id && e.Year == era.Year && e.Post != Roster.Wild), Is.InRange(3, 6), $"{era.Year} {id}");
                }
            }
            Assert.That(Roster.Fictional("龐涓"), Is.False); Assert.That(Roster.Fictional("趙澹")); Assert.That(Roster.Fictional("沒聽過的人"), "名冊裡沒有的都是虛構的");
        }

        [Test]
        public void Every_great_state_opens_with_three_or_four_people_and_the_same_generals_as_before()
        {
            World w = Open();
            foreach ((string realm, string general, string keeper) in new[] { ("qin", "商鞅", "景監"), ("chu", "景舍", "昭奚恤"), ("qi", "田忌", "鄒忌"), ("yan", "燕固", "召和"), ("zhao", "趙澹", "大戊午"), ("wei", "龐涓", "白圭"), ("han", "孔夜", "申不害") })
            {
                Assert.That(First(w, realm).General, Is.EqualTo(general)); Assert.That(Roster.Chief(realm), Is.EqualTo(general));
                Assert.That(At(w, Atlas.Start350[realm][0]).Keeper?.Name, Is.EqualTo(keeper), realm);
                Assert.That(w.HeroesOf(realm).Count(), Is.InRange(3, 4), realm);
            }
            foreach ((string town, string who) in new[] { ("安邑", "龍賈"), ("代", "趙疵"), ("陳", "子發") }) Assert.That(w.Inside(At(w, town)).Single().General, Is.EqualTo(who));
            foreach (Host h in w.Hosts.Where(h => Lords.IsMinor(h.Realm))) Assert.That(h.Hero, Is.Null, "小國沒有武將");
            Assert.That(w.Heroes.Select(h => h.Name).Distinct().Count(), Is.EqualTo(w.Heroes.Count));
            Hero p = Who(w, "龐涓"), s = Who(w, "孫臏");
            Assert.That((w.HostOf(p), w.TownOf(p), p.Realm, w.AgeOf(p)), Is.EqualTo((First(w, "wei"), (Town)null, "wei", 40)));
            Assert.That((w.HostOf(s), w.TownOf(s)), Is.EqualTo(((Host)null, (Town)null)));
            w.Season = 41; Assert.That(w.AgeOf(p), Is.EqualTo(50));
        }

        [Test]
        public void The_second_opening_has_its_own_people()
        {
            World w = EpochTests.Later();
            foreach ((string realm, string general, string keeper) in new[] { ("qin", "白起", "魏冉"), ("chu", "景陽", "昭常"), ("qi", "觸子", "貂勃"), ("yan", "樂毅", "劇辛"), ("zhao", "廉頗", "李兌"), ("wei", "晉鄙", "田文"), ("han", "暴鳶", "韓珉") })
            {
                Assert.That((First(w, realm).General, w.Epoch.Chief(realm)), Is.EqualTo((general, general))); Assert.That(At(w, w.Epoch.Towns[realm][0]).Keeper?.Name, Is.EqualTo(keeper), realm);
            }
            foreach ((string town, string who) in new[] { ("安邑", "芒卯"), ("代", "韓徐為"), ("睢陽", "達子"), ("陳", "莊蹻") }) Assert.That(w.Inside(At(w, town)).Single().General, Is.EqualTo(who));
            Assert.That(At(w, "宜陽").Keeper?.Name, Is.EqualTo("向壽"));
            Assert.That((w.AgeOf(Who(w, "司馬錯")), Roster.Of("司馬錯").Age, w.Who("商鞅")), Is.EqualTo((62, 28, (Hero)null)));
            Epoch first = Epoch.Of(350), later = Epoch.Of(286); foreach (string both in new[] { "司馬錯", "蘇秦" }) Assert.That((later.Who(both).Age, later.Who(both).Note), Is.Not.EqualTo((first.Who(both).Age, first.Who(both).Note)), both);
            foreach (Hero h in w.Heroes) Assert.That(w.Fits(h), h.Name);
            foreach (Host h in w.Hosts) h.Troops.Clear();
            while (w.Date != "前 270 年 春") w.EndSeason();
            Assert.That((Who(w, "范雎").Home, Who(w, "范雎").Visit ?? Who(w, "范雎").Realm, w.AgeOf(Who(w, "范雎"))), Is.EqualTo(("wei", "qin", 40)), "魏國人，先到秦國求見；受辱那件事先發生的話，已經在秦國做事了");
        }

        [Test]
        public void People_turn_up_in_the_year_history_gives_them_and_only_once()
        {
            World w = Open();
            Assert.That(w.Who("公孫衍"), Is.Null); Assert.That(w.Who("檀子").Realm, Is.Empty, "一開始就在，但還沒有人用他");
            foreach (Host h in w.Hosts) h.Troops.Clear();
            while (w.Date != "前 333 年 春") w.EndSeason();
            Hero y = Who(w, "公孫衍");
            Assert.That((y.Realm, y.Home, w.AgeOf(y)), Is.EqualTo(("", "wei", Roster.Of("公孫衍").Age)));
            w.Heroes.Remove(y);
            Peaceful(w, 8);
            Assert.That(w.Who("公孫衍"), Is.Null, "死了就不會再來"); Assert.That(w.Heroes.Select(h => h.Name).Distinct().Count(), Is.EqualTo(w.Heroes.Count));
        }

        /* ---- 帶進戰鬥和行軍 ---- */

        private static Hero Someone(int lead = 30, int valor = 30, int wit = 30, int rule = 30, Trait trait = Trait.None) => new Hero { Name = "甲", Home = "qin", Realm = "qin", Skill = new[] { lead, valor, wit, rule }, Trait = trait };
        private static Side Troops(string realm, int gold, Hero by = null)
        {
            int n = 0;
            var h = new Host { Realm = realm, Hero = by, Guard = World.GuardMost(by?.Skill[Hero.Valor] ?? Hero.Plain) };
            foreach (string t in Army.AutoPicks(realm, gold).SelectMany(e => Enumerable.Repeat(e.Key, e.Value))) h.Troops.Add(new Troop { Id = ++n, Type = t, N = Army.UnitSize(t) });
            return new World().SideOf(h);
        }

        [Test]
        public void A_first_rate_general_is_worth_ten_to_twenty_points_and_a_plain_one_nothing()
        {
            Assert.That(World.GuardMost(Hero.Plain), Is.EqualTo(World.GuardFull)); Assert.That(World.GuardMost(90), Is.EqualTo(38));
            foreach (string id in States.Order)
                foreach (int gold in new[] { 1000, 1500 })
                {
                    Assert.That(Odds.Chance(Troops(id, gold, Someone(90, 90)), Troops(id, gold)), Is.InRange(.60, .70), $"{id} {gold}");
                    Assert.That(Odds.Chance(Troops(id, gold), Troops(id, gold, Someone(90, 90))), Is.InRange(.30, .40), $"{id} {gold}");
                    Assert.That(Odds.Chance(Troops(id, gold, Someone()), Troops(id, gold)), Is.EqualTo(.5).Within(1e-9), $"{id} {gold}");
                    double lead = Odds.Chance(Troops(id, gold, Someone(90)), Troops(id, gold)), valor = Odds.Chance(Troops(id, gold, Someone(valor: 90)), Troops(id, gold));
                    Assert.That(lead, Is.InRange(valor - .005, valor + .06), $"{id} {gold}：帶兵先看統，兵越多越要緊");
                }
        }

        [Test]
        public void Each_trait_only_counts_where_it_should()
        {
            double Win(Trait t, int side, double wall) => Odds.Chance(new Clash { Wall = wall, Sides = new[] { Troops("wei", 1500, side == 0 ? Someone(trait: t) : null), Troops("wei", 1500, side == 1 ? Someone(trait: t) : null) } });
            double field = Win(Trait.None, 0, 1), storm = Win(Trait.None, 0, 1.8);
            Assert.That(field, Is.EqualTo(.5).Within(1e-9));
            Assert.That((Win(Trait.Rush, 0, 1) > field, Win(Trait.Rush, 0, 1.8) > storm, Win(Trait.Rush, 1, 1) == field), Is.EqualTo((true, true, true)), "急攻：動手的一方");
            Assert.That((Win(Trait.Hold, 1, 1) < field, Win(Trait.Hold, 1, 1.8) < storm, Win(Trait.Hold, 0, 1) == field), Is.EqualTo((true, true, true)), "善守：被打的一方");
            Assert.That((Win(Trait.Ruse, 0, 1) > field, Win(Trait.Ruse, 1, 1) < field, Win(Trait.Ruse, 0, 1.8) == storm), Is.EqualTo((true, true, true)), "善謀：只有野戰");
            Assert.That(Win(Trait.Breach, 0, 1.8), Is.EqualTo(Win(Trait.None, 0, 1.56)).Within(1e-9), "善攻城：城牆多出來的八成只算五成六"); Assert.That(Win(Trait.Breach, 1, 1.8), Is.EqualTo(storm)); Assert.That(Win(Trait.Breach, 0, 1), Is.EqualTo(field));
            foreach (Trait t in new[] { Trait.Care, Trait.Swift, Trait.Thrift, Trait.Till, Trait.Trade, Trait.Build, Trait.Heart }) Assert.That(Win(t, 0, 1), Is.EqualTo(field), t.ToString());
            Assert.That(Win(Trait.Rush, 0, 1), Is.InRange(.55, .60));
        }

        [Test]
        public void Winter_wits_and_swiftness_change_how_far_an_army_goes()
        {
            World w = Open(); Host h = First(w, "qin");
            h.Hero = null; Assert.That((w.StepsOf(h, 0), w.StepsOf(h, 3)), Is.EqualTo((100, 75)));
            h.Hero = Someone(wit: 80); Assert.That(w.StepsOf(h, 0), Is.EqualTo(110)); h.Hero = Someone(wit: 80, trait: Trait.Swift); Assert.That(w.StepsOf(h, 0), Is.EqualTo(125)); Assert.That(w.StepsOf(h, 7), Is.EqualTo(93.75));
            Peaceful(w, 1); Assert.That(h.Points, Is.EqualTo(125)); Peaceful(w, 2); Assert.That((w.Season, h.Points), Is.EqualTo((3, 93.75)));
            h.Route.Add(h.Cell + 1); h.Points = 40; Peaceful(w, 1); Assert.That(h.Points, Is.EqualTo(165), "路上剩的零頭照樣留著");
            Assert.That(SaveFile.Read(SaveFile.Write(w), out string _), Is.Null.Or.Not.Null);
            Assert.That(First(Open(), "qi").Points, Is.GreaterThan(115), "開局第一季就算：田忌疾行");
        }

        [Test]
        public void The_guard_follows_the_valor_of_whoever_leads()
        {
            World w = Open(); Host h = First(w, "qin"); h.Hero = Someone(valor: 90); h.Guard = 32;
            Peaceful(w, 1); Assert.That(h.Guard, Is.GreaterThan(32)); Peaceful(w, 4); Assert.That(h.Guard, Is.EqualTo(38));
            h.Hero = null; Peaceful(w, 1); Assert.That(h.Guard, Is.EqualTo(32), "換人以後，多出來的親衛跟著走了");
        }

        private static (World W, Clash C, Host Mine, Host Foe) Meet(Hero by = null, int supply = 100)
        {
            World w = Open(); w.Declare("qin", "han"); w.EndSeason();
            Host q = First(w, "qin"), h = First(w, "han"); Place at = Atlas.Of("睢陽");
            q.Cell = Terrain.Shared.At(at.X - 60, at.Z); h.Cell = q.Cell + 1; q.Points = 100;
            if (q.Hero != null) w.Heroes.Remove(q.Hero); q.Hero = by; if (by != null) w.Heroes.Add(by); q.Supply = supply; q.Guard = World.GuardMost(q);
            q.Troops = new List<Troop> { new Troop { Id = 9001, Type = "ji", N = 80 }, new Troop { Id = 9002, Type = "nu", N = 1 } };
            Assert.That(w.Attack(q.Id, h.Id), Is.Null);
            return (w, w.Next(), q, h);
        }

        [Test]
        public void A_caring_general_gets_more_of_the_wounded_back()
        {
            foreach ((Trait t, bool won, int left) in new[] { (Trait.None, true, 59), (Trait.None, false, 53), (Trait.Care, true, 65), (Trait.Care, false, 57) })
            {
                (World w, Clash c, Host q, _) = Meet(Someone(trait: t));
                Outcome o = SiegeTests.Fight(c, won, .625, .625); o.Guard[0] = c.Sides[0].Guard;
                w.Settle(c, o);
                Assert.That(q.Troops[0].N, Is.EqualTo(left), $"{t} {won}");
            }
        }

        [Test]
        public void Hungry_men_stay_out_of_the_fight_but_are_not_lost()
        {
            foreach ((int supply, double fit) in new[] { (100, 1), (30, 1), (15, .96), (0, .92) }) Assert.That(new World().SideOf(new Host { Supply = supply }).Fit, Is.EqualTo(fit).Within(1e-9));
            (World w, Clash c, Host q, _) = Meet(supply: 0);
            Side me = c.Sides[0];
            Assert.That(me.Troops.Select(me.Up), Is.EqualTo(new[] { 73, 1 }), "再少也有一個人上場"); Assert.That(me.Out, Is.EqualTo(74 + me.Guard), "戰報說的出戰人數，不算餓著沒上場的");
            Assert.That(Odds.Might(me), Is.LessThan(Odds.Might(Meet().C.Sides[0]) * .96));
            var b = new Battle(c.Open("qin", Skill.Normal), new Random(3).NextDouble);
            Assert.That(b.Units.Single(u => u.Id == 9001).Men.Count, Is.EqualTo(73));
            b.Won = false;
            Outcome o = c.Read(b, "qin");
            Assert.That(o.Left[0], Is.EqualTo(new[] { 73, 1 }));
            o.Left[0] = new[] { 53, 0 };
            w.Settle(c, o);
            Assert.That(q.Troops.Select(t => (t.Id, t.N)), Is.EqualTo(new[] { (9001, 53 + 2 + 7) }), "剩 53，陣亡的 20 個回來 2 個，沒上場的 7 個還在；全軍覆沒的那一隊沒了");
        }

        [Test]
        public void Commanding_in_person_gets_the_same_help_as_letting_it_run()
        {
            // 戰場上還沒有統率和特性，先用多帶的親衛代替：戰力多多少，就多幾個人
            (World _, Clash c, Host q, Host _) = Meet(Someone(90, 90, trait: Trait.Rush));
            q.Troops.AddRange(Enumerable.Range(0, 8).Select(i => new Troop { Id = 9100 + i, Type = "ji", N = 80 })); c.Sides[0].Troops = q.Troops.ToList();
            int extra = c.Extra(0);
            Assert.That(extra, Is.InRange(8, 20)); Assert.That(Meet(Someone(90, 90)).C.Extra(0), Is.LessThan(extra)); Assert.That(Meet().C.Extra(0), Is.Zero);
            var b = new Battle(c.Open("qin", Skill.Normal), new Random(3).NextDouble);
            Unit lead = b.Units.Single(u => u.Side == 0 && u.General != null);
            Assert.That(lead.Men.Count, Is.EqualTo(38 + extra)); Assert.That(lead.General, Is.EqualTo("甲"));
            b.Won = true; Assert.That(c.Read(b, "qin").Guard[0], Is.EqualTo(38), "打完還是 38 個，多的是臨時跟著的");
            lead.Men.RemoveRange(2, (38 + extra) / 2); Assert.That(c.Read(b, "qin").Guard[0], Is.InRange(19, 21));
        }

        [Test]
        public void The_governor_leads_the_watch_when_no_army_is_inside_and_may_die_there()
        {
            World w = Open(); w.Declare("qin", "han"); w.EndSeason();
            Town y = At(w, "宜陽"); y.Keeper = Who(w, "韓明");
            Side s = w.SideOf(y);
            Assert.That((s.General, s.Hero, s.Host, s.Guard), Is.EqualTo(("韓明", y.Keeper, -1, World.GuardLeast + 3)), "勇 60 比裨將多帶三個人");
            Host n = new Host { Id = w.NextId++, Realm = "han", Cell = World.CellOf(y.Place), Guard = 20 }; n.Troops.Add(new Troop { Id = w.NextId++, Type = "ji", N = 80 }); w.Hosts.Add(n);
            s = w.SideOf(y); Assert.That((s.General, s.Host, s.Guard), Is.EqualTo(("韓明", n.Id, 20)), "城裡的軍隊由裨將帶，就聽郡守的");
            First(w, "han").Cell = n.Cell; s = w.SideOf(y); Assert.That((s.General, s.Host), Is.EqualTo(("孔夜", First(w, "han").Id)));
            First(w, "han").Cell = World.CellOf(At(w, "新鄭").Place); w.Hosts.Remove(n);
            Host q = First(w, "qin"); q.Cell = Terrain.Shared.Around(World.CellOf(y.Place)).First(c => World.Close(World.CellOf(y.Place), c)); Assert.That(w.Besiege(q.Id, y.Place), Is.Null); Assert.That(w.Storm(q.Id), Is.Null);
            Clash clash = w.Next(); Outcome o = SiegeTests.Fight(clash, true, .8, 0); o.LeadAlive[1] = false;
            w.Settle(clash, o);
            Assert.That(w.Who("韓明"), Is.Null); Assert.That(w.News.Any(x => x.Text.Contains("韓明") && x.Text.Contains("戰死"))); Assert.That(y.Realm, Is.EqualTo("qin"));
        }

        /* ---- 派差事、郡守、俸祿 ---- */

        [Test]
        public void A_posting_takes_effect_at_once_in_the_same_place_and_next_season_elsewhere()
        {
            World w = Open(); Host q = First(w, "qin"); Town xian = At(w, "咸陽"), yong = At(w, "雍");
            Hero shang = Who(w, "商鞅"), zhuang = Who(w, "公孫壯"), qian = Who(w, "公子虔"), jing = Who(w, "景監");
            Assert.That(w.Appoint(zhuang, q.Id, -1), Is.Null);
            Assert.That((q.General, w.HostOf(shang), q.Guard), Is.EqualTo(("公孫壯", (Host)null, 32)), "人都在都城，馬上換手");
            Assert.That(w.Appoint(shang, -1, xian.Place), Is.Null); Assert.That((xian.Keeper, w.TownOf(jing)), Is.EqualTo((shang, (Town)null)));
            Assert.That(w.Appoint(shang, -1, xian.Place), Is.Not.Null, "已經在那裡了");
            Assert.That(w.Appoint(qian, -1, yong.Place), Is.Null); Assert.That((yong.Keeper, qian.Due, qian.ToTown), Is.EqualTo(((Hero)null, 1, yong.Place)));
            Assert.That(w.Appoint(jing, -1, yong.Place), Is.Null); Assert.That((qian.Due, qian.ToTown), Is.EqualTo((-1, -1)), "後派的算，先派的回去待命");
            Peaceful(w, 1);
            Assert.That((yong.Keeper, jing.Due, w.CellOf(jing)), Is.EqualTo((jing, -1, World.CellOf(yong.Place))));
            Assert.That(w.Appoint(jing, -1, -1), Is.Null); Assert.That((yong.Keeper, w.Homeward(jing), jing.Since), Is.EqualTo(((Hero)null, true, 1)), "召回要一季才回到都城");
            Assert.That(w.Appoint(jing, -1, -1), Does.Contain("路上")); Peaceful(w, 1); Assert.That((w.CellOf(jing), w.Homeward(jing)), Is.EqualTo((World.CellOf(xian.Place), false))); Assert.That(w.Appoint(jing, -1, -1), Does.Contain("待命"), "本來就閒著");
            // 帶兵的人換去守別的城：軍隊這一季起由裨將帶，名額外的親衛不會留下
            q.Guard = World.GuardMost(q); w.Appoint(zhuang, -1, At(w, "商").Place); Assert.That((q.Hero, q.Guard), Is.EqualTo(((Hero)null, 32)));
            Assert.That(SaveFile.Write(SaveFile.Read(SaveFile.Write(w), out string why)), Is.EqualTo(SaveFile.Write(w)), why);
        }

        [Test]
        public void Whoever_was_on_the_way_goes_home_when_the_post_is_gone()
        {
            World w = Open(); Town yong = At(w, "雍"), xian = At(w, "咸陽"), shang = At(w, "商");
            Hero zhuang = Who(w, "公孫壯"), qian = Who(w, "公子虔"), jing = Who(w, "景監");
            First(w, "qin").Troops.Clear(); w.Appoint(jing, -1, shang.Place); w.Appoint(zhuang, -1, yong.Place);
            var far = new Host { Id = w.NextId++, Realm = "qin", Cell = World.CellOf(yong.Place), Guard = 8 }; w.Hosts.Add(far);
            w.Appoint(qian, far.Id, -1); Assert.That(w.Disband(far.Id), Is.Null); Assert.That((qian.Due, qian.ToHost), Is.EqualTo((-1, -1)), "要去的軍隊撤了");
            w.Capture(yong, "wei", null); Assert.That((zhuang.Due, zhuang.ToTown), Is.EqualTo((-1, -1)), "要去的城丟了");
            Peaceful(w, 1); Assert.That(shang.Keeper, Is.SameAs(jing));
            w.Capture(shang, "wei", null); Assert.That((shang.Keeper, w.Homeward(jing)), Is.EqualTo(((Hero)null, true)), "守的城丟了，人回都城");
            foreach (Hero h in w.Heroes) Assert.That(w.Fits(h), h.Name);
            // 把主將留在空軍隊裡撤掉軍隊：人回來，不會跟著不見
            Host q = First(w, "qin"); Hero lead = q.Hero; Assert.That(w.Disband(q.Id), Is.Null); Assert.That((w.HostOf(lead), w.Who(lead.Name)), Is.EqualTo(((Host)null, lead)));
            // 都城丟了，待命的人在剩下的第一座城
            w.Capture(xian, "wei", null); Peaceful(w, 1); Assert.That(w.CellOf(jing), Is.EqualTo(World.CellOf(w.TownsOf("qin").First().Place)));
        }

        [Test]
        public void Coming_back_takes_as_long_as_going_there()
        {
            World w = Open("wei"); Host far = First(w, "wei"); Hero pang = far.Hero, ang = Who(w, "公子卬"); Town liang = At(w, "大梁"), an = At(w, "安邑"); int away = World.CellOf(an.Place), home = World.CellOf(liang.Place);
            far.Cell = away; var near = new Host { Id = w.NextId++, Realm = "wei", Cell = home, Guard = 8 }; w.Hosts.Add(near);
            // 先召回再派，不能變成當場換地方
            Assert.That(w.Appoint(pang, -1, -1), Is.Null); Assert.That((far.Hero, w.CellOf(pang), pang.Due), Is.EqualTo(((Hero)null, away, -1)));
            Assert.That(SaveFile.Write(SaveFile.Read(SaveFile.Write(w), out string why)), Is.EqualTo(SaveFile.Write(w)), why); Assert.That(w.Fits(pang));
            Assert.That(w.Appoint(pang, far.Id, -1), Is.Null); Assert.That((far.Hero, pang.From), Is.EqualTo((pang, -1)), "還沒走，反悔沒有關係");
            w.Appoint(pang, -1, -1); Assert.That(w.Appoint(pang, near.Id, -1), Is.Null); Assert.That((near.Hero, pang.Due), Is.EqualTo(((Hero)null, 1)));
            Assert.That(w.Appoint(pang, -1, an.Place), Is.Null); Assert.That(an.Keeper, Is.SameAs(pang), "派去那邊的城倒是馬上就到");
            // 被換下來的人也一樣
            Assert.That(w.Appoint(Who(w, "龍賈"), -1, an.Place), Is.Null); Assert.That((an.Keeper.Name, w.Homeward(pang)), Is.EqualTo(("龍賈", true)));
            w.Appoint(pang, near.Id, -1); Assert.That((near.Hero, pang.Due), Is.EqualTo(((Hero)null, 1))); Peaceful(w, 1); Assert.That((near.Hero, pang.From), Is.EqualTo((pang, -1)));
            // 人在都城，還沒出發就改派，不用等
            w.Appoint(ang, -1, an.Place); Assert.That(ang.Due, Is.EqualTo(2)); Assert.That(w.Appoint(ang, near.Id, -1), Is.Null); Assert.That((near.Hero, ang.Due, w.Homeward(pang)), Is.EqualTo((ang, -1, false)));
            // 軍隊撤了，主將也要走回來
            far.Troops.Clear(); w.Appoint(pang, far.Id, -1); Peaceful(w, 1); Assert.That(far.Hero, Is.SameAs(pang)); w.Disband(far.Id); Assert.That(w.Homeward(pang)); foreach (Hero h in w.Heroes) Assert.That(w.Fits(h), h.Name);
        }

        [Test]
        public void A_shut_town_keeps_everyone_in_even_when_the_posts_change_hands()
        {
            World w = Open(); w.Declare("qin", "wei"); w.EndSeason(); Town an = At(w, "安邑"), liang = At(w, "大梁"); int cell = World.CellOf(an.Place);
            Host in1 = First(w, "wei"); Hero pang = in1.Hero, ang = Who(w, "公子卬"), long1 = Who(w, "龍賈"), gui = Who(w, "白圭"); in1.Cell = cell; an.Keeper = ang; Assert.That(w.HostOf(long1).Cell, Is.EqualTo(cell));
            First(w, "qin").Siege = an.Place;
            Assert.That(w.Appoint(long1, -1, an.Place), Does.Contain("公子卬"), "換下來的人出不了城"); Assert.That(w.Appoint(ang, in1.Id, -1), Does.Contain("龐涓"));
            Assert.That((an.Keeper, in1.Hero, w.HostOf(long1) != null), Is.EqualTo((ang, pang, true)), "什麼都沒變");
            in1.Troops.Clear(); Assert.That(w.Disband(in1.Id), Does.Contain("圍")); Assert.That(w.HostOf(pang), Is.SameAs(in1));
            an.Keeper = null; Assert.That(w.Appoint(long1, -1, an.Place), Is.Null, "沒有人要出城，就可以換");
            First(w, "qin").Siege = liang.Place; in1.Cell = World.CellOf(liang.Place); Assert.That(w.Appoint(pang, -1, liang.Place), Is.Null, "都城裡換手，換下來的就在城裡待命"); Assert.That(w.Homeward(gui), Is.False);
        }

        [Test]
        public void Nobody_slips_through_a_siege()
        {
            World w = Open(); w.Declare("wei", "qin"); w.EndSeason(); Town yong = At(w, "雍"), xian = At(w, "咸陽");
            Hero qian = Who(w, "公子虔"), zhuang = Who(w, "公孫壯"), jing = Who(w, "景監");
            First(w, "qin").Cell = World.CellOf(At(w, "商").Place);
            w.Appoint(qian, -1, yong.Place);
            First(w, "wei").Siege = yong.Place;
            Assert.That(w.Appoint(zhuang, -1, yong.Place), Does.Contain("圍"), "進不去");
            w.EndSeason(); Assert.That((yong.Keeper, qian.Due), Is.EqualTo(((Hero)null, -1)), "走到一半城被圍了：進不去，回來待命"); Assert.That(w.News.Any(n => n.Text.Contains("公子虔")));
            First(w, "wei").Siege = xian.Place;
            Assert.That(w.Appoint(jing, -1, At(w, "商").Place), Does.Contain("圍"), "出不來"); Assert.That(w.Appoint(zhuang, First(w, "qin").Id, -1), Does.Contain("圍"), "都城被圍，待命的人也出不來");
            Assert.That(w.Appoint(zhuang, -1, xian.Place), Is.Null, "同一座城裡換手沒問題");
        }

        [Test]
        public void Only_free_people_of_ones_own_can_be_posted()
        {
            World w = Open(); Town xian = At(w, "咸陽");
            Assert.That(w.Appoint(Who(w, "公子卬"), -1, xian.Place), Is.Not.Null, "別國的人"); Assert.That(w.Appoint(Who(w, "甘龍"), -1, xian.Place), Is.Not.Null, "還沒來投的人");
            Assert.That(w.Appoint(Who(w, "公孫壯"), First(w, "wei").Id, -1), Is.Not.Null, "別國的軍隊"); Assert.That(w.Appoint(Who(w, "公孫壯"), -1, At(w, "大梁").Place), Is.Not.Null, "別國的城");
            Hero z = Who(w, "公孫壯"); z.Holder = "wei"; Assert.That(w.Appoint(z, -1, xian.Place), Does.Contain("關"), "被關著");
            Assert.That(At(w, "大梁").Keeper.Name, Is.EqualTo("白圭"));
        }

        [Test]
        public void A_governor_brings_money_and_calm_and_his_trait_works_in_that_town_only()
        {
            World w = Bare(); Town y = At(w, "雍"), s = At(w, "商");
            void Keep(int rule, Trait t = Trait.None) => y.Keeper = Someone(rule: rule, trait: t);
            Assert.That((w.IncomeOf(y), w.Goal(y), w.CropOf(y), w.PriceOf(y, World.Farm).Gold), Is.EqualTo((120, 60, 76, 200)));
            Keep(80); Assert.That((w.IncomeOf(y), w.Goal(y)), Is.EqualTo((129, 64))); Assert.That(w.Earn(y).Single(e => e.What == "郡守").Gold, Is.EqualTo(9)); Assert.That(w.Causes(y).Single(c => c.Why == "郡守").Points, Is.EqualTo(4));
            Keep(0, Trait.Trade); Assert.That(w.IncomeOf(y), Is.EqualTo(132)); Keep(0, Trait.Heart); Assert.That(w.Goal(y), Is.EqualTo(68));
            Keep(0, Trait.Till); Assert.That(w.CropOf(y), Is.EqualTo(92)); Keep(0, Trait.Build); Assert.That(w.PriceOf(y, World.Farm).Gold, Is.EqualTo(160));
            Assert.That((w.IncomeOf(s), w.Goal(s), w.CropOf(s), w.PriceOf(s, World.Farm).Gold), Is.EqualTo((120, 60, 76, 200)));
            Keep(77, Trait.Trade); y.Taken = w.Season; y.Mood = 25;
            Assert.That(w.Earn(y).Sum(e => e.Gold), Is.EqualTo(w.IncomeOf(y))); Assert.That(w.Causes(y).Sum(c => c.Points), Is.EqualTo(w.Goal(y)));
        }

        [Test]
        public void Salaries_show_up_in_the_books_and_captives_are_not_paid()
        {
            World w = Open(); int n = w.HeroesOf("qin").Count();
            Assert.That(w.Salary("qin"), Is.EqualTo(14 * n)); Assert.That(w.Salary("song"), Is.Zero);
            Assert.That(w.Ledger("qin").Single(l => l.What == "俸祿").Gold, Is.EqualTo(-14 * n));
            Assert.That(w.Upkeep("qin"), Is.EqualTo(14 * n - w.Ledger("qin").Single(l => l.What == "養兵").Gold));
            int before = Of(w, "qin").Gold, change = w.Ledger("qin").Sum(l => l.Gold); w.EndSeason(); Assert.That(Of(w, "qin").Gold, Is.EqualTo(before + change));
            Who(w, "公孫壯").Holder = "wei"; Assert.That(w.Salary("qin"), Is.EqualTo(14 * (n - 1)));
        }

        /* ---- 功勞、升級、戰死、被俘、老死 ---- */

        [Test]
        public void Battles_and_good_government_earn_merit_and_merit_earns_skills()
        {
            (World w, Clash c, Host q, Host e) = Meet(Someone()); Hero me = q.Hero, foe = e.Hero;
            double worth = c.Sides[1].Worth; Assert.That(worth, Is.InRange(1000, 1400));
            w.Settle(c, SiegeTests.Fight(c, true, .9, .5));
            Assert.That(me.Merit, Is.EqualTo(30 + (int)(worth / 20))); if (foe.Holder == null) Assert.That(foe.Merit, Is.EqualTo(10));
            Hero k = At(w, "咸陽").Keeper; int was = k.Merit; Peaceful(w, 3); Assert.That(k.Merit, Is.EqualTo(was + 15)); Assert.That(me.Merit, Is.EqualTo(30 + (int)(worth / 20)), "只是帶著兵沒有功勞");

            Hero h = Who(w, "公孫壯");
            foreach ((int merit, int level) in new[] { (99, 0), (100, 1), (299, 1), (300, 2), (600, 3), (1000, 4), (1500, 5), (9000, 5) })
            {
                h.Merit = merit - 5; At(w, "商").Keeper = h; w.EndSeason(); At(w, "商").Keeper = null;      // 一季 5 點
                Assert.That((h.Merit, h.Level, h.Spare), Is.EqualTo((merit, level, level)), $"{merit}");
            }
            Assert.That(w.News.Any(n => n.Text.Contains("公孫壯") && n.Text.Contains("升")));
            h.Skill[Hero.Valor] = 66; Assert.That(w.Train(h, Hero.Valor), Is.Null); Assert.That((h.Skill[Hero.Valor], h.Spare, h.Level), Is.EqualTo((71, 4, 5)));
            h.Skill[Hero.Rule] = 97; Assert.That(w.Train(h, Hero.Rule), Is.Null); Assert.That(h.Skill[Hero.Rule], Is.EqualTo(100)); Assert.That(w.Train(h, Hero.Rule), Is.Not.Null, "到頂了"); Assert.That(h.Spare, Is.EqualTo(3));
            h.Spare = 0; Assert.That(w.Train(h, Hero.Wit), Is.Not.Null);
        }

        [Test]
        public void Taking_a_town_earns_more()
        {
            World w = Open(); w.Declare("qin", "han"); w.EndSeason(); Host q = First(w, "qin"); Town y = At(w, "宜陽"); int cell = World.CellOf(y.Place);
            q.Cell = Terrain.Shared.Around(cell).First(c => World.Close(cell, c)); w.Besiege(q.Id, y.Place); w.Storm(q.Id); Clash clash = w.Next(); double worth = clash.Sides[1].Worth;
            w.Settle(clash, SiegeTests.Fight(clash, true, .9, 0));
            Assert.That(q.Hero.Merit, Is.EqualTo(30 + (int)(worth / 20) + 40));
        }

        /// <summary>同一場敗仗重打很多次，敗方主將被抓走幾成。</summary>
        private static double Taken(Action<World, Host, Outcome> set, string winner = "qin")
        {
            int n = 300, held = 0;
            for (int i = 0; i < n; i++)
            {
                (World w, Clash c, Host q, Host e) = Meet(Someone()); w.Luck = new Core.Campaign.Dice((ulong)i * 7717);
                Hero foe = e.Hero; Outcome o = SiegeTests.Fight(c, true, .9, .5);
                if (winner != "qin") { q.Realm = winner; q.Hero = null; c.Sides[0].Realm = winner; c.Sides[0].Hero = null; }
                set(w, e, o); w.Settle(c, o);
                if (foe.Holder != null) { held++; Assert.That((foe.Holder, foe.Realm, foe.Since, w.HostOf(foe)), Is.EqualTo((winner, "han", w.Season, (Host)null))); Assert.That(w.News.Any(x => x.Text.Contains("孔夜") && x.Text.Contains("俘")));}
                else Assert.That(w.HeroesOf("han"), Does.Contain(foe));
            }
            return held / (double)n;
        }

        [Test]
        public void A_beaten_general_is_sometimes_taken_and_always_when_he_cannot_get_away()
        {
            Assert.That(Taken((w, e, o) => { }), Is.InRange(.09, .21));
            Assert.That(Taken((w, e, o) => o.Fled = true), Is.Zero, "下令撤退的都回得來");
            Assert.That(Taken((w, e, o) => { }, "song"), Is.Zero, "小國不關人");
            Assert.That(Taken((w, e, o) => { foreach (Town t in w.TownsOf("han").ToArray()) t.Realm = "wey"; At(w, "成都").Realm = "han"; First(w, "wei").Siege = At(w, "成都").Place; }), Is.EqualTo(1), "沒有退路");
        }

        [Test]
        public void Half_of_the_governors_are_taken_with_their_town()
        {
            int held = 0, home = 0;
            for (int i = 0; i < 300; i++)
            {
                World w = Open(); w.Luck = new Core.Campaign.Dice((ulong)i * 7717); Town y = At(w, "宜陽"); Hero k = y.Keeper = Who(w, "許息");
                w.Capture(y, i % 3 == 0 ? "song" : "qin", null);
                Assert.That(y.Keeper, Is.Null);
                if (k.Holder != null) { held++; Assert.That((k.Holder, i % 3 == 0), Is.EqualTo(("qin", false))); } else { home++; Assert.That(w.Homeward(k), "走回都城"); }
            }
            Assert.That(held, Is.InRange(80, 120), "兩百次裡大約一半");
        }

        private static (World W, Hero H) Captive(string of = "wei", string by = "qin", string name = "公子卬") { World w = Open(); Hero h = Who(w, name); h.Holder = by; h.Since = 0; Assert.That((h.Realm, w.Fits(h)), Is.EqualTo((of, true))); return (w, h); }

        [Test]
        public void A_captive_may_be_won_over_once_a_season()
        {
            (World w, Hero h) = Captive(); h.Loyal = 80;
            Assert.That(w.Sway(h), Is.EqualTo(.14).Within(1e-9)); w.Season = 4; Assert.That(w.Sway(h), Is.EqualTo(.34).Within(1e-9)); w.Season = 40; Assert.That(w.Sway(h), Is.EqualTo(.44).Within(1e-9), "關再久也只多三成");
            foreach (string n in Atlas.Start350["wei"]) At(w, n).Realm = "qi"; Of(w, "wei").Dead = true; Assert.That(w.Sway(h), Is.EqualTo(.74).Within(1e-9), "故國亡了"); h.Loyal = 0; Assert.That(w.Sway(h), Is.EqualTo(.9), "最多九成");
            Assert.That(w.Sway(new Hero { Realm = "han", Holder = "qin", Loyal = 100, Since = 40 }), Is.EqualTo(.03), "最少也有一點機會");

            int won = 0;
            for (int i = 0; i < 300; i++)
            {
                (w, h) = Captive(); h.Loyal = 40; w.Luck = new Core.Campaign.Dice((ulong)i * 31); double p = w.Sway(h); Assert.That(p, Is.EqualTo(.42).Within(1e-9));
                string no = w.Persuade(h);
                if (no == null) { won++; Assert.That((h.Realm, h.Holder, h.Loyal, h.Turned, w.Fits(h)), Is.EqualTo(("qin", (string)null, 45, 0, true))); Assert.That(w.HeroesOf("qin"), Does.Contain(h)); Assert.That(w.News.Last().Text, Is.EqualTo("魏的公子卬歸順秦"), "寫出是哪一國的人，不然故國的玩家不會發現"); }
                else { Assert.That((h.Realm, h.Holder), Is.EqualTo(("wei", "qin"))); Assert.That(w.Persuade(h), Is.Not.Null, "這一季已經勸過"); Assert.That(h.Asked, Is.Zero); }
            }
            Assert.That(won / 300.0, Is.InRange(.34, .50));
            Assert.That(w.Persuade(Who(w, "龐涓")), Is.Not.Null, "沒有被關著的人");
        }

        [Test]
        public void Ransom_moves_the_gold_and_brings_the_man_home()
        {
            (World w, Hero h) = Captive(); w.Player = "wei"; int price = World.Price(h);
            Assert.That(price, Is.EqualTo(100 + 4 * (20 + 16 + 20)));
            Of(w, "wei").Gold = 1000; Of(w, "qin").Gold = 100;
            Assert.That(w.Ransom(h), Is.Not.Null, "才剛抓到，不肯談"); w.Season = 2;
            Of(w, "wei").Gold = price - 1; Assert.That(w.Ransom(h), Does.Contain("不夠")); Of(w, "wei").Gold = price;
            Assert.That(w.Ransom(h), Is.Null); Assert.That((Of(w, "wei").Gold, Of(w, "qin").Gold, h.Holder, h.Realm), Is.EqualTo((0, 100 + price, (string)null, "wei"))); Assert.That(w.CellOf(h), Is.EqualTo(World.CellOf(At(w, "大梁").Place)));
            Assert.That(w.Ransom(h), Is.Not.Null, "已經回來了");
            // 電腦國家付錢時會留一點，不會為了贖人把國庫掏空
            (w, h) = Captive(); w.Season = 2; Of(w, "wei").Gold = price + 100; Assert.That(w.Ransom(h), Is.Not.Null); Of(w, "wei").Gold = price + 200; Assert.That(w.Ransom(h), Is.Null);
        }

        [Test]
        public void Peace_sends_the_captives_home_and_a_fallen_captor_lets_them_go()
        {
            (World w, Hero h) = Captive(); Hero mine = Who(w, "公孫壯"), other = Who(w, "許息"); mine.Holder = "wei"; other.Holder = "qin";
            w.Declare("qin", "wei"); w.Peace("qin", "wei"); Assert.That((h.Holder, mine.Holder, other.Holder), Is.EqualTo(((string)null, (string)null, "qin")));
            Assert.That(w.News.Select(n => n.Text), Does.Contain("秦放回了魏的公子卬").And.Contain("魏放回了秦的公孫壯"));
            h.Holder = "han"; other.Holder = "han"; other.Realm = "yan"; Hero left = Who(w, "韓明"), away = Who(w, "孔夜"); away.Holder = "wei"; First(w, "han").Hero = null;
            foreach (string n in Atlas.Start350["han"].Reverse()) w.Capture(At(w, n), "zhao", null);
            Assert.That(Of(w, "han").Dead); Assert.That((h.Holder, h.Realm, other.Holder, other.Realm), Is.EqualTo(((string)null, "wei", (string)null, "yan")), "關人的國家亡了");
            Assert.That((left.Realm, left.Holder), Is.EqualTo(("", (string)null)).Or.EqualTo(("han", "zhao")), "亡國的人各奔東西，城破時也可能被抓"); Assert.That((away.Realm, away.Holder), Is.EqualTo(("han", "wei")), "被關在別國的還關著");
            w.Peace("wei", "qi"); Assert.That(away.Holder, Is.EqualTo("wei"));
            foreach (Hero x in w.Heroes) Assert.That(w.Fits(x), x.Name);
            Of(w, "qi").Gold = 5000; Assert.That(w.Ransom(away), Is.Not.Null, "故國亡了，沒有人付錢");
        }

        [Test]
        public void An_execution_is_final_and_his_countrymen_remember_it()
        {
            (World w, Hero h) = Captive(name: "公子卬"); Hero kin = Who(w, "公孫壯"), same = Who(w, "公子虔"); same.Home = "wei"; int a = kin.Loyal, b = same.Loyal;
            Assert.That(w.Execute(Who(w, "龐涓")), Is.Not.Null, "沒有關著的人"); Assert.That(w.Execute(h), Is.Null);
            Assert.That(w.Who("公子卬"), Is.Null); Assert.That((kin.Loyal, same.Loyal), Is.EqualTo((a, b - 15)));
        }

        [Test]
        public void Old_people_die_in_spring_a_few_each_year()
        {
            int Dead(int age)
            {
                World w = Open(); w.Heroes.Clear(); foreach (Host x in w.Hosts) x.Hero = null; foreach (Town t in w.Towns) t.Keeper = null;
                for (int i = 0; i < 400; i++) w.Heroes.Add(new Hero { Name = "老" + i, Home = "qin", Realm = "qin", Born = 4 - age * 4 });
                Hero lead = First(w, "qin").Hero = w.Heroes[0];
                Peaceful(w, 3); Assert.That(w.Heroes.Count, Is.EqualTo(400), "其他季節不會"); Peaceful(w, 1);
                Assert.That(First(w, "qin").Hero, Is.EqualTo(w.Heroes.Contains(lead) ? lead : null));
                return 400 - w.Heroes.Count(h => h.Name.StartsWith("老"));
            }
            Assert.That(Dead(59), Is.Zero); Assert.That(Dead(60), Is.InRange(4, 22)); Assert.That(Dead(70), Is.InRange(50, 95));
        }

        /* ---- 忠誠、出走、來投 ---- */

        [Test]
        public void Every_reason_for_loyalty_is_listed_and_adds_up()
        {
            World w = Open(); Hero h = Who(w, "公孫壯"), jing = Who(w, "景監"), jiang = Who(w, "江乙");
            void Has(Hero x, params (string, int)[] list) { Assert.That(w.Bonds(x), Is.EquivalentTo(list.Prepend(("本來的", 60)))); Assert.That(w.Faith(x), Is.EqualTo(Math.Max(0, Math.Min(100, 60 + list.Sum(l => l.Item2))))); }
            Has(h, ("本國人", 15)); Has(jing, ("本國人", 15), ("有差事", 10)); Has(jiang);
            w.Season = 3; Has(jiang); w.Season = 4; Has(jiang, ("閒著", -15)); w.Appoint(jiang, -1, At(w, "上庸").Place); Has(jiang, ("有差事", 10));
            h.Level = 2; h.Gift = 1; Has(h, ("本國人", 15), ("閒著", -15), ("官階", 6), ("賞賜", 14)); w.Season = 11; Has(h, ("本國人", 15), ("閒著", -15), ("官階", 6));
            h.Level = 0; h.Since = 11; h.Home = "wei"; h.Turned = 9; Has(h, ("剛歸順", -21)); w.Season = 22; h.Since = 22; Has(h);
            Of(w, "qin").Broke = true; Has(h, ("欠餉", -25)); foreach (Town t in w.TownsOf("qin").Skip(2).ToArray()) t.Realm = "wei"; h.Turned = 22; h.Since = 0; Has(h, ("欠餉", -25), ("國勢衰弱", -15), ("剛歸順", -25), ("閒著", -15));
        }

        [Test]
        public void Loyalty_drifts_four_points_a_season_at_most()
        {
            World w = Open(); Hero jing = Who(w, "景監"), k = Who(w, "申不害"); jing.Loyal = 40; k.Loyal = 100;
            Peaceful(w, 1); Assert.That((jing.Loyal, k.Loyal), Is.EqualTo((44, 96))); Peaceful(w, 12); Assert.That((jing.Loyal, k.Loyal, w.Faith(k)), Is.EqualTo((85, 85, 85)));
            Hero held = Who(w, "公子卬"); held.Holder = "qin"; held.Loyal = 12; Peaceful(w, 2); Assert.That(held.Loyal, Is.EqualTo(12), "被關著的人心不變");
        }

        [Test]
        public void The_unhappy_may_leave_in_spring_and_their_post_stands_empty()
        {
            int gone = 0, home = 0, n = 300;
            for (int i = 0; i < n; i++)
            {
                World w = Open(); w.Luck = new Core.Campaign.Dice((ulong)i * 4447); Hero jiang = Who(w, "江乙"), qu = Who(w, "子發"), calm = Who(w, "景舍"); Host border = w.HostsOf("chu").Last();
                Peaceful(w, 2); jiang.Loyal = qu.Loyal = 20; calm.Loyal = 35; Of(w, "chu").Broke = true; Peaceful(w, 1);
                Assert.That((jiang.Realm, qu.Realm), Is.EqualTo(("chu", "chu")), "只有春天會走");
                jiang.Loyal = qu.Loyal = 20; calm.Loyal = 34; Peaceful(w, 1);
                Assert.That(calm.Realm, Is.EqualTo("chu"), "三十以上不走");
                if (jiang.Realm != "chu") { home++; Assert.That(jiang.Realm, Is.EqualTo("wei"), "外國人先回本國"); }
                if (qu.Realm == "chu") { Assert.That(border.Hero, Is.SameAs(qu)); continue; }
                gone++; Assert.That(States.Order, Does.Contain(qu.Realm)); Assert.That(border.Hero, Is.Null); Assert.That(border.Guard, Is.LessThanOrEqualTo(World.GuardFull)); Assert.That((qu.Loyal, w.Fits(qu)), Is.EqualTo((60, true)));
                Assert.That(w.News.Any(x => x.Text.Contains("子發")));
            }
            Assert.That(gone / (double)n, Is.InRange(.31, .49)); Assert.That(home / (double)n, Is.InRange(.31, .49));
        }

        [Test]
        public void A_gift_costs_gold_and_wears_off()
        {
            World w = Open(); Hero h = Who(w, "公孫壯"); h.Loyal = 50; Of(w, "qin").Gold = 150; int was = w.Faith(h);
            Assert.That(w.Reward(h), Is.Null); Assert.That((Of(w, "qin").Gold, h.Loyal, w.Faith(h)), Is.EqualTo((50, 60, was + 20)), "當場高興，之後也記得一陣子");
            Of(w, "qin").Gold = 500; Assert.That(w.Reward(h), Is.Not.Null, "同一季不能一直賞"); Assert.That(Of(w, "qin").Gold, Is.EqualTo(500));
            w.Season++; Of(w, "qin").Gold = 99; Assert.That(w.Reward(h), Does.Contain("不夠")); Of(w, "qin").Gold = 100; Assert.That(w.Reward(h), Is.Null);
            Hero held = Who(w, "公子卬"); held.Holder = "qin"; Of(w, "wei").Gold = 500; Assert.That(w.Reward(held), Is.Not.Null); Assert.That(w.Reward(Who(w, "甘龍")), Is.Not.Null, "還沒有人用他");
        }

        [Test]
        public void People_come_looking_for_work_every_spring()
        {
            World w = Open();
            Dictionary<string, string[]> Now() => States.Order.ToDictionary(s => s, s => w.Guests(s).Select(h => h.Name).ToArray());
            var first = Now(); foreach (var g in first) Assert.That(g.Value.Length, Is.InRange(1, 2), g.Key);
            Assert.That(first["qin"], Is.SubsetOf(new[] { "甘龍", "杜摯", "公孫賈" }), "本國人先"); Assert.That(first["qi"], Is.SubsetOf(new[] { "檀子", "黔夫", "種首", "段干朋", "淳于髡" }));
            foreach (string s in new[] { "han", "zhao", "yan" }) foreach (Hero h in w.Guests(s)) Assert.That((h.Home, Roster.Fictional(h.Name)), Is.EqualTo((s, true)), "名冊裡沒有本國人可來，就有新的人");
            Peaceful(w, 3); foreach (var g in Now()) Assert.That(g.Value, Is.EqualTo(first[g.Key]), "整年都在");
            Peaceful(w, 1); foreach (var g in Now()) { Assert.That(g.Value.Length, Is.InRange(1, 2), g.Key); Assert.That(g.Value.Intersect(first[g.Key]), Is.Empty, g.Key + "：隔年換人"); }
            w.Season = 27; w.EndSeason(); Assert.That(w.Season, Is.EqualTo(28)); Assert.That(w.Guests("wei").Select(h => h.Name), Does.Contain("太子申").And.Contain("惠施"), "名冊寫的人那一年先到寫的那一國"); Assert.That(w.Guests("qi").Select(h => h.Name), Does.Contain("田嬰"));
            foreach (Hero h in w.Heroes) Assert.That(w.Fits(h), h.Name); Assert.That(SaveFile.Write(SaveFile.Read(SaveFile.Write(w), out string why)), Is.EqualTo(SaveFile.Write(w)), why);
        }

        [Test]
        public void Hiring_a_guest_costs_more_for_better_people()
        {
            World w = Open(); Hero h = w.Guests("qin").First(); int fee = World.Fee(h);
            Assert.That(World.Fee(Someone(30, 40, 41, 90)), Is.EqualTo(40 + 2 + 100)); Assert.That(fee, Is.InRange(40, 200));
            Assert.That(w.Recruit("wei", h), Is.Not.Null, "他不在魏國"); Of(w, "qin").Gold = fee - 1; Assert.That(w.Recruit("qin", h), Does.Contain("不夠")); Of(w, "qin").Gold = fee + 5;
            Assert.That(w.Recruit("qin", h), Is.Null); Assert.That((Of(w, "qin").Gold, h.Realm, h.Visit, h.Loyal), Is.EqualTo((5, "qin", (string)null, 75))); Assert.That(w.HeroesOf("qin"), Does.Contain(h)); Assert.That(w.Recruit("qin", h), Is.Not.Null);
            Assert.That(w.Appoint(h, -1, At(w, "雍").Place), Is.Null);
        }

        [Test]
        public void Made_up_people_have_names_of_their_own_and_reasonable_skills()
        {
            World w = Open(); var seen = new HashSet<string>(w.Heroes.Select(h => h.Name).Concat(Epoch.All.SelectMany(e => e.People).Select(e => e.Name)));
            var made = new List<Hero>(); for (int i = 0; i < 90; i++) foreach (string s in States.Order) { Hero h = w.Invent(s); made.Add(h); Assert.That(seen.Add(h.Name), h.Name); Assert.That((h.Home, h.Realm, Roster.Fictional(h.Name)), Is.EqualTo((s, "", true))); }
            foreach (string real in new[] { "趙朔", "公孫遂", "東郭偃", "嚴遂", "韓遂", "沈恪", "牛犁" }) Assert.That(made.Select(h => h.Name), Does.Not.Contain(real));
            foreach (Hero h in made) { Assert.That(h.Skill, Is.All.InRange(25, 75), h.Name); Assert.That(h.Skill.Max(), Is.GreaterThanOrEqualTo(50)); Assert.That(w.AgeOf(h), Is.InRange(22, 40)); Assert.That(h.Name.Length, Is.InRange(2, 3)); }
            double Share(int skill) => made.Count(h => h.Skill[skill] == h.Skill.Max()) / (double)made.Count;
            Assert.That(Share(Hero.Rule), Is.InRange(.3, .5)); Assert.That(Share(Hero.Wit), Is.InRange(.12, .3)); Assert.That(made.Count(h => h.Trait != Trait.None) / (double)made.Count, Is.InRange(.42, .58));
            Assert.That(World.Open("qin", 1).Guests("yan").First().Name, Is.Not.EqualTo(World.Open("qin", 2).Guests("yan").First().Name), "每一局的人不一樣");
        }

        [Test]
        public void A_realm_that_hires_someone_each_year_never_runs_out_of_people()
        {
            World w = Open();
            for (int y = 0; y < 30; y++)
            {
                foreach (string s in States.Order) { Of(w, s).Gold = 5000; Assert.That(w.Recruit(s, w.Guests(s).OrderByDescending(h => h.Skill.Max()).First()), Is.Null, $"{s} 第 {y} 年"); }
                Peaceful(w, 4);
                foreach (string s in States.Order) Assert.That(w.HeroesOf(s).Count(), Is.GreaterThanOrEqualTo(3), $"{s} 第 {y} 年");
                foreach (Hero h in w.Heroes) Assert.That(w.Fits(h), h.Name);
            }
            Assert.That(w.Heroes.Count, Is.LessThan(320)); Assert.That(w.Heroes.Select(h => h.Name).Distinct().Count(), Is.EqualTo(w.Heroes.Count));
        }

        [Test]
        public void A_realm_that_rises_again_gets_its_people_back()
        {
            World w = Open("qi"); Hero shen = Who(w, "申不害"), ming = Who(w, "韓明");
            foreach (string n in Atlas.Start350["han"].Reverse()) w.Capture(At(w, n), "wei", null);
            Assert.That(Of(w, "han").Dead); foreach (Host h in w.HostsOf("wei").ToArray()) h.Cell = World.CellOf(At(w, "大梁").Place);
            foreach (Hero h in w.Heroes.Where(h => h.Home == "han" && h.Holder != null)) { h.Holder = null; h.Realm = ""; }
            At(w, "上黨").Mood = 3; w.EndSeason();
            Assert.That(Of(w, "han").Dead, Is.False); Assert.That(w.HeroesOf("han").Count(), Is.EqualTo(2)); Assert.That(w.HostsOf("han").Single().Hero?.Home, Is.EqualTo("han")); foreach (Hero h in w.Heroes) Assert.That(w.Fits(h), h.Name);
            Assert.That(SaveFile.Write(SaveFile.Read(SaveFile.Write(w), out string why)), Is.EqualTo(SaveFile.Write(w)), why);
        }

        /* ---- 介面說的和規則做的一樣 ---- */

        [Test]
        public void What_a_skill_gives_is_said_in_plain_words()
        {
            Assert.That(Hero.Gives(Hero.Lead, 74), Is.EqualTo("帶兵戰力多 2.2%")); Assert.That(Hero.Gives(Hero.Lead, 18), Is.EqualTo("帶兵戰力少 0.6%")); Assert.That(Hero.Gives(Hero.Lead, 30), Is.EqualTo("帶兵和裨將一樣"));
            Assert.That(Hero.Gives(Hero.Valor, 46), Is.EqualTo("親衛滿編 33 人"));
            Assert.That(Hero.Gives(Hero.Wit, 86), Is.EqualTo("每季多走 11.2 公里，軍糧省 28%")); Assert.That(Hero.Gives(Hero.Wit, 20), Is.EqualTo("每季少走 2 公里，軍糧多吃 5%"));
            Assert.That(Hero.Gives(Hero.Rule, 94), Is.EqualTo("守城收入多 9.4%，民心多 4"));
        }

        [Test]
        public void Asking_what_someone_would_bring_changes_nothing_and_tells_the_truth()
        {
            World w = Open(); Host q = First(w, "qin"); Town xian = At(w, "咸陽"); Hero shang = Who(w, "商鞅"), jing = xian.Keeper;
            string before = SaveFile.Write(w);
            int with = w.IncomeOf(xian, shang), none = w.IncomeOf(xian, null); double better = Odds.Better(q, shang);
            Assert.That(SaveFile.Write(w), Is.EqualTo(before)); Assert.That(w.IncomeOf(xian, jing), Is.EqualTo(w.IncomeOf(xian))); Assert.That(with, Is.GreaterThan(w.IncomeOf(xian))); Assert.That(none, Is.LessThan(w.IncomeOf(xian)));
            xian.Keeper = null; Assert.That(w.IncomeOf(xian), Is.EqualTo(none)); xian.Keeper = shang; Assert.That(w.IncomeOf(xian), Is.EqualTo(with));
            // 戰力：滿編的親衛、和裨將比
            Side Led(Hero h) => new Side { Hero = h, Guard = World.GuardMost(h?.Skill[Hero.Valor] ?? Hero.Plain), Troops = q.Troops };
            var plain = new Hero(); shang.Trait = Trait.None;
            Assert.That(1 + better, Is.EqualTo(Odds.Might(Led(shang)) * Odds.Edge(Led(shang), 0, 1) / Odds.Might(Led(null))).Within(1e-9));
            Assert.That(Odds.Better(q, plain), Is.Zero.Within(1e-9));
        }
    }
}
