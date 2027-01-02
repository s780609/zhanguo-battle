using System;
using NUnit.Framework;
using Zhanguo.Art;

namespace Zhanguo.Tests
{
    /// <summary>畫出來的地面貼圖。</summary>
    [TestFixture]
    public class GroundGrainTests
    {
        private static byte[] Paint(string what) => what == "草" ? GroundGrain.Grass() : what == "土" ? GroundGrain.Dirt() : GroundGrain.Stone();

        /// <summary>平均是 128，遠看才不會整片變亮或變暗、也不會整片歪向一邊；近看要有東西，不是一片平。</summary>
        [Test]
        public void It_averages_to_neutral_but_has_something_to_show([Values("草", "土", "岩")] string what)
        {
            byte[] b = Paint(what);
            Assert.That(b.Length, Is.EqualTo(GroundGrain.Size * GroundGrain.Size * 4));
            for (int k = 0; k < 4; k++)
            {
                double sum = 0, odd = 0;
                for (int i = k; i < b.Length; i += 4) sum += b[i];
                double mean = sum / (b.Length / 4);
                for (int i = k; i < b.Length; i += 4) odd += Math.Abs(b[i] - mean);
                Assert.That(mean, Is.EqualTo(128).Within(3), "第 " + k + " 格");
                Assert.That(odd / (b.Length / 4), Is.GreaterThan(1.5), "第 " + k + " 格太平");
            }
        }

        /// <summary>四邊接得起來：跨過邊界的落差和中間的一樣大。</summary>
        [Test]
        public void The_edges_join([Values("草", "土", "岩")] string what)
        {
            byte[] b = Paint(what);
            const int n = GroundGrain.Size;
            double Jump(int x0, int x1, bool across)
            {
                double d = 0;
                for (int i = 0; i < n; i++) d += Math.Abs(b[(across ? x0 + i * n : i + x0 * n) * 4] - b[(across ? x1 + i * n : i + x1 * n) * 4]);
                return d / n;
            }
            foreach (bool across in new[] { true, false })
            {
                double inside = 0;
                for (int k = 100; k < 900; k += 100) inside += Jump(k, k + 1, across) / 8;
                Assert.That(Jump(n - 1, 0, across), Is.LessThan(inside * 1.6 + 1));
            }
        }
    }
}
