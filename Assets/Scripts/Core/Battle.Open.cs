using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core
{
    /// <summary>
    /// 一張天下：戰場就是整塊地。部隊自己沿路走很遠的路，附近沒有敵人就整隊一起走（Calm）；
    /// 城有好幾座，敵軍靠近的那一座才是正在攻防的城（Fort），其他的只是擋路的城圈。
    /// </summary>
    public sealed partial class Battle
    {
        public bool Open => Sc.Open;
        /// <summary>地上所有的城，正在攻防的也在裡面。換人、升級時由 Theater.War 換掉。</summary>
        public readonly List<Fort> Blocks = new List<Fort>();
        /// <summary>怎麼從一點走到另一點，傳回要經過的點。</summary>
        public Func<double, double, double, double, List<(double X, double Z)>> Ways;
        /// <summary>潰逃的隊伍往哪裡跑，沒有地方可去是 null。</summary>
        public Func<Unit, (double X, double Z)?> Home;
        /// <summary>旗臺被攻方佔滿了，等 Theater.War 讓城換主。</summary>
        public bool Fallen;

        /// <summary>多近有敵人就要逐人計算；潰兵離敵人多遠才停得下來。</summary>
        public const double Alert = 260, Away = 150;
        /// <summary>離城多近算在城下。</summary>
        public const double Under = 230;

        /* ---- 進出戰場 ---- */

        /// <summary>新的一隊放進戰場。</summary>
        public Unit Enlist(Squad s, int side, int army, double x, double z, double a)
        {
            Unit u = Form(s, s.General != null ? Core.Units.GuardOf(s.Valor) : Core.Units.Types[s.Type], side, army, x, z, a);
            u.Cmd = true;
            Units.Add(u); Men.AddRange(u.Men);
            return u;
        }

        /// <summary>補一個人進來，站在隊伍最後。</summary>
        public void Recruit(Unit u)
        {
            SlotPos(u.Men.Count, u.Men.Count + 1, u.X, u.Z, u.A, u.Files, u.T, out double x, out double z);
            double h = Map.Height(x, z);
            var m = new Man { U = u, Id = born++, X = x, Z = z, H = h, Px = x, Pz = z, Ph = h, A = u.A, Hp = u.T.Hp, Cd = random() * 1.5 };
            u.Men.Add(m); Men.Add(m);
        }

        /// <summary>整隊離開戰場：散了、降了，或已經沒有人。</summary>
        public void Dismiss(Unit u)
        {
            foreach (Man m in u.Men) { m.Gone = true; if (m.On != null) { m.On.On.Remove(m); m.On = null; } }
            Men.RemoveAll(m => m.U == u);
            u.Men.Clear();
            Drop(u);
            foreach (Unit v in Units) { if (v.Foe == u) OrderHold(v); if (v.Prey == u) v.Prey = null; if (v.Shut == u) v.Shut = null; }
            Units.Remove(u);
        }

        /* ---- 攻防的城 ---- */

        /// <summary>敵軍來了：這座城開始攻防。</summary>
        public void Raise(Fort f, Gate gate)
        {
            Fort = Map.Fort = f; Gate = gate; Hold = 0; Fallen = false;
            Engines.Clear(); Ladders.Clear();
            Ramps = f.Ramps.Select(r => r.Copy()).ToArray();
            volley = f.Towers.Select(_ => 2 + random() * Storm.Volley).ToArray();
            foreach (Unit u in Units) if (!f.Beyond(u.X, u.Z)) { u.Inside = u.Calm = false; u.Legs.Clear(); u.LegX = 1e9; }
        }

        /// <summary>沒有戰事了：牆上的人回到城裡，器械收走。</summary>
        public void Strike()
        {
            if (Fort == null) return;
            foreach (Unit u in Units)
            {
                bool was = u.Up || u.Via != null;
                foreach (Man m in u.Men)
                {
                    if (!m.Up && m.On == null) continue;
                    if (m.On != null) m.On.On.Remove(m);
                    m.On = null; m.Up = false; was = true;
                    m.X = m.Px = M.Clamp(m.X, Fort.Mid - Fort.Plaza + 4, Fort.Mid + Fort.Plaza - 4); m.Z = m.Pz = Fort.ZOf(-16);
                    m.H = m.Ph = Map.Height(m.X, m.Z);
                }
                Scatter(u);
                if (!was) continue;
                if (u.Up && u.Ground > 0) u.Files = u.Ground;
                u.Up = false; u.Goal = null; u.Foe = null;
                if (u.Men.Count == 0) continue;
                u.X = u.Cx = u.Men.Average(m => m.X); u.Z = u.Cz = Fort.ZOf(-20);
                AssignSlots(u);
            }
            Fort = Map.Fort = null; Gate = null; Engines.Clear(); Ladders.Clear(); Ramps = Array.Empty<Stair>(); Hold = 0; Fallen = false;
        }

        /// <summary>同一座城換人守：站在原地的人不動，城裡輸的那一方潰散。</summary>
        public void Yielded(Fort now)
        {
            Fort = Map.Fort = now; Hold = 0; Fallen = false;
            foreach (Engine e in Engines) if (e.Crew != null) e.Crew.Engine = null;
            Engines.RemoveAll(e => e.Stair == null);
            foreach (Unit u in Units)
            {
                u.Breach = u.Second = false;
                if (u.Side == now.Holder || u.Rout || u.Men.Count == 0 || Place(u) == Ward.Out) continue;
                u.Rout = true; u.RoutT = 0; u.Goal = null; u.Foe = null;
                Form(u, false); Scatter(u);
                Events.Add(new BattleEvent { Kind = EventKind.Rout, U = u });
            }
        }

        /// <summary>攻方的工匠趕造好了：衝車一輛，雲梯幾架，配給城下的步兵。</summary>
        public int Craft(int ladders)
        {
            List<Unit> crews = Units.Where(u => Attacks(u) && u.Live && !u.T.Cav && !u.T.Archer && u.General == null && u.Engine == null && u.Busy == 0 && Place(u) == Ward.Out && Besets(u)).OrderByDescending(u => u.T.Armor).ToList();
            int n = 0;
            foreach (Unit u in crews)
            {
                if (n > ladders) break;
                var e = new Engine { Ram = n == 0 && crews.Count > 1, Crew = u, A = u.A };
                u.Engine = e; Lead(u, e, out e.X, out e.Z);
                Engines.Add(e);
                n++;
            }
            return n;
        }

        /// <summary>在這座城下。不是一張天下的戰場，全部都算。</summary>
        public bool Besets(Unit u) => !Open || Fort != null && Fort.Off(u.Cx, u.Cz) < 420;

        /// <summary>這個點離正在攻防的城夠近，要照城的規矩走。</summary>
        private bool Close(double x, double z) => !Open || Fort.Off(x, z) < 12;

        /* ---- 整隊走 ---- */

        /// <summary>誰附近沒有敵人。</summary>
        private void Settle()
        {
            foreach (Unit u in Units)
            {
                if (u.Men.Count == 0) continue;
                u.Inside = Fort.In(Blocks, Fort, u.X, u.Z) != null;
                if (u.Rout || u.Up || u.Via != null || u.Engine != null || u.Busy > 0 || Fort != null && Fort.Off(u.X, u.Z) < Under) { u.Calm = false; continue; }
                if (u.Inside) { u.Calm = true; continue; }
                double near = 1e9;
                foreach (Unit v in Units) if (v.Side != u.Side && v.Men.Count > 0 && !v.Inside) near = Math.Min(near, u.Dist(v));
                u.Calm = near > (u.Calm ? Alert : Alert + 20);
            }
        }

        /// <summary>附近沒有敵人的隊伍：每個人直接往自己的站位走，不看別人。</summary>
        private void Stroll(Unit u)
        {
            UnitType t = u.T;
            int n = u.Men.Count, ranks = (n + u.Files - 1) / u.Files;
            double c = M.Cos(u.A), s = M.Sin(u.A), pace = (Stride(u) * 1.25 + .3) * u.Slow * Dt, least = Slip(t);
            for (int i = 0; i < n; i++)
            {
                Man m = u.Men[i];
                m.Foe = null; m.Aim = false; m.Set = false; m.Row = i / u.Files; m.Rush = 0; m.Down = 0;
                if (m.Cd > 0) m.Cd -= Dt;
                if (m.Swing > 0) m.Swing = Math.Max(0, m.Swing - Dt * 3);
                int rank = i / u.Files, inRank = rank == ranks - 1 ? n - rank * u.Files : u.Files;
                double side = (i % u.Files - (inRank - 1) / 2.0) * t.Gap, fwd = ((ranks - 1) / 2.0 - rank) * t.Deep;
                double dx = u.X + c * fwd - s * side - m.X, dz = u.Z + s * fwd + c * side - m.Z, d = Math.Sqrt(dx * dx + dz * dz);
                if (d > .06)
                {
                    double v = Math.Min(pace, d * .16) / d;
                    m.X += dx * v; m.Z += dz * v;
                }
                Turn(m, d > least ? M.Atan2(dz, dx) : u.A);
            }
        }

        /* ---- 走遠路 ---- */

        /// <summary>沿路趕遠路，步子是平常的幾倍。</summary>
        private const double March = 1.5;

        /// <summary>這幾隊一起走，快的等慢的。</summary>
        public static void Join(List<Unit> us)
        {
            if (us.Count < 2) return;
            double v = us.Min(u => u.T.Speed * (u.T.Cav ? Pace.WalkCav : Pace.Walk) * u.Slow);
            foreach (Unit u in us) u.Together = v / u.Slow;
        }

        /// <summary>別人的城不能當目的地，推到城外；自己的城可以進去。</summary>
        private void Keepout(Unit u, ref double x, ref double z)
        {
            foreach (Fort f in Blocks)
            {
                if (f == Fort || f.Off(x, z) > 14) continue;
                if (f.Holder == u.Side && !f.Beyond(x, z) && f.O(z) < 0) { f.Clear(ref x, ref z, 6, true); z = f.ZOf(Math.Min(f.O(z), -26)); }
                else { Orders.Size(u, u.Files, out double w, out double d); f.Clear(ref x, ref z, Math.Max(w, d) + 6, true); if (f.Off(x, z) < 6) { x = f.Gate; z = f.ZOf(50); } }
            }
        }

        /// <summary>現在該往哪裡走：靠近正在攻防的城就照攻城的規矩，不然沿路走。改寫 gx、gz；要先去中途的點就傳回 true。</summary>
        private bool Trek(Unit u, ref double gx, ref double gz)
        {
            if (Fort != null)
            {
                Ward at = Place(u), to = Goes(u);
                double o = Fort.O(u.Z);
                if (at != Ward.Out || u.Via != null) return Route(u, ref gx, ref gz);
                if (to != Ward.Out || u.Breach)
                {
                    bool front = o > 0 && o < Under && Math.Abs(u.X - Fort.Mid) < 260;
                    if (front) return Route(u, ref gx, ref gz);
                    return Path(u, Fort.Gate + M.Clamp(u.X - Fort.Gate, -60, 60), Fort.ZOf(90), ref gx, ref gz) || true;
                }
                if (Fort.InDoor(u.X) && o < Fort.Block + 3) { gx = Fort.Gate; gz = Fort.ZOf(Fort.Block + 4); return true; }      // 先走出門洞再轉彎
            }
            return Path(u, gx, gz, ref gx, ref gz);
        }

        /// <summary>照算好的路線走下一段。目的地變了才重算，追人的時候兩秒算一次。</summary>
        private bool Path(Unit u, double tx, double tz, ref double gx, ref double gz)
        {
            gx = tx; gz = tz;
            if (Ways == null) return false;
            double moved = M.Hyp(u.LegX - tx, u.LegZ - tz);
            if (moved > 1 && (u.LegX > 1e8 || moved > 30 && (u.Foe == null || T - u.LegT > 2)))
            {
                u.LegX = tx; u.LegZ = tz; u.LegT = T;
                u.Legs.Clear();
                double x = u.X, z = u.Z, ex = tx, ez = tz;
                Fort from = Fort.In(Blocks, Fort, x, z), to = Fort.In(Blocks, Fort, tx, tz);
                if (from != null && from == to) return false;
                if (from != null) { Doorway(u, from, -1); x = from.Gate; z = from.ZOf(Yard0); }
                if (to != null) { ex = to.Gate; ez = to.ZOf(Yard0); }
                u.Legs.AddRange(Ways(x, z, ex, ez));
                if (to != null) { u.Legs.RemoveAt(u.Legs.Count - 1); Doorway(u, to, 1); }
                else u.Legs.RemoveAt(u.Legs.Count - 1);      // 最後一點就是目的地
            }
            while (u.Legs.Count > 0 && M.Hyp(u.Legs[0].X - u.X, u.Legs[0].Z - u.Z) < (Narrow(u.Legs[0].X, u.Legs[0].Z) ? 1 : 6)) u.Legs.RemoveAt(0);
            File(u);
            if (u.Legs.Count == 0) return false;
            (gx, gz) = u.Legs[0];
            return true;
        }

        private const double Yard0 = 26;

        /// <summary>穿過自家城門的兩點。way：1 是進城，-1 是出城。</summary>
        private static void Doorway(Unit u, Fort f, int way)
        {
            u.Legs.Add((f.Gate, f.ZOf(Yard0 * way))); u.Legs.Add((f.Gate, f.ZOf(-Yard0 * way)));
        }

        /// <summary>這一點是不是城門口。</summary>
        private bool Narrow(double x, double z)
        {
            foreach (Fort f in Blocks) if (f != Fort && Math.Abs(x - f.Gate) < .5 && Math.Abs(f.O(z)) < Yard0 + 1) return true;
            return false;
        }

        /// <summary>過城門要排成窄隊，過完再展開。</summary>
        private void File(Unit u)
        {
            bool thin = u.Calm && u.Legs.Count > 0 && Narrow(u.Legs[0].X, u.Legs[0].Z) && M.Hyp(u.Legs[0].X - u.X, u.Legs[0].Z - u.Z) < Yard0 * 2 + 2;
            if (thin == u.Filing) return;
            u.Filing = thin;
            if (thin) { u.Ground = u.Files; u.Files = Math.Max(1, Math.Min(u.Files, (int)(5.4 / u.T.Gap))); }
            else if (u.Ground > 0) u.Files = u.Ground;
            AssignSlots(u);
        }

        /* ---- 潰逃 ---- */

        /// <summary>避開敵人，往自己的城跑。</summary>
        private void Homeward(Unit u, Unit f, ref double ex, ref double ez)
        {
            (double X, double Z)? home = Home?.Invoke(u);
            if (home == null) return;
            double gx = home.Value.X, gz = home.Value.Z, far = f == null ? 1e9 : u.Dist(f);
            double tx = gx, tz = gz;
            Path(u, tx, tz, ref gx, ref gz);
            double hx = gx - u.Cx, hz = gz - u.Cz, k = far < 40 ? .5 : 1.6;
            Norm(ref hx, ref hz);
            ex = ex * (far < 120 ? 1 : 0) + hx * k; ez = ez * (far < 120 ? 1 : 0) + hz * k;
            Norm(ref ex, ref ez);
        }

        /// <summary>潰兵已經在野外，跟城沒有關係了。</summary>
        private bool Afield(Man m) => Open && m.On == null && Place(m) == Ward.Out && (Attacks(m.U) || Fort.O(m.Z) < 0 || Fort.Off(m.X, m.Z) > 120);
    }
}
