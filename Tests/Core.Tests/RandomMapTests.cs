using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Art;
using Zhanguo.Core;

namespace Zhanguo.Tests
{
    /// <summary>自由會戰的地圖每場隨機產生：同一個種子是同一張，兩軍面對的地形一樣。</summary>
    public class RandomMapTests
    {
        private static readonly string[] Kinds = { "plain", "pass", "river" };
        private static IEnumerable<Map> Some(string kind, int n = 60) => Enumerable.Range(1, n).Select(i => Map.Of($"{kind}:{i * 7919}"));

        [Test]
        public void The_same_seed_gives_the_same_map_and_another_seed_a_different_one([Values("plain", "pass", "river")] string kind)
        {
            Assert.That(Map.Of(kind + ":5"), Is.SameAs(Map.Of(kind + ":5")), "同一張不能重做，不然選單每按一下都要重新載入");
            Assert.That(Some(kind).Select(m => string.Join(" ", m.Woods.Select(g => $"{g.X:F0},{g.Z:F0}"))).Distinct().Count(), Is.EqualTo(60));
            Assert.That(Some(kind).All(m => m.Id == kind));
            Assert.That(Map.Of(kind), Is.SameAs(Map.All[kind]), "沒有種子就是原本的地圖");
        }

        [Test]
        public void Any_ground_draws_from_all_three_kinds()
        {
            var n = Some("any", 90).GroupBy(m => m.Id).ToDictionary(g => g.Key, g => g.Count());
            foreach (string k in Kinds) Assert.That(n[k], Is.GreaterThan(15), k);
        }

        /// <summary>繞中心轉半圈要一樣：樹林、淺灘、河道完全相同，高低也一樣。</summary>
        [Test]
        public void Both_armies_face_the_same_ground([Values("plain", "pass", "river")] string kind)
        {
            foreach (Map m in Some(kind))
            {
                foreach (Grove g in m.Woods) Assert.That(m.Woods.Any(o => o.X == -g.X && o.Z == -g.Z && o.Rx == g.Rx && o.Rz == g.Rz), m.Key);
                for (int i = 0; i < 400; i++)
                {
                    double x = (i * 37 % 520) - 260, z = i * 1.5 - 300;
                    Assert.That(m.Height(x, z), Is.EqualTo(m.Height(-x, -z)).Within(1e-6), $"{m.Key} {x},{z}");
                    if (m.HasRiver) { Assert.That(m.River(x), Is.EqualTo(-m.River(-x)).Within(1e-9)); Assert.That(m.FordAt(x), Is.EqualTo(m.FordAt(-x)).Within(1e-9)); }
                }
            }
        }

        [Test]
        public void Woods_leave_the_armies_the_road_and_the_river_alone([Values("plain", "pass", "river")] string kind)
        {
            foreach (Map m in Some(kind))
            {
                Assert.That(m.Woods.Count(g => Math.Abs(g.X) > 130 || Math.Abs(g.Z) > 150), Is.GreaterThanOrEqualTo(4), m.Key);
                foreach (Grove g in m.Woods) Assert.That(Math.Abs(g.X) + g.Rx < Map.FieldX && Math.Abs(g.Z) + g.Rz < Map.FieldZ, m.Key);
                for (double z = -200; z <= 200; z += 4)
                {
                    Assert.That(m.Wood(m.Track(z), z), Is.LessThan(.01), $"{m.Key} 路上有樹 {z}");
                    if (Math.Abs(z) > 58 && Math.Abs(z) < 165) for (double x = -84; x <= 84; x += 6) Assert.That(m.Wood(x, z), Is.LessThan(.01), $"{m.Key} 起始位置有樹 {x},{z}");
                }
                if (m.HasRiver) for (double x = -256; x < 257; x += 4) Assert.That(m.Wood(x, m.River(x)), Is.LessThan(.01), m.Key);
            }
        }

        /// <summary>起始的地方要平，坡再陡也要走得上去；只有狹道的山才是擋路用的。</summary>
        [Test]
        public void Hills_are_walkable([Values("plain", "river")] string kind)
        {
            foreach (Map m in Some(kind))
                for (int i = 0; i < 4000; i++)
                {
                    double x = i * 61 % 500 - 250, z = i * 97 % 580 - 290;
                    if (m.HasRiver && Math.Abs(z - m.River(x)) < 18) continue;
                    double steep = M.Hyp(m.Height(x + 1, z) - m.Height(x - 1, z), m.Height(x, z + 1) - m.Height(x, z - 1)) / 2;
                    Assert.That(steep, Is.LessThan(.42), $"{m.Key} {x},{z}");
                }
        }

        [Test]
        public void Every_pass_has_a_way_through_the_middle_and_a_long_way_round()
        {
            foreach (Map m in Some("pass"))
            {
                double Top(double x) => Enumerable.Range(-75, 151).Max(z => m.Height(x, z));
                Assert.That(Top(0), Is.LessThan(3), m.Key);
                Assert.That(m.Gaps.Length, Is.GreaterThanOrEqualTo(2));
                foreach (double g in m.Gaps) { Assert.That(Top(g), Is.LessThan(3.5), m.Key); Assert.That(Math.Abs(g) < 235 && Math.Abs(g) > 80, m.Key); }
                Assert.That(Enumerable.Range(40, 210).Max(x => Top(x)), Is.GreaterThan(9), m.Key);
            }
        }

        [Test]
        public void Every_river_can_be_crossed_near_and_far()
        {
            foreach (Map m in Some("river"))
            {
                Assert.That(m.Fords.Min(x => Math.Abs(x)), Is.LessThan(75), m.Key);
                Assert.That(m.Fords.Any(x => x > 130) && m.Fords.Any(x => x < -130), m.Key);
                foreach (double x in m.Fords) Assert.That(m.Deep(x, m.River(x)), Is.Zero, m.Key);
                Assert.That(Enumerable.Range(-250, 500).Count(x => m.Deep(x, m.River(x)) > .9), Is.GreaterThan(200), "還是要有深水");
                for (double x = -260; x < 260; x += 3) Assert.That(Math.Abs(m.River(x)), Is.LessThan(16), m.Key);
            }
        }

        [Test]
        public void The_menu_says_what_this_map_is_like([Values("plain", "pass", "river")] string kind)
        {
            Assert.That(Some(kind).All(m => m.Text.Length > 12 && m.Text.EndsWith("。")));
            Assert.That(Some(kind).Select(m => m.Text).Distinct().Count(), Is.GreaterThan(5), "要說得出這一張的特點");
        }

        /// <summary>畫面也要跟著地圖走：石頭、路、水都在對的地方，量也不能失控。</summary>
        [Test]
        public void Random_ground_can_be_drawn([Values("plain", "pass", "river")] string kind)
        {
            foreach (Map m in Some(kind, 2))
            {
                var p = new FieldPack(m, 4);
                Assert.That(p.Chunks.Sum(c => (long)c.Near.V.Length) + p.Land.Sum(b => (long)b.V.Length), Is.LessThan(7_500_000), m.Key);
                Assert.That(p.Art.Land.P.All(v => !double.IsNaN(v.X + v.Y + v.Z)) && p.Art.Land.C.All(c => !double.IsNaN(c.R + c.G + c.B)), m.Key);
                Assert.That(p.Art.Ruts.P.Count, Is.GreaterThan(500), m.Key);
                Assert.That(p.Art.Ruts.P.All(v => Math.Abs(v.X) < 200 && (!m.HasRiver || m.Deep(v.X, v.Z) < .5)), m.Key + " 車轍不能畫進水裡");
                Assert.That(p.Art.Marks.P.All(v => p.Art.Edge.Outside(v.X, v.Z) > 5), m.Key);
                Assert.That(p.Art.Wooded, Is.GreaterThan(150), m.Key);
            }
        }

        /// <summary>電腦對電腦，隨機的地圖上也要打得起來、打得完，不能有人跑出界或算出壞數字。</summary>
        [Test]
        public void Battles_on_random_ground_come_to_an_end([Values("plain", "pass", "river")] string kind, [Values(11, 12)] int seed)
        {
            string[] s = States.Order;
            var w = new Battle(Army.Field(s[seed % 7], s[(seed + 3) % 7], $"{kind}:{seed}"), new Random(seed).NextDouble);
            w.Appoint(0, new Commander(w, 0, Skill.Hard));
            while (w.Won == null && w.T < 900)
            {
                w.Step(); w.Events.Clear();
                if (w.T > 180 && w.Kills.Sum() == 0) Assert.Fail("三分鐘還沒打起來");      // 雙方都固守時會互等，電腦的耐心最多 140 秒（Commander.patience），再加走過去的時間
            }
            Assert.That(w.Won, Is.Not.Null, "九百秒沒分出勝負");
            Assert.That(w.Men.All(m => !double.IsNaN(m.X + m.Z + m.H) && (m.U.Rout || w.Sc.Bounds.Outside(m.X, m.Z) <= 0)));
        }
    }
}
