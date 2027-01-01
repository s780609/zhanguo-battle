using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Core;

namespace Zhanguo.Tests
{
    /// <summary>主將的能力圈，和將軍隊潰逃對全軍的影響。</summary>
    public class LeaderTests
    {
        private static Unit Leader(Battle w, int side = 0) => w.Units.First(u => u.Side == side && u.General != null);

        /// <summary>拿掉一部分人，士氣才會低於上限，看得出加減。</summary>
        private static void Thin(Battle w, Unit u, int left) { while (u.Men.Count > left) { Man m = u.Men.Last(q => !q.Lead); u.Men.Remove(m); w.Men.Remove(m); } }

        private static (Battle W, Unit Head, Unit Near, Unit Far) Ready()
        {
            Battle w = Drill.Quiet();
            Unit head = Leader(w), near = Drill.Of(w, "ji"), far = Drill.Of(w, "dao");
            Drill.Clear(w);
            Drill.Put(head, 0, 60, -Math.PI / 2);
            Drill.Put(near, 0, 60 - Pace.Aura * .6, -Math.PI / 2);
            Drill.Put(far, 0, 60 - Pace.Aura * 1.6, -Math.PI / 2);
            Thin(w, near, 40); Thin(w, far, 40);
            return (w, head, near, far);
        }

        [Test]
        public void Units_inside_the_circle_have_better_morale()
        {
            var (w, head, near, far) = Ready();
            w.Step();
            Assert.That(near.Inspired); Assert.That(far.Inspired, Is.False);
            Assert.That(near.Morale - far.Morale, Is.EqualTo(Pace.Inspire).Within(.5));
            Assert.That(head.Inspired, Is.False, "將軍隊自己已經有 Guard");
            Assert.That(w.Units.Where(u => u.Side == 1 && u.General == null).All(u => u.Dist(head) > Pace.Aura || !u.Inspired), "不幫敵人");
        }

        [Test]
        public void The_circle_follows_the_leader_and_ends_with_him()
        {
            var (w, head, near, _) = Ready();
            Drill.Put(head, 0, 60 + Pace.Aura, -Math.PI / 2);
            w.Step();
            Assert.That(near.Inspired, Is.False, "走遠了");
            Drill.Put(head, 0, 60, -Math.PI / 2);
            w.Step();
            Assert.That(near.Inspired);
            Man lead = head.Men.First(m => m.Lead);
            head.Men.Remove(lead); w.Men.Remove(lead);
            w.Step();
            Assert.That(near.Inspired, Is.False, "主將陣亡");
        }

        [Test]
        public void The_whole_army_loses_heart_while_the_leaders_unit_is_routed()
        {
            var (w, head, _, far) = Ready();
            Drill.Put(far, 0, -100, -Math.PI / 2);      // 離得很遠也會受影響
            w.Step();
            double before = far.Morale, foe = Leader(w, 1).Morale;
            head.Rout = true;
            w.Step();
            Assert.That(before - far.Morale, Is.EqualTo(Pace.Forsaken).Within(.5));
            Assert.That(Leader(w, 1).Morale, Is.EqualTo(foe).Within(.5));
            head.Rout = false;      // 重整回來就恢復
            w.Step();
            Assert.That(far.Morale, Is.EqualTo(before).Within(.5));
        }

        /// <summary>主將陣亡、將軍隊跟著潰，也不能讓還完整的隊伍當場一起跑。</summary>
        [Test]
        public void Losing_the_leader_does_not_break_fresh_units_at_once()
        {
            var (w, head, near, far) = Ready();
            foreach (Man m in head.Men.ToList()) m.Hp = 0;
            head.Rout = true;
            foreach (Unit u in w.Units.Where(u => u.Side == 0)) u.Stress += 40;
            Drill.Run(w, 12);
            Assert.That(near.N0, Is.EqualTo(80));
            Assert.That(near.Rout || far.Rout, Is.False, "折損一半的隊伍還撐得住");
        }

        /// <summary>同一場仗，只換主將的能力或開戰時的狀況。</summary>
        private static Battle With(Action<Squad> change)
        {
            Scenario sc = Army.Field("wei", "qin", "plain");
            foreach (Squad s in sc.Armies[0].Units) change(s);
            return new Battle(sc, new Random(3).NextDouble);
        }

        /// <summary>統：能力圈更大、加得更多；50 和沒有設定一樣。</summary>
        [Test]
        public void Command_widens_the_circle_and_lifts_morale_more()
        {
            (double Gain, bool Edge) Try(int command)
            {
                Battle w = With(s => s.Command = command);
                Unit head = Leader(w), near = Drill.Of(w, "ji"), rim = Drill.Of(w, "dao"), far = Drill.Of(w, "dun");
                Drill.Clear(w);
                Drill.Put(head, 0, 60, -Math.PI / 2);
                Drill.Put(near, 0, 60 - Pace.Aura * .5, -Math.PI / 2);
                Drill.Put(rim, 0, 60 - Pace.Aura * 1.1, -Math.PI / 2);
                Drill.Put(far, 0, 60 - Pace.Aura * 2.5, -Math.PI / 2);
                Thin(w, near, 40); Thin(w, far, 40);
                w.Step();
                Assert.That(near.Inspired);
                return (near.Morale - far.Morale, rim.Inspired);
            }
            (double low, bool lowRim) = Try(30); (double mid, bool midRim) = Try(50); (double high, bool highRim) = Try(90);
            Assert.That(mid, Is.EqualTo(Pace.Inspire).Within(.5));
            Assert.That(low, Is.LessThan(mid - 1)); Assert.That(high, Is.GreaterThan(mid + 3));
            Assert.That((lowRim, midRim, highRim), Is.EqualTo((false, false, true)));
        }

        /// <summary>勇：親衛更能打，主將更難殺。</summary>
        [Test]
        public void Valor_makes_the_guard_and_the_leader_tougher()
        {
            (UnitType T, double Hp) Try(int valor) { Unit u = Leader(With(s => s.Valor = valor)); return (u.T, u.Men.First(m => m.Lead).Hp); }
            (UnitType low, double lowHp) = Try(30); (UnitType mid, double midHp) = Try(50); (UnitType high, double highHp) = Try(90);
            Assert.That(mid, Is.SameAs(Units.Guard)); Assert.That(midHp, Is.EqualTo(420));
            Assert.That(new[] { low.Atk, low.Def, lowHp }, Is.All.Positive);
            Assert.That(low.Atk < mid.Atk && mid.Atk < high.Atk && low.Def < mid.Def && mid.Def < high.Def && lowHp < midHp && midHp < highHp);
            Assert.That(With(s => s.Valor = 90).Units.Where(u => u.Side == 0 && u.General == null).All(u => u.T == Units.Types[u.Type]), "只有將軍隊");
        }

        /// <summary>將軍隊開關特色（輪衝）之後，勇的加成還在。</summary>
        [Test]
        public void Valor_survives_switching_the_option()
        {
            Battle w = With(s => s.Valor = 90);
            Unit head = Leader(w);
            double atk = head.T.Atk;
            for (int i = 0; i < 2; i++) { Abilities.Press(w, new List<Unit> { head }, Abilities.Wheel); Assert.That(head.T.Atk, Is.EqualTo(atk)); }
        }

        /// <summary>斷糧的軍隊，開戰士氣就低，而且打不回來。</summary>
        [Test]
        public void A_hungry_army_fights_with_lower_morale_all_the_way()
        {
            Battle fed = With(s => { }), hungry = With(s => s.Spirit = 20);
            for (int i = 0; i < 2; i++)
            {
                Unit a = Drill.Of(fed, "ji"), b = Drill.Of(hungry, "ji");
                Assert.That(a.Morale - b.Morale, Is.EqualTo(20 * Pace.Hunger).Within(1), i == 0 ? "一開始" : "十秒後");
                Thin(fed, a, 50); Thin(hungry, b, 50);      // 有折損才低於上限，看得出能力圈和開戰時的狀況各算各的
                Drill.Run(fed, 10); Drill.Run(hungry, 10);
            }
            Assert.That(hungry.Units.Where(u => u.Side == 1).All(u => u.Morale > 90), "不影響對方");
        }

        /// <summary>連夜趕路的軍隊，開戰時就累，休息了會恢復。</summary>
        [Test]
        public void A_marched_army_starts_tired_and_recovers()
        {
            Battle w = With(s => s.Tired = .5);
            Unit u = Drill.Of(w, "ji");
            Assert.That(u.Tired, Is.EqualTo(.5));
            Drill.Run(w, 10);
            Assert.That(u.Tired, Is.LessThan(.5));
        }
    }
}
