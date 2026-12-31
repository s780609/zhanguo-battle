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
            for (int v = 0; v < Scenery.Crags; v++) yield return ("crag" + v, Scenery.Crag(v), Scenery.Crag(v, true));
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

        /// <summary>疊起來的岩塊，每一塊都要落到地面，不能懸空露出底。</summary>
        [Test]
        public void Crags_rest_on_the_ground()
        {
            for (int v = 0; v < Scenery.Crags; v++)
                foreach (bool far in new[] { false, true })
                {
                    MeshData m = Scenery.Crag(v, far);
                    for (int i = 0; i < m.P.Count; i += 3)
                        if (m.N[i].Y < -.95) Assert.That((m.P[i].Y + m.P[i + 1].Y + m.P[i + 2].Y) / 3, Is.LessThan(.1), $"crag{v}");
                }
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

        /// <summary>白樹上的字貼在樹幹表面：從正前方看過去，樹幹不會蓋住字，字也不會懸在半空。</summary>
        [Test]
        public void The_words_on_the_white_tree_lie_on_the_trunk([Values] bool south)
        {
            MeshData t = Scenery.White();
            double Trunk(double x, double y)      // 從正前方射一條線，碰到樹幹的哪裡
            {
                double best = double.NegativeInfinity;
                for (int i = 0; i < 9 * 4 * 6; i += 3)
                {
                    V3 a = t.P[i], b = t.P[i + 1], c = t.P[i + 2];
                    double d = (b.Y - c.Y) * (a.X - c.X) + (c.X - b.X) * (a.Y - c.Y);
                    if (Math.Abs(d) < 1e-9) continue;
                    double u = ((b.Y - c.Y) * (x - c.X) + (c.X - b.X) * (y - c.Y)) / d, v = ((c.Y - a.Y) * (x - c.X) + (a.X - c.X) * (y - c.Y)) / d;
                    if (u < -1e-9 || v < -1e-9 || u + v > 1 + 1e-9) continue;
                    double z = u * a.Z + v * b.Z + (1 - u - v) * c.Z;
                    best = Math.Max(best, south ? z : -z);
                }
                return best;
            }
            for (double x = -Scenery.WritingWide / 2; x <= Scenery.WritingWide / 2; x += .037)
                for (double y = Scenery.WritingFoot; y <= Scenery.WritingFoot + Scenery.WritingHigh; y += .11)
                    Assert.That(Scenery.Bole(x, y, south) - Trunk(x, y), Is.InRange(.004, .05), $"離地 {y:F2} 公尺、離中線 {x:F2} 公尺");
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

        private static readonly Dictionary<string, FieldArt> Made = new Dictionary<string, FieldArt>();
        private static FieldArt Art(string id) => Made.TryGetValue(id, out FieldArt f) ? f : Made[id] = new FieldArt(Map.All[id]);

        /// <summary>營寨、村子、城牆只能在界外：放在界內，玩家會以為是障礙物。</summary>
        [TestCase("plain"), TestCase("pass"), TestCase("river"), TestCase("maling")]
        public void Landmarks_stay_outside_and_stand_on_the_ground(string id)
        {
            FieldArt f = Art(id);
            MeshData m = f.Marks;
            Assert.That(m.P.Count / 3, Is.InRange(800, 60000));
            Assert.That(m.P.All(p => f.Edge.Outside(p.X, p.Z) > 5));
            Assert.That(m.P.All(p => !double.IsNaN(p.X + p.Y + p.Z)));
            for (int i = 0; i < m.P.Count; i += 3) Assert.That(Math.Min(m.P[i].Y, Math.Min(m.P[i + 1].Y, m.P[i + 2].Y)) - f.Rise(m.P[i].X, m.P[i].Z), Is.LessThan(24), "不能飄在空中");
        }

        /// <summary>伏兵從坡上直衝到路上，那條路上不能有大岩塊，不然人會從石頭裡穿出來。</summary>
        [Test]
        public void Crags_leave_the_ambush_a_clear_way_down()
        {
            FieldArt f = Art("maling");
            var hidden = new Battle(Army.Maling(), () => .5).Men.Where(m => m.U.Side == 0).ToList();
            var crags = f.Plants.Where(p => Enumerable.Range(0, Scenery.Crags).Any(v => p.Mesh.P.Count == Scenery.Crag(v).P.Count && p.Mesh.P[0].Equals(Scenery.Crag(v).P[0]))).SelectMany(p => p.Spots).ToList();
            Assert.That(crags.Count, Is.GreaterThan(20));
            foreach (Spot c in crags)
                Assert.That(hidden.Any(m => Math.Abs(m.Z - c.Z) < 1.5 + 2 * c.Size && Math.Sign(m.X - f.Map.Road(m.Z)) == Math.Sign(c.X - f.Map.Road(c.Z))), Is.False, $"{c.X:F0},{c.Z:F0}");
        }

        /// <summary>地面的點打散過，但不能裂開，也不能離規則用的高度太遠，不然腳會懸空或陷進土裡。</summary>
        [TestCase("plain"), TestCase("pass"), TestCase("river"), TestCase("maling")]
        public void The_ground_has_no_cracks_and_follows_the_rules_height(string id)
        {
            FieldArt f = Art(id);
            var edges = new Dictionary<(double, double, double, double), int>();
            MeshData m = f.Land;
            double off = 0, worst = 0;
            int inside = 0;
            for (int i = 0; i < m.P.Count; i += 3)
            {
                V3 c = (m.P[i] + m.P[i + 1] + m.P[i + 2]) * (1 / 3.0);
                Assert.That(m.N[i].Y, Is.GreaterThan(.05), "地面不能翻過去");
                if (f.Edge.Outside(c.X, c.Z) < -4)
                {
                    double d = Math.Abs(c.Y - f.Map.Height(c.X, c.Z));
                    off += d; inside++; worst = Math.Max(worst, d);
                }
                for (int k = 0; k < 3; k++)
                {
                    V3 a = m.P[i + k], b = m.P[i + (k + 1) % 3];
                    var key = a.X < b.X || (a.X == b.X && a.Z < b.Z) ? (a.X, a.Z, b.X, b.Z) : (b.X, b.Z, a.X, a.Z);
                    edges[key] = edges.TryGetValue(key, out int n) ? n + 1 : 1;
                }
            }
            Assert.That(off / inside, Is.LessThan(.06));
            Assert.That(worst, Is.LessThan(.6));
            // 只有最外圈，以及細格和粗格交界（同一條直線上）的邊可以只用一次
            foreach (var e in edges.Where(e => e.Value == 1))
                Assert.That(Math.Abs(e.Key.Item1 - e.Key.Item3) < 1e-9 || Math.Abs(e.Key.Item2 - e.Key.Item4) < 1e-9, $"{e.Key} 有裂縫");
            Assert.That(edges.Values.Max(), Is.LessThanOrEqualTo(2));
        }

        /// <summary>地面記著哪裡長草：路上是土，野地是草。著色器靠它畫紋理。</summary>
        [Test]
        public void The_ground_knows_grass_from_dirt()
        {
            FieldArt f = Art("plain");
            double Mean(Func<V3, bool> at) => 1 - f.Land.P.Select((p, i) => (p, i)).Where(q => at(q.p)).Average(q => f.Land.Sway[q.i]);
            Assert.That(Mean(p => Math.Abs(p.X - 9 * Math.Sin(p.Z / 40)) < 1.5), Is.LessThan(.35));
            Assert.That(Mean(p => Math.Abs(p.X - 9 * Math.Sin(p.Z / 40)) > 20 && f.Edge.Outside(p.X, p.Z) < 0), Is.GreaterThan(.8));
        }

        /// <summary>水面記著水深：河心深、淺灘淺、碰到岸是零，泡沫才會沿著真正的水邊。</summary>
        [Test]
        public void The_water_knows_its_depth()
        {
            FieldArt f = Art("river");
            MeshData w = f.Water;
            double Depth(Func<V3, bool> at) => w.P.Select((p, i) => (p, i)).Where(q => at(q.p)).Average(q => w.Sway[q.i]) * FieldArt.Deepest;
            Assert.That(Depth(p => Math.Abs(p.X) < 5 && Math.Abs(p.Z - f.Map.River(p.X)) < 2), Is.GreaterThan(1.3));
            Assert.That(Depth(p => Math.Abs(p.X - 44) < 5 && Math.Abs(p.Z - f.Map.River(p.X)) < 2), Is.InRange(.15, .6));
            Assert.That(Depth(p => Math.Abs(p.Z - f.Map.River(p.X)) > 14), Is.LessThan(.01));
        }

        [Test]
        public void The_river_runs_on_beyond_the_field()
        {
            FieldArt f = Art("river");
            foreach (double x in new[] { -320.0, -285, 285, 320 }) Assert.That(f.Rise(x, f.Map.River(x)), Is.LessThan(-1));
            foreach (double x in new[] { -120.0, 0, 77 }) Assert.That(f.Rise(x, 40), Is.EqualTo(f.Map.Height(x, 40)));
        }

        [Test]
        public void Mountains_ring_the_horizon()
        {
            foreach (string id in new[] { "plain", "maling" })
            {
                MeshData h = Art(id).Hills;
                Assert.That(h.P.All(p => M.Hyp(p.X, p.Z) > 255), "不能壓到戰場");
                for (int a = 0; a < 36; a++) Assert.That(h.P.Any(p => Math.Abs(Math.IEEERemainder(Math.Atan2(p.Z, p.X) - a * Math.PI / 18, Math.PI * 2)) < .12 && p.Y > 15), $"{id} {a * 10} 度沒有山");
            }
        }
    }
}
