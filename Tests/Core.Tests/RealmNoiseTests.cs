using System;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Art;

namespace Zhanguo.Tests
{
    public class RealmNoiseTests
    {
        private const int N = RealmNoise.Size;

        /// <summary>相鄰兩點平均差多少：接縫兩邊和圖裡面要一樣。</summary>
        private static void Seamless(Func<int, int, double> at, string what)
        {
            double Step(Func<int, double> d) => Enumerable.Range(0, N).Average(d);
            double inside = new[] { 90, 270, 500, 730, 910 }.Average(x => Step(i => Math.Abs(at(x, i) - at(x + 1, i)))), across = Step(i => Math.Abs(at(N - 1, i) - at(0, i))), down = Step(i => Math.Abs(at(i, N - 1) - at(i, 0)));
            Assert.That(across, Is.EqualTo(inside).Within(inside * .3), what + " 左右接不起來");
            Assert.That(down, Is.EqualTo(inside).Within(inside * .3), what + " 上下接不起來");
        }

        [Test]
        public void Waves_repeat_without_a_seam_and_the_four_are_unrelated()
        {
            byte[] w = RealmNoise.Waves();
            var mean = new double[4]; var spread = new double[4];
            for (int c = 0; c < 4; c++)
            {
                int k = c;
                Seamless((x, y) => w[(y * N + x) * 4 + k], "第 " + c + " 種");
                mean[c] = Enumerable.Range(0, N * N).Average(i => (double)w[i * 4 + k]);
                spread[c] = Math.Sqrt(Enumerable.Range(0, N * N).Average(i => Math.Pow(w[i * 4 + k] - mean[k], 2)));
                Assert.That(mean[c] / 255, Is.EqualTo(.484).Within(.02), "著色器的界線照平均 .48 定的");
                Assert.That(spread[c] / 255, Is.InRange(.07, .15));
            }
            for (int a = 0; a < 4; a++)
                for (int b = a + 1; b < 4; b++)
                {
                    int p = a, q = b;
                    Assert.That(Math.Abs(Enumerable.Range(0, N * N).Average(i => (w[i * 4 + p] - mean[p]) * (w[i * 4 + q] - mean[q])) / spread[a] / spread[b]), Is.LessThan(.06), $"{a} 和 {b} 長得太像");
                }
        }

        [Test]
        public void Bumps_repeat_without_a_seam()
        {
            ushort[] b = RealmNoise.Bumps();
            for (int c = 0; c < 2; c++) { int k = c; Seamless((x, y) => b[(y * N + x) * 2 + k], c == 0 ? "草地" : "岩石"); }
            Assert.That(b.Min(), Is.GreaterThan(0));
            Assert.That(b.Max(), Is.InRange(40000, 65534), "裝不下就會削平，太小就浪費精細度");
        }

        /// <summary>遠看用的小圖在背景先縮好。每一層都是上一層四點平均，一直縮到一點。</summary>
        [Test]
        public void Small_copies_keep_the_average()
        {
            ushort[] b = RealmNoise.Bumps();
            var all = RealmNoise.Shrink(b, N, 2);
            Assert.That(all.Select(v => v.Length), Is.EqualTo(Enumerable.Range(0, 11).Select(l => (N >> l) * (N >> l) * 2)));
            Assert.That(all[0], Is.SameAs(b));
            Assert.That(all[1][2 * (3 * N / 2 + 5) + 1], Is.EqualTo(new[] { (6, 10), (6, 11), (7, 10), (7, 11) }.Average(p => (double)b[(p.Item1 * N + p.Item2) * 2 + 1])).Within(.51));
            for (int c = 0; c < 2; c++) Assert.That(all[10][c], Is.EqualTo(Enumerable.Range(0, N * N).Average(i => (double)b[i * 2 + c])).Within(6));
        }
    }
}
