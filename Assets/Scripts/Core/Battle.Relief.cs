using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core
{
    /// <summary>還沒到的軍隊。</summary>
    public sealed class Relief
    {
        public int Side;
        /// <summary>戰場時間幾秒時進場。</summary>
        public double At;
        public Approach From;
        public List<Unit> Units;
    }

    /// <summary>援軍：時間到了從場邊進來。進場前不在場上，也不算人數；但這一方還有援軍要來，就還沒輸。</summary>
    public sealed partial class Battle
    {
        public readonly List<Relief> Coming = new List<Relief>();
        private int born;

        /// <summary>這一方還有軍隊在路上。</summary>
        public bool Awaits(int side) { foreach (Relief r in Coming) if (r.Side == side) return true; return false; }

        /// <summary>場上的和還沒到的部隊。</summary>
        public IEnumerable<Unit> Everyone => Units.Concat(Coming.SelectMany(r => r.Units));

        private void Arrivals()
        {
            for (int i = 0; i < Coming.Count; i++)
            {
                Relief r = Coming[i];
                if (T < r.At) continue;
                Coming.RemoveAt(i--);
                Enter(r);
            }
        }

        /// <summary>進場的人離敵人至少這麼遠。</summary>
        private const double Clearing = 45;

        private void Enter(Relief r)
        {
            // 排隊形時當作從自己那一邊出發：前緣離中線最近，往後排。換算成「離場邊多遠」和「沿場邊多遠」，再轉到要進來的那一邊
            double home = r.Side == 0 ? 1 : -1, back = r.Units.Max(u => u.Z * home + Deep(u, u.Files));
            Bounds2 b = Sc.Bounds;
            Approach from = r.From;
            double nx = 0, nz = 0, ex, ez, lo, hi;      // 進場的方向、場邊的中點、沿場邊可以站的範圍
            if (Fort != null)
            {
                // 攻城：援軍都從城外來。守方的「同方向」「背後」都是圍城的人背後
                home = Fort.Out;
                if (r.Side == Fort.Holder && from == Approach.Same) from = Approach.Behind;
                if (r.Side == Fort.Holder && from == Approach.Behind || r.Side != Fort.Holder && from == Approach.Behind) from = Approach.Same;
            }
            if (from == Approach.Left || from == Approach.Right)
            {
                nx = (from == Approach.Left ? 1 : -1) * home;
                ex = nx > 0 ? b.X0 : b.X1; ez = 0; lo = b.Z0 + 6; hi = b.Z1 - 6;
                if (Fort != null)
                {
                    double near = Fort.ZOf(56), far = Fort.ZOf(Fort.Start + 76);
                    lo = Math.Min(near, far); hi = Math.Max(near, far);
                }
            }
            else
            {
                nz = (from == Approach.Same ? -1 : 1) * home;
                ex = 0; ez = nz > 0 ? b.Z0 : b.Z1; lo = b.X0 + 6; hi = b.X1 - 6;
            }
            double a = M.Atan2(nz, nx), half = r.Units.Max(u => Math.Abs(u.X) + u.Files * u.T.Gap / 2), mid = (lo + hi) / 2, room = Math.Max(0, (hi - lo) / 2 - half);
            List<Unit> foes = Units.Where(u => u.Side != r.Side && u.Men.Count > 0).ToList();
            double best = 0, most = -1e9;
            for (double d = -Math.Floor(room / 10) * 10; d <= room; d += 10)
            {
                double least = 1e9;
                foreach (Unit u in r.Units)
                {
                    (double x, double z) = Spot(u, d);
                    foreach (Unit v in foes) least = Math.Min(least, M.Hyp(x - v.Cx, z - v.Cz) - u.Files * u.T.Gap / 2 - v.Files * v.T.Gap / 2);
                }
                double s = Math.Min(least, Clearing + 30) - Math.Abs(mid + d) * .05;
                if (s > most) { most = s; best = d; }
            }
            (double X, double Z) Spot(Unit u, double d)
            {
                double deep = back + 5 - u.Z * (r.Side == 0 ? 1 : -1), side = mid + d + u.X;
                return nz == 0 ? (ex + nx * deep, side) : (side, ez + nz * deep);
            }
            foreach (Unit u in r.Units)
            {
                (u.X, u.Z) = Spot(u, best);
                u.A = a; u.Cx = u.X; u.Cz = u.Z;
                for (int i = 0; i < u.Men.Count; i++)
                {
                    Man m = u.Men[i];
                    SlotPos(i, u.Men.Count, u.X, u.Z, a, u.Files, u.T, out m.X, out m.Z);
                    Map.Clear(ref m.X, ref m.Z, u.T.Body);
                    m.X = M.Clamp(m.X, b.X0, b.X1); m.Z = M.Clamp(m.Z, b.Z0, b.Z1);
                    m.Px = m.X; m.Pz = m.Z; m.H = m.Ph = Map.Height(m.X, m.Z); m.A = a;
                }
                u.Cmd = Units.Any(v => v.Side == u.Side && v.Cmd);
                Units.Add(u); Men.AddRange(u.Men);
                Total[u.Side] += u.Men.Count;
            }
            power[r.Side] += Strength(r.Units);
            Events.Add(new BattleEvent { Kind = EventKind.Arrive, From = r.From, U = r.Units[r.Units.Count - 1], X = r.Units.Average(u => u.Cx), Z = r.Units.Average(u => u.Cz) });
        }

        private static double Strength(List<Unit> us)
        {
            double k = 0;
            foreach (Unit u in us) foreach (Man m in u.Men) k += m.Hp;
            return k;
        }
    }
}
