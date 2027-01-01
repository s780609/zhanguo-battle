using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Art;
using Zhanguo.Core;

namespace Zhanguo.Tests
{
    /// <summary>城牆圍成一圈，房子都在裡面。</summary>
    public class CityTests
    {
        private static readonly string[] Works = { "wall", "wallgap", "gate", "tower", "corner" };

        private static string Kind(FortArt.Put p) => p.Part.Substring(6).TrimEnd('1', '2', '3');

        /// <summary>零件自己的座標換成城的座標（沿牆 x、離牆 o）。</summary>
        private static (double X, double O) At(Fort f, FortArt.Put p, double x, double z)
        {
            if (p.Flip) z = -z;
            return (p.X + Math.Cos(p.Face) * x - Math.Sin(p.Face) * z, f.O(p.Z + Math.Sin(p.Face) * x + Math.Cos(p.Face) * z));
        }

        [Test]
        public void The_wall_runs_all_the_way_round([Values(1, 2, 3)] int level, [Values("siege:7:{0}:1", "siege:7:{0}:0")] string id)
        {
            Fort f = Map.Of(string.Format(id, level)).Fort;
            var ends = new List<(double X, double O, string Of)>();
            foreach (FortArt.Put p in new FortArt(Map.Of(string.Format(id, level))).Puts.Where(p => Works.Contains(Kind(p))))
            {
                string k = Kind(p);
                if (k == "corner") { var a = At(f, p, 0, -5); var b = At(f, p, -5, 0); ends.Add((a.X, a.O, k)); ends.Add((b.X, b.O, k)); continue; }
                double half = k == "gate" ? Fort.GateHalf : k == "tower" ? Fort.TowerHalf : 6;
                foreach (int s in new[] { -1, 1 }) { var a = At(f, p, 0, half * s); ends.Add((a.X, a.O, k)); }
            }
            Assert.That(ends.Count(e => e.Of == "corner"), Is.EqualTo(8), "四個城角");
            foreach (var e in ends) Assert.That(ends.Count(o => Math.Abs(o.X - e.X) < .01 && Math.Abs(o.O - e.O) < .01), Is.EqualTo(2), $"{e.Of} 在 {e.X:F1}, {e.O:F1} 沒接上");
        }

        [Test]
        public void Walls_face_outwards_and_houses_stay_inside([Values(1, 0)] int way)
        {
            Map map = Map.Of($"siege:7:2:{way}");
            Fort f = map.Fort;
            List<FortArt.Put> all = new FortArt(map).Puts;
            List<FortArt.Put> ring = all.Where(p => Works.Contains(Kind(p))).ToList();
            double x0 = ring.Min(p => p.X), x1 = ring.Max(p => p.X), o0 = ring.Min(p => f.O(p.Z));
            foreach (FortArt.Put p in ring)
            {
                var a = At(f, p, 3, 0);
                Assert.That(a.X > x1 || a.X < x0 || a.O > 0 || a.O < o0, Is.True, $"{p.Part} {p.X:F0},{f.O(p.Z):F0} 面向城裡");
            }
            foreach (FortArt.Put p in all.Where(p => !ring.Contains(p) && !p.Part.StartsWith("siege-ramp")))
            {
                Assert.That(p.X, Is.InRange(x0 + 10, x1 - 10), p.Part);
                Assert.That(f.O(p.Z), Is.InRange(o0 + 9, 0), p.Part);
            }
        }
    }
}
