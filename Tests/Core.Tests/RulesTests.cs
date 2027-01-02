using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;
using Zhanguo.Core;

namespace Zhanguo.Tests
{
    /// <summary>規則要和網頁版一致。</summary>
    [TestFixture, Parallelizable(ParallelScope.All)]
    public class RulesTests
    {
        [Test]
        public void Deployment_keeps_the_web_version_order()
        {
            foreach (JsonElement a in Golden.Data.GetProperty("armies").EnumerateArray())
            {
                string id = a.GetProperty("id").GetString();
                int budget = a.GetProperty("budget").GetInt32();
                var picks = a.GetProperty("picks").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetInt32());
                List<Squad> units = Army.Deploy(id, 0, picks).Units;
                JsonElement[] wu = a.GetProperty("units").EnumerateArray().ToArray();
                Assert.That(units.Count, Is.EqualTo(wu.Length));
                for (int i = 0; i < wu.Length; i++)
                {
                    Assert.That($"{units[i].Type} {units[i].Name} {units[i].N} {units[i].Files}", Is.EqualTo($"{wu[i][0]} {wu[i][1].GetString().TrimEnd(Numbers)} {wu[i][2]} {wu[i][3]}".Replace("刀兵", "短兵")));      // 網頁版凍結了，還叫舊名、還有編號
                    if (!Units.Types[units[i].Type].Cav) for (int j = 0; j < i; j++)      // 士兵站得比網頁版密，位置不同，但誰在左、誰在前要一樣
                    {
                        if (Units.Types[units[j].Type].Cav) continue;      // 車騎在兩翼，前後排數和步兵無關
                        double dx = wu[i][4].GetDouble() - wu[j][4].GetDouble(), dz = wu[i][5].GetDouble() - wu[j][5].GetDouble();
                        if (Math.Abs(dx) > 8) Assert.That(Math.Sign(units[i].Dx - units[j].Dx), Is.EqualTo(Math.Sign(dx)), $"{id} {units[i].Name} {units[j].Name}");
                        if (Math.Abs(dz) > 8) Assert.That(Math.Sign(units[i].Z - units[j].Z), Is.EqualTo(Math.Sign(dz)), $"{id} {units[i].Name} {units[j].Name}");
                    }
                }
            }
        }

        private static readonly char[] Numbers = "一二三四五六七八九十".ToCharArray();

        /// <summary>牌上的名牌只放得下兩個字，同一種兵有好幾隊也不編號；要分辨哪一隊看牌角的數字鍵。</summary>
        [Test]
        public void Units_are_not_numbered()
        {
            var plans = States.Order.SelectMany(s => new[] { Army.Deploy(s, 0, Army.AutoPicks(s, 1800)), Army.Deploy(s, 1, new Dictionary<string, int> { ["ji"] = 3, [States.All[s].Elite] = 4 }) }).Concat(Army.Maling().Armies);
            foreach (Squad u in plans.SelectMany(p => p.Units))
            {
                Assert.That(u.Name.IndexOfAny(Numbers), Is.LessThan(0), u.Name);
                Assert.That(u.Name.Length, Is.EqualTo(2), u.Name);
            }
        }

        /// <summary>遊戲本身不給亂數；測試都有給，所以要特別驗一次不給也能打。</summary>
        [Test]
        public void Battle_runs_without_a_given_random()
        {
            foreach (Scenario sc in new[] { Army.Maling(), Army.Field("wei", "qin", "plain", 1500, null) })
            {
                var w = new Battle(sc);
                Assert.That(w.Men.Select(m => m.Cd).Distinct().Count(), Is.GreaterThan(100), "每個人出手的時機要錯開");
                for (int i = 0; i < 60; i++) w.Step();
                Assert.That(w.T, Is.GreaterThan(1.9));
            }
        }

        /// <summary>戰國步兵近身用劍，環首刀到漢代才普及，所以兵種叫短兵，介面上不能再出現刀。</summary>
        [Test]
        public void No_unit_carries_a_knife_from_the_wrong_century()
        {
            Assert.That(Units.Types["dao"].Name, Is.EqualTo("短兵"));
            foreach (string s in Units.Types.Values.Select(t => t.Name).Concat(Units.About.Values).Concat(States.All.Values.Select(x => x.Text))) Assert.That(s, Does.Not.Contain("刀"));
        }

        /// <summary>預設編制：不超支、錢花得差不多、盾戟短兵都有、有特色兵，中檔以上至少兩隊弩。</summary>
        [Test]
        public void Default_armies_are_balanced_and_spend_the_money([Values(1000, 1500, 1800)] int budget, [ValueSource(typeof(States), nameof(States.Order))] string id)
        {
            Dictionary<string, int> p = Army.AutoPicks(id, budget);
            int cost = p.Sum(e => e.Value * Units.Cost[e.Key].Hire), bows = p.Sum(e => Units.Types[e.Key].Archer && !Units.Types[e.Key].Cav ? e.Value : 0);
            Assert.That(cost, Is.InRange(budget * (budget > 1500 ? .8 : .88), budget));
            Assert.That(p.Values.Sum(), Is.LessThanOrEqualTo(Army.MaxUnits));
            foreach (string t in new[] { "dun", "ji", "dao", "nu", States.All[id].Elite }) Assert.That(p[t], Is.GreaterThan(0), t);
            if (budget >= 1500) Assert.That(bows, Is.GreaterThanOrEqualTo(2));
        }

        /// <summary>楚軍靠犀甲兵。以前一隊 200 金，1,500 金只帶得了三隊，對上其他六國只贏三成四；至少要帶得了四隊。</summary>
        [Test]
        public void Chu_can_afford_a_core_of_rhino_armour() => Assert.That(Army.AutoPicks("chu", 1500)["xijia"], Is.GreaterThanOrEqualTo(4));

        /// <summary>中檔軍費每國都帶得了三隊特色兵；差幾十金就少一隊重複的一般兵，不是少一隊特色兵。</summary>
        [Test]
        public void Every_realm_brings_three_squads_of_its_own([ValueSource(typeof(States), nameof(States.Order))] string id) =>
            Assert.That(Army.AutoPicks(id, 1500)[States.All[id].Elite], Is.GreaterThanOrEqualTo(3));

        [Test]
        public void Terrain_matches_the_web_version()
        {
            foreach (JsonElement h in Golden.Data.GetProperty("heights").EnumerateArray())
            {
                Map map = Map.All[h[0].GetString()];
                double x = h[1].GetDouble(), z = h[2].GetDouble();
                if (map.Id != "maling" && (Math.Abs(x) > 130 || Math.Abs(z) > 150)) continue;      // 自由會戰的地圖放大了，中間這一塊才和網頁版相同
                Assert.That(map.Height(x, z), Is.EqualTo(h[3].GetDouble()).Within(1e-4), $"{map.Id} {x} {z}");
                Assert.That(map.Wood(x, z), Is.EqualTo(h[4].GetDouble()).Within(1e-4), $"{map.Id} {x} {z}");
            }
        }

        /// <summary>電腦對電腦，每種戰場都要打得完，過程中不能有人跑到界外或算出壞數字。</summary>
        [TestCase("maling"), TestCase("wei-qin-plain"), TestCase("zhao-chu-river"), TestCase("yan-han-pass")]
        public void Battles_come_to_an_end(string name)
        {
            string[] n = name.Split('-');
            var w = new Battle(name == "maling" ? Army.Maling() : Army.Field(n[0], n[1], n[2]), new Dice(20260101).Next);
            if (w.Sc.Field) w.Appoint(0, new Commander(w, 0, Skill.Hard));
            Bounds2 b = w.Sc.Bounds;
            while (w.Won == null && w.T < 900)
            {
                w.Step();
                w.Events.Clear();
                if (name == "maling" && w.Tick == 900) w.Spring(true);
                if (name == "maling" && w.Tick == 1200) Orders.AllOut(w);
                if (w.Tick % 60 != 0) continue;
                foreach (Man m in w.Men)
                {
                    Assert.That(double.IsNaN(m.X + m.Z + m.A + m.H + m.Hp), Is.False);
                    if (w.Sc.Field && !m.U.Rout) Assert.That(m.X >= b.X0 && m.X <= b.X1 && m.Z >= b.Z0 && m.Z <= b.Z1, $"{m.U.Name} 出界");
                }
            }
            TestContext.Out.WriteLine($"{name}：{w.T:F0} 秒、陣亡 {w.Kills[1]}/{w.Kills[0]}");
            Assert.That(w.Won, Is.Not.Null, "十五分鐘還沒打完");
        }
    }
}
