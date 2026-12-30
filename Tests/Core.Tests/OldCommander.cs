using System;
using System.Collections.Generic;
using Zhanguo.Core;

namespace Zhanguo.Tests
{
    /// <summary>第三版之前的電腦指揮：等一等、靠近了就各自找最近的敵人打。留著當新 AI 的陪練。</summary>
    public sealed class OldCommander : ICommander
    {
        private readonly Battle w;
        private readonly int side;
        private double? go;
        private readonly HashSet<Unit> flanked = new HashSet<Unit>();

        public OldCommander(Battle battle, int side) { w = battle; this.side = side; }

        public void Step()
        {
            var mine = new List<Unit>();
            var foes = new List<Unit>();
            int lost = 0;
            foreach (Unit u in w.Units)
            {
                if (u.Side == side && u.Rout) lost++;
                if (u.Rout || u.Men.Count == 0) continue;
                if (u.Side != side) foes.Add(u); else if (u.Cmd) mine.Add(u);
            }
            if (mine.Count == 0 || foes.Count == 0) return;
            double near = 1e9, f = side == 1 ? 1 : -1, face = side == 1 ? Math.PI / 2 : -Math.PI / 2;
            foreach (Unit u in mine) if (!u.T.Cav) foreach (Unit v in foes) near = Math.Min(near, u.Dist(v));
            if (go == null && (near < 72 || w.T > 75)) go = w.T;
            foreach (Unit u in mine)
            {
                if (u.Foe != null || u.Busy > 2) continue;
                if (go == null)
                {
                    if (u.Goal != null) continue;
                    Unit v = w.NearestFoe(u);
                    if (!u.T.Cav || u.General != null) w.OrderMove(u, u.Cx, u.Cz + f * 12, face);
                    else if (v != null && (u.Dist(v) < 34 || u.T.Kite)) w.OrderAttack(u, v);
                    continue;
                }
                if (u.General != null)
                {
                    if (w.T - go.Value > 32 || lost > 1) { Unit v = w.NearestFoe(u, true); if (v != null) w.OrderAttack(u, v); }
                    continue;
                }
                if (u.T.Cav && !u.T.Kite)
                {
                    if (u.Goal != null) { Unit v = w.NearestFoe(u); if (v != null && u.Dist(v) < 22) w.OrderAttack(u, v); continue; }
                    Unit t = null;
                    double bd = 1e9;
                    foreach (Unit v in foes)
                    {
                        if (!v.T.Archer || v.T.Cav) continue;
                        double d = u.Dist(v) + 60 * w.Map.Wood(v.Cx, v.Cz);
                        if (d < bd) { bd = d; t = v; }
                    }
                    t = t ?? w.NearestFoe(u, true);
                    if (t == null) continue;
                    if (!flanked.Contains(u) && w.Map.Id != "pass") { flanked.Add(u); w.OrderMove(u, (u.Cx < 0 ? -1 : 1) * 80, t.Cz - f * 4, face); }
                    else w.OrderAttack(u, t);
                    continue;
                }
                Unit e = w.NearestFoe(u, !u.T.Archer);
                if (e != null) w.OrderAttack(u, e);
            }
        }
    }
}
