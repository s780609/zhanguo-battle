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

        /* ---- 風 ---- */

        private static double Angle(V3 a, V3 b) => Math.Acos(Math.Max(-1, Math.Min(1, V3.Dot(a.Normalized, b.Normalized))));

        private static Standard Planted(out Battle w, out Dictionary<Man, Figure> figures, string type = "ji")
        {
            (w, figures) = Field();
            Unit u = Drill.Of(w, type);
            Drill.Face(w, u, Drill.Of(w, "ji", 1), 160);
            var s = new Standard(u);
            Step(w, figures, s, .1);
            return s;
        }

        /// <summary>以前波浪是「開機到現在的秒數 × 風速」，玩得越久，風一變波浪就跳得越遠，旗子會越抖越快。</summary>
        [Test]
        public void The_waves_do_not_speed_up_during_a_long_battle()
        {
            Standard s = Planted(out _, out _);
            double before = s.Beat;
            for (int i = 0; i < 30 * 60 * 60; i++)
            {
                double t = i / 60.0, gust = 3.4 + Math.Sin(t * .7) * 3 + Math.Sin(t * 1.9) * .4;
                s.Blow(gust, 0, 1 / 60.0);
                double on = s.Beat - before;
                before = s.Beat;
                if (on < -1) on += 20 * Math.PI;      // 繞完一圈回到 0
                if (on < 2.59 / 60 || on > 6.61 / 60) Assert.Fail($"第 {t:0} 秒，波浪一幀走了 {on:0.000}");
            }
        }

        [Test]
        public void The_cloth_streams_down_wind_and_square_to_the_pole()
        {
            Standard s = Planted(out _, out _);
            foreach ((double x, double z) in new[] { (4.0, 0.0), (0.0, 4.0), (-3.0, -3.0), (4.0, 1.0) })
            {
                for (int i = 0; i < 300; i++) s.Blow(x, z, 1 / 60.0);
                Assert.That(Angle(s.Out, new V3(x, 0, z)), Is.LessThan(.15), $"風往 {x}, {z}");
                Assert.That(Math.Abs(V3.Dot(s.Out, (s.Top - s.Foot).Normalized)), Is.LessThan(1e-6), "和旗杆垂直");
                Assert.That(s.Out.Length, Is.EqualTo(1).Within(1e-6));
            }
            Assert.That(s.Gust, Is.InRange(.6, .75));
        }

        /// <summary>頂著風跑，旗子拉得更直；站著的人旗子鼓得沒那麼滿。</summary>
        [Test]
        public void Riding_into_the_wind_pulls_the_flag_straight()
        {
            Standard still = Planted(out _, out _), rides = Planted(out Battle w, out var figures, "qi");
            w.OrderMove(rides.U, rides.U.X, rides.U.Z - 90, run: true);
            double wind = -4;      // 往南吹；他往北跑
            for (int i = 0; i < 240; i++)
            {
                still.Blow(0, wind, Pace.Dt);
                Step(w, figures, rides, Pace.Dt);
                rides.Blow(0, wind, Pace.Dt);
            }
            Assert.That(rides.Gust, Is.GreaterThan(still.Gust + .15));
        }

        /// <summary>風剛好被走路抵掉，或遊戲暫停：旗面停在原來的方向，不會亂轉，也不會算出不是數字的東西。</summary>
        [Test]
        public void Still_air_or_a_paused_game_leaves_the_cloth_where_it_was()
        {
            Standard s = Planted(out _, out _);
            for (int i = 0; i < 300; i++) s.Blow(3, 2, 1 / 60.0);
            V3 was = s.Out;
            for (int i = 0; i < 600; i++) s.Blow(0, 0, 1 / 60.0);
            Assert.That(Angle(s.Out, was), Is.LessThan(.01), "沒風");
            double beat = s.Beat;
            s.Blow(-5, 1, 0);
            Assert.That(Angle(s.Out, was), Is.LessThan(.01), "暫停");
            Assert.That(s.Beat, Is.EqualTo(beat));
            Standard fresh = Planted(out _, out _);
            fresh.Blow(0, 0, 0);
            Assert.That(fresh.Out.Length, Is.EqualTo(1).Within(1e-6), "一開場就暫停");
        }

        /// <summary>換手、轉身、風突然反過來，旗面都是轉過去的，不會一幀就翻面。</summary>
        [Test]
        public void The_cloth_never_flips_in_a_single_frame()
        {
            Standard s = Planted(out Battle w, out var figures);
            for (int i = 0; i < 120; i++) s.Blow(4, 0, Pace.Dt);
            Man first = s.Bearer;
            first.Hp = 0; first.Dead = w.T;
            s.U.Men.Remove(first);
            for (int i = 0; i < 180; i++)
            {
                V3 was = s.Out;
                Step(w, figures, s, Pace.Dt);
                s.Blow(i < 40 ? 4 : -4, 0, Pace.Dt);
                Assert.That(Angle(s.Out, was), Is.LessThan(.6), $"第 {i} 幀");
            }
            Assert.That(s.Out.X, Is.LessThan(-.95), "最後還是要順著風");
        }

        /* ---- 倒地 ---- */

        /// <summary>斜扛著破旗跑的時候全隊死光：旗杆從斜的位置倒下去，整面旗貼著地面，不會插進土裡，也不會懸在半空。</summary>
        [Test]
        public void A_fallen_flag_lies_flat_on_the_ground([Values(0, .15)] double slope, [Values(0, 1, 2, 3)] int wind)
        {
            Standard s = Planted(out _, out var figures);
            V3 at = s.Foot;
            double low = figures[s.Bearer].Py;
            s.Land = (x, z) => low + slope * (x - at.X + (z - at.Z) * .5);
            double wx = Math.Cos(wind * Math.PI / 2) * 4, wz = Math.Sin(wind * Math.PI / 2) * 4;
            Man last = s.Bearer;
            s.U.Rout = true;
            for (int i = 0; i < 60; i++) { s.Update(m => figures[m], Pace.Dt, 0); s.Blow(wx, wz, Pace.Dt); }
            s.U.Men.Clear(); last.Hp = 0; last.Dead = 1;
            for (int i = 0; i < 60; i++)
            {
                V3 was = (s.Top - s.Foot).Normalized;
                s.Update(m => figures[m], Pace.Dt, 0); s.Blow(wx, wz, Pace.Dt);
                Assert.That(Angle((s.Top - s.Foot).Normalized, was), Is.LessThan(.2), $"第 {i} 幀，旗杆不會先彈直再倒");
            }
            V3 pole = (s.Top - s.Foot).Normalized;
            Assert.That(s.Fallen, Is.EqualTo(1));
            Assert.That(s.Gust, Is.Zero);
            Assert.That(Math.Abs(V3.Dot(s.Out, pole)), Is.LessThan(1e-6));
            for (double down = 0; down <= FlagArt.High; down += .43)      // 旗面四處離地多高
                for (double o = 0; o <= FlagArt.Wide; o += .65)
                {
                    V3 p = s.Foot + pole * (s.Length - FlagArt.Hang - down) + s.Out * o;
                    Assert.That(p.Y - s.Land(p.X, p.Z), Is.InRange(.03, .2), $"離杆頂 {down}、離杆 {o}");
                }
            Assert.That(s.Foot.Y - s.Land(s.Foot.X, s.Foot.Z), Is.InRange(.03, .2), "杆底");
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
