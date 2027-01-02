using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core
{
    /// <summary>
    /// 攻城的將領。衝車去撞門，雲梯挑守軍少的一段一起架，弓弩先到牆前壓制；沒有車的步兵在射程外等，梯子空出來就接著上。
    /// 上了牆先打旁邊的守軍，清空了就下去開城門，再往旗臺；車騎和主將等門開了才進城。
    /// </summary>
    public sealed class Besieger : ICommander
    {
        private enum Role { Crew, Wave, Shot, Horse, Lead }

        private sealed class Post
        {
            public Role Role;
            public double X, Next;
            public Stair Via;
        }

        /// <summary>在這裡等，敵樓和牆上的弩都射不到；弓弩在這裡壓制牆頭。都是離牆多遠。</summary>
        public const double Safe = 90, Cover = 58;

        private readonly Battle w;
        private readonly Fort f;
        private readonly int side;
        private readonly Skill skill;
        private readonly Dictionary<Unit, Post> posts = new Dictionary<Unit, Post>();
        private List<Unit> mine = new List<Unit>(), foes = new List<Unit>();
        private double freed = -1, able;
        private int toll;

        /// <summary>只管、只看這些隊伍（一張天下裡，別處的部隊不關這座城的事）。沒給就是全部。</summary>
        public Func<Unit, bool> Among;
        /// <summary>攻不下來，該收兵了（一張天下用；別的戰場直接撤退）。</summary>
        public bool Quit;

        public Besieger(Battle battle, int side, Skill skill) { w = battle; f = battle.Fort; this.side = side; this.skill = skill; }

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
            if (posts.Count == 0) Plan();
            if (freed < 0 && w.Gate.Free) freed = w.T;
            // 能爬牆、撞門的都沒了，門還關著：再耗下去也進不去，收兵
            if (w.Gate.Free || mine.Any(u => !u.T.Cav && !(u.T.Archer && u.Ammo > 0) && u.Men.Count > 8 || w.Place(u) != Ward.Out)) able = w.T;
            int held = foes.Sum(u => u.Men.Count);
            bool shots = mine.Any(u => u.T.Archer && u.Ammo > 0 && u.Men.Count > 8);
            if (toll == 0 || shots && held <= toll - 8) { toll = held; able = w.T; }      // 弓弩還射得倒守軍，就再射一陣
            if (w.T - able > (shots ? 45 : 20) && !w.Awaits(side)) { if (w.Open) Quit = true; else w.Retreat(side); return; }
            foreach (Unit u in mine) if (!posts.ContainsKey(u)) posts[u] = new Post { Role = RoleOf(u), X = u.Cx };      // 援軍：先全部記下，輪到別隊想的時候會查到他們
            foreach (Unit u in mine)
            {
                Post p = posts[u];
                if (w.T < p.Next) continue;
                p.Next = w.T + (skill == Skill.Easy ? 4 : skill == Skill.Normal ? 2.2 : 1) * (.8 + w.Roll() * .4);
                Think(u, p);
            }
        }

        private static Role RoleOf(Unit u) => u.General != null ? Role.Lead : u.Engine != null ? Role.Crew : u.T.Archer && !u.T.Cav ? Role.Shot : u.T.Cav && !u.T.Archer ? Role.Horse : u.T.Archer ? Role.Shot : Role.Wave;

        /* ---- 開戰前 ---- */

        private void Plan()
        {
            foreach (Unit u in mine)
                posts[u] = new Post { X = u.Cx, Role = RoleOf(u) };
            List<Unit> crews = mine.Where(u => u.Engine != null && !u.Engine.Ram).OrderBy(u => u.Cx).ToList();
            if (crews.Count == 0) return;
            double mid = crews.Average(u => u.Cx);
            if (Smart)
            {
                // 雲梯並排架在同一段牆上，一隊寬一架，上去的人才能連成一氣；挑守軍最少的那一段
                double least = 1e9, from = crews.Average(u => u.Cx), wide = (crews.Count - 1) * Space;
                for (double c = f.Mid - Fort.Edge + 14 + wide / 2; c <= f.Mid + Fort.Edge - 14 - wide / 2; c += 4)
                {
                    double bad = Math.Abs(c - from) * .25 + w.Roll() * (skill == Skill.Hard ? 4 : 18);
                    for (int i = 0; i < crews.Count; i++) bad += Guards(c - wide / 2 + i * Space);
                    if (bad < least) { least = bad; mid = c; }
                }
            }
            for (int i = 0; i < crews.Count; i++) posts[crews[i]].X = f.Hook(Smart ? mid + (i - (crews.Count - 1) / 2.0) * Space : crews[i].Cx);
            // 弓弩站在雲梯那一段的前面；那裡沒有守軍，就往最近的守軍那邊靠，一到就射得到
            double near = foes.Where(v => v.Up).Select(v => v.Cx - mid).OrderBy(Math.Abs).FirstOrDefault();
            mid += Math.Sign(near) * M.Clamp(Math.Abs(near) - 25, 0, 45);
            List<Unit> shots = mine.Where(u => posts[u].Role == Role.Shot).OrderBy(u => u.Cx).ToList();
            double way = -(shots.Sum(u => u.Files * u.T.Gap + 5) - 5) / 2;
            foreach (Unit u in shots) { double own = u.Files * u.T.Gap; posts[u].X = M.Clamp(mid + way + own / 2, f.Mid - Fort.Edge + 12, f.Mid + Fort.Edge - 12); way += own + 5; }
        }

        private const double Space = 19;

        /// <summary>牆上這一帶有多少守軍。近戰的比弓弩難打。</summary>
        private double Guards(double x)
        {
            double n = 0;
            foreach (Unit v in foes)
                if (v.Up) foreach (Man m in v.Men) if (Math.Abs(m.X - x) < 13) n += v.T.Archer ? .5 : 1;
            return n;
        }

        /* ---- 各隊想下一步 ---- */

        private void Think(Unit u, Post p)
        {
            if (u.Via != null) return;      // 正在爬，爬完再說
            bool shoots = u.T.Archer && u.Ammo > 0;
            if (u.Busy > 2 && !(shoots && u.Foe == null)) return;
            Ward at = w.Place(u);
            if (at == Ward.Out && Meet(u)) return;
            if (shoots) { Shoot(u, p, at); return; }
            if (at != Ward.Out) { Inside(u, at); return; }
            switch (p.Role)
            {
                case Role.Horse: Ride(u, p, 8, Safe + 10); return;
                case Role.Lead: Ride(u, p, 25, Safe + 4); return;
            }
            if (u.T.Cav) { Ride(u, p, 12, Safe + 10); return; }
            if (w.Gate.Free) { Inside(u, at); return; }
            if (u.Engine != null)
            {
                if (u.Engine.Ram) { if (!u.Breach) w.OrderBreach(u); return; }
                if (!Going(u, Ward.Wall)) w.OrderMove(u, p.X, f.Z);
                return;
            }
            Wave(u, p);
        }

        private bool Going(Unit u, Ward to) => u.Foe == null && u.Goal != null && f.At(u.Goal.Value.X, u.Goal.Value.Z) == to;

        /// <summary>守軍開門衝出來，近的先去擋。</summary>
        private bool Meet(Unit u)
        {
            if (u.T.Archer && u.Ammo > 0) return false;
            Unit best = null;
            double least = u.Engine != null ? 26 : 50;
            foreach (Unit v in foes) if (w.Place(v) == Ward.Out && !v.Up && u.Dist(v) < least) { least = u.Dist(v); best = v; }
            if (best == null) return false;
            if (u.Foe != best) w.OrderAttack(u, best, u.T.Cav);
            return true;
        }

        /// <summary>沒有車的步兵：在射程外等，梯子架好、前一隊上去一半了就接著上。沒有梯子也沒有人在撞門，就去接手丟下的車或攻門。</summary>
        private void Wave(Unit u, Post p)
        {
            if (p.Via != null && !w.Ladders.Contains(p.Via)) p.Via = null;
            if (Going(u, Ward.Wall) || u.Breach) return;
            Stair best = null;
            double least = 1e9;
            foreach (Stair s in w.Ladders)
            {
                double wait = 0;
                foreach (Unit v in mine) if (v != u && v.Via == s) wait += v.Pool.Count; else if (v != u && v.Via == null && posts[v].Via == s && w.Place(v) == Ward.Out) wait += v.Men.Count;
                if (wait > 45) continue;      // 還有一大群人在排隊，先在射程外等
                double d = Math.Abs(s.X - u.Cx) + wait;
                if (d < least) { least = d; best = s; }
            }
            if (best != null) { p.Via = best; w.OrderMove(u, best.X, f.Z, null, 0, false, true); return; }
            bool carts = w.Engines.Any(e => e.Stair == null && e.Crew != null && e.Crew.Live);
            if (!carts && w.Ladders.Count == 0)
            {
                // 車都沒有人推了：有丟下的雲梯就去推，不然去攻門
                if (w.Engines.Any(e => !e.Ram && e.Crew == null && e.Stair == null)) w.OrderMove(u, p.X, f.Z); else w.OrderBreach(u);
                return;
            }
            if (w.Engines.Any(e => e.Ram && e.Crew == null) && !mine.Any(v => v != u && v.Breach)) { w.OrderBreach(u); return; }
            Wait(u, p.X, Safe);
        }

        private void Wait(Unit u, double x, double o)
        {
            if (u.Foe != null || u.Goal == null && M.Hyp(u.Cx - x, f.O(u.Cz) - o) > 7) w.OrderMove(u, x, f.ZOf(o), -f.Facing);
        }

        /// <summary>車騎和主將：門開了一陣子，步兵先進去了，才跟著進城。</summary>
        private void Ride(Unit u, Post p, double after, double o)
        {
            if (freed >= 0 && w.T > freed + after) Inside(u, w.Place(u)); else Wait(u, p.X, o);
        }

        /// <summary>弓弩：射得到的人裡面，先射守在梯子旁邊的和對射的弓弩；射不到就走到牆前，牆上沒人了就跟著上牆。</summary>
        private void Shoot(Unit u, Post p, Ward at)
        {
            // 先走到定位再開始射，免得對手一動就跟著走，永遠站不定
            if (at == Ward.Out && f.O(u.Cz) > Cover + 4 && !foes.Any(v => w.Place(v) == Ward.Out && u.Dist(v) < 60)) { if (!Going(u, Ward.Out)) w.OrderMove(u, p.X, f.ZOf(Cover), -f.Facing); return; }
            Unit best = null;
            double most = -1e9;
            foreach (Unit v in foes)
            {
                double d = u.Dist(v);
                if (d > u.T.Range * .84 || !w.Sees(u, v)) continue;
                double s = (1 - v.T.Armor * .5) * (1 - v.T.Block) * 85 / v.T.Hp * (v.Up && at != Ward.Wall ? 1 - Storm.Merlon : 1) - d / u.T.Range * .3;
                if (v.T.Archer) s += .2;
                if (v.Up && !v.T.Archer && Near(v.Cx)) s += .35;
                if (v == u.Foe) s += .15;
                if (skill == Skill.Easy) s += w.Roll();
                if (s > most) { most = s; best = v; }
            }
            if (best != null) { if (best != u.Foe) w.OrderAttack(u, best); return; }
            if (u.Foe != null && u.Foe.Live) return;
            Unit near = w.NearestFoe(u);
            if (near != null && (w.Sees(u, near) || w.Ladders.Count > 0 || w.Gate.Free)) w.OrderAttack(u, near);
        }

        /// <summary>這一段牆有我們的梯子，或正要架。</summary>
        private bool Near(double x)
        {
            foreach (Stair s in w.Ladders) if (Math.Abs(s.X - x) < 16) return true;
            foreach (Unit u in mine) if (u.Engine != null && !u.Engine.Ram && Math.Abs(posts[u].X - x) < 16) return true;
            return false;
        }

        /// <summary>上了牆、進了城：旁邊有守軍先打；沒有就去開門；門開了往旗臺。</summary>
        private void Inside(Unit u, Ward at)
        {
            Unit v = Pick(u, at, at == Ward.Wall ? 45 : at == Ward.In ? 60 : 0);
            if (v != null) { if (u.Foe != v) w.OrderAttack(u, v, u.T.Cav); return; }
            if (!w.Gate.Free && !u.T.Cav && mine.Count(o => o != u && o.Breach && w.Place(o) != Ward.Out) < 2) { if (!u.Breach) w.OrderBreach(u, true); return; }
            // 旗臺：有人守就打，沒人就圍著站住
            Unit guard = null;
            double least = 45;
            foreach (Unit o in foes) { double d = M.Hyp(o.Cx - f.FlagX, o.Cz - f.FlagZ); if (w.Place(o) == Ward.In && d < least) { least = d; guard = o; } }
            if (guard != null && (at == Ward.In || w.Gate.Free || at == Ward.Wall)) { if (u.Foe != guard) w.OrderAttack(u, guard, u.T.Cav); return; }
            int k = mine.IndexOf(u) % 3 - 1;
            double x = f.FlagX + k * 15, z = f.FlagZ;
            if (u.Foe != null || u.Goal == null && M.Hyp(u.Cx - x, u.Cz - z) > 9 || u.Goal != null && M.Hyp(u.Goal.Value.X - f.FlagX, u.Goal.Value.Z - f.FlagZ) > 30) w.OrderMove(u, x, z, null, 0, false, u.T.Cav);
        }

        /// <summary>同一個地方、走得到的敵人裡挑划算又近的。</summary>
        private Unit Pick(Unit u, Ward at, double far)
        {
            Unit best = null;
            double most = -1e9;
            foreach (Unit v in foes)
            {
                double d = u.Dist(v);
                if (d > far || w.Place(v) != at) continue;
                double s = Commander.Even(u, v) - d / 22 + (v.T.Archer ? .5 : 0) + (v.Locked && v.Front != u ? .5 : 0) + (v == u.Foe ? .5 : 0);
                if (s > most) { most = s; best = v; }
            }
            return best;
        }
    }
}
