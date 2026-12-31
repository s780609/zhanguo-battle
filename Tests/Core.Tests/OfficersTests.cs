using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Core;
using static Zhanguo.Tests.Drill;

namespace Zhanguo.Tests
{
    /// <summary>部隊長：沒有命令時自己找事做，玩家一下令就聽命令。</summary>
    public class OfficersTests
    {
        private static Battle Field(out Unit u, out Unit f, string mine, string foe, double gap, params Unit[] _)
        {
            Battle w = Quiet();
            u = Of(w, mine); f = Of(w, foe, 1);
            Face(w, u, f, gap);
            w.Appoint(0, new Officers(w, 0));
            return w;
        }

        [Test]
        public void Idle_units_take_on_an_enemy_who_comes_near([Values("dao", "qi", "dun")] string mine)
        {
            Battle w = Field(out Unit u, out Unit f, mine, "nu", 45);
            Run(w, 3);
            Assert.That(u.Foe, Is.SameAs(f));
            Run(w, 17);
            Assert.That(u.Busy, Is.GreaterThan(3), "真的打起來");
        }

        [Test]
        public void They_turn_to_face_a_threat_from_the_side([Values("ji", "dao", "qi")] string mine)
        {
            Battle w = Field(out Unit u, out Unit f, mine, "qi", 10);
            Put(u, 0, 0, -Math.PI / 2); Put(f, 75, 0, Math.PI);
            Run(w, 4);
            Assert.That(Math.Abs(M.AngDiff(u.A)), Is.LessThan(.5), "轉過去面對東邊");
        }

        [Test]
        public void Far_enemies_are_left_alone([Values("dao", "qi")] string mine)
        {
            Battle w = Field(out Unit u, out _, mine, "ji", 170);
            double x = u.Cx, z = u.Cz;
            Run(w, 15);
            Assert.That(u.Foe, Is.Null);
            Assert.That(M.Hyp(u.Cx - x, u.Cz - z), Is.LessThan(2));
        }

        [Test]
        public void They_help_a_friend_who_is_fighting()
        {
            Battle w = Quiet();
            Unit pal = Of(w, "ji"), u = Of(w, "dao"), f = Of(w, "ji", 1);
            Clear(w, pal, u, f);
            Put(pal, 0, 6, -Math.PI / 2); Put(f, 0, -6, Math.PI / 2); Put(u, 56, 20, -Math.PI / 2);
            w.OrderAttack(f, pal); w.Appoint(0, new Officers(w, 0));
            Run(w, 12);
            Assert.That(u.Foe, Is.SameAs(f));
        }

        [Test]
        public void An_order_from_the_player_always_wins()
        {
            Battle w = Field(out Unit u, out Unit f, "dao", "nu", 50);
            Run(w, 3);
            Assert.That(u.Own, Is.True);
            Orders.Move(w, new List<Unit> { u }, 60, 60, false);
            for (int i = 0; i < 30 * 60 && u.Goal != null; i++)
            {
                Assert.That(u.Foe, Is.Null, "走到之前不會自己改主意");
                w.Step();
            }
            Assert.That(M.Hyp(u.Cx - 60, u.Cz - 60), Is.LessThan(4));
        }

        /// <summary>剛照命令拉回來的隊伍先守著喘口氣，不會一到就掉頭衝回去；敵人追上來就迎戰。</summary>
        [Test]
        public void A_unit_just_pulled_back_does_not_rush_in_again([Values] bool chased)
        {
            Battle w = Field(out Unit u, out Unit f, "dao", "dun", 40);
            Orders.Move(w, new List<Unit> { u }, 0, 34, false);
            while (u.Goal != null) w.Step();
            if (chased) w.OrderAttack(f, u);
            Run(w, 5);
            Assert.That(u.Foe, chased ? Is.SameAs(f) : Is.Null);
            Run(w, 10);
            Assert.That(u.Foe, Is.SameAs(f), "歇夠了就恢復自主");
        }

        [Test]
        public void Units_told_to_hold_stay_put()
        {
            Battle w = Field(out Unit u, out _, "dao", "nu", 50);
            Orders.Hold(w, new List<Unit> { u });
            double x = u.Cx, z = u.Cz;
            Run(w, 15);
            Assert.That(u.Foe, Is.Null);
            Assert.That(M.Hyp(u.Cx - x, u.Cz - z), Is.LessThan(2));
        }

        /// <summary>追得太遠會收手，打完沒事就回到你放的位置。</summary>
        [Test]
        public void They_do_not_run_off_and_come_back_afterwards()
        {
            Battle w = Field(out Unit u, out Unit f, "dao", "nu", 50);
            double x = u.Cx, z = u.Cz, far = 0;
            Run(w, 3);
            w.OrderMove(f, 0, -140, null, 0, false, true);
            Run(w, 60, () => far = Math.Max(far, M.Hyp(u.Cx - x, u.Cz - z)));
            Assert.That(far, Is.InRange(5, 85));
            Assert.That(M.Hyp(u.Cx - x, u.Cz - z), Is.LessThan(5), "回到原位");
        }

        /// <summary>騎兵不會自己往架好的槍矛正面撞；槍兵不會離開陣地去追騎兵，轉過去架好等他們來。</summary>
        [Test]
        public void Officers_know_a_bad_match()
        {
            Battle w = Field(out Unit horse, out Unit spears, "qi", "ji", 60);
            double z = horse.Cz;
            Run(w, 10);
            Assert.That(horse.Foe, Is.Not.SameAs(spears));
            Assert.That(Math.Abs(horse.Cz - z), Is.LessThan(3));
            w = Field(out Unit ji, out Unit qi, "ji", "qi", 50);
            z = ji.Cz;
            Run(w, 10);
            Assert.That(ji.Foe, Is.Null);
            Assert.That(Math.Abs(ji.Cz - z), Is.LessThan(3));
        }

        /// <summary>主將的隊伍只自衛，不自己衝出去。</summary>
        [Test]
        public void The_general_does_not_go_looking_for_a_fight()
        {
            Battle w = Quiet();
            Unit g = w.Units.First(v => v.Side == 0 && v.General != null), f = Of(w, "nu", 1);
            Face(w, g, f, 50);
            w.Appoint(0, new Officers(w, 0));
            double z = g.Cz;
            Run(w, 10);
            Assert.That(Math.Abs(g.Cz - z), Is.LessThan(3));
        }

        /// <summary>敵人整條陣線壓過來時守著陣地，不會一隊隊衝上去送死。</summary>
        [Test]
        public void One_unit_does_not_charge_a_whole_line()
        {
            Battle w = Quiet(3, null, new Dictionary<string, int> { ["dao"] = 4, ["dun"] = 2 });
            Unit u = Of(w, "dao");
            List<Unit> line = w.Units.Where(v => v.Side == 1 && v.General == null).Take(5).ToList();
            Clear(w, line.Append(u).ToArray());
            Put(u, 0, 25, -Math.PI / 2);
            for (int i = 0; i < line.Count; i++) Put(line[i], (i - 2) * 14, -25, Math.PI / 2);
            w.Appoint(0, new Officers(w, 0));
            double z = u.Cz;
            Run(w, 10);
            Assert.That(u.Foe, Is.Null);
            Assert.That(Math.Abs(u.Cz - z), Is.LessThan(3));
        }
    }
}
