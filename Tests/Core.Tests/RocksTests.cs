using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Art;
using Zhanguo.Core;

namespace Zhanguo.Tests
{
    /// <summary>大岩石是實心的：人、馬、車都要繞過去，不能穿進去。</summary>
    public class RocksTests
    {
        private static readonly string[] Maps = { "plain", "pass", "river", "plain:7", "pass:7", "pass:2026", "river:2026", "pass:99" };

        [TestCaseSource(nameof(Maps))]
        public void Both_armies_meet_the_same_rocks(string key)
        {
            Rock[] all = Map.Of(key).Rocks;
            Assert.That(all.Length, Is.GreaterThan(5));
            foreach (Rock r in all) Assert.That(all.Any(o => Math.Abs(o.X + r.X) < .01 && Math.Abs(o.Z + r.Z) < .01 && Math.Abs(o.Size - r.Size) < 1e-9 && o.Kind == r.Kind), "轉半圈後對面要有一塊一樣的");
        }

        [TestCaseSource(nameof(Maps))]
        public void Rocks_keep_clear_of_the_camps_the_road_and_each_other(string key)
        {
            Map map = Map.Of(key);
            Unit[] start = new Battle(Army.Field("qin", "chu", key), () => .5).Units.ToArray();
            foreach (Rock r in map.Rocks)
            {
                Assert.That(Math.Abs(r.X - map.Track(r.Z)), Is.GreaterThan(4 + r.R), "路上不能有石頭");
                foreach (Unit u in start) foreach (Man m in u.Men) Assert.That(r.Gap(m.X, m.Z), Is.GreaterThan(u.T.Body), u.Name + " 一開始就站在石頭裡");
                if (map.HasRiver) Assert.That(map.FordAt(r.X), Is.LessThan(.1), "淺灘要空著");
                // 兩塊之間戰車過得去，才不會有走進去出不來的死角
                foreach (Rock o in map.Rocks) if (!o.Equals(r)) for (double k = -1; k <= 1; k += .25) Assert.That(r.Gap(o.X + o.Ax * o.Half * k, o.Z + o.Az * o.Half * k) - o.R, Is.GreaterThan(5.2));
            }
        }

        /// <summary>畫出來的石頭要和擋路的範圍一樣大：露出地面的部分不超出去，也不會隔空擋人。</summary>
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)] [TestCase(5)] [TestCase(6)]
        public void The_solid_part_fits_the_model(int kind)
        {
            const double size = 1.6;
            var r = new Rock(3, 5, size, .7, kind);
            MeshData m = kind < Scenery.Rocks ? Scenery.Rock(kind) : Scenery.Crag(kind - Scenery.Rocks);
            double c = Math.Cos(.7), s = Math.Sin(.7), most = -9, sink = kind < Scenery.Rocks ? .15 : size * .6;
            foreach (V3 p in m.P)
            {
                if (p.Y * size < sink + .3) continue;
                double x = 3 + (p.X * c + p.Z * s) * size, z = 5 + (-p.X * s + p.Z * c) * size, g = r.Gap(x, z);
                most = Math.Max(most, g);
            }
            Assert.That(most, Is.InRange(-.6, .35));
        }

        private static Battle March(string type, Rock r, out Unit u)
        {
            var picks = new Dictionary<string, int> { ["ji"] = 1, [type] = 1 };
            var w = new Battle(Army.Field("qin", "chu", "pass:7", 9999, picks, picks), new Dice(3).Next);
            w.Captains[1] = null;
            foreach (Unit v in w.Units) { v.Cmd = false; v.Stand = true; v.Fire = false; }
            u = w.Units.First(v => v.Side == 0 && v.Type == type && v.General == null);
            // 排在石頭正前方十五公尺，目的地在正後方十五公尺
            double fx = -r.Az, fz = r.Ax, a = Math.Atan2(fz, fx), x = r.X - fx * 16, z = r.Z - fz * 16;
            u.X = u.Cx = x; u.Z = u.Cz = z; u.A = a;
            for (int i = 0; i < u.Men.Count; i++)
            {
                Man m = u.Men[i];
                Battle.SlotPos(i, u.Men.Count, x, z, a, u.Files, u.T, out m.X, out m.Z);
                w.Map.Clear(ref m.X, ref m.Z, u.T.Body);
                m.A = a; m.Px = m.X; m.Pz = m.Z;
            }
            w.OrderMove(u, r.X + fx * 16, r.Z + fz * 16, a);
            return w;
        }

        [TestCase("ji")] [TestCase("qi")] [TestCase("che")]
        public void Nobody_walks_through_a_rock(string type)
        {
            Map map = Map.Of("pass:7");
            Rock r = map.Rocks.Where(q => q.Kind >= 4 && Math.Abs(q.X) < 200).OrderByDescending(q => q.Half).First();
            Battle w = March(type, r, out Unit u);
            double worst = 9;
            for (int t = 0; t < 30 * 45; t++)
            {
                w.Step();
                foreach (Man m in u.Men) foreach (Rock q in map.Rocks) worst = Math.Min(worst, q.Gap(m.X, m.Z) - u.T.Body);
            }
            Assert.That(worst, Is.GreaterThan(-.02), "有人穿進石頭裡");
            // 都繞過去了，而且站定不動
            int late = 0;
            var was = u.Men.Select(m => (m.X, m.Z)).ToList();
            for (int i = 0; i < u.Men.Count; i++)
            {
                Battle.SlotPos(i, u.Men.Count, u.X, u.Z, u.A, u.Files, u.T, out double x, out double z);
                if (M.Hyp(x - u.Men[i].X, z - u.Men[i].Z) > 6 + u.T.Body) late++;
            }
            Assert.That(late, Is.LessThanOrEqualTo(u.Men.Count / 20), "有人卡在石頭後面");
            for (int t = 0; t < 60; t++) w.Step();
            Assert.That(u.Men.Select((m, i) => M.Hyp(m.X - was[i].X, m.Z - was[i].Z)).Max(), Is.LessThan(.6), "到了還在滑來滑去");
        }

        [Test]
        public void Every_rock_that_blocks_is_drawn()
        {
            foreach (string key in new[] { "pass:7", "river:2026" })
            {
                var art = new FieldArt(Map.Of(key));
                foreach (Rock r in art.Map.Rocks) Assert.That(art.Plants.Any(p => p.Spots.Any(s => s.X == r.X && s.Z == r.Z && s.Size == r.Size)), $"{r.X} {r.Z}");
                // 界內其他的石頭都要小到踩得過去
                foreach (Planting p in art.Plants)
                    foreach (int v in Enumerable.Range(0, Scenery.Rocks))
                        if (p.Mesh.P.Count == Scenery.Rock(v).P.Count && p.Mesh.P[0].Equals(Scenery.Rock(v).P[0]))
                            foreach (Spot s in p.Spots) if (art.Edge.Outside(s.X, s.Z) < 0 && !art.Map.Rocks.Any(r => r.X == s.X && r.Z == s.Z)) Assert.That(s.Size, Is.LessThan(.5));
            }
        }
    }
}
