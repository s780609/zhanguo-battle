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
    }
}
