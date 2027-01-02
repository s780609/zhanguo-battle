using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core
{
    /// <summary>指揮一邊的軍隊，大約每秒被叫一次。</summary>
    public interface ICommander { void Step(); }

    /// <summary>打法：固守、正面壓上、側翼包抄、弓弩消耗、騎兵突襲。</summary>
    public enum Style { Hold, Press, Flank, Shoot, Raid }

    /// <summary>難度只影響反應快慢、會不會看錯、用不用得上高明的手段；兵力、數值和視野都和玩家一樣。</summary>
    public enum Skill { Easy, Normal, Hard }

    /// <summary>
    /// 敵將。開戰前看兩軍兵種和地形挑一種打法；先整隊推進或守在高處，接近後每隊自己挑划算的對手，
    /// 弩兵躲在陣後，預備隊補缺口，車騎繞開槍矛去打側背，快潰散的隊伍先拉下來。
    /// </summary>
    public sealed class Commander : ICommander
    {
        private enum Role { Line, Shot, Wing, Kite, Reserve, Lead }

        private sealed class Post
        {
            public Role Role;
            public double X, Next, Rest;
            public Unit Target;
            public Goal? Via;
            public int Pulled;
        }

        private readonly Battle w;
        private readonly int side;
        private readonly Skill skill;
        private readonly double f, face;
        private readonly Dictionary<Unit, Post> posts = new Dictionary<Unit, Post>();
        private List<Unit> mine = new List<Unit>(), foes = new List<Unit>();
        private double hold, patience;
        private double? go;

        public Style Style { get; private set; }

        public Commander(Battle battle, int side, Skill skill, Style? style = null)
        {
            w = battle; this.side = side; this.skill = skill; given = style;
            f = side == 1 ? 1 : -1; face = side == 1 ? Math.PI / 2 : -Math.PI / 2;
        }

        private readonly Style? given;
        /// <summary>平庸的不會留預備、繞後、撤下快垮的隊伍；只有名將會讓車騎反覆衝、讓弩兵邊打邊退。</summary>
        private bool Smart => skill != Skill.Easy;
        private bool Sharp => skill == Skill.Hard;

        /// <summary>往敵方走了多遠，越大越靠近敵人。</summary>
        private double Fwd(Unit u) => u.Cz * f;

        public void Step()
        {
            mine = new List<Unit>(); foes = new List<Unit>();
            foreach (Unit u in w.Units)
            {
                if (!u.Live) continue;
                if (u.Side != side) foes.Add(u); else if (u.Cmd) mine.Add(u);
            }
            if (mine.Count == 0 || foes.Count == 0) return;
            if (posts.Count == 0) Plan();
            foreach (Unit u in mine)
                if (!posts.ContainsKey(u)) { posts[u] = new Post { X = u.Cx, Role = RoleOf(u) }; go ??= w.T; }      // 援軍到了，不必再等
            if (go == null) { FormUp(); if (go == null) return; }
            foreach (Unit u in mine)
            {
                Post p = At(u);
                if (w.T < p.Next) continue;
                p.Next = w.T + (skill == Skill.Easy ? 4 : skill == Skill.Normal ? 2.5 : .9) * (.8 + w.Roll() * .4);
                Think(u, p);
            }
        }

        private static Role RoleOf(Unit u) => u.General != null ? Role.Lead : u.T.Archer ? (u.T.Cav ? Role.Kite : Role.Shot) : u.T.Cav ? Role.Wing : Role.Line;

        private Post At(Unit u)
        {
            if (!posts.TryGetValue(u, out Post p)) posts[u] = p = new Post { Role = Role.Line, X = u.Cx };
            return p;
        }

        /* ---- 開戰前 ---- */

        private void Plan()
        {
            double Cost(IEnumerable<Unit> l) => l.Sum(u => Units.Cost[u.Type].Hire * u.Men.Count / (double)Army.UnitSize(u.Type));
            double my = Cost(mine), his = Cost(foes);
            double shot = Cost(mine.Where(u => u.T.Archer)) / my, hisShot = Cost(foes.Where(u => u.T.Archer)) / his;
            double cav = Cost(mine.Where(u => u.T.Cav && u.General == null)) / my, pole = Cost(foes.Where(u => u.T.Arm == Arm.Pole)) / his;
            List<Unit> feet = mine.Where(u => !u.T.Cav && !u.T.Archer).OrderBy(u => u.Cx).ToList();
            double melee = Cost(feet) / my, hisMelee = Cost(foes.Where(u => !u.T.Cav && !u.T.Archer)) / his;
            bool pass = w.Map.Id == "pass", river = w.Map.HasRiver;

            // 每種打法給分，加一點隨興，同樣的局面也不會每次都一樣
            var s = new Dictionary<Style, double>
            {
                [Style.Press] = 1 + (melee - hisMelee) * 2 + (hisShot - shot) * 3,
                [Style.Hold] = .9 + (shot - hisShot) * 2.5 + (river ? .7 : 0) + (pass ? .3 : 0) + (hisMelee - melee),
                [Style.Shoot] = .3 + (shot - hisShot) * 5 + (shot > .2 ? .3 : -2),
                [Style.Flank] = .7 + (feet.Count - 4) * .2 + cav - (pass ? 2 : 0) - (river ? .4 : 0),
                [Style.Raid] = -1 + cav * 5 + hisShot * 1.2 - pole * 1.2 - (pass ? 1.2 : 0) - (river ? .4 : 0),
            };
            Style = given ?? s.OrderByDescending(e => e.Value + w.Roll() * (skill == Skill.Easy ? 3 : .9)).First().Key;
            patience = Style == Style.Shoot ? 110 + w.Roll() * 30 : 70 + w.Roll() * 40;
            Relief help = w.Coming.Where(r => r.Side == side).OrderBy(r => r.At).FirstOrDefault();
            if (Smart && help != null && given == null)
            {
                // 還有一支軍隊要來：先守著，等人到了一起打
                Style = Style.Hold;
                patience = Math.Max(patience, help.At + 15);
            }

            foreach (Unit u in mine)
                posts[u] = new Post { X = u.Cx, Role = RoleOf(u) };
            if (Smart && feet.Count >= (Style == Style.Hold ? 4 : 5))
            {
                // 留一隊預備：離中央最近、最耐打的
                Unit r = feet.OrderBy(u => Math.Abs(u.Cx) - u.T.Hp * (1 + u.T.Armor) * .1).First();
                posts[r].Role = Role.Reserve;
                feet.Remove(r);
            }
            if (Smart && foes.Any(u => u.T.Cav && u.General == null))
            {
                // 對面有車騎，兩端放槍矛
                foreach (int end in new[] { 0, feet.Count - 1 })
                {
                    if (feet.Count < 3 || feet[end].T.Arm == Arm.Pole) continue;
                    int k = Enumerable.Range(1, feet.Count - 2).Where(i => feet[i].T.Arm == Arm.Pole).DefaultIfEmpty(-1).OrderBy(i => Math.Abs(i - end)).First();
                    if (k > 0) (feet[k], feet[end]) = (feet[end], feet[k]);
                }
            }
            double wide = feet.Sum(u => u.Files * u.T.Gap + 3) - 3, x = -wide / 2;
            foreach (Unit u in feet) { double own = u.Files * u.T.Gap; posts[u].X = x + own / 2; x += own + 3; }
            List<Unit> shots = mine.Where(u => posts[u].Role == Role.Shot).OrderBy(u => u.Cx).ToList();
            x = -(shots.Sum(u => u.Files * u.T.Gap + 4) - 4) / 2;
            foreach (Unit u in shots) { double own = u.Files * u.T.Gap; posts[u].X = x + own / 2; x += own + 4; }

            // 守的位置：前後三十公尺裡最高的一線；有河就守在河後
            double start = feet.Count > 0 ? feet.Average(Fwd) : mine.Average(Fwd), best = -1e9;
            for (double p = start - 5; p <= start + (Smart ? 44 : 28); p += 3)
            {
                double z = p * f, h = 0;
                foreach (Unit u in feet) h += w.Map.Height(posts[u].X, z) - w.Map.Height(posts[u].X, z + f * 14) * .6;
                h = feet.Count > 0 ? h / feet.Count : 0;
                if (river) h -= Math.Abs(p + 24) * .1;
                h -= Math.Max(0, p - start - 28) * .06;      // 高地遠一點也值得去搶，但別離自己人太遠
                if (h > best) { best = h; hold = p; }
            }
        }

        /* ---- 接戰前：整隊 ---- */

        private void FormUp()
        {
            List<Unit> line = mine.Where(u => At(u).Role == Role.Line).ToList();
            if (line.Count == 0) line = mine.Where(u => !u.T.Cav).ToList();
            if (line.Count == 0) { go = w.T; return; }
            double near = 1e9;
            foreach (Unit u in mine) if (!u.T.Archer) foreach (Unit v in foes) near = Math.Min(near, u.Dist(v));
            bool wait = Style == Style.Hold || Style == Style.Shoot;
            if (wait && w.T > 25)
            {
                // 對射吃虧、箭射完了、或等太久，就改成壓上去
                double lost = w.Kills[1 - side] / (double)w.Total[side], took = w.Kills[side] / (double)w.Total[1 - side];
                bool dry = !mine.Any(u => u.T.Archer && u.Ammo > 0);
                if (w.T > patience && took < lost + .03 || lost > .03 && lost > took * 1.4 || dry) { Style = Style.Press; wait = false; }
            }
            if (near < (wait ? 34 : 42) || mine.Any(u => u.Busy > 3)) { go = w.T; return; }

            double back = line.Min(Fwd), to = wait ? hold : back + 16;
            foreach (Unit u in mine)
            {
                Post p = At(u);
                if (Smart && w.Habits(u) && u.Habit || w.T < p.Next) continue;
                p.Next = w.T + 2;
                double q = p.Role == Role.Line ? to : p.Role == Role.Shot ? to - 15 : p.Role == Role.Reserve ? to - 27 : p.Role == Role.Lead ? to - 38 : to - 4, x = p.X;
                if (p.Role == Role.Kite) { Shoot(u, p); continue; }
                if (p.Role == Role.Wing && (Style == Style.Raid || Style == Style.Flank && Smart))
                {
                    // 車騎先拉到外側往前，等步兵接近再一起動手
                    x = (p.X < 0 ? -1 : 1) * Math.Max(Math.Abs(p.X), 88);
                    q = to + (Style == Style.Raid ? 14 : 4);
                }
                double z = q * f;
                if (Smart && p.Role == Role.Shot) (x, z) = Battle.Perch(w.Map, x, z);
                if (M.Hyp(u.Cx - x, u.Cz - z) > 2.5) w.OrderMove(u, x, z, face);
            }
        }

        /* ---- 接戰後：各隊想下一步 ---- */

        private void Think(Unit u, Post p)
        {
            if (u.Break > 0 || u.Prey != null) return;      // 輪衝時正拉開，等一下會自己回頭
            if (Smart && w.Habits(u) && u.Habit) return;      // 正架著戟等馬
            if (p.Rest > w.T)
            {
                if (u.Busy < 3) return;
                p.Rest = 0;      // 休息時又被纏上，只好打
            }
            if (p.Target != null && !p.Target.Live) { p.Target = null; p.Via = null; }
            double since = w.T - go.Value;
            switch (p.Role)
            {
                case Role.Shot:
                case Role.Kite:
                    if (u.Ammo > 0) { Shoot(u, p); return; }
                    u.Evade = false;      // 箭射完就上去打，不躲了
                    if (p.Role == Role.Shot && since < 60 && u.Busy < 3) return;      // 箭射完先待在後面，晚一點再上去補刀
                    break;
                case Role.Reserve:
                    if (Smart && u.Busy < 4)
                    {
                        // 預備隊先顧弩兵：對方的車騎摸過來就迎上去
                        Unit raid = foes.Where(v => v.T.Cav && !v.T.Archer && mine.Any(a => a.T.Archer && a.Dist(v) < 48) && v.Dist(u) < 80).OrderBy(v => v.Dist(u)).FirstOrDefault();
                        if (raid != null) { if (u.Foe != raid) { p.Target = raid; w.OrderAttack(u, raid); } return; }
                    }
                    if (since > (foes.Any(v => v.T.Cav && v.General == null) ? 90 : 45) || mine.Any(v => v != u && !v.T.Archer && (v.Morale < 50 || v.Busy > 5 && foes.Count(e => e.Foe == v || e.Front == v) > 1)) || u.Busy > 2 || Threat(u, 16) != null) p.Role = Role.Line;
                    else return;
                    break;
                case Role.Lead:
                    if (Smart && u.Busy < 4 && Guard(u, p)) return;
                    if (u.Busy < 3 && since < (Smart ? 80 : 25) && Threat(u, 24) == null) { Follow(u); return; }
                    break;
            }
            if (Smart && Tired(u, p)) return;
            if (Smart) Rage(u);
            if (u.Busy > 2 && (u.Locked || !u.T.Cav)) return;      // 打到一半不換人
            Fight(u, p);
        }

        /// <summary>主將護著弩兵：有車騎或步兵摸到弩兵旁邊，就去趕走。</summary>
        private bool Guard(Unit u, Post p)
        {
            Unit best = null;
            double bd = 60;
            foreach (Unit a in mine)
            {
                if (!a.T.Archer) continue;
                foreach (Unit v in foes) if (!v.T.Archer && v.Dist(a) < 32 && v.Dist(u) < bd && !(v.Locked && v.Front != null && !v.Front.T.Archer)) { bd = v.Dist(u); best = v; }
            }
            if (best == null) return false;
            if (u.Foe != best) { p.Target = best; p.Via = null; w.OrderAttack(u, best, true); }
            return true;
        }

        /// <summary>主將跟在步兵後面。</summary>
        private void Follow(Unit u)
        {
            List<Unit> line = mine.Where(v => v.Army == u.Army && !v.T.Cav && !v.T.Archer).ToList();
            if (line.Count == 0) return;
            if (u.Army > 0)
            {
                // 援軍可能從側面、背後來：跟在自己那一支的後面，也就是離敵人遠的那一側
                double lx = line.Average(v => v.Cx), lz = line.Average(v => v.Cz), dx = lx - foes.Average(v => v.Cx), dz = lz - foes.Average(v => v.Cz), far = Math.Max(1, M.Hyp(dx, dz));
                lx += dx / far * 34; lz += dz / far * 34;
                if (M.Hyp(u.Cx - lx, u.Cz - lz) > 8) w.OrderMove(u, lx, lz, M.Atan2(-dz, -dx));
                return;
            }
            double x = line.Average(v => v.Cx), q = line.Average(Fwd) - 34;
            if (M.Hyp(u.Cx - x, u.Cz - q * f) > 8) w.OrderMove(u, x, q * f, face);
        }

        private Unit Threat(Unit u, double r)
        {
            Unit best = null;
            foreach (Unit v in foes) if (!v.T.Archer && u.Dist(v) < r && (v.Busy < 4 || v.Front == u)) { r = u.Dist(v); best = v; }
            return best;
        }

        /// <summary>快潰散、而且旁邊有人頂著的，拉下來喘口氣。</summary>
        private bool Tired(Unit u, Post p)
        {
            if (u.General == null && (u.Morale > 30 || u.Stress < 12) || u.General != null && u.Morale > 45 || p.Pulled > 1 || u.Busy < 3) return false;
            if (!mine.Any(v => v != u && v.Busy > 4 && v.Dist(u) < 35)) return false;
            p.Pulled++; p.Rest = w.T + 16; p.Target = null; p.Via = null;
            w.OrderMove(u, u.Cx, u.Cz - f * 36, face, 0, false, true);
            return true;
        }

        /// <summary>奮擊留到打得贏、打側背、或對方快垮的時候才用，不在一開始就把力氣用光。</summary>
        private void Rage(Unit u)
        {
            Unit v = u.Front;
            if (u.T.Knack != Knack.Fury || u.Form || v == null || u.Busy < 5 || u.Tired > .35) return;
            if (v.Morale < 60 || v.Locked && v.Front != u || Even(u, v) > .1) w.Form(u, true);
        }

        /// <summary>車騎打步兵就輪衝，不留在人堆裡磨；弓弩兵沒有還手的力氣，衝進去就不必再出來。</summary>
        private void Attack(Unit u, Unit v, bool run)
        {
            if (Sharp && u.T.Knack == Knack.Wheel && u.General == null) w.Form(u, !v.T.Archer && !v.T.Cav);
            w.OrderAttack(u, v, run);
        }

        /// <summary>一對一誰划算：正的是我方佔便宜（自然對數）。</summary>
        internal static double Even(Unit u, Unit v)
        {
            double Hit(UnitType a, UnitType d) => M.Clamp(35 + a.Atk - d.Def, 8, 92) * a.Dmg * (1 - d.Armor) * Counter.Edge(a, d) * (a.Sweep > 0 ? 1.6 : 1) / d.Hp;
            return Math.Log(Hit(u.T, v.T) * u.Men.Count / (Hit(v.T, u.T) * v.Men.Count)) * .6;
        }

        private double Worth(Unit u, Post p, Unit v, out bool behind)
        {
            double d = u.Dist(v), way = M.Atan2(u.Cz - v.Cz, u.Cx - v.Cx), off = Math.Abs(M.AngDiff(way - v.A));
            bool cav = u.T.Cav, held = v.Locked && v.Front != u;      // 對方正和別人頂住，側背空著
            behind = held || cav && v.T.Archer;
            double s = Even(u, v) - d / u.T.Speed / (cav ? 14 : 9);
            if (held) s += cav ? 1.6 : .9;
            if (cav && v.T.Arm == Arm.Pole && !held) s -= off < 1.3 ? 2.5 : .8;
            if (v.Form && v.T.Knack == Knack.Brace) s += cav ? (off < 1.3 ? -2 : .5) : off > 1.3 ? .5 : 0;      // 架著戟的轉不了身
            if (cav && v.T.Archer) s += 1.3; else if (v.T.Archer) s += .3;
            if (cav && !u.T.Archer) s -= 1.5 * w.Map.Wood(v.Cx, v.Cz);
            if (v.Morale < 45) s += .3;
            s += M.Clamp(w.Lift(u, v), -8, 8) * (cav ? .1 : .08);      // 不往山上硬攻
            int crowd = 0;
            foreach (Unit o in mine) if (o != u && At(o).Target == v) crowd++;
            s -= crowd * (held ? .5 : .8);
            foreach (Unit e in mine) if (e.T.Archer && e != u && v.Dist(e) < 40 && !v.T.Archer && !held) { s += .5; break; }      // 衝著弩兵來的先攔下
            // 路上會先撞到別隊
            double dx = v.Cx - u.Cx, dz = v.Cz - u.Cz, l = Math.Max(1, dx * dx + dz * dz);
            foreach (Unit e in foes)
            {
                if (e == v) continue;
                double k = M.Clamp(((e.Cx - u.Cx) * dx + (e.Cz - u.Cz) * dz) / l, 0, 1);
                if (k > .05 && k < .9 && M.Hyp(u.Cx + dx * k - e.Cx, u.Cz + dz * k - e.Cz) < 13) s -= cav ? e.T.Arm == Arm.Pole ? 1.6 : .7 : .6;
            }
            if (w.Full(u, v)) s -= 1.2; else if (v == p.Target) s += .5;      // 前面被自己人佔滿了，有別的好打就換
            return s;
        }

        private void Fight(Unit u, Post p)
        {
            if (p.Via != null && p.Target != null && u.Goal != null)
            {
                // 正在繞路：對手轉過來了，或已經繞到位，就動手
                double off = Math.Abs(M.AngDiff(M.Atan2(u.Cz - p.Target.Cz, u.Cx - p.Target.Cx) - p.Target.A));
                if (off < 1.9 && M.Hyp(u.Cx - p.Via.Value.X, u.Cz - p.Via.Value.Z) > 9 && p.Target.Dist(u) > 14) return;
                p.Via = null;
                Attack(u, p.Target, u.T.Cav);
                return;
            }
            Unit best = null;
            double bs = -1e9, noise = skill == Skill.Easy ? 2.2 : skill == Skill.Normal ? 1.4 : 0;
            bool round = false;
            foreach (Unit v in foes)
            {
                double s = Worth(u, p, v, out bool behind) + (noise > 0 ? (w.Roll() - .5) * noise : 0);
                if (s > bs) { bs = s; best = v; round = behind; }
            }
            if (best == null) return;
            if (u.T.Cav && Smart && bs < -1.9 && Threat(u, 30) == null && w.T - go.Value < 90)
            {
                // 沒有好打的，先不送死
                if (u.Foe != null) w.OrderHold(u);
                p.Target = null;
                return;
            }
            if (best == u.Foe) return;
            p.Target = best;
            if (round && Smart && u.T.Cav && Round(u, best, out Goal via)) { p.Via = via; w.OrderMove(u, via.X, via.Z, null, 0, false, u.T.Cav); return; }
            p.Via = null;
            Attack(u, best, u.T.Cav && u.Dist(best) < 75);
        }

        /// <summary>繞到對手側後方的集合點。已經在側面，或路上不通，就直接打。</summary>
        private bool Round(Unit u, Unit v, out Goal via)
        {
            via = default;
            double off = M.AngDiff(M.Atan2(u.Cz - v.Cz, u.Cx - v.Cx) - v.A);
            if (Math.Abs(off) > 1.5 || u.Dist(v) < 18) return false;
            double a = v.A + (off < 0 ? -1 : 1) * 1.95, r = v.Files * v.T.Gap / 2 + (u.T.Cav ? 24 : 13);
            double x = v.Cx + M.Cos(a) * r, z = v.Cz + M.Sin(a) * r;
            Bounds2 b = w.Sc.Bounds;
            if (b.Outside(x, z) > -6 || u.T.Cav && w.Map.Wood(x, z) > .5 || w.Map.Deep(x, z) > .3) return false;
            foreach (Unit e in foes) if (e != v && M.Hyp(e.Cx - x, e.Cz - z) < 15) return false;
            via = new Goal(x, z);
            return true;
        }

        /// <summary>弓弩：敵人逼近就退到自己人後面，不然挑射程內最不耐射的打，射不到就跟在陣線後面。</summary>
        private void Shoot(Unit u, Post p)
        {
            Unit t = Threat(u, p.Role == Role.Kite ? 18 : 26);
            if (t != null && u.Busy < 3 && Sharp && p.Role == Role.Shot && !t.T.Cav && w.T > p.Rest && p.Pulled < 3)
            {
                Unit wall = mine.Where(v => !v.T.Archer && v.Busy < 4).OrderBy(v => v.Dist(u)).FirstOrDefault();
                if (wall != null && wall.Dist(u) < 60)
                {
                    p.Pulled++; p.Rest = w.T + 9; p.Target = null;
                    double a = M.Atan2(u.Cz - t.Cz, u.Cx - t.Cx);
                    w.OrderMove(u, u.Cx + M.Cos(a) * 28, u.Cz + M.Sin(a) * 28, M.Atan2(t.Cz - u.Cz, t.Cx - u.Cx), 0, false, true);
                    return;
                }
            }
            if (u.Busy > 2) return;
            Unit best = null;
            double bs = -1e9;
            foreach (Unit v in foes)
            {
                double d = u.Dist(v);
                double far = w.Reach(u, v);
                if (d > far * .98) continue;
                double off = Math.Abs(M.AngDiff(M.Atan2(u.Cz - v.Cz, u.Cx - v.Cx) - v.A));
                double s = (1 - v.T.Armor * .5) * (off < 1.1 ? 1 - v.T.Block : 1) * 85 / v.T.Hp * (v.T.Big ? 1.5 : 1);
                if (v.T.Cav) s += .2;
                s -= d / far * .35 + w.Map.Wood(v.Cx, v.Cz) * .4;
                if (skill == Skill.Easy) s += w.Roll();
                if (v == p.Target) s += .15;
                if (s > bs) { bs = s; best = v; }
            }
            if (best != null) { if (best != u.Foe) { p.Target = best; w.OrderAttack(u, best); } return; }
            p.Target = null;
            if (p.Role == Role.Kite || go != null && !mine.Any(v => !v.T.Archer && !v.T.Cav))
            {
                Unit v = w.NearestFoe(u);
                if (v != null && u.Foe != v) w.OrderAttack(u, v);
                return;
            }
            List<Unit> line = mine.Where(v => !v.T.Cav && !v.T.Archer).ToList();
            double q = line.Max(Fwd) - 14;
            if (q <= Fwd(u) + 4) return;
            (double px, double pz) = Smart ? Battle.Perch(w.Map, p.X, q * f) : (p.X, q * f);
            w.OrderMove(u, px, pz, face);
        }
    }
}
