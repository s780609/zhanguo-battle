using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core
{
    /// <summary>攻城時對多支部隊下的命令。</summary>
    public static partial class Orders
    {
        /// <summary>攻方的弓弩站在離牆多遠的地方掩護。</summary>
        private const double Cover = 58;

        /// <summary>點在城牆或城門上：步兵上牆、撞門。點的是普通地面就回傳 false。</summary>
        private static bool ToWall(Battle w, List<Unit> us, double x, double z, bool run)
        {
            Fort f = w.Fort;
            if (us.Count == 0) return false;
            if (us[0].Side != f.Holder && f.AtGate(x, z) && !w.Gate.Free) { Breach(w, us, run); return true; }
            if (f.Deck(x, z) == null) return false;
            List<Unit> foot = us.Where(u => !u.T.Cav).ToList();
            foreach (Unit u in foot) Free(u);
            Mount(w, foot, x, run);
            foreach (Unit u in us) if (u.T.Cav) { Free(u); w.OrderMove(u, x, f.ZOf((w.Place(u) == Ward.In ? -1 : 1) * 26), null, 0, false, run || u.Haste); }
            return true;
        }

        /// <summary>幾隊一起上牆，以 x 為中心左右排開，原本在左邊的還是在左邊。</summary>
        private static void Mount(Battle w, List<Unit> us, double x, bool run)
        {
            us = us.OrderBy(u => u.Cx).ToList();
            double[] wide = us.Select(u => Math.Max(10, u.Men.Count * .28)).ToArray();      // 牆上三排，一個人佔 .84 公尺
            double at = Math.Max(w.Fort.Mid - Fort.Edge + 6, Math.Min(w.Fort.Mid + Fort.Edge - 6 - wide.Sum(), x - wide.Sum() / 2));
            for (int i = 0; i < us.Count; i++)
            {
                w.OrderMove(us[i], at + wide[i] / 2, w.Fort.ZOf(0), null, 0, false, run || us[i].Haste);
                at += wide[i];
            }
        }

        /// <summary>打城門：推衝車的那隊去撞，沒有就由離得最近的步兵去；其他人在後面等門開。</summary>
        public static void Breach(Battle w, List<Unit> us, bool run = false)
        {
            Fort f = w.Fort;
            Unit first = us.Where(u => !u.T.Cav && !(u.T.Archer && u.Ammo > 0)).OrderBy(u => u.Engine != null && u.Engine.Ram ? 0 : u.Engine != null ? 2 : 1).ThenBy(u => M.Hyp(u.Cx - f.Gate, u.Cz - f.Z)).FirstOrDefault();
            List<Unit> rest = us.Where(u => u != first).OrderBy(u => u.Cx).ToList();
            if (first != null) { Free(first); w.OrderBreach(first, run || first.Haste); }
            double span = rest.Sum(Wide), at = f.Gate - span / 2;
            foreach (Unit u in rest)
            {
                Free(u);
                double side = w.Place(u) == Ward.In ? -1 : 1;
                w.OrderMove(u, M.Clamp(at + Wide(u) / 2, f.Mid - Fort.Edge + 10, f.Mid + Fort.Edge - 10), f.ZOf(side * 46), side > 0 ? -f.Facing : f.Facing, 0, false, run || u.Haste);
                at += Wide(u);
            }
        }

        private static double Wide(Unit u) { Size(u, u.Files, out double wide, out _); return wide * 2 + Gap; }

        /// <summary>全軍攻城：衝車撞門，推雲梯的去架梯子，其他步兵跟在最近的梯子後面，弓弩到牆前掩護；車騎和主將等城門開。</summary>
        public static void Assault(Battle w, int side)
        {
            Fort f = w.Fort;
            List<Unit> us = w.Units.Where(u => u.Side == side && u.Live && w.Besets(u)).ToList();
            if (side == f.Holder || us.Count == 0) return;
            List<Unit> ready = us.Where(u => w.Place(u) == Ward.Out && u.Via == null && !u.Breach && u.Busy < 3).ToList();
            List<Unit> foot = ready.Where(u => !u.T.Cav && !(u.T.Archer && u.Ammo > 0)).ToList();
            if (!w.Gate.Free && !us.Any(u => u.Breach))
            {
                Unit ram = foot.FirstOrDefault(u => u.Engine != null && u.Engine.Ram) ?? (foot.Count > 1 ? null : foot.FirstOrDefault(u => w.Ladders.Count == 0));
                if (ram != null) { Free(ram); w.OrderBreach(ram, ram.Haste); foot.Remove(ram); }
            }
            List<double> spots = w.Ladders.Select(s => s.X).ToList();
            foreach (Unit u in foot.Where(u => u.Engine != null)) { double x = f.Hook(u.Engine.X); spots.Add(x); Free(u); w.OrderMove(u, x, f.ZOf(0), null, 0, false, u.Haste); }
            foreach (Unit u in foot.Where(u => u.Engine == null))
            {
                Free(u);
                if (w.Gate.Free) w.OrderMove(u, f.Gate, f.ZOf(-34), -f.Facing, 0, false, u.Haste);
                else if (spots.Count > 0) { double x = spots.OrderBy(s => Math.Abs(s - u.Cx)).First(); w.OrderMove(u, x, f.ZOf(0), null, 0, false, u.Haste); }
                else w.OrderBreach(u, u.Haste);
            }
            foreach (Unit u in ready.Where(u => u.T.Archer && u.Ammo > 0)) { Free(u); w.OrderMove(u, u.Cx, f.ZOf(Cover), -f.Facing, 0, false, u.Haste); }
            if (w.Gate.Free) foreach (Unit u in ready.Where(u => u.T.Cav && u.General == null)) { Free(u); w.OrderMove(u, f.Gate, f.ZOf(-50), -f.Facing, 0, false, u.Haste); }
        }

        /// <summary>拉出來的陣線壓在城牆上，就改成在牆上一字排開。</summary>
        public static void Snap(Battle w, List<LineSlot> plan)
        {
            if (w.Fort == null || plan == null) return;
            if (plan.Count(o => w.Fort.At(o.X, o.Z) == Ward.Wall) * 2 < plan.Count) return;
            for (int i = 0; i < plan.Count; i++)
            {
                LineSlot o = plan[i];
                if (o.U.T.Cav) continue;
                o.Z = w.Fort.ZOf(0); o.A = w.Fort.Facing;
                plan[i] = o;
            }
        }
    }
}
