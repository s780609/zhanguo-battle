using System;
using System.IO;
using NUnit.Framework;
using Zhanguo.Art;
using Zhanguo.Core;

namespace Zhanguo.Tests
{
    public class RealmRigTests
    {
        private static readonly RealmLand Land = new RealmLand(File.ReadAllBytes(Path.Combine(TestContext.CurrentContext.TestDirectory, "realm.bytes")));

        /// <summary>鏡頭不能鑽進山裡，不管怎麼轉、拉多近。</summary>
        [Test]
        public void Camera_never_goes_underground()
        {
            for (double x = 60; x < Land.Wide; x += 130)
                for (double z = 60; z < Land.Deep; z += 130)
                    foreach (double d in new[] { 1.0, 60, 300, 5000 })
                        for (double yaw = 0; yaw < 6; yaw += 1.5)
                        {
                            var r = new RealmRig { X = x, Z = z, D = d, Yaw = yaw, Tilt = -1 };
                            r.Place(Land, out double px, out double py, out double pz, out double look);
                            Assert.That(py, Is.GreaterThan(Land.Stand(px, pz) + 2.9));
                            Assert.That(py, Is.GreaterThan(look));
                        }
        }

        /// <summary>從鏡頭往看的那一點射，要打到附近的地面；指到的點真的在地面上。</summary>
        [Test]
        public void Pointing_hits_the_ground_it_shows()
        {
            foreach (double d in new[] { 40.0, 150, 600, 1500 })
                foreach ((double x, double z) in new[] { (530.0, 800.0), (735.0, 785.0), (1050.0, 760.0), (1500.0, 900.0) })
                {
                    var r = new RealmRig { X = x, Z = z, D = d, Yaw = .7 };
                    r.Place(Land, out double px, out double py, out double pz, out double look);
                    double dx = r.X - px, dy = look - py, dz = r.Z - pz, n = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                    Assert.That(RealmRig.Ground(Land, px, py, pz, dx / n, dy / n, dz / n, out double gx, out double gz));
                    Assert.That(M.Hyp(gx - px, gz - pz), Is.LessThan(M.Hyp(r.X - px, r.Z - pz) + 15));
                    double t = M.Hyp(gx - px, gz - pz) / M.Hyp(dx, dz) * n;
                    Assert.That(py + dy / n * t, Is.EqualTo(Land.Stand(gx, gz)).Within(.2));
                }
        }

        /// <summary>樹只種看得到的地方：畫面四個角指到的地面都要算在裡面，又不能多太多。</summary>
        [Test]
        public void Sight_reaches_the_corners_of_the_picture()
        {
            foreach (double d in new[] { 50.0, 120, 330, 700 })
            {
                var r = new RealmRig { X = 1000, Z = 780, D = d };
                r.Place(Land, out double px, out double py, out double pz, out double look);
                double fx = r.X - px, fy = look - py, fz = r.Z - pz, n = Math.Sqrt(fx * fx + fy * fy + fz * fz), t = Math.Tan(21 * Math.PI / 180), side = t * 16 / 9;
                fy /= n; fz /= n;      // 沒有轉，鏡頭朝北：右邊是 +x，上面是 (0, -fz, fy) 那一邊
                double dx = side, dy = fy - fz * t, dz = fz + fy * t, far = -py / dy;
                Assert.That(r.Sight(42, 16 / 9.0), Is.EqualTo(M.Hyp(dx * far, dz * far)).Within(M.Hyp(dx * far, dz * far) * .05), "D=" + d);
            }
            Assert.That(new RealmRig { D = 60, Tilt = -.4 }.Sight(42, 1.7), Is.EqualTo(double.PositiveInfinity), "看得到天邊");
        }

        [Test]
        public void Pointing_at_the_sky_hits_nothing() => Assert.That(RealmRig.Ground(Land, 700, 60, 700, 0, .3, -1, out _, out _), Is.False);

        [Test]
        public void Zoom_keeps_the_pointed_ground_in_place()
        {
            var r = new RealmRig { X = 700, Z = 700, D = 200 };
            r.ZoomAt(.5, 760, 640);
            Assert.That((r.D, r.X, r.Z), Is.EqualTo((100.0, 730.0, 670.0)));
        }

        /// <summary>移動範圍：走得到的格子中心要亮、離得遠的要暗，會被攔下的格子另外標。</summary>
        [Test]
        public void Reach_lights_up_only_where_you_can_go()
        {
            const int w = 20, h = 12;
            var on = new byte[w * h];
            for (int j = 4; j < 8; j++) for (int i = 5; i < 12; i++) on[j * w + i] = (byte)(i == 11 ? 2 : 1);
            byte[] o = RealmBorder.Reach(on, w, h);
            int W = w * RealmBorder.Fine;
            byte At(int i, int j, int k) => o[((j * 4 + 2) * W + i * 4 + 2) * 2 + k];
            Assert.That(At(8, 6, 0), Is.GreaterThan(240));
            Assert.That(At(5, 5, 0), Is.GreaterThan(128));
            Assert.That(At(3, 5, 0), Is.LessThan(60));
            Assert.That(At(15, 9, 0), Is.Zero);
            Assert.That(At(11, 6, 1), Is.GreaterThan(128));
            Assert.That(At(8, 6, 1), Is.LessThan(20));
        }
    }
}
