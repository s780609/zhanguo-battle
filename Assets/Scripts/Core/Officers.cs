using System;
using System.Collections.Generic;

namespace Zhanguo.Core
{
    /// <summary>
    /// 玩家這邊的部隊長。只管閒著的隊伍：轉向靠近的敵人、迎上去打、支援旁邊的友軍，打完回到玩家放的位置。
    /// 玩家一下令（移動、進攻、固守）就照命令，做完才恢復自主；固守的隊伍只轉向，不離開。
    /// </summary>
    public sealed class Officers : ICommander
    {
        private sealed class Post
        {
            public int Told = -1;
            public bool Set;
            public double X, Z, A, Quiet;
            /// <summary>剛做完玩家的命令，到這個時間之前只迎擊衝著自己來的敵人。</summary>
            public double Rest;
        }

        private readonly Battle w;
        private readonly int side;
        private readonly Dictionary<Unit, Post> posts = new Dictionary<Unit, Post>();

        public Officers(Battle battle, int side) { w = battle; this.side = side; }

        public void Step()
        {
            if (!w.Sprung) return;
            foreach (Unit u in w.Units)
            {
                if (u.Side != side || !u.Live || u.Hidden || u.March || u.Auto || u.Ai || u.Wait > 0) continue;
                if (!posts.TryGetValue(u, out Post p)) posts[u] = p = new Post();
                Think(u, p);
            }
        }

        private void Think(Unit u, Post p)
        {
            if (p.Told != u.Told) { p.Told = u.Told; p.Set = false; }
            bool idle = u.Goal == null && u.Foe == null;
            if (!idle && !u.Own) { p.Set = false; p.Rest = w.T + Pace.Settle; return; }      // 玩家的命令還沒做完
            if (idle) u.Own = false;
            if (!p.Set) { p.Set = true; p.X = u.Cx; p.Z = u.Cz; p.A = u.A; p.Quiet = w.T; }
            if (u.Break > 0) return;
            bool shoots = u.T.Archer && u.Ammo > 0;
            if (u.Busy > 2)
            {
                // 已經打起來了：認準正在打的這一隊，不要只是站著擋
                p.Quiet = w.T;
                if (idle && !u.Stand && !shoots) Engage(u, Against(u), false);
                return;
            }
            Unit best = null;
            if (!u.Stand && !shoots && u.General == null && u.Morale > Pace.Waver && u.Tired < .8)
            {
                double low = 1e9;
                foreach (Unit v in w.Units)
                {
                    if (v.Side == side || !v.Live || v.Hidden) continue;
                    double s = Score(u, p, v);
                    if (v == u.Foe) s -= 15;      // 已經選了就別三心二意
                    if (s < low) { low = s; best = v; }
                }
                if (low >= 1e6) best = null;
            }
            if (best != null)
            {
                p.Quiet = w.T;
                if (best != u.Foe) Engage(u, best, u.T.Cav && u.Dist(best) < 75);
                return;
            }
            Unit near = w.NearestFoe(u);
            bool threat = near != null && u.Dist(near) < Pace.Alert;
            if (threat) p.Quiet = w.T;
            bool away = M.Hyp(p.X - u.Cx, p.Z - u.Cz) > 6;
            if (u.Foe != null || idle && away && !u.Stand && w.T - p.Quiet > 4)
            {
                // 追得太遠，或附近沒事了：回到玩家放的位置
                w.OrderMove(u, p.X, p.Z, p.A);
                u.Own = true;
                return;
            }
            if (idle && threat && !shoots) w.Face(u, M.Atan2(near.Cz - u.Cz, near.Cx - u.Cx));      // 弓弩瞄準時自己會轉
        }

        private void Engage(Unit u, Unit v, bool run)
        {
            if (v == null) return;
            w.OrderAttack(u, v, run);
            u.Own = true;
        }

        /// <summary>這一隊的人多半在跟誰打。</summary>
        private static Unit Against(Unit u)
        {
            var n = new Dictionary<Unit, int>();
            Unit best = null;
            foreach (Man m in u.Men)
            {
                if (m.Foe == null || !m.Foe.U.Live) continue;
                n.TryGetValue(m.Foe.U, out int k);
                n[m.Foe.U] = k + 1;
                if (best == null || k + 1 > n[best]) best = m.Foe.U;
            }
            return best;
        }

        /// <summary>v 附近某一邊有多少兵力，u 一定算進去。車騎一個抵好幾個。</summary>
        private double Near(Unit u, Unit v, int of)
        {
            double n = 0;
            foreach (Unit o in w.Units)
                if (o.Side == of && o.Live && !o.Hidden && (o == u || o.Dist(v) < 42)) n += Heads(o);
            return n;
        }

        private static double Heads(Unit u) => u.Men.Count * (u.T.Big ? 5 : u.T.Cav ? 1.6 : 1);

        /// <summary>該不該去打這一隊，越小越想打；1e6 以上是不去。</summary>
        private double Score(Unit u, Post p, Unit v)
        {
            const double no = 1e9;
            bool cav = u.T.Cav, me = v.Foe == u || v.Front == u;
            double d = u.Dist(v);
            if (!me && w.T < p.Rest) return no;
            if (M.Hyp(v.Cx - p.X, v.Cz - p.Z) > (cav ? Pace.LeashCav : Pace.LeashFoot)) return no;
            bool help = false, guard = false;
            int gang = 0;
            foreach (Unit o in w.Units)
            {
                if (o == u || o.Side != side || !o.Live) continue;
                if (o.Foe == v) gang++;
                if (o.Front != v && (v.Foe != o || o.Busy < 3) || u.Dist(o) > (cav ? 95 : 65)) continue;
                help = true;
                guard |= o.General != null;
            }
            if (d > (cav ? Pace.NoticeCav : Pace.NoticeFoot) && !help && !me) return no;
            double way = M.Atan2(u.Cz - v.Cz, u.Cx - v.Cx);
            bool facing = Math.Abs(M.AngDiff(way - v.A)) < 1.2, held = v.Locked && v.Front != u;
            if (cav && v.T.Arm == Arm.Pole && !v.T.Cav && facing && !held) return no;      // 不往架好的槍矛正面撞
            if (u.T.Arm == Arm.Pole && !cav && v.T.Cav && !v.T.Archer && !held) return no;      // 槍矛站穩了等車騎來，不去追
            double even = Commander.Even(u, v);
            // 敵人整條陣線壓過來時，一隊隊衝上去是送死：只打衝著自己來的、被友軍纏住的，和那附近我們佔優勢的
            if (!me && !held)
            {
                double theirs = Near(null, v, 1 - side);
                if (Near(u, v, side) * Math.Exp(even) < theirs * (theirs > Heads(v) ? Pace.Odds : Pace.Lone)) return no;
            }
            return d - (me ? 20 : 0) - (help ? 15 : 0) - (guard ? 25 : 0) - M.Clamp(even, -1, 1) * 25 + gang * 14;
        }
    }
}
