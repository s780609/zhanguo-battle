using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Art;
using Zhanguo.Core;

namespace Zhanguo.Tests
{
    /// <summary>目的地的標示：每隊一個框，看得出多寬、多深、面向哪裡，各隊不疊在一起。</summary>
    public class FootprintTests
    {
        private static Battle Field() => Drill.Quiet(mine: new Dictionary<string, int> { ["qi"] = 6 }, a: "yan");

        private static List<Unit> Riders(Battle w) => w.Units.Where(u => u.Side == 0 && u.General == null).ToList();

        [Test]
        public void A_group_that_arrives_does_not_pile_up()
        {
            Battle w = Field();
            List<Unit> us = Riders(w);
            for (int i = 0; i < us.Count; i++) Drill.Put(us[i], i * 5, 60 + i * 3, -Math.PI / 2 + i * .15);      // 擠成一團、朝向也不一
            Orders.Move(w, us, 60, -40, false);
            double a = us[0].Goal.Value.A;
            foreach (Unit u in us) Assert.That(M.AngDiff(u.Goal.Value.A - a), Is.EqualTo(0).Within(1e-9), "到了要面向同一邊");
            foreach (Unit u in us) foreach (Unit v in us)
            {
                if (u == v) continue;
                Orders.Size(u, u.Files, out double w0, out double d0);
                Orders.Size(v, v.Files, out double w1, out double d1);
                double dx = v.Goal.Value.X - u.Goal.Value.X, dz = v.Goal.Value.Z - u.Goal.Value.Z, fwd = dx * Math.Cos(a) + dz * Math.Sin(a), side = -dx * Math.Sin(a) + dz * Math.Cos(a);
                Assert.That(Math.Abs(fwd) > d0 + d1 - .05 || Math.Abs(side) > w0 + w1 - .05, $"{u.Name}、{v.Name} 的目的地疊在一起");
            }
            Assert.That(us.Average(u => u.Goal.Value.X), Is.EqualTo(60).Within(.1));
        }

        [TestCase("ji")] [TestCase("qi")] [TestCase("che")]
        public void The_frame_holds_the_whole_unit_and_points_forward(string type)
        {
            Battle w = Drill.Quiet();
            Unit u = Drill.Of(w, type);
            const double a = .6;
            List<V3[]> bands = Footprint.Frame(w.Map, u, 20, -30, a, u.Files, .2);
            List<V3> all = bands.SelectMany(b => b).ToList();
            double Fwd(V3 p) => (p.X - 20) * Math.Cos(a) + (p.Z + 30) * Math.Sin(a);
            double Side(V3 p) => -(p.X - 20) * Math.Sin(a) + (p.Z + 30) * Math.Cos(a);
            for (int i = 0; i < u.Men.Count; i++)
            {
                Battle.SlotPos(i, u.Men.Count, 20, -30, a, u.Files, u.T, out double x, out double z);
                var p = new V3(x, 0, z);
                Assert.That(Math.Abs(Side(p)), Is.LessThan(all.Max(Side)));
                Assert.That(Fwd(p), Is.InRange(all.Min(Fwd), all.Max(Fwd)));
            }
            Assert.That(all.Max(Fwd), Is.GreaterThan(-all.Min(Fwd) + 1), "前面多一個箭頭");
            Assert.That(all.All(p => Math.Abs(p.Y - w.Map.Height(p.X, p.Z)) < .5), "貼著地面");
        }
    }
}
