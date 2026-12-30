using System;
using System.Collections.Generic;

namespace Zhanguo.Core
{
    /// <summary>一個士兵、一騎或一輛戰車。</summary>
    public sealed class Man
    {
        public Unit U;
        public int Id;
        public double X, Z, H, Px, Pz, Ph, A;      // P 開頭是上一步的位置，畫面在兩步之間內插
        public double Hp, Cd, Swing, Walk, V, Dead;
        public Man Foe;
        public int Att;
        public bool Lead, Gone;
    }

    public struct Goal
    {
        public double X, Z, A;
        public Goal(double x, double z, double a = 0) { X = x; Z = z; A = a; }
    }

    /// <summary>一隊。X、Z、A 是陣形的定位點；Cx、Cz 是實際的中心。</summary>
    public sealed class Unit
    {
        public int Side, N0, Files, Busy, Ammo;
        public string Type, Name, State, General;
        public UnitType T;
        public double X, Z, A, Cx, Cz, Stress, Morale = 100, Wait, Slow = 1, Think, Low, RoutT, MarchZ;
        /// <summary>疲勞，0 是精神飽滿，1 是跑不動。</summary>
        public double Tired;
        /// <summary>還要幾秒才脫離得了戰鬥。</summary>
        public double Break;
        /// <summary>Run：下令用跑的。Running：現在真的在跑（累垮了或還沒動就不是）。Back：面向敵人倒退。</summary>
        public bool Run, Running, Back, Spent;
        public List<Man> Men = new List<Man>();
        public Goal? Goal;
        public readonly List<Goal> Queue = new List<Goal>();
        public Unit Foe;
        public bool Rout, Hidden, March, Fire, Ai, Cmd, Auto, Rallied, Kiting, Stand, Flanked;

        public bool Live => !Rout && Men.Count > 0;
        public double Dist(Unit v) => M.Hyp(Cx - v.Cx, Cz - v.Cz);
        public bool HasLead() { foreach (Man m in Men) if (m.Lead) return true; return false; }
    }

    public sealed class Arrow
    {
        public double X0, Z0, H0, X, Z, H, T, Life, Arc, Dmg;
        public int Side;
        public bool Done;
    }

    public enum EventKind { Shot, Hit, Block, Stick, Spring, Rout, Rally, General, Over }

    public struct BattleEvent
    {
        public EventKind Kind;
        public double X, Z, H;
        public Unit U;
        public Arrow Arrow;
        public bool Order;
    }

    public struct UnitResult
    {
        public string Type, Name, General;
        public int Start, Left;
        public bool Routed, GeneralAlive;
    }

    /// <summary>
    /// 戰鬥模擬核心：不碰畫面。建構後每 1/30 秒呼叫 Step()，結束後用 Result() 取回倖存者。
    /// </summary>
    public sealed partial class Battle
    {
        private const double Dt = Pace.Dt;
        private const int Cell = 5, GridN = 400;

        public readonly Scenario Sc;
        public readonly Map Map;
        public double T;
        public int Tick, Trapped, TrappedAt, Shots, Hits;
        public readonly List<Unit> Units = new List<Unit>();
        public List<Man> Men = new List<Man>();
        public List<Arrow> Arrows = new List<Arrow>();
        public readonly List<BattleEvent> Events = new List<BattleEvent>();
        public bool Sprung;
        /// <summary>null 是還在打，true 是我方勝。</summary>
        public bool? Won;
        public readonly int[] Kills = new int[2], Merit = new int[2], Total = new int[2], Alive = new int[2];
        private readonly double[] power = new double[2], broken = new double[2];
        private readonly double?[] go = new double?[2];
        private double ratio = 1;

        private readonly List<Man>[] cells = new List<Man>[GridN * GridN];
        private readonly List<int> used = new List<int>();

        private readonly Func<double> random;

        /// <summary>random 回傳 0 到 1；測試時給固定序列，結果就能重現。</summary>
        public Battle(Scenario sc, Func<double> random = null)
        {
            this.random = random ?? new Random().NextDouble;
            Sc = sc; Map = sc.Map; Sprung = sc.Field;
            foreach (ArmyPlan army in sc.Armies)
            {
                double z = army.Head;
                foreach (Squad s in army.Units)
                {
                    UnitType t = s.General != null ? Core.Units.Guard : Core.Units.Types[s.Type];
                    double depth = Math.Ceiling(s.N / (double)s.Files) * t.Gap, x, a;
                    if (army.Column) { z -= depth / 2; x = Map.Road(z); a = Map.RoadAngle(z); }
                    else { z = s.Z; x = (sc.Field ? 0 : Map.Road(z)) + s.Dx; a = s.Face; }
                    var u = new Unit
                    {
                        Side = army.Side, Type = s.Type, T = t, Name = s.Name, N0 = s.N, Files = s.Files, X = x, Z = z, A = a, Cx = x, Cz = z,
                        State = s.State ?? sc.States[army.Side], Hidden = !sc.Field && army.Side == 0, March = army.Column, Fire = sc.Field || army.Side == 1,
                        Ai = !sc.Field && army.Side == 1, Cmd = sc.Field && army.Side == 1, Slow = s.State != null ? States.All[s.State].Slow : 1,
                        Ammo = t.Ammo * s.N, General = s.General, MarchZ = z,
                    };
                    for (int i = 0; i < s.N; i++)
                    {
                        SlotPos(i, s.N, x, z, a, s.Files, t.Gap, out double mx, out double mz);
                        double h = Map.Height(mx, mz);
                        var m = new Man { U = u, Id = Men.Count, X = mx, Z = mz, H = h, Px = mx, Pz = mz, Ph = h, A = a, Hp = t.Hp, Cd = random() * 1.5, Lead = s.General != null && i == 1 };
                        if (m.Lead) m.Hp = 420;
                        u.Men.Add(m); Men.Add(m);
                    }
                    Units.Add(u);
                    if (army.Column) z -= depth / 2 + army.Space;
                }
            }
            foreach (Man m in Men) Total[m.U.Side]++;
            for (int s = 0; s < 2; s++) { Alive[s] = Total[s]; power[s] = Strength(s); }
        }

        /* ---- 隊形 ---- */

        public static void SlotPos(int i, int n, double x, double z, double a, int files, double gap, out double px, out double pz)
        {
            int ranks = (n + files - 1) / files, rank = i / files, inRank = rank == ranks - 1 ? n - rank * files : files;
            double side = (i % files - (inRank - 1) / 2.0) * gap, fwd = ((ranks - 1) / 2.0 - rank) * gap, c = M.Cos(a), s = M.Sin(a);
            px = x + c * fwd - s * side;
            pz = z + s * fwd + c * side;
        }

        /// <summary>照現在的位置重新分配站位：前面的人站前排，左邊的人站左邊，換隊形時才不會互相穿越。</summary>
        private static void AssignSlots(Unit u)
        {
            double c = M.Cos(u.A), s = M.Sin(u.A);
            M.StableSort(u.Men, p => -(p.X * c + p.Z * s));
            var sorted = new List<Man>(u.Men.Count);
            for (int i = 0; i < u.Men.Count; i += u.Files)
            {
                List<Man> row = u.Men.GetRange(i, Math.Min(u.Files, u.Men.Count - i));
                M.StableSort(row, p => -p.X * s + p.Z * c);
                sorted.AddRange(row);
            }
            u.Men = sorted;
        }

        /* ---- 命令 ---- */

        public Unit NearestFoe(Unit u, bool spread = false)
        {
            Unit best = null;
            double bd = 1e9;
            foreach (Unit v in Units)
            {
                if (v.Side == u.Side || v.Rout || v.Men.Count == 0 || v.Hidden) continue;
                double d = u.Dist(v);
                if (spread) foreach (Unit o in Units) if (o != u && o.Foe == v) d += 16;
                if (d < bd) { bd = d; best = v; }
            }
            return best;
        }

        /// <summary>伏擊發動。order 為 true 代表玩家下令，false 代表被魏軍發現。</summary>
        public void Spring(bool order)
        {
            if (Sprung) return;
            Sprung = true; TrappedAt = Trapped;
            foreach (Unit u in Units)
            {
                if (u.Side == 0)
                {
                    u.Hidden = false; u.Fire = true;
                    if (!order) u.Stress += 3;
                    if (u.T.Range > 0) foreach (Man m in u.Men) m.Cd = (order ? .15 : 2) + random() * .7;
                    continue;
                }
                bool inside = u.Cz > Sc.Trap.Value.Z0;
                u.Stress += (inside ? 24 : 6) * (order ? 1 : .4) * u.T.Steady * (u.General != null ? .6 : 1);
                u.Wait = order ? (inside ? 9 : 4) + random() * 3 : 4;
                u.March = false; u.X = u.Cx; u.Z = u.Cz;
            }
            Events.Add(new BattleEvent { Kind = EventKind.Spring, Order = order });
        }

        /* ---- 格子：找附近的人用 ---- */

        private static int Key(double x, double z)
        {
            int i = (int)Math.Floor(x / Cell) + GridN / 2, j = (int)Math.Floor(z / Cell) + GridN / 2;
            i = i < 0 ? 0 : i >= GridN ? GridN - 1 : i;
            j = j < 0 ? 0 : j >= GridN ? GridN - 1 : j;
            return i * GridN + j;
        }

        private List<Man> Near(double x, double z)
        {
            List<Man> c = cells[Key(x, z)];
            return c == null || c.Count == 0 ? null : c;
        }

        /* ---- 每一步 ---- */

        private void StepUnit(Unit u)
        {
            int n = u.Men.Count, busy = 0;
            double sx = 0, sz = 0;
            foreach (Man m in u.Men) { sx += m.X; sz += m.Z; if (m.Foe != null) busy++; }
            u.Cx = sx / n; u.Cz = sz / n; u.Busy = busy;
            u.Stress *= M.Exp(-Dt * Pace.Calm);
            double firm = u.General != null && u.HasLead() ? Pace.Guard : 1;      // 主將還在，親衛不輕易退
            u.Morale = M.Clamp(100 - ((1 - n / (double)u.N0) * Pace.Loss + Math.Min(u.Stress, Pace.Cap)) * firm - broken[u.Side], 0, 100);
            u.Low = u.Morale < Pace.RoutAt ? u.Low + Dt : 0;      // 士氣見底要撐過幾秒才會真的潰逃
            if (!u.Rout && u.Low > Pace.RoutHold)
            {
                u.Rout = true; u.RoutT = 0; u.March = false; u.Goal = null; u.Foe = null;
                Events.Add(new BattleEvent { Kind = EventKind.Rout, U = u });
                foreach (Unit v in Units) if (v != u && v.Side == u.Side && u.Dist(v) < 45) v.Stress += 8 * v.T.Steady;
            }
            if (u.Rout)
            {
                // 逃遠了，還有足夠的人，就重整一次
                u.RoutT += Dt;
                Unit f = NearestFoe(u);
                if (!u.Rallied && u.RoutT > Pace.RallyWait && n > u.N0 * .2 && n > 5 && (f == null || u.Dist(f) > Pace.RallyDist))
                {
                    u.Rout = false; u.Rallied = true; u.Low = 0; u.Stress = Math.Min(u.Stress, 8); u.X = u.Cx; u.Z = u.Cz;
                    u.Files = Math.Min(u.Files, Math.Max(3, (n + 2) / 3));
                    if (f != null) u.A = M.Atan2(f.Cz - u.Cz, f.Cx - u.Cx);
                    AssignSlots(u);
                    Events.Add(new BattleEvent { Kind = EventKind.Rally, U = u });
                }
                return;
            }
            Advance(u, busy);
        }

        private Man FindFoe(Man m, double sight)
        {
            Man best = null;
            double bs = 1e9;
            int r = (int)Math.Ceiling(sight / Cell);
            for (int i = -r; i <= r; i++)
                for (int j = -r; j <= r; j++)
                {
                    List<Man> c = Near(m.X + i * Cell, m.Z + j * Cell);
                    if (c == null) continue;
                    foreach (Man o in c)
                    {
                        if (o.U.Side == m.U.Side || o.Hp <= 0) continue;
                        double d = M.Hyp(o.X - m.X, o.Z - m.Z);
                        if (d > sight || (o.U.Rout && d > m.U.T.Reach + .5)) continue;
                        double s = d + o.Att * .6;
                        if (s < bs) { bs = s; best = o; }
                    }
                }
            return best;
        }

        /// <summary>攻擊從哪邊來：0 正面、1 側面、2 背後。</summary>
        private static int SideOf(Man o, double x, double z)
        {
            double c = M.Cos(M.Atan2(z - o.Z, x - o.X) - (o.U.Rout ? o.A : o.U.A));
            return c > .45 ? 0 : c > -.55 ? 1 : 2;
        }

        private void Hurt(Man o, double dmg, int dir, bool arrow)
        {
            o.Hp -= dmg;
            Unit u = o.U;
            double k = dir == 0 ? 0 : dir == 1 ? 62 : 95, adv = u.Side == 1 ? 1 / ratio : ratio;
            if (arrow) k = k * .4 + 12;
            k *= dmg / u.T.Hp * 2.6 * (u.General != null ? .6 : 1);
            u.Stress += k / u.N0 * u.T.Steady * (u.T.Fickle ? (adv > 1 ? .55 : 1.35) : 1);
            if (o.Hp > 0 || o.Dead > 0) return;
            o.Dead = T; Kills[1 - u.Side]++;
            if (!o.Lead) return;
            Events.Add(new BattleEvent { Kind = EventKind.General, U = u });
            foreach (Unit v in Units) if (v.Side == u.Side) v.Stress += (v == u ? 40 : 18) * v.T.Steady;
        }

        private static readonly double[] DefByDir = { 1, .4, .2 };

        private void Strike(Man m, Man o, bool again)
        {
            UnitType a = m.U.T, d = o.U.T;
            int dir = SideOf(o, m.X, m.Z);
            double up = M.Clamp((m.H - o.H) * 7, -12, 12), merit = m.U.State == "qin" ? Math.Min(10, Merit[m.U.Side] / 16.0) : 0;
            double ch = M.Clamp(35 + a.Atk + merit - m.U.Tired * Pace.TiredHit - (Map.Deep(m.X, m.Z) * 10 - Map.Deep(o.X, o.Z) * 14) + up + (m.Lead ? 25 : 0) - d.Def * DefByDir[dir], 8, 92);
            bool rush = a.Cav && m.V > 4.5;
            double trees = rush ? Math.Max(Map.Wood(m.X, m.Z), Map.Wood(o.X, o.Z)) : 0;
            double charge = rush ? Map.WoodCharge(Counter.ChargeOf(a, d, dir), trees) : 1;
            bool braced = rush && charge < a.Charge - .2;
            m.Swing = 1; m.Cd = Pace.Swing * (.8 + random() * .4) * (1 + m.U.Tired * Pace.TiredSlow) * (m.U.Break > 0 ? 1.6 : 1);
            if (random() * 100 > ch && (!rush || braced)) return;      // 衝鋒必中，除非撞上正面架好的槍矛，或在樹林裡
            if (rush) o.U.Stress += 32 * charge * (a.Big ? 3 : 1) / o.U.N0;
            Hurt(o, Pace.Melee * a.Dmg * (.8 + random() * .4) * (1 - d.Armor) * charge * Counter.Edge(a, d), dir, false);
            if (o.Hp <= 0) Merit[m.U.Side]++;
            if (a.Sweep > 0 && !again)
            {
                int k = a.Sweep - 1;
                List<Man> c = Near(o.X, o.Z);
                if (c != null)
                    foreach (Man q in c)
                        if (k > 0 && q != o && q.U.Side != m.U.Side && q.Hp > 0 && M.Hyp(q.X - m.X, q.Z - m.Z) < a.Reach + 1.2) { k--; Strike(m, q, true); }
            }
            Events.Add(new BattleEvent { Kind = EventKind.Hit, X = o.X, Z = o.Z, H = o.H });
        }

        private void Shoot(Man m, Unit v)
        {
            Man o = v.Men[(int)Math.Floor(random() * v.Men.Count)];
            double d = M.Hyp(o.X - m.X, o.Z - m.Z), life = d / 48 + .12, s = (.45 + d * .026) * m.U.T.Sharp;
            double tx = o.X + (o.X - o.Px) / Dt * life * .8 + M.Gauss(random) * s, tz = o.Z + (o.Z - o.Pz) / Dt * life * .8 + M.Gauss(random) * s;
            Arrows.Add(new Arrow { X0 = m.X, Z0 = m.Z, H0 = m.H + 1.5, X = tx, Z = tz, H = Map.Height(tx, tz), Life = life, Arc = .4 + d * .045, Side = m.U.Side, Dmg = m.U.T.Bolt * Pace.Bolt });
            m.U.Ammo--; m.Swing = 1; m.Cd = Pace.Reload * (.85 + random() * .3); m.A = M.Atan2(o.Z - m.Z, o.X - m.X); Shots++;
            Events.Add(new BattleEvent { Kind = EventKind.Shot });
        }

        private void Land(Arrow r)
        {
            if (Map.Woods != null && random() < Map.WoodCover * Map.Wood(r.X, r.Z)) return;      // 被樹擋掉
            Man best = null;
            double bd = 1;
            for (int i = -1; i <= 1; i++)
                for (int j = -1; j <= 1; j++)
                {
                    List<Man> c = Near(r.X + i * Cell, r.Z + j * Cell);
                    if (c == null) continue;
                    foreach (Man o in c)
                    {
                        if (o.U.Side == r.Side || o.Hp <= 0) continue;
                        double q = M.Hyp(o.X - r.X, o.Z - r.Z) / (o.U.T.Big ? 2.8 : o.U.T.Cav ? 1.4 : 1);
                        if (q < bd) { bd = q; best = o; }
                    }
                }
            if (best == null) { Events.Add(new BattleEvent { Kind = EventKind.Stick, Arrow = r }); return; }
            UnitType d = best.U.T;
            int dir = SideOf(best, r.X0, r.Z0);
            if (dir == 0 && random() < d.Block) { Events.Add(new BattleEvent { Kind = EventKind.Block, X = best.X, Z = best.Z, H = best.H }); return; }
            if (Sc.Trap != null && best.H > 8 && random() < .35) { Events.Add(new BattleEvent { Kind = EventKind.Stick, Arrow = r }); return; }      // 山上有林木掩護
            Hits++;
            Hurt(best, r.Dmg * (.8 + random() * .4) * (1 - d.Armor * .5) * (best.Lead ? .6 : 1), dir, true);
            Events.Add(new BattleEvent { Kind = EventKind.Hit, X = best.X, Z = best.Z, H = best.H });
        }

        private double Strength(int side)
        {
            double k = 0;
            foreach (Man m in Men) if (m.U.Side == side && !m.U.Rout) k += m.Hp;
            return k;
        }

        /// <summary>自由會戰的敵將：先整隊推進，接近後步兵接戰，騎兵和戰車繞側面找弩兵。</summary>
        private void Command(int side)
        {
            var mine = new List<Unit>();
            var foes = new List<Unit>();
            int lost = 0;
            foreach (Unit u in Units)
            {
                if (u.Side == side && u.Rout) lost++;
                if (u.Rout || u.Men.Count == 0) continue;
                if (u.Side != side) foes.Add(u); else if (u.Cmd) mine.Add(u);
            }
            if (mine.Count == 0 || foes.Count == 0) return;
            double near = 1e9, f = side == 1 ? 1 : -1, face = side == 1 ? Math.PI / 2 : -Math.PI / 2;
            foreach (Unit u in mine) if (!u.T.Cav) foreach (Unit v in foes) near = Math.Min(near, u.Dist(v));
            if (go[side] == null && (near < 72 || T > 75)) go[side] = T;
            foreach (Unit u in mine)
            {
                if (u.Foe != null || u.Busy > 2) continue;
                if (go[side] == null)
                {
                    if (u.Goal != null) continue;
                    Unit v = NearestFoe(u);
                    if (!u.T.Cav || u.General != null) OrderMove(u, u.Cx, u.Cz + f * 12, face);
                    else if (v != null && (u.Dist(v) < 34 || u.T.Kite)) OrderAttack(u, v);
                    continue;
                }
                if (u.General != null)
                {
                    if (T - go[side].Value > 32 || lost > 1) { Unit v = NearestFoe(u, true); if (v != null) OrderAttack(u, v); }
                    continue;
                }
                if (u.T.Cav && !u.T.Kite)
                {
                    if (u.Goal != null) { Unit v = NearestFoe(u); if (v != null && u.Dist(v) < 22) OrderAttack(u, v); continue; }
                    Unit t = null;
                    double bd = 1e9;
                    foreach (Unit v in foes)
                    {
                        if (v.T.Range <= 0 || v.T.Cav) continue;
                        double d = u.Dist(v) + 60 * Map.Wood(v.Cx, v.Cz);
                        if (d < bd) { bd = d; t = v; }
                    }
                    t = t ?? NearestFoe(u, true);
                    if (t == null) continue;
                    if (!u.Flanked && Map.Id != "pass") { u.Flanked = true; OrderMove(u, (u.Cx < 0 ? -1 : 1) * 80, t.Cz - f * 4, face); }
                    else OrderAttack(u, t);
                    continue;
                }
                Unit w = NearestFoe(u, u.T.Range <= 0);
                if (w != null) OrderAttack(u, w);
            }
        }

        /// <summary>有人倒下，同一路後面的人往前補。</summary>
        private static void RemoveMan(Man m)
        {
            Unit u = m.U;
            List<Man> a = u.Men;
            int k = a.IndexOf(m);
            if (k < 0) return;
            while (k + u.Files < a.Count) { a[k] = a[k + u.Files]; k += u.Files; }
            a.RemoveAt(k);
        }

        public void Step()
        {
            T += Dt; Tick++;
            foreach (int k in used) cells[k].Clear();
            used.Clear();
            Alive[0] = Alive[1] = 0;
            int trapped = 0;
            foreach (Man m in Men)
            {
                m.Px = m.X; m.Pz = m.Z; m.Ph = m.H; m.Att = 0;
                if (!m.U.Rout) Alive[m.U.Side]++;
                if (Sc.Trap != null && m.U.Side == 1 && m.Z > Sc.Trap.Value.Z0) trapped++;
                int k = Key(m.X, m.Z);
                List<Man> c = cells[k] ??= new List<Man>();
                if (c.Count == 0) used.Add(k);
                c.Add(m);
            }
            Trapped = trapped;
            ratio = Alive[0] / (double)Total[0] / Math.Max(.01, Alive[1] / (double)Total[1]);
            if (ratio == 0) ratio = 1;
            foreach (Man m in Men) if (m.Foe != null) m.Foe.Att++;
            foreach (Unit u in Units) if (u.Men.Count > 0) StepUnit(u);
            if (Sc.Field && Tick % 30 == 0)
            {
                Command(0); Command(1);
                // 收尾：兵力（以生命計，不算潰逃的）剩不到一成半，對方又有兩倍半以上，殘部每秒多掉 4 點士氣，免得滿場追幾輛戰車
                double p0 = Strength(0), p1 = Strength(1);
                for (int s = 0; s < 2; s++)
                {
                    double me = s == 0 ? p0 : p1, foe = s == 0 ? p1 : p0;
                    broken[s] = me < power[s] * .15 && foe > me * 2.5 ? broken[s] + 4 : Math.Max(0, broken[s] - 4);
                }
            }
            if (!Sprung) LookOut();
            foreach (Unit u in Units) if (u.Men.Count > 0) StepMen(u);
            Separate();

            foreach (Arrow r in Arrows) if ((r.T += Dt) >= r.Life) { r.Done = true; Land(r); }
            Arrows.RemoveAll(r => r.Done);

            Bounds2 b = Sc.Bounds;
            bool changed = false;
            foreach (Man m in Men)
            {
                if (m.U.Rout) { if (m.Z < b.Z0 - 55 || m.Z > b.Z1 + 30 || Math.Abs(m.X) > Math.Max(105, b.X1 + 21)) m.Gone = true; }
                else if (!m.U.March)
                {
                    m.X = M.Clamp(m.X, b.X0, b.X1);
                    if (m.U.Side == 0 || Sc.Field) m.Z = M.Clamp(m.Z, b.Z0, b.Z1);      // 自由會戰兩軍都不能出界；馬陵的魏軍是從界外走進來的
                }
                m.H = Map.Height(m.X, m.Z);
                double v = M.Hyp(m.X - m.Px, m.Z - m.Pz) / Dt;
                m.V += (v - m.V) * .2;
                // 腳步相位：走路步子小、踏得密；倒退時倒著算
                double ahead = (m.X - m.Px) * M.Cos(m.A) + (m.Z - m.Pz) * M.Sin(m.A);
                m.Walk += (ahead < 0 ? -v : v) * Dt * (m.U.T.Cav ? 1.5 : m.V > m.U.T.Speed * .68 ? 2.6 : 3.4);
                if (m.Hp <= 0 || m.Gone) { RemoveMan(m); changed = true; }
            }
            if (changed) Men.RemoveAll(m => m.Hp <= 0 || m.Gone);
            if (Won != null) return;
            bool l0 = false, l1 = false;
            foreach (Unit u in Units) if (u.Live) { if (u.Side == 0) l0 = true; else l1 = true; }
            if (l0 && l1) return;
            Won = l0;
            Events.Add(new BattleEvent { Kind = EventKind.Over });
        }

        /// <summary>魏軍前鋒離埋伏的隊伍太近，伏擊就提早暴露。</summary>
        private void LookOut()
        {
            foreach (Unit u in Units)
            {
                if (u.Side != 0 || !u.Hidden) continue;
                foreach (Unit v in Units)
                {
                    if (v.Side != 1 || v.Men.Count == 0) continue;
                    Man lead = v.Men[0];
                    double see = u.Goal != null ? 44 : 24;
                    if (M.Hyp(lead.X - u.Cx, lead.Z - u.Cz) < see || u.Dist(v) < see) { Spring(false); return; }
                }
            }
        }

        /// <summary>人和人不重疊。戰車重得多：人和馬擠上來，讓開的是他們。</summary>
        private void Separate()
        {
            foreach (Man m in Men)
            {
                int id = m.Id;
                double body = m.U.T.Body, mm = m.U.T.Big ? 20 : 1;
                for (int i = -1; i <= 1; i++)
                    for (int j = -1; j <= 1; j++)
                    {
                        List<Man> c = Near(m.X + i * Cell, m.Z + j * Cell);
                        if (c == null) continue;
                        for (int k = 0; k < c.Count; k++)
                        {
                            Man o = c[k];
                            if (o.Id <= id) continue;
                            double dx = o.X - m.X, dz = o.Z - m.Z, q = dx * dx + dz * dz;
                            if (q > 23.04 || q == 0) continue;      // 23.04：兩輛戰車碰在一起的距離平方
                            double reach = body + o.U.T.Body;
                            if (q > reach * reach) continue;
                            double d = Math.Sqrt(q), p = (reach - d) / d * .8, mo = o.U.T.Big ? 20 : 1, pm = p * mo / (mm + mo), po = p * mm / (mm + mo);
                            m.X -= dx * pm; m.Z -= dz * pm; o.X += dx * po; o.Z += dz * po;
                        }
                    }
            }
        }

        /// <summary>打完把倖存者交回去，給之後的大地圖用。</summary>
        public List<UnitResult> Result(int side)
        {
            var list = new List<UnitResult>();
            foreach (Unit u in Units)
                if (u.Side == side)
                    list.Add(new UnitResult { Type = u.Type, Name = u.Name, General = u.General, Start = u.N0, Left = u.Men.Count, Routed = u.Rout, GeneralAlive = u.General != null && u.HasLead() });
            return list;
        }
    }
}
