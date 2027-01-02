using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using NUnit.Framework;

namespace Zhanguo.Tests
{
    /// <summary>大地圖的主將立像（WUZ7）：面數、身高、蒙皮、動作、染色。格式見 docs/models.md。</summary>
    public class RealmGeneralTests
    {
        private static void Same<T>(T want, T got) { if (!Equals(want, got)) Assert.Fail($"應該是 {want}，結果是 {got}"); }
        private static void Within(double v, double lo, double hi) { if (!(v >= lo && v <= hi)) Assert.Fail($"{v} 不在 {lo} 到 {hi} 之間"); }
        private static void Each<T>(IEnumerable<T> all, Action<T> check) { foreach (T one in all) check(one); }

        sealed record Level(Vector3[] P, Vector3[] N, Vector2[] Uv, byte[][] Bone, byte[][] Weight, int[] Index, int Size, byte[] Pixels);
        sealed record Clip(int Frames, float Seconds, float[] M);
        sealed record General(Level[] Levels, int Bones, Clip[] Clips)
        {
            public Vector3 At(Level l, int v, Clip c, int f, bool way = false)
            {
                Vector3 p = way ? l.N[v] : l.P[v], o = default;
                for (int k = 0; k < 4; k++)
                {
                    float w = l.Weight[v][k] / 255f; int m = (f * Bones + l.Bone[v][k]) * 12; float one = way ? 0 : 1;
                    if (w > 0) o += w * new Vector3(c.M[m] * p.X + c.M[m + 1] * p.Y + c.M[m + 2] * p.Z + c.M[m + 3] * one, c.M[m + 4] * p.X + c.M[m + 5] * p.Y + c.M[m + 6] * p.Z + c.M[m + 7] * one, c.M[m + 8] * p.X + c.M[m + 9] * p.Y + c.M[m + 10] * p.Z + c.M[m + 11] * one);
                }
                return o;
            }
        }

        static readonly Dictionary<string, General> Read = new();

        static General Load(string name)
        {
            lock (Read)
            {
                if (Read.TryGetValue(name, out var had)) return had;
                using var r = new BinaryReader(new MemoryStream(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, name + ".bytes"))));
                Same("WUZ7", new string(r.ReadChars(4)));
                int lods = r.ReadInt32(), bones = r.ReadInt32(), clips = r.ReadInt32();
                var levels = Enumerable.Range(0, lods).Select(_ =>
                {
                    int n = r.ReadInt32(), m = r.ReadInt32(), size = r.ReadInt32();
                    var p = new Vector3[n]; var q = new Vector3[n]; var uv = new Vector2[n]; var b = new byte[n][]; var w = new byte[n][];
                    for (int i = 0; i < n; i++) { p[i] = new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); q[i] = new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); uv[i] = new(r.ReadSingle(), r.ReadSingle()); b[i] = r.ReadBytes(4); w[i] = r.ReadBytes(4); }
                    var ix = Enumerable.Range(0, m).Select(_ => (int)r.ReadUInt16()).ToArray();
                    return new Level(p, q, uv, b, w, ix, size, r.ReadBytes(size * size * 4));
                }).ToArray();
                var cs = Enumerable.Range(0, clips).Select(_ => { int f = r.ReadInt32(); float s = r.ReadSingle(); return new Clip(f, s, Enumerable.Range(0, f * bones * 12).Select(_ => r.ReadSingle()).ToArray()); }).ToArray();
                Same(r.BaseStream.Length, r.BaseStream.Position);
                return Read[name] = new General(levels, bones, cs);
            }
        }

        private static readonly string[] Both = { "realm-general-foot", "realm-general-horse" };

        [TestCaseSource(nameof(Both))]
        public void Stays_in_budget_and_indexes_are_valid(string name)
        {
            var g = Load(name);
            Same(2, g.Levels.Length);
            Within(g.Levels[0].Index.Length / 3, 2500, 4000);
            Within(g.Levels[1].Index.Length / 3, 500, 1600);
            Assert.That(g.Levels.Select(l => l.Size), Is.EqualTo(new[] { 1024, 256 }));
            Within(g.Bones, 1, 64);                       // 一次畫多尊時矩陣要塞得進常數區
            foreach (var l in g.Levels)
            {
                Each(l.Index, i => Within(i, 0, l.P.Length - 1));
                Each(l.Uv, u => { Within(u.X, 0, 1); Within(u.Y, 0, 1); });
                Each(l.N, n => Within(n.Length(), .98f, 1.02f));
                for (int v = 0; v < l.P.Length; v++) { Same(255, l.Weight[v].Sum(w => w)); Each(l.Bone[v], b => Within(b, 0, g.Bones - 1)); }
            }
        }

        /// <summary>兩級、兩個動作的每一格：身高約 6，腳踩在地上，左右前後不超出一尊的範圍。</summary>
        [TestCaseSource(nameof(Both))]
        public void Stands_on_the_ground_about_six_high_in_every_frame(string name)
        {
            var g = Load(name);
            foreach (var l in g.Levels) foreach (var c in g.Clips) for (int f = 0; f < c.Frames; f += 3)
            {
                var at = Enumerable.Range(0, l.P.Length).Select(v => g.At(l, v, c, f)).ToArray();
                Within(at.Min(p => p.Y), -.2f, .12f);
                Within(at.Max(p => p.Y), 5.5f, 7f);
                Within(at.Max(p => Math.Abs(p.X)), .5f, 2f);
                Within(at.Max(p => Math.Abs(p.Z)), .5f, 3.4f);
            }
        }

        /// <summary>三角形朝外：跟法線同一邊（Unity 的順時針規則，Cross(b−a, c−a) 朝外）。</summary>
        [TestCaseSource(nameof(Both))]
        public void Triangles_face_outward(string name)
        {
            foreach (var l in Load(name).Levels)
            {
                int good = 0, all = l.Index.Length / 3;
                for (int i = 0; i < l.Index.Length; i += 3)
                {
                    int a = l.Index[i], b = l.Index[i + 1], c = l.Index[i + 2];
                    if (Vector3.Dot(Vector3.Cross(l.P[b] - l.P[a], l.P[c] - l.P[a]), l.N[a] + l.N[b] + l.N[c]) >= -1e-7f) good++;
                }
                Within(good, all * .99, all);
            }
        }

        /// <summary>待機和行走都要動，而且最後一格接得回第一格：接縫那一步不比平常的一步大多少。</summary>
        [TestCaseSource(nameof(Both))]
        public void Both_clips_move_and_loop_without_a_jump(string name)
        {
            var g = Load(name); var l = g.Levels[1];
            Same(2, g.Clips.Length);
            foreach (var c in g.Clips)
            {
                Within(c.Seconds, .8f, 6f);
                float Step(int a, int b) => Enumerable.Range(0, l.P.Length).Max(v => (g.At(l, v, c, a) - g.At(l, v, c, b)).Length());
                var steps = Enumerable.Range(0, c.Frames - 1).Select(f => Step(f, f + 1)).ToArray();
                Assert.That(Enumerable.Range(1, c.Frames - 1).Max(f => Step(0, f)) > .05f);
                Within(Step(c.Frames - 1, 0), 0, steps.Max() * 1.3f);
            }
            float legs = Enumerable.Range(0, g.Clips[1].Frames).Max(f => Enumerable.Range(0, l.P.Length).Where(v => l.P[v].Y < .8f).Max(v => Math.Abs(g.At(l, v, g.Clips[1], f).Z - g.At(l, v, g.Clips[1], 0).Z)));
            Assert.That(legs > .5f, "行走時腿要跨出去");
        }

        /// <summary>貼圖第四格是染色：有一部分要染國色，染的地方存成灰，國色乘上去才不會偏。</summary>
        [TestCaseSource(nameof(Both))]
        public void Some_cloth_takes_the_state_colour(string name)
        {
            foreach (var l in Load(name).Levels)
            {
                int dyed = 0;
                for (int i = 0; i < l.Pixels.Length; i += 4)
                {
                    if (l.Pixels[i + 3] < 250) continue;
                    dyed++; Within(Math.Abs(l.Pixels[i] - l.Pixels[i + 1]) + Math.Abs(l.Pixels[i] - l.Pixels[i + 2]), 0, 12);
                }
                Within(dyed / (l.Pixels.Length / 4f), .05f, .6f);
            }
        }
    }
}
