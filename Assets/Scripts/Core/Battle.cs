using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core
{
    /// <summary>一個士兵、一騎或一輛戰車。</summary>
    public sealed class Man
    {
        public Unit U;
        public int Id;
        public double X, Z, H, Px, Pz, Ph, A;      // P 開頭是上一步的位置，畫面在兩步之間內插
        public double Hp, Cd, Swing, Walk, V, Dead;
        /// <summary>射完要裝填多久，沒有在裝填是 0。Load 是裝好了幾成，1 是可以射。步行的弩手走動時會停下來不裝。</summary>
        public double Reload;
        public double Load => Reload > 0 && Cd > 0 ? Math.Max(0, 1 - Cd / Reload) : 1;
        public Man Foe;
        public int Att;
        /// <summary>正舉著弓弩瞄準，和站在第幾排（0 是最前面）。只給畫面用。</summary>
        public bool Aim;
        public int Row;
        /// <summary>挨打晃一下、擋下一擊：出事時是 1，很快退回 0。只給畫面用。</summary>
        public double Flinch, Guard;
        /// <summary>被撞倒，還要幾秒才爬起來。倒著不能打也不能走。</summary>
        public double Down;
        /// <summary>最後一次挨打時力道的方向，和被撞飛的速度（每秒公尺）。</summary>
        public double PushX, PushZ, Fly;
        /// <summary>衝鋒的衝勁：全速衝過來時是 1，每撞倒一個人就少一點，用完就停下來砍殺。</summary>
        public double Rush;
        /// <summary>上一次撞在架好的戟上是什麼時候。</summary>
        internal double Speared = -99;
        public bool Lead, Gone;
        /// <summary>接戰時站定了，站位離得夠遠才會再踏步。</summary>
        public bool Set;
        /// <summary>移動的方向和面向差幾弧度，-π/2 到 π/2；倒退算在腳步相位裡。只給畫面用。</summary>
        public double Way;
        /// <summary>攻城：人在牆上。On 是正走在上面的梯子或馬道，走了 Step 公尺，Dir 是往上（1）還是往下（-1）。</summary>
        public bool Up;
        public Stair On;
        public double Step;
        public int Dir;
        /// <summary>靠梯子的哪一邊；排隊等上牆時站第幾個；輪到他上去了。</summary>
        internal int Lane, Spot;
        internal bool Next;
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
        /// <summary>這一方的第幾支軍隊，0 是一開始就在場上的。主將潰逃只影響自己那一支。</summary>
        public int Army;
        /// <summary>Id：大地圖上的隊伍編號。Saved：下令全軍撤退時帶得回來的人數，-1 是沒撤退。</summary>
        public int Id, Saved = -1;
        public string Type, Name, State, General;
        public UnitType T;
        /// <summary>特色收起來時的數值。主將越勇，親衛越能打，所以每一隊自己記。</summary>
        internal UnitType Base;
        /// <summary>腳下的坡：往前走每公尺升多少。</summary>
        public double Grade;
        public double X, Z, A, Cx, Cz, Stress, Morale = 100, Wait, Slow = 1, Think, Low, RoutT, MarchZ;
        /// <summary>疲勞，0 是精神飽滿，1 是跑不動。</summary>
        public double Tired;
        /// <summary>正面頂住的敵隊；沒有接觸就是 null。Locked 是接觸的人夠多，陣線卡住了，不能自己往前走。</summary>
        public Unit Front;
        public bool Locked;
        /// <summary>附近有敵隊，走路要看有沒有被擋住。</summary>
        public bool Close;
        /// <summary>正面接觸的人數；推擠的速度（每秒公尺，正的是往前推）；衝鋒剩下的衝勁（1 到 0）。</summary>
        public int Touch;
        /// <summary>前排有幾個人現在就打得到敵人。</summary>
        public int Within;
        public double Push, Drive;
        /// <summary>這一次衝鋒已經撞上敵人，衝勁還沒用完。</summary>
        public bool Burst;
        /// <summary>敵人在這一隊前方橫向佔的範圍，超出的幾路可以包抄。</summary>
        public double SideMin, SideMax;
        /// <summary>至少還要幾秒才脫離得了戰鬥；最晚拖到戰場時間 BreakBy。</summary>
        public double Break, BreakBy;
        /// <summary>Run：下令用跑的。Running：現在真的在跑（累垮了或還沒動就不是）。Back：面向敵人倒退。</summary>
        public bool Run, Running, Back, Spent;
        public List<Man> Men = new List<Man>();
        public Goal? Goal;
        public readonly List<Goal> Queue = new List<Goal>();
        public Unit Foe;
        public bool Rout, Hidden, March, Fire, Ai, Cmd, Auto, Rallied, Kiting, Stand;
        /// <summary>現在做的事是部隊長自己決定的，不是玩家的命令。Told：玩家下過幾次命令。</summary>
        public bool Own;
        public int Told;
        /// <summary>將軍隊：能力圈多大、圈裡的友軍加多少士氣，看主將的統。</summary>
        public double Aura, Inspire;
        /// <summary>在自家主將的能力圈裡，現在加了多少士氣。</summary>
        public double Cheer;
        public bool Inspired => Cheer > 0;
        /// <summary>開戰前就少的士氣（斷糧、久圍），整場都在。</summary>
        public double Gloom;
        /// <summary>避敵的開關（Abilities.Evade）。騎射一開始就開著。</summary>
        public bool Evade;
        /// <summary>跑步的開關（Abilities.Rush）：玩家之後下的命令都用跑的。</summary>
        public bool Haste;
        /// <summary>特色打開了（盾牆、架戟、輪衝、奮擊，看 T.Knack）；Poise 是擺好了幾成，架戟要滿了才算數；Habit 是部隊長自己開的，沒事了會自己收。</summary>
        public bool Form, Habit;
        public double Poise;
        /// <summary>結盾牆前後各站幾路，散開時才能站回原樣。</summary>
        internal int Loose, Packed;
        /// <summary>輪衝時正拉開，等一下要回頭再衝的那一隊。</summary>
        public Unit Prey;
        /// <summary>這一次接戰從什麼時候開始，沒在打是 -1；上一次有箭落在這一隊、有馬衝過來是什麼時候。</summary>
        internal double Since = -1, Fought = -99, Pelted = -99, Alarm = -99;
        /// <summary>要打的敵隊前面被自己人佔了，在後面當後備。Stay 是還要維持幾秒，免得一格一格切換。</summary>
        public bool Queued => Stay > 0;
        public double Stay;
        /// <summary>連續等了幾秒，和等不到位置、先不考慮的那一隊（到 ShutTill 為止）。</summary>
        internal double Waited, ShutTill;
        internal Unit Shut;
        /// <summary>正繞去敵隊的哪一側：1 或 -1 是敵隊的右手邊、左手邊，0 沒有在繞。</summary>
        public int Round;
        /// <summary>上一次正面碰到敵人是什麼時候。</summary>
        public double Met = -99;
        /// <summary>正面被頂住時，側面和背後還有幾隊敵人在打。</summary>
        public int Sides;
        /// <summary>被夾擊的動搖，直接從士氣扣。</summary>
        public double Pinch;
        /// <summary>部隊長現在的打算，給畫面說明用。</summary>
        public Aim Aim;
        /// <summary>攻城：陣形在牆上；正奉命攻城門；正在過的梯子或馬道；正在推的衝車或雲梯。</summary>
        public bool Up, Breach;
        public Stair Via;
        public Engine Engine;
        /// <summary>在地上時站幾路；雲梯要架在哪裡；等著過去的人在這一頭怎麼站：位置、幾路、幾個人的隊形、還有誰。</summary>
        internal int Ground, Waits, Row;
        internal double? Hook;
        /// <summary>奉命攻門，但別隊正推著衝車，在後面等著接手。</summary>
        internal bool Second;
        internal Goal Side0;
        internal List<Man> Pool = new List<Man>();

        /// <summary>一張天下：附近沒有敵人，整隊一起走，不逐人計算；Inside 是待在沒有戰事的城裡，外面的人看不到、打不到。</summary>
        public bool Calm, Inside;
        /// <summary>長途的路線，和是為了去哪裡算的、什麼時候算的。</summary>
        public readonly List<(double X, double Z)> Legs = new List<(double X, double Z)>();
        internal double LegX = 1e9, LegZ, LegT = -99;
        internal bool Filing;
        /// <summary>和別隊同行，平常走最快每秒幾公尺；0 是照自己的步子。</summary>
        internal double Together;

        public bool Live => !Rout && Men.Count > 0;
        public double Dist(Unit v) => M.Hyp(Cx - v.Cx, Cz - v.Cz);
        public bool HasLead() { foreach (Man m in Men) if (m.Lead) return true; return false; }
    }

    public sealed class Arrow
    {
        public double X0, Z0, H0, X, Z, H, T, Life, Arc, Dmg;
        public int Side;
        /// <summary>射的是哪個兵種。</summary>
        public string From;
        public bool Done;
    }

    public enum EventKind { Shot, Hit, Parry, Block, Crash, Death, Stick, Spring, Rout, Rally, General, Over, Ram, Breach, Arrive }

    public struct BattleEvent
    {
        public EventKind Kind;
        public double X, Z, H;
        /// <summary>U 是出事的那一隊；By 是近戰裡出手的那一隊。</summary>
        public Unit U, By;
        public Arrow Arrow;
        public bool Order;
        /// <summary>援軍從哪一邊進場。</summary>
        public Approach From;
    }

    public struct UnitResult
    {
        public string Type, Name, General;
        public int Id, Start, Left;
        public bool Routed, GeneralAlive;
    }

    /// <summary>
    /// 戰鬥模擬核心：不碰畫面。建構後每 1/30 秒呼叫 Step()，結束後用 Result() 取回倖存者。
    /// </summary>
    public sealed partial class Battle
    {
        private const double Dt = Pace.Dt;
        private const int Cell = 5;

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
        /// <summary>兩邊的指揮官；玩家那邊是部隊長（Officers），只管閒著的隊伍。</summary>
        public readonly ICommander[] Captains = new ICommander[2];
        private double ratio = 1;

        private readonly int gridX = 400, gridZ = 400;
        private readonly List<Man>[] cells;
        private readonly List<int> used = new List<int>();

        private readonly Func<double> random;

        /// <summary>random 回傳 0 到 1；測試時給固定序列，結果就能重現。</summary>
        public Battle(Scenario sc, Func<double> random = null)
        {
            this.random = random ??= new Random().NextDouble;
            Sc = sc; Map = sc.Map; Sprung = sc.Field;
            if (Open) { gridX = 2 * (int)Math.Ceiling(sc.Bounds.X1 / Cell) + 8; gridZ = 2 * (int)Math.Ceiling(sc.Bounds.Z1 / Cell) + 8; }
            cells = new List<Man>[gridX * gridZ];
            if ((Fort = Map.Fort) != null) Gate = new Gate(Storm.Gate[Fort.Level]);
            var nth = new int[2];
            foreach (ArmyPlan army in sc.Armies)
            {
                double z = army.Head;
                int k = nth[army.Side]++;
                var fresh = new List<Unit>();
                foreach (Squad s in army.Units)
                {
                    UnitType t = s.General != null ? Core.Units.GuardOf(s.Valor) : Core.Units.Types[s.Type];
                    double depth = Math.Ceiling(s.N / (double)s.Files) * t.Deep, x, a;
                    if (army.Column) { z -= depth / 2; x = Map.Road(z); a = Map.RoadAngle(z); }
                    else { z = s.Z; x = (sc.Field ? 0 : Map.Road(z)) + s.Dx; a = s.Face; }
                    Unit u = Form(s, t, army.Side, k, x, z, a);
                    u.March = army.Column;
                    fresh.Add(u);
                    if (army.Arrive > 0) continue;
                    Units.Add(u); Men.AddRange(u.Men);
                    if (s.Up) Mount(u, x);
                    if (army.Column) z -= depth / 2 + army.Space;
                }
                if (army.Arrive > 0) Coming.Add(new Relief { Side = army.Side, At = army.Arrive, From = army.From, Units = fresh });
            }
            foreach (Man m in Men) Total[m.U.Side]++;
            for (int s = 0; s < 2; s++) { Alive[s] = Total[s]; power[s] = Strength(s); }
            if (Fort != null) Yard();
            if (sc.Field && !Open) Appoint(1, General(1, sc.Skill));
        }

        /// <summary>造出一隊，人照隊形站好，還沒放進戰場。</summary>
        private Unit Form(Squad s, UnitType t, int side, int army, double x, double z, double a)
        {
            var u = new Unit
            {
                Side = side, Army = army, Id = s.Id, Type = s.Type, T = t, Base = t, Name = s.Name, N0 = s.N, Files = s.Files, X = x, Z = z, A = a, Cx = x, Cz = z,
                State = s.State ?? Sc.States[side], Hidden = !Sc.Field && side == 0, Fire = Sc.Field || side == 1,
                Ai = !Sc.Field && side == 1, Cmd = Sc.Field && side == 1, Slow = s.State != null ? States.All[s.State].Slow : 1,
                Ammo = t.Ammo * s.N, General = s.General, MarchZ = z, Evade = t.Kite, Tired = s.Tired, Gloom = s.Spirit * Pace.Hunger, Morale = 100 - s.Spirit * Pace.Hunger,
                Aura = s.General != null ? Pace.AuraOf(s.Command) : 0, Inspire = s.General != null ? Pace.InspireOf(s.Command) : 0,
            };
            for (int i = 0; i < s.N; i++)
            {
                SlotPos(i, s.N, x, z, a, s.Files, t, out double mx, out double mz);
                double h = Map.Height(mx, mz);
                var m = new Man { U = u, Id = born++, X = mx, Z = mz, H = h, Px = mx, Pz = mz, Ph = h, A = a, Hp = t.Hp, Cd = random() * 1.5, Lead = s.General != null && i == 1 };
                if (m.Lead) m.Hp = Pace.LeadHp(s.Valor);
                u.Men.Add(m);
            }
            return u;
        }

        /// <summary>這一邊的電腦將領：野戰、攻城、守城各一種。</summary>
        public ICommander General(int side, Skill skill) => Fort == null ? new Commander(this, side, skill) : side == Fort.Holder ? new Warden(this, side, skill) : (ICommander)new Besieger(this, side, skill);

        /// <summary>把一邊交給電腦或部隊長指揮。</summary>
        public void Appoint(int side, ICommander c)
        {
            Captains[side] = c;
            foreach (Unit u in Units) if (u.Side == side) u.Cmd = true;
        }

        /// <summary>這場戰鬥的亂數，0 到 1。</summary>
        internal double Roll() => random();

        /* ---- 隊形 ---- */

        public static void SlotPos(int i, int n, double x, double z, double a, int files, UnitType t, out double px, out double pz)
        {
            int ranks = (n + files - 1) / files, rank = i / files, inRank = rank == ranks - 1 ? n - rank * files : files;
            double side = (i % files - (inRank - 1) / 2.0) * t.Gap, fwd = ((ranks - 1) / 2.0 - rank) * t.Deep, c = M.Cos(a), s = M.Sin(a);
            px = x + c * fwd - s * side;
            pz = z + s * fwd + c * side;
        }

        /// <summary>照現在的位置重新分配站位：前面的人站前排，左邊的人站左邊，換隊形時才不會互相穿越。</summary>
        private static void AssignSlots(Unit u) => u.Men = Ranks(u.Men, u.A, u.Files);

        private static List<Man> Ranks(List<Man> men, double a, int files)
        {
            double c = M.Cos(a), s = M.Sin(a);
            M.StableSort(men, p => -(p.X * c + p.Z * s));
            var sorted = new List<Man>(men.Count);
            for (int i = 0; i < men.Count; i += files)
            {
                List<Man> row = men.GetRange(i, Math.Min(files, men.Count - i));
                M.StableSort(row, p => -p.X * s + p.Z * c);
                sorted.AddRange(row);
            }
            return sorted;
        }

        /* ---- 命令 ---- */

        public Unit NearestFoe(Unit u, bool spread = false)
        {
            Unit best = null;
            double bd = 1e9;
            foreach (Unit v in Units)
            {
                if (v.Side == u.Side || v.Rout || v.Men.Count == 0 || v.Hidden || v.Inside) continue;
                double d = u.Dist(v);
                if (spread) foreach (Unit o in Units) if (o != u && o.Foe == v) d += 16;
                if (Fort != null && !Beside(u, v)) d += Sees(u, v) ? u.T.Range > 0 && u.Ammo > 0 ? 0 : 60 : 1000;      // 隔著牆的不算近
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

        private int Key(double x, double z)
        {
            int i = (int)Math.Floor(x / Cell) + gridX / 2, j = (int)Math.Floor(z / Cell) + gridZ / 2;
            i = i < 0 ? 0 : i >= gridX ? gridX - 1 : i;
            j = j < 0 ? 0 : j >= gridZ ? gridZ - 1 : j;
            return i * gridZ + j;
        }

        private List<Man> Near(double x, double z)
        {
            List<Man> c = cells[Key(x, z)];
            return c == null || c.Count == 0 ? null : c;
        }

        /* ---- 主將 ---- */

        /// <summary>能力圈還在不在：主將活著、將軍隊沒潰逃、不在埋伏中。</summary>
        public static bool Leads(Unit u) => u.General != null && u.Live && !u.Hidden && u.HasLead();

        /// <summary>主將帶來的士氣加減：在能力圈裡加，將軍隊潰逃或全滅時全軍扣。</summary>
        private double Sway(Unit u)
        {
            double k = 0;
            u.Cheer = 0;
            foreach (Unit g in Units)
            {
                if (g.General == null || g.Side != u.Side || g == u) continue;
                if (!g.Live) { if (g.Army == u.Army) k = -Pace.Forsaken; }
                else if (g.Inspire > u.Cheer && u.Dist(g) < g.Aura && Leads(g)) u.Cheer = g.Inspire;
            }
            return k + u.Cheer;
        }

        /* ---- 每一步 ---- */

        private void StepUnit(Unit u)
        {
            int n = u.Men.Count, busy = 0;
            double sx = 0, sz = 0;
            foreach (Man m in u.Men) { sx += m.X; sz += m.Z; if (m.Foe != null) busy++; }
            u.Cx = sx / n; u.Cz = sz / n; u.Busy = busy;
            u.Grade = u.Up || u.Via != null ? 0 : Climb(u.Cx, u.Cz, u.Back ? u.A + Math.PI : u.A);
            u.Stress *= M.Exp(-Dt * Pace.Calm);
            double firm = u.General != null && u.HasLead() ? Pace.Guard : 1;      // 主將還在，親衛不輕易退
            u.Morale = M.Clamp(100 - ((1 - n / (double)u.N0) * Pace.Loss + Math.Min(u.Stress, Pace.Cap) + u.Pinch) * firm - broken[u.Side] - u.Gloom + Sway(u), 0, 100);
            u.Low = u.Morale < Pace.RoutAt ? u.Low + Dt : 0;      // 士氣見底要撐過幾秒才會真的潰逃
            if (!u.Rout && u.Low > Pace.RoutHold)
            {
                u.Rout = true; u.RoutT = 0; u.March = false; u.Goal = null; u.Foe = null;
                if (Fort != null) Scatter(u);
                Form(u, false);
                Events.Add(new BattleEvent { Kind = EventKind.Rout, U = u });
                foreach (Unit v in Units) if (v != u && v.Side == u.Side && u.Dist(v) < 45) v.Stress += 8 * v.T.Steady;
            }
            if (u.Rout)
            {
                if (Open) { u.X = u.Cx; u.Z = u.Cz; }
                // 逃遠了，還有足夠的人，就重整一次
                u.RoutT += Dt;
                Unit f = NearestFoe(u);
                if ((Open || !u.Rallied) && u.RoutT > Pace.RallyWait && n > u.N0 * .2 && n > 5 && (f == null || u.Dist(f) > (Open ? Away : Pace.RallyDist) || !Sees(u, f)))
                {
                    u.Rout = false; u.Rallied = true; u.Low = 0; u.Stress = Math.Min(u.Stress, 8); u.X = u.Cx; u.Z = u.Cz;
                    u.Files = Math.Min(u.Files, Math.Max(3, (n + 2) / 3));
                    if (f != null) u.A = M.Atan2(f.Cz - u.Cz, f.Cx - u.Cx);
                    if (Fort != null) Gather(u);
                    AssignSlots(u);
                    Events.Add(new BattleEvent { Kind = EventKind.Rally, U = u });
                }
                return;
            }
            Keep(u, busy);
            Advance(u, busy);
            if (Fort != null) Pin(u);
        }

        private double Strength(int side)
        {
            double k = 0;
            foreach (Man m in Men) if (m.U.Side == side && !m.U.Rout) k += m.Hp;
            return k;
        }

        /// <summary>有人倒下，同一路後面的人往前補。</summary>
        private static void RemoveMan(Man m)
        {
            Unit u = m.U;
            int k = u.Men.IndexOf(m);
            if (k >= 0) StepUp(u.Men, u.Files, k);
            if (m.On != null) { m.On.On.Remove(m); m.On = null; }
        }

        /// <summary>第 k 個人走了，同一路後面的往前補。</summary>
        private static void StepUp(List<Man> a, int files, int k)
        {
            while (k + files < a.Count) { a[k] = a[k + files]; k += files; }
            a.RemoveAt(k);
        }

        /// <summary>這一步各隊誰先動：一步照順序、一步倒過來。後動的看得到對方已經走到哪，固定同一邊先動會讓那邊吃虧。</summary>
        internal IEnumerable<Unit> Turns()
        {
            int n = Units.Count;
            for (int i = 0; i < n; i++) yield return Units[Tick % 2 == 0 ? i : n - 1 - i];
        }

        public void Step()
        {
            T += Dt; Tick++;
            if (Open && Tick % 10 == 1) Settle();
            if (Coming.Count > 0) Arrivals();
            foreach (int k in used) cells[k].Clear();
            used.Clear();
            Alive[0] = Alive[1] = 0;
            int trapped = 0;
            foreach (Man m in Men)
            {
                m.Px = m.X; m.Pz = m.Z; m.Ph = m.H; m.Att = 0;
                if (!m.U.Rout) Alive[m.U.Side]++;
                if (m.U.Calm) continue;
                if (Sc.Trap != null && m.U.Side == 1 && m.Z > Sc.Trap.Value.Z0) trapped++;
                int k = Key(m.X, m.Z);
                List<Man> c = cells[k] ??= new List<Man>();
                if (c.Count == 0) used.Add(k);
                c.Add(m);
            }
            Trapped = trapped;
            ratio = Alive[0] / (double)Total[0] / Math.Max(.01, Alive[1] / (double)Total[1]);
            if (ratio == 0 || Open) ratio = 1;
            foreach (Man m in Men) if (m.Foe != null) m.Foe.Att++;
            Contacts();
            foreach (Unit u in Turns()) if (u.Men.Count > 0) StepUnit(u);
            if (Sc.Field && Tick % 30 == 0)
            {
                int first = Tick / 30 % 2;
                Captains[first]?.Step(); Captains[1 - first]?.Step();
                if (!Open) Dwindle();
            }
            if (!Sprung) LookOut();
            if (Tick % 30 == 0) for (int i = 0, n = Units.Count; i < n; i++) { Unit u = Units[Tick / 30 % 2 == 0 ? i : n - 1 - i]; if (u.Live) Squeeze(u); }
            Part();
            if (Fort != null) foreach (Unit u in Units) if (u.Via != null && u.Men.Count > 0) Call(u);
            foreach (Unit u in Turns()) if (u.Men.Count > 0) if (u.Calm) Stroll(u); else StepMen(u);
            Separate();
            if (Fort != null) StepSiege();

            foreach (Arrow r in Arrows) if ((r.T += Dt) >= r.Life) { r.Done = true; Land(r); }
            Arrows.RemoveAll(r => r.Done);

            Bounds2 b = Sc.Bounds;
            bool changed = false;
            foreach (Man m in Men)
            {
                if (Open) { m.X = M.Clamp(m.X, b.X0, b.X1); m.Z = M.Clamp(m.Z, b.Z0, b.Z1); if (!m.U.Calm) foreach (Fort f in Blocks) if (f != Fort) f.Clear(ref m.X, ref m.Z, m.U.T.Body, true); }
                else if (m.U.Rout && Fort != null) { if (b.Outside(m.X, m.Z) > .5) m.Gone = true; }
                else if (m.U.Rout) { if (m.Z < b.Z0 - 55 || m.Z > b.Z1 + 30 || Math.Abs(m.X) > Math.Max(105, b.X1 + 21)) m.Gone = true; }
                else if (!m.U.March)
                {
                    m.X = M.Clamp(m.X, b.X0, b.X1);
                    if (m.U.Side == 0 || Sc.Field) m.Z = M.Clamp(m.Z, b.Z0, b.Z1);      // 自由會戰兩軍都不能出界；馬陵的魏軍是從界外走進來的
                }
                if (Fort != null && !m.U.Calm) Within(m);
                if (!m.Up && m.On == null) { if (!Open) Map.Clear(ref m.X, ref m.Z, m.U.T.Body); m.H = Map.Height(m.X, m.Z); }
                double v = M.Hyp(m.X - m.Px, m.Z - m.Pz) / Dt;
                m.V += (v - m.V) * .2;
                // 腳步相位：走路步子小、踏得密；倒退時倒著算
                double ahead = (m.X - m.Px) * M.Cos(m.A) + (m.Z - m.Pz) * M.Sin(m.A);
                m.Walk += (ahead < 0 ? -v : v) * Dt * Pace.Beat(m.V, m.U.T) / (m.Lead && m.U.T.Cav ? 1.12 : 1);      // 主將的馬大一號，步子也大
                if (v > .1) { double way = M.AngDiff(M.Atan2(m.Z - m.Pz, m.X - m.Px) - m.A); m.Way = Math.Abs(way) > Math.PI / 2 ? way - Math.Sign(way) * Math.PI : way; }
                if (m.Hp <= 0 || m.Gone) { RemoveMan(m); changed = true; }
            }
            if (changed) Men.RemoveAll(m => m.Hp <= 0 || m.Gone);
            if (Won != null || Open) return;
            bool l0 = false, l1 = false;
            foreach (Unit u in Units) if (u.Live) { if (u.Side == 0) l0 = true; else l1 = true; }
            if ((l0 || Awaits(0)) && (l1 || Awaits(1))) return;
            Won = l0;
            Events.Add(new BattleEvent { Kind = EventKind.Over });
        }

        /// <summary>收尾：兵力（以生命計，不算潰逃的）剩不到兩成五，對方又有兩倍以上，殘部每秒多掉 4 點士氣，免得滿場追幾輛戰車。</summary>
        private void Dwindle()
        {
            double p0 = Strength(0), p1 = Strength(1);
            for (int s = 0; s < 2; s++)
            {
                double me = s == 0 ? p0 : p1, foe = s == 0 ? p1 : p0;
                broken[s] = me < power[s] * .25 && foe > me * 2 && !Awaits(s) ? broken[s] + 4 : Math.Max(0, broken[s] - 4);
            }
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

        private const double Barrel = .5, Spine = .7;      // 馬身當成一條長 2 × Spine、粗 2 × Barrel 的膠囊

        private static bool Horse(Man m) => m.U.T.Cav && !m.U.T.Big;

        /// <summary>多重：重的擠過來，輕的讓開。正在衝的馬不會被人擠偏。</summary>
        private static double Heft(Man m) => m.U.T.Big ? 20 : m.Rush > 0 ? 8 : 1;

        /// <summary>兩個身體最近的兩點差多少（改寫 dx、dz），回傳該離多遠。馬是一條線，人和車是一個點。</summary>
        private static double Apart(Man m, Man o, ref double dx, ref double dz)
        {
            double a = Horse(m) ? Spine : 0, b = Horse(o) ? Spine : 0;
            double ax = M.Cos(m.A), az = M.Sin(m.A), bx = M.Cos(o.A), bz = M.Sin(o.A);
            double dot = ax * bx + az * bz, da = dx * ax + dz * az, db = dx * bx + dz * bz, den = 1 - dot * dot;
            double s = a == 0 ? 0 : b == 0 || den < 1e-4 ? M.Clamp(da, -a, a) : M.Clamp((da - dot * db) / den, -a, a);
            double t = M.Clamp(s * dot - db, -b, b);
            s = M.Clamp(da + t * dot, -a, a);
            dx += bx * t - ax * s; dz += bz * t - az * s;
            return (a > 0 ? Barrel : m.U.T.Body) + (b > 0 ? Barrel : o.U.T.Body);
        }

        /// <summary>人和人不重疊。戰車重得多：人和馬擠上來，讓開的是他們。</summary>
        private void Separate()
        {
            bool flip = Tick % 2 != 0;      // 和 Turns 一樣輪流從兩頭算起
            for (int at = 0, all = Men.Count; at < all; at++)
            {
                Man m = Men[flip ? all - 1 - at : at];
                int id = m.Id;
                if (m.U.Calm) continue;
                double body = m.U.T.Body, mm = Heft(m);
                for (int i = -1; i <= 1; i++)
                    for (int j = -1; j <= 1; j++)
                    {
                        List<Man> c = Near(m.X + i * Cell, m.Z + j * Cell);
                        if (c == null) continue;
                        for (int k = 0; k < c.Count; k++)
                        {
                            Man o = c[k];
                            if (o.Id == id || o.Id < id != flip || Fort != null && (m.On != null || o.On != null || Split(m, o))) continue;
                            double dx = o.X - m.X, dz = o.Z - m.Z, q = dx * dx + dz * dz;
                            if (q > 23.04 || q == 0) continue;      // 23.04：兩輛戰車碰在一起的距離平方
                            double reach = body + o.U.T.Body;
                            if (Horse(m) || Horse(o)) 
                            {
                                double cx = dx, cz = dz, far = Math.Sqrt(q);
                                reach = Apart(m, o, ref dx, ref dz); q = dx * dx + dz * dz;
                                if (q < .01) { dx = cx / far * .1; dz = cz / far * .1; q = .01; }      // 兩匹馬交叉成十字，最近的距離是零，看不出該往哪邊推：照中心的方向分開
                            }
                            if (q > reach * reach) continue;
                            if (Fort != null && Squeeze(m.U, o.U))
                            {
                                // 側身讓路：只往牆的內外兩側讓，不會面對面卡住
                                double side = dz > .02 || dz >= -.02 && id % 2 == 0 ? 1 : -1, give = Math.Max(0, .45 - Math.Abs(dz)) * .25;
                                m.Z -= side * give; o.Z += side * give;
                                continue;
                            }
                            double d = Math.Sqrt(q);
                            // 站定的人擠一點沒關係，不要推來推去；擠過頭也只推開多出來的部分，不會彈開
                            double over = reach - d - (Horse(m) || Horse(o) ? .1 : m.Set && o.Set ? .3 : m.Set || o.Set ? .2 : 0);
                            if (over <= 0) continue;
                            bool ride = Horse(m) && Horse(o) && m.Set != o.Set;      // 走著的馬頂到站定的馬：全由走的那匹讓，不然會一直擠進去疊在一起
                            double p = over / d * (ride ? .8 : m.Set || o.Set ? .3 : .8), firm = ride ? 15 : 5, me = mm * (m.Set ? firm : 1), mo = Heft(o) * (o.Set ? firm : 1), pm = p * mo / (me + mo), po = p * me / (me + mo);      // 站定的人站得穩，讓開的是正在走的
                            m.X -= dx * pm; m.Z -= dz * pm; o.X += dx * po; o.Z += dz * po;
                        }
                    }
            }
        }

        /// <summary>打完把倖存者交回去，給之後的大地圖用。</summary>
        /// <summary>這一邊是下令撤退才輸的。</summary>
        public bool Fled(int side) { foreach (Unit u in Units) if (u.Side == side && u.Saved >= 0) return true; return false; }

        /// <summary>全軍撤退：立刻判負。沒被近身纏住的全數帶回，被纏住的帶回一半。當下就記住人數，收場那幾秒再打也不影響。</summary>
        public void Retreat(int side)
        {
            if (Won != null) return;
            foreach (Unit u in Units)
            {
                if (u.Side != side) continue;
                int held = 0;
                foreach (Man m in u.Men) if (m.Foe != null) held++;
                u.Saved = u.Men.Count - (held + 1) / 2;
            }
            Won = side == 1;
            Events.Add(new BattleEvent { Kind = EventKind.Over });
        }

        public List<UnitResult> Result(int side)
        {
            var list = new List<UnitResult>();
            foreach (Unit u in Everyone)
                if (u.Side == side)
                    list.Add(new UnitResult { Id = u.Id, Type = u.Type, Name = u.Name, General = u.General, Start = u.N0, Left = u.Saved >= 0 ? u.Saved : u.Men.Count, Routed = u.Rout, GeneralAlive = u.General != null && u.HasLead() });
            return list;
        }
    }
}
