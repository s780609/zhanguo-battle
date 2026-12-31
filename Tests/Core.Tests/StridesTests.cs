using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Art;
using Zhanguo.Core;

namespace Zhanguo.Tests
{
    /// <summary>步兵跑步：不是走路放快，要有蹬地、收小腿、抬膝和騰空。</summary>
    public class StridesTests
    {
        private static IEnumerable<double> Turn(int n = 1000) => Enumerable.Range(0, n).Select(i => i * Math.PI * 2 / n);

        [Test]
        public void Running_feet_do_not_slide_on_the_ground([Values("ji", "dao", "jiji")] string type, [Values(true, false)] bool left)
        {
            UnitType t = Units.Types[type];
            double speed = t.Speed * Pace.Run, beat = Pace.Beat(speed, t), dt = .001;
            int down = 0;
            for (double s = 0; s < 3; s += dt)
            {
                Strides.Leg a = Strides.Step(left, s * speed * beat), b = Strides.Step(left, (s + dt) * speed * beat);
                if (!a.Down || !b.Down) continue;
                down++;
                Assert.That(Math.Abs((b.Ankle.X - a.Ankle.X) * 1.12 / dt + speed), Is.LessThan(speed * .06));
            }
            Assert.That(down, Is.GreaterThan(100));
        }

        /// <summary>走路永遠有一隻腳著地，跑步兩腳從不同時著地，而且有三成以上的時間整個人騰空。</summary>
        [Test]
        public void A_runner_is_airborne_between_steps()
        {
            List<int> n = Turn().Select(ph => (Strides.Step(true, ph).Down ? 1 : 0) + (Strides.Step(false, ph).Down ? 1 : 0)).ToList();
            Assert.That(n.Max(), Is.EqualTo(1), "跑步不會兩腳同時踩地");
            Assert.That(n.Count(q => q == 0) / 1000.0, Is.InRange(.3, .5));
            double flying = Turn().Where((ph, i) => n[i] == 0).Average(Strides.Rise), standing = Turn().Where((ph, i) => n[i] == 1).Average(Strides.Rise);
            Assert.That(flying - standing, Is.GreaterThan(.03), "騰空時身體比踩地時高");
        }

        [Test]
        public void The_heel_kicks_up_behind_and_then_the_knee_drives_forward()
        {
            List<(double At, Strides.Leg Leg)> swing = Turn().Select(ph => (ph, Strides.Step(true, ph))).Where(q => !q.Item2.Down).ToList();
            var kick = swing.OrderByDescending(q => q.Leg.Bend).First();
            Assert.That(kick.Leg.Bend, Is.InRange(1.7, 2.3), "小腿往後收到大腿後面");
            Assert.That(kick.Leg.Ankle.X, Is.LessThan(-.1), "收小腿時腳在身體後面");
            Assert.That(kick.Leg.Ankle.Y, Is.GreaterThan(.45), "腳跟抬到膝蓋的高度");
            var drive = swing.OrderByDescending(q => q.Leg.Upper).First();
            Assert.That(drive.Leg.Upper, Is.InRange(.75, 1.15), "大腿往前抬");
            Assert.That(drive.Leg.Bend, Is.GreaterThan(.9), "抬膝時小腿還是彎的");
            Assert.That(Turn().Min(ph => Strides.Step(true, ph).Upper), Is.LessThan(-.3), "後腳往後蹬");
        }

        [Test]
        public void Legs_are_never_stretched_and_feet_never_sink()
        {
            foreach (bool left in new[] { true, false })
                foreach (double ph in Turn())
                {
                    Strides.Leg l = Strides.Step(left, ph);
                    Assert.That(l.Gap, Is.LessThan(.012), $"{ph:0.00} 腿被拉長");
                    Assert.That(l.Ankle.Y, Is.GreaterThan(Strides.AnkleY - .001), $"{ph:0.00} 腳陷進地裡");
                    Assert.That(l.Bend, Is.GreaterThan(-.001), $"{ph:0.00} 膝蓋彎反了");
                    if (!l.Down) continue;
                    Assert.That(l.Ankle.Y + Strides.Ball * Math.Sin(l.Foot), Is.EqualTo(Strides.AnkleY).Within(.035), $"{ph:0.00} 前腳掌要貼地");
                }
        }

        [Test]
        public void Motion_has_no_jumps()
        {
            foreach (bool left in new[] { true, false })
            {
                Strides.Leg was = Strides.Step(left, -.01);
                foreach (double ph in Turn(629))
                {
                    Strides.Leg l = Strides.Step(left, ph);
                    Assert.That(Math.Abs(l.Upper - was.Upper), Is.LessThan(.05), $"{ph:0.00} 大腿跳了一下");
                    Assert.That(Math.Abs(l.Lower - was.Lower), Is.LessThan(.08), $"{ph:0.00} 小腿跳了一下");
                    Assert.That(Math.Abs(l.Foot - was.Foot), Is.LessThan(.14), $"{ph:0.00} 腳掌跳了一下");
                    was = l;
                }
            }
        }

        /// <summary>左手跟右腳一起往前，右手跟左腳。</summary>
        [Test]
        public void Arms_swing_against_the_legs([Values(true, false)] bool left)
        {
            double arm = Turn().Average(ph => Strides.Arm(left, ph)), same = Turn().Sum(ph => (Strides.Arm(left, ph) - arm) * Strides.Step(left, ph).Upper), other = Turn().Sum(ph => (Strides.Arm(left, ph) - arm) * Strides.Step(!left, ph).Upper);
            Assert.That(same, Is.LessThan(-50));
            Assert.That(other, Is.GreaterThan(50));
            Assert.That(Turn().Max(ph => Strides.Arm(left, ph)) - Turn().Min(ph => Strides.Arm(left, ph)), Is.GreaterThan(1));
        }

        /// <summary>旗杆是另外畫的，靠 Figure.Point 跟著旗手：跑起來要一起前傾、起伏，走路時是直的。</summary>
        [Test]
        public void Things_carried_lean_with_the_runner()
        {
            Battle w = Drill.Quiet(3, new Dictionary<string, int> { ["ji"] = 1 });
            Man m = Drill.Of(w, "ji").Men[0];
            var f = new Figure(m);
            m.A = 0;
            double Ahead(double v)
            {
                m.V = v;
                f.Update(1, .03, 0);
                return f.Point(new V3(0, 1.6, 0)).X - f.Point(new V3(0, .9, 0)).X;
            }
            Assert.That(Ahead(m.U.T.Speed * Pace.Walk), Is.Zero.Within(.01));
            Assert.That(Ahead(m.U.T.Speed * Pace.Run), Is.InRange(.12, .25));
            V3 b = Strides.Body(new V3(.31, 1.2, .05), 1);
            Assert.That(b.Y - 1.2, Is.InRange(-.2, .02));
        }

        /// <summary>潰逃的人比全力跑慢，但也是在跑，不是在走；走路就是走路。</summary>
        [Test]
        public void Fleeing_men_run_and_marching_men_walk()
        {
            double v = Units.Types["ji"].Speed;
            Assert.That(Strides.Running(Pace.Gait(v * Pace.Run, v)), Is.EqualTo(1));
            Assert.That(Strides.Running(Pace.Gait(v * .62, v)), Is.EqualTo(1).Within(.05));
            Assert.That(Strides.Running(Pace.Gait(v * Pace.Walk, v)), Is.Zero);
        }
    }
}
