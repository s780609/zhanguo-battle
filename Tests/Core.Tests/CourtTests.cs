using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;
using static Zhanguo.Tests.WorldTests;

namespace Zhanguo.Tests
{
    /// <summary>電腦國家的理財：先蓋什麼、怎麼定稅、養多少兵、哪裡要人看著。</summary>
    public class CourtTests
    {
        private static int Cell(string name) => World.CellOf(Atlas.Of(name).Id);

        /// <summary>和誰都停戰的一國，只會理財。</summary>
        private static World Quiet(string realm, int gold)
        {
            World w = Open(realm == "yan" ? "han" : "yan");
            foreach (Realm r in w.Realms) if (r.Id != realm) w.Pacts.Add(new Pact { A = realm, B = r.Id, TruceUntil = 999 });
            w.Of(realm).Gold = gold;
            return w;
        }

        private static void Turn(World w, string realm)
        {
            w.Turn = w.Realms.FindIndex(r => r.Id == realm) + 1; w.Stage = 0;
            int turn = w.Turn;
            for (int i = 0; i < 200 && w.Turn == turn && Regent.Step(w); i++) { }
        }

        /// <summary>這一國正在蓋的：城名和建設。</summary>
        private static string Begun(World w, string realm) => string.Join("、", w.TownsOf(realm).Where(t => t.Building != 0).Select(t => t.Name + Works.Of(t.Building).Name));

        private static void Fill(World w, Host h, string type) { while (h.Troops.Count < Army.MaxUnits) h.Troops.Add(new Troop { Id = w.NextId++, Type = type, N = Army.UnitSize(type) }); }

        /// <summary>除了 but 以外的建設全部當成蓋滿了，才看得出它在剩下的裡面怎麼選。</summary>
        private static void Done(World w, string realm, params int[] but)
        {
            foreach (Town t in w.TownsOf(realm)) foreach (Work k in Works.All) if (!but.Contains(k.Kind)) t.Level[k.Kind] = k.Most;
        }

        [TestCase(1, 2)] [TestCase(3, 2)] [TestCase(4, 3)] [TestCase(6, 3)] [TestCase(7, 4)] [TestCase(16, 7)]
        public void Every_third_town_after_the_first_carries_another_army(int towns, int armies)
        {
            World w = Open();
            foreach (Town t in w.Towns) t.Realm = t.Place < towns ? "qin" : "wei";
            Assert.That(w.MostHosts("qin"), Is.EqualTo(armies));
        }

        [Test]
        public void A_rich_state_trades_its_plain_troops_for_better_ones_one_a_season()
        {
            World Rich(int gold)
            {
                World w = Quiet("qin", gold);
                Done(w, "qin");
                foreach (Host h in w.HostsOf("qin")) { h.Troops.Clear(); Fill(w, h, "dao"); h.Cell = Cell("咸陽"); }
                w.Hosts.RemoveAll(h => h.Realm == "qin" && h != First(w, "qin"));
                Turn(w, "qin");
                return w;
            }
            World a = Rich(6000), b = Rich(900);
            Assert.That(First(a, "qin").Troops.Count(t => t.Type == "dao"), Is.EqualTo(9));
            Assert.That(At(a, "咸陽").Coming, Is.Not.Empty); Assert.That(Army.CostOf(At(a, "咸陽").Coming[0].Type), Is.GreaterThan(Army.CostOf("dao")));
            Assert.That(First(b, "qin").Troops.Count, Is.EqualTo(Army.MaxUnits), "錢不多就不換");
        }

        [Test]
        public void The_salt_works_come_first()
        {
            World w = Quiet("wei", 320);      // 只夠蓋一處
            Turn(w, "wei");
            Assert.That(Begun(w, "wei"), Is.EqualTo("安邑資源地"));
        }

        [Test]
        public void Even_at_war_what_pays_back_fast_is_built_before_more_men()
        {
            World w = Bare("yan"); w.Of("wei").Gold = 320;
            w.Declare("wei", "han"); w.EndSeason(); w.Of("wei").Gold = 320;
            Turn(w, "wei");
            Assert.That(Begun(w, "wei"), Is.EqualTo("安邑資源地"));
        }

        [Test]
        public void States_short_of_grain_open_their_fields_first()
        {
            string Pick(bool hungry)
            {
                World w = Quiet("wei", 320);      // 只夠開一處
                Done(w, "wei", World.Farm, World.Site, World.Office);
                foreach (string n in new[] { "安邑", "少梁" }) At(w, n).Level[World.Site] = 2;
                foreach (Host h in w.HostsOf("wei")) if (hungry) Fill(w, h, "ji"); else h.Troops.Clear();
                w.Of("wei").Grain = hungry ? 0 : 600;
                Turn(w, "wei");
                return Begun(w, "wei");
            }
            Assert.That(Pick(true), Is.EqualTo("大梁資源地"), "鴻溝的糧田");
            Assert.That(Pick(false), Is.Empty, "糧吃不完：存錢蓋農田");
        }

        [Test]
        public void A_big_army_is_worth_a_smithy()
        {
            string Pick(int units)
            {
                World w = Quiet("qin", 420);
                Done(w, "qin", World.Smith, World.Office);
                w.Of("qin").Law = Laws.Fields; w.Of("qin").LawDue = 99;      // 正在變法，不用為下一條存錢
                foreach (Host h in w.HostsOf("qin")) { if (units > h.Troops.Count) Fill(w, h, "ji"); else h.Troops = h.Troops.Take(units).ToList(); }
                Turn(w, "qin");
                return Begun(w, "qin");
            }
            Assert.That(Pick(10), Does.Contain("冶鐵坊"));
            Assert.That(Pick(1), Does.Not.Contain("冶鐵坊"));
        }

        [Test]
        public void Cavalry_states_with_a_pasture_build_stables_and_the_others_do_not()
        {
            string Pick(string type, int pasture)
            {
                World w = Quiet("zhao", 460);
                Done(w, "zhao", World.Stable, World.Office);
                foreach (Town t in w.TownsOf("zhao")) t.Level[World.Site] = World.SiteOf(t) == Yield.Horse ? pasture : 2;
                foreach (Host h in w.HostsOf("zhao")) { h.Troops.Clear(); Fill(w, h, type); }
                Turn(w, "zhao");
                return Begun(w, "zhao");
            }
            Assert.That(Pick("qi", 2), Does.Contain("馬廄"));
            Assert.That(Pick("ji", 2), Does.Not.Contain("馬廄"), "沒有車騎，蓋了也沒用");
            Assert.That(Pick("qi", 0), Is.EqualTo("代資源地"), "先開馬場");
        }

        [Test]
        public void Walls_go_up_on_the_border()
        {
            World w = Quiet("chu", 5000);
            Done(w, "chu", World.Wall);
            w.Season = 3;
            foreach (string n in new[] { "郢", "上庸", "宛", "陳", "下蔡", "長沙" }) Assert.That(At(w, n).Realm, Is.EqualTo("chu"));
            Turn(w, "chu");
            Assert.That(Begun(w, "chu"), Does.Contain("宛城牆").And.Not.Contain("長沙"), "宛挨著韓和魏，長沙在江南");
        }

        [Test]
        public void Unrest_brings_lighter_taxes_and_offices()
        {
            World Fresh(bool taken)
            {
                World w = Quiet("qin", 700); w.Season = 20;
                Done(w, "qin", World.Office, World.Wall);
                foreach (string n in new[] { "義渠", "南鄭", "少梁" })
                {
                    Town t = At(w, n); t.Realm = "qin"; t.Taken = taken ? 20 : -99; t.Mood = taken ? 24 : 60;
                    foreach (int k in new[] { World.Farm, World.Market, World.Granary, World.Site }) t.Level[k] = Works.Of(k).Most;      // 還空一格
                }
                Turn(w, "qin");
                return w;
            }
            World a = Fresh(true), b = Fresh(false);
            Assert.That(a.Of("qin").Tax, Is.EqualTo(0), "不減稅就會叛變");
            Assert.That(b.Of("qin").Tax, Is.EqualTo(1));
            Assert.That(Begun(a, "qin"), Does.Contain("官署"));
        }

        [Test]
        public void Taxes_go_up_only_while_money_is_short_and_nobody_would_riot()
        {
            int Tax(int gold, int mood)
            {
                World w = Quiet("qin", gold); w.Season = 1; w.Of("qin").Grain = 0;
                w.Hosts.Add(new Host { Id = w.NextId++, Realm = "qin", Cell = Cell("雍") });
                foreach (Host h in w.HostsOf("qin")) Fill(w, h, "ruishi");
                foreach (Town t in w.TownsOf("qin")) { t.Mood = mood; if (mood < 40) t.People = w.MostPeople(t) * 5 / 4; }
                Turn(w, "qin");
                return w.Of("qin").Tax;
            }
            Assert.That(Tax(3000, 60), Is.EqualTo(1));
            Assert.That(Tax(0, 60), Is.EqualTo(2));
            Assert.That(Tax(0, 30), Is.Not.EqualTo(2), "民心已經很低");
        }

        [Test]
        public void Nobody_hires_men_it_has_just_let_go_and_the_pay_is_met()
        {
            World w = Quiet("chu", 0);
            foreach (string n in new[] { "上庸", "宛", "陳", "下蔡", "長沙" }) At(w, n).Realm = "qin";
            foreach (Host h in w.HostsOf("chu")) Fill(w, h, "dao");
            int had = w.HostsOf("chu").Sum(h => h.Troops.Count);
            for (int i = 0; i < 8; i++)
            {
                Turn(w, "chu");
                Assert.That(w.TownsOf("chu").Sum(t => t.Coming.Count) == 0 || w.HostsOf("chu").Sum(h => h.Troops.Count) >= had, "這一季剛遣散過就不招兵");
                had = w.HostsOf("chu").Sum(h => h.Troops.Count);
                w.EndSeason();
                Assert.That(w.Of("chu").Broke || w.Of("chu").Hungry, Is.False, $"第 {i} 季");
            }
        }

        [Test]
        public void An_idle_army_watches_over_a_town_about_to_rise()
        {
            string Where(bool angry)
            {
                World w = Quiet("chu", 500); w.Season = 20;
                Host h = First(w, "chu");
                w.Hosts.RemoveAll(x => x.Realm == "chu" && x != h || x.Cell == Cell("睢陽"));
                Fill(w, h, "ji");
                foreach (string n in new[] { "睢陽", "南鄭", "吳" }) { Town t = At(w, n); t.Realm = "chu"; t.Taken = angry ? 20 : -99; if (n != "睢陽") t.Level[World.Office] = 3; }
                for (int i = 0; i < 8; i++) { Turn(w, "chu"); h.Points = 100; }
                return w.TownAt(h)?.Name;
            }
            Assert.That(Where(false), Is.EqualTo("宛"), "平常守離韓、魏近的");
            Assert.That(Where(true), Is.EqualTo("睢陽"), "剛打下來、沒人看著就會叛變");
        }

        [Test]
        public void Raiders_at_a_works_are_driven_off_even_far_from_the_walls()
        {
            World w = Open("yan");
            // 找一個站在資源地旁邊、離城卻超過六十公里的位置
            (Town t, int cell) = w.TownsOf("zhao").Concat(w.TownsOf("chu")).Concat(w.TownsOf("qi")).Where(x => World.SiteOf(x) != Yield.None)
                .SelectMany(x => World.ZoneOf(Terrain.Shared.At(Atlas.Sites[x.Place].X, Atlas.Sites[x.Place].Z)).Select(c => (x, c))).First(x => World.Apart(World.CellOf(x.x.Place), x.c) > 62 && w.Lord(x.c) == x.x.Realm);
            foreach (Host o in w.Hosts.ToArray()) if (o.Realm == t.Realm) w.Hosts.Remove(o);
            var h = new Host { Id = w.NextId++, Realm = t.Realm, Cell = World.CellOf(t.Place) };
            w.Hosts.Add(h); Fill(w, h, "ji");
            w.Declare("qin", t.Realm); w.EndSeason();
            Host e = First(w, "qin"); e.Troops = e.Troops.Take(2).ToList(); e.Cell = cell;
            t.Level[World.Site] = 1;
            Assert.That(w.Halted(t));
            Turn(w, t.Realm);
            Assert.That(w.TownAt(h), Is.Null, $"{t.Name}的軍隊要出城去趕");
        }
    }
}
