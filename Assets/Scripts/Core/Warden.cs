using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core
{
    /// <summary>
    /// 守城的將領。看雲梯往哪裡來，就把最近的步兵調過去；弓弩先射推車的。門快破時預備隊在門後圍成半圈，
    /// 牆頭頂不住了派一隊上去補；有人衝到旗臺就先回去趕。攻方只剩殘部，才開門追出去。
    /// </summary>
    public sealed class Warden : ICommander
    {
        private sealed class Post { public double X, Z, Next; public bool Up; }

        private readonly Battle w;
        private readonly Fort f;
        private readonly int side;
        private readonly Skill skill;
        private readonly Dictionary<Unit, Post> posts = new Dictionary<Unit, Post>();
        private Dictionary<Unit, double> covers = new Dictionary<Unit, double>();      // 誰去守哪一架梯子
        private List<Unit> mine = new List<Unit>(), foes = new List<Unit>();

        /// <summary>只管、只看這些隊伍（一張天下裡，別處的部隊不關這座城的事）。沒給就是全部。</summary>
        public Func<Unit, bool> Among;

        public Warden(Battle battle, int side, Skill skill) { w = battle; f = battle.Fort; this.side = side; this.skill = skill; }

        private bool Smart => skill != Skill.Easy;

        public void Step()
        {
            mine = new List<Unit>(); foes = new List<Unit>();
            foreach (Unit u in w.Units)
            {
                if (!u.Live || Among != null && !Among(u)) continue;
                if (u.Side != side) foes.Add(u); else if (u.Cmd) mine.Add(u);
            }
            if (mine.Count == 0 || foes.Count == 0) return;
            Cover();
            bool chase = Strength(foes) * 2.6 < Strength(mine);
            foreach (Unit u in mine)
            {
                if (!posts.TryGetValue(u, out Post p)) posts[u] = p = new Post { X = u.Cx, Z = u.Cz, Up = u.Up };
                if (w.T < p.Next) continue;
                p.Next = w.T + (skill == Skill.Easy ? 4 : skill == Skill.Normal ? 2.2 : 1) * (.8 + w.Roll() * .4);
                Think(u, p, chase);
            }
        }

        private static double Strength(List<Unit> l) => l.Sum(u => Units.Cost[u.Type].Hire * u.Men.Count / (double)Army.UnitSize(u.Type));

        /* ---- 牆頭 ---- */

        /// <summary>每一架快靠上來的雲梯派一隊近戰步兵去守。照左右的順序配，走的路最短，也不會在牆上互相穿來穿去；人不夠就先顧近的。</summary>
        private void Cover()
        {
            var at = new List<double>();
            foreach (Stair s in w.Ladders) if (foes.Any(v => v.Via == s || w.Place(v) == Ward.Out && !v.T.Cav && !v.T.Archer && f.O(v.Cz) < 100)) at.Add(s.X);
            foreach (Engine e in w.Engines) if (!e.Ram && e.Stair == null && e.Crew != null && e.Crew.Live && f.O(e.Z) < (Smart ? 90 : 30)) at.Add(f.Hook(Headed(e)));
            at.Sort();
            List<Unit> on = mine.Where(u => u.Up && Foot(u)).ToList(), below = mine.Where(u => !u.Up && Foot(u) && w.Place(u) == Ward.In && u.Busy < 3).ToList();
            if (Ram) below = below.OrderBy(u => Math.Abs(u.Cx - f.Gate)).Skip(1).ToList();      // 門正要被撞，門後至少留一隊
            on.AddRange(below);
            on = on.OrderBy(u => u.Cx).ToList();
            int n = on.Count, k = at.Count;
            var best = new double[n + 1, k + 1];
            for (int j = 1; j <= k; j++) best[0, j] = j * Alone;
            double Way(int i, int j)
            {
                Unit u = on[i - 1];
                double d = Math.Abs(u.Cx - at[j - 1]);
                bool had = covers.TryGetValue(u, out double x) && Math.Abs(x - at[j - 1]) < 12;
                return d + (u.Up ? 0 : 60) - (had ? 15 : 0) + (u.Busy > 2 && d > 14 ? 90 : 0);
            }
            for (int i = 1; i <= n; i++)
                for (int j = 0; j <= k; j++)
                {
                    best[i, j] = best[i - 1, j];
                    if (j > 0) best[i, j] = Math.Min(best[i, j], Math.Min(best[i, j - 1] + Alone, best[i - 1, j - 1] + Way(i, j)));
                }
            var now = new Dictionary<Unit, double>();
            for (int i = n, j = k; i > 0 && j > 0;)
            {
                if (best[i, j] == best[i - 1, j - 1] + Way(i, j)) { now[on[i - 1]] = at[j - 1]; i--; j--; }
                else if (best[i, j] == best[i - 1, j]) i--;
                else j--;
            }
            covers = now;
        }

        /// <summary>一架梯子沒有人守，等於多走這麼多公尺。</summary>
        private const double Alone = 220;

        /// <summary>近戰的步兵；箭射完的弓弩也算。</summary>
        private static bool Foot(Unit u) => !u.T.Cav && u.General == null && !(u.T.Archer && u.Ammo > 0);

        private bool Ram => !w.Gate.Free && w.Engines.Any(e => e.Ram && e.Crew != null && e.Crew.Live);

        /// <summary>照現在推的方向，這架車會靠到牆的哪裡。</summary>
        private double Headed(Engine e) => e.X + M.Clamp(M.Cos(e.A) / Math.Max(.2, Math.Abs(M.Sin(e.A))), -1.2, 1.2) * Math.Max(0, f.O(e.Z) - f.CartAt);

        /// <summary>調這一隊上牆以後，門後還有人。</summary>
        private bool Keep(Unit u) => !Ram || mine.Any(v => v != u && !v.Up && Foot(v) && w.Place(v) == Ward.In);

        /* ---- 各隊想下一步 ---- */

        private void Think(Unit u, Post p, bool chase)
        {
            if (u.Via != null) return;
            bool shoots = u.T.Archer && u.Ammo > 0;
            if (Flag(u)) return;
            if (u.Busy > 2 && !(shoots && u.Foe == null)) return;
            if (shoots && Shoot(u)) return;
            Ward at = w.Place(u);
            if (at == Ward.Out && u.Army > 0 && !shoots)
            {
                // 來解圍的援軍在城外：從背後打圍城的人，城外沒人了才進城
                Unit near = w.NearestFoe(u);
                if (near != null && w.Beside(u, near)) { if (u.Foe != near) w.OrderAttack(u, near, u.T.Cav); return; }
            }
            if (chase && !shoots && u.General == null)
            {
                Unit v = w.NearestFoe(u);
                if (v != null) { if (u.Foe != v) w.OrderAttack(u, v, u.T.Cav); return; }
            }
            if (at == Ward.Wall) { Wall(u, p); return; }
            // 城裡的：先打進來的敵人，再看門，再看牆頭
            Unit inside = Pick(u, Ward.In, u.General != null ? 45 : 110);
            if (inside != null) { if (u.Foe != inside) w.OrderAttack(u, inside, u.T.Cav); return; }
            if (u.T.Cav || u.General != null) { Return(u, p.X, p.Z); return; }
            if (covers.TryGetValue(u, out double x)) { Hold(u, x); return; }
            if (Smart && Relief(u)) return;
            if (Smart && !w.Gate.Free && w.Gate.Hp < w.Gate.Full * .6 && w.T - w.Gate.Struck < 20) Ring(u); else Return(u, p.X, p.Z);
        }

        private void Wall(Unit u, Post p)
        {
            bool told = covers.TryGetValue(u, out double x);
            Unit v = Pick(u, Ward.Wall, 55, told ? x : (double?)null);
            if (v != null) { if (u.Foe != v) w.OrderAttack(u, v); return; }
            if (told) Hold(u, x); else if (p.Up) Hold(u, p.X); else Return(u, p.X, p.Z);      // 從門後上來幫忙的，沒事了就回去
        }

        /// <summary>站到牆上的這個位置。遠就用跑的，但不跑到沒力氣。</summary>
        private void Hold(Unit u, double x)
        {
            bool there = u.Up && u.Goal == null && Math.Abs(u.X - x) < 3 || u.Goal != null && u.Foe == null && Math.Abs(u.Goal.Value.X - x) < 3 && f.At(u.Goal.Value.X, u.Goal.Value.Z) == Ward.Wall;
            if (u.Foe != null || !there) w.OrderMove(u, x, f.Z, null, 0, false, Math.Abs(u.Cx - x) > 12 && u.Tired < .4);
            else if (u.Run && u.Tired > .6) Orders.Run(u, false);
        }

        /// <summary>回到自己的位置。</summary>
        private void Return(Unit u, double x, double z)
        {
            if (u.Foe != null || u.Goal == null && M.Hyp(u.Cx - x, u.Cz - z) > 7) w.OrderMove(u, x, z, f.Facing);
        }

        /// <summary>牆頭哪裡站上來的敵人比我們多，就從最近的馬道上去。門正被撞的時候，門後至少留一隊。</summary>
        private bool Relief(Unit u)
        {
            if (!Keep(u)) return false;
            Unit best = null;
            double most = 8;
            foreach (Unit v in foes)
            {
                if (!v.Up) continue;
                double a = 0, d = 0;
                foreach (Man m in w.Men) if (m.Up && !m.U.Rout && Math.Abs(m.X - v.Cx) < 20) { if (m.U.Side == side) d++; else a++; }
                double need = a - d * 1.1 - Math.Abs(v.Cx - u.Cx) * .1;
                foreach (Unit o in mine) if (o != u && !o.Up && o.Foe == v) need -= o.Men.Count;
                if (need > most) { most = need; best = v; }
            }
            if (best == null) return false;
            if (u.Foe != best) w.OrderAttack(u, best, true);
            return true;
        }

        /// <summary>門快破了：預備隊在門洞裡面圍成半圈，等他們擠出來。</summary>
        private void Ring(Unit u)
        {
            List<Unit> all = mine.Where(v => w.Place(v) == Ward.In && !v.T.Cav && !v.T.Archer && v.General == null && !covers.ContainsKey(v)).OrderBy(v => v.Cx).ToList();
            int k = all.IndexOf(u), n = all.Count;
            double a = n < 2 ? 0 : (k - (n - 1) / 2.0) * .8, r = 17, x = f.Gate + Math.Sin(a) * r * 1.3, o = -(Fort.Block + Math.Cos(a) * r - 3);
            double z = f.ZOf(o), face = M.Atan2(f.ZOf(-Fort.Block) - z, f.Gate - x);
            if (u.Foe != null || M.Hyp((u.Goal?.X ?? u.Cx) - x, (u.Goal?.Z ?? u.Cz) - z) > 5) w.OrderMove(u, x, z, face, 0, false, true);
        }

        /// <summary>敵人到了旗臺附近，最近的兩隊放下手上的事先去趕。</summary>
        private bool Flag(Unit u)
        {
            if (w.Place(u) == Ward.Out) return false;
            Unit v = foes.Where(e => w.Place(e) == Ward.In && M.Hyp(e.Cx - f.FlagX, e.Cz - f.FlagZ) < 32).OrderBy(e => M.Hyp(e.Cx - f.FlagX, e.Cz - f.FlagZ)).FirstOrDefault();
            if (v == null) return false;
            int closer = mine.Count(o => o != u && !(o.T.Archer && o.Ammo > 0) && o.Via == null && o.Dist(v) + (o.Up ? 50 : 0) < u.Dist(v) + (u.Up ? 50 : 0));
            if (closer > (w.Hold > .4 ? 3 : 1) || u.T.Archer && u.Ammo > 0) return false;
            if (u.Busy > 2 && (w.Hold < .5 || u.Front != null && w.Place(u.Front) == Ward.In)) return true;
            if (u.Foe != v) w.OrderAttack(u, v, true);
            return true;
        }

        /// <summary>弓弩：先射推車的、爬梯的，再射近的。沒有人射得到就傳回 false。</summary>
        private bool Shoot(Unit u)
        {
            Unit best = null;
            double most = -1e9;
            foreach (Unit v in foes)
            {
                double d = u.Dist(v);
                if (d > u.T.Range * .98 || !w.Sees(u, v)) continue;
                double s = (1 - v.T.Armor * .5) * (1 - v.T.Block) * 85 / v.T.Hp * (v.T.Big ? 1.5 : 1) - d / u.T.Range * .5;
                if (v.Engine != null) s += v.Engine.Ram ? .6 : .45; else if (v.Via != null) s += .3;
                if (v == u.Foe) s += .15;
                if (skill == Skill.Easy) s += w.Roll();
                if (s > most) { most = s; best = v; }
            }
            if (best == null) { if (u.Foe != null) w.OrderHold(u); return true; }      // 在原地等他們走近
            if (best != u.Foe) w.OrderAttack(u, best);
            return true;
        }

        /// <summary>同一個地方的敵人裡挑一隊。x 是要守的位置：只打那附近的。</summary>
        private Unit Pick(Unit u, Ward at, double far, double? x = null)
        {
            Unit best = null;
            double most = -1e9;
            foreach (Unit v in foes)
            {
                double d = u.Dist(v);
                if (d > far || w.Place(v) != at || x != null && Math.Abs((v.Via?.X ?? v.Cx) - x.Value) > 16) continue;
                int crowd = 0;
                foreach (Unit o in mine) if (o != u && o.Foe == v) crowd++;
                double s = Commander.Even(u, v) * .7 - d / 20 - crowd * .5 + (v == u.Foe ? .5 : 0);
                if (s > most) { most = s; best = v; }
            }
            return best;
        }
    }
}
