using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core.Theater
{
    /// <summary>要告訴玩家的事。At 是在哪裡，點了可以飛過去。</summary>
    public struct News
    {
        public string Text;
        public double X, Z;
        /// <summary>要緊的會讓時間慢下來。</summary>
        public bool Urgent;
    }

    /// <summary>
    /// 一張天下的試玩：秦魏之間三座城，一塊地，一個 Battle。這裡管城、錢、人、建設、招兵和攻守的交接；
    /// 走路和打仗是 Battle 的事。建構後每 1/30 秒呼叫 Step()。
    /// </summary>
    public sealed partial class War
    {
        public readonly Ground Land;
        public readonly Battle Field;
        public readonly City[] Cities;
        public readonly double[] Gold = { 700, 900 };
        public readonly string[] States = { "qin", "wei" };
        public readonly List<News> News = new List<News>();
        /// <summary>null 是還沒分出勝負，true 是玩家贏。</summary>
        public bool? Won;
        /// <summary>魏國的電腦；測試時兩邊都放。</summary>
        public readonly Rival[] Minds = new Rival[2];
        /// <summary>一方最多幾隊。</summary>
        public const int Most = 16;
        /// <summary>造雲梯、衝車要幾秒；敵軍離城多近算兵臨城下。</summary>
        public const double Crafting = 40, Gates = 330;

        public double T => Field.T;
        /// <summary>從開始算第幾季。第一季是西元前 362 年春天。</summary>
        public int Season => (int)(T / Prices.Season);
        public string Date => $"西元前 {362 - Season / 4} 年　{"春夏秋冬"[Season % 4]}";
        /// <summary>這一季過了幾成。</summary>
        public double Part => T / Prices.Season % 1;

        private int born;

        /// <summary>三座城的城圈。整平地面要先知道城在哪裡。</summary>
        public static Fort[] Sites() => new[] { Stand(2, 0, 536.5, 1360), Stand(1, 1, 672.9, -1438), Stand(2, 1, 772.9, -330) };

        private static Fort Stand(int level, int holder, double km, double z) => Fort.Stand(level, holder, 1, Math.Round(Ground.At(km, 0).X), z);

        /// <summary>rise、trees 是大地圖在某一點（公里）的高度和樹林。</summary>
        public static Ground Survey(Func<double, double, double> rise, Func<double, double, double> trees) => new Ground(rise, trees, Sites());

        public War(Ground land, Func<double> random = null, Skill skill = Skill.Normal)
        {
            Land = land;
            Field = new Battle(new Scenario
            {
                Field = true, Open = true, Map = land.Map.Copy(), States = States, Names = new[] { "秦", "魏" }, Skill = skill, Armies = new ArmyPlan[0],
                Bounds = new Bounds2(-Ground.WideX, Ground.WideX, -Ground.WideZ, Ground.WideZ),
            }, random);
            Field.Blocks.AddRange(land.Forts);
            Field.Ways = land.Ways.Find;
            Field.Home = Refuge;
            Cities = new[] { new City(0, "咸陽", land.Forts[0], 1, 1, 1), new City(1, "少梁", land.Forts[1], 1, 0, 0), new City(2, "安邑", land.Forts[2], 1, 1, 1) };
            Settle(Cities[0], "庶長國", 60, 58, "ruishi", "ruishi", "ji", "dun", "nu", "nu", "qi");
            Settle(Cities[1], "公孫痤", 50, 45, "ji", "dun", "nu");
            Settle(Cities[2], "龍賈", 55, 60, "wuzu", "wuzu", "ji", "dao", "nu", "che");
            Field.Captains[0] = new Officers(Field, 0);
            Field.Captains[1] = Minds[1] = new Rival(this, 1, skill);
        }

        /* ---- 部隊 ---- */

        private void Settle(City c, string general, int command, int valor, params string[] types)
        {
            foreach (string t in types) Raise(c, t);
            var g = new Squad { Type = "qi", Name = general, General = general, N = 32, Files = 8, Command = command, Valor = valor, State = States[c.Side], Id = ++born };
            (double x, double z) = Berth(c, null);
            Field.Enlist(g, c.Side, c.Id, x, z, c.Fort.Facing);
        }

        private Unit Raise(City c, string type)
        {
            UnitType t = Units.Types[type];
            int n = Army.UnitSize(type);
            var s = new Squad { Type = type, Name = c.Name + t.Name + Numeral(++c.Count), N = n, Files = Math.Min(n, t.Big ? 3 : t.Cav ? 7 : t.Arm == Arm.Bow ? 20 : 11), State = States[c.Side], Id = ++born };
            (double x, double z) = Berth(c, null);
            return Field.Enlist(s, c.Side, c.Id, x, z, c.Fort.Facing);
        }

        /// <summary>這一局可能出現的每一種兵，畫面先備好模型，招出來時才不會卡。</summary>
        public IEnumerable<Unit> Samples()
        {
            for (int side = 0; side < 2; side++)
                foreach (string t in Army.Roster(States[side]))
                    yield return new Battle(new Scenario { Field = true, Map = Map.All["plain"], States = States, Names = Field.Sc.Names, Bounds = Field.Sc.Bounds, Armies = new[] { new ArmyPlan { Side = side, Units = { new Squad { Type = t, Name = "", N = 1, Files = 1, State = States[side] } } } } }, () => .5).Units[0];
        }

        private static string Numeral(int n)
        {
            const string d = "一二三四五六七八九十";
            return n <= 10 ? d[n - 1].ToString() : n < 20 ? "十" + d[n - 11] : n.ToString();
        }

        /// <summary>城裡還空著的一塊地方。排成四行，先把靠城門的排滿，旗臺留空。</summary>
        private (double X, double Z) Berth(City c, Unit but)
        {
            Fort f = c.Fort;
            for (int k = 0; k < 24; k++)
            {
                double x = f.Mid + new[] { -14, 14, -43, 43 }[k % 4], z = f.ZOf(-38 - k / 4 * 15);
                if (M.Hyp(x - f.FlagX, z - f.FlagZ) < 18) continue;
                bool free = true;
                foreach (Unit u in Field.Units)
                {
                    if (u == but || u.Men.Count == 0) continue;
                    double ux = u.Goal?.X ?? u.X, uz = u.Goal?.Z ?? u.Z;
                    if (Math.Abs(ux - x) < 12 && Math.Abs(uz - z) < 7) { free = false; break; }
                }
                if (free) return (x, z);
            }
            return (f.Mid, f.ZOf(-100));
        }

        /// <summary>這一隊待在哪一座城裡（牆上也算），不在城裡是 null。</summary>
        public City Inside(Unit u)
        {
            foreach (City c in Cities) if (u.Up ? Field.Fort == c.Fort : c.Fort.O(u.Z) <= 0 && !c.Fort.Beyond(u.X, u.Z)) return c;
            return null;
        }

        public City At(double x, double z)
        {
            foreach (City c in Cities) if (c.Fort.Off(x, z) < 4) return c;
            return null;
        }

        /// <summary>一隊抵多少：兵種的價錢、剩幾成人、士氣。</summary>
        public static double Worth(Unit u) => u.Live ? (u.General != null ? 130 : Prices.Hire(u.Type)) * u.Men.Count / (double)u.N0 * (.4 + u.Morale * .006) : 0;

        /* ---- 命令 ---- */

        /// <summary>整群去一個地方。點在自己的城就進城，點在別人的城就到城門外擺開。</summary>
        public void Go(List<Unit> us, double x, double z, bool queue = false, bool run = false)
        {
            if (us.Count == 0) return;
            City c = At(x, z);
            if (c != null)
            {
                // 正在攻防的城，已經在城下的照攻城的規矩；其他人先走到城邊
                List<Unit> far = c.Fort != Field.Fort ? us : us.Where(u => c.Fort.Off(u.Cx, u.Cz) > 420).ToList();
                if (far.Count > 0) { if (c.Side == us[0].Side) Station(far, c, run); else Camp(far, c, run); }
                us = us.Except(far).ToList();
                if (us.Count == 0) return;
            }
            Orders.Move(Field, us, x, z, queue, run);
            if (!run) Battle.Join(us);
        }

        /// <summary>進城駐守。</summary>
        public void Station(List<Unit> us, City c, bool run = false)
        {
            foreach (Unit u in us)
            {
                if (u.Rout || Inside(u) == c && !u.Up) continue;
                (double x, double z) = Berth(c, u);
                Orders.Free(u);
                Field.OrderMove(u, x, z, c.Fort.Facing, 0, false, run);
            }
            if (!run) Battle.Join(us);
        }

        /// <summary>在城門外擺開，離牆夠遠，射不到。</summary>
        public void Camp(List<Unit> us, City c, bool run = false)
        {
            Fort f = c.Fort;
            double wide = Math.Min(230, us.Sum(u => Math.Max(14, u.Files * u.T.Gap + 4)) / (us.Count > 4 ? 2 : 1));
            // 面朝城牆
            double fz = -f.Out, z = f.ZOf(135);
            List<LineSlot> plan = Orders.Line(us, f.Gate + fz * wide / 2, z, f.Gate - fz * wide / 2, z);
            if (plan == null) { Orders.Move(Field, us, f.Gate, z, false, run); return; }
            foreach (LineSlot o in plan) { Orders.Free(o.U); Field.OrderMove(o.U, o.X, o.Z, o.A, o.Files, false, run); }
            if (!run) Battle.Join(us);
        }

        /// <summary>潰兵往哪裡跑：最近一座自己的、沒有被圍的城，到城門外。</summary>
        private (double X, double Z)? Refuge(Unit u)
        {
            City best = null;
            double least = 1e9;
            foreach (City c in Cities)
            {
                if (c.Side != u.Side) continue;
                double d = M.Hyp(c.Fort.Gate - u.Cx, c.Fort.ZOf(40) - u.Cz) + (c.Threat ? 4000 : 0);
                if (d < least) { least = d; best = c; }
            }
            return best == null ? ((double, double)?)null : (best.Fort.Gate, best.Fort.ZOf(44));
        }

        /* ---- 建設、招兵 ---- */

        /// <summary>為什麼不能蓋；可以蓋是 null。</summary>
        public string CantBuild(City c, Work w)
        {
            (int Gold, double Time)? next = Prices.Next(w, c.Level(w));
            return next == null ? "已經是最高一級" : c.Building != null ? "一次只能蓋一樣" : c.Threat ? "敵軍就在城下" : Gold[c.Side] < next.Value.Gold ? "金不夠" : null;
        }

        public bool Build(City c, Work w)
        {
            if (CantBuild(c, w) != null) return false;
            (int gold, double time) = Prices.Next(w, c.Level(w)).Value;
            Gold[c.Side] -= gold;
            c.Building = new Job { Work = w, Need = time };
            return true;
        }

        public int Count(int side) => Field.Units.Count(u => u.Side == side && u.Men.Count > 0) + Cities.Where(c => c.Side == side).Sum(c => c.Hiring.Count);

        public string CantHire(City c, string type)
        {
            int need = Prices.Needs(type, States[c.Side]);
            return c.Built[(int)Work.Camp] < need ? $"要{"零一二三"[need]}級兵營" : Count(c.Side) >= Most ? $"最多 {Most} 隊" : c.Hiring.Count >= 4 ? "排滿了" : c.Threat ? "敵軍就在城下"
                : Gold[c.Side] < Prices.Hire(type) ? "金不夠" : c.People < Prices.Men(type) ? "人不夠" : null;
        }

        public bool Hire(City c, string type)
        {
            if (CantHire(c, type) != null) return false;
            Gold[c.Side] -= Prices.Hire(type); c.People -= Prices.Men(type);
            c.Hiring.Add(new Job { Type = type, Need = Prices.Time(type, c.Built[(int)Work.Camp]) });
            return true;
        }

        /* ---- 每一步 ---- */

        public void Step()
        {
            Field.Step();
            if (Field.Tick % 10 == 0) Sieges();
            if (Field.Tick % 30 == 0) { Grow(1); Muster(); }
        }

        private void Tell(string text, double x, double z, bool urgent = false) => News.Add(new News { Text = text, X = x, Z = z, Urgent = urgent });

        private void Grow(double dt)
        {
            foreach (City c in Cities)
            {
                if (c.Threat) continue;      // 敵軍在城下，田沒人種、工沒人做
                Gold[c.Side] += c.Gold * dt / Prices.Season;
                c.People = Math.Min(c.Most, c.People + c.Births * dt / Prices.Season);
                if (c.Building != null && (c.Building.Done += dt) >= c.Building.Need) Finish(c);
                if (c.Hiring.Count > 0 && (c.Hiring[0].Done += dt) >= c.Hiring[0].Need)
                {
                    Unit u = Raise(c, c.Hiring[0].Type);
                    c.Hiring.RemoveAt(0);
                    if (c.Side == 0) Tell($"{u.Name}練成了。", u.X, u.Z);
                }
            }
        }

        private void Finish(City c)
        {
            Work w = c.Building.Work;
            if (w == Work.Wall)
            {
                if (c.Fort == Field.Fort) return;      // 牆上還有人，等他們下來再換
                Swap(c, c.Fort.Turn(c.Side, c.Fort.Level + 1));
                c.Gate = new Gate(Storm.Gate[c.Fort.Level]);
            }
            else c.Built[(int)w]++;
            c.Building = null;
            if (c.Side == 0) { var p = w == Work.Wall ? (c.X, c.Fort.Z, 0, 0) : c.Plot(w); Tell($"{c.Name}的{Prices.Names[(int)w]}{(c.Level(w) > 1 ? $"升到{"零一二三"[c.Level(w)]}級了" : "蓋好了")}。", p.Item1, p.Item2); }
        }

        private void Swap(City c, Fort now)
        {
            Field.Blocks[Field.Blocks.IndexOf(c.Fort)] = now;
            c.Fort = now;
        }

        /// <summary>散了的隊伍離場；在城裡沒事的慢慢補人。</summary>
        private void Muster()
        {
            foreach (Unit u in Field.Units.ToList())
            {
                if (u.Men.Count == 0) { Field.Dismiss(u); continue; }
                if (u.Rout)
                {
                    if (u.RoutT < 20 || u.Men.Count > Math.Max(5, u.N0 * .2)) continue;
                    Unit f = Field.NearestFoe(u);
                    if (f != null && u.Dist(f) < Battle.Away) continue;
                    if (u.Side == 0) Tell($"{u.Name}只剩 {u.Men.Count} 人，散了。", u.Cx, u.Cz);
                    Field.Dismiss(u);
                    continue;
                }
                if (!u.Inside || u.Goal != null || Field.Tick % 60 != 0) continue;
                u.Stress = 0;
                City c = Inside(u);
                if (c == null || c.Side != u.Side || u.Men.Count >= u.N0) { if (u.T.Range > 0) u.Ammo = Math.Max(u.Ammo, u.T.Ammo * u.Men.Count); continue; }
                double gold = Prices.Hire(u.General != null ? "qi" : u.Type) / (double)u.N0, men = u.General != null ? 1 : Prices.Men(u.Type) / (double)u.N0;
                if (Gold[c.Side] < gold || c.People < men) continue;
                Gold[c.Side] -= gold; c.People -= men;
                Field.Recruit(u);
            }
        }

        /* ---- 攻守 ---- */

        private City Active => Field.Fort == null ? null : Cities.First(c => c.Fort == Field.Fort);

        /// <summary>看哪一座城下有敵軍：守軍上牆、攻方趕造器械、退兵以後收拾、破城換主。</summary>
        private void Sieges()
        {
            foreach (City c in Cities)
            {
                bool had = c.Threat;
                Unit near = null;
                double least = Gates;
                foreach (Unit u in Field.Units) { if (u.Side == c.Side || !u.Live) continue; double d = c.Fort.Off(u.Cx, u.Cz); if (d < least) { least = d; near = u; } }
                if (near != null) c.Seen = T;
                c.Threat = T - c.Seen < 8;
                if (c.Threat && !had) Tell(c.Side == 0 ? $"敵軍逼近{c.Name}！" : $"大軍到了{c.Name}城下。", near.Cx, near.Cz, true);
            }
            City now = Active;
            if (now != null && (Field.Fallen || Lost(now))) { Fall(now); return; }
            if (now != null && !now.Threat)
            {
                // 沒有敵人了：牆上的人先自己走下來，等太久，或別的城出事了，就直接收
                List<Unit> up = Field.Units.Where(u => u.Men.Count > 0 && (u.Up || u.Via != null)).ToList();
                foreach (Unit u in up) if (u.Live && u.Via == null && u.Goal == null && u.Foe == null) Station(u, now);
                if (up.Count == 0 || T - now.Seen > 60 || Cities.Any(c => c.Threat)) { Field.Strike(); now.Siege = false; now.Craft = 0; now.Gate = new Gate(Storm.Gate[now.Fort.Level]); now = null; }
            }
            if (now == null)
            {
                now = Cities.Where(c => c.Threat).OrderBy(c => c.Side).ThenBy(c => c.Seen).FirstOrDefault();
                if (now == null) return;
                now.Siege = true; now.Craft = 0;
                Field.Raise(now.Fort, now.Gate);
                Man(now);
            }
            Craft(now);
        }

        /// <summary>城裡沒有還能打的守軍，又有敵軍進了城：不用等鼓臺，城就丟了。</summary>
        private bool Lost(City c)
        {
            bool entered = false;
            foreach (Unit u in Field.Units)
            {
                if (!u.Live || Inside(u) != c) continue;
                if (u.Side == c.Side) return false;
                entered |= !u.Up && c.Fort.O(u.Cz) < -12;
            }
            return entered;
        }

        private void Station(Unit u, City c)
        {
            (double x, double z) = Berth(c, u);
            Field.OrderMove(u, x, z, c.Fort.Facing);
        }

        /// <summary>守軍各就各位：弓弩和刀盾上牆，長兵器守門，車騎和主將在廣場。</summary>
        public void Man(City c)
        {
            List<Unit> us = Field.Units.Where(u => u.Side == c.Side && u.Live && Inside(u) == c && !u.Up).ToList();
            var plan = new ArmyPlan { Side = c.Side };
            foreach (Unit u in us) { var s = new Squad { Type = u.Type, General = u.General, N = u.Men.Count, Files = Math.Min(u.Files, u.Men.Count) }; Army.Measure(s, u.T); plan.Units.Add(s); }
            Army.Garrison(plan, c.Fort);
            for (int i = 0; i < us.Count; i++) { Orders.Free(us[i]); Field.OrderMove(us[i], plan.Units[i].Dx, plan.Units[i].Z, c.Fort.Facing, 0, false, plan.Units[i].Up); }
        }

        private void Craft(City c)
        {
            if (Field.Gate.Free || Field.Ladders.Count > 0 || Field.Engines.Any(e => e.Stair == null && e.Crew != null && e.Crew.Live)) { c.Craft = 0; return; }
            bool hands = Field.Units.Any(u => u.Side != c.Side && u.Live && !u.T.Cav && !u.T.Archer && u.Busy == 0 && u.Goal == null && c.Fort.Off(u.Cx, u.Cz) < 260 && Field.Place(u) == Ward.Out);
            if (!hands) return;
            c.Craft += 10 * Pace.Dt / Crafting;
            if (c.Craft < 1) return;
            c.Craft = 0;
            foreach (Engine e in Field.Engines.Where(e => e.Stair == null).ToList()) Field.Engines.Remove(e);
            if (Field.Craft(c.Fort.Level + 2) > 0 && c.Side == 1) Tell("雲梯和衝車造好了，可以攻城。", c.Fort.Gate, c.Fort.ZOf(130));
        }

        private void Fall(City c)
        {
            int side = 1 - c.Side;
            foreach (Unit u in Field.Units.ToList()) if (u.Side == c.Side && Inside(u) == c) u.Rallied = false;
            Swap(c, c.Fort.Turn(side));
            Field.Yielded(c.Fort);
            c.Building = null; c.Hiring.Clear(); c.People *= .4; c.Seen = -999; c.Threat = false;
            Gold[side] += 200;
            Tell(side == 0 ? $"攻下{c.Name}了！" : $"{c.Name}失守！", c.X, c.Z, true);
            if (Won != null) return;
            if (Cities[0].Side == 1) Won = false; else if (Cities.All(o => o.Side == 0)) Won = true;
        }
    }
}
