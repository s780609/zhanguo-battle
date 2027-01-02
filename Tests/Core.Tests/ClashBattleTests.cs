using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;
using static Zhanguo.Tests.WorldTests;

namespace Zhanguo.Tests
{
    public class ClashBattleTests
    {
        private static Clash Meet(string a, string b, out World w, string player = "qin")
        {
            w = Open(player); w.Declare(a, b); w.EndSeason();
            Host q = First(w, a), h = First(w, b);
            Place at = Atlas.Of("睢陽"); q.Cell = Terrain.Shared.At(at.X - 60, at.Z); h.Cell = q.Cell + 1;
            Assert.That(w.Attack(q.Id, h.Id), Is.Null);
            return w.Next();
        }

        [Test]
        public void Troops_take_the_field_with_the_men_they_have()
        {
            ArmyPlan p = Army.Deploy("chu", 0, new[] { (11, "ji", 40), (12, "ji", 80), (13, "xijia", 7), (14, "che", 3) }, "景舍", 8);
            Assert.That(p.Units.Where(u => u.General == null).Select(u => (u.Id, u.N)), Is.EquivalentTo(new[] { (11, 40), (12, 80), (13, 7), (14, 3) }), "楚在大地圖沒有免費的後戟");
            Assert.That(p.Units.Last().General, Is.EqualTo("景舍")); Assert.That(p.Units.Last().N, Is.EqualTo(8));
            Assert.That(p.Units.Where(u => u.General == null).All(u => u.Name == Units.Types[u.Type].Name), "只寫兵種，不編號");
        }

        [Test]
        public void The_old_way_of_deploying_is_unchanged()
        {
            foreach (string id in States.Order)
            {
                var picks = Army.AutoPicks(id, 1500);
                ArmyPlan a = Army.Deploy(id, 1, picks);
                int n = 1;
                ArmyPlan b = Army.Deploy(id, 1, Army.Roster(id).SelectMany(t => Enumerable.Repeat(t, Army.Count(picks, t))).Select(t => (n++, t, Army.UnitSize(t))).ToList(), States.All[id].General, 32);
                if (id == "chu") continue;
                Assert.That(b.Units.Select(u => (u.Type, u.Name, u.N, u.Dx, u.Z, u.Face)), Is.EqualTo(a.Units.Select(u => (u.Type, u.Name, u.N, u.Dx, u.Z, u.Face))), id);
            }
        }

        [Test]
        public void The_result_finds_its_way_back_by_id([Values("qin", "han")] string player)
        {
            Clash c = Meet("qin", "han", out World w, player);
            Scenario sc = c.Open(player, Skill.Normal);
            Assert.That(sc.States[0], Is.EqualTo(player), "玩家永遠是我方");
            var b = new Battle(sc, new Random(3).NextDouble);
            string type = c.Sides[0].Troops[0].Type; int id = c.Sides[0].Troops[0].Id;
            Unit u = b.Units.Single(x => x.Id == id);
            Assert.That(u.Type, Is.EqualTo(type));
            u.Men.RemoveRange(0, 10);
            b.Won = player == "qin";
            Outcome o = c.Read(b, player);
            Assert.That(o.Won);
            Assert.That(o.Left[0][0], Is.EqualTo(Army.UnitSize(type) - 10));
            Assert.That(o.Left[1], Is.EqualTo(c.Sides[1].Troops.Select(t => t.N)));
            Assert.That(o.Guard.Take(2), Is.EqualTo(c.Sides.Select(s => s.Guard))); Assert.That(o.LeadAlive, Is.All.True);
        }

        [Test]
        public void Small_states_and_nameless_generals_can_fight()
        {
            Clash c = Meet("qin", "song", out World w);
            var b = new Battle(c.Open("qin", Skill.Normal), new Random(3).NextDouble);
            for (int i = 0; i < 60; i++) b.Step();
            Assert.That(b.Units.Count(u => u.General != null), Is.EqualTo(2));
            Assert.That(b.Sc.Names, Is.EqualTo(new[] { "秦", "宋" }));
            Assert.That(b.Sc.States[0], Is.Not.EqualTo(b.Sc.States[1]));
        }

        [Test]
        public void A_retreat_loses_the_day_but_brings_the_free_men_home()
        {
            Clash c = Meet("qin", "han", out World w);
            var b = new Battle(c.Open("qin", Skill.Normal), new Random(3).NextDouble);
            b.Appoint(0, new Officers(b, 0));
            for (int i = 0; i < 30 * 60 * 6 && b.Units.Where(u => u.Side == 0).Sum(u => u.Men.Count(m => m.Foe != null)) < 20; i++) b.Step();
            Assert.That(b.Won, Is.Null);
            var before = b.Units.Where(u => u.Side == 0 && u.General == null).ToDictionary(u => u.Id, u => (All: u.Men.Count, Held: u.Men.Count(m => m.Foe != null)));
            b.Retreat(0);
            Assert.That(b.Won, Is.False);
            for (int i = 0; i < 150; i++) b.Step();      // 收場的幾秒裡部隊長再打也不影響帶回的人
            Outcome o = c.Read(b, "qin");
            Assert.That(o.Fled); Assert.That(o.Won, Is.False);
            for (int i = 0; i < c.Sides[0].Troops.Count; i++) { var k = before[c.Sides[0].Troops[i].Id]; Assert.That(o.Left[0][i], Is.EqualTo(k.All - (k.Held + 1) / 2)); }
            int[] left = o.Left[0];
            var troops = c.Sides[0].Troops;
            w.Settle(c, o);
            Assert.That(troops.Select(t => t.N), Is.EqualTo(left), "撤退的不再有人歸隊");
        }

        [Test]
        public void A_retreat_after_the_end_changes_nothing()
        {
            Clash c = Meet("qin", "han", out _);
            var b = new Battle(c.Open("qin", Skill.Normal), new Random(3).NextDouble) { Won = true };
            b.Retreat(0);
            Assert.That(b.Won, Is.True);
        }
    }
}
