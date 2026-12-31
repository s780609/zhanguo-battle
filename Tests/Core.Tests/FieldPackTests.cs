using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using Zhanguo.Art;
using Zhanguo.Core;

namespace Zhanguo.Tests
{
    /// <summary>換地圖時在背景先算好的那一包。</summary>
    public class FieldPackTests
    {
        private static int Vertices(FieldPack p) => p.Chunks.Sum(c => c.Near.V.Length);

        [Test]
        public void Every_plant_ends_up_in_exactly_one_chunk([Values("plain", "maling")] string id)
        {
            var p = new FieldPack(Map.All[id], 4);
            Assert.That(Vertices(p), Is.EqualTo(p.Art.Plants.Sum(k => k.Spots.Count * k.Mesh.P.Count)));
            Assert.That(p.Chunks.Select(c => (c.X, c.Z, c.Kind)), Is.Unique);
            Assert.That(p.Chunks.All(c => c.Far != null == (c.Kind == 0)), "只有樹石有遠看的版本");
        }

        [Test]
        public void Bounds_hold_every_vertex()
        {
            foreach (FieldPack.Chunk c in new FieldPack(Map.All["plain"], 4).Chunks)
                foreach (Vtx v in c.Near.V)
                    if (v.X < c.Near.Low.X || v.X > c.Near.High.X || v.Y < c.Near.Low.Y || v.Y > c.Near.High.Y || v.Z < c.Near.Low.Z || v.Z > c.Near.High.Z) Assert.Fail("有頂點在範圍外，會整塊被當成看不到");
        }

        /// <summary>玩家連按時，幾張地圖和很多模型會在不同執行緒同時算，結果要和一張一張算的相同。</summary>
        [Test]
        public void Maps_packed_at_the_same_time_come_out_the_same()
        {
            string[] ids = { "plain", "river", "pass" };
            int[] alone = ids.Select(i => Vertices(new FieldPack(Map.All[i]))).ToArray();
            Task<int>[] jobs = ids.Select(i => Task.Run(() => Vertices(new FieldPack(Map.All[i], 2)))).ToArray();
            Task<int>[] men = new[] { "wei", "qin", "chu" }.Select(s => Task.Run(() => Soldiers.Build("ji", s, false).P.Count)).ToArray();
            Assert.That(jobs.Select(j => j.Result), Is.EqualTo(alone));
            Assert.That(men.Select(j => j.Result), Is.All.GreaterThan(100));
        }
    }
}
