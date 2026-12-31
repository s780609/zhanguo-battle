using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Core;
using static Zhanguo.Tests.Drill;

namespace Zhanguo.Tests
{
    /// <summary>「避敵」技能：弓弩隊開著時，敵人靠近就自己退開，退開了再停下來射。</summary>
    [TestFixture, Parallelizable(ParallelScope.All)]
    public class EvadeTests
    {
        private const double North = -Math.PI / 2, South = Math.PI / 2;

        private static void Turn(Battle w, bool on, params Unit[] us)
        {
            if (us.All(Abilities.Evade.On) != on) Abilities.Press(w, us.ToList(), Abilities.Evade);
        }

        /// <summary>弩兵站在 (0, 40)，敵人從北邊 gap 公尺外攻過來。</summary>
        private static Battle Attacked(string by, double gap, bool on, out Unit nu, out Unit foe, params Unit[] _)
        {
            Battle w = Quiet(5);
            nu = Of(w, "nu"); foe = Of(w, by, 1);
            Clear(w, nu, foe);
            Put(nu, 0, 40, North); Put(foe, 0, 40 - gap, South);
            nu.Fire = true;
            Turn(w, on, nu);
            w.OrderAttack(foe, nu);
            return w;
        }

        /* ---- 誰有、怎麼開關 ---- */

        [Test]
        public void Only_units_that_live_by_the_bow_have_it()
        {
            foreach (string t in Units.Types.Keys)
            {
                var u = new Unit { Type = t, T = Units.Types[t] };
                Assert.That(Abilities.Of(new List<Unit> { u }).Contains(Abilities.Evade), Is.EqualTo(t == "nu" || t == "jinnu" || t == "qishe"), t);
            }
        }

        [Test]
        public void Crossbowmen_start_with_it_off_and_horse_archers_with_it_on()
        {
            var w = new Battle(Army.Field("zhao", "han", "plain", 1800, new Dictionary<string, int> { ["qishe"] = 1, ["nu"] = 1 }, new Dictionary<string, int> { ["jinnu"] = 1 }), new Dice(3).Next);
            Assert.That(Of(w, "qishe").Evade, Is.True);
            Assert.That(Of(w, "nu").Evade, Is.False);
            Assert.That(Of(w, "jinnu", 1).Evade, Is.False);
        }

        [Test]
        public void One_press_turns_the_whole_group_on_and_the_next_turns_it_off()
        {
            Battle w = Quiet(3, new Dictionary<string, int> { ["nu"] = 3, ["ji"] = 1 });
            List<Unit> us = w.Units.Where(u => u.Side == 0).ToList(), nu = us.Where(u => u.Type == "nu").ToList();
            Turn(w, true, nu[0]);
            Assert.That(nu.Select(Abilities.Evade.On), Is.EqualTo(new[] { true, false, false }));
            Abilities.Press(w, us, Abilities.Evade);
            Assert.That(nu.All(Abilities.Evade.On), "有開有關時，先全部打開");
            Assert.That(us.Where(u => u.Type != "nu").All(u => !u.Evade), "沒有這個技能的不受影響");
            Abilities.Press(w, us, Abilities.Evade);
            Assert.That(nu.Any(Abilities.Evade.On), Is.False);
        }

        /// <summary>固守就是不准退，按鈕要跟著暗掉；再按一下技能就解除固守。</summary>
        [Test]
        public void Holding_ground_switches_it_off_until_pressed_again()
        {
            Battle w = Attacked("ji", 70, true, out Unit nu, out _);
            Orders.Hold(w, new List<Unit> { nu });
            Assert.That(Abilities.Evade.On(nu), Is.False);
            Run(w, 30);
            Assert.That(M.Hyp(nu.Cx, nu.Cz - 40), Is.LessThan(3), "固守就不退");
            Abilities.Press(w, new List<Unit> { nu }, Abilities.Evade);
            Assert.That(Abilities.Evade.On(nu), Is.True);
            Assert.That(nu.Stand, Is.False);
        }

        /* ---- 退 ---- */

        [Test]
        public void They_fall_back_shoot_again_and_stay_out_of_reach([Values("ji", "dao")] string by)
        {
            (int Mine, int Theirs, double Tangled) Fight(bool on)
            {
                Battle w = Attacked(by, 75, on, out Unit nu, out Unit foe);
                double busy = 0;
                Run(w, 70, () => busy = Math.Max(busy, nu.Busy));
                return (nu.N0 - nu.Men.Count, foe.N0 - foe.Men.Count, busy);
            }
            var still = Fight(false); var shy = Fight(true);
            TestContext.Out.WriteLine($"{by} 不避 {still} 避 {shy}");
            Assert.That(still.Mine, Is.GreaterThan(8), "站著不動會被砍");
            Assert.That(shy.Mine, Is.LessThan(still.Mine / 3.0));
            Assert.That(shy.Theirs, Is.GreaterThan(10), "不是只顧著跑，也有射");
        }

        [Test]
        public void They_ignore_an_enemy_who_is_busy_with_our_line()
        {
            Battle w = Quiet(5);
            Unit nu = Of(w, "nu"), ji = Of(w, "ji"), foe = Of(w, "dao", 1);
            Clear(w, nu, ji, foe);
            Put(ji, 0, 0, North); Put(foe, 0, -9, South); Put(nu, 0, 18, North);
            Turn(w, true, nu);
            w.OrderAttack(foe, ji); w.OrderAttack(ji, foe);
            Run(w, 6);
            double x = nu.Cx, z = nu.Cz;
            Run(w, 15);
            Assert.That(ji.Live && foe.Live);
            Assert.That(M.Hyp(nu.Cx - x, nu.Cz - z), Is.LessThan(2), "前面有自己人頂著，不用跑");
        }

        [Test]
        public void They_run_behind_friends_when_horsemen_come()
        {
            Battle w = Quiet(5);
            Unit nu = Of(w, "nu"), ji = Of(w, "ji"), qi = Of(w, "qi", 1);
            Clear(w, nu, ji, qi);
            Put(nu, 0, 0, North); Put(ji, 13, 2, North); Put(qi, 0, -90, South);
            Turn(w, true, nu);
            w.OrderAttack(qi, nu);
            bool behind = false;
            Run(w, 14, () => behind |= ji.Dist(qi) < nu.Dist(qi) - 4 && nu.Dist(ji) < 22);
            Assert.That(behind, "躲到長戟後面");
        }

        [Test]
        public void With_no_one_to_hide_behind_they_face_horsemen_and_shoot()
        {
            Battle w = Attacked("qi", 75, true, out Unit nu, out Unit qi);
            Run(w, 4);
            Assert.That(M.Hyp(nu.Cx, nu.Cz - 40), Is.LessThan(2), "跑不過馬，背對著跑更糟");
            Assert.That(nu.Kiting, Is.False);
        }

        [Test]
        public void Too_far_from_friends_they_do_not_turn_their_backs_on_horsemen()
        {
            Battle w = Quiet(5);
            Unit nu = Of(w, "nu"), ji = Of(w, "ji"), qi = Of(w, "qi", 1);
            Clear(w, nu, ji, qi);
            Put(nu, 0, 0, North); Put(ji, 45, 20, North); Put(qi, 0, -70, South);
            Turn(w, true, nu);
            w.OrderAttack(qi, nu);
            Run(w, 4);
            Assert.That(nu.Kiting, Is.False);
        }

        [Test]
        public void Near_the_edge_they_slip_along_it_instead_of_being_pinned([Values(20, 45)] double room)
        {
            Battle w = Attacked("dao", 60, true, out Unit nu, out Unit foe);
            Bounds2 b = w.Sc.Bounds;
            Put(nu, b.X1 - room, 40, Math.PI); Put(foe, b.X1 - room - 60, 40, 0);
            double most = -99, near = 99;
            int busy = 0;
            Run(w, 60, () => { most = Math.Max(most, b.Outside(nu.X, nu.Z)); near = Math.Min(near, nu.Dist(foe)); busy = Math.Max(busy, nu.Busy); });
            TestContext.Out.WriteLine($"離邊 {room} 最外 {most:0} 最近 {near:0} 纏住 {busy} 剩 {nu.Men.Count}");
            Assert.That(most, Is.LessThan(-3), "不出界");
            Assert.That(busy, Is.LessThan(5), "沒有被追到");
        }

        /* ---- 命令優先 ---- */

        [Test]
        public void An_order_to_move_comes_first()
        {
            Battle w = Attacked("ji", 60, true, out Unit nu, out _);
            Orders.Move(w, new List<Unit> { nu }, -60, 30, false);
            Run(w, 10);
            Assert.That(nu.Kiting, Is.False);
            Assert.That(nu.Goal.Value.X, Is.EqualTo(-60).Within(.1));
        }

        /// <summary>埋伏的弩兵不能因為魏軍走近就自己跑出來。</summary>
        [Test]
        public void An_ambush_is_not_given_away()
        {
            var w = new Battle(Army.Maling(), new Dice(3).Next);
            Unit nu = w.Units.First(u => u.Side == 0 && u.T.Archer);
            Turn(w, true, nu);
            double x = nu.Cx, z = nu.Cz;
            while (!w.Sprung && w.T < 60) { w.Step(); w.Events.Clear(); }
            Assert.That(w.T, Is.GreaterThan(20));
            Assert.That(M.Hyp(nu.Cx - x, nu.Cz - z), Is.LessThan(1));
        }

        [Test]
        public void Turning_it_off_stops_the_retreat()
        {
            Battle w = Attacked("ji", 45, true, out Unit nu, out _);
            for (int i = 0; i < 30 * 60 && !nu.Kiting; i++) w.Step();
            Assert.That(nu.Kiting, Is.True);
            Assert.That(Officers.Say(nu).Value.Short, Is.EqualTo("避敵"));
            Turn(w, false, nu);
            Assert.That(nu.Goal, Is.Null);
            Assert.That(nu.Kiting, Is.False);
        }

        [Test]
        public void Out_of_arrows_they_still_keep_away_but_obey_an_order_to_attack()
        {
            Battle w = Attacked("ji", 60, true, out Unit nu, out Unit foe);
            nu.Ammo = 0;
            w.Appoint(0, new Officers(w, 0));
            Run(w, 25);
            Assert.That(nu.Busy, Is.LessThan(3));
            Assert.That(nu.Cz, Is.GreaterThan(50), "箭射完也會退，部隊長也不會自己衝上去");
            Orders.Attack(w, new List<Unit> { nu }, foe);
            Run(w, 25);
            Assert.That(nu.Busy, Is.GreaterThan(3), "叫他們上就上");
        }

        [Test]
        public void The_enemy_general_sends_empty_horse_archers_in_as_before()
        {
            var w = new Battle(Army.Field("wei", "zhao", "plain", 1800, Picks, new Dictionary<string, int> { ["qishe"] = 2, ["ji"] = 3 }), new Dice(3).Next);
            Unit q = Of(w, "qishe", 1);
            foreach (Unit u in w.Units.Where(u => u.Type == "qishe")) u.Ammo = 0;
            for (int i = 0; i < 30 * 150 && q.Evade; i++) { w.Step(); w.Events.Clear(); }
            Assert.That(q.Evade, Is.False);
        }
    }
}
