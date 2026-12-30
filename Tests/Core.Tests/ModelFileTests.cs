using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Art;

namespace Zhanguo.Tests
{
    /// <summary>外部做的模型檔：檔名怎麼找、格式怎麼讀。交接說明在 docs/models.md。</summary>
    public class ModelFileTests
    {
        /// <summary>一個零件兩個關節（馬的前腿和後腿），放大 2 倍，每級一個三角形。</summary>
        private static byte[] Horse()
        {
            var s = new MemoryStream();
            var w = new BinaryWriter(s);
            w.Write("WUZ4".ToCharArray()); w.Write(2f); w.Write(2);
            foreach (float x in new[] { .5f, -.5f }) { w.Write((float)Part.LegA); w.Write(x); w.Write(1f); w.Write(0f); w.Write(.4f); }
            w.Write(1); w.Write(1);
            foreach (int joint in new[] { 0, 1 })      // 身體一塊、臉一塊
            {
                w.Write(1); w.Write((byte)joint);
                for (int k = 0; k < 3; k++)
                {
                    w.Write((short)30000); w.Write((short)(k * 100)); w.Write((short)0);
                    w.Write((sbyte)0); w.Write((sbyte)127); w.Write((sbyte)0);
                    w.Write((byte)255); w.Write((byte)0); w.Write((byte)0);
                }
            }
            return s.ToArray();
        }

        [Test]
        public void One_part_may_have_several_joints_and_the_scale_is_applied()
        {
            MeshData m = ModelFile.Read(Horse())[0][0];
            Assert.That(m.Part, Is.All.EqualTo(Part.LegA));
            Assert.That(m.Joint.Select(j => j.Item1.X), Is.EqualTo(new[] { .5, .5, .5, -.5, -.5, -.5 }).Within(1e-6));
            Assert.That(m.P[0].X, Is.EqualTo(6).Within(1e-6));
        }

        [Test]
        public void The_most_specific_file_wins()
        {
            var files = new HashSet<string> { "ji", "ji-qin", "ji-qin-lead" };
            byte[] Load(string name) => files.Contains(name) ? Horse() : null;
            var asked = new List<string>();
            byte[] Spy(string name) { asked.Add(name); return Load(name); }
            Assert.That(ModelFile.Load("ji", "qin", true, Spy), Is.Not.Null);
            Assert.That(asked, Is.EqualTo(new[] { "ji-qin-lead" }));
            asked.Clear(); ModelFile.Load("ji", "qin", false, Spy);
            Assert.That(asked, Is.EqualTo(new[] { "ji-qin" }));
            asked.Clear(); ModelFile.Load("ji", "wei", false, Spy);
            Assert.That(asked, Is.EqualTo(new[] { "ji-wei", "ji" }));
        }

        /// <summary>將軍長得和一般騎兵不同，沒有專用檔就用原本拼的，不能拿小兵的模型頂替。</summary>
        [Test]
        public void Without_a_file_the_built_in_model_is_used()
        {
            MeshData built = ModelFile.Load("qi", "wei", true, n => n == "qi-wei" ? Horse() : null).Single().Single();
            Assert.That(built.P.Count, Is.EqualTo(Soldiers.Build("qi", "wei", true).P.Count));
        }
    }
}
