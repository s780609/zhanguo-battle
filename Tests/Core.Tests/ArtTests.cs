using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;
using Zhanguo.Art;

namespace Zhanguo.Tests
{
    [TestFixture]
    public class ArtTests
    {
        private static MeshData Make(string name)
        {
            int v = name[name.Length - 1] - '0';
            if (name.StartsWith("pine")) return Props.Pine(v);
            if (name.StartsWith("rock")) return Props.Rock(v);
            if (name.StartsWith("leaf")) return Props.Leaf(v);
            if (name == "grass") return Props.Grass();
            if (name == "flower") return Props.Flower();
            if (name == "hills") return Props.Hills(0x94845f, 5);
            string[] n = name.Split('-');
            return Soldiers.Build(n[0] == "lead" ? "qi" : n[0], n[1], n[0] == "lead");
        }

        /// <summary>每個模型的頂點數、座標、顏色、關節都要和網頁版相同。武卒改用 Blender 模型，天空球的頂點排法不同，不比。</summary>
        [Test]
        public void Models_match_the_web_version()
        {
            foreach (JsonProperty g in Golden.Data.GetProperty("meshes").EnumerateObject().Where(g => g.Name != "wuzu-wei" && g.Name != "sky"))
            {
                MeshData m = Make(g.Name);
                double Sum(int n, Func<int, double> f) { double q = 0; for (int i = 0; i < n; i++) q += f(i) * (1 + i % 7); return q; }
                void Same(string what, int k, double got) => Assert.That(got, Is.EqualTo(g.Value.GetProperty(what)[k].GetDouble()).Within(.1), $"{g.Name} {what}[{k}]");
                Assert.That(m.P.Count, Is.EqualTo(g.Value.GetProperty("n").GetInt32()), g.Name);
                Same("p", 0, Sum(m.P.Count, i => m.P[i].X)); Same("p", 1, Sum(m.P.Count, i => m.P[i].Y)); Same("p", 2, Sum(m.P.Count, i => m.P[i].Z));
                Same("c", 0, Sum(m.C.Count, i => m.C[i].R)); Same("c", 1, Sum(m.C.Count, i => m.C[i].G)); Same("c", 2, Sum(m.C.Count, i => m.C[i].B));
                Same("j", 0, Sum(m.Joint.Count, i => m.Joint[i].J.X)); Same("j", 1, Sum(m.Joint.Count, i => m.Joint[i].J.Y)); Same("j", 2, Sum(m.Joint.Count, i => m.Joint[i].J.Z)); Same("j", 3, Sum(m.Joint.Count, i => m.Joint[i].Knee));
                Assert.That(Sum(m.Part.Count, i => m.Part[i]), Is.EqualTo(g.Value.GetProperty("part").GetDouble()).Within(.1), g.Name);
            }
        }

        /// <summary>近、中兩級各有三張臉，遠的看不清楚，共用一張。身體每張臉都一樣。</summary>
        [Test]
        public void Wuzu_has_three_faces_and_three_levels()
        {
            List<List<MeshData>> lods = ModelFile.Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "wuzu.bytes")));
            Assert.That(lods.Select(l => l.Count), Is.EqualTo(new[] { 3, 3, 1 }));
            Assert.That(lods[0][0].P.Count / 3, Is.InRange(18000, 26000));
            Assert.That(lods[1][0].P.Count / 3, Is.InRange(3500, 5500));
            Assert.That(lods[2][0].P.Count / 3, Is.InRange(1000, 1700));
            foreach (MeshData m in lods.SelectMany(l => l))
            {
                Assert.That(m.P.Max(p => p.Y), Is.InRange(1.9, 2.05));
                Assert.That(m.P.Min(p => p.Y), Is.InRange(-.02, .02));
                Assert.That(m.N.All(n => Math.Abs(n.Length - 1) < .05));
                foreach (int part in new[] { Part.Body, Part.LegL, Part.LegR, Part.ArmThrust, Part.ArmOff, Part.ShinL, Part.ShinR, Part.TassetL, Part.TassetR }) Assert.That(m.Part.Contains(part), $"缺零件 {part}");
            }
            foreach (List<MeshData> l in lods.Take(2))
                Assert.That(l.Select(m => Math.Round(m.P.Sum(p => p.X * p.Y), 6)).Distinct().Count(), Is.EqualTo(3), "三張臉要不一樣");
        }
    }
}
