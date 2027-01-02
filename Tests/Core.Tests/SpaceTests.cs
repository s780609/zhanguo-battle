using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Core;
using static Zhanguo.Tests.Drill;

namespace Zhanguo.Tests
{
    /// <summary>隊和隊之間：不踩進友軍、繞側面、分派對手、落點讓開、被夾擊會動搖。</summary>
    [TestFixture, Parallelizable(ParallelScope.All)]
    public class SpaceTests
    {
        private const double North = -Math.PI / 2, South = Math.PI / 2;
        private static readonly Dictionary<string, int> Many = new Dictionary<string, int> { ["ji"] = 3, ["dao"] = 3, ["dun"] = 1, ["nu"] = 1 };

        private static List<Unit> Foot(Battle w, int side) => w.Units.Where(u => u.Side == side && u.General == null && !u.T.Cav && !u.T.Archer).ToList();

        private static double From(Unit u, Unit foe) => Math.Abs(M.AngDiff(M.Atan2(u.Cz - foe.Cz, u.Cx - foe.Cx) - foe.A));

        private sealed class Scribe : ICommander
        {
            public int Side; public List<int> Log;
            public void Step() => Log.Add(Side);
        }

        /// <summary>後動的人看得到對方已經走到哪、後想的主將看得到對方剛下的令，都佔便宜，所以兩邊要輪流先動。</summary>
        [Test]
        public void The_two_sides_take_turns_going_first()
        {
            Dictionary<string, int> p = Army.AutoPicks("qin", 700);
            var w = new Battle(Army.Field("qin", "qin", "plain", 700, p, p), new Random(1).NextDouble);
            var log = new List<int>();
            w.Appoint(0, new Scribe { Side = 0, Log = log }); w.Appoint(1, new Scribe { Side = 1, Log = log });
            var first = new List<Unit>();
            for (int i = 0; i < 120; i++) { w.Step(); first.Add(w.Turns().First()); }
            Assert.That(log, Is.EqualTo(new[] { 0, 1, 1, 0, 0, 1, 1, 0 }).Or.EqualTo(new[] { 1, 0, 0, 1, 1, 0, 0, 1 }));
            for (int i = 1; i < first.Count; i++) Assert.That(first[i].Side, Is.Not.EqualTo(first[i - 1].Side));
        }

        /// <summary>三隊打落單的一隊：不會疊成一團，而且有人去打側面。</summary>
        [Test]
        public void Three_units_surround_a_lone_enemy_instead_of_piling_up([Values(3, 5, 8)] int seed)
        {
            Battle w = Quiet(seed, Many, Many, land: Open);
            Unit f = Foot(w, 1)[0];
            List<Unit> us = Foot(w, 0).Take(3).ToList();
            Clear(w, us.Append(f).ToArray());
            Put(f, 0, -10, South);
            for (int i = 0; i < 3; i++) Put(us[i], (i - 1) * 17, 30, North);
            Orders.Attack(w, us, f);
            double worst = 0;
            int sides = 0, held = 0;
            Run(w, 100, () =>
            {
                if (w.Tick % 30 != 0 || !f.Live) return;
                worst = Math.Max(worst, Tangled(us)); sides = Math.Max(sides, us.Count(u => u.Busy > 3 && From(u, f) > .8));
                if (f.Sides > 0) held++;
            });
            Assert.That(worst, Is.LessThan(.3), "最亂的一刻");
            Assert.That(sides, Is.GreaterThanOrEqualTo(1), "有人在側面打");
            Assert.That(held, Is.GreaterThan(12), "包圍維持得住，不是碰一下就散");
            Assert.That(f.Rout || f.Men.Count < f.N0 * .55, "三打一要看得到結果");
        }

        /// <summary>敵人左右都有隊伍，繞不過去：後到的停在後面等，前面的走了就補上。</summary>
        [Test]
        public void Late_comers_wait_behind_when_there_is_no_way_round()
        {
            Battle w = Quiet(4, Many, Many);
            List<Unit> foes = Foot(w, 1).Take(3).ToList(), us = Foot(w, 0).Take(2).ToList();
            Clear(w, foes.Concat(us).ToArray());
            for (int i = 0; i < 3; i++) Put(foes[i], (i - 1) * 16, -6, South);
            Put(us[0], 0, 5, North); Put(us[1], 0, 26, North);
            foreach (Unit u in us) w.OrderAttack(u, foes[1]);
            Run(w, 25);
            Assert.That(Tangled(us), Is.LessThan(.05));
            Assert.That(us[1].Queued, Is.True);
            Assert.That(us[1].Busy, Is.LessThan(4));
            Run(w, 20);
            Assert.That(us[1].Tired, Is.LessThan(.1), "站在後面等是在休息，不是在衝刺");
            Orders.Move(w, new List<Unit> { us[0] }, 90, 60, false);
            Run(w, 45);
            Assert.That(us[1].Busy, Is.GreaterThan(5), "補上去打");
        }

        /// <summary>自己作主的隊伍排在後面打不到時，旁邊有別的敵隊好打就換過去，不要一直乾等。</summary>
        [Test]
        public void An_officer_stuck_behind_friends_picks_another_enemy([Values(4, 7, 9)] int seed)
        {
            Battle w = Quiet(seed, Many, Many, land: Open);
            List<Unit> foes = Foot(w, 1).Take(3).ToList(), us = Foot(w, 0).Take(3).ToList();
            Clear(w, foes.Concat(us).ToArray());
            for (int i = 0; i < 3; i++) Put(foes[i], (i - 1) * 16, -6, South);
            Put(us[0], 0, 5, North); Put(us[1], 0, 26, North); Put(us[2], 16, 5, North);
            for (int i = 0; i < 3; i++) w.OrderAttack(us[i], foes[i == 2 ? 2 : 1]);
            us[1].Own = true;
            w.Appoint(0, new Officers(w, 0));
            bool other = false;
            int turns = 0;
            Unit last = us[1].Foe;
            Run(w, 45, () =>
            {
                other |= us[1].Busy > 3 && us[1].Foe == foes[2];
                if (us[1].Foe != last) { last = us[1].Foe; turns++; }
            });
            Assert.That(other, Is.True, "繞去打右邊那一隊");
            Assert.That(turns, Is.LessThan(5), "不會一直換來換去");
        }

        [Test]
        public void Units_resting_on_top_of_each_other_step_apart()
        {
            Battle w = Quiet(4, Many, Many);
            List<Unit> us = Foot(w, 0).Take(3).ToList();
            Clear(w, us.ToArray());
            for (int i = 0; i < 3; i++) Put(us[i], i * 2, 30 + i, North);
            Assert.That(Tangled(us), Is.GreaterThan(.5));
            Run(w, 40);
            Assert.That(Tangled(us), Is.LessThan(.03));
            double x = us[0].Cx, z = us[0].Cz;
            Run(w, 5);
            Assert.That(M.Hyp(us[0].Cx - x, us[0].Cz - z), Is.LessThan(.3), "讓開了就停，不會一直漂");
        }

        /// <summary>落點兩兩不重疊，隊心也在界內。</summary>
        private static void AssertApart(Battle w, List<Unit> us, string when)
        {
            Goal At(Unit u) => u.Goal ?? new Goal(u.X, u.Z, u.A);
            for (int i = 0; i < us.Count; i++)
            {
                Assert.That(w.Sc.Bounds.Outside(At(us[i]).X, At(us[i]).Z), Is.LessThan(-3.9), $"{when}：第 {i + 1} 隊的落點出界");
                for (int j = 0; j < i; j++)
                    Assert.That(Battle.Overlap(us[i], At(us[i]), us[j], At(us[j]), 0, out _, out _, out double deep) && deep > .4, Is.False, $"{when}：第 {j + 1} 隊和第 {i + 1} 隊疊在一起 {deep:0.0} 公尺");
            }
        }

        /// <summary>一隊一隊派到地圖角落或邊上：都要在界內，也不能疊在一起。</summary>
        [Test]
        public void Units_sent_to_the_edge_of_the_map_stay_inside_and_apart([Values(true, false)] bool corner)
        {
            Battle w = Quiet(6, Many, Many);
            List<Unit> us = Foot(w, 0).Take(5).ToList();
            Clear(w, us.ToArray());
            Bounds2 b = w.Sc.Bounds;
            for (int i = 0; i < 5; i++) Put(us[i], b.X1 - 70 + i * 16, corner ? b.Z1 - 50 : 40, 0);
            foreach (Unit u in us) Orders.Move(w, new List<Unit> { u }, b.X1 - 3, corner ? b.Z1 - 3 : 0, false);
            AssertApart(w, us, "下令");
            Run(w, 60);
            AssertApart(w, us, "到了以後");
            Assert.That(Tangled(us), Is.LessThan(.05));
        }

        /// <summary>隨機挑地點一隊一隊派過去，一半貼著邊或角：落點都不疊、不出界。只測固定幾個地點，看不出會不會疊。</summary>
        [Test]
        public void Units_sent_one_by_one_anywhere_never_share_a_spot([Values("plain", "pass", "river")] string ground)
        {
            for (int i = 0; i < 40; i++)
            {
                var r = new Random(9000 + i);
                Battle w = Quiet(i + 1, null, null, "wei", "qin", $"{ground}:{100 + i}");
                Bounds2 b = w.Sc.Bounds;
                double x = b.X0 + (b.X1 - b.X0) * r.NextDouble(), z = b.Z0 + (b.Z1 - b.Z0) * r.NextDouble();
                if (i % 2 == 1) { x = r.Next(2) == 0 ? b.X0 + 3 : b.X1 - 3; if (i % 4 == 1) z = r.Next(2) == 0 ? b.Z0 + 3 : b.Z1 - 3; }
                List<Unit> us = w.Units.Where(u => u.Side == 0).OrderBy(_ => r.Next()).Take(4 + r.Next(5)).ToList();
                Clear(w, us.ToArray());
                foreach (Unit u in us) Orders.Move(w, new List<Unit> { u }, x, z, false);
                AssertApart(w, us, $"{ground}:{100 + i} 點 ({x:0},{z:0})");
            }
        }

        /// <summary>前面幾隊把位置排滿，後來的不能在兩隊之間推來推去，最後落在別人身上。</summary>
        [Test]
        public void A_fifth_unit_finds_a_free_spot_instead_of_bouncing([Values("pass:2", "pass:7", "plain")] string map)
        {
            var mix = new Dictionary<string, int> { ["ji"] = 3, ["dao"] = 2, ["dun"] = 1, ["nu"] = 1, ["qi"] = 1, ["che"] = 1 };
            Battle w = Quiet(6, mix, mix, "wei", "qin", map);
            List<Unit> us = Foot(w, 0).Take(5).ToList();
            foreach (Unit u in us) Orders.Move(w, new List<Unit> { u }, 60, 0, false);
            AssertApart(w, us, map);
            foreach (Unit u in us) Assert.That(M.Hyp(u.Goal.Value.X - 60, u.Goal.Value.Z), Is.LessThan(45), "也不能跑太遠");
        }

        [Test]
        public void Units_resting_on_top_of_each_other_in_a_corner_spread_inwards()
        {
            Battle w = Quiet(6, Many, Many);
            List<Unit> us = Foot(w, 0).Take(4).ToList();
            Clear(w, us.ToArray());
            Bounds2 b = w.Sc.Bounds;
            for (int i = 0; i < 4; i++) Put(us[i], b.X1 - 6 - i, b.Z1 - 6 - i, -Math.PI / 2);
            Run(w, 60);
            AssertApart(w, us, "疊在角落");
        }

        /// <summary>點在河邊的陸地上，後來的隊伍讓開時不能被推進深水。</summary>
        [Test]
        public void Units_sent_to_the_river_bank_are_not_pushed_into_deep_water([Values(101, 104, 115)] int seed)
        {
            Battle w = Quiet(6, Many, Many, "wei", "qin", $"river:{seed}");
            List<Unit> us = Foot(w, 0).Take(6).ToList();
            int tried = 0;
            for (double x = -200; x <= 200; x += 40)
            {
                double mid = w.Map.River(x);
                if (w.Map.Deep(x, mid) < .9) continue;      // 淺灘
                tried++;
                foreach (Unit u in us) Orders.Move(w, new List<Unit> { u }, x, mid + 12, false);
                AssertApart(w, us, $"x = {x}");
                foreach (Unit u in us) Assert.That(w.Map.Deep(u.Goal.Value.X, u.Goal.Value.Z), Is.LessThan(.31), $"x = {x}：{u.Name}的落點在深水");
            }
            Assert.That(tried, Is.GreaterThan(3));
        }

        /// <summary>騎兵衝過自己人旁邊不受這條規則影響：該撞的還是撞。</summary>
        [Test]
        public void Passing_through_resting_friends_is_still_allowed()
        {
            Battle w = Quiet(4, Many, Many);
            List<Unit> us = Foot(w, 0).Take(2).ToList();
            Clear(w, us.ToArray());
            Put(us[0], 0, 20, North); Put(us[1], 0, 45, North);
            w.OrderMove(us[1], 0, -10);
            Run(w, 45);
            Assert.That(M.Hyp(us[1].Cx, us[1].Cz + 10), Is.LessThan(3), "到得了");
            Assert.That(M.Hyp(us[0].Cx, us[0].Cz - 20), Is.LessThan(2), "站著的沒有被推走");
        }

        /* ---- 分派 ---- */

        private static Battle Wall(out List<Unit> us, out List<Unit> foes)
        {
            Battle w = Quiet(6, Many, Many);
            us = Foot(w, 0).Take(6).ToList(); foes = Foot(w, 1).Take(3).ToList();
            Clear(w, us.Concat(foes).ToArray());
            for (int i = 0; i < 6; i++) Put(us[i], (i - 2.5) * 16, 40, North);
            for (int i = 0; i < 3; i++) Put(foes[i], (i - 1) * 18, -10, South);
            return w;
        }

        [Test]
        public void A_big_group_shares_out_the_enemies_next_to_the_one_clicked()
        {
            Battle w = Wall(out List<Unit> us, out List<Unit> foes);
            Orders.Attack(w, us, foes[1]);
            foreach (Unit f in foes) Assert.That(us.Count(u => u.Foe == f), Is.EqualTo(2));
            Assert.That(us.Where(u => u.Foe == foes[0]).Max(u => u.Cx), Is.LessThan(us.Where(u => u.Foe == foes[2]).Min(u => u.Cx)), "左邊的打左邊，不交叉");
            Assert.That(us.All(u => !u.Own && u.Told > 0), "都算玩家的命令");
        }

        [Test]
        public void One_or_two_units_go_exactly_where_they_are_told([Values(1, 2)] int n)
        {
            Battle w = Wall(out List<Unit> us, out List<Unit> foes);
            Orders.Attack(w, us.Take(n).ToList(), foes[2]);
            Assert.That(us.Take(n).All(u => u.Foe == foes[2]));
        }

        [Test]
        public void Everyone_attacks_an_enemy_who_stands_alone()
        {
            Battle w = Wall(out List<Unit> us, out List<Unit> foes);
            Put(foes[0], -110, -130, South); Put(foes[2], -110, -130, South);
            Orders.Attack(w, us, foes[1]);
            Assert.That(us.All(u => u.Foe == foes[1]));
        }

        [Test]
        public void Shooters_and_the_general_keep_to_the_enemy_clicked()
        {
            Battle w = Wall(out List<Unit> us, out List<Unit> foes);
            Unit nu = Of(w, "nu"), lead = w.Units.First(u => u.Side == 0 && u.General != null);
            Put(nu, 0, 60, North); Put(lead, 0, 75, North);
            Orders.Attack(w, us.Append(nu).Append(lead).ToList(), foes[1]);
            Assert.That(nu.Foe, Is.SameAs(foes[1]));
            Assert.That(lead.Foe, Is.SameAs(foes[1]));
        }

        /* ---- 落點 ---- */

        [Test]
        public void Units_sent_one_by_one_to_the_same_spot_line_up()
        {
            Battle w = Quiet(6, Many, Many);
            List<Unit> us = Foot(w, 0).Take(5).ToList();
            Clear(w, us.ToArray());
            for (int i = 0; i < 5; i++) Put(us[i], (i - 2) * 16, 70, North);
            foreach (Unit u in us) Orders.Move(w, new List<Unit> { u }, 0, 20, false);
            Assert.That(us[0].Goal.Value.X, Is.EqualTo(0).Within(1e-6), "第一隊照點的位置");
            Assert.That(us.Max(u => M.Hyp(u.Goal.Value.X, u.Goal.Value.Z - 20)), Is.LessThan(45), "都在附近");
            Run(w, 60);
            Assert.That(us.All(u => u.Goal == null));
            Assert.That(Tangled(us), Is.LessThan(.03));
        }

        /* ---- 夾擊 ---- */

        private static Unit Squeeze(int attackers, bool friend, double seconds, out Battle w)
        {
            w = Quiet(9, Many, Many);
            List<Unit> us = Foot(w, 0).Take(3).ToList(), theirs = Foot(w, 1).Take(2).ToList();
            Unit f = theirs[0];
            Clear(w, us.Concat(theirs).ToArray());
            Put(f, 0, 0, South);
            Put(us[0], 0, 9, North);
            if (attackers > 1) Put(us[1], 12, 0, Math.PI); else Put(us[1], 110, 60, North);
            Put(us[2], 110, 90, North);
            if (friend) Put(theirs[1], -13, 0, South); else Put(theirs[1], -110, -60, South);
            for (int i = 0; i < Math.Min(attackers, 2); i++) w.OrderAttack(us[i], f);
            Run(w, seconds);
            return f;
        }

        [Test]
        public void Being_hit_from_two_sides_slowly_saps_morale()
        {
            Assert.That(Squeeze(1, false, 25, out _).Pinch, Is.Zero, "只有正面不算");
            Unit f = Squeeze(2, false, 25, out Battle w);
            Assert.That(f.Pinch, Is.GreaterThan(3).And.LessThanOrEqualTo(Pace.PinchBoth));
            Assert.That(f.Rout, Is.False, "不會一夾就潰");
            double before = f.Pinch;
            Assert.That(Squeeze(2, true, 25, out _).Pinch, Is.LessThan(before * .8), "旁邊有友軍，掉得慢");
            foreach (Unit u in w.Units.Where(u => u.Side == 0)) Put(u, 100, 100, North);
            foreach (Man m in f.Men) m.Foe = null;
            Run(w, 30);
            Assert.That(f.Pinch, Is.LessThan(before * .5), "解圍後會恢復");
        }

        /* ---- 部隊長的話 ---- */

        [Test]
        public void Officers_say_what_they_are_doing()
        {
            Battle w = Quiet(4, Many, Many);
            List<Unit> foes = Foot(w, 1).Take(3).ToList(), us = Foot(w, 0).Take(2).ToList();
            Clear(w, foes.Concat(us).ToArray());
            for (int i = 0; i < 3; i++) Put(foes[i], (i - 1) * 16, -6, South);
            Put(us[0], 0, 5, North); Put(us[1], 0, 26, North);
            Assert.That(Officers.Say(us[1]), Is.Null, "沒事就不說話");
            foreach (Unit u in us) w.OrderAttack(u, foes[1]);
            Run(w, 20);
            Assert.That(Officers.Say(us[1]).Value.Short, Is.EqualTo("待命"));
        }

        [Test]
        public void Officers_name_the_side_they_go_round()
        {
            Battle w = Quiet(3, Many, Many);
            Unit f = Foot(w, 1)[0];
            List<Unit> us = Foot(w, 0).Take(3).ToList();
            Clear(w, us.Append(f).ToArray());
            Put(f, 0, -10, South);
            for (int i = 0; i < 3; i++) Put(us[i], (i - 1) * 17, 30, North);
            Orders.Attack(w, us, f);
            var said = new HashSet<string>();
            string last = null;
            int turns = 0;
            Run(w, 25, () =>
            {
                string now = Officers.Say(us[2])?.Short;
                if (now != last) { last = now; turns++; }
                foreach (Unit u in us)
                {
                    string s = Officers.Say(u)?.Short;
                    if (s != null) said.Add(s);
                    if (s == "繞左") Assert.That(u.Cx, Is.LessThan(8)); else if (s == "繞右") Assert.That(u.Cx, Is.GreaterThan(-8));
                }
            });
            Assert.That(said, Does.Contain("繞左").Or.Contain("繞右"));
            Assert.That(turns, Is.LessThan(8), "話不會一直閃");
        }
    }
}
