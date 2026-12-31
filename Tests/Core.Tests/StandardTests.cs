using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Art;
using Zhanguo.Core;

namespace Zhanguo.Tests
{
    /// <summary>軍旗：真的有一個人扛著，跟著他走；他倒下就由旁邊的人接手。</summary>
    public class StandardTests
    {
        private static (Battle W, Dictionary<Man, Figure> Figures) Field()
        {
            Battle w = Drill.Quiet();
            return (w, w.Men.ToDictionary(m => m, m => new Figure(m)));
        }

        private static void Step(Battle w, Dictionary<Man, Figure> figures, Standard s, double seconds)
        {
            for (double t = 0; t < seconds; t += Pace.Dt)
            {
                w.Step(); w.Events.Clear();
                foreach (Figure f in figures.Values) f.Update(1, Pace.Dt, w.T);
                s.Update(m => figures[m], Pace.Dt, w.T);
            }
        }

        private static double Far(V3 a, V3 b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));

        [Test]
        public void One_living_man_of_the_unit_carries_the_flag()
        {
            (Battle w, var figures) = Field();
            foreach (Unit u in w.Units)
            {
                var s = new Standard(u);
                s.Update(m => figures[m], 0, 0);
                Assert.That(u.Men, Does.Contain(s.Bearer), u.Name);
                Assert.That(s.Bearer.Lead, Is.False, "主將自己不扛旗");
                Assert.That(s.Model, Is.EqualTo(u.T.Big ? null : u.T.Cav ? "bearerqi" : "bearer"));
            }
        }

        [Test]
        public void The_flag_goes_where_the_bearer_goes()
        {
            (Battle w, var figures) = Field();
            Unit u = Drill.Of(w, "ji");
            Drill.Face(w, u, Drill.Of(w, "ji", 1), 160);
            var s = new Standard(u);
            Step(w, figures, s, .1);
            Man first = s.Bearer;
            V3 from = s.Foot;
            w.OrderMove(u, u.X, u.Z - 25);
            Step(w, figures, s, 8);
            Assert.That(s.Bearer, Is.SameAs(first), "人還在就不換手，重新排隊也一樣");
            Assert.That(Far(s.Foot, from), Is.GreaterThan(5));
            Assert.That(Far(s.Foot, new V3(first.X, 0, -first.Z)), Is.LessThan(.7), "旗杆在他手上");
            Assert.That(s.Top.Y - s.Foot.Y, Is.GreaterThan(3.5));
        }

        [Test]
        public void A_neighbour_takes_over_when_the_bearer_falls()
        {
            (Battle w, var figures) = Field();
            Unit u = Drill.Of(w, "ji");
            Drill.Face(w, u, Drill.Of(w, "ji", 1), 160);
            var s = new Standard(u);
            Step(w, figures, s, .1);
            Man first = s.Bearer;
            V3 at = s.Foot;
            first.Hp = 0; first.Dead = w.T;
            u.Men.Remove(first);
            Step(w, figures, s, Pace.Dt);
            Assert.That(s.Bearer, Is.Not.SameAs(first));
            Assert.That(u.Men, Does.Contain(s.Bearer));
            Assert.That(M.Hyp(s.Bearer.X - first.X, s.Bearer.Z - first.Z), Is.LessThan(3.5), "旁邊的人");
            Assert.That(Far(s.Foot, at), Is.LessThan(.6), "旗子不會瞬間跳過去");
            Step(w, figures, s, 1.5);
            Assert.That(Far(s.Foot, new V3(s.Bearer.X, 0, -s.Bearer.Z)), Is.LessThan(.7));
        }

        /// <summary>潰逃時有人扛著破旗跑，旗子往後斜；重整回來再立直。沒有人了才倒在地上。</summary>
        [Test]
        public void The_flag_droops_when_the_unit_breaks_and_rises_when_it_rallies()
        {
            (Battle w, var figures) = Field();
            Unit u = Drill.Of(w, "ji");
            var s = new Standard(u);
            Step(w, figures, s, .1);
            double Lean() { V3 d = s.Top - s.Foot; return Math.Acos(d.Y / d.Length); }
            u.Rout = true;
            for (int i = 0; i < 60; i++) s.Update(m => figures[m], Pace.Dt, 0);
            Assert.That(s.Model, Is.EqualTo("bearer"));
            Assert.That(Lean(), Is.InRange(.2, .6), "斜著扛");
            Assert.That(s.Top.Y - figures[s.Bearer].Py, Is.GreaterThan(3.2), "高過人頭，看得到");
            u.Rout = false;
            for (int i = 0; i < 90; i++) s.Update(m => figures[m], Pace.Dt, 0);
            Assert.That(Lean(), Is.LessThan(.1));
            u.Rout = true;
            u.Men.Clear(); s.Bearer.Hp = 0; s.Bearer.Dead = 1;
            for (int i = 0; i < 60; i++) s.Update(m => figures[m], Pace.Dt, 0);
            Assert.That(s.Top.Y - s.Foot.Y, Is.LessThan(.6), "倒在地上");
        }

        /// <summary>潰逃時旗面撕破，重整回來再恢復完整。</summary>
        [Test]
        public void The_cloth_is_torn_while_the_unit_runs()
        {
            (Battle w, var figures) = Field();
            Unit u = Drill.Of(w, "ji");
            var s = new Standard(u);
            Step(w, figures, s, .1);
            Assert.That(s.Torn, Is.EqualTo(0));
            u.Rout = true;
            for (int i = 0; i < 60; i++) s.Update(m => figures[m], Pace.Dt, 0);
            Assert.That(s.Torn, Is.EqualTo(1));
            u.Rout = false;
            for (int i = 0; i < 60; i++) s.Update(m => figures[m], Pace.Dt, 0);
            Assert.That(s.Torn, Is.EqualTo(0));
        }

        /// <summary>破旗要看得出破，也要剩夠多布認得出是哪一隊；靠旗杆的上半邊不破，字才看得到。</summary>
        [Test]
        public void A_torn_flag_still_reads_as_a_flag([Values(0, 1, 2)] int kind)
        {
            int left = 0, all = 0, core = 0, kept = 0;
            for (double x = .01; x < 1; x += .02) for (double y = .01; y < 1; y += .02)
            {
                bool on = Tatter.Keep(x, y, kind) > 0;
                all++; if (on) left++;
                if (x < .4 && y > .4) { core++; if (on) kept++; }
            }
            Assert.That(left / (double)all, Is.InRange(.5, .82));
            Assert.That(kept / (double)core, Is.GreaterThan(.85));
        }

        /// <summary>旗杆要剛好穿過旗手的兩隻手。</summary>
        [Test]
        public void The_pole_goes_through_his_hands([Values("bearer", "bearerqi")] string file)
        {
            byte[] b = System.IO.File.ReadAllBytes(System.IO.Path.Combine(AppContext.BaseDirectory, file + ".bytes"));
            MeshData m = ModelFile.Read(b, "wei")[0][0];
            V3 g = Standard.Grip(file == "bearerqi", false);
            foreach (double y in file == "bearer" ? new[] { 1.36, 1.05 } : new[] { 1.89 })
                Assert.That(m.P.Count(p => Math.Abs(p.Y - y) < .06 && Far(p, g) < .06), Is.GreaterThan(20), $"高 {y}");
        }
    }

    public class TagTests
    {
        /// <summary>部隊頭上的旗要一面一面分開，才點得到。</summary>
        [Test]
        public void Flags_over_a_crowd_are_pushed_apart()
        {
            var rand = new Random(5);
            var at = Enumerable.Range(0, 20).Select(_ => (X: 500 + rand.NextDouble() * 260, Y: 400 + rand.NextDouble() * 120)).ToArray();
            double[] up = Spread.Up(at, 76, 58);
            for (int i = 0; i < at.Length; i++)
            {
                Assert.That(up[i], Is.GreaterThanOrEqualTo(0));
                for (int j = 0; j < i; j++)
                    Assert.That(Math.Abs(at[i].X - at[j].X) >= 76 - .01 || Math.Abs(at[i].Y - up[i] - at[j].Y + up[j]) >= 58 - .01, $"{i} 和 {j} 疊在一起");
            }
            Assert.That(Spread.Up(new[] { (0.0, 0.0), (300.0, 0.0) }, 76, 58), Is.All.Zero, "本來就分開的不動");
        }
    }
}
