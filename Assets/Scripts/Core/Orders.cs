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
    public static class Orders
    {
        private const double Gap = 3;

        public static bool Shooter(Unit u) => u.T.Range > 0 && !u.T.Cav;

        private static double MeanAngle(List<Unit> us) => M.Atan2(us.Sum(u => M.Sin(u.A)), us.Sum(u => M.Cos(u.A)));

        private static void Free(Unit u) => u.Auto = u.Stand = false;

        /// <summary>走或跑。站著的隊伍不變。</summary>
        public static void Run(Unit u, bool run)
        {
            if (u.Rout || u.Goal == null && u.Foe == null) return;
            u.Run = run;
            if (run) u.Back = false;
        }

        /// <summary>整群移動，保持彼此的相對位置，到了就面向去的方向；短距離後退則維持原本的朝向。queue 為真就排在現有目的地後面。</summary>
        public static void Move(Battle w, List<Unit> us, double x, double z, bool queue, bool run = false)
        {
            var at = new List<Goal>();
            foreach (Unit u in us)
                at.Add(queue && u.Queue.Count > 0 ? u.Queue[u.Queue.Count - 1] : queue && u.Goal != null ? u.Goal.Value : new Goal(u.Cx, u.Cz, u.A));
            double cx = at.Average(p => p.X), cz = at.Average(p => p.Z), far = M.Hyp(x - cx, z - cz), mean = M.Atan2(at.Sum(p => M.Sin(p.A)), at.Sum(p => M.Cos(p.A)));
            double turn = far > 5 ? M.AngDiff(M.Atan2(z - cz, x - cx) - mean) : 0;
            if (far < 12 && !run && Math.Abs(turn) > 1.75 && us.All(u => !u.T.Cav)) turn = 0;
            // 往回走時各隊的左右位置不變，免得互相穿過去
            double rot = Math.Abs(turn) < 2.1 ? turn : 0, c = M.Cos(rot), s = M.Sin(rot);
            for (int i = 0; i < us.Count; i++)
            {
                Unit u = us[i];
                double ox = at[i].X - cx, oz = at[i].Z - cz, tx = x + ox * c - oz * s, tz = z + ox * s + oz * c, a = at[i].A + turn;
                Free(u);
                if (queue && u.Goal != null) { u.Queue.Add(new Goal(tx, tz, a)); u.Run |= run; } else w.OrderMove(u, tx, tz, a, 0, false, run);
            }
        }

        public static void Attack(Battle w, List<Unit> us, Unit foe, bool run = false)
        {
            foreach (Unit u in us) { Free(u); w.OrderAttack(u, foe, run); }
        }

        public static void Hold(Battle w, List<Unit> us)
        {
            foreach (Unit u in us) { u.Auto = false; u.Stand = true; w.OrderHold(u); }
        }

        /// <summary>全軍出擊：馬陵的弩兵留在山上放箭，自由會戰的主將留在後面。</summary>
        public static void AllOut(Battle w)
        {
            foreach (Unit u in w.Units)
            {
                if (u.Side != 0 || !u.Live || (w.Sc.Field ? u.General != null : u.T.Range > 0)) continue;
                u.Stand = false;
                u.Auto = true;
                Unit f = w.NearestFoe(u, true);
                if (f != null) w.OrderAttack(u, f);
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
                    depth = Math.Max(depth, Math.Ceiling(n / (double)files[i]) * row[i].T.Gap);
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
            foreach (LineSlot o in plan) { Free(o.U); w.OrderMove(o.U, o.X, o.Z, o.A, o.Files, false, run); }
        }
    }
}
