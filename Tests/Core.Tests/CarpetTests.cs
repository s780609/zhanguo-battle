using System;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Art;
using Zhanguo.Core;

namespace Zhanguo.Tests
{
    /// <summary>鏡頭腳下的密草。</summary>
    [TestFixture]
    public class CarpetTests
    {
        private static readonly FieldArt Plain = new FieldArt(Map.Of("plain:7"), 2), River = new FieldArt(Map.Of("river:5"), 2);

        [Test]
        public void The_same_tile_always_grows_the_same_grass()
        {
            Assert.That(Carpet.Tile(Plain, 3, 2, 0), Is.EqualTo(Carpet.Tile(Plain, 3, 2, 0)));
            Assert.That(Carpet.Tile(Plain, 3, 2, 0).Length, Is.Not.EqualTo(Carpet.Tile(Plain, -4, 1, 0).Length));
        }

        /// <summary>葉片的根貼著地，葉尖記的高度和真的一樣，才縮得進地裡。</summary>
        [Test]
        public void Blades_stand_on_the_ground_and_know_how_tall_they_are([Values(0, 1)] int layer)
        {
            foreach (Vtx v in Carpet.Tile(Plain, 5, 3, layer))
            {
                double up = v.Y - Plain.Rise(v.X, -v.Z), tall = 1 - v.A / 255.0;
                Assert.That(up, Is.EqualTo(tall).Within(.14));
                Assert.That(up, Is.LessThan(.5), "不能蓋住士兵");
            }
        }

        [Test]
        public void Nothing_grows_on_the_road_or_in_the_river()
        {
            Assert.That(Around(Plain, 0, 0).Count(v => Math.Abs(v.X - Plain.Map.Track(-v.Z)) < 1.5), Is.Zero, "路中間");
            Assert.That(Around(River, 60, River.Map.River(60)).Count(v => Math.Abs(-v.Z - River.Map.River(v.X)) < 6), Is.Zero, "河裡");
        }

        private static Vtx[] Around(FieldArt art, double x, double z) => Enumerable.Range(-1, 3).SelectMany(i => Enumerable.Range(-1, 3).SelectMany(j => Carpet.Tile(art, (int)Math.Floor(x / Carpet.Size) + i, (int)Math.Floor(z / Carpet.Size) + j, 0))).ToArray();

        /// <summary>看得到的範圍全部鋪滿也不能太多。</summary>
        [Test]
        public void It_stays_within_budget()
        {
            double all = 0;
            for (int layer = 0; layer < 2; layer++)
            {
                double tiles = Math.PI * Math.Pow(Carpet.Range[layer].To / Carpet.Size + .7, 2), one = Enumerable.Range(0, 6).Average(i => Carpet.Tile(Plain, 3 + i, 4 - i, layer).Length / 3.0);
                TestContext.Out.WriteLine($"第 {layer} 層一塊 {one:F0} 面，共 {tiles:F0} 塊");
                Assert.That(one, Is.GreaterThan(1500), "要夠密");
                all += tiles * one;
            }
            Assert.That(all, Is.LessThan(650000));
        }
    }
}
