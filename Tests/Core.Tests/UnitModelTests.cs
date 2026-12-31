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
        private static readonly string[] Files = { "ji", "dao", "dun", "nu", "ruishi", "xijia", "jiji", "jinnu", "qi", "beidi", "qishe", "che", "lead", "guard", "bearer", "bearerqi", "nublade", "jinnublade" };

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

        /// <summary>秦軍一身玄色，主將的披風也染成玄色就認不出來，所以照原作用朱紅。</summary>
        [Test]
        public void The_general_of_qin_wears_a_red_cape()
        {
            Rgb c = ModelFile.Load("qi", "qin", true, n => n == "lead" ? Dyed(0) : null)[0][0].C[0], man = ModelFile.Load("x", "qin", false, _ => Dyed(0))[0][0].C[0];
            Assert.That(c.R, Is.GreaterThan(c.B * 2.5));
            Assert.That(man.R, Is.LessThan(man.B * 1.2));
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

        /// <summary>主將隊裡主將以外的人是親衛，穿自己的一套，不和普通騎兵混在一起。</summary>
        [Test]
        public void The_generals_men_wear_their_own_kit()
        {
            var w = new Battle(Army.Field("qin", "han", "plain"), new Random(1).NextDouble);
            foreach (Unit u in w.Units) Assert.That(ModelFile.Dress(u), Is.EqualTo(u.General != null ? "guard" : u.Type));
            Assert.That(w.Units.Count(u => ModelFile.Dress(u) == "guard"), Is.EqualTo(2));
        }

        /// <summary>這幾種模型的頭飾是原作自己的，遊戲不能再疊一頂。</summary>
        [TestCase("jinnu")] [TestCase("ruishi")] [TestCase("beidi")] [TestCase("lead")] [TestCase("guard")] [TestCase("jiji")] [TestCase("xijia")]
        public void A_model_with_its_own_headgear_gets_no_other(string file)
        {
            byte[] b = OnDisk(file);
            Assert.That(BitConverter.ToInt32(b, 12 + BitConverter.ToInt32(b, 8) * 20), Is.Zero, "頭頂的數目");
        }

        /// <summary>騎射的模型自己戴毛邊皮帽，遊戲不能再疊一頂趙國尖帽上去。</summary>
        [Test]
        public void The_horse_archer_wears_only_its_own_cap()
        {
            byte[] b = OnDisk("qishe");
            Assert.That(BitConverter.ToInt32(b, 12 + BitConverter.ToInt32(b, 8) * 20), Is.Zero, "頭頂的數目");
            foreach (List<MeshData> l in Real("qishe", "zhao"))
            {
                MeshData m = l[0];
                int fur = Enumerable.Range(0, m.P.Count).Count(i => m.P[i].Y > 2 && Math.Abs(m.P[i].Z) < .2 && m.C[i].R > .6 && m.C[i].G > .5 && m.C[i].B > .4);
                Assert.That(fur, Is.GreaterThan(60), "帽沿的毛");
                // 從正上方往下看，頭頂要整片被皮帽蓋住：減面時帽殼曾經被減到破掉，只剩一圈毛
                List<V3> head = m.P.Where(p => Math.Abs(p.X) < .3 && Math.Abs(p.Z) < .2).ToList(), crown = head.Where(p => p.Y > head.Max(q => q.Y) - .06).ToList();
                double cx = (crown.Min(p => p.X) + crown.Max(p => p.X)) / 2, cz = (crown.Min(p => p.Z) + crown.Max(p => p.Z)) / 2, rim = head.Max(p => p.Y) - .12;
                int open = 0, all = 0;
                for (double dx = -.07; dx <= .071; dx += .01) for (double dz = -.07; dz <= .071; dz += .01)
                {
                    if (dx * dx + dz * dz > .005) continue;
                    all++;
                    if (!Covered(m, cx + dx, cz + dz, rim)) open++;
                }
                Assert.That(open, Is.LessThan(all * .05), $"帽頂的破洞（共 {all} 點）");
            }
        }

        /// <summary>(x, z) 的正上方，高度 y 以上有沒有朝上的面。</summary>
        private static bool Covered(MeshData m, double x, double z, double y)
        {
            for (int i = 0; i < m.P.Count; i += 3)
            {
                V3 a = m.P[i], b = m.P[i + 1], c = m.P[i + 2];
                if (m.N[i].Y <= 0 || Math.Max(a.Y, Math.Max(b.Y, c.Y)) < y) continue;
                double u = (b.X - a.X) * (z - a.Z) - (b.Z - a.Z) * (x - a.X), v = (c.X - b.X) * (z - b.Z) - (c.Z - b.Z) * (x - b.X), w = (a.X - c.X) * (z - c.Z) - (a.Z - c.Z) * (x - c.X);
                if ((u >= 0 && v >= 0 && w >= 0) || (u <= 0 && v <= 0 && w <= 0)) return true;
            }
            return false;
        }

        [TestCaseSource(nameof(Files))]
        public void The_file_fits_the_budget(string file)
        {
            byte[] b = OnDisk(file);
            Assert.That(b, Is.Not.Null, "沒有這個檔");
            Assert.That(b.Length, Is.LessThan(2_300_000));
            int[] most = file == "che" ? new[] { 50000, 16500, 6800 } : file == "qi" || file == "beidi" || file == "qishe" || file == "lead" || file == "guard" || file == "bearerqi" ? new[] { 26000, 7600, 3000 } : new[] { 18000, 5200, 2100 };
            List<List<MeshData>> lods = Real(file, "wei");
            Assert.That(lods.Count, Is.EqualTo(3));
            for (int i = 0; i < 3; i++) foreach (MeshData m in lods[i]) Assert.That(m.P.Count / 3, Is.InRange(400, most[i]), $"第 {i} 級");
        }

        /// <summary>遊戲用「編號 % 臉數」挑臉，所以每一級的臉數要一樣，不然鏡頭拉近時同一個人會換臉。戰車的三個人算一張。</summary>
        [TestCaseSource(nameof(Files))] [TestCase("wuzu")]
        public void A_man_keeps_his_face_at_every_distance(string file)
        {
            int faces = file == "che" ? 1 : 3;
            foreach (List<MeshData> l in Real(file, "wei"))
            {
                Assert.That(l.Count, Is.EqualTo(faces));
                Assert.That(l.Select(m => string.Join(" ", m.P.Skip(m.P.Count - 90).Select(p => $"{p.X:F3} {p.Y:F3} {p.Z:F3}"))).Distinct().Count(), Is.EqualTo(faces), "三張臉不能一樣");
            }
        }

        /// <summary>武器和盾要掛在對的零件上，不然出手時不會動。</summary>
        [TestCase("ji", Part.ArmThrust)] [TestCase("dao", Part.ArmChop)] [TestCase("dun", Part.ArmChop, Part.Shield)] [TestCase("nu", Part.NuStock, Part.NuUpper, Part.NuFore)]
        [TestCase("ruishi", Part.ArmSweep)] [TestCase("xijia", Part.ArmChop, Part.Shield)] [TestCase("jiji", Part.ArmChop, Part.Shield)] [TestCase("jinnu", Part.NuStock, Part.NuUpper, Part.NuFore)]
        [TestCase("qi", Part.ArmThrust, Part.LegA, Part.LegB, Part.ShinA, Part.ShinB, Part.Neck)] [TestCase("beidi", Part.ArmThrust, Part.LegA, Part.Neck)]
        [TestCase("qishe", Part.ArmShoot, Part.LegB, Part.Neck)] [TestCase("lead", Part.ArmThrust, Part.LegA, Part.Neck)] [TestCase("guard", Part.ArmThrust, Part.LegA, Part.Neck)] [TestCase("che", Part.ArmThrust, Part.ArmShoot, Part.Wheel, Part.LegA, Part.LegB, Part.Neck)]
        public void The_moving_parts_are_there(string file, params int[] parts)
        {
            foreach (List<MeshData> l in Real(file, "qin")) foreach (int p in parts) Assert.That(l[0].Part.Count(q => q == p), Is.GreaterThan(30), $"零件 {p}");
        }

        /// <summary>弩兵近看要有弦和弩矢；檔案裡是裝好箭的樣子：弦的中間拉在後面，箭躺在弩身上。</summary>
        /// <summary>銳士的劍要一眼看得出是劍，不是木棒：灰白的鋼、刃和脊明暗分明、劍身夠寬又收成尖、護手橫出來，遠看也一樣。長度要和待命的姿勢對得上。</summary>
        [Test]
        public void The_long_sword_of_qin_does_not_look_like_a_stick()
        {
            Idle.Limb arm = Idle.Great;
            V3 wide = (new V3(0, 0, 1) - arm.A * arm.A.Z).Normalized;
            foreach (MeshData m in Real("ruishi", "qin").Select(l => l[0]))
            {
                double Along(int i) => V3.Dot(m.P[i] - arm.G, arm.A);
                double Side(int i) => 2 * Math.Abs(V3.Dot(m.P[i] - arm.G, wide));
                double Light(int i) => m.C[i].R + m.C[i].G + m.C[i].B;
                var sword = Enumerable.Range(0, m.P.Count / 3).Where(t => m.Part[t * 3] == Part.ArmSweep && m.Joint[t * 3].Knee > .5).ToList();
                var blade = sword.Where(t => (Along(t * 3) + Along(t * 3 + 1) + Along(t * 3 + 2)) / 3 > Idle.Guard).SelectMany(t => new[] { t * 3, t * 3 + 1, t * 3 + 2 }).ToList();
                var hilt = sword.SelectMany(t => new[] { t * 3, t * 3 + 1, t * 3 + 2 }).Except(blade).ToList();
                Assert.That(blade.Max(Along), Is.EqualTo(arm.Tip).Within(.02), "握點到劍尖");
                Assert.That(blade.Max(Side), Is.InRange(.065, .09), "劍身的寬度");
                Assert.That(blade.Where(i => Along(i) > arm.Tip - .02).Max(Side), Is.LessThan(.01), "收成尖");
                Assert.That(hilt.Max(Side), Is.GreaterThan(.12), "護手");
                Assert.That(hilt.Max(Along), Is.LessThan(Idle.Guard + .005), "護手不能插進鞘口");
                Assert.That(hilt.Min(Along), Is.LessThan(-.2), "雙手的柄");
                Assert.That(blade.All(i => m.C[i].B >= m.C[i].R), "鋼不是木頭色或銅色");
                Assert.That(blade.Max(Light), Is.GreaterThan(blade.Min(Light) * 1.8), "刃亮、脊暗");
            }
        }

        [TestCase("nu")] [TestCase("jinnu")]
        public void A_crossbow_has_its_string_and_bolt(string file)
        {
            foreach (List<MeshData> l in Real(file, "han").Take(2))
            {
                List<V3> Of(int part) => Enumerable.Range(0, l[0].P.Count).Where(i => l[0].Part[i] == part).Select(i => l[0].P[i]).ToList();
                List<V3> line = Of(Part.NuString), bolt = Of(Part.NuBolt), stock = Of(Part.NuStock);
                Assert.That(line.Count, Is.GreaterThan(30)); Assert.That(bolt.Count, Is.GreaterThan(30));
                Assert.That(line.Max(p => p.X) - line.Min(p => p.X), Is.EqualTo(.2).Within(.02), "弦要拉開");
                Assert.That(bolt.Min(p => p.X), Is.EqualTo(line.Min(p => p.X)).Within(.02), "箭尾頂著弦");
                Assert.That(bolt.Max(p => p.X), Is.LessThan(stock.Max(p => p.X)));
                Assert.That(l[0].Joint.Where((j, i) => l[0].Part[i] >= Part.NuStock).All(j => Math.Abs(j.J.Z) < .001 && Math.Abs(j.J.Y - 1.395) < .01), "平常和手臂一起繞著兩肩中間動");
            }
        }

        /// <summary>左前臂和盾一起舉，但倒下時手要留在身上，不能跟著盾飛走，所以前臂的關節是手肘、膝蓋距離記 1。</summary>
        [TestCase("dun")] [TestCase("xijia")] [TestCase("jiji")]
        public void The_shield_arm_can_part_from_the_shield(string file)
        {
            foreach (List<MeshData> l in Real(file, "chu"))
            {
                var shield = Enumerable.Range(0, l[0].P.Count).Where(i => l[0].Part[i] == Part.Shield).ToList();
                var arm = shield.Where(i => l[0].Joint[i].Knee == 1).ToList();
                Assert.That(arm.Count, Is.InRange(9, shield.Count - 30));
                Assert.That(arm.Max(i => l[0].P[i].X), Is.LessThan(.3), "盾面不能算進手臂");
                Assert.That(l[0].Joint[arm[0]].J.Y, Is.EqualTo(1.1).Within(.1), "關節要在手肘");
            }
        }

        /// <summary>騎手連頭飾都要和馬分開，倒下時人才摔得下來，不會黏在馬背上。</summary>
        [TestCase("qi")] [TestCase("beidi")] [TestCase("qishe")] [TestCase("lead")] [TestCase("guard")] [TestCase("bearerqi")]
        public void The_rider_can_part_from_the_horse(string file)
        {
            foreach (List<MeshData> l in Real(file, "zhao")) foreach (MeshData m in l)
            {
                var horse = Enumerable.Range(0, m.P.Count).Where(i => m.Part[i] == Part.Body).Select(i => m.P[i].Y).ToList();
                Assert.That(horse.Max(), Is.LessThan(1.6), "馬身上還黏著騎手的東西");
                foreach (int p in new[] { Part.Rider, Part.ThighL, Part.ThighR, Part.CalfL, Part.CalfR }) Assert.That(m.Part.Count(q => q == p), Is.GreaterThan(8), $"零件 {p}");
            }
        }

        [TestCaseSource(nameof(Files))]
        public void It_stands_on_the_ground_at_the_right_size(string file)
        {
            bool horse = file == "qi" || file == "beidi" || file == "qishe" || file == "lead" || file == "guard" || file == "bearerqi", car = file == "che";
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

        /// <summary>弩兵拔劍後換成另一個模型：手上沒有弩，臉還是同一張。</summary>
        [TestCase("nu")] [TestCase("jinnu")]
        public void Drawing_the_sword_swaps_the_crossbow_but_not_the_face(string file)
        {
            string drawn = ModelFile.Drawn(file);
            List<List<MeshData>> a = Real(file, "han"), b = Real(drawn, "han");
            Assert.That(b.Count, Is.EqualTo(a.Count));
            for (int l = 0; l < a.Count; l++)
            {
                Assert.That(b[l].Count, Is.EqualTo(a[l].Count));
                for (int f = 0; f < a[l].Count; f++)
                {
                    Assert.That(b[l][f].Part, Does.Contain(Part.ArmChop));
                    foreach (int p in new[] { Part.NuStock, Part.NuString, Part.NuBolt, Part.NuUpper, Part.NuFore, Part.ArmShoot }) Assert.That(b[l][f].Part, Does.Not.Contain(p));
                    int n = a[l][f].P.Count, m = b[l][f].P.Count;
                    for (int k = 1; k <= 90; k++) Assert.That((b[l][f].P[m - k] - a[l][f].P[n - k]).Length, Is.LessThan(.002));
                }
            }
        }

        [Test]
        public void Only_the_crossbowmen_have_a_second_model()
        {
            foreach (string t in Units.Types.Keys) Assert.That(ModelFile.Drawn(t), Is.EqualTo(t == "nu" || t == "jinnu" ? t + "blade" : null), t);
        }
    }
}
