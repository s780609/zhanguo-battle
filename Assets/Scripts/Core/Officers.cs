using System;
using System.Collections.Generic;

namespace Zhanguo.Core
{
    /// <summary>部隊長的打算：迎敵、支援友軍、回原位、架戟等車騎、戒備。</summary>
    public enum Aim { None, Meet, Help, Return, Brace, Watch }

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
                if (u.Side != side || !u.Live || u.Hidden || u.March || u.Auto || u.Ai || u.Wait > 0 || u.Inside || u.Calm && u.Goal != null) continue;
                if (!posts.TryGetValue(u, out Post p)) posts[u] = p = new Post();
                if (u.Breach && u.Busy < 3) { p.Set = false; continue; }      // 正在撞門：別管牆頭上的人，一轉身衝車就歪了
                Think(u, p);
            }
        }

        private void Think(Unit u, Post p)
        {
            if (p.Told != u.Told) { p.Told = u.Told; p.Set = false; }
            bool idle = u.Goal == null && u.Foe == null;
            if (idle || !u.Own) u.Aim = Aim.None;
            if (!idle && !u.Own) { p.Set = false; p.Rest = w.T + Pace.Settle; return; }      // 玩家的命令還沒做完
            if (idle) u.Own = false;
            if (!p.Set) { p.Set = true; p.X = u.Cx; p.Z = u.Cz; p.A = u.A; p.Quiet = w.T; }
            if (u.Break > 0 || u.Prey != null) return;      // 輪衝時正拉開，等一下會自己回頭
            if (w.Habits(u) && u.Habit) { p.Quiet = w.T; u.Aim = Aim.Brace; return; }
            bool shoots = u.T.Archer && (u.Ammo > 0 || u.Evade);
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
                    if (v.Side == side || !v.Live || v.Hidden || !w.Beside(u, v)) continue;      // 要爬牆、過門的，等玩家下令
                    double s = Score(u, p, v);
                    if (w.Full(u, v)) s += 30;      // 前面被自己人佔滿了，有別的好打就換
                    else if (v == u.Foe) s -= 15;      // 已經選了就別三心二意
                    if (s < low) { low = s; best = v; }
                }
                if (low >= 1e6) best = null;
            }
            if (best != null)
            {
                p.Quiet = w.T;
                if (best != u.Foe) Engage(u, best, u.T.Cav && u.Dist(best) < 75);
                u.Aim = best.Front != null && best.Front != u ? Aim.Help : Aim.Meet;
                return;
            }
            Unit near = w.NearestFoe(u);
            bool threat = near != null && u.Dist(near) < Pace.Alert;
            if (threat) p.Quiet = w.T;
            bool away = M.Hyp(p.X - u.Cx, p.Z - u.Cz) > 6;
            if (u.Foe != null || idle && away && !u.Stand && w.T - p.Quiet > 4)
            {
                // 追得太遠，或附近沒事了：回到玩家放的位置
                var to = new[] { new Goal(p.X, p.Z, p.A) };
                Orders.MakeRoom(w, new List<Unit> { u }, to, p.A, false);
                p.X = to[0].X; p.Z = to[0].Z;
                w.OrderMove(u, p.X, p.Z, p.A);
                u.Own = true; u.Aim = Aim.Return;
                return;
            }
            if (idle && threat && !shoots && u.General == null) u.Aim = near.T.Cav && u.T.Arm == Arm.Pole && !u.T.Cav ? Aim.Brace : Aim.Watch;
            if (idle && threat && !shoots) w.Face(u, M.Atan2(near.Cz - u.Cz, near.Cx - u.Cx));      // 弓弩瞄準時自己會轉
        }

        /// <summary>部隊長現在在做什麼：短的放在部隊卡上，長的放在說明裡。照平常的樣子做就是 null。</summary>
        public static (string Short, string Long)? Say(Unit u)
        {
            if (!u.Live || u.Hidden) return null;
            if (u.Pinch > 3) return ("被夾", "被夾擊，士氣一直掉。派人解圍，或把他們撤出來。");
            if (u.Busy > 2 || u.Break > 0) return null;
            if (u.Kiting && u.Goal != null) return ("避敵", "敵人靠近，先退開，退開了再射。");
            if (u.Prey != null && u.Goal != null) return ("拉開", "衝完一輪先拉開，跑遠了再回頭衝。");
            if (u.Habit && u.Form && u.T.Knack == Knack.Wall) return ("結盾", "站著挨箭，先結起盾牆，沒箭了就收。");
            if (u.Round != 0) return u.Round > 0 ? ("繞左", "正面有自己人了，從左邊繞過去打側面。") : ("繞右", "正面有自己人了，從右邊繞過去打側面。");
            if (u.Queued) return ("待命", "前面有自己人在打，在後面待命，有空位就補上。");
            switch (u.Aim)
            {
                case Aim.Help: return ("支援", "去支援正在打的友軍。");
                case Aim.Meet: return ("迎敵", "敵人靠近，自己迎上去。");
                case Aim.Return: return ("歸位", "附近沒事了，回到原本的位置。");
                case Aim.Brace: return ("架戟", "站穩架好長兵器，等車騎撞上來。");
                case Aim.Watch: return ("戒備", "看著附近的敵人，等他們過來或等到有把握再打。");
                default: return null;
            }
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
