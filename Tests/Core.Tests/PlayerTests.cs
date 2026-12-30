using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Art;
using Zhanguo.Core;

namespace Zhanguo.Tests
{
    /// <summary>玩家的命令、鏡頭，和戰場佈置。</summary>
    [TestFixture, Parallelizable(ParallelScope.All)]
    public class PlayerTests
    {
        private static Battle NewBattle(string map = "plain") => new Battle(Army.Field("wei", "qin", map), new Dice(7).Next);
        private static List<Unit> Mine(Battle w) => w.Units.Where(u => u.Side == 0).ToList();

        [Test]
        public void Group_move_keeps_the_relative_positions()
        {
            Battle w = NewBattle();
            List<Unit> us = Mine(w).Take(3).ToList();
            double before = M.Hyp(us[0].Cx - us[1].Cx, us[0].Cz - us[1].Cz);
            Orders.Move(w, us, 10, 0, false);
            Assert.That(M.Hyp(us[0].Goal.Value.X - us[1].Goal.Value.X, us[0].Goal.Value.Z - us[1].Goal.Value.Z), Is.EqualTo(before).Within(1e-3));
            Assert.That(us.Average(u => u.Goal.Value.X), Is.EqualTo(10).Within(1e-6));
        }

        [Test]
        public void Queued_moves_are_visited_in_order()
        {
            Battle w = NewBattle();
            Unit u = Mine(w)[0];
            var us = new List<Unit> { u };
            Orders.Move(w, us, 0, 30, false);
            Orders.Move(w, us, 20, 30, true);
            Assert.That(u.Goal.Value.X, Is.EqualTo(0).Within(1e-6));
            Assert.That(u.Queue.Count, Is.EqualTo(1));
            for (int i = 0; i < 30 * 60 && u.Queue.Count > 0; i++) w.Step();
            Assert.That(u.Goal.Value.X, Is.EqualTo(20).Within(1e-6));
        }

        [Test]
        public void Line_puts_shooters_behind_and_the_general_last()
        {
            Battle w = NewBattle();
            List<Unit> us = Mine(w);
            List<LineSlot> plan = Orders.Line(us, -60, 60, 60, 60);
            Assert.That(plan.Count, Is.EqualTo(us.Count));
            // 由西向東拉線，隊伍面向北方，也就是 z 小的那邊
            Assert.That(M.Sin(plan[0].A), Is.LessThan(-.99));
            double front = plan.Where(p => !Orders.Shooter(p.U) && p.U.General == null).Max(p => p.Z), shots = plan.Where(p => Orders.Shooter(p.U)).Min(p => p.Z), lead = plan.Single(p => p.U.General != null).Z;
            Assert.That(front, Is.LessThan(shots));
            Assert.That(plan.Where(p => p.U.General == null).Max(p => p.Z), Is.LessThan(lead));
            Assert.That(Orders.Line(us, 0, 0, 1, 1), Is.Null);
        }

        [Test]
        public void Camera_never_sinks_into_the_ground_and_picks_what_it_looks_at()
        {
            foreach (string id in Map.All.Keys)
            {
                Map map = Map.All[id];
                for (int i = 0; i < 40; i++)
                {
                    var c = new CameraRig { X = Math.Sin(i * 1.7) * 90, Z = Math.Cos(i * 2.3) * 90, D = 5 + i * 4, Yaw = i, Tilt = Math.Sin(i) * .5 };
                    c.Place(map, out double x, out double y, out double z, out double look);
                    Assert.That(y, Is.GreaterThan(map.Height(x, z) + 1));
                    double dx = c.X - x, dy = map.Height(c.X, c.Z) - y, dz = c.Z - z, l = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                    if (l < 6 || !CameraRig.Ground(map, x, y, z, dx / l, dy / l, dz / l, out double gx, out double gz)) continue;
                    Assert.That(map.Height(gx, gz), Is.EqualTo(y + dy / l * M.Hyp(gx - x, gz - z) / Math.Max(1e-6, M.Hyp(dx, dz) / l)).Within(.6), $"{id} {i}");
                }
            }
        }

        [TestCase("maling"), TestCase("plain"), TestCase("pass"), TestCase("river")]
        public void Field_art_is_complete(string id)
        {
            var f = new FieldArt(Map.All[id]);
            Assert.That(f.Stray, Is.Zero, "界內的樹只能長在樹林裡");
            Assert.That(f.Land.P.All(p => !double.IsNaN(p.Y)));
            Assert.That(f.Land.N.All(n => n.Y > 0), "地面要朝上");
            Assert.That(f.Border.N.All(n => n.Y > 0) && f.Ruts.N.All(n => n.Y > 0));
            Assert.That(f.Water?.N.All(n => n.Y > 0) ?? id != "river");
            Assert.That(f.Plants.Where(p => p.Grass).Sum(p => p.Spots.Count), Is.GreaterThan(15000));
            Assert.That(f.Plants.Count(p => p.Shadow && p.Spots.Count > 0), Is.GreaterThanOrEqualTo(8));
        }
    }
}
