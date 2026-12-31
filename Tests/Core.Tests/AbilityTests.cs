using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Core;
using static Zhanguo.Tests.Drill;

namespace Zhanguo.Tests
{
    /// <summary>選到部隊時，牌的上方跳出來的小選項：跑步、固守人人都有，避敵只有靠弓弩吃飯的才有。</summary>
    [TestFixture, Parallelizable(ParallelScope.All)]
    public class AbilityTests
    {
        private const double North = -Math.PI / 2;

        private static Battle Alone(out Unit u, out List<Unit> us, string type = "ji")
        {
            Battle w = Quiet(5);
            u = Of(w, type);
            Clear(w, u);
            Put(u, 0, 60, North);
            us = new List<Unit> { u };
            return w;
        }

        [Test]
        public void Every_unit_can_be_told_to_run_and_to_stand()
        {
            foreach (string t in Units.Types.Keys)
            {
                List<Ability> have = Abilities.Of(new List<Unit> { new Unit { Type = t, T = Units.Types[t] } });
                Assert.That(have, Does.Contain(Abilities.Rush).And.Contain(Abilities.Stand), t);
            }
        }

        [Test]
        public void No_two_share_a_key_or_a_seal()
        {
            Assert.That(Abilities.All.Select(a => a.Key), Is.Unique);
            Assert.That(Abilities.All.Select(a => a.Seal), Is.Unique);
        }

        /// <summary>站著的時候按跑步也要有反應：先記著，之後下的命令都用跑的，直到再按一次。</summary>
        [Test]
        public void Pressed_while_standing_it_makes_the_next_orders_run()
        {
            Battle w = Alone(out Unit u, out List<Unit> us);
            Assert.That(Abilities.Rush.On(u), Is.False);
            Abilities.Press(w, us, Abilities.Rush);
            Assert.That(Abilities.Rush.On(u));
            for (int i = 0; i < 2; i++)
            {
                Orders.Move(w, us, 0, 30 - 30 * i, false);
                Assert.That(u.Run, $"第 {i + 1} 次");
                Assert.That(Abilities.Rush.On(u));
            }
            Abilities.Press(w, us, Abilities.Rush);
            Assert.That(u.Run, Is.False, "正在跑的馬上改用走的");
            Assert.That(Abilities.Rush.On(u), Is.False);
            Orders.Move(w, us, 0, 30, false);
            Assert.That(u.Run, Is.False);
        }

        [Test]
        public void It_also_covers_attacks_and_drawn_lines()
        {
            Battle w = Quiet(5);
            Unit u = Of(w, "ji"), foe = Of(w, "dao", 1);
            Clear(w, u, foe);
            Put(u, 0, 60, North); Put(foe, 0, -40, -North);
            var us = new List<Unit> { u };
            Abilities.Press(w, us, Abilities.Rush);
            Orders.Attack(w, us, foe);
            Assert.That(u.Run, "進攻");
            Orders.Apply(w, Orders.Line(us, -10, 40, 10, 40));
            Assert.That(u.Run, "拉線列陣");
        }

        /// <summary>連點兩下是「這一趟用跑的」，到了就算了，不會把開關打開。</summary>
        [Test]
        public void A_double_click_runs_once_and_does_not_stick()
        {
            Battle w = Alone(out Unit u, out List<Unit> us);
            Orders.Move(w, us, 0, 40, false, true);
            Assert.That(Abilities.Rush.On(u), "這一趟在跑，選項要亮著");
            Run(w, 20);
            Assert.That(u.Goal, Is.Null);
            Assert.That(Abilities.Rush.On(u), Is.False);
            Orders.Move(w, us, 0, 20, false);
            Assert.That(u.Run, Is.False);
        }

        [Test]
        public void Standing_stops_them_where_they_are_and_a_second_press_lets_them_go()
        {
            Battle w = Alone(out Unit u, out List<Unit> us);
            Orders.Move(w, us, 0, 0, false);
            Run(w, 3);
            Abilities.Press(w, us, Abilities.Stand);
            Assert.That((u.Stand, u.Goal), Is.EqualTo((true, (Goal?)null)));
            Assert.That(Abilities.Stand.On(u));
            Abilities.Press(w, us, Abilities.Stand);
            Assert.That(u.Stand, Is.False);
            Assert.That(Abilities.Stand.On(u), Is.False);
        }

        [Test]
        public void A_new_order_ends_the_stand()
        {
            Battle w = Alone(out Unit u, out List<Unit> us);
            Abilities.Press(w, us, Abilities.Stand);
            Orders.Move(w, us, 0, 30, false);
            Assert.That(Abilities.Stand.On(u), Is.False);
        }
    }
}
