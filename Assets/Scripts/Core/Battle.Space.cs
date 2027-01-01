using System;
using System.Collections.Generic;

namespace Zhanguo.Core
{
    /// <summary>
    /// 隊和隊之間的位置：不踩進正在打的友軍、繞去敵隊的側面、停下來疊在一起就讓開，和被夾擊的動搖。
    /// 人和人不重疊是另一件事（Separate）。
    /// </summary>
    public sealed partial class Battle
    {
        /// <summary>
        /// 兩個隊形的框（u 四周多留 pad 公尺）有沒有重疊。有的話，n 是從 u 指向 v、最快分得開的方向，deep 是要分開多遠。
        /// </summary>
        internal static bool Overlap(Unit u, Goal at, Unit v, Goal other, double pad, out double nx, out double nz, out double deep)
        {
            nx = nz = 0; deep = 1e9;
            Orders.Size(u, u.Files, out double uw, out double ud); Orders.Size(v, v.Files, out double vw, out double vd);
            uw += pad; ud += pad;
            double dx = other.X - at.X, dz = other.Z - at.Z, far = uw + ud + vw + vd;
            if (dx * dx + dz * dz > far * far) return false;
            double uc = M.Cos(at.A), us = M.Sin(at.A), vc = M.Cos(other.A), vs = M.Sin(other.A);
            for (int i = 0; i < 4; i++)
            {
                // 依序看兩個框的四個方向，有一個方向分得開就沒有重疊
                double ax = i == 0 ? uc : i == 1 ? -us : i == 2 ? vc : -vs, az = i == 0 ? us : i == 1 ? uc : i == 2 ? vs : vc, apart = dx * ax + dz * az;
                double over = ud * Math.Abs(uc * ax + us * az) + uw * Math.Abs(uc * az - us * ax) + vd * Math.Abs(vc * ax + vs * az) + vw * Math.Abs(vc * az - vs * ax) - Math.Abs(apart);
                if (over <= 0) return false;
                if (over >= deep) continue;
                int sign = apart < 0 ? -1 : 1;
                deep = over; nx = ax * sign; nz = az * sign;
            }
            return true;
        }

        private static Goal Spot(Unit u) => new Goal(u.X, u.Z, u.A);

        /// <summary>陣形站得穩、會佔位置的隊伍。行軍、埋伏、衝進敵陣、脫離戰鬥、騎射拉開時都不算。</summary>
        private static bool Solid(Unit u) => u.Live && !u.March && !u.Hidden && !u.Burst && u.Break <= 0 && !u.Kiting && u.Via == null;

        /// <summary>
        /// 要去打的路上，前面有自己人正在打，或同樣要打這一隊而且比較近，就不踩進去：
        /// 去掉往他們走的分量，只剩橫移；正後方的就停下來當後備（Queued）。
        /// </summary>
        private void Yield(Unit u, ref double dx, ref double dz)
        {
            if (!Solid(u)) return;
            foreach (Unit v in Units)
            {
                if (v == u || v.Side != u.Side || !Solid(v) || !Beside(u, v)) continue;
                if (v.Touch == 0 && !(v.Foe == u.Foe && v.Dist(v.Foe) < u.Dist(u.Foe))) continue;
                if (!Overlap(u, Spot(u), v, Spot(v), 1, out double nx, out double nz, out _)) continue;
                double into = dx * nx + dz * nz;
                if (into <= 0) continue;
                dx -= nx * into; dz -= nz * into;
                if (v.Touch > 0 && dx * dx + dz * dz < .3) u.Stay = 1.5;
            }
        }

        /// <summary>在後面等太久就記下這一隊沒有位置，自己作主的隊伍會先看別的對手。一段時間只記一次，免得來回換。</summary>
        private void Wait(Unit u)
        {
            u.Waited = u.Queued ? u.Waited + Dt : 0;
            if (u.Waited > Pace.Patience && T >= u.ShutTill) { u.Shut = u.Foe; u.ShutTill = T + Pace.Shut; }
        }

        /// <summary>剛剛才發現那一隊前面被自己人佔滿了。</summary>
        internal bool Full(Unit u, Unit v) => u.Shut == v && T < u.ShutTill;

        /// <summary>
        /// 步兵去打的敵隊已經有自己人頂著正面，側面又空著，就改走側面的集合點（改寫 gx、gz）。
        /// 選了一邊就不換，除非那邊被佔了。兩邊都不空就照原路走，在後面等。
        /// </summary>
        private bool GoRound(Unit u, ref double gx, ref double gz)
        {
            Unit f = u.Foe;
            if (u.Locked || u.Touch > 0 && u.Round == 0 || u.T.Cav || u.T.Archer) { u.Round = 0; return false; }
            bool taken = false;
            foreach (Unit v in Units) if (v != u && v.Side == u.Side && v.Live && v.Foe == f && !v.T.Archer && v.Dist(f) < u.Dist(f)) { taken = true; break; }
            double c = M.Cos(f.A), s = M.Sin(f.A), dx = u.X - f.Cx, dz = u.Z - f.Cz, fwd = dx * c + dz * s, side = -dx * s + dz * c;
            Orders.Size(f, f.Files, out double wide, out double back); Orders.Size(u, u.Files, out double own, out double deep);
            if (!taken || fwd < back * .5 || Math.Abs(side) > wide + 2 && Math.Abs(side) > fwd * 2.5) { u.Round = 0; return false; }      // 沒人頂著，或已經在側面
            int first = u.Round != 0 ? u.Round : side < 0 ? -1 : 1;
            for (int k = 0; k < 2; k++)
            {
                int hand = k == 0 ? first : -first;
                double near = wide + deep + 4, ahead = back + deep + 5, wing = Wing(u, f, hand, side, near, ref ahead), off = wing * hand, x = f.Cx - s * off, z = f.Cz + c * off;
                if (M.Hyp(x - u.X, z - u.Z) > Pace.RoundFar || Sc.Bounds.Outside(x, z) > -4 || !Free(u, f, hand, f.Cx - s * near * hand, f.Cz + c * near * hand)) continue;
                u.Round = hand;
                // 還沒拉到旁邊之前先橫著走，不要斜切過去撞在敵隊的角上
                if (side * hand >= (wing > near ? wing - 1 : wide + own * .6)) ahead = 0;
                gx = x + c * ahead; gz = z + s * ahead;
                return true;
            }
            u.Round = 0;
            return false;
        }

        /// <summary>
        /// 繞側面要拉開多寬（傳回值，至少 wing）、橫著走時離敵隊多遠（ahead）。
        /// 路上有正在打的友軍就從他們背後過、從他們外側進去，不會卡在他們的角上。
        /// </summary>
        private double Wing(Unit u, Unit f, int hand, double from, double wing, ref double ahead)
        {
            double c = M.Cos(f.A), s = M.Sin(f.A);
            Orders.Size(u, u.Files, out double own, out double thick);
            own = M.Hyp(own, thick);      // 轉彎時斜著，角落伸得比較遠
            foreach (Unit v in Units)
            {
                if (v == u || v.Side != u.Side || v.Touch == 0 || !Solid(v)) continue;
                double dx = v.Cx - f.Cx, dz = v.Cz - f.Cz, fwd = dx * c + dz * s, side = -dx * s + dz * c;
                Orders.Size(v, v.Files, out double wide, out double deep);
                double near = side * hand - wide - own, far = side * hand + wide + own + 2;
                if (fwd < 0 || fwd > 30 || far < from * hand || near > wing) continue;      // 不在路上
                ahead = Math.Max(ahead, fwd + deep + own + 1.5);
                wing = Math.Max(wing, far);
            }
            return wing;
        }

        /// <summary>側面的集合點附近沒有別的敵隊，也沒有自己人先佔了。</summary>
        private bool Free(Unit u, Unit f, int hand, double x, double z)
        {
            foreach (Unit v in Units)
            {
                if (v == u || v == f || !v.Live) continue;
                if (v.Side == u.Side && v.Foe == f && v.Round == hand || M.Hyp(v.Cx - x, v.Cz - z) < (v.Side == u.Side ? 9 : 14)) return false;
            }
            return true;
        }

        /// <summary>停著的隊伍疊在一起就慢慢讓開；正在打的不動，讓的是旁邊的。走在路上的可以穿過去。</summary>
        private void Part()
        {
            for (int i = 0; i < Units.Count; i++)
                for (int j = i + 1; j < Units.Count; j++)
                {
                    Unit u = Units[i], v = Units[j];
                    if (u.Side != v.Side || u.Goal != null || v.Goal != null || !Solid(u) || !Solid(v) || !Beside(u, v)) continue;
                    double a = T - u.Met < 5 ? 0 : 1, b = T - v.Met < 5 ? 0 : 1;      // 剛剛還在打的也不動，免得正面被擠掉
                    if (a + b == 0 || !Overlap(u, Spot(u), v, Spot(v), 0, out double nx, out double nz, out double deep) || deep < .3) continue;
                    if (u.Up)
                    {
                        // 牆上只有左右能讓
                        Orders.Size(u, u.Files, out double uw, out _); Orders.Size(v, v.Files, out double vw, out _);
                        nx = v.X < u.X ? -1 : 1; nz = 0; deep = uw + vw - Math.Abs(v.X - u.X);
                    }
                    if (a > 0 && Shoved(u, -nx, -nz)) a = 0;      // 背後就是邊界，由另一隊讓
                    if (b > 0 && Shoved(v, nx, nz)) b = 0;
                    if (a + b == 0) continue;
                    double k = Math.Min(deep, Pace.Part * Dt) / (a + b);
                    u.X -= nx * k * a; u.Z -= nz * k * a; v.X += nx * k * b; v.Z += nz * k * b;
                }
        }

        /// <summary>往這個方向再讓，就到地圖邊上了。</summary>
        private bool Shoved(Unit u, double dx, double dz)
        {
            double was = Sc.Bounds.Outside(u.X, u.Z), next = Sc.Bounds.Outside(u.X + dx, u.Z + dz);
            return next > -4 && next > was;
        }

        /// <summary>正面被頂住的時候，側面和背後還有幾隊敵人在打。</summary>
        private int Flankers(Unit u)
        {
            int n = 0;
            if (!u.Live || !u.Locked) return 0;
            foreach (Unit v in Units)
                if (v.Side != u.Side && v.Live && v.Front == u && v.Touch > 2 && v != u.Front && Off(M.Atan2(v.Cz - u.Cz, v.Cx - u.Cx), u.A) > .9) n++;
            return n;
        }

        /// <summary>
        /// 正面被頂住，側面或背後又有敵隊在打：動搖慢慢加深，兩邊以上更深。旁邊有友軍並肩，加深得慢。解圍就慢慢恢復。
        /// 每秒算一次。
        /// </summary>
        private void Squeeze(Unit u)
        {
            double most = u.Sides == 0 ? 0 : u.Sides == 1 ? Pace.PinchOne : Pace.PinchBoth;
            if (u.Pinch > most) { u.Pinch = Math.Max(most, u.Pinch - Pace.PinchEase); return; }
            bool backed = false;
            foreach (Unit v in Units) if (v != u && v.Side == u.Side && Solid(v) && !v.T.Archer && Off(v.A, u.A) < 1 && Overlap(u, Spot(u), v, Spot(v), 5, out _, out _, out _)) { backed = true; break; }
            u.Pinch = Math.Min(most, u.Pinch + Pace.PinchGrow * u.T.Steady * (backed ? .5 : 1));
        }
    }
}
