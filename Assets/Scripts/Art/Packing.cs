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

        internal static Vtx Make(V3 p, V3 n, Rgb c, byte a) => new Vtx { X = (float)p.X, Y = (float)p.Y, Z = (float)-p.Z, Nx = (float)n.X, Ny = (float)n.Y, Nz = (float)-n.Z, R = B(c.R), G = B(c.G), B = B(c.B), A = a };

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
        public float Xx, Xy, Xz, Yx, Yy, Yz, Zx, Zy, Zz, Px, Py, Pz;
        /// <summary>著色器的 _Anim：步伐、移動量、出手、戒備。</summary>
        public float Step, Move, Swing, Ready;
        /// <summary>著色器 _Lie 的 x：腿往哪個方向擺，0 是正前方，正的是右邊（弧度）。戰車是輪子滾了多少。</summary>
        public float Way;
        /// <summary>交給著色器的移動量。戰車再減 2，著色器才知道車身不跟著馬前後晃。</summary>
        public float Gait => M.U.T.Big ? Move - 2 : Move;
        /// <summary>手腳鬆開多少：0 是站著的人，1 是完全倒地；負的是翻倒的戰車。大於 0 時 Swing 改放姿勢的亂數。</summary>
        public float Limp;
        /// <summary>地面的正上方在模型座標裡是哪個方向，倒下的人才用。戰車的 Ux 是往哪一邊翻。</summary>
        public float Ux, Uy = 1, Uz;
        /// <summary>弩裝填到哪裡（0 剛射完，1 裝好了）；上弦時腰彎多深：步弩兵踩著弩拉，是 1；武卒用手拉，比較淺；不用弩的是 0。著色器 _Lie 的 y、z。</summary>
        public float Load = 1, Deep;
        /// <summary>弦在裝填到幾成時扣上弩機，和著色器的 ZG_LATCHED 一樣。</summary>
        public const double Latched = .36;
        /// <summary>這個人正在裝填。</summary>
        public static bool Loading(Man m) => m.Aim && m.Foe == null && m.Dead <= 0 && m.Down <= 0 && m.U.Ammo > 0 && m.Load < 1;
        /// <summary>弩兵近身時拔了劍，要換成 ModelFile.Drawn 的模型。</summary>
        public bool Drawn { get; private set; }
        public bool Hidden;
        /// <summary>倒地後就不再變。</summary>
        public bool Settled;
        private readonly double off, size;
        /// <summary>待命時的動作。Calm 是這一隊附近沒有敵人，可以放鬆（Lookout）。</summary>
        public readonly Idle Idle;
        /// <summary>結陣時的姿勢：盾牆、架戟。</summary>
        public readonly Stance Stance;
        /// <summary>近戰時的出手、格擋、挨打。</summary>
        public readonly Duel Duel;
        public bool Calm;
        /// <summary>衣甲的深淺，每個人差一點點。</summary>
        public readonly float Tint;
        private readonly Map map;
        private double fall, aimUntil, lean, guard, thrown;
        // 這個人倒下的樣子：往後仰（1）或往前撲（-1）、倒的時候轉多少、側多少
        private bool posed;
        private double back, turn, roll;

        private double ready;
        // 馬揚蹄：剩多少（1 到 0）、這次揚多高；struck 是上一幀的出手，用來認出新的一擊
        private double rear, high, struck;
        private int blows, asked;
        // 戰車輪子：上一幀在哪裡
        private double lx, lz;
        private bool rolled;
        private const double Haunch = .75, RearTime = .85;      // 後蹄在馬身中心後面多遠；揚一次幾秒

        /// <summary>往力道的方向倒：1 是往後仰，-1 是往前撲。</summary>
        private double Back => M.PushX == 0 && M.PushZ == 0 ? off > .5 ? 1 : -1 : M.PushX * Math.Cos(M.A) + M.PushZ * Math.Sin(M.A) < .2 ? 1 : -1;

        /// <summary>躺著時身體中心離地多高（模型座標），要和著色器 ZgFallen 一致。</summary>
        private const double LieMan = .2, LieHorse = .29;

        /// <summary>有給地圖的話，倒地的人會貼著坡。</summary>
        public Figure(Man m, Map map = null)
        {
            M = m;
            this.map = map;
            off = m.Id * 7919 % 100 / 100.0;
            Deep = m.U.T.Cav || m.U.T.Range <= 0 ? 0 : m.U.T.SideArm ? .35f : 1;
            // 高矮、衣甲的深淺每個人差一點，站在一起才不像同一個人
            size = 1.12 * (m.Lead ? 1.12 : m.U.T.Big ? 1 : 1 + (m.Id * 48271L % 101 / 100.0 - .5) * .06);
            Tint = m.Lead ? 0 : (float)((m.Id * 69621L % 103 / 102.0 - .5) * .18);
            Idle = new Idle(m);
            Stance = new Stance(m);
            Duel = new Duel(m);
        }

        /// <summary>
        /// 選一個倒法。大致順著力道，但每個人轉的角度、仰或趴、側多少都不同；被迎面打中的人有些會先跪再往前栽。
        /// </summary>
        private void Pose()
        {
            if (posed) return;
            posed = true;
            double b = M.Id * 104729L % 97 / 97.0, c = M.Id * 15485863L % 89 / 89.0;
            bool hit = M.PushX != 0 || M.PushZ != 0;
            double push = hit ? Math.Atan2(M.PushZ, M.PushX) : M.A + Math.PI;
            bool front = Math.Cos(push - M.A) < .2;
            back = off < (front ? .6 : .2) ? 1 : -1;
            turn = Math.IEEERemainder((front ? push + Math.PI : push) + (b * 2 - 1) * 1.15 - M.A, Math.PI * 2);
            turn = Math.Max(-1.7, Math.Min(1.7, turn));
            roll = (c < .45 ? (c / .45 * 2 - 1) * .3 : .65 + (c - .45)) * (M.Id % 2 == 0 ? 1 : -1);
            if (M.U.T.Cav) { back = M.Id % 3 == 0 ? -1 : 1; turn *= .75; roll = 0; }
        }

        /// <summary>al 是兩步模擬之間的位置（0 到 1），dt 是這一幀的秒數，now 是模擬時間。</summary>
        /// <summary>被撞飛時離地多高。</summary>
        public double Lift { get; private set; }

        public void Update(double al, double dt, double now)
        {
            if (Settled) return;
            if (M.Gone && M.Dead <= 0) { Hidden = Settled = true; return; }
            double x = M.Px + (M.X - M.Px) * al, z = M.Pz + (M.Z - M.Pz) * al, h = M.Ph + (M.H - M.Ph) * al, f = 0, k;
            bool cav = M.U.T.Cav, big = M.U.T.Big;
            if (M.Dead > 0)
            {
                Pose();
                Launch(M.Fly > 0 ? thrown / (M.Fly * .2) : 1);
                fall = Math.Min(1, fall + dt * (big ? 1.1 : cav ? 1.4 : 1.5 + off * .5));
                if (M.Fly > 0) thrown = Math.Min(M.Fly * .2, thrown + M.Fly * dt * .7);      // 被撞死的飛出去一段
                x += M.PushX * thrown; z += M.PushZ * thrown;
                if (map != null) h = Ground(x, ref z, h, dt);
                k = Math.Max(Drop(fall), Smooth(lean));
                Move = cav ? -.0002f : 0;      // 負的是騎馬
                Ready *= (float)(1 - k);
                Idle.Follow(dt, false, false, true);
                Stance.Follow(dt, false);
                Settled = fall >= 1 && !falling;
            }
            else
            {
                Step = (float)(M.Walk + off * 6);
                Move = (float)((cav ? -Pace.HorseGait(M.V) : Pace.Gait(M.V, M.U.T.Speed)));
                if (big) { Way += rolled ? (float)(((x - lx) * Math.Cos(M.A) + (z - lz) * Math.Sin(M.A)) / (.685 * size)) : 0; lx = x; lz = z; rolled = true; }
                else Way += (float)((M.Way - Way) * Math.Min(1, dt * 12));
                Swing = (float)M.Swing;
                if (M.Swing > .4 && !M.Aim) aimUntil = now + 3.5;
                Load = Deep <= 0 || M.Reload <= 0 ? 1 : M.U.Ammo <= 0 ? 0 : (float)Math.Max(0, M.Load - (M.Cd > 0 ? (1 - al) * Pace.Dt / M.Reload : 0));
                bool shoot = M.Aim && (M.U.T.SideArm || M.Foe == null);
                double want = shoot ? M.Row > 0 && !cav ? -2 : -1 : M.Foe != null || aimUntil > now ? 1 : Stance.Raised;      // 戒備：眼前有敵人、剛打過，或已經擺好架勢；-1 是平端著弓弩瞄準，-2 是後排抬高，箭從前排頭上過去
                ready += (want - ready) * Math.Min(1, dt * 6);
                if (Deep >= 1) Drawn = M.Foe != null ? Drawn || ready > -.15 : Drawn && ready > .2;      // 弩放下來才拔劍；要再舉弩，劍先收起來
                guard += (M.Guard - guard) * Math.Min(1, dt * 14);
                Ready = (float)(ready > -.3 && guard > .02 ? Math.Max(ready, 1) + guard : ready);      // 大於 1 的部分是正在擋
                launch = M.Fly > 0 ? Math.Max(launch, M.Fly) : 0;
                Launch(launch > 0 ? 1 - M.Fly / launch : 1);
                // 倒地、爬起來，或只是晃一下
                bool down = M.Down > .45;
                if (down) Pose();
                lean = down ? Math.Min(1, lean + dt * 4) : Math.Max(0, lean - dt * 2.2);
                if (lean <= 0) posed = false;
                k = Smooth(lean);
                if (lean > 0) { Move *= (float)(1 - lean); Ready *= (float)(1 - k); }
                else f = M.Flinch * M.Flinch * (cav ? .07 : .24) * Back;
                f += Scale(dt, h) + Incline(x, z, dt, cav);
                Duel.Follow(dt);
                steady = M.V < .8 ? Math.Min(1, steady + dt / .25) : Math.Max(0, steady - dt / .2);
                Idle.Follow(dt, Calm && Math.Abs(Move) < .53, M.V < .3, M.Foe != null || M.Aim || M.Swing > 0 || M.Flinch > 0 || M.Down > 0);
                Stance.Follow(dt, M.V < .3);
            }
            if (cav && !big) f += Rear(dt, k, now);
            Limp = (float)(big ? -k : k);
            if (k > 0) Swing = (float)off;
            Lay(x, h + Lift, z, big ? 0 : k, f, cav);
            if (big) { Ux = (float)back; Uy = 1; Uz = 0; }
        }

        /// <summary>手腳要去哪裡：平常照 Idle，結陣時蓋上 Stance。只有看得到的人才要算。</summary>
        public void Act(double now) { Idle.Pose(now); Stance.Pose(Idle, now); if (climb <= 0) Duel.Pose(Idle, Stance, Limp > 0 ? 0 : Ready, Drawn, steady, Strides.Running(Math.Abs(Move))); else Stance.Climb(Idle, Smooth(climb), high0 / Rung * Math.PI); }

        /// <summary>梯子上往前傾多少，和梯子平行；踏一格多高。</summary>
        private const double Lean = .42, Rung = .42;
        private double climb, high0, still = double.NaN, speed, shove;
        private bool falling;

        /// <summary>在雲梯上：身體貼著梯子，手腳輪流往上。回傳前傾的角度。</summary>
        private double Scale(double dt, double h)
        {
            bool on = M.On != null && M.On.Ladder && h > .9 && h < map.Fort.Top + .6;
            climb = on ? Math.Min(1, climb + dt * 3) : Math.Max(0, climb - dt * 3);
            if (climb <= 0) return 0;
            high0 = h;
            if (on) { Step = (float)(h / Rung * Math.PI); Move = Math.Max(Move, .5f); }
            return -Lean * Smooth(climb);
        }

        /// <summary>倒下的人落在哪裡：牆上的留在牆上，梯子上的摔到牆腳。</summary>
        private double Ground(double x, ref double z, double h, double dt)
        {
            double low = map.Height(x, z);
            falling = false;
            if (map.Fort == null) return low;
            if (double.IsNaN(still)) still = h;
            if (still < low + .5) return still = low;      // 站在地上，包括門洞裡
            // 掛在女牆外面的往外翻，才不會停在半空中
            double o = map.Fort.O(z), edge = Fort.Half + .7 + off;
            if (o > Fort.WalkOut && o < edge) { shove = Math.Min(edge - o, shove + dt * 4); z = map.Fort.ZOf(o + shove); }
            double to = o > Fort.WalkOut ? o + shove > Fort.Half ? low : still : map.Surface(x, z);
            speed += 9.8 * dt;
            still = Math.Max(to, still - speed * dt);
            if (still <= to) speed = 0;
            falling = still > to;
            return still;
        }

        private double steady, grade, slant;
        private int looked;

        /// <summary>
        /// 上坡身體往前傾、下坡往後坐，走得越快越明顯；馬和車整個跟著坡面仰起或低頭。回傳往後仰的角度。
        /// 坡度隔幾幀量一次，每個人錯開。
        /// </summary>
        private double Incline(double x, double z, double dt, bool cav)
        {
            if (map == null) return 0;
            if (looked++ == 0 || (looked + M.Id) % 5 == 0)
            {
                double c = Math.Cos(M.A) * .9, s = Math.Sin(M.A) * .9;
                grade = M.On != null || M.H > map.Height(x, z) + .5 ? 0 : Math.Max(-.7, Math.Min(.7, (map.Height(x + c, z + s) - map.Height(x - c, z - s)) / 1.8));
            }
            double want = cav ? Math.Atan(grade) : -Math.Atan(grade) * (.3 + .35 * Math.Min(1, M.V / 2.5));
            slant += (want - slant) * Math.Min(1, dt * 5);
            return slant;
        }

        private double launch;

        /// <summary>飛到一半最高，落地回到 0。done 是飛了幾成。馬和車不會飛。</summary>
        private void Launch(double done)
        {
            done = Math.Max(0, Math.Min(1, done));
            Lift = M.U.T.Cav || M.Fly < 0 ? 0 : Math.Max(launch, M.Fly) * .1 * 4 * done * (1 - done);
        }

        /// <summary>騎手出手時馬揚起前蹄，每次高低不同；接戰時排在後面的馬也會躁動。回傳仰起的角度。</summary>
        private double Rear(double dt, double fallen, double now)
        {
            if (rear <= 0 && fallen <= 0)
            {
                double r = (M.Id * 31 + blows * 17) % 10 / 10.0;
                int beat = (int)(now * 2);      // 每半秒看一次，平均六秒輪到一次
                if (M.Swing > struck + .3) { rear = 1; high = .16 + r * .26; blows++; }
                else if (M.U.Touch > 0 && M.V < 1 && beat != asked && (M.Id * 7919L + beat * 104729L) % 1009 % 12 == 0) { rear = 1; high = .05 + r * .1; blows++; }
                asked = beat;
            }
            struck = M.Swing;
            rear = fallen > 0 ? 0 : Math.Max(0, rear - dt / RearTime);
            double up = Math.Sin(rear * Math.PI);
            return high * up * up;
        }

        private static double Smooth(double t) => t * t * (3 - 2 * t);

        /// <summary>先軟腳、再加速倒下，落地時輕輕彈一下。</summary>
        private static double Drop(double t) => t < .8 ? Math.Pow(t / .8, 2.2) : 1 - .05 * Math.Sin((t - .8) / .2 * Math.PI);

        /// <summary>算出矩陣。k 是倒下多少，f 是站著時晃的角度。</summary>
        private void Lay(double x, double h, double z, double k, double f, bool cav)
        {
            // 模型三軸在「面向 +x 的人」眼中的方向（x 向前、y 向上、z 向右）
            V3 ax, ay, az;
            double a = M.A + turn * k + (cav ? 0 : Idle.Still * (off - .5) * .34);      // 站定時各自偏一點，不會全部像尺量的
            if (cav && k > 0)      // 馬往旁邊倒
            {
                double q = 1.5 * k, c = Math.Cos(q), s = Math.Sin(q) * back;
                ax = new V3(1, 0, 0); ay = new V3(0, c, s); az = new V3(0, -s, c);
            }
            else
            {
                double q = k > 0 ? 1.5 * k * back : f, r = roll * k, c = Math.Cos(q), s = Math.Sin(q), cr = Math.Cos(r), sr = Math.Sin(r);
                ax = new V3(cr * c, cr * s, sr); ay = new V3(-s, c, 0); az = new V3(-sr * c, -sr * s, cr);
            }
            Ux = (float)ax.Y; Uy = (float)ay.Y; Uz = (float)az.Y;
            double ca = Math.Cos(a), sa = Math.Sin(a);
            V3 tilt = new V3(0, 1, 0);
            if (map != null && k > 0)
            {
                double gx = (map.Height(x + .7, z) - map.Height(x - .7, z)) / 1.4 * k, gz = (map.Height(x, z + .7) - map.Height(x, z - .7)) / 1.4 * k;
                tilt = new V3(-gx, 1, -gz).Normalized;
            }
            var about = new V3(tilt.Z, 0, -tilt.X);      // 把正上方轉到坡面法線的軸
            V3 Out(V3 v)
            {
                var w = new V3(v.X * ca - v.Z * sa, v.Y, v.X * sa + v.Z * ca);
                if (tilt.Y < 1) w = w * tilt.Y + V3.Cross(about, w) + about * (V3.Dot(about, w) / (1 + tilt.Y));
                return w * size;
            }
            ax = Out(ax); ay = Out(ay); az = Out(az);
            Xx = (float)ax.X; Xy = (float)ax.Y; Xz = (float)-ax.Z;
            Yx = (float)ay.X; Yy = (float)ay.Y; Yz = (float)-ay.Z;
            Zx = (float)-az.X; Zy = (float)-az.Y; Zz = (float)az.Z;      // Unity 的 z 和模型相反
            Px = (float)x; Py = (float)(h + k * size * (cav ? LieHorse : LieMan)); Pz = (float)-z;
            if (!cav || k > 0 || f == 0) return;
            // 以後蹄為軸，後蹄才不會陷進地裡
            double fore = (Math.Cos(f) - 1) * Haunch * size;
            Px += (float)(fore * ca); Py += (float)((Math.Sin(f) - Math.Sin(slant)) * Haunch * size);      // 跟著坡傾斜時中心不動，揚蹄才抬高
             Pz -= (float)(fore * sa);
        }

        /// <summary>跟著身體的一點（模型座標）現在在哪裡，Unity 的座標。身體的起伏和前傾要和著色器 ZgAnimate 的零件 0 一致。</summary>
        public V3 Point(V3 p)
        {
            double ph = Step, mv = Math.Abs(Move), qx = p.X, qy = p.Y, z = -p.Z;
            if (M.U.T.Cav)
            {
                double a = M.U.T.Big ? 0 : Hooves.Pitch(ph, mv), k = Math.Cos(a), s = Math.Sin(a);
                qx = k * p.X - s * (p.Y - 1.1);
                qy = s * p.X + k * (p.Y - 1.1) + 1.1 + Hooves.Bob(ph, mv) * (M.U.T.Big ? .35 : 1);
            }
            else
            {
                double run = Strides.Running(mv);
                qy -= (1 - Math.Cos(Math.Sin(ph) * mv * .75)) * .9;
                if (run > 0) { V3 q = Strides.Body(p, ph); qx += (q.X - qx) * run; qy += (q.Y - qy) * run; z -= (q.Z - p.Z) * run; }
            }
            return new V3(Xx * qx + Yx * qy + Zx * z + Px, Xy * qx + Yy * qy + Zy * z + Py, Xz * qx + Yz * qy + Zz * z + Pz);
        }

        /// <summary>有模型檔的用哪一級：0 最細。k 是離鏡頭的公尺數。</summary>
        public static int Detail(double k, bool high) => high ? (k < 16 ? 0 : k < 50 ? 1 : 2) : k < 18 ? 1 : 2;
    }
}
