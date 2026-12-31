using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Art;
using Zhanguo.Core;

namespace Zhanguo.Tests
{
    /// <summary>箭的模型和擺法：箭尖朝前、插在地上、近看是真實粗細、遠看還看得到。</summary>
    public class ShaftTests
    {
        private static byte[] Read(string name) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, name + ".bytes"));

        [TestCase("arrow", .8), TestCase("bolt", .42)]
        public void Models_are_real_arrows(string name, double length)
        {
            List<List<MeshData>> m = Shaft.Load(name, Read);
            Assert.That(m.Count, Is.EqualTo(3));
            foreach (List<MeshData> level in m)
            {
                MeshData a = level[0];
                Assert.That(a.P.Max(p => p.X), Is.EqualTo(length / 2).Within(.01), "箭尖");
                Assert.That(a.P.Min(p => p.X), Is.EqualTo(-length / 2).Within(.01), "箭尾");
                Assert.That(a.P.Max(p => Math.Max(Math.Abs(p.Y), Math.Abs(p.Z))), Is.InRange(.008, .03), "細長");
                Assert.That(a.Part.All(p => p == Part.LegL), "用站著時不會動的零件");
            }
            Assert.That(m[2][0].P.Count / 3, Is.LessThan(60), "遠處的要省");
        }

        [Test]
        public void Bows_shoot_arrows_and_crossbows_shoot_bolts()
        {
            foreach (string type in new[] { "nu", "jinnu", "wuzu" }) Assert.That(Shaft.ModelOf(type), Is.EqualTo("bolt"), type);
            Assert.That(Shaft.ModelOf("qishe"), Is.EqualTo("arrow"));
            Battle w = Drill.Quiet();
            Unit u = Drill.Of(w, "nu"), f = Drill.Of(w, "ji", 1);
            Drill.Face(w, u, f, 50);
            u.Fire = true;
            for (int i = 0; i < 300 && w.Arrows.Count == 0; i++) { w.Step(); w.Events.Clear(); }
            Assert.That(w.Arrows.Count, Is.GreaterThan(0));
            Assert.That(w.Arrows.All(r => r.From == "nu"));
        }

        private static readonly Arrow Shot = new Arrow { X0 = 0, Z0 = 0, H0 = 1.5, X = 40, Z = 30, H = 2, Life = 1, Arc = 2.6, From = "nu" };

        [Test]
        public void A_flying_arrow_points_the_way_it_goes()
        {
            Shaft s = default, later = default;
            foreach (double t in new[] { .05, .5, .95 })
            {
                s = Shaft.Fly(Shot, t); later = Shaft.Fly(Shot, t + .001);
                Assert.That(V3.Dot(s.Dir, (later.At - s.At).Normalized), Is.GreaterThan(.999), $"{t}");
            }
            Assert.That(Shaft.Fly(Shot, 0).At.X, Is.EqualTo(0).Within(1e-9));
            Assert.That(Shaft.Fly(Shot, 1).At.Z, Is.EqualTo(-30).Within(1e-9), "Unity 的 z 相反");
        }

        [Test]
        public void A_spent_arrow_sticks_in_the_ground()
        {
            for (int i = 0; i < 40; i++)
            {
                var r = new Arrow { X0 = 0, Z0 = 0, X = 30 + i * .37, Z = 20, H = 2, From = i % 2 == 0 ? "nu" : "qishe" };
                Shaft s = Shaft.Stuck(r);
                double half = Shaft.LengthOf(r.From) / 2;
                V3 tip = s.At + s.Dir * half, tail = s.At - s.Dir * half;
                Assert.That(tip.Y, Is.InRange(1.8, 1.97), "箭頭在土裡");
                Assert.That(tail.Y, Is.GreaterThan(2.1), "箭羽在外面");
                Assert.That(-s.Dir.Y, Is.InRange(.4, .95), "斜插著，不是平躺");
                Assert.That(s.Dir.X, Is.GreaterThan(0), "從射來的方向插進去");
            }
        }

        /// <summary>桿只有七公釐，照實畫的話二十公尺外就看不見。近處照實際粗細，遠處加粗到大約一個像素。</summary>
        [Test]
        public void Arrows_stay_slim_up_close_and_visible_from_afar()
        {
            Shaft s = Shaft.Fly(Shot, .5);
            const double view = .00071;      // 1080p、視角 42 度，一公尺外一個像素的寬度
            double Wide(double d) { s.Frame(d, view, 1, out _, out V3 y, out _); return y.Length; }
            Assert.That(Wide(3), Is.LessThan(1.3));
            Assert.That(Wide(60) * .0072 / (60 * view), Is.InRange(.8, 1.3), "約一個像素");
            Assert.That(Wide(400) * .036, Is.LessThan(.35), "再遠也不會變成木板");
            s.Frame(30, view, 1, out V3 a, out V3 b, out V3 c);
            Assert.That(V3.Dot(a.Normalized, s.Dir), Is.GreaterThan(.999));
            Assert.That(Math.Abs(V3.Dot(a, b)) + Math.Abs(V3.Dot(a, c)) + Math.Abs(V3.Dot(b, c)), Is.LessThan(1e-9));
            Assert.That(V3.Dot(V3.Cross(a, b), c), Is.GreaterThan(0), "不能翻面");
        }
    }
}
