using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Zhanguo.Core;

namespace Zhanguo.Art
{
    /// <summary>送進顯示卡的頂點。Unity 的 z 向北，和規則、模型相反，所以 z 都取負，三角形也反過來繞。</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct Vtx
    {
        public float X, Y, Z, Nx, Ny, Nz;
        public byte R, G, B, A;
    }

    /// <summary>會動的模型多帶關節；A 是零件編號。</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct JointVtx
    {
        public Vtx V;
        public float Jx, Jy, Jz, Knee;
    }

    public static class Packing
    {
        private static byte B(double v) => (byte)Math.Max(0, Math.Min(255, v * 255 + .5));

        /// <summary>輸出順序：每個三角形的後兩點對調。</summary>
        private static int Src(int i) => i % 3 == 0 ? i : i % 3 == 1 ? i + 1 : i - 1;

        private static Vtx Make(V3 p, V3 n, Rgb c, byte a) => new Vtx { X = (float)p.X, Y = (float)p.Y, Z = (float)-p.Z, Nx = (float)n.X, Ny = (float)n.Y, Nz = (float)-n.Z, R = B(c.R), G = B(c.G), B = B(c.B), A = a };

        /// <summary>靜物的 A 是「多不會動」：255 不動，0 是風吹時晃得最大。</summary>
        private static byte Still(MeshData m, int k) => m.Sway.Count == 0 ? (byte)255 : B(1 - Math.Min(1, m.Sway[k]));

        public static Vtx[] Still(MeshData m)
        {
            var v = new Vtx[m.P.Count];
            for (int i = 0; i < v.Length; i++) { int k = Src(i); v[i] = Make(m.P[k], m.N[k], m.C[k], Still(m, k)); }
            return v;
        }

        public static JointVtx[] Moving(MeshData m)
        {
            var v = new JointVtx[m.P.Count];
            for (int i = 0; i < v.Length; i++)
            {
                int k = Src(i);
                (V3 j, double knee) = m.Joint[k];
                v[i] = new JointVtx { V = Make(m.P[k], m.N[k], m.C[k], (byte)m.Part[k]), Jx = (float)j.X, Jy = (float)j.Y, Jz = (float)j.Z, Knee = (float)knee };
            }
            return v;
        }

        /// <summary>把一棵樹或一叢草照它的位置、轉向、大小、顏色從 at 開始寫進一大塊模型，回傳下一個位置。</summary>
        public static int Plant(Vtx[] to, int at, MeshData m, Spot s)
        {
            double c = Math.Cos(s.Turn), n = Math.Sin(s.Turn);
            V3 Turn(double x, double y, double z) => new V3(x * c + z * n, y, z * c - x * n);
            for (int i = 0; i < m.P.Count; i++)
            {
                int k = Src(i);
                V3 p = m.P[k], q = m.N[k];
                Rgb t = m.C[k];
                to[at++] = Make(Turn(p.X * s.Size, p.Y * s.Tall, p.Z * s.Size) + new V3(s.X, s.Y, s.Z), Turn(q.X / s.Size, q.Y / s.Tall, q.Z / s.Size).Normalized, new Rgb(t.R * s.Tint.R, t.G * s.Tint.G, t.B * s.Tint.B), Still(m, k));
            }
            return at;
        }
    }

    /// <summary>一個人在畫面上的樣子：位置與轉向（給 Unity 的矩陣）、動作參數。</summary>
    public sealed class Figure
    {
        public readonly Man M;
        /// <summary>矩陣前三欄（向前、向上、向側）和位置，已換成 Unity 的座標。</summary>
        public float Xx, Xy, Xz, Yx, Yy, Yz, Zx, Zz, Px, Py, Pz;
        /// <summary>著色器的 _Anim：步伐、移動量、出手、戒備。</summary>
        public float Step, Move, Swing, Ready;
        /// <summary>著色器的 _Way：腿往哪個方向擺，0 是正前方，正的是右邊（弧度）。</summary>
        public float Way;
        public bool Hidden;
        /// <summary>倒地後就不再變。</summary>
        public bool Settled;
        private readonly double off, size;
        private double fall, aimUntil, lean, guard, thrown;

        private double ready;

        /// <summary>往力道的方向倒：1 是往後仰，-1 是往前撲。</summary>
        private double Back => M.PushX == 0 && M.PushZ == 0 ? off > .5 ? 1 : -1 : M.PushX * Math.Cos(M.A) + M.PushZ * Math.Sin(M.A) < .2 ? 1 : -1;

        public Figure(Man m)
        {
            M = m;
            off = m.Id * 7919 % 100 / 100.0;
            size = 1.12 * (m.Lead ? 1.12 : 1);
        }

        /// <summary>al 是兩步模擬之間的位置（0 到 1），dt 是這一幀的秒數，now 是模擬時間。</summary>
        public void Update(double al, double dt, double now)
        {
            if (Settled) return;
            if (M.Gone && M.Dead <= 0) { Hidden = Settled = true; return; }
            double x = M.Px + (M.X - M.Px) * al, z = M.Pz + (M.Z - M.Pz) * al, h = M.Ph + (M.H - M.Ph) * al, f = 0;
            bool cav = M.U.T.Cav;
            if (M.Dead > 0)
            {
                fall = Math.Min(1, fall + dt * 2.6);
                if (M.Fly > 0) thrown = Math.Min(M.Fly * .2, thrown + M.Fly * dt * .7);      // 被撞死的飛出去一段
                x += M.PushX * thrown; z += M.PushZ * thrown;
                f = Math.Max(fall * fall, lean) * 1.5 * Back;
                h += fall * (cav ? .1 : .22);
                Move = Swing = Ready = 0;
                Settled = fall >= 1;
            }
            else
            {
                Step = (float)(M.Walk + off * 6);
                Move = (float)(Pace.Gait(M.V, M.U.T.Speed) * (cav ? -1 : 1));
                Way += (float)((M.Way - Way) * Math.Min(1, dt * 12));
                Swing = (float)M.Swing;
                if (M.Swing > .4 && !M.Aim) aimUntil = now + 3.5;
                double want = M.Aim ? -1 : M.Foe != null || aimUntil > now ? 1 : 0;      // 戒備：眼前有敵人，或剛放過箭；負的是武卒端弩瞄準
                ready += (want - ready) * Math.Min(1, dt * 6);
                guard += (M.Guard - guard) * Math.Min(1, dt * 14);
                Ready = (float)(ready > -.3 && guard > .02 ? Math.Max(ready, 1) + guard : ready);      // 大於 1 的部分是正在擋
                // 倒地、爬起來，或只是晃一下
                bool down = M.Down > .45;
                lean = down ? Math.Min(1, lean + dt * 4) : Math.Max(0, lean - dt * 2.2);
                f = lean > 0 ? lean * lean * (3 - 2 * lean) * 1.45 * Back : M.Flinch * M.Flinch * (cav ? .07 : .24) * Back;
                h += lean * (cav ? 0 : .15);
                if (lean > 0) Move *= (float)(1 - lean);
            }
            double c = Math.Cos(M.A) * size, s = Math.Sin(M.A) * size, cf = Math.Cos(f), sf = Math.Sin(f);
            Xx = (float)(c * cf); Xy = (float)(sf * size); Xz = (float)(-s * cf);
            Yx = (float)(-c * sf); Yy = (float)(cf * size); Yz = (float)(s * sf);
            Zx = (float)s; Zz = (float)c;
            Px = (float)x; Py = (float)h; Pz = (float)-z;
        }

        /// <summary>跟著身體的一點（模型座標）現在在哪裡，Unity 的座標。身體的起伏和前傾要和著色器 ZgAnimate 的零件 0 一致。</summary>
        public V3 Point(V3 p)
        {
            double ph = Step, mv = Math.Abs(Move), run = Math.Max(0, Math.Min(1, (mv - .6) / .3)), a, cy;
            double x = p.X, y = p.Y;
            if (M.U.T.Cav) { y += Math.Abs(Math.Cos(ph)) * mv * .1; a = Math.Sin(ph) * .06 * run; cy = 1.1; }
            else { a = -.2 * run; cy = .9; }
            double k = Math.Cos(a), s = Math.Sin(a), qx = k * x - s * (y - cy), qy = s * x + k * (y - cy) + cy;
            if (!M.U.T.Cav) qy += -(1 - Math.Cos(Math.Sin(ph) * mv * .75)) * .9 * (1 - run) + (Math.Abs(Math.Cos(ph)) * .11 - .1) * run;
            double z = -p.Z;
            return new V3(Xx * qx + Yx * qy + Zx * z + Px, Xy * qx + Yy * qy + Py, Xz * qx + Yz * qy + Zz * z + Pz);
        }

        /// <summary>有模型檔的用哪一級：0 最細。k 是離鏡頭的公尺數。</summary>
        public static int Detail(double k, bool high) => high ? (k < 16 ? 0 : k < 50 ? 1 : 2) : k < 18 ? 1 : 2;
    }
}
