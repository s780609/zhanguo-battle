using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Art;
using Zhanguo.Core;

namespace Zhanguo.Tests
{
    /// <summary>打擊感：衝鋒撞倒人、挨打會晃、擋下會舉盾，和各種聲音該多大。</summary>
    [TestFixture, Parallelizable(ParallelScope.All)]
    public class ImpactTests
    {
        private static Battle Ride(string riders, string foot, out Unit horse, out Unit men, int seed = 3)
        {
            Battle w = Drill.Quiet(seed);
            horse = Drill.Of(w, riders); men = Drill.Of(w, foot, 1);
            Drill.Face(w, horse, men, 50);
            w.OrderAttack(horse, men, true);
            return w;
        }

        [Test]
        public void A_charge_throws_men_to_the_ground([Values("qi", "che")] string riders)
        {
            Battle w = Ride(riders, "dao", out Unit horse, out Unit men);
            var where = men.Men.ToDictionary(m => m, m => 0.0);
            var fell = new Dictionary<Man, (double X, double Z, double T)>();
            var slid = new List<double>();
            bool struck = false;
            Drill.Run(w, 14, () =>
            {
                foreach (Man m in where.Keys)
                {
                    if (m.Hp <= 0) continue;
                    if (m.Down > 0 && !fell.ContainsKey(m)) fell[m] = (m.Px, m.Pz, w.T);
                    if (m.Down > 0 && m.Swing > .95) struck = true;
                    if (m.Down <= 0 && fell.TryGetValue(m, out var f) && f.T > 0) { slid.Add(M.Hyp(m.X - f.X, m.Z - f.Z)); fell[m] = (0, 0, -1); }
                }
            });
            Assert.That(fell.Count, Is.InRange(20, where.Count * .95), "撞倒一大片，但不是整隊");
            Assert.That(struck, Is.False, "躺著不能出手");
            Assert.That(slid, Is.Not.Empty, "之後會站起來");
            Assert.That(slid.Average(), Is.InRange(.4, 4), "往後飛一小段");
        }

        [Test]
        public void Spears_in_front_stop_most_of_it()
        {
            int Fallen(string foot)
            {
                var seen = new HashSet<Man>();
                for (int seed = 1; seed <= 3; seed++)
                {
                    Battle w = Ride("qi", foot, out _, out Unit men, seed);
                    Drill.Run(w, 9, () => { foreach (Man m in men.Men) if (m.Down > 0) seen.Add(m); });
                }
                return seen.Count;
            }
            Assert.That(Fallen("ji"), Is.LessThan(Fallen("dao") * .5));
        }

        [Test]
        public void Blows_rock_the_body_and_misses_are_parried()
        {
            Battle w = Drill.Quiet();
            Unit a = Drill.Of(w, "dao"), b = Drill.Of(w, "dun", 1);
            Drill.Face(w, a, b, 16);
            w.OrderAttack(a, b);
            bool flinch = false, guard = false;
            int parried = 0, death = 0;
            while (w.T < 25)
            {
                w.Step();
                parried += w.Events.Count(e => e.Kind == EventKind.Parry);
                death += w.Events.Count(e => e.Kind == EventKind.Death);
                w.Events.Clear();
                foreach (Man m in a.Men.Concat(b.Men))
                {
                    Assert.That(m.Flinch, Is.InRange(0, 1)); Assert.That(m.Guard, Is.InRange(0, 1));
                    flinch |= m.Flinch > .8; guard |= m.Guard > .8;
                }
            }
            Assert.That(flinch, "挨打要晃");
            Assert.That(guard, "擋下要舉盾");
            Assert.That(parried, Is.GreaterThan(10));
            Assert.That(death, Is.EqualTo(w.Kills[0] + w.Kills[1]));
        }

        private static Figure Pose(Man m, double seconds, double now = 0)
        {
            var f = new Figure(m);
            for (double t = 0; t < seconds; t += .02) f.Update(1, .02, now + t);
            return f;
        }

        [Test]
        public void The_figure_leans_lies_and_gets_up()
        {
            Man m = Drill.Quiet().Units[0].Men[0];
            float up = Pose(m, .1).Yy;
            m.Flinch = 1;
            Assert.That(Pose(m, .1).Yy, Is.LessThan(up * .99f).And.GreaterThan(up * .8f), "晃一下，不會倒");
            m.Flinch = 0; m.Down = 1; m.PushX = -Math.Cos(m.A); m.PushZ = -Math.Sin(m.A);
            Figure f = Pose(m, .6);
            Assert.That(Math.Abs(f.Yy), Is.LessThan(up * .3f), "躺在地上");
            Assert.That(f.Yx * Math.Cos(m.A) - f.Yz * Math.Sin(m.A), Is.LessThan(0), "正面挨撞往後倒");
            m.Down = 0;
            for (int i = 0; i < 60; i++) f.Update(1, .02, 1);
            Assert.That(f.Yy, Is.EqualTo(up).Within(.01));
            Assert.That(f.Settled, Is.False);
            m.Guard = 1;
            Assert.That(Pose(m, .5).Ready, Is.GreaterThan(1.2f), "擋下時把盾舉高");
        }

        /// <summary>騎兵出手時馬會揚起前蹄：後蹄留在地上，揚完落回來。戰車的馬套著軛，不會。</summary>
        [Test]
        public void Horses_rear_when_the_rider_strikes()
        {
            Battle w = Drill.Quiet();
            double Highest(string type, bool strike)
            {
                double top = 0;
                foreach (Man m in Drill.Of(w, type).Men.Take(12))
                {
                    var f = new Figure(m);
                    f.Update(1, .02, 1);
                    double ground = f.Point(new V3(-.75, 0, 0)).Y;
                    m.Swing = strike ? 1 : 0;
                    for (int i = 0; i < 75; i++)
                    {
                        f.Update(1, .02, 1);
                        m.Swing = Math.Max(0, m.Swing - .06);
                        top = Math.Max(top, f.Point(new V3(.75, 0, 0)).Y - ground);
                        Assert.That(f.Point(new V3(-.75, 0, 0)).Y, Is.EqualTo(ground).Within(.03), "後蹄");
                    }
                    Assert.That(f.Xy, Is.EqualTo(0).Within(.01), "落回來");
                }
                return top;
            }
            Assert.That(Highest("qi", true), Is.InRange(.3, .9));
            Assert.That(Highest("qi", false), Is.LessThan(.05));
            Assert.That(Highest("che", true), Is.LessThan(.05));
        }

        /// <summary>後排搆不到敵人的馬也不是木頭：前面打起來時會躁動，偶爾小小揚一下。</summary>
        [Test]
        public void Horses_waiting_behind_the_fight_are_restless()
        {
            Battle w = Drill.Quiet();
            Unit u = Drill.Of(w, "qi");
            int Moved()
            {
                int n = 0;
                foreach (Man m in u.Men)
                {
                    var f = new Figure(m);
                    bool up = false;
                    for (int i = 0; i < 400; i++) { f.Update(1, .02, 1 + i * .02); up |= f.Xy > .04; Assert.That(f.Xy, Is.LessThan(.25)); }
                    if (up) n++;
                }
                return n;
            }
            Assert.That(Moved(), Is.EqualTo(0), "沒接戰就安靜站著");
            u.Touch = 5;
            Assert.That(Moved(), Is.InRange(u.Men.Count / 3, u.Men.Count - 1), "八秒內有一些會動，不是全部一起");
        }

        [Test]
        public void Noise_follows_the_fighting_and_the_distance()
        {
            Battle w = Drill.Quiet();
            Drill.Run(w, 2);
            Hearing near = Hearing.At(w, 0, 0, 40);
            Assert.That(near.Melee + near.Hooves + near.March + near.Voices, Is.LessThan(.05), "都站著就安靜");
            Unit horse = Drill.Of(w, "qi"), men = Drill.Of(w, "dao", 1);
            Drill.Face(w, horse, men, 60);
            w.OrderAttack(horse, men, true);
            Drill.Run(w, 2.5);
            near = Hearing.At(w, horse.Cx, horse.Cz, 30);
            Hearing far = Hearing.At(w, horse.Cx + 100, horse.Cz, 200);
            Assert.That(near.Hooves, Is.GreaterThan(.25).And.LessThanOrEqualTo(1));
            Assert.That(far.Hooves, Is.LessThan(near.Hooves * .5));
            Drill.Run(w, 7);
            Assert.That(Hearing.At(w, horse.Cx, horse.Cz, 30).Melee, Is.GreaterThan(.1));
        }
    }
}
