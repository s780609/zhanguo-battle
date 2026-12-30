using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Art;
using Zhanguo.Core;

namespace Zhanguo.Tests
{
    [TestFixture]
    public class SceneryTests
    {
        private static IEnumerable<(string Name, MeshData Near, MeshData Far)> Solid()
        {
            for (int v = 0; v < Scenery.Pines; v++) yield return ("pine" + v, Scenery.Pine(v), Scenery.Pine(v, true));
            for (int v = 0; v < Scenery.Leaves; v++) yield return ("leaf" + v, Scenery.Leaf(v), Scenery.Leaf(v, true));
            for (int v = 0; v < Scenery.Rocks; v++) yield return ("rock" + v, Scenery.Rock(v), Scenery.Rock(v, true));
            for (int v = 0; v < Scenery.Bushes; v++) yield return ("bush" + v, Scenery.Bush(v), null);
            yield return ("stump", Scenery.Stump(), null);
            yield return ("log", Scenery.Log(), null);
            yield return ("white", Scenery.White(), null);
        }

        private static IEnumerable<(string Name, MeshData M)> Soft()
        {
            for (int v = 0; v < Scenery.Grasses; v++) yield return ("grass" + v, Scenery.Grass(v));
            yield return ("fern", Scenery.Fern());
            yield return ("reed", Scenery.Reed());
            yield return ("flower", Scenery.Flower());
        }

        /// <summary>精細但有上限：近的夠細，遠的很省，草更要省，因為有兩萬叢。</summary>
        [Test]
        public void Models_stay_within_budget()
        {
            foreach (var (name, near, far) in Solid())
            {
                int n = near.P.Count / 3;
                TestContext.Out.WriteLine($"{name} 近 {n} 遠 {far?.P.Count / 3}");
                Assert.That(n, Is.InRange(60, 1900), name);
                if (far != null) Assert.That(far.P.Count / 3, Is.LessThan(Math.Min(330, n * .55)), name + " 遠");
            }
            foreach (var (name, m) in Soft())
            {
                TestContext.Out.WriteLine($"{name} {m.P.Count / 3}");
                Assert.That(m.P.Count / 3, Is.LessThan(name.StartsWith("grass") ? 34 : 70), name);
            }
        }

        [Test]
        public void Models_are_well_formed_and_only_sway_above_the_root()
        {
            foreach (var (name, m) in Solid().SelectMany(s => new[] { (s.Name, s.Near), (s.Name + " 遠", s.Far) }).Where(s => s.Item2 != null).Concat(Soft()))
            {
                Assert.That(m.P.All(p => !double.IsNaN(p.X + p.Y + p.Z)), name);
                Assert.That(m.N.All(n => Math.Abs(n.Length - 1) < .01), name + " 法線");
                Assert.That(m.Sway.Count, Is.EqualTo(m.P.Count), name + " 搖晃");
                Assert.That(m.P.Zip(m.Sway, (p, s) => p.Y > .05 || s < .05).All(ok => ok), name + " 根部不能晃");
                Assert.That(m.P.Min(p => p.Y), Is.LessThan(.06), name + " 要貼地");
            }
            Assert.That(Soft().All(s => s.M.N.All(n => n.Y > .99)), "草的法線一律朝上");
            Assert.That(Solid().Where(s => s.Name.StartsWith("rock")).All(s => s.Near.Sway.All(w => w == 0)), "石頭不會晃");
        }

        /// <summary>從外面看樹幹和石頭要看到正面：整體的面積向量要朝外。</summary>
        [Test]
        public void Surfaces_face_outward()
        {
            foreach (MeshData m in Enumerable.Range(0, Scenery.Rocks - 1).Select(v => Scenery.Rock(v)))
                for (int i = 0; i < m.P.Count; i += 3)
                {
                    V3 c = (m.P[i] + m.P[i + 1] + m.P[i + 2]) * (1 / 3.0), n = m.N[i];
                    if (c.Y > -.2) Assert.That(c.X * n.X + c.Y * n.Y + c.Z * n.Z, Is.GreaterThan(-.02));      // 埋在土裡的底面不管
                }
            MeshData t = Scenery.White();
            for (int i = 0; i < 9 * 6 * 3; i += 3)
            {
                V3 c = (t.P[i] + t.P[i + 1] + t.P[i + 2]) * (1 / 3.0);
                Assert.That(c.X * t.N[i].X + c.Z * t.N[i].Z, Is.GreaterThan(0), "樹幹朝外");
            }
        }

        [TestCase("plain"), TestCase("pass"), TestCase("river")]
        public void Undergrowth_keeps_to_the_woods(string id)
        {
            Map map = Map.All[id];
            var f = new FieldArt(map);
            MeshData bush = Scenery.Bush(0);
            Planting b = f.Plants.Single(p => p.Mesh.P.Count == bush.P.Count && p.Shadow && p.Far == null && p.Spots.Count > 100 && Math.Abs(p.Mesh.P[0].X - bush.P[0].X) < 1e-9);
            Assert.That(b.Spots.All(s => map.Wood(s.X, s.Z) > .2 || f.Edge.Outside(s.X, s.Z) > 0));
            Assert.That(f.Plants.Where(p => p.Shadow && p.Spots.Count > 40).All(p => p.Far != null || p == b || p.Mesh.P.Count < 1500), "多的東西要有遠處用的簡化版");
        }
    }
}
