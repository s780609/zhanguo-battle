using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core
{
    /// <summary>列陣時一隊要站的位置。</summary>
    public struct LineSlot
    {
        public Unit U;
        public double X, Z, A;
        public int Files;
    }

    /// <summary>玩家對多支部隊同時下的命令。</summary>
    public static partial class Orders
    {
        private const double Gap = 3;

        public static bool Shooter(Unit u) => u.T.Archer && !u.T.Cav;

        private static double MeanAngle(List<Unit> us) => M.Atan2(us.Sum(u => M.Sin(u.A)), us.Sum(u => M.Cos(u.A)));

        internal static void Free(Unit u) { u.Auto = u.Stand = u.Own = false; u.Told++; }

        /// <summary>這一趟走或跑。站著的隊伍不變；要之後每次都跑，看 Unit.Haste。</summary>
        public static void Run(Unit u, bool run)
        {
            if (u.Rout || u.Goal == null && u.Foe == null) return;
            u.Run = run;
            if (run) u.Back = false;
        }

        /// <summary>整群移動，保持彼此的相對位置，到了就面向去的方向；短距離後退則維持原本的朝向。queue 為真就排在現有目的地後面。</summary>
        public static void Move(Battle w, List<Unit> us, double x, double z, bool queue, bool run = false)
        {
            if (w.Fort != null && !queue && ToWall(w, us, x, z, run)) return;
            var at = new List<Goal>();
            foreach (Unit u in us)
                at.Add(queue && u.Queue.Count > 0 ? u.Queue[u.Queue.Count - 1] : queue && u.Goal != null && !u.Own ? u.Goal.Value : new Goal(u.Cx, u.Cz, u.A));
            double cx = at.Average(p => p.X), cz = at.Average(p => p.Z), far = M.Hyp(x - cx, z - cz), mean = M.Atan2(at.Sum(p => M.Sin(p.A)), at.Sum(p => M.Cos(p.A)));
            double turn = far > 5 ? M.AngDiff(M.Atan2(z - cz, x - cx) - mean) : 0;
            if (far < 12 && !run && Math.Abs(turn) > 1.75 && us.All(u => !u.T.Cav)) turn = 0;
            // 往回走時各隊的左右位置不變，免得互相穿過去
            double rot = Math.Abs(turn) < 2.1 ? turn : 0, c = M.Cos(rot), s = M.Sin(rot), way = M.Atan2(z - cz, x - cx);
            var to = new Goal[us.Count];
            for (int i = 0; i < us.Count; i++)
            {
                double ox = at[i].X - cx, oz = at[i].Z - cz;
                to[i] = new Goal(x + ox * c - oz * s, z + ox * s + oz * c, far > 12 ? way : at[i].A + turn);
            }
            MakeRoom(w, us, to, way, far > 12);
            for (int i = 0; i < us.Count; i++)
            {
                Unit u = us[i];
                double tx = to[i].X, tz = to[i].Z, a = to[i].A;
                bool chain = queue && u.Goal != null && !u.Own;      // 部隊長自己要走的路不算，直接換掉
                Free(u);
                if (chain) { u.Queue.Add(new Goal(tx, tz, a)); u.Run |= run || u.Haste; } else w.OrderMove(u, tx, tz, a, 0, false, run || u.Haste);
            }
        }

        /// <summary>一隊排開後佔多大：從中心到兩側、到前後緣。</summary>
        public static void Size(Unit u, int files, out double wide, out double deep)
        {
            int n = Math.Max(1, u.Men.Count), f = Math.Max(1, Math.Min(files, n));
            double pad = u.T.Big ? 2.8 : u.T.Cav ? 1.3 : .6;
            wide = (f - 1) / 2.0 * u.T.Gap + pad;
            deep = (Math.Ceiling(n / (double)f) - 1) / 2 * u.T.Deep + pad;
        }

        /// <summary>目的地疊在一起的隊伍互相讓開，往重疊較少的方向讓。全體的中心不動。</summary>
        private static void Part(List<Unit> us, Goal[] to, double a)
        {
            double c = M.Cos(a), s = M.Sin(a);
            for (int round = 0; round < 80; round++)
            {
                bool still = true;
                for (int i = 0; i < us.Count; i++)
                    for (int j = i + 1; j < us.Count; j++)
                    {
                        Size(us[i], us[i].Files, out double w0, out double d0);
                        Size(us[j], us[j].Files, out double w1, out double d1);
                        double dx = to[j].X - to[i].X, dz = to[j].Z - to[i].Z, fwd = dx * c + dz * s, side = -dx * s + dz * c, over = w0 + w1 - Math.Abs(side), deep = d0 + d1 - Math.Abs(fwd);
                        if (over <= .02 || deep <= .02) continue;
                        still = false;
                        double f = 0, g = 0;
                        if (over <= deep) g = (over + .1) / 2 * (side < 0 ? -1 : 1); else f = (deep + .1) / 2 * (fwd < 0 ? -1 : 1);
                        double mx = c * f - s * g, mz = s * f + c * g;
                        to[i].X -= mx; to[i].Z -= mz; to[j].X += mx; to[j].Z += mz;
                    }
                if (still) return;
            }
        }

        /// <summary>這一隊排開後要整個在界內，中心得往裡面移多少。</summary>
        private static (double X, double Z) Inward(Battle w, Unit u, Goal g)
        {
            Size(u, u.Files, out double wide, out double deep);
            double c = Math.Abs(M.Cos(g.A)), s = Math.Abs(M.Sin(g.A)), rx = Math.Max(4, c * deep + s * wide), rz = Math.Max(4, s * deep + c * wide);
            Bounds2 b = w.Sc.Bounds;
            return (M.Clamp(g.X, b.X0 + rx, b.X1 - rx) - g.X, M.Clamp(g.Z, b.Z0 + rz, b.Z1 - rz) - g.Z);
        }

        /// <summary>
        /// 這個落點在界內、不在深水，又沒有疊到 there 裡的隊伍。離別的隊伍留一公尺，同一批（us）的可以並肩貼著。
        /// want 是玩家點的位置：自己點在水裡的就照點的。
        /// </summary>
        private static bool Clear(Battle w, Unit u, Goal g, Goal want, List<Unit> us, List<(Unit U, Goal G)> there)
        {
            if (w.Map.Deep(g.X, g.Z) > .3 && w.Map.Deep(want.X, want.Z) <= .3) return false;
            (double ix, double iz) = Inward(w, u, g);
            if (Math.Abs(ix) + Math.Abs(iz) > .01) return false;
            foreach ((Unit v, Goal at) in there) if (Battle.Overlap(u, g, v, at, us.Contains(v) ? 0 : 1, out _, out _, out double deep) && deep >= .05) return false;
            return true;
        }

        /// <summary>
        /// 落點互相讓開，也讓開沒選到的友軍要去或站著的地方；動的只有這次下令的隊伍，而且不會讓到地圖外面。
        /// all 為假時，這批隊伍彼此保持原本的相對位置。推了還是疊著（夾在兩隊中間、頂到邊界）就改找最近的空位。
        /// </summary>
        internal static void MakeRoom(Battle w, List<Unit> us, Goal[] to, double a, bool all)
        {
            var from = (Goal[])to.Clone();
            List<(Unit U, Goal G)> there = Push(w, us, to, a, all);
            if (all)
            {
                for (int i = 0; i < us.Count; i++)
                {
                    if (!Clear(w, us[i], to[i], from[i], us, there)) to[i] = Near(w, us, to, from, new[] { i }, from[i], there);
                    there.Add((us[i], to[i]));
                }
                return;
            }
            var every = Enumerable.Range(0, us.Count).ToArray();
            if (us.Count == 0 || every.All(i => Clear(w, us[i], to[i], from[i], us, there))) return;
            Array.Copy(from, to, to.Length);
            Goal g = Near(w, us, to, from, every, to[0], there);
            double mx = g.X - to[0].X, mz = g.Z - to[0].Z;
            for (int i = 0; i < us.Count; i++) { to[i].X += mx; to[i].Z += mz; }
        }

        /// <summary>which 這幾隊一起平移，第一隊從 want 起一圈一圈往外找，找到全部放得下的地方；都放不下就維持 want。</summary>
        private static Goal Near(Battle w, List<Unit> us, Goal[] to, Goal[] from, int[] which, Goal want, List<(Unit U, Goal G)> there)
        {
            Goal head = to[which[0]];
            for (double r = 0; r <= 100; r += 2)
            {
                int n = r == 0 ? 1 : (int)Math.Ceiling(Math.PI * r / 2) * 2;      // 圓上約兩公尺一個，從正後方開始往兩邊
                for (int k = 0; k < n; k++)
                {
                    double at = want.A + Math.PI + Math.PI * 2 / n * ((k + 1) / 2) * (k % 2 == 0 ? 1 : -1), x = want.X + M.Cos(at) * r, z = want.Z + M.Sin(at) * r;
                    if (r > 0 && w.Map.Deep(x, z) > .3) continue;
                    if (which.All(i => Clear(w, us[i], new Goal(to[i].X - head.X + x, to[i].Z - head.Z + z, to[i].A), from[i], us, there))) return new Goal(x, z, head.A);
                }
            }
            return want;
        }

        /// <summary>往重疊最少的方向推開。傳回沒選到的友軍要去或站著的地方。</summary>
        private static List<(Unit U, Goal G)> Push(Battle w, List<Unit> us, Goal[] to, double a, bool all)
        {
            var there = new List<(Unit U, Goal G)>();
            foreach (Unit v in w.Units)
                if (us.Count > 0 && v.Side == us[0].Side && v.Live && !v.Hidden && !v.March && v.Foe == null && !us.Contains(v))
                    there.Add((v, v.Queue.Count > 0 ? v.Queue[v.Queue.Count - 1] : v.Goal ?? new Goal(v.Cx, v.Cz, v.A)));
            for (int round = 0; round < 60; round++)
            {
                if (all) Part(us, to, a);
                double mx = 0, mz = 0;
                bool still = true;
                for (int i = 0; i < us.Count; i++)
                    foreach ((Unit v, Goal g) in there)
                    {
                        if (!Battle.Overlap(us[i], to[i], v, g, 1, out double nx, out double nz, out double deep) || deep < .05) continue;
                        still = false;
                        double x = -nx * (deep + .1), z = -nz * (deep + .1);
                        if (all) { to[i].X += x; to[i].Z += z; } else { mx = x; mz = z; }
                    }
                if (still) break;
                if (!all) for (int i = 0; i < us.Count; i++) { to[i].X += mx; to[i].Z += mz; }
            }
            return there;
        }

        /// <summary>
        /// 框選很多隊點一個敵隊：最近的幾隊打它，其他的分給它旁邊的敵隊，挑順路又剋得動的，已經有人打的往後排。
        /// 旁邊沒有別的敵隊就全部打它。弓弩和主將一律照點的打。
        /// </summary>
        private static Dictionary<Unit, Unit> Share(Battle w, List<Unit> us, Unit foe)
        {
            Dictionary<Unit, Unit> to = us.ToDictionary(u => u, u => foe);
            List<Unit> near = w.Units.Where(v => v != foe && v.Side == foe.Side && v.Live && !v.Hidden && v.Dist(foe) < Pace.ShareNear).ToList();
            List<Unit> rest = us.Where(u => !u.T.Archer && u.General == null).OrderBy(u => u.Dist(foe)).Skip(Pace.ShareMost).ToList();
            if (near.Count == 0) return to;
            Dictionary<Unit, int> sent = near.ToDictionary(v => v, v => 0);
            foreach (Unit u in rest)
            {
                Unit best = near.OrderBy(v => u.Dist(v) + sent[v] * 25 - M.Clamp(Commander.Even(u, v), -1, 1) * 10 + (u.T.Cav && v.T.Arm == Arm.Pole ? 30 : 0)).First();
                to[u] = best; sent[best]++;
            }
            return to;
        }

        public static void Attack(Battle w, List<Unit> us, Unit foe, bool run = false)
        {
            Dictionary<Unit, Unit> to = Share(w, us, foe);
            foreach (Unit u in us) { Free(u); w.OrderAttack(u, to[u], run || u.Haste); }
        }

        public static void Hold(Battle w, List<Unit> us)
        {
            foreach (Unit u in us) { Free(u); u.Stand = true; w.OrderHold(u); }
        }

        /// <summary>全軍出擊：馬陵的弩兵留在山上放箭，自由會戰的主將留在後面。</summary>
        public static void AllOut(Battle w)
        {
            if (w.Fort != null) { Assault(w, 0); return; }
            Charge(w);
        }

        /// <summary>野戰的全軍出擊。一張天下裡，附近沒有敵人的、還在城裡的不動。</summary>
        public static void Charge(Battle w)
        {
            foreach (Unit u in w.Units)
            {
                if (u.Side != 0 || !u.Live || (w.Sc.Field ? u.General != null : u.T.Archer) || u.Calm || u.Inside) continue;
                Free(u);
                u.Auto = true;
                Unit f = w.NearestFoe(u, true);
                if (f != null) w.OrderAttack(u, f, u.Haste);
            }
        }

        /// <summary>沿 A 到 B 排開：近戰在前，弩兵在後，主將殿後。線太短回傳 null。</summary>
        public static List<LineSlot> Line(List<Unit> us, double ax, double az, double bx, double bz)
        {
            double vx = bx - ax, vz = bz - az, len = M.Hyp(vx, vz);
            if (len < 3 || us.Count == 0) return null;
            double a = M.Atan2(-vx, vz), ex = vx / len, ez = vz / len, fx = M.Cos(a), fz = M.Sin(a);
            double av = MeanAngle(us), sx = -M.Sin(av), sz = M.Cos(av), mx = (ax + bx) / 2, mz = (az + bz) / 2;
            List<Unit> rest = us.Where(u => u.General == null || us.Count == 1).ToList(), lead = us.Where(u => !rest.Contains(u)).ToList();
            var result = new List<LineSlot>();
            double back = 0, prev = 0;
            foreach (List<Unit> row in new[] { rest.Where(u => !Shooter(u)).ToList(), rest.Where(Shooter).ToList(), lead })
            {
                if (row.Count == 0) continue;
                M.StableSort(row, u => u.Cx * sx + u.Cz * sz);
                double sum = row.Sum(u => u.Men.Count * u.T.Gap), room = len - Gap * (row.Count - 1), total = Gap * (row.Count - 1), depth = 0;
                var files = new int[row.Count];
                for (int i = 0; i < row.Count; i++)
                {
                    int n = row[i].Men.Count;
                    files[i] = (int)M.Clamp(Math.Floor(room * n / sum + .5) + 1, Math.Min(3, n), Math.Max(3, (n + 1) / 2));
                    total += (files[i] - 1) * row[i].T.Gap;
                    depth = Math.Max(depth, Math.Ceiling(n / (double)files[i]) * row[i].T.Deep);
                }
                if (prev > 0) back += prev / 2 + depth / 2 + 3;
                prev = depth;
                double p = -total / 2;
                for (int i = 0; i < row.Count; i++)
                {
                    double wide = (files[i] - 1) * row[i].T.Gap, k = p + wide / 2;
                    p += wide + Gap;
                    result.Add(new LineSlot { U = row[i], A = a, Files = files[i], X = mx + ex * k - fx * back, Z = mz + ez * k - fz * back });
                }
            }
            return result;
        }

        public static void Apply(Battle w, List<LineSlot> plan, bool run = false)
        {
            foreach (LineSlot o in plan) { Free(o.U); w.OrderMove(o.U, o.X, o.Z, o.A, o.Files, false, run || o.U.Haste); }
        }
    }
}
