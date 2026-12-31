using System;
using System.Collections.Generic;

namespace Zhanguo.Art
{
    public struct V3
    {
        public double X, Y, Z;
        public V3(double x, double y, double z) { X = x; Y = y; Z = z; }
        public static V3 operator +(V3 a, V3 b) => new V3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static V3 operator -(V3 a, V3 b) => new V3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static V3 operator *(V3 a, double k) => new V3(a.X * k, a.Y * k, a.Z * k);
        public double Length => Math.Sqrt(X * X + Y * Y + Z * Z);
        public static double Dot(V3 a, V3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        public static V3 Cross(V3 a, V3 b) => new V3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
        public V3 Normalized { get { double l = Length; return l > 0 ? this * (1 / l) : this; } }
    }

    /// <summary>顏色，0 到 1（草葉尖會超過 1）。</summary>
    public struct Rgb
    {
        public double R, G, B;
        public Rgb(double r, double g, double b) { R = r; G = g; B = b; }
        public Rgb(int hex) { R = (hex >> 16 & 255) / 255.0; G = (hex >> 8 & 255) / 255.0; B = (hex & 255) / 255.0; }
        public static Rgb operator *(Rgb c, double k) => new Rgb(c.R * k, c.G * k, c.B * k);
        public Rgb Lerp(Rgb o, double k) => new Rgb(R + (o.R - R) * k, G + (o.G - G) * k, B + (o.B - B) * k);

        public int Hex => (Byte(R) << 16) | (Byte(G) << 8) | Byte(B);
        private static int Byte(double v) => (int)Math.Max(0, Math.Min(255, v * 255));

        /// <summary>只動亮度，色相和飽和度不變。</summary>
        public Rgb Lighten(double d)
        {
            double max = Math.Max(R, Math.Max(G, B)), min = Math.Min(R, Math.Min(G, B)), l = (max + min) / 2, h = 0, s = 0;
            if (max != min)
            {
                double k = max - min;
                s = l <= .5 ? k / (max + min) : k / (2 - max - min);
                h = (max == R ? (G - B) / k + (G < B ? 6 : 0) : max == G ? (B - R) / k + 2 : (R - G) / k + 4) / 6;
            }
            l = Math.Max(0, Math.Min(1, l + d));
            if (s == 0) return new Rgb(l, l, l);
            double p = l <= .5 ? l * (1 + s) : l + s - l * s, q = 2 * l - p;
            return new Rgb(Hue(q, p, h + 1.0 / 3), Hue(q, p, h), Hue(q, p, h - 1.0 / 3));
        }

        private static double Hue(double p, double q, double t)
        {
            if (t < 0) t += 1;
            if (t > 1) t -= 1;
            return t < 1.0 / 6 ? p + (q - p) * 6 * t : t < .5 ? q : t < 2.0 / 3 ? p + (q - p) * 6 * (2.0 / 3 - t) : p;
        }
    }

    /// <summary>一塊形狀：每三個點一個三角形，逆時針為正面，x 向前、y 向上、z 向右手邊。</summary>
    public sealed class Shape
    {
        public V3[] P;
        public Shape(V3[] p) { P = p; }

        private Shape Map(Func<V3, V3> f) { for (int i = 0; i < P.Length; i++) P[i] = f(P[i]); return this; }
        public Shape Move(double x, double y, double z) => Map(p => new V3(p.X + x, p.Y + y, p.Z + z));
        public Shape Scale(double x, double y, double z) => Map(p => new V3(p.X * x, p.Y * y, p.Z * z));
        public Shape RotX(double a) { if (a == 0) return this; double c = Math.Cos(a), s = Math.Sin(a); return Map(p => new V3(p.X, p.Y * c - p.Z * s, p.Y * s + p.Z * c)); }
        public Shape RotY(double a) { if (a == 0) return this; double c = Math.Cos(a), s = Math.Sin(a); return Map(p => new V3(p.X * c + p.Z * s, p.Y, p.Z * c - p.X * s)); }
        public Shape RotZ(double a) { if (a == 0) return this; double c = Math.Cos(a), s = Math.Sin(a); return Map(p => new V3(p.X * c - p.Y * s, p.X * s + p.Y * c, p.Z)); }

        private static Shape Index(List<V3> v, List<int> ix)
        {
            var p = new V3[ix.Count];
            for (int i = 0; i < p.Length; i++) p[i] = v[ix[i]];
            return new Shape(p);
        }

        public static Shape Box(double w, double h, double d)
        {
            var v = new List<V3>();
            var ix = new List<int>();
            void Side(Func<double, double, V3> at)
            {
                int a = v.Count;
                v.Add(at(-1, -1)); v.Add(at(1, -1)); v.Add(at(-1, 1)); v.Add(at(1, 1));
                ix.AddRange(new[] { a, a + 2, a + 1, a + 2, a + 3, a + 1 });
            }
            w /= 2; h /= 2; d /= 2;
            Side((s, t) => new V3(w, -t * h, -s * d));
            Side((s, t) => new V3(-w, -t * h, s * d));
            Side((s, t) => new V3(s * w, h, t * d));
            Side((s, t) => new V3(s * w, -h, -t * d));
            Side((s, t) => new V3(s * w, -t * h, d));
            Side((s, t) => new V3(-s * w, -t * h, -d));
            return Index(v, ix);
        }

        public static Shape Cylinder(double r1, double r2, double h, int seg, bool open = false)
        {
            var v = new List<V3>();
            var ix = new List<int>();
            V3 At(double r, double y, int i) { double a = i / (double)seg * Math.PI * 2; return new V3(r * Math.Sin(a), y, r * Math.Cos(a)); }
            for (int i = 0; i <= seg; i++) v.Add(At(r1, h / 2, i));
            for (int i = 0; i <= seg; i++) v.Add(At(r2, -h / 2, i));
            for (int i = 0; i < seg; i++) ix.AddRange(new[] { i, i + seg + 1, i + 1, i + seg + 1, i + seg + 2, i + 1 });
            void Cap(double r, double s)
            {
                if (r <= 0) return;
                int c = v.Count;
                v.Add(new V3(0, h / 2 * s, 0));
                for (int i = 0; i <= seg; i++) v.Add(At(r, h / 2 * s, i));
                for (int i = 1; i <= seg; i++) ix.AddRange(s > 0 ? new[] { c + i, c + i + 1, c } : new[] { c + i + 1, c + i, c });
            }
            if (!open) { Cap(r1, 1); Cap(r2, -1); }
            return Index(v, ix);
        }

        public static Shape Ico(double r)
        {
            double t = (1 + Math.Sqrt(5)) / 2;
            double[] v = { -1, t, 0, 1, t, 0, -1, -t, 0, 1, -t, 0, 0, -1, t, 0, 1, t, 0, -1, -t, 0, 1, -t, t, 0, -1, t, 0, 1, -t, 0, -1, -t, 0, 1 };
            int[] f = { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8, 3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 };
            var p = new V3[f.Length];
            V3 At(int i) => new V3(v[i * 3], v[i * 3 + 1], v[i * 3 + 2]).Normalized * r;
            for (int i = 0; i < f.Length; i += 3) { p[i] = At(f[i + 1]); p[i + 1] = At(f[i + 2]); p[i + 2] = At(f[i]); }
            return new Shape(p);
        }

        public static Shape Torus(double r, double tube, int ring, int seg)
        {
            var v = new List<V3>();
            var ix = new List<int>();
            for (int j = 0; j <= ring; j++)
                for (int i = 0; i <= seg; i++)
                {
                    double a = i / (double)seg * Math.PI * 2, b = j / (double)ring * Math.PI * 2, k = r + tube * Math.Cos(b);
                    v.Add(new V3(k * Math.Cos(a), k * Math.Sin(a), tube * Math.Sin(b)));
                }
            for (int j = 1; j <= ring; j++)
                for (int i = 1; i <= seg; i++)
                {
                    int w = seg + 1, a = w * j + i - 1, b = w * (j - 1) + i - 1;
                    ix.AddRange(new[] { a, b, a + 1, b, b + 1, a + 1 });
                }
            return Index(v, ix);
        }

        /// <summary>天空用的球。</summary>
        public static Shape Sphere(double r, int w, int h)
        {
            var v = new List<V3>();
            var ix = new List<int>();
            for (int j = 0; j <= h; j++)
                for (int i = 0; i <= w; i++)
                {
                    double a = i / (double)w * Math.PI * 2, b = j / (double)h * Math.PI;
                    v.Add(new V3(-r * Math.Cos(a) * Math.Sin(b), r * Math.Cos(b), r * Math.Sin(a) * Math.Sin(b)));
                }
            for (int j = 0; j < h; j++)
                for (int i = 0; i < w; i++)
                {
                    int a = j * (w + 1) + i + 1, b = a - 1, c = b + w + 1, d = c + 1;
                    if (j != 0) ix.AddRange(new[] { a, b, d });
                    if (j != h - 1) ix.AddRange(new[] { b, c, d });
                }
            return Index(v, ix);
        }

        /// <summary>從 a 到 b 的一段圓管，a 端半徑 r1、b 端 r2；手腳和桿子都用它。</summary>
        public static Shape Rod(V3 a, V3 b, double r1, double r2, int n = 5)
        {
            V3 d = b - a;
            double len = d.Length;
            d = d * (1 / len);
            // 把「朝下」轉到 d 的四元數
            double w = 1 - d.Y, x = -d.Z, y = 0, z = d.X;
            if (w < 2.3e-16) { w = 0; x = 0; z = -1; }
            double l = Math.Sqrt(w * w + x * x + z * z);
            w /= l; x /= l; z /= l;
            var q = new V3(x, y, z);
            V3 mid = (a + b) * .5;
            return Cylinder(r1, r2, len, n, true).Map(p => { V3 t = V3.Cross(q, p) * 2; return p + t * w + V3.Cross(q, t) + mid; });
        }
    }

    /// <summary>模型的一個零件：形狀、顏色、明暗，以及繞哪個關節轉。</summary>
    public sealed class Piece
    {
        public Shape Shape;
        public int Color, Part;
        public double Shade = 1, Knee;
        public V3 Joint;

        public Piece Lit(double k) { Shade = k; return this; }
        public Piece Turn(V3 joint, double knee = 0) { Joint = joint; Knee = knee; return this; }
        public Piece Shift(double x, double y, double z)
        {
            Shape.Move(x, y, z);
            if (Part != 0) Joint = new V3(Joint.X + x, Joint.Y + y, Joint.Z + z);
            return this;
        }

        public static Piece Box(double w, double h, double d, double x, double y, double z, int color, int part = 0, double rz = 0, double ry = 0, double rx = 0) =>
            new Piece { Shape = Shape.Box(w, h, d).RotX(rx).RotZ(rz).RotY(ry).Move(x, y, z), Color = color, Part = part };

        public static Piece Cyl(double r1, double r2, double h, double x, double y, double z, int color, int part = 0, int seg = 6, double rz = 0, double rx = 0, double sx = 1, bool open = false) =>
            new Piece { Shape = Shape.Cylinder(r1, r2, h, seg, open).Scale(sx, 1, 1).RotZ(rz).RotX(rx).Move(x, y, z), Color = color, Part = part };

        public static Piece Ball(double r, double x, double y, double z, int color, int part = 0, double sy = 1, double sx = 1) =>
            new Piece { Shape = Shape.Ico(r).Scale(sx, sy, 1).Move(x, y, z), Color = color, Part = part };

        public static Piece Rod(V3 a, V3 b, double r1, double r2, int color, int part = 0, int n = 5) =>
            new Piece { Shape = Shape.Rod(a, b, r1, r2, n), Color = color, Part = part };
    }

    /// <summary>合併好的模型資料，交給畫面那一層轉成 Unity 的 Mesh。</summary>
    public sealed class MeshData
    {
        public readonly List<V3> P = new List<V3>(), N = new List<V3>();
        public readonly List<Rgb> C = new List<Rgb>();
        /// <summary>零件編號，沒有動作的模型是空的。</summary>
        public readonly List<float> Part = new List<float>();
        /// <summary>風吹時搖晃的幅度，0 到 1；不會動的模型是空的。</summary>
        public readonly List<float> Sway = new List<float>();
        /// <summary>關節位置和膝蓋距離，長度和 Part 相同。</summary>
        public readonly List<(V3 J, double Knee)> Joint = new List<(V3, double)>();

        /// <summary>一個平面著色的三角形。</summary>
        public void Tri(V3 a, V3 b, V3 c, Rgb ca, Rgb cb, Rgb cc)
        {
            V3 n = V3.Cross(c - b, a - b).Normalized;
            P.Add(a); P.Add(b); P.Add(c);
            C.Add(ca); C.Add(cb); C.Add(cc);
            for (int i = 0; i < 3; i++) N.Add(n);
        }

        /// <summary>先留好會動的模型還要加的頂點數，載入時才不用一直搬。</summary>
        public void Reserve(int more)
        {
            int n = P.Count + more;
            P.Capacity = Math.Max(P.Capacity, n); N.Capacity = Math.Max(N.Capacity, n); C.Capacity = Math.Max(C.Capacity, n);
            Part.Capacity = Math.Max(Part.Capacity, n); Joint.Capacity = Math.Max(Joint.Capacity, n);
        }

        /// <summary>接上另一個會動的模型。</summary>
        public void Add(MeshData o) { Reserve(o.P.Count); P.AddRange(o.P); N.AddRange(o.N); C.AddRange(o.C); Part.AddRange(o.Part); Joint.AddRange(o.Joint); }

        /// <summary>合併零件。朝下的面自動壓暗，沒有陰影時形體也立得起來。</summary>
        public static MeshData Merge(IEnumerable<Piece> pieces)
        {
            var m = new MeshData();
            foreach (Piece o in pieces)
            {
                V3[] p = o.Shape.P;
                var color = new Rgb(o.Color);
                for (int i = 0; i < p.Length; i += 3)
                {
                    int at = m.N.Count;
                    m.Tri(p[i], p[i + 1], p[i + 2], default, default, default);
                    Rgb c = color * (o.Shade * (m.N[at].Y < -.6 ? .7 : 1));
                    for (int k = 0; k < 3; k++) { m.C[at + k] = c; m.Part.Add(o.Part); m.Joint.Add((o.Joint, o.Knee)); }
                }
            }
            return m;
        }
    }
}
