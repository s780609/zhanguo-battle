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
        public void Army_matches_the_web_version()
        {
            foreach (JsonElement a in Golden.Data.GetProperty("armies").EnumerateArray())
            {
                string id = a.GetProperty("id").GetString();
                int budget = a.GetProperty("budget").GetInt32();
                Dictionary<string, int> picks = Army.AutoPicks(id, budget);
                var want = a.GetProperty("picks").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetInt32());
                Assert.That(picks.Where(p => p.Value > 0), Is.EquivalentTo(want), $"{id} {budget}");
                List<Squad> units = Army.Deploy(id, 0, picks).Units;
                JsonElement[] wu = a.GetProperty("units").EnumerateArray().ToArray();
                Assert.That(units.Count, Is.EqualTo(wu.Length));
                for (int i = 0; i < wu.Length; i++)
                {
                    Assert.That($"{units[i].Type} {units[i].Name} {units[i].N} {units[i].Files}", Is.EqualTo($"{wu[i][0]} {wu[i][1]} {wu[i][2]} {wu[i][3]}"));
                    Assert.That(units[i].Dx, Is.EqualTo(wu[i][4].GetDouble()).Within(1e-4));
                    Assert.That(units[i].Z, Is.EqualTo(wu[i][5].GetDouble()).Within(1e-4));
                }
            }
        }

        [Test]
        public void Terrain_matches_the_web_version()
        {
            foreach (JsonElement h in Golden.Data.GetProperty("heights").EnumerateArray())
            {
                Map map = Map.All[h[0].GetString()];
                double x = h[1].GetDouble(), z = h[2].GetDouble();
                Assert.That(map.Height(x, z), Is.EqualTo(h[3].GetDouble()).Within(1e-4), $"{map.Id} {x} {z}");
                Assert.That(map.Wood(x, z), Is.EqualTo(h[4].GetDouble()).Within(1e-4), $"{map.Id} {x} {z}");
            }
        }

        /// <summary>同一串亂數走同樣的步數：每隊的位置和人數、用掉的亂數個數都要相同。</summary>
        [TestCase("maling"), TestCase("wei-qin-plain"), TestCase("zhao-chu-river"), TestCase("yan-han-pass")]
        public void Battle_follows_the_web_version_step_by_step(string name)
        {
            JsonElement g = Golden.Data.GetProperty("battles").EnumerateArray().First(b => b.GetProperty("name").GetString() == name);
            string[] n = name.Split('-');
            var dice = new Dice(20260101);
            var w = new Battle(name == "maling" ? Army.Maling() : Army.Field(n[0], n[1], n[2]), dice.Next);
            Dictionary<int, JsonElement> marks = g.GetProperty("marks").EnumerateArray().ToDictionary(m => m.GetProperty("tick").GetInt32());
            while (w.Won == null && w.Tick < 30 * 900)
            {
                w.Step();
                if (name == "maling" && w.Tick == 900) w.Spring(true);
                w.Events.Clear();
                if (!marks.TryGetValue(w.Tick, out JsonElement m)) continue;
                Assert.That(dice.Seed, Is.EqualTo(m.GetProperty("seed").GetInt64()), $"第 {w.Tick} 步用掉的亂數不同");
                JsonElement[] units = m.GetProperty("units").EnumerateArray().ToArray();
                for (int i = 0; i < units.Length; i++)
                {
                    Assert.That(w.Units[i].Cx, Is.EqualTo(units[i][0].GetDouble()).Within(2e-6), $"第 {w.Tick} 步 {w.Units[i].Name}");
                    Assert.That(w.Units[i].Cz, Is.EqualTo(units[i][1].GetDouble()).Within(2e-6), $"第 {w.Tick} 步 {w.Units[i].Name}");
                    Assert.That(w.Units[i].Men.Count, Is.EqualTo(units[i][2].GetInt32()));
                }
            }
            JsonElement kills = g.GetProperty("kills");
            TestContext.Out.WriteLine($"{name}：{w.T:F0} 秒、陣亡 {w.Kills[1]}/{w.Kills[0]}；網頁版 {g.GetProperty("seconds")} 秒、{kills[1]}/{kills[0]}");
            Assert.That(w.Won, Is.EqualTo(g.GetProperty("won").GetBoolean()));
            Assert.That(w.T, Is.EqualTo(g.GetProperty("seconds").GetDouble()).Within(.51));
            Assert.That(w.Kills, Is.EqualTo(new[] { kills[0].GetInt32(), kills[1].GetInt32() }));
            Assert.That(w.Shots, Is.EqualTo(g.GetProperty("shots").GetInt32()));
        }
    }
}
