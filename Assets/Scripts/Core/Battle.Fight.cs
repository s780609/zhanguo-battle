using System;
using System.Collections.Generic;

namespace Zhanguo.Core
{
    /// <summary>接戰：陣線在哪裡、誰推誰，和每一擊、每一箭的結果。</summary>
    public sealed partial class Battle
    {
        /* ---- 陣線 ---- */

        private readonly Dictionary<Unit, int> touching = new Dictionary<Unit, int>();

        /// <summary>馬和車身體大，砍到車身就算，不必搆到中心。</summary>
        private static double Bulk(UnitType t) => Math.Max(t.Cav ? .5 : 0, t.Body - .78);

        private static bool Near2(double dx, double dz, double r) => dx * dx + dz * dz < r * r;

        /// <summary>每隊算一次：前排碰到誰、碰到幾個人、敵人的橫向範圍，然後決定陣線往哪邊推。</summary>
        private void Contacts()
        {
            foreach (Unit u in Units)
            {
                u.Front = null; u.Touch = u.Within = 0; u.Push = 0; u.Locked = false; u.Close = false;
                if (!u.Rout && !u.March) foreach (Unit v in Units) if (v.Side != u.Side && v.Live && u.Dist(v) < 50) { u.Close = true; break; }
                if (!u.Live || u.March || u.Hidden || u.Calm || u.Up || u.Via != null) continue;      // 牆上窄，沒有陣線，各打各的
                touching.Clear();
                int front = Math.Min(u.Files * 2, u.Men.Count);
                double c = M.Cos(u.A), s = M.Sin(u.A);
                for (int i = 0; i < front; i++)
                {
                    Man m = u.Men[i], o = m.Foe;
                    if (o == null || o.U.Rout || o.Hp <= 0) continue;
                    double dx = o.X - m.X, dz = o.Z - m.Z, d = M.Hyp(dx, dz);
                    if (d > u.T.Reach + 1 + Bulk(o.U.T) || (dx * c + dz * s) < d * .35) continue;
                    touching.TryGetValue(o.U, out int k);
                    touching[o.U] = k + (i < u.Files ? 1 : 0);
                    if (i < u.Files) u.Touch++;
                    if (i < u.Files && d < u.T.Reach + Bulk(o.U.T)) u.Within++;
                }
                foreach (KeyValuePair<Unit, int> t in touching) if (u.Front == null || t.Value > touching[u.Front]) u.Front = t.Key;
                u.Locked = u.Touch >= Math.Max(Math.Min(u.Men.Count, u.T.Big ? 2 : 3), Math.Min(u.Files, u.Men.Count) * .2);
                if (u.Front != null) Reachable(u, c, s);
                if (u.Locked) Anchor(u, c, s);
            }
            foreach (Unit u in Units) u.Sides = Flankers(u);
            foreach (Unit u in Units)
            {
                if (u.Front == null || !u.Locked) continue;
                Unit v = u.Front;
                bool both = v.Front == u && v.Locked;
                if (both && Units.IndexOf(v) < Units.IndexOf(u)) continue;      // 互相頂住的只算一次
                double lean = Lean(u, v), a = Weight(u) * lean, b = Weight(v) * (2 - lean) * (both ? 1 : .7), k = (a - b) / (a + b), rate = Math.Abs(k) < .06 ? 0 : (k - Math.Sign(k) * .06) * Pace.Shove * (v.Sides > 0 || both && u.Sides > 0 ? Pace.Pinned : 1);      // 被夾住的隊伍退不掉，不會整隊滑出包圍
                u.Push += rate;
                if (both) v.Push -= rate;
                // 衝勁：撞上去的那一下把對方整隊往後頂
                double hit = u.Drive * (u.T.Big ? 2.4 : u.T.Cav ? 1.6 : .5) - (both ? v.Drive * (v.T.Big ? 2.4 : v.T.Cav ? 1.6 : .5) : 0);
                Shove(v, M.Cos(u.A), M.Sin(u.A), rate + Math.Max(0, hit));
                Shove(u, M.Cos(u.A), M.Sin(u.A), rate + Math.Min(0, hit));
            }
        }

        /// <summary>前排被擋住上不去時，把陣形的中心拉回來，免得站位跑到敵人後面。</summary>
        private static void Anchor(Unit u, double c, double s)
        {
            int n = u.Men.Count, files = Math.Min(u.Files, n);
            double off = 0;
            for (int i = 0; i < files; i++)
            {
                SlotPos(i, n, u.X, u.Z, u.A, u.Files, u.T, out double x, out double z);
                off += (u.Men[i].X - x) * c + (u.Men[i].Z - z) * s;
            }
            off /= files;
            if (off > -.6) return;
            double back = Math.Max(off + .6, -2.5 * Dt);
            u.X += c * back; u.Z += s * back;
        }

        private static void Shove(Unit u, double x, double z, double v)
        {
            if (u.March || u.Break > 0) return;
            u.X += x * v * Dt; u.Z += z * v * Dt;
        }

        /// <summary>推擠的份量：正面有多少人、後面有多厚、每個人多重多累、士氣如何。</summary>
        private static double Weight(Unit u)
        {
            int n = u.Men.Count, files = Math.Min(u.Files, n);
            double ranks = Math.Min(6, n / (double)files), one = (u.T.Big ? 5 : u.T.Cav ? 1.5 : 1) * (1 + u.T.Armor) * (.6 + (u.T.Atk + u.T.Def) / 180);
            double hp = 0;
            for (int i = 0; i < files; i++) hp += u.Men[i].Hp / u.T.Hp / files;
            return Math.Max(1, u.Touch) * one * (1 + ranks * .12) * (.6 + .4 * hp) * (1 - .35 * u.Tired) * (.5 + u.Morale / 200) * Root(u);
        }

        /// <summary>前方敵人（不只一隊）橫向佔到哪裡。</summary>
        private void Reachable(Unit u, double c, double s)
        {
            u.SideMin = 1e9; u.SideMax = -1e9;
            foreach (Unit v in Units)
            {
                if (v.Side == u.Side || !v.Live || u.Dist(v) > 45) continue;
                foreach (Man o in v.Men)
                {
                    double dx = o.X - u.X, dz = o.Z - u.Z, along = dx * c + dz * s;
                    if (along < -4 || along > 26) continue;
                    double side = -dx * s + dz * c;
                    if (side < u.SideMin) u.SideMin = side;
                    if (side > u.SideMax) u.SideMax = side;
                }
            }
        }

        /// <summary>第 i 個人在陣形裡的橫向位置，右手邊是正的。</summary>
        private static double SideOfSlot(Unit u, int i)
        {
            int n = u.Men.Count, rank = i / u.Files, ranks = (n + u.Files - 1) / u.Files, inRank = rank == ranks - 1 ? n - rank * u.Files : u.Files;
            return (i % u.Files - (inRank - 1) / 2.0) * u.T.Gap;
        }

        /* ---- 出手 ---- */

        /// <summary>視線內最好打的敵人：近的優先，已經有很多人圍攻的往後排。</summary>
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
                        if (o.U.Side == m.U.Side || o.Hp <= 0 || Split(m, o)) continue;
                        double d = M.Hyp(o.X - m.X, o.Z - m.Z) - Bulk(o.U.T);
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
            u.Stress += k / u.N0 * u.T.Steady * (u.T.Fickle ? (adv > 1 ? .55 : 1.2) : 1);
            if (o.Hp > 0) { o.Flinch = 1; return; }
            if (o.Dead > 0) return;
            o.Dead = T; Kills[1 - u.Side]++;
            Events.Add(new BattleEvent { Kind = EventKind.Death, X = o.X, Z = o.Z, H = o.H, U = u });
            if (!o.Lead) return;
            Events.Add(new BattleEvent { Kind = EventKind.General, U = u });
            foreach (Unit v in Units) if (v.Side == u.Side && (!Open || v.Army == u.Army)) v.Stress += (v == u ? 40 : 18) * v.T.Steady;
        }

        /// <summary>傷害的運氣：平均 1.2。偶爾一擊砍中要害，才會一開始就有人倒下，不是整排一起倒。</summary>
        private double Luck()
        {
            double r = random();
            return r < .1 ? 3 : .5 + (r - .1) / .9;
        }

        private static readonly double[] DefByDir = { 1, .4, .2 };

        private void Strike(Man m, Man o, bool again)
        {
            UnitType a = m.U.T, d = o.U.T;
            int dir = SideOf(o, m.X, m.Z);
            double up = Fort != null ? M.Clamp((m.H - o.H) * 7, -12, 12) : M.Clamp((m.H - o.H) * Pace.SlopeHit, -Pace.SlopeHitMost, Pace.SlopeHitMost), merit = m.U.State == "qin" ? Math.Min(10, Merit[m.U.Side] / 16.0) : 0;
            double ch = M.Clamp(35 + a.Atk + merit - m.U.Tired * Pace.TiredHit - (Map.Deep(m.X, m.Z) * 10 - Map.Deep(o.X, o.Z) * 14) + up + (m.Lead ? 25 : 0) - (m.On != null && m.On.Ladder ? 15 : 0) - d.Def * DefByDir[dir], 8, 92);
            bool rush = a.Cav && m.V > 4.5;
            double trees = rush ? Math.Max(Map.Wood(m.X, m.Z), Map.Wood(o.X, o.Z)) : 0;
            double charge = !rush || Pointed(o, dir) ? 1 : Map.WoodCharge(Counter.ChargeOf(a, d, dir), trees);
            bool braced = rush && charge < a.Charge - .2;
            if (rush && !braced) charge *= Plummet(m.U);
            m.Swing = 1; m.Reload = 0; m.Cd = Pace.Swing * a.Swing * (.8 + random() * .4) * (1 + m.U.Tired * Pace.TiredSlow) * (m.U.Break > 0 ? 1.6 : 1);
            if (random() * 100 > ch && (!rush || braced))      // 衝鋒必中，除非撞上正面架好的槍矛，或在樹林裡
            {
                if (dir == 0 && o.Down <= 0) o.Guard = 1;
                Events.Add(new BattleEvent { Kind = EventKind.Parry, X = o.X, Z = o.Z, H = o.H, U = o.U, By = m.U });
                return;
            }
            Aimed(o, m.X, m.Z);
            if (rush) o.U.Stress += 32 * charge * (a.Big ? 3 : 1) / o.U.N0;
            Hurt(o, Pace.Melee * a.Dmg * Luck() * (1 - d.Armor) * charge * Counter.Edge(a, d), dir, false);
            if (o.Hp <= 0) Merit[m.U.Side]++;
            if (rush && !braced) Topple(m, o);
            if (a.Sweep > 0 && !again)
            {
                int k = a.Sweep - 1;
                List<Man> c = Near(o.X, o.Z);
                if (c != null)
                    foreach (Man q in c)
                        if (k > 0 && q != o && q.U.Side != m.U.Side && q.Hp > 0 && !Split(m, q) && M.Hyp(q.X - m.X, q.Z - m.Z) < a.Reach + 1.2) { k--; Strike(m, q, true); }
            }
            Events.Add(new BattleEvent { Kind = EventKind.Hit, X = o.X, Z = o.Z, H = o.H, U = o.U, By = m.U });
        }

        /// <summary>撞不開的對手：騎兵、戰車，和正面架好槍矛的步兵。</summary>
        private static bool Holds(Man m, Man o) => o.U.T.Cav || o.Down <= 0 && o.U.T.Arm == Arm.Pole && !o.U.Rout && SideOf(o, m.X, m.Z) == 0;

        /// <summary>
        /// 衝鋒中的一騎：對準前面直衝，撞開沿路的步兵，直到衝勁用完。回傳 true 表示這一步已經走完。
        /// 衝勁是一路跑過來累積的；在樹林裡、撤退時沒有。
        /// </summary>
        private bool Charging(Man m)
        {
            Unit u = m.U;
            if (u.Break > 0 || !u.Running || u.Back || Map.Wood(m.X, m.Z) > .5) { m.Rush = 0; return false; }
            if (!u.Burst && u.Drive >= 1) m.Rush = m.V > Pace.RushSpeed ? 1 : 0;      // 還沒碰到敵陣
            if (m.Rush <= 0) return false;
            bool big = u.T.Big, hit = false;
            double c = M.Cos(m.A), s = M.Sin(m.A), body = u.T.Body, nose = big ? 1.2 : Spine;
            for (int i = -1; i <= 1; i++)
                for (int j = -1; j <= 1; j++)
                {
                    List<Man> l = Near(m.X + i * Cell, m.Z + j * Cell);
                    if (l == null) continue;
                    foreach (Man o in l)
                    {
                        if (o.U.Side == u.Side || o.Hp <= 0 || Split(m, o)) continue;
                        double dx = o.X - m.X, dz = o.Z - m.Z, on = dx * c + dz * s, off = -dx * s + dz * c;
                        if (on > 0 && on < nose + o.U.T.Reach && Math.Abs(off) < (big ? 1.7 : .9) && Pointed(o, SideOf(o, m.X, m.Z))) { Spear(m, o); m.Rush = 0; return false; }      // 戟比馬頭長，還沒撞到人就先被扎到
                        if (on < -.3 || !Near2(on - M.Clamp(on, 0, nose), off, (big ? 1.7 : Barrel + .2) + o.U.T.Body)) continue;
                        hit = true;
                        if (Holds(m, o)) { m.Rush = 0; return false; }
                        if (o.Down > 0) continue;
                        Trample(m, o, c, s, off, 1);
                        if (big) Knock(m, o, c, s);
                    }
                }
            if (hit) u.Burst = true;
            if (!u.Burst) return false;      // 還在接近，照陣形跑
            m.Rush -= Dt / (big ? Pace.RushTimeBig : Pace.RushTime);
            if (m.Rush <= 0) { m.Rush = 0; return false; }
            m.Foe = m.Foe != null && m.Foe.Hp > 0 ? m.Foe : FindFoe(m, u.T.Reach);
            if (m.Foe != null && m.Cd <= 0) Strike(m, m.Foe, false);
            MoveMan(m, m.X + c * 6, m.Z + s * 6, u.T.Speed * Pace.Run * (.55 + .45 * m.Rush), false);
            return true;
        }

        /// <summary>戰車又寬又重：被撞飛的人再撞倒旁邊的一兩個。</summary>
        private void Knock(Man m, Man o, double c, double s)
        {
            List<Man> l = Near(o.X + c, o.Z + s);
            if (l == null) return;
            foreach (Man q in l)
                if (q != o && q.U.Side != m.U.Side && q.Hp > 0 && q.Down <= 0 && !Holds(m, q) && !Split(m, q) && Near2(q.X - o.X, q.Z - o.Z, 1.5) && random() < .5)
                    Trample(m, q, c, s, (q.Z - m.Z) * c - (q.X - m.X) * s, .5);
        }

        /// <summary>馬或車撞上一個步兵：往前、往旁邊飛出去，受一點傷，馬也慢下來。</summary>
        private void Trample(Man m, Man o, double c, double s, double off, double force)
        {
            bool big = m.U.T.Big;
            double side = (off >= 0 ? 1 : -1) * (.45 + random() * .5), on = .8, l = M.Hyp(side, on);
            m.Rush = Math.Max(0, m.Rush - (big ? Pace.BumpBig : Pace.Bump * 2 / m.U.T.Charge) * force * (1 + o.U.T.Block * Pace.BumpShield) / Plummet(m.U));
            int dir = SideOf(o, m.X, m.Z);
            o.U.Stress += (big ? 14 : 8) / (double)o.U.N0;
            Hurt(o, (big ? Pace.TrampleBig : Pace.Trample) * force * Plummet(m.U) * m.U.T.Dmg * (1 - o.U.T.Armor) * (.5 + random()), dir, false);
            if (o.Hp <= 0) Merit[m.U.Side]++;
            o.PushX = (c * on - s * side) / l; o.PushZ = (s * on + c * side) / l;
            o.Down = 1.3 + random() * .9; o.Swing = 0;
            o.Fly = (big ? Pace.ThrowBig : Pace.Throw) * (.6 + .4 * m.Rush) * (.6 + .4 * force);
            Events.Add(new BattleEvent { Kind = EventKind.Crash, X = o.X, Z = o.Z, H = o.H, U = m.U });
        }

        private static void Aimed(Man o, double x, double z)
        {
            double dx = o.X - x, dz = o.Z - z;
            Norm(ref dx, ref dz);
            o.PushX = dx; o.PushZ = dz;
        }

        /// <summary>衝鋒撞進步兵：被撞的人和旁邊的人往後飛一小段，倒地要爬起來。馬和車撞不倒。</summary>
        private void Topple(Man m, Man o)
        {
            bool big = m.U.T.Big;
            Events.Add(new BattleEvent { Kind = EventKind.Crash, X = o.X, Z = o.Z, H = o.H, U = m.U });
            double r = big ? 1.4 : 1.2;
            for (int i = -1; i <= 1; i++)
                for (int j = -1; j <= 1; j++)
                {
                    List<Man> c = Near(o.X + i * Cell, o.Z + j * Cell);
                    if (c == null) continue;
                    foreach (Man q in c)
                    {
                        if (q.U.Side == m.U.Side || q.U.T.Cav || q.Down > 0 || Split(m, q) || !Near2(q.X - o.X, q.Z - o.Z, r)) continue;
                        if (q != o && random() > (big ? .75 : .55)) continue;
                        Aimed(q, m.X, m.Z);
                        q.Down = 1.1 + random() * .7; q.Swing = 0;
                        q.Fly = big ? 7 : 5;
                    }
                }
        }

        private void Shoot(Man m, Unit v)
        {
            Man o = v.Men[(int)Math.Floor(random() * v.Men.Count)];
            Loose(o, m.X, m.Z, m.H + 1.5, m.U.Side, m.U.Type, m.U.T);
            m.U.Ammo--; m.Swing = 1; m.Reload = m.Cd = Pace.Reload * (.85 + random() * .3); m.A = M.Atan2(o.Z - m.Z, o.X - m.X); Shots++;
            Events.Add(new BattleEvent { Kind = EventKind.Shot, X = m.X, Z = m.Z, H = m.H, U = m.U });
        }

        /// <summary>從這裡射一箭到 o 身上，越遠越散。</summary>
        private void Loose(Man o, double x, double z, double h, int side, string from, UnitType t)
        {
            double d = M.Hyp(o.X - x, o.Z - z), life = d / 48 + .12, s = (.45 + d * .026) * t.Sharp;
            double tx = o.X + (o.X - o.Px) / Dt * life * .8 + M.Gauss(random) * s, tz = o.Z + (o.Z - o.Pz) / Dt * life * .8 + M.Gauss(random) * s;
            double end = o.Up || o.On != null ? o.H + (o.H - o.Ph) / Dt * life * .8 : Map.Height(tx, tz);
            Arrows.Add(new Arrow { X0 = x, Z0 = z, H0 = h, X = tx, Z = tz, H = end, Life = life, Arc = .4 + d * .045, Side = side, From = from, Dmg = t.Bolt * Pace.Bolt * (Fort != null ? 1 : Plunge(h - 1.5, end)) });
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
                        if (o.U.Side == r.Side || o.Hp <= 0 || Fort != null && Math.Abs(o.H - r.H) > Storm.Level) continue;
                        double q = M.Hyp(o.X - r.X, o.Z - r.Z) / (o.U.T.Big ? 2.1 : o.U.T.Cav ? 1 : .55);      // 和間距成比例，站得密不會更容易中箭
                        if (q < bd) { bd = q; best = o; }
                    }
                }
            if (best == null) { Events.Add(new BattleEvent { Kind = EventKind.Stick, Arrow = r }); return; }
            UnitType d = best.U.T;
            int dir = SideOf(best, r.X0, r.Z0);
            best.U.Pelted = T;
            if (best.Up && Fort.O(r.Z0) > Fort.Half && r.H0 < Fort.Top + .5 && random() < Storm.Merlon) { Events.Add(new BattleEvent { Kind = EventKind.Stick, Arrow = r }); return; }      // 射在女牆上
            if (dir == 0 && random() < d.Block) { best.Guard = 1; Events.Add(new BattleEvent { Kind = EventKind.Block, X = best.X, Z = best.Z, H = best.H }); return; }
            if (Sc.Trap != null && best.H > 8 && random() < .35) { Events.Add(new BattleEvent { Kind = EventKind.Stick, Arrow = r }); return; }      // 山上有林木掩護
            Hits++;
            Aimed(best, r.X0, r.Z0);
            Hurt(best, r.Dmg * (.8 + random() * .4) * (1 - d.Armor * .5) * (best.Lead ? .6 : 1), dir, true);
            Events.Add(new BattleEvent { Kind = EventKind.Hit, X = best.X, Z = best.Z, H = best.H, Arrow = r });
        }
    }
}
