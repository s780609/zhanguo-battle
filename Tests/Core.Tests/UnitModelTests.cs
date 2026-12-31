using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Art;
using Zhanguo.Core;

namespace Zhanguo.Tests
{
    /// <summary>各兵種的模型檔：一個檔給七國用，衣甲的顏色和頭飾由遊戲加上。</summary>
    public class UnitModelTests
    {
        private static readonly string[] AllStates = States.All.Keys.ToArray();
        private static readonly string[] Files = { "ji", "dao", "dun", "nu", "ruishi", "xijia", "jiji", "jinnu", "qi", "beidi", "qishe", "che", "lead", "bearer", "bearerqi" };

        private static byte[] OnDisk(string name)
        {
            string p = Path.Combine(AppContext.BaseDirectory, name + ".bytes");
            return File.Exists(p) ? File.ReadAllBytes(p) : null;
        }

        private static List<List<MeshData>> Real(string file, string state) => file == "lead" ? ModelFile.Load("qi", state, true, OnDisk) : ModelFile.Load(file, state, false, OnDisk);

        /// <summary>兩個三角形：一個染衣服的顏色、深淺減半，一個不染。</summary>
        private static byte[] Dyed(int crowns)
        {
            var s = new MemoryStream();
            var w = new BinaryWriter(s);
            w.Write("WUZ5".ToCharArray()); w.Write(1f); w.Write(1);
            foreach (float f in new[] { 0f, 0, 0, 0, 0 }) w.Write(f);
            w.Write(crowns);
            for (int i = 0; i < crowns; i++) foreach (float f in new[] { 0f, 1.8f, 0, 1 }) w.Write(f);
            w.Write(1); w.Write(1); w.Write(1);
            void Tri(byte dye, byte shade)
            {
                w.Write((byte)0); w.Write(dye);
                for (int k = 0; k < 3; k++)
                {
                    w.Write((short)100); w.Write((short)(k * 100)); w.Write((short)0);
                    w.Write((sbyte)0); w.Write((sbyte)127); w.Write((sbyte)0);
                    w.Write(shade); w.Write(shade); w.Write(shade);
                }
            }
            Tri(1, 64);
            w.Write(1); Tri(0, 64);
            return s.ToArray();
        }

        [Test]
        public void Cloth_takes_the_colour_of_the_state_and_the_rest_keeps_its_own()
        {
            foreach (string state in AllStates)
            {
                MeshData m = ModelFile.Load("x", state, false, _ => Dyed(0))[0][0];
                var cloth = new Rgb(Palette.Of[state].Cloth);
                Assert.That(m.C[0].R, Is.EqualTo(cloth.R / 2).Within(.01), state);
                Assert.That(m.C[0].B, Is.EqualTo(cloth.B / 2).Within(.01), state);
                Assert.That(m.C[3].R, Is.EqualTo(64 / 255.0).Within(1e-6), state);
            }
        }

        [Test]
        public void Every_state_wears_its_own_headgear()
        {
            var seen = new HashSet<string>();
            foreach (string state in AllStates)
            {
                MeshData bare = ModelFile.Load("x", state, false, _ => Dyed(0))[0][0], m = ModelFile.Load("x", state, false, _ => Dyed(1))[0][0];
                Assert.That(m.P.Count, Is.GreaterThan(bare.P.Count + 30), state);
                Assert.That(m.P.Skip(3).Take(m.P.Count - 6).Min(p => p.Y), Is.GreaterThan(1.5), state + "：頭飾不能掉到肩膀");
                Assert.That(m.Part, Is.All.EqualTo(Part.Body));
                Assert.That(seen.Add(string.Join(",", m.P.Skip(3).Take(60).Select(p => $"{p.X:F2} {p.Y:F2}"))), state + "：和別國一樣");
            }
            Assert.That(ModelFile.Load("x", "qin", false, _ => Dyed(3))[0][0].P.Count, Is.GreaterThan(ModelFile.Load("x", "qin", false, _ => Dyed(1))[0][0].P.Count * 2), "戰車上三個人都要有");
        }

        [Test]
        public void Generals_share_one_file()
        {
            var asked = new List<string>();
            ModelFile.Load("qi", "han", true, n => { asked.Add(n); return n == "lead" ? Dyed(1) : null; });
            Assert.That(asked, Is.EqualTo(new[] { "qi-han-lead", "lead" }));
        }

        [TestCaseSource(nameof(Files))]
        public void The_file_fits_the_budget(string file)
        {
            byte[] b = OnDisk(file);
            Assert.That(b, Is.Not.Null, "沒有這個檔");
            Assert.That(b.Length, Is.LessThan(2_300_000));
            int[] most = file == "che" ? new[] { 50000, 16500, 6800 } : file == "qi" || file == "beidi" || file == "qishe" || file == "lead" || file == "bearerqi" ? new[] { 26000, 7600, 3000 } : new[] { 18000, 5200, 2100 };
            List<List<MeshData>> lods = Real(file, "wei");
            Assert.That(lods.Count, Is.EqualTo(3));
            for (int i = 0; i < 3; i++) foreach (MeshData m in lods[i]) Assert.That(m.P.Count / 3, Is.InRange(400, most[i]), $"第 {i} 級");
        }

        /// <summary>武器和盾要掛在對的零件上，不然出手時不會動。</summary>
        [TestCase("ji", Part.ArmThrust)] [TestCase("dao", Part.ArmChop)] [TestCase("dun", Part.ArmChop, Part.Shield)] [TestCase("nu", Part.ArmShoot)]
        [TestCase("ruishi", Part.ArmSweep)] [TestCase("xijia", Part.ArmChop, Part.Shield)] [TestCase("jiji", Part.ArmChop, Part.Shield)] [TestCase("jinnu", Part.ArmShoot)]
        [TestCase("qi", Part.ArmThrust, Part.LegA, Part.LegB, Part.ShinA, Part.ShinB, Part.Neck)] [TestCase("beidi", Part.ArmThrust, Part.LegA, Part.Neck)]
        [TestCase("qishe", Part.ArmShoot, Part.LegB, Part.Neck)] [TestCase("lead", Part.ArmChop, Part.LegA, Part.Neck)] [TestCase("che", Part.ArmThrust, Part.ArmShoot, Part.Wheel, Part.LegA, Part.LegB, Part.Neck)]
        public void The_moving_parts_are_there(string file, params int[] parts)
        {
            foreach (List<MeshData> l in Real(file, "qin")) foreach (int p in parts) Assert.That(l[0].Part.Count(q => q == p), Is.GreaterThan(30), $"零件 {p}");
        }

        [TestCaseSource(nameof(Files))]
        public void It_stands_on_the_ground_at_the_right_size(string file)
        {
            bool horse = file == "qi" || file == "beidi" || file == "qishe" || file == "lead" || file == "bearerqi", car = file == "che";
            foreach (string state in AllStates) foreach (List<MeshData> l in Real(file, state))
            {
                Assert.That(l[0].P.Min(p => p.Y), Is.EqualTo(0).Within(.06));
                Assert.That(l[0].P.Max(p => p.Y), Is.InRange(car ? 3.2 : horse ? 2.3 : 1.75, car ? 4.6 : 4.0));
                Assert.That(l[0].P.Max(p => Math.Abs(p.Z)), Is.LessThan(car ? 1.9 : .85));
            }
        }

        /// <summary>法線要和三角形同一面，不然會黑成一塊或整片看不見。</summary>
        [TestCaseSource(nameof(Files))]
        public void Faces_and_normals_agree(string file)
        {
            foreach (List<MeshData> l in Real(file, "chu"))
            {
                MeshData m = l[0];
                int bad = 0;
                for (int i = 0; i < m.P.Count; i += 3)
                {
                    V3 a = m.P[i], b = m.P[i + 1], c = m.P[i + 2], n = m.N[i];
                    double ux = b.X - a.X, uy = b.Y - a.Y, uz = b.Z - a.Z, vx = c.X - a.X, vy = c.Y - a.Y, vz = c.Z - a.Z;
                    if ((uy * vz - uz * vy) * n.X + (uz * vx - ux * vz) * n.Y + (ux * vy - uy * vx) * n.Z < 0) bad++;
                }
                Assert.That(bad, Is.LessThan(m.P.Count / 3 * .02));
            }
        }
    }
}
