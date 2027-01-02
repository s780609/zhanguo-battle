using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Art;

namespace Zhanguo.Tests
{
    /// <summary>主將立像怎麼讀進來、怎麼動。模型檔本身的規格在 RealmGeneralTests。</summary>
    public class RealmFigureTests
    {
        private static byte[] File(string name) => System.IO.File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, name + ".bytes"));
        private static float[] Pose(RealmFigure f, double idle, double walk, double share) { var o = new float[f.Bones * 12]; f.Pose(idle, walk, share, o); return o; }
        private static double Off(float[] a, float[] b) => a.Zip(b, (x, y) => Math.Abs(x - y)).Max();

        [Test]
        public void Reads_every_level([ValueSource(typeof(RealmFigure), nameof(RealmFigure.Files))] string file)
        {
            RealmFigure f = RealmFigure.Read(File(file));
            Assert.That(f.Bones, Is.InRange(1, RealmFigure.Most));
            Assert.That(f.Levels.Length, Is.EqualTo(2));
            foreach (RealmFigure.Level o in f.Levels)
            {
                Assert.That(o.Skin.Length, Is.EqualTo(o.Size * o.Size * 4));
                Assert.That(o.I.Max(), Is.LessThan(o.V.Length));
                foreach (RealmFigure.Vertex v in o.V)
                {
                    Assert.That(v.W0 + v.W1 + v.W2 + v.W3, Is.EqualTo(255));
                    Assert.That(v.Nx * v.Nx + v.Ny * v.Ny + v.Nz * v.Nz, Is.EqualTo(1).Within(.05));
                    Assert.That(Math.Max(Math.Max(v.B0, v.B1), Math.Max(v.B2, v.B3)), Is.LessThan(f.Bones));
                }
            }
        }

        /// <summary>動作一輪接一輪，格和格之間平順；站著和走路之間也是慢慢換過去。</summary>
        [Test]
        public void Moves_smoothly_and_loops([ValueSource(typeof(RealmFigure), nameof(RealmFigure.Files))] string file)
        {
            RealmFigure f = RealmFigure.Read(File(file));
            foreach (double share in new[] { 0.0, 1 })
            {
                double round = f.Seconds(share > 0);
                Assert.That(round, Is.InRange(.5, 8));
                Assert.That(Off(Pose(f, .3, .3, share), Pose(f, .3 + round * 3, .3 + round * 3, share)), Is.LessThan(1e-3), "一輪以後要一樣");
                double most = 0, jump = 0;
                for (double t = 0; t < round; t += round / 480) { most = Math.Max(most, Off(Pose(f, 0, 0, share), Pose(f, t, t, share))); jump = Math.Max(jump, Off(Pose(f, t, t, share), Pose(f, t + round / 480, t + round / 480, share))); }
                Assert.That(most, Is.GreaterThan(.02), "要看得出在動");
                Assert.That(jump, Is.LessThan(most / 20), "不能一格一格跳");
            }
            float[] a = Pose(f, .7, .2, 0), b = Pose(f, .7, .2, 1), m = Pose(f, .7, .2, .5);
            for (int i = 0; i < m.Length; i++) Assert.That(m[i], Is.EqualTo((a[i] + b[i]) / 2).Within(1e-4));
        }
    }
}
