using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core
{
    /// <summary>命令和行軍：陣形怎麼走、怎麼轉，士兵怎麼跟上，怎麼脫離戰鬥。</summary>
    public sealed partial class Battle
    {
        private const double Quarter = 1.75;      // 去向和朝向差這麼多弧度，才算往後走

        /* ---- 命令 ---- */

        /// <summary>a 是到了以後的朝向，沒給就朝行進的方向。</summary>
        public void OrderMove(Unit u, double x, double z, double? a = null, int files = 0, bool next = false, bool run = false)
        {
            if (u.Rout) return;
            if (u.Goal == null || u.Foe != null) Leave(u);
            Unset(u);
            u.Kiting = false;
            if (!next) u.Queue.Clear();
            if (u.Via == null) Center(u, 5);
            Bounds2 b = Sc.Bounds;
            x = M.Clamp(x, b.X0 + 4, b.X1 - 4); z = M.Clamp(z, b.Z0 + 4, b.Z1 - 4);
            if (Open) Keepout(u, ref x, ref z);
            if (Fort != null && Close(x, z)) Settle(u, ref x, ref z, ref a, ref files); else if (Fort != null) { u.Breach = u.Second = false; u.Hook = null; }
            double d = M.Hyp(x - u.X, z - u.Z), way = d < .5 ? u.A : M.Atan2(z - u.Z, x - u.X), face = a ?? way;
            u.Foe = null; u.March = false; u.Run = run; u.Together = 0;
            u.Goal = new Goal(x, z, face);
            u.Back = !u.T.Cav && !u.Up && !run && d < 12 && Off(way, face) > Quarter && Off(u.A, face) < 1;
            if (files <= 0 || u.Via != null) return;
            u.Files = (int)M.Clamp(files, 3, Math.Max(3, (u.Men.Count + 1) / 2));
            AssignSlots(u);
        }

        public void OrderAttack(Unit u, Unit foe, bool run = false)
        {
            if (u.Rout || foe.Rout) return;
            if (u.Busy > 2 && !Fighting(u, foe)) Leave(u);
            if (foe != u.Foe) u.Stay = u.Waited = 0;
            Unset(u);
            u.Goal = null; u.Queue.Clear(); u.Kiting = u.Back = u.Breach = u.Second = false; u.Foe = foe; u.March = false; u.Run = run; u.Hook = null;
            if (u.Engine != null && Beside(u, foe)) Drop(u);      // 要在平地上打，先放下車
        }

        public void OrderHold(Unit u)
        {
            if (u.Rout) return;
            u.Queue.Clear(); u.Kiting = u.Run = u.Back = u.Breach = u.Second = false; u.Break = 0; u.Goal = null; u.Foe = u.Prey = null;
            if (u.Via != null) return;      // 正在上牆，先過完
            u.X = u.Cx; u.Z = u.Cz;
            AssignSlots(u);
        }

        /// <summary>原地轉向，差得夠多才重新排位。</summary>
        public void Face(Unit u, double way)
        {
            if (u.Rout || u.Up || u.Via != null || Off(way, u.A) < .45) return;      // 牆上的永遠朝城外，要打後面的人自己會轉
            u.X = u.Cx; u.Z = u.Cz; u.A = way;
            if (u.T.Knack == Knack.Brace) u.Poise = 0;      // 轉過去要重新架
            AssignSlots(u);
        }

        private static double Off(double a, double b) => Math.Abs(M.AngDiff(a - b));

        /// <summary>陣形的定位點離實際的人太遠，就拉回來。</summary>
        private static void Center(Unit u, double far)
        {
            if (M.Hyp(u.X - u.Cx, u.Z - u.Cz) > far) { u.X = u.Cx; u.Z = u.Cz; }
        }

        private static bool Fighting(Unit u, Unit foe)
        {
            foreach (Man m in u.Men) if (m.Foe != null && m.Foe.U == foe) return true;
            return false;
        }

        /// <summary>正在肉搏的隊伍不能說走就走：先面向敵人邊擋邊退，拉開了才能轉身。旁邊有友軍也在打，會快一些。</summary>
        private void Leave(Unit u)
        {
            if (u.Busy < 3 && u.Touch < 3 || u.Break > 0 || u.Up || u.Via != null) return;
            u.Break = u.T.Cav ? Pace.BreakCav : Pace.BreakFoot;
            foreach (Unit v in Units)
                if (v != u && v.Side == u.Side && v.Live && v.Busy > 2 && v.Break <= 0 && u.Dist(v) < 35) { u.Break *= Pace.Cover; break; }
            u.BreakBy = T + u.Break * Pace.BreakMost;
        }

        /// <summary>還有三個以上的敵人追著這一隊打。自己後退時搆不到人，不能只看自己有沒有對手。</summary>
        private bool Held(Unit u)
        {
            int k = 0;
            foreach (Unit v in Units)
            {
                if (v.Side == u.Side || !v.Live || v.Busy == 0) continue;
                foreach (Man m in v.Men) if (m.Foe != null && m.Foe.U == u && Near2(m.X - m.Foe.X, m.Z - m.Foe.Z, v.T.Reach + 1) && ++k > 2) return true;
            }
            return false;
        }

        /* ---- 陣形 ---- */

        /// <summary>這一隊現在的步速（每秒公尺）。</summary>
        private static double Stride(Unit u)
        {
            double v = u.T.Speed * (u.Running ? Pace.Run : u.T.Cav ? Pace.WalkCav : Pace.Walk);
            if (!u.Calm || u.Running) return v;
            return (u.Together > 0 ? Math.Min(v, u.Together) : v) * (u.Legs.Count > 0 ? March : 1);
        }

        private void Tire(Unit u, int busy, bool going)
        {
            if (u.Tired >= 1) u.Spent = true; else if (u.Tired < Pace.Spent) u.Spent = false;
            double k = u.Running ? (1 + u.T.Armor) / (u.T.Cav ? Pace.RunCav : Pace.RunFoot) * (1 + M.Clamp(u.Grade * Pace.Uphill, -.4, 1)) : busy > 2 ? 1 / Pace.Fight : -1 / (going ? Pace.RestWalk : Pace.RestStand);
            if (u.Form && u.T.Knack == Knack.Fury && (u.Running || busy > 2)) k += 1 / Pace.Rage;
            u.Tired = M.Clamp(u.Tired + k * Dt, 0, 1);
        }

        /// <summary>轉向：角度小就慢慢偏，角度大就重新排位、原地轉身，再往前走。</summary>
        private static void Steer(Unit u, double way)
        {
            double off = M.AngDiff(way - u.A);
            if (Math.Abs(off) > .35) { u.A = way; AssignSlots(u); }
            else u.A += M.Clamp(off, -.4 * Dt, .4 * Dt);
        }

        /// <summary>接戰時陣形只能慢慢偏，不重新排位。</summary>
        private static void Slow(Unit u, double way) => u.A += M.Clamp(M.AngDiff(way - u.A), -.2 * Dt, .2 * Dt);

        private void Advance(Unit u, int busy)
        {
            UnitType t = u.T;
            int n = u.Men.Count;
            bool was = u.Running;
            if (u.Burst && (!Rushing(u) || u.Break > 0)) { u.Burst = false; u.Drive = 0; }
            u.Running = false;
            u.Stay = u.Foe == null || u.Touch > 0 ? 0 : u.Stay - Dt;
            Wait(u);
            if (u.Foe == null) u.Round = 0;
            if (u.Wait > 0) { u.Wait -= Dt; if (busy == 0) return; }
            if (u.March)
            {
                // 沿山道行軍
                u.MarchZ += 3.1 * Dt; u.Z = u.MarchZ; u.X = Map.Road(u.Z); u.A = Map.RoadAngle(u.Z);
                return;
            }
            if (u.Foe != null && (u.Foe.Rout || u.Foe.Men.Count == 0)) OrderHold(u);
            if (u.Via != null && u.Goal == null && u.Foe == null && Across(u) >= 1) { u.Via = null; AssignSlots(u); }
            if ((u.Ai || u.Auto) && Sprung && (u.Think -= Dt) < 0)
            {
                u.Think = 1;
                Unit f = u.Foe == null ? NearestFoe(u, true) : null;
                if (f != null)
                {
                    if (u.Ai && !t.Archer && u.Files < 8) { u.Files = Math.Min(10, (int)Math.Ceiling(Math.Sqrt(n * 1.6))); AssignSlots(u); }
                    OrderAttack(u, f);
                }
            }
            if (Tick % 15 == 0) Shy(u);
            if (u.Break > 0)
            {
                u.Break -= Dt;
                if (u.Break <= 0 && T < u.BreakBy && (busy > 2 || Held(u))) u.Break = .4;      // 還被纏著，走不掉
                Unit f = NearestFoe(u);
                Tire(u, busy, true);
                if (f == null) { u.Break = 0; return; }
                double k = Math.Max(.1, u.Dist(f)), v = Stride(u) * Pace.BreakStep * Dt;
                Center(u, 3);
                u.X += (u.Cx - f.Cx) / k * v; u.Z += (u.Cz - f.Cz) / k * v;
                return;
            }
            bool attack = u.Foe != null;
            double gx, gz;
            if (attack)
            {
                gx = u.Foe.Cx; gz = u.Foe.Cz;
                if (InRange(u) && Sees(u, u.Foe) && u.Via == null)
                {
                    if (busy < 3 && !u.Up) Steer(u, M.Atan2(gz - u.Cz, gx - u.Cx));
                    Center(u, 2.5);
                    Tire(u, busy, false);
                    return;
                }
            }
            else if (u.Goal != null) { gx = u.Goal.Value.X; gz = u.Goal.Value.Z; }
            else { Tire(u, busy, false); return; }
            bool round = attack && !u.Up && u.Via == null && Beside(u, u.Foe) && GoRound(u, ref gx, ref gz);
            bool via = Open ? !u.Locked && Trek(u, ref gx, ref gz) : Fort != null ? !u.Locked && Route(u, ref gx, ref gz) : !u.Locked && Map.Detour(u.X, u.Z, gx, gz, out double vx, out double vz) && Set(ref gx, vx) && Set(ref gz, vz);
            double dx = gx - u.X, dz = gz - u.Z, d = M.Hyp(dx, dz), lag = M.Hyp(u.X - u.Cx, u.Z - u.Cz), way = attack && !via && !round ? M.Atan2(gz - u.Cz, gx - u.Cx) : M.Atan2(dz, dx);
            bool ahead = d < .5 || Off(way, u.A) < 1.2, rush = attack && u.Dist(u.Foe) < (t.Cav ? Pace.ChargeCav : Pace.ChargeFoot);
            u.Running = (u.Run || rush) && !t.Plods && u.Engine == null && u.Via == null && !u.Spent && !u.Queued && !(u.Touch > 0 && ahead && !was);
            Tire(u, busy, !u.Queued);      // 在後面待命就是站著休息
            if (u.Spent) u.Running = false;
            if (u.Burst)
            {
                // 正往敵陣裡衝：每個人自己往前撞（Charging），陣形跟著人走
                u.X = u.Cx; u.Z = u.Cz; u.Running = true;
                u.Drive = Math.Max(0, u.Drive - Dt / (t.Big ? Pace.RushTimeBig : Pace.RushTime));
                return;
            }
            if (u.Touch > 0) u.Met = T;
            if (u.Touch > 0 && ahead && !round)
            {
                // 正面碰上了：衝勁用完就停住，之後往前往後都看推擠。長矛架著的正面，衝勁一下就沒了
                bool braced = u.Front != null && u.Front.T.Arm == Arm.Pole && t.Cav && Off(u.Front.A, u.A) > 2.2;
                u.Drive = Math.Max(0, u.Drive - Dt / (t.Big ? 1.6 : t.Cav ? 1 : .4) * (braced ? 5 : 1));
                if (u.Drive <= 0) u.Running = false;
                bool thin = u.Touch < Math.Min(u.Files, n) * .5 || u.Within < u.Touch * .5;      // 只有幾個人碰到，或碰到了卻多半打不到，就繼續靠上去
                double creep = !u.Locked ? .8 : thin && attack ? .3 : 0;
                double go = Math.Min(d, Math.Max(creep, Stride(u) * u.Drive) * Dt);
                if (thin && attack) Slow(u, way);
                dx /= Math.Max(d, .01); dz /= Math.Max(d, .01);
                if (attack && !t.Cav) Yield(u, ref dx, ref dz);
                u.Stay = 0;
                u.X += dx * go; u.Z += dz * go;
                return;
            }
            u.Drive = !u.Running ? 0 : t.Cav && busy > 2 && u.Drive < 1 ? u.Drive : 1;      // 騎兵要離開敵陣重新跑起來，才有下一次衝勁
            if (!u.Back && !u.Up && u.Via == null && d > .5) { if (attack && busy > 2 && ahead) Slow(u, way); else Steer(u, way); }
            double step = Stride(u) * (u.Back ? Pace.BackStep : 1) * (lag > (t.Big ? 7 : t.Cav ? 5 : 3) ? .3 : 1) * u.Slow * (u.Engine != null ? Storm.Heavy : 1) * Map.WoodSpeed(t, u.X, u.Z) * Slope(u.Grade) * Dt;
            if (d > step)
            {
                dx /= d; dz /= d;
                if (attack) Yield(u, ref dx, ref dz);
                u.X += dx * step; u.Z += dz * step;
                return;
            }
            u.X = gx; u.Z = gz;
            if (via || attack) return;
            double face = u.Goal.Value.A;
            u.Goal = null; u.Back = false;
            if (u.Queue.Count > 0) { Goal q = u.Queue[0]; u.Queue.RemoveAt(0); OrderMove(u, q.X, q.Z, q.A, 0, true, u.Run); return; }
            bool turn = Off(face, u.A) > .35 && u.Via == null;
            u.A = face; u.Run = false;
            if (turn) AssignSlots(u);
        }

        /// <summary>三成以上的人還帶著衝勁。</summary>
        private static bool Rushing(Unit u)
        {
            int k = 0;
            foreach (Man m in u.Men) if (m.Rush > 0) k++;
            return k > u.Men.Count * .3;
        }

        private static bool Set(ref double to, double v) { to = v; return true; }

        /// <summary>騎射：敵人靠近就拉開。</summary>
        private void Kite(Unit u)
        {
            Unit f = NearestFoe(u);
            if (f == null || f.T.Cav || u.Dist(f) >= 25 || !Beside(u, f)) return;
            Bounds2 b = Sc.Bounds;
            double k = M.Hyp(u.Cx - f.Cx, u.Cz - f.Cz);
            if (k == 0) k = 1;
            double ax = u.Cx + (u.Cx - f.Cx) / k * 26, az = u.Cz + (u.Cz - f.Cz) / k * 26, dz = u.Cz - f.Cz;
            if (ax < b.X0 + 8 || ax > b.X1 - 8) az += (dz < 0 ? -1 : 1) * 22;
            if (az < b.Z0 + 8 || az > b.Z1 - 8) ax += (u.Cx > 0 ? -1 : 1) * 40;
            OrderMove(u, M.Clamp(ax, b.X0 + 8, b.X1 - 8), M.Clamp(az, b.Z0 + 8, b.Z1 - 8), null, 0, false, true);
            u.Kiting = true;
        }

        /// <summary>奉命進攻的射手走到射程內，停下來射。武卒齊射一輪就收弩往上衝，不站著等第二支箭裝好，剩下的留著守陣地時用。</summary>
        private bool InRange(Unit u)
        {
            UnitType t = u.T;
            return t.Range > 0 && u.Ammo > 0 && u.Dist(u.Foe) < Reach(u, u.Foe) * (t.SideArm ? .92 : .8) && (!t.SideArm || u.Fire && u.Dist(u.Foe) > Pace.Drop && !u.Run && u.Touch == 0 && u.Men.Count(m => m.Load < 1) < u.Men.Count * Pace.Volley);
        }

        /* ---- 士兵 ---- */

        /// <summary>離站位這麼近就不必轉身，挪一下就好。</summary>
        private static double Slip(UnitType t) => t.Big ? 1.4 : t.Cav ? 1 : .6;

        /// <summary>
        /// 往目標走一步。free 是可以橫著、倒著走（肉搏、倒退時）；否則人要先轉過去才走，馬和車只能往前，邊走邊轉。
        /// firm 是在陣線裡：被敵人擋住大半就站定，不貼著敵人滑。
        /// </summary>
        private double MoveMan(Man m, double tx, double tz, double speed, bool free, bool firm = false)
        {
            UnitType t = m.U.T;
            double dx = tx - m.X, dz = tz - m.Z, d = M.Hyp(dx, dz);
            if (d < .06) return d;
            double v = Math.Min(speed * Dt, d * .16);
            dx /= d; dz /= d;
            if (!free)
            {
                double off = Off(M.Atan2(dz, dx), m.A);
                if (d <= Slip(t)) { if (off > .8) v = Math.Min(v, .8 * Dt); }
                else if (t.Cav) { v *= off < .5 ? 1 : Math.Max(.2, M.Cos(off)); dx = M.Cos(m.A); dz = M.Sin(m.A); }
                else if (off > 1) v = Math.Min(v, .5 * Dt);
            }
            if (m.U.Close && !Blocked(m, ref dx, ref dz, firm ? .3 : .01)) { m.Set = firm; return d; }
            double nh = m.Up ? m.H : Map.Height(m.X + dx * v, m.Z + dz * v), slope = (nh - m.H) / v;
            double f = Slope(slope) * m.U.Slow * (Map.HasRiver ? 1 - .6 * Map.Deep(m.X, m.Z) : 1) * Map.WoodSpeed(t, m.X, m.Z);
            m.X += dx * v * f; m.Z += dz * v * f;
            return d;
        }

        /// <summary>前面有敵人擋著就不能穿過去，只能貼著往旁邊滑。完全走不動回傳 false。</summary>
        private bool Blocked(Man m, ref double dx, ref double dz, double least)
        {
            double body = m.U.T.Body;
            for (int i = -1; i <= 1; i++)
                for (int j = -1; j <= 1; j++)
                {
                    List<Man> c = Near(m.X + i * Cell, m.Z + j * Cell);
                    if (c == null) continue;
                    foreach (Man o in c)
                    {
                        if (o.U.Side == m.U.Side || o.U.Rout || o.Hp <= 0 || m.Rush > 0 && !Holds(m, o) || Fort != null && (o.On != null || Split(m, o))) continue;      // 帶著衝勁就撞過去
                        double ex = o.X - m.X, ez = o.Z - m.Z, q = ex * ex + ez * ez, touch = body + o.U.T.Body, r = touch + M.Clamp(m.U.T.Reach + Bulk(o.U.T) - touch - .25, .05, m.U.T.Big ? .55 : 1.1);      // 短兵器要站得更近，不然永遠打不到
                        if (q > r * r || q < 1e-6) continue;
                        q = Math.Sqrt(q); ex /= q; ez /= q;
                        double into = dx * ex + dz * ez;
                        if (into > 0) { dx -= ex * into; dz -= ez * into; }
                    }
                }
            return dx * dx + dz * dz > least;
        }

        /// <summary>轉身。馬和戰車轉得慢。</summary>
        private static void Turn(Man m, double face)
        {
            double off = M.AngDiff(face - m.A), most = (m.U.T.Big ? 1 : m.U.T.Cav ? 2.2 : 6) * Dt;
            m.A += M.Clamp(off * .2, -most, most);
        }

        private void StepMen(Unit u)
        {
            int n = u.Men.Count;
            UnitType t = u.T;
            bool cross = u.Via != null;      // 正在上牆或下牆：過去的人在那一頭站好，不算在走
            bool moving = u.Goal != null && !cross || u.Break > 0, ranged = t.Range > 0 && u.Ammo > 0 && !(t.SideArm && (u.Form || u.Touch > 0 || u.Run && u.Foe != null));
            double sight = u.March || u.Hidden ? 0 : t.Reach, ex = 0, ez = 0;
            if (u.Rout)
            {
                Unit f = NearestFoe(u);
                if (f != null) { ex = u.Cx - f.Cx; ez = u.Cz - f.Cz; Norm(ref ex, ref ez); }
                if (Open) Homeward(u, f, ref ex, ref ez);
                else
                {
                    double hz = u.Cz + (u.Side == 1 ? -14 : 14);
                    ex += (Map.Road(hz) - u.Cx) * .06; ez += u.Side == 1 ? -1.3 : 1.3;
                }
                Norm(ref ex, ref ez);
            }
            Unit mark = null;
            bool march = !t.Cav && u.Foe != null && !InRange(u);      // 奉命進攻、還在往前走：步行的弩手走著不射
            if (ranged && u.Fire && (!moving || t.Kite) && !march && u.Break <= 0 && Sprung && u.Wait <= 0 && u.Busy < Math.Max(3, n * .12))
            {
                // 被近身纏住（一成多的人在肉搏）就放不了箭
                if (u.Foe != null && u.Dist(u.Foe) < Reach(u, u.Foe) && Sees(u, u.Foe)) mark = u.Foe;
                else { Unit f = NearestFoe(u); if (f != null && u.Dist(f) < Reach(u, f) && Sees(u, f)) mark = f; }
                if (mark != null && t.SideArm && u.Dist(mark) < Pace.Drop) mark = null;
                if (mark != null && u.Foe == null && !moving && u.Busy < 3)
                {
                    double want = M.Atan2(mark.Cz - u.Cz, mark.Cx - u.Cx);
                    if (Off(want, u.A) > 1.15 && !u.Up && !cross) { u.A = want; AssignSlots(u); }
                }
            }
            double pace = Stride(u) * 1.25 + .3;
            bool facing = u.Back || u.Break > 0, idle = !moving && u.Foe == null;      // facing：面向敵人倒退
            for (int i = 0; i < n; i++)
            {
                Man m = u.Men[i];
                bool still = t.Cav || m.V < Pace.Still, plant = mark != null && !t.Cav;      // 步行的弩手要站定才能瞄準、上弦、放箭
                m.Aim = mark != null && still; m.Row = i / u.Files;
                if (still || m.Reload <= 0 || m.Foe != null) m.Cd -= Dt;
                m.Swing = Math.Max(0, m.Swing - Dt * 3);
                m.Flinch = Math.Max(0, m.Flinch - Dt * 3); m.Guard = Math.Max(0, m.Guard - Dt * 2.2);
                if (m.Down > 0)
                {
                    m.Down = Math.Max(0, m.Down - Dt); m.Foe = null; m.Swing = 0;
                    m.X += m.PushX * m.Fly * Dt; m.Z += m.PushZ * m.Fly * Dt; m.Fly = Math.Max(0, m.Fly - 16 * Dt);
                    continue;
                }
                if (m.On != null) { Ride(m); continue; }
                if (u.Rout && Fort != null && !Afield(m)) { Flee(m); continue; }
                if (u.Rout)
                {
                    double ox = m.X + ex * 9, oz = m.Z + ez * 9;
                    Map.Clear(ref ox, ref oz, t.Body); Map.Around(m.X, m.Z, ref ox, ref oz, t.Body);
                    m.Foe = null; Turn(m, M.Atan2(oz - m.Z, ox - m.X)); MoveMan(m, ox, oz, t.Speed * 1.15, false);
                    continue;
                }
                if (t.Cav && Charging(m)) continue;
                int rank = i / u.Files;
                double reach = t.Reach + (rank == 1 && t.Arm == Arm.Pole && u.Touch > 0 ? Pace.SecondRank : 0), side = u.Front != null && !moving ? SideOfSlot(u, i) : 0;
                bool wall = u.Up && m.Up && !moving && t.Arm != Arm.Bow;
                bool wrap = wall || u.Front != null && !moving && t.Arm != Arm.Bow && !u.Stand && (side < u.SideMin - 1 || side > u.SideMax + 1);      // 前面沒有敵人的幾路去包側面
                if (m.Foe != null && (m.Foe.Hp <= 0 || m.Foe.Gone)) m.Foe = null;
                if ((m.Id + Tick) % 7 == 0)
                {
                    bool behind = !moving && rank > 0 && u.Touch > 0;      // 站在後面的人
                    m.Foe = sight <= 0 ? null : FindFoe(m, wrap ? 7 : reach + (moving || behind ? 0 : t.Cav ? 3 : Pace.Step));
                    if (m.Foe == null && behind && sight > 0 && !t.Cav)
                    {
                        // 前面有自己人擋著不用管，但有敵人繞到身側、背後，要轉身迎上去
                        Man o = FindFoe(m, reach + Pace.Step);
                        if (o != null && (o.X - m.X) * M.Cos(u.A) + (o.Z - m.Z) * M.Sin(u.A) < 0) m.Foe = o;
                    }
                }
                SlotPos(i, n, u.X, u.Z, u.A, u.Files, t, out double tx, out double tz);
                bool apart = Fort != null && Place(m) != Place(u);      // 人和陣形不在同一邊
                if (apart && Pass(m, u, ref tx, ref tz)) continue;
                if (m.Foe != null && t.SideArm && m.Reload > 0) { m.Reload = 0; m.Cd = Math.Min(m.Cd, Pace.Swing * (m.Id * 37 % 100 / 100.0)); }      // 武卒收弩換戈，不必等弩裝好
                double? look = null;
                double sp = pace;
                bool firm = u.Touch > 0 && !moving && !wrap;      // 在陣線裡：站穩了打
                if (!firm && !plant) m.Set = false;
                if (m.Foe != null)
                {
                    double dx = m.Foe.X - m.X, dz = m.Foe.Z - m.Z, dd = M.Hyp(dx, dz), leash = wrap ? Pace.Wrap : t.Cav ? 4 : idle ? 2.5 : Pace.Step;
                    look = M.Atan2(dz, dx);
                    double hit = reach + Bulk(m.Foe.U.T), near = hit - (t.Big ? .7 : .2);      // 站到多近才停。戰車的戈比誰都長，要壓上去，不能停在別人打不到的地方
                    if (dd < hit)
                    {
                        if (m.Cd <= 0) Strike(m, m.Foe, false);
                        if (!moving && Near2(tx - m.X, tz - m.Z, leash + 1) && (u.Drive <= 0 || !t.Cav) && (!firm || m.Set && !t.Big || dd < near)) { m.Set = firm; Turn(m, look.Value); continue; }
                    }
                    if (!moving && dd >= (t.Big ? near : hit))
                    {
                        // 往前踏一步去搆，但不離開站位太遠；包抄的可以走得遠一點
                        double gx = m.Foe.X - tx, gz = m.Foe.Z - tz, g = M.Hyp(gx, gz), k = Math.Min(1, leash / Math.Max(.01, g));
                        tx += gx * k; tz += gz * k;
                        if (Near2(tx - m.X, tz - m.Z, .25)) m.Set = firm; else if (dd < hit + leash) m.Set = false;      // 踏得到就上，踏不到就別擠
                    }
                    sp = t.Speed * (t.Cav ? Pace.Run : .62);
                }
                else if (mark != null && m.Cd <= 0 && still) { Shoot(m, mark); if (plant) continue; }
                if (Fort != null) Fit(m, ref tx, ref tz);
                if (!u.March && !m.Up)
                {
                    // 站位落在石頭裡就站到石頭邊，靠到就好，不跟旁邊的人搶位子；石頭擋在前面就繞
                    if (Map.Clear(ref tx, ref tz, t.Body) && Near2(tx - m.X, tz - m.Z, 1.5 + t.Body)) { tx = m.X; tz = m.Z; }
                    else Map.Around(m.X, m.Z, ref tx, ref tz, t.Body);
                }
                double off = M.Hyp(tx - m.X, tz - m.Z);
                if (firm || plant)
                {
                    // 每個人的耐性不同，才不會整排同時踏步
                    double loose = (t.Cav ? Pace.LooseCav : Pace.Loose) * (t.Big ? 1.5 : 1) * (.7 + m.Id * 37 % 100 / 100.0 * .6);
                    if (!firm) loose *= Pace.LooseShot;      // 射擊時差不多到位就站定，不然一直小步對齊，永遠裝不好箭
                    if (m.Set && off > loose) m.Set = false; else if (!m.Set && off < (firm ? .2 : Pace.Plant)) m.Set = true;
                }
                double d = m.Set ? 0 : MoveMan(m, tx, tz, sp, facing || u.Touch > 0 && !t.Cav && !moving, firm);
                if (moving && !facing) look = null;      // 走開的時候看路，不回頭
                Turn(m, look ?? (d > Slip(t) && !facing && (u.Touch == 0 || t.Cav) ? M.Atan2(tz - m.Z, tx - m.X) : mark != null ? M.Atan2(mark.Cz - m.Z, mark.Cx - m.X) : apart && cross ? u.Side0.A : u.A));
            }
        }

        private static void Norm(ref double x, ref double z)
        {
            double l = M.Hyp(x, z);
            if (l == 0) l = 1;
            x /= l; z /= l;
        }
    }
}
