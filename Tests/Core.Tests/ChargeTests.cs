using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Art;
using Zhanguo.Core;

namespace Zhanguo.Tests
{
    /// <summary>衝鋒：騎兵和戰車衝進步兵裡，沿路把人撞飛，陣線被衝出缺口；正面架好的槍矛擋得住。</summary>
    [TestFixture, Parallelizable(ParallelScope.All)]
    public class ChargeTests
    {
        private struct Crash { public double Deep, Fallen, Through, Killed, Flung; }

        /// <summary>隔 45 公尺衝過去，看碰到之後 4 秒內的結果。Deep 是最深的四騎平均衝進去幾公尺，Through 是穿到原本最後一排後面的比例。</summary>
        private static Crash Hit(string riders, string foot, double facing = Math.PI / 2, bool run = true, string state = "wei", int seeds = 3)
        {
            var sum = new Crash();
            for (int seed = 1; seed <= seeds; seed++)
            {
                Battle w = Drill.Quiet(seed, new Dictionary<string, int> { [riders] = 2 }, a: state, land: Drill.Open);
                Unit h = Drill.Of(w, riders), f = Drill.Of(w, foot, 1);
                Drill.Face(w, h, f, 45);
                Drill.Put(f, 0, -22.5, facing);
                w.Captains[0] = w.Captains[1] = null;
                double front = f.Men.Max(m => m.Z), rear = f.Men.Min(m => m.Z), n = f.Men.Count, hn = h.Men.Count, deep = 0, through = 0, touch = -1, killed = 0;
                if (run) w.OrderAttack(h, f, true); else w.OrderMove(h, 0, -22.5);
                var fell = new HashSet<Man>();
                double flung = 0;
                List<Man> all = f.Men.ToList();
                Drill.Run(w, 14, () =>
                {
                    if (touch < 0 && h.Men.Any(m => m.Z < front + 3)) touch = w.T;
                    if (touch < 0 || w.T > touch + 4) return;
                    foreach (Man m in all) if (m.Down > 0 && fell.Add(m)) flung += m.Fly;
                    killed = n - f.Men.Count;
                    deep = Math.Max(deep, h.Men.Select(m => front - m.Z).OrderByDescending(d => d).Take(4).Average());
                    through = Math.Max(through, h.Men.Count(m => m.Z < rear) / hn);
                });
                sum.Deep += deep / seeds; sum.Fallen += fell.Count / n / seeds; sum.Through += through / seeds; sum.Flung += flung / Math.Max(1, fell.Count) / seeds; sum.Killed += killed / n / seeds;
            }
            return sum;
        }

        [TestCase("qi", "dao")] [TestCase("qi", "nu")] [TestCase("che", "dao")] [TestCase("che", "dun")]
        public void Riders_burst_through_the_line(string riders, string foot)
        {
            Crash c = Hit(riders, foot);
            TestContext.WriteLine($"深入 {c.Deep:F1} 撞倒 {c.Fallen:P0} 穿過 {c.Through:P0}");
            Assert.That(c.Deep, Is.GreaterThan(riders == "che" ? 6 : 4), "要衝進陣裡，不是停在第一排前面");
            Assert.That(c.Fallen, Is.InRange(.3, riders == "che" ? .95 : .85), "撞倒一大片，但不是全部");
        }

        /// <summary>第一下就把前面的人全撞死時，不能停下來等隊形，要繼續衝完。換幾種亂數都一樣。</summary>
        [Test]
        public void The_charge_carries_on_after_the_first_blow([Values("qi", "che")] string riders)
        {
            var deep = new List<double>();
            for (int seed = 1; seed <= 8; seed++)
            {
                Battle w = Drill.Quiet(seed, new Dictionary<string, int> { [riders] = 2 });
                Unit h = Drill.Of(w, riders), f = Drill.Of(w, "dao", 1);
                Drill.Face(w, h, f, 40 + seed);
                w.Captains[0] = w.Captains[1] = null;
                double front = f.Men.Max(m => m.Z), best = 0;
                w.OrderAttack(h, f, true);
                Drill.Run(w, 9, () => best = Math.Max(best, h.Men.Select(m => front - m.Z).OrderByDescending(d => d).Take(4).Average()));
                deep.Add(best);
            }
            TestContext.WriteLine(string.Join(" ", deep.Select(d => $"{d:F1}")));
            Assert.That(deep.Min(), Is.GreaterThan(riders == "che" ? 5 : 3));
        }

        /// <summary>同樣一隊衝過去，戰車撞倒的人、撞飛的速度、衝的深度和殺傷都要明顯勝過騎兵。</summary>
        [Test]
        public void Chariots_hit_harder_than_horses([Values("dao", "dun", "nu")] string foot)
        {
            Crash car = Hit("che", foot, seeds: 6), horse = Hit("qi", foot, seeds: 6);
            TestContext.WriteLine($"戰車 深 {car.Deep:F1} 倒 {car.Fallen:P0} 飛 {car.Flung:F1} 死 {car.Killed:P0}，騎兵 深 {horse.Deep:F1} 倒 {horse.Fallen:P0} 飛 {horse.Flung:F1} 死 {horse.Killed:P0}");
            Assert.That(car.Deep, Is.GreaterThan(horse.Deep * 1.25), "衝得更深");
            Assert.That(car.Fallen, Is.GreaterThan(horse.Fallen * 1.15), "撞倒更多");
            Assert.That(car.Flung, Is.GreaterThan(horse.Flung * 1.25), "飛得更遠");
            Assert.That(car.Killed, Is.GreaterThan(horse.Killed * (foot == "dun" ? 1.1 : 1.3)), "殺傷更高；大盾擋得住一些");
        }

        [Test]
        public void Northern_riders_go_deeper_than_common_ones_but_not_than_chariots()
        {
            double north = Hit("beidi", "dao", state: "yan").Deep, common = Hit("qi", "dao").Deep, car = Hit("che", "dao").Deep;
            TestContext.WriteLine($"北騎 {north:F1} 騎兵 {common:F1} 戰車 {car:F1}");
            Assert.That(north, Is.InRange(common * 1.1, car));
        }

        [Test]
        public void Shields_slow_the_horses_more_than_swords()
        {
            Assert.That(Hit("qi", "dun").Fallen, Is.LessThan(Hit("qi", "dao").Fallen));
        }

        [TestCase("qi")] [TestCase("che")]
        public void Set_spears_hold_in_front_but_not_from_behind(string riders)
        {
            Crash front = Hit(riders, "ji"), back = Hit(riders, "ji", -Math.PI / 2);
            TestContext.WriteLine($"正面 {front.Deep:F1} {front.Fallen:P0}，背後 {back.Deep:F1} {back.Fallen:P0}");
            Assert.That(front.Deep, Is.LessThan(2));
            Assert.That(front.Fallen, Is.LessThan(.12));
            Assert.That(front.Through, Is.EqualTo(0));
            Assert.That(back.Deep, Is.GreaterThan(4));
            Assert.That(back.Fallen, Is.GreaterThan(.25));
        }

        [Test]
        public void Walking_horses_push_nobody_over()
        {
            Assert.That(Hit("qi", "dao", run: false).Fallen, Is.LessThan(.05));
        }

        /// <summary>被撞到的人往前、也往兩旁飛，馬才有路過去。</summary>
        [Test]
        public void Men_are_thrown_forward_and_aside()
        {
            Battle w = Drill.Quiet();
            Unit h = Drill.Of(w, "qi"), f = Drill.Of(w, "dao", 1);
            Drill.Face(w, h, f, 45);
            w.OrderAttack(h, f, true);
            var push = new Dictionary<Man, (double X, double Z)>();
            Drill.Run(w, 9, () => { foreach (Man m in f.Men) if (m.Down > 0 && !push.ContainsKey(m)) push[m] = (m.PushX, m.PushZ); });
            Assert.That(push.Values.Count(p => p.Z < -.1), Is.GreaterThan(push.Count * .8), "跟著馬衝的方向");
            Assert.That(push.Values.Count(p => p.X > .3), Is.GreaterThan(3));
            Assert.That(push.Values.Count(p => p.X < -.3), Is.GreaterThan(3));
        }

        /// <summary>撞飛的人真的離地，落回地面。</summary>
        [Test]
        public void A_thrown_man_leaves_the_ground([Values] bool killed)
        {
            Battle w = Drill.Quiet();
            Man m = Drill.Of(w, "dao").Men[0];
            var f = new Figure(m, w.Map);
            f.Update(1, .02, 1);
            m.PushX = 1; m.Fly = 8; m.Down = 2;
            if (killed) { m.Dead = 1; m.Hp = 0; }
            double top = 0, last = 0;
            for (int i = 0; i < 100; i++)
            {
                f.Update(1, .02, 1 + i * .02);
                if (!killed) m.Fly = Math.Max(0, m.Fly - 16 * .02);
                last = f.Lift; top = Math.Max(top, last);
            }
            Assert.That(top, Is.InRange(.4, 1.3));
            Assert.That(last, Is.EqualTo(0).Within(1e-6));
        }
    }
}
