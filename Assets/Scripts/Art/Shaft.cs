using System;
using System.Collections.Generic;
using Zhanguo.Core;

namespace Zhanguo.Art
{
    /// <summary>一支箭在畫面上的位置（中點）和方向，已換成 Unity 的座標。模型是 arrow、bolt 兩個檔，見 docs/models.md。</summary>
    public struct Shaft
    {
        private const double Size = 1.12;      // 和士兵放大一樣多

        public V3 At, Dir;

        /// <summary>弓射箭，弩射弩矢。</summary>
        public static string ModelOf(string type) => type == "qishe" ? "arrow" : "bolt";

        public static double LengthOf(string type) => (ModelOf(type) == "arrow" ? .806 : .426) * Size;

        public static List<List<MeshData>> Load(string name, Func<string, byte[]> read) => ModelFile.Read(read(name));

        /// <summary>飛到一半的箭，p 是飛了幾成。</summary>
        public static Shaft Fly(Arrow r, double p) => new Shaft
        {
            At = new V3(r.X0 + (r.X - r.X0) * p, r.H0 + (r.H - r.H0) * p + r.Arc * 4 * p * (1 - p), -(r.Z0 + (r.Z - r.Z0) * p)),
            Dir = new V3(r.X - r.X0, r.H - r.H0 + r.Arc * 4 * (1 - 2 * p), -(r.Z - r.Z0)).Normalized,
        };

        /// <summary>落空插在地上的箭：每支斜度、方向、深淺都差一點。</summary>
        public static Shaft Stuck(Arrow r)
        {
            double Rnd(double k) { double v = Math.Sin(r.X * 12.9898 + r.Z * 78.233 + k) * 43758.5453; return v - Math.Floor(v); }
            double pitch = .5 + Rnd(1) * .65, yaw = Math.Atan2(-(r.Z - r.Z0), r.X - r.X0) + (Rnd(2) - .5) * .5;
            var dir = new V3(Math.Cos(yaw) * Math.Cos(pitch), -Math.Sin(pitch), Math.Sin(yaw) * Math.Cos(pitch));
            return new Shaft { At = new V3(r.X, r.H - .05 - Rnd(3) * .06, -r.Z) - dir * (LengthOf(r.From) / 2), Dir = dir };
        }

        /// <summary>
        /// 矩陣的前三欄。view 是一公尺外一個像素的寬度，far 是離鏡頭多遠：桿照實只有七公釐粗，遠了就加粗到 want 個像素，才看得到。
        /// </summary>
        public void Frame(double far, double view, double want, out V3 x, out V3 y, out V3 z)
        {
            double wide = Math.Min(8, Math.Max(Size, far * view * want / .0072)), l = Size * Math.Min(1.5, 1 + far / 160);
            V3 side = V3.Cross(Dir, Math.Abs(Dir.Y) > .99 ? new V3(1, 0, 0) : new V3(0, 1, 0)).Normalized;
            x = Dir * l;
            y = V3.Cross(side, Dir) * wide;
            z = side * wide;
        }

        /// <summary>離多遠用哪一級模型。</summary>
        public static int Detail(double far) => far < 9 ? 0 : far < 30 ? 1 : 2;
    }
}
