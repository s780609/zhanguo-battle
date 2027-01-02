using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Art;
using Zhanguo.Core;

namespace Zhanguo.Tests
{
    /// <summary>主選單背後的短片：魏軍舉火把走進馬陵道。</summary>
    public class FilmTests
    {
        /// <summary>一點投影到畫面上：單位是介面座標（高 860），原點在畫面正中，x 向右、y 向上。</summary>
        private static (double X, double Y, double Far) See(CameraRig rig, Map map, double x, double y, double z)
        {
            rig.Place(map, out double cx, out double cy, out double cz, out double look);
            double fx = rig.X - cx, fy = look - cy, fz = rig.Z - cz, flat = M.Hyp(fx, fz), a = Math.Atan2(fx, -fz) + Film.Aside, p = Math.Atan2(fy, flat);
            // 前、右、上；鏡頭先看向目標，再往右轉 Aside
            (double X, double Y, double Z) f = (Math.Sin(a) * Math.Cos(p), Math.Sin(p), -Math.Cos(a) * Math.Cos(p)), r = (Math.Cos(a), 0, Math.Sin(a)), u = (-Math.Sin(a) * Math.Sin(p), Math.Cos(p), Math.Cos(a) * Math.Sin(p));
            double dx = x - cx, dy = y - cy, dz = z - cz, far = dx * f.X + dy * f.Y + dz * f.Z, k = 430 / Math.Tan(21 * Math.PI / 180) / far;
            return ((dx * r.X + dz * r.Z) * k, (dx * u.X + dy * u.Y + dz * u.Z) * k, far);
        }

        private static CameraRig Rig() => new CameraRig { ReachX = 80, ReachZ0 = -125, ReachZ1 = 105, ReachD = 190 };

        [Test]
        public void Takes_follow_one_another_until_the_end()
        {
            Assert.That(Film.At(0), Is.Zero);
            int last = 0;
            for (double t = 0; t < Film.Length; t += .05)
            {
                int now = Film.At(t);
                Assert.That(now, Is.InRange(last, last + 1), "鏡頭要照順序，一次換一個");
                last = now;
            }
            Assert.That(last, Is.EqualTo(Film.Takes - 1));
        }

        /// <summary>伏兵一發動就變成打仗了，短片要在那之前重頭來。</summary>
        [TestCase(1), TestCase(2), TestCase(3)]
        public void The_ambush_never_goes_off_during_the_film(int seed)
        {
            var w = new Battle(Army.Maling(Film.Head), new Random(seed).NextDouble);
            w.Appoint(0, new Officers(w, 0));      // 和遊戲裡一樣有部隊長
            for (double t = 0; t < Film.Length + 1.5; t += Pace.Dt) { w.Step(); Assert.That(w.Sprung, Is.False, $"{t:F1} 秒就發動了"); }
        }

        /// <summary>第一個鏡頭：白樹在竹簡左邊看得見整行字，魏軍從樹的左邊走過來，兩個不擋在一起。4:3 的畫面竹簡旁邊只放得下樹。</summary>
        [TestCase(1024, 768), TestCase(1920, 1080)]
        public void The_tree_and_the_column_both_show_beside_the_scroll(int width, int height)
        {
            double half = 430.0 * width / height, edge = -Film.Covered;
            var w = new Battle(Army.Maling(Film.Head), new Random(5).NextDouble);
            CameraRig rig = Rig();
            V3 tree = FieldArt.WhiteTree(w.Map);
            for (double t = 0; Film.At(t) == 0; t += Pace.Dt)
            {
                w.Step();
                Film.Aim(0, t, rig);
                (double tx, double ty, double _) = See(rig, w.Map, tree.X, tree.Y + 1, tree.Z);
                (double _, double top, double _) = See(rig, w.Map, tree.X, tree.Y + 5.4, tree.Z);
                Assert.That(tx, Is.InRange(-half + 90, edge - 60), $"{t:F1} 秒：樹被竹簡蓋住或出了畫面");
                Assert.That(ty, Is.GreaterThan(-420)); Assert.That(top, Is.LessThan(420), "樹上的字要整行看得見");
                Unit lead = w.Units.First(u => u.General == "龐涓");
                (double lx, double _, double _) = See(rig, w.Map, lead.Cx, w.Map.Height(lead.Cx, lead.Cz) + 1.5, lead.Cz);
                if (width > height * 1.5) Assert.That(lx, Is.InRange(-half + 30, tx - 50), $"{t:F1} 秒：龐涓不在樹的左邊");
            }
        }

        /// <summary>鏡頭不能鑽進樹裡，也不能埋進土裡。</summary>
        [Test]
        public void The_camera_keeps_clear_of_trees()
        {
            var art = new FieldArt(Map.All["maling"]);
            CameraRig rig = Rig();
            for (double t = 0; t < Film.Length; t += .5)
            {
                Film.Aim(Film.At(t), t, rig);
                rig.Place(art.Map, out double x, out double y, out double z, out _);
                Assert.That(y, Is.GreaterThan(art.Map.Height(x, z) + 1));
                foreach (Planting p in art.Plants.Where(p => p.Mesh.P.Max(v => v.Y) > 2.5))
                    foreach (Spot s in p.Spots) Assert.That(M.Hyp(s.X - x, s.Z - z), Is.GreaterThan(3.6 * s.Size), $"{t:F1} 秒時鏡頭在樹裡");
            }
        }
    }
}
