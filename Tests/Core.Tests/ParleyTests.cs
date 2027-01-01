using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;
using static Zhanguo.Tests.DealTests;
using static Zhanguo.Tests.RegentTests;
using static Zhanguo.Tests.WorldTests;

namespace Zhanguo.Tests
{
    /// <summary>電腦國家怎麼辦外交、怎麼變法。</summary>
    public class ParleyTests
    {
        private static Term[] L(params Term[] t) => t;
        /// <summary>這一國有這麼多支滿編的本國特色兵。</summary>
        private static void Arm(World w, string realm, int armies)
        {
            while (w.HostsOf(realm).Count() < armies) w.Hosts.Add(new Host { Id = w.NextId++, Realm = realm, Cell = World.CellOf(w.TownsOf(realm).First().Place), Guard = World.GuardFull });
            foreach (Host h in w.HostsOf(realm)) while (h.Troops.Count < Army.MaxUnits) h.Troops.Add(new Troop { Id = w.NextId++, Type = Lords.Elite(realm), N = Army.UnitSize(Lords.Elite(realm)) });
        }
        /// <summary>魏打不過秦：秦有兩支滿編的大軍，一支已經到了安邑城外；魏每支只剩幾隊兵，國庫有這麼多金。</summary>
        private static World Beaten(int gold, int left, string player = "yan")
        {
            World w = Open(player); w.Declare("qin", "wei"); w.EndSeason(); w.Pending.Clear(); Arm(w, "qin", 2);
            foreach (Host h in w.HostsOf("wei")) h.Troops.RemoveRange(left, h.Troops.Count - left);
            Camp(w, First(w, "qin"), "安邑");      // 兵臨城下
            w.Of("wei").Gold = gold;
            return w;
        }

        /* ---- 求和 ---- */

        [Test]
        public void A_beaten_realm_pays_for_peace_and_gives_land_or_bows_when_it_cannot()
        {
            World w = Beaten(12000, 3); int was = w.Of("qin").Gold;      // 各剩三隊：打不過，但還不到要稱臣的地步
            Turn(w, "wei"); Assert.That(w.AtWar("qin", "wei"), Is.False); Assert.That(w.Of("qin").Gold - was, Is.InRange(500, 6000), "賠錢");
            Assert.That((w.LordOf("wei"), w.TownsOf("wei").Count()), Is.EqualTo(((string)null, 5)), "付得出錢就不割地、不稱臣");
            w = Beaten(0, 0); Turn(w, "wei"); Assert.That(w.AtWar("qin", "wei"), Is.False); Assert.That(w.LordOf("wei") == "qin" || w.TownsOf("wei").Count() < 5, "割地或稱臣");
            // 還打得下去的不求和；打贏的也不會白白停戰
            w = Beaten(12000, 6); foreach (Host h in w.HostsOf("qin")) h.Troops.RemoveRange(5, h.Troops.Count - 5);
            Turn(w, "wei"); Assert.That(w.AtWar("qin", "wei")); Turn(w, "qin"); Assert.That(w.AtWar("qin", "wei"));
        }

        [Test]
        public void The_less_is_left_to_take_the_cheaper_peace_becomes()
        {
            World w = Beaten(0, 0); Deal truce = D("wei", "qin", L(T(Good.Truce))), kneel = D("wei", "qin", L(T(Good.Truce)), L(T(Good.Vassal)));
            int Price() => -Regent.Balance(w, truce, "qin");
            int five = Price(); foreach (Town t in w.TownsOf("wei").Where(t => !World.Capital(t)).ToArray()) t.Realm = "han";
            int one = Price(); Assert.That(one, Is.InRange(200, five * .85), "只剩都城，能拿的不多了");
            Town last = w.TownsOf("wei").Single(); Host h = First(w, "qin"); h.Cell = World.CellOf(last.Place); h.Siege = last.Place; Assert.That(w.Income("wei"), Is.Zero);
            Assert.That(Price(), Is.GreaterThan(one), "快打下來了，更不肯停");
            Assert.That(Regent.Weigh(w, kneel, "qin").Single(x => x.What.Contains("稱臣")).Points, Is.GreaterThan(300), "城被圍著收不到稅，稱臣還是值錢");
        }

        [Test]
        public void A_realm_down_to_its_last_towns_bows_sooner()
        {
            World w = Beaten(0, 0); Deal kneel = D("wei", "qin", L(T(Good.Truce)), L(T(Good.Vassal))); List<Troop> most = w.HostsOf("wei").First().Troops;
            while (Regent.Might(w, "wei") < Regent.Might(w, "qin") * .5) most.Add(new Troop { Id = w.NextId++, Type = "ji", N = Army.UnitSize("ji") });      // 兵力有秦的一半
            Assert.That(Regent.Balance(w, kneel, "wei"), Is.LessThan(0), "還有五座城，不必稱臣");
            foreach (Town t in w.TownsOf("wei").Where(t => !World.Capital(t)).Skip(1).ToArray()) t.Realm = "han";
            while (Regent.Might(w, "wei") < Regent.Might(w, "qin") * .5) most.Add(new Troop { Id = w.NextId++, Type = "ji", N = Army.UnitSize("ji") });
            Assert.That(Regent.Balance(w, kneel, "wei"), Is.GreaterThan(0), "只剩兩座城，再打就亡國了");
        }

        [Test]
        public void The_player_is_asked_with_terms_worth_taking_but_not_every_season()
        {
            World w = Beaten(12000, 2, "qin"); int asked = 0;
            for (int i = 0; i < 8; i++)
            {
                w.Asks.Clear(); Turn(w, "wei");
                foreach (Deal d in w.Asks) { asked++; Assert.That((d.From, d.To, d.Has(Good.Truce)), Is.EqualTo(("wei", "qin", true))); Assert.That(Regent.Balance(w, d, "qin"), Is.GreaterThanOrEqualTo(-200), "開得出讓人想答應的條件（提完之後魏又補了兵，差一點沒關係）"); Assert.That(d.Give, Is.Not.Empty); }
                w.Season++;
            }
            Assert.That(asked, Is.InRange(3, 4)); Assert.That(w.AtWar("qin", "wei"), "玩家還沒答應");
        }

        /* ---- 盟國 ---- */

        [Test]
        public void An_ally_comes_when_called_unless_it_is_hopeless()
        {
            foreach (bool weak in new[] { false, true })
            {
                World w = Open("yan"); w.Sign("wei", "han", Treaty.Ally); w.Declare("qin", "han");
                if (weak) { foreach (Host h in w.Hosts) if (h.Realm == "wei" || h.Realm == "han") h.Troops.Clear(); foreach (Town t in w.Towns) if (t.Realm == "wei" || t.Realm == "han") t.People = 300; Arm(w, "qin", 3); }
                Turn(w, "wei"); Assert.That(w.AtWar("wei", "qin"), Is.EqualTo(!weak));
            }
        }

        [Test]
        public void Friends_trade_and_ally_and_cool_friendships_end()
        {
            World w = Open("yan"); w.Nudge("wei", "han", 60); w.Nudge("han", "wei", 60);
            for (int i = 0; i < 2; i++) Turn(w, "wei");
            Assert.That((w.Bound("wei", "han", Treaty.Trade), w.Bound("wei", "han", Treaty.Ally)), Is.EqualTo((true, true)));
            w.Nudge("wei", "han", -90); Turn(w, "wei"); Assert.That(w.Bound("wei", "han", Treaty.Ally), "八季內不反悔");
            w.Season += 8; Turn(w, "wei"); Assert.That(w.Bound("wei", "han", Treaty.Ally), Is.False, "交情冷了就解除");
            // 盟國一國獨大了，不等期滿就解除
            w = Open("yan"); w.Sign("wei", "han", Treaty.Ally); w.Nudge("wei", "han", 90); w.Feared = "han"; Turn(w, "wei"); Assert.That(w.Bound("wei", "han", Treaty.Ally), Is.False, "不跟獨大的那國站在一起");
            // 最多兩個盟國
            w = Open("yan"); foreach (string r in new[] { "han", "zhao", "qi", "chu", "qin" }) { w.Nudge("wei", r, 80); w.Nudge(r, "wei", 80); }
            for (int i = 0; i < 12; i++) Turn(w, "wei");
            Assert.That(States.Order.Count(r => r != "wei" && w.Between("wei", r)?.Signed[(int)Treaty.Ally] == true), Is.EqualTo(2));
        }

        [Test]
        public void A_treaty_is_given_up_first_when_they_mean_to_attack()
        {
            World w = Open("yan"); foreach (Host h in w.HostsOf("han")) h.Troops.Clear(); foreach (Town t in w.TownsOf("han")) t.Watch.Clear();
            w.Sign("wei", "han", Treaty.Trade);
            foreach (Realm r in w.Realms) if (r.Id != "wei" && r.Id != "han") { w.Declare("wei", r.Id); w.Peace("wei", r.Id); w.Between("wei", r.Id).TruceUntil = 99; }      // 只有韓可以打
            int trust = w.Of("wei").Trust, left = -1, war = -1;
            for (int i = 0; i < 40 && war < 0; i++)
            {
                Turn(w, "wei");
                if (left < 0 && !w.Between("wei", "han").Signed.Any(s => s))
                {
                    left = w.Season; Assert.That((w.Of("wei").Prey, w.AtWar("wei", "han")), Is.EqualTo(("han", false)), "先解除，還沒動手");
                    Assert.That(Regent.Balance(w, D("han", "wei", L(T(Good.Trade))), "wei"), Is.LessThan(-9999), "另有打算，不會再簽");
                }
                if (w.AtWar("wei", "han")) war = w.Season;
                w.EndSeason();
            }
            Assert.That(left, Is.InRange(8, 20), "至少守約八季"); Assert.That(war, Is.InRange(left + World.Parting, left + World.Parting + 4), "等能打了再打");
            Assert.That(w.Of("wei").Trust, Is.GreaterThanOrEqualTo(trust), "沒有背約"); Assert.That(w.Of("wei").Prey, Is.Null);
        }

        [Test]
        public void Nobody_but_the_strongest_lays_hands_on_the_king()
        {
            (World, bool) Try(bool top)
            {
                World w = Open("yan"); foreach (Realm r in w.Realms) if (r.Id != "han" && r.Id != "zhou") { w.Declare("han", r.Id); w.Peace("han", r.Id); w.Between("han", r.Id).TruceUntil = 199; }
                Arm(w, "han", 1); First(w, "zhou").Troops.RemoveRange(1, First(w, "zhou").Troops.Count - 1); Arm(w, top ? "han" : "qin", 3);
                Assert.That(w.Lead().Who == "han", Is.EqualTo(top));
                for (int i = 0; i < 12 && !w.AtWar("han", "zhou"); i++) { w.Season = 48; Turn(w, "han"); }
                return (w, w.AtWar("han", "zhou"));
            }
            Assert.That((Try(false).Item2, Try(true).Item2), Is.EqualTo((false, true)));
        }

        /* ---- 合縱連橫 ---- */

        [Test]
        public void The_weak_band_together_against_a_giant_and_march()
        {
            World w = LeagueTests.Loom(); w.Of("qin").Gold = 500; int most = 0; bool met = false;
            for (int i = 0; i < 24 && most < 3; i++)
            {
                int season = w.Season; while (w.Season == season && Regent.Step(w)) { }
                met |= w.Union?.Target == "qin"; most = Math.Max(most, States.Order.Count(r => r != "qin" && w.AtWar(r, "qin")));
            }
            Assert.That(met, "合縱了"); Assert.That(most, Is.GreaterThanOrEqualTo(3), "一起出兵");
        }

        [Test]
        public void Nobody_picks_a_fight_he_would_have_to_beg_out_of()
        {
            foreach (bool banded in new[] { false, true })
            {
                World w = LeagueTests.Loom("yan"); w.Season = 4; foreach (string r in States.Order) if (r != "qin") w.Nudge(r, "qin", -60);
                foreach (Host h in w.HostsOf("qin").Skip(1)) h.Cell = World.CellOf(At(w, "雍").Place);      // 大軍不在邊上，城看起來好打
                Arm(w, "wei", 1); Assert.That(Regent.Might(w, "wei"), Is.LessThan(Regent.Might(w, "qin") * .55));
                if (!banded) foreach (Realm r in w.Realms) { r.Away = 99; if (r.Id != "wei" && r.Id != "qin") { w.Declare("wei", r.Id); w.Peace("wei", r.Id); w.Between("wei", r.Id).TruceUntil = 99; } }      // 誰都不能合縱，也只有秦可以打
                else { Assert.That(w.Rally("han"), Is.Null); Assert.That(w.InUnion("wei")); foreach (string m in w.Union.Members.ToArray()) Arm(w, m, 1); }
                for (int i = 0; i < 16 && !w.AtWar("wei", "qin"); i++) Turn(w, "wei");
                Assert.That(w.AtWar("wei", "qin"), Is.EqualTo(banded), banded ? "大家一起上就打得過" : "一個人去打，馬上就得求和");
            }
        }

        [Test]
        public void With_a_giant_about_nobody_starts_a_fight_with_anyone_else()
        {
            bool Attacks(string giant)
            {
                World w = Open("yan"); w.Season = 4; Arm(w, "wei", 2); foreach (Host h in w.HostsOf("han")) h.Troops.Clear(); foreach (Town t in w.TownsOf("han")) t.Watch.Clear(); w.Feared = giant;
                foreach (Realm r in w.Realms) if (r.Id != "wei" && r.Id != "han") { w.Declare("wei", r.Id); w.Peace("wei", r.Id); w.Between("wei", r.Id).TruceUntil = 99; }
                for (int i = 0; i < 12; i++) Turn(w, "wei"); Assert.That(w.News.Any(n => n.Text.Contains("魏向韓宣戰")), Is.EqualTo(giant != "qin"), "不會宣了又馬上停"); return w.AtWar("wei", "han");
            }
            Assert.That((Attacks(null), Attacks("qin"), Attacks("han")), Is.EqualTo((true, false, true)));
            // 小國的仗照打；自己是獨大那國的臣國，也不會為了對付它而停戰
            World v = Open("yan"); v.Declare("wei", "song"); v.Declare("zhao", "yan"); v.EndSeason(); v.Pending.Clear(); v.Feared = "qin";
            Assert.That(Regent.WantsPeace(v, "wei", "song"), Is.False); Assert.That(Regent.WantsPeace(v, "zhao", "yan")); v.Submit("zhao", "qin"); Assert.That(Regent.WantsPeace(v, "zhao", "yan"), Is.False);
        }

        [Test]
        public void A_giant_buys_off_a_member_and_asks_the_player_too()
        {
            foreach (string player in new[] { "", "wei" })
            {
                World w = LeagueTests.Loom(player); foreach (string r in States.Order) if (r != "qin") w.Nudge(r, "qin", -60);
                Assert.That(w.Rally("wei"), Is.Null); foreach (string m in w.Union.Members.ToArray()) if (player != "" && m != "wei") w.Nudge(m, "qin", -200);
                int n = w.Union.Members.Count, gold = w.Of("qin").Gold; Deal got = null;
                for (int i = 0; i < 40 && w.Union != null && w.Union.Members.Count == n && got == null; i++) { w.Asks.Clear(); Turn(w, "qin"); got = w.Asks.FirstOrDefault(); w.Season++; }
                if (player == "") { Assert.That(w.Union == null || w.Union.Members.Count == n - 1); Assert.That(w.News.Any(x => x.Text.Contains("退出合縱"))); Assert.That(States.Order.Any(r => r != "qin" && w.Of(r).Gold > 1200), "收了錢"); }
                else { Assert.That(got, Is.Not.Null, "最便宜的是玩家，就來問他"); Assert.That((got.From, got.Take.Single().Kind), Is.EqualTo(("qin", Good.Quit))); Assert.That(got.Give.Single().Kind, Is.EqualTo(Good.Gold)); }
            }
        }

        [Test]
        public void A_realm_at_war_with_the_player_makes_peace_with_him_before_it_joins_his_league()
        {
            World w = LeagueTests.Loom("chu"); w.Of("qin").Gold = 500; foreach (string r in States.Order) if (r != "qin") w.Nudge(r, "qin", -60); w.Of("qi").Away = 99;
            Assert.That(w.Rally("chu"), Is.Null); Assert.That(w.InUnion("qi"), Is.False); w.Declare("chu", "qi"); w.EndSeason(); w.Pending.Clear(); w.Of("qi").Away = 0; w.Nudge("qi", "qin", -200); Deal ask = null;
            for (int i = 0; i < 40 && ask == null; i++) { w.Asks.Clear(); Turn(w, "qi"); Assert.That((w.InUnion("qi"), w.AtWar("chu", "qi")), Is.EqualTo((false, true)), "玩家沒點頭，仗不會自己停"); ask = w.Asks.FirstOrDefault(); w.Season++; }
            Assert.That(ask, Is.Not.Null); Assert.That((ask.From, ask.To, ask.Has(Good.Truce)), Is.EqualTo(("qi", "chu", true)), "先來談停戰");
            Assert.That(w.Answer(ask, true), Is.Null); for (int i = 0; i < 40 && !w.InUnion("qi"); i++) { Turn(w, "qi"); w.Season++; } Assert.That((w.InUnion("qi"), w.AtWar("chu", "qi")), Is.EqualTo((true, false)), "談成了就加入");
        }

        [Test]
        public void Buying_off_a_member_takes_a_year_each_and_costs_the_rich_more()
        {
            World w = LeagueTests.Loom(); foreach (string r in States.Order) if (r != "qin") w.Nudge(r, "qin", -60); Assert.That(w.Rally("wei"), Is.Null); string m = w.Union.Members[1]; Deal quit = D("qin", m, null, null, L(T(Good.Quit)));
            w.Of("qin").Gold = 1000; int cheap = Regent.Balance(w, quit, m); w.Of("qin").Gold = 40000; Assert.That(Regent.Balance(w, quit, m), Is.LessThanOrEqualTo(cheap - 3000), "看準他有錢，獅子大開口");
            int n = w.Union.Members.Count; for (int i = 0; i < 4 && w.Union != null; i++) { Turn(w, "qin"); w.Season++; } Assert.That(w.Union?.Members.Count, Is.EqualTo(n - 1), "一年買走一國，不多不少");
        }

        [Test]
        public void The_player_is_invited_when_they_need_him()
        {
            World w = LeagueTests.Loom("wei"); w.Of("qin").Gold = 500; foreach (string r in States.Order) if (r != "qin") w.Nudge(r, "qin", -60);
            var asked = new List<Deal>();
            for (int i = 0; i < 12 && asked.Count == 0; i++) { w.Asks.Clear(); foreach (string r in States.Order) if (r != "wei" && r != "qin") Turn(w, r); w.EndSeason(); w.Pending.Clear(); asked.AddRange(w.Asks.Where(d => d.Has(Good.Join))); }
            Assert.That(asked, Is.Not.Empty); Assert.That((asked[0].To, asked[0].Take.Single().Kind), Is.EqualTo(("wei", Good.Join)));
            Assert.That(w.Answer(asked[0], true), Is.Null); Assert.That(w.InUnion("wei") && w.Union.Members.Count >= 3);
        }

        /* ---- 變法 ---- */

        /// <summary>這一國每座城都這樣改。</summary>
        private static void Each(World w, string realm, Action<Town> change) { foreach (Town t in w.TownsOf(realm).ToArray()) change(t); }
        /// <summary>十二條法令各自最合用的局面。Done 是先前已經推行過的。</summary>
        private static readonly (int Law, string Realm, int[] Done, string Why, Action<World> Set)[] Needs =
        {
            (Laws.Till, "wei", new[] { Laws.Fields }, "人住滿了，糧倉也有了，養的兵還是比收成多一點", w => { Arm(w, "wei", 3); Each(w, "wei", t => { t.Level[World.Farm] = t.Level[World.Granary] = 1; t.People = w.MostPeople(t); }); }),
            (Laws.Level, "qin", new int[0], "大軍要靠買糧養", w => Arm(w, "qin", 3)),
            (Laws.Fields, "qin", new int[0], "剛開局，最缺的是金", w => { }),
            (Laws.Plough, "qin", new int[0], "地廣人稀", w => Each(w, "qin", t => { t.People = 1200; t.Mood = 80; })),
            (Laws.Ranks, "qin", new[] { Laws.Level, Laws.Fields, Laws.Rolls }, "軍隊都滿編了，還在打仗", w => { Arm(w, "qin", 5); w.Declare("qin", "wei"); }),
            (Laws.Rolls, "qin", new[] { Laws.Level }, "大軍連年打仗，補員跟不上", w => { Arm(w, "qin", 5); w.Declare("qin", "wei"); }),
            (Laws.Picked, "qin", new[] { Laws.Level, Laws.Fields }, "靠特色兵打仗，兵營都還是一級", w => { Arm(w, "qin", 5); Each(w, "qin", t => t.Level[World.Camp] = 1); }),
            (Laws.Riders, "zhao", new int[0], "騎兵多", w => { }),
            (Laws.Bail, "qin", new int[0], "到處快鬧盜賊了", w => { w.Of("qin").Tax = 2; w.Of("qin").Broke = true; Each(w, "qin", t => { t.Mood = 28; t.Taken = 0; }); }),
            (Laws.Counties, "chu", new[] { Laws.Fields }, "城多，管不過來", w => { foreach (Town t in w.Towns.Where(t => t.Realm != "chu" && !World.Capital(t)).Take(12).ToArray()) t.Realm = "chu"; Each(w, "chu", t => t.Keeper = null); }),
            (Laws.Audit, "han", new[] { Laws.Fields }, "郡守都很會治理", w => { int i = 0; Each(w, "han", t => { t.People = 6000; t.Keeper = w.HeroesOf("han").Skip(i++).FirstOrDefault(); if (t.Keeper != null) t.Keeper.Skill[Hero.Rule] = 90; }); }),
            (Laws.Merit, "qin", new int[0], "養了一大批武將，都很忠心", w => { foreach (Hero h in w.Heroes.Take(16)) { h.Realm = "qin"; h.Loyal = 90; } }),
        };

        [Test]
        public void Every_law_is_somebodys_first_choice([Range(0, 11)] int i)
        {
            (int law, string realm, int[] done, string why, Action<World> set) = Needs[i]; Assert.That(law, Is.EqualTo(i + 1));
            World w = Open("yan"); w.Of(realm).Done = done.Sum(l => 1 << l); set(w);
            var worth = Laws.All.Where(l => !w.Of(realm).Has(l.Id)).Select(l => (l.Name, Gain: Regent.Merits(w, realm, l.Id))).OrderByDescending(x => x.Gain).ToList();
            Assert.That(worth[0].Name, Is.EqualTo(Laws.Of(law).Name), $"{why}：{string.Join("，", worth.Select(x => $"{x.Name} {x.Gain:0}"))}");
            Assert.That(w.Of(realm).Done, Is.EqualTo(done.Sum(l => 1 << l)), "只是估價，不能真的動到");
        }

        /// <summary>差不多值得的時候，各國挑自己有名的那一套。</summary>
        [TestCase("qin", Laws.Plough)] [TestCase("chu", Laws.Merit)] [TestCase("zhao", Laws.Riders)] [TestCase("qi", Laws.Merit)] [TestCase("yan", Laws.Riders)]
        public void After_the_land_reform_each_realm_goes_its_own_way(string realm, int law)
        {
            World w = Open(realm == "yan" ? "han" : "yan"); Realm r = w.Of(realm); r.Done = Laws.Start(realm) | 1 << Laws.Fields; r.Gold = 8000; Turn(w, realm); Assert.That(r.Law == 0 ? "沒有" : Laws.Of(r.Law).Name, Is.EqualTo(Laws.Of(law).Name));
        }

        [Test]
        public void They_reform_when_they_can_afford_it_and_never_into_a_revolt()
        {
            World w = Open("yan"); Realm q = w.Of("qin"); q.Done = 0; q.Gold = 400; Turn(w, "qin"); int early = q.Law;
            w = Open("yan"); q = w.Of("qin"); q.Done = 0; q.Gold = 6000; Turn(w, "qin"); Assert.That((early, q.Law), Is.EqualTo((0, Laws.Fields)), "先留著養兵；錢夠了就推最值得的");
            // 推行的那一年民心會掉，再掉就叛變的時候不推
            w = Open("yan"); q = w.Of("qin"); q.Done = 0; q.Gold = 6000; q.Tax = 0; w.Season = 5; foreach (string n in new[] { "宜陽", "少梁" }) { Town t = At(w, n); t.Realm = "qin"; t.Taken = 0; t.People = w.MostPeople(t) * 2; }
            int low = w.TownsOf("qin").Min(t => w.Goal(t)); Assert.That(low, Is.InRange(World.Revolt, World.Revolt + World.Upheaval - 1), "這個局面要剛好在邊上"); Turn(w, "qin"); Assert.That(q.Law, Is.Zero);
        }

        /* ---- 守信 ---- */

        [Test]
        public void Nobody_breaks_faith_or_walks_out_of_a_treaty_early()
        {
            int treaties = Kept(4) + Kept(8); Assert.That(treaties, Is.GreaterThan(4), "真的有在簽約");
        }
        /// <summary>電腦自己玩六十季，看有沒有人背約。回傳簽了幾個。</summary>
        private static int Kept(ulong seed)
        {
            World w = World.Open("", seed); var made = new Dictionary<(string, string, int), int>(); int treaties = 0;
            while (w.Season < 60)
            {
                int season = w.Season; while (w.Season == season && w.End == Ending.None && Regent.Step(w)) { }
                if (w.Season == season) break;
                Assert.That(w.News.Where(n => n.Season >= season - 1).Any(n => n.Text.Contains("毀約")), Is.False, $"第 {season} 季");
                foreach (Pact p in w.Pacts)
                    for (int t = 0; t < 3; t++)
                    {
                        var key = (p.A, p.B, t);
                        if (p.Signed[t]) { if (!made.ContainsKey(key)) { made[key] = season; treaties++; } }
                        else if (made.TryGetValue(key, out int since)) { made.Remove(key); if (p.War < 0) Assert.That(season - since, Is.GreaterThanOrEqualTo(7), $"{p.A} {p.B} 第 {since} 季簽、第 {season} 季就沒了"); }
                    }
            }
            return treaties;
        }
    }
}
