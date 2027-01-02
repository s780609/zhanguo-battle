using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Art;
using Zhanguo.Core;

namespace Zhanguo.Tests
{
    /// <summary>選單共用的漆板、漆鈕、竹片，和選戰場時的小地圖。</summary>
    public class TrimTests
    {
        private static byte[][] Open() => TrimSheet.Open(File.ReadAllBytes(Path.Combine(Drill.Repo(), "Assets/Resources/Art", TrimSheet.File + ".bytes")));

        [Test]
        public void Every_piece_is_in_the_file_and_solid_in_the_middle()
        {
            byte[][] all = Open();
            for (int i = 0; i < all.Length; i++)
            {
                TrimSheet.Piece p = TrimSheet.All[i];
                Assert.That(all[i].Length, Is.EqualTo(p.Bytes), p.Name);
                Assert.That(all[i][(p.H / 2 * p.W + p.W / 2) * 4 + 3], Is.GreaterThan(220), p.Name + " 中間是透的");
                Assert.That(all[i][3], Is.LessThan(60), p.Name + " 的角應該是空的");
            }
        }

        /// <summary>中間要拉長，所以那一段的每一行、每一列都得一樣，不然木紋會糊成一道一道。</summary>
        [Test]
        public void The_part_that_stretches_is_even()
        {
            byte[][] all = Open();
            for (int i = 0; i < all.Length; i++)
            {
                TrimSheet.Piece p = TrimSheet.All[i];
                Assert.That(p.Side * 2, Is.LessThan(p.W)); Assert.That(p.Cap * 2, Is.LessThan(p.H));
                int At(int x, int y, int k) => all[i][(y * p.W + x) * 4 + k];
                for (int y = 0; y < p.H; y++)
                    for (int x = p.Side + 2; x < p.W - p.Side - 2; x++)
                        for (int k = 0; k < 4; k++) Assert.That(Math.Abs(At(x, y, k) - At(p.W / 2, y, k)), Is.LessThan(14), $"{p.Name} 第 {y} 列");
            }
        }

        /// <summary>小地圖和戰場對得上：河畫在河的位置，樹林是綠的，北在上。</summary>
        [Test]
        public void The_little_map_shows_what_is_really_there()
        {
            Map map = Map.Of("river:5");
            byte[] b = MapPicture.Paint(map);
            Assert.That(b.Length, Is.EqualTo(MapPicture.Wide * MapPicture.High * 4));
            (int R, int G, int B) At(double x, double z)
            {
                int px = (int)((x / Map.FieldX + 1) / 2 * MapPicture.Wide), py = MapPicture.High - 1 - (int)((z / Map.FieldZ + 1) / 2 * MapPicture.High), k = (py * MapPicture.Wide + px) * 4;
                return (b[k], b[k + 1], b[k + 2]);
            }
            double deep = Enumerable.Range(-200, 400).Select(i => (double)i).First(x => map.Deep(x, map.River(x)) > .99);
            (int r, int _, int blue) = At(deep, map.River(deep));
            Assert.That(blue, Is.GreaterThan(r + 30), "河不是藍的");
            foreach (Grove g in map.Woods.Where(g => Math.Abs(g.X) < 240 && Math.Abs(g.Z) < 280))      // 樹和樹之間有空隙，看一小片的平均
            {
                var near = (from i in Enumerable.Range(-5, 11) from j in Enumerable.Range(-5, 11) select At(g.X + i * 2, g.Z + j * 2)).ToArray();
                Assert.That(near.Average(c => c.G), Is.GreaterThan(near.Average(c => c.R) - 4), $"({g.X:F0}, {g.Z:F0}) 有樹林卻沒畫");
            }
        }
    }
}
