using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core
{
    /// <summary>攻城的節奏：爬多快、門多厚、敵樓射多密、要佔多久。</summary>
    public static class Storm
    {
        // 爬梯每秒幾公尺、前後隔多遠；馬道上的間隔；架梯要幾秒；推著車，速度剩幾成
        public const double Climb = 1.5, Rung = 1.35, RampGap = 1.15, Raise = 6, Heavy = .75;
        // 衝車幾秒撞一下；門撐得住幾下；用兵器砍，一個人一秒抵幾下；要幾個人才推得動
        public const double Beat = 2.6, Chop = .007;
        public static readonly double[] Gate = { 0, 14, 22, 32 };
        /// <summary>各級城牆抵得上幾倍的兵力。自由攻城時守軍的軍費照這個減。</summary>
        public static readonly double[] Worth = { 1.3, 2, 2.1, 2.2 };
        public const int Hands = 6;
        // 敵樓幾秒放一輪箭、射多遠；垛口擋掉幾成從下面射上來的箭
        public const double Volley = 3.4, Reach = 80, Merlon = .45;
        // 旗臺：多近算佔住、至少幾個人、要守幾秒；時限
        public const double Square = 18, Seize = 45, Limit = 900;
        public const int Squad = 12;
        /// <summary>高低差超過這麼多，兵器搆不到，也不會互相推擠。</summary>
        public const double Level = 2.2;
        /// <summary>門開、關要幾秒。</summary>
        public const double Swing = 2.5;
    }

    /// <summary>城門。守方要過時自己會開；被撞破，或被攻方從裡面打開，就關不回去。</summary>
    public sealed class Gate
    {
        public readonly double Full;
        public double Hp;
        /// <summary>開了幾成。</summary>
        public double Open;
        public bool Seized;
        /// <summary>上一次挨撞是什麼時候。</summary>
        public double Struck = -99;
        internal double Want = -99;

        internal Gate(double full) { Full = Hp = full; }

        /// <summary>開著的門，平常沒有敵人時就是這樣。</summary>
        public static Gate Ajar() => new Gate(1) { Seized = true, Open = 1 };

        public bool Broken => Hp <= 0;
        /// <summary>誰都過得去。</summary>
        public bool Free => Broken || Seized || Open > .8;
    }

    /// <summary>雲梯車或衝車。</summary>
    public sealed class Engine
    {
        public bool Ram;
        public double X, Z, A;
        /// <summary>正在推的隊伍；沒有就是丟在原地，別隊可以接手。</summary>
        public Unit Crew;
        /// <summary>梯子立起幾成；撞木擺到哪裡，1 是撞上。</summary>
        public double Up, Swing;
        /// <summary>架好的梯子。</summary>
        public Stair Stair;
    }

    /// <summary>攻城：人怎麼上牆、過門，器械怎麼用，敵樓、旗臺和時限。沒有城的地圖完全不經過這裡。</summary>
    public sealed partial class Battle
    {
        /// <summary>正在攻防的城。一張天下裡會換，沒有敵軍靠近時是 null（看 Battle.Open）。</summary>
        public Fort Fort { get; private set; }
        public Gate Gate { get; private set; }
        public readonly List<Engine> Engines = new List<Engine>();
        /// <summary>馬道，和已經架好的雲梯。</summary>
        public Stair[] Ramps = Array.Empty<Stair>();
        public readonly List<Stair> Ladders = new List<Stair>();
        /// <summary>旗臺被攻方佔住幾成，滿了就破城。</summary>
        public double Hold;
        /// <summary>敵樓不放箭，測試用。</summary>
        internal bool Quiet { get; set; }
        private double[] volley;

        private double Walk => Fort.ZOf(-.1);      // 走道中線

        private static int Abreast(int n) => Math.Max(1, (n + 3) / 4);      // 牆上最多站四排

        private static readonly UnitType Bolter = Core.Units.Types["nu"];

        /// <summary>這個人、這一隊的陣形在哪裡。正在上牆的隊伍算在牆上，人還在下面。</summary>
        public Ward Place(Man m) => m.Up ? Ward.Wall : Fort.Beyond(m.X, m.Z) ? Ward.Out : Ward.In;
        public Ward Place(Unit u) => u.Up ? Ward.Wall : Fort.Beyond(u.X, u.Z) ? Ward.Out : Ward.In;

        private bool Attacks(Unit u) => u.Side != Fort.Holder;

        /// <summary>看得到、射得到：城外和城內的地面隔著牆，互相看不見。</summary>
        public bool Sees(Unit u, Unit v)
        {
            if (Fort == null) return true;
            Ward a = Place(u), b = Place(v);
            return a == b || a == Ward.Wall || b == Ward.Wall;
        }

        /// <summary>不用爬牆、不用過門就走得到。</summary>
        internal bool Beside(Unit u, Unit v) => Fort == null || Place(u) == Place(v);

        /// <summary>牆上窄：自己人要過去，站著的側身讓他們擠過。</summary>
        private static bool Squeeze(Unit u, Unit v)
        {
            return u != v && u.Up && v.Up && u.Side == v.Side && (Passing(u) || Passing(v));
        }

        private static bool Passing(Unit u) => u.Busy < 3 && u.Via == null && (u.Goal != null && Math.Abs(u.Goal.Value.X - u.X) > 1 || u.Foe != null && Math.Abs(u.Foe.Cx - u.Cx) > 14);

        /// <summary>兩個人一上一下，或隔著關上的門，誰也碰不到誰。</summary>
        private bool Split(Man m, Man o)
        {
            if (Fort == null) return false;
            if (Math.Abs(m.H - o.H) > Storm.Level) return true;
            return !Gate.Free && !m.Up && !o.Up && m.On == null && o.On == null && (Fort.O(m.Z) > Fort.Leaf) != (Fort.O(o.Z) > Fort.Leaf);
        }

        /* ---- 開戰前 ---- */

        /// <summary>整隊放到牆上，x 是中心。</summary>
        internal void Mount(Unit u, double x)
        {
            int n = u.Men.Count;
            if (!u.Up) u.Ground = u.Files;
            u.Up = true; u.Via = null; u.Files = Abreast(n); u.X = u.Cx = x; u.Z = u.Cz = Walk; u.A = Fort.Facing;
            for (int i = 0; i < n; i++)
            {
                Man m = u.Men[i];
                SlotPos(i, n, u.X, u.Z, u.A, u.Files, u.T, out m.X, out m.Z);
                m.Up = true; m.On = null; m.A = u.A;
                Ledge(ref m.X, ref m.Z);
                m.Px = m.X; m.Pz = m.Z; m.H = m.Ph = Fort.Top;
            }
        }

        /// <summary>整隊在地上。位置已經擺好，只更新高低。</summary>
        internal void Ground(Unit u)
        {
            u.Up = false; u.Via = null;
            foreach (Man m in u.Men) { m.Up = false; m.On = null; m.H = m.Ph = Map.Height(m.X, m.Z); }
        }

        /// <summary>陣形的定位點不能跑進牆裡；牆上的永遠在走道中間、朝城外。</summary>
        private void Pin(Unit u)
        {
            // 要經過別隊的時候走在他們的排和排之間
            if (u.Up) { u.X = M.Clamp(u.X, Fort.Mid - Fort.Edge + 8, Fort.Mid + Fort.Edge - 8); u.Z = Walk + (Passing(u) ? .5 : 0); u.A = Fort.Facing; }
            else if (u.Via == null) Fort.Clear(ref u.X, ref u.Z, 1, false);
        }

        /// <summary>人走完這一步以後，留在走道上、或從牆裡推出來。</summary>
        private void Within(Man m)
        {
            if (m.On != null) return;
            if (m.Up) { Ledge(ref m.X, ref m.Z); m.H = Fort.Top; } else Fort.Clear(ref m.X, ref m.Z, m.U.T.Body, !Gate.Free);
        }

        /// <summary>潰逃：車丟下，各走各的。</summary>
        private static void Scatter(Unit u)
        {
            u.Via = null; u.Breach = u.Second = false; u.Hook = null; u.Pool.Clear();
            Drop(u);
            foreach (Man m in u.Men) m.Next = false;
        }

        /// <summary>逃過又重整：人多的那一邊就是陣形在的地方。</summary>
        private void Gather(Unit u)
        {
            int up = 0;
            foreach (Man m in u.Men) if (m.Up) up++;
            u.Via = null; u.Up = up * 2 > u.Men.Count;
            if (u.Up) { u.Ground = u.Files; u.Files = Abreast(u.Men.Count); u.A = Fort.Facing; }
        }

        /// <summary>器械配給攻方的步兵：衝車給甲最厚的，雲梯給其他的，一隊一架。多出來的停在陣前，誰都可以去推。</summary>
        private void Yard()
        {
            List<Unit> crews = Units.Where(u => Attacks(u) && !u.T.Cav && !u.T.Archer && u.General == null).ToList();
            int spare = 0;
            void Add(bool ram, Unit u)
            {
                var e = new Engine { Ram = ram, Crew = u, A = -Fort.Facing };
                if (u != null) { u.Engine = e; Lead(u, e, out e.X, out e.Z); crews.Remove(u); }
                else { e.X = Fort.Gate + (spare++ % 2 == 0 ? 1 : -1) * (14 + spare * 3); e.Z = Fort.ZOf(Fort.Start - 10); }
                Engines.Add(e);
            }
            for (int i = 0; i < Sc.Rams; i++) Add(true, crews.OrderByDescending(u => u.T.Armor).ThenBy(u => Math.Abs(u.X - Fort.Gate)).FirstOrDefault());
            for (int i = 0; i < Sc.Ladders; i++) Add(false, crews.OrderBy(u => u.Z * Fort.Out).ThenByDescending(u => u.T.Armor).FirstOrDefault());
            Ramps = Fort.Ramps.Select(r => r.Copy()).ToArray();
            volley = Fort.Towers.Select(_ => 2 + random() * Storm.Volley).ToArray();
        }

        /// <summary>車在推車的隊伍前面多遠的地方。</summary>
        private static void Lead(Unit u, Engine e, out double x, out double z)
        {
            double k = Deep(u, u.Files) + (e.Ram ? 4.4 : 4);
            x = u.X + M.Cos(u.A) * k; z = u.Z + M.Sin(u.A) * k;
        }

        /// <summary>陣形從中心到前緣。</summary>
        private static double Deep(Unit u, int files) => (Math.Ceiling(Math.Max(1, u.Men.Count) / (double)Math.Max(1, files)) - 1) / 2 * u.T.Deep + .5;

        /* ---- 命令 ---- */

        /// <summary>目的地在牆上就站到走道中間、面朝城外；車騎上不去，停在牆邊；落在牆裡、房子裡就推出來。</summary>
        private void Settle(Unit u, ref double x, ref double z, ref double? a, ref int files)
        {
            u.Breach = u.Second = false; u.Hook = null;
            Ward w = Fort.At(x, z);
            double o = Fort.O(z);
            if (Fort.InDoor(x) && Math.Abs(o) < Fort.Block) w = u.T.Cav ? Place(u) : u.Up || !Attacks(u) ? Ward.Wall : Place(u);
            if (w == Ward.Wall && !u.T.Cav)
            {
                if (Fort.InDoor(x)) x = Fort.Gate + (x < Fort.Gate ? -1 : 1) * (Fort.Door + .5);
                z = Walk; a = Fort.Facing; files = u.Up ? Abreast(u.Men.Count) : 0;
                return;
            }
            if (w == Ward.Wall) w = Place(u) == Ward.Out ? Ward.Out : Ward.In;
            Orders.Size(u, files > 0 ? files : u.Up && u.Ground > 0 ? u.Ground : u.Files, out double wide, out double deep);
            double off = a == null ? deep : Math.Abs(M.Sin(a.Value)) * deep + Math.Abs(M.Cos(a.Value)) * wide;
            if (Fort.Alone && w == Ward.Out && (o < 0 || x < Fort.West || x > Fort.East)) { Fort.Clear(ref x, ref z, off + 2, false); return; }      // 城的旁邊和背後
            if (!Fort.InDoor(x) || Math.Abs(o) > Fort.Block + 1) o = (w == Ward.Out ? 1 : -1) * Math.Max(Math.Abs(o), Fort.Half + 1.5 + off);
            z = Fort.ZOf(o);
            if (w == Ward.In) Fort.Clear(ref x, ref z, 3, false);
        }

        /// <summary>攻城門：有衝車就撞，沒有就用兵器砍；已經在裡面就把門打開。</summary>
        public void OrderBreach(Unit u, bool run = false)
        {
            if (Fort == null || u.Rout || !Attacks(u)) return;
            if (Gate.Free || u.T.Cav || u.T.Archer && u.Ammo > 0) { OrderMove(u, Fort.Gate, Fort.ZOf(Place(u) == Ward.Out ? 30 : -30), null, 0, false, run); return; }
            if (Place(u) != Ward.Out)
            {
                OrderMove(u, Fort.Gate, Fort.ZOf(-(Fort.Block + 1 + Deep(u, 8))), Fort.Facing, 8, false, run);
                u.Breach = true;
                return;
            }
            if (Battered(u))
            {
                // 別隊正推著衝車來：門前只站得下一隊，在後面等，門破了跟著衝，那一隊垮了就接手
                OrderMove(u, Fort.Gate + (u.X < Fort.Gate ? -1 : 1) * 14, Fort.ZOf(Aside + Deep(u, u.Files)), -Fort.Facing, 0, false, run);
                u.Second = true;
                return;
            }
            if (u.Engine == null || !u.Engine.Ram)
            {
                Engine ram = Engines.Where(e => e.Ram && e.Crew == null && M.Hyp(e.X - u.Cx, e.Z - u.Cz) < 120).OrderBy(e => M.Hyp(e.X - u.Cx, e.Z - u.Cz)).FirstOrDefault();
                Drop(u);
                if (ram != null) { ram.Crew = u; u.Engine = ram; }
            }
            int files = u.Engine != null ? Math.Min(11, u.Men.Count) : 5;
            double o = Fort.Leaf + (u.Engine != null ? 4.2 + 4.4 : .7) + Deep(u, files);
            OrderMove(u, Fort.Gate, Fort.ZOf(o), -Fort.Facing, files, false, run);
            u.Breach = true; u.Goal = new Goal(Fort.Gate, Fort.ZOf(o), -Fort.Facing);
        }

        /// <summary>門前等的人離牆多遠；等雲梯的人離牆多遠。</summary>
        private const double Aside = 44;

        /// <summary>有別隊正推著衝車攻門。</summary>
        private bool Battered(Unit u) => Engines.Any(e => e.Ram && e.Crew != null && e.Crew != u && e.Crew.Live && e.Crew.Breach);

        /// <summary>放下正在推的車。</summary>
        private static void Drop(Unit u)
        {
            if (u.Engine != null && u.Engine.Crew == u) u.Engine.Crew = null;
            u.Engine = null;
        }

        /* ---- 一隊怎麼換地方 ---- */

        /// <summary>這道命令要去三個地方的哪一個。弓弩看得到對手就不必換地方，看不到就上牆。</summary>
        private Ward Goes(Unit u)
        {
            if (u.Foe == null) return u.Goal != null ? Fort.At(u.Goal.Value.X, u.Goal.Value.Z) : Place(u);
            if (u.T.Range > 0 && u.Ammo > 0 && !u.T.SideArm) return Sees(u, u.Foe) ? Place(u) : Ward.Wall;
            return Place(u.Foe);
        }

        /// <summary>幾成的人已經到了陣形那邊。</summary>
        private double Across(Unit u)
        {
            int k = 0;
            Ward at = Place(u);
            foreach (Man m in u.Men) if (m.On == null && Place(m) == at) k++;
            return k / (double)Math.Max(1, u.Men.Count);
        }

        /// <summary>這條路接不接得起這兩個地方。</summary>
        private static bool Joins(Stair s, Ward a, Ward b) => a != b && (a == Ward.Wall || b == Ward.Wall) && (s.Ladder ? a == Ward.Out || b == Ward.Out : a == Ward.In || b == Ward.In);

        private bool Stay(Unit u, ref double gx, ref double gz) { gx = u.X; gz = u.Z; return true; }

        /// <summary>要換地方就先走到通道口（改寫 gx、gz，傳回 true）；到了就列隊，一個接一個過去。</summary>
        private bool Route(Unit u, ref double gx, ref double gz)
        {
            Ward at = Place(u), to = Goes(u);
            if (u.Via != null)
            {
                double k = Across(u);
                if (to != at && Joins(u.Via, at, to)) return Begin(u, u.Via, ref gx, ref gz);      // 走到一半改變主意，原路回去
                if (k >= (to == at ? 1 : .85)) { u.Via = null; AssignSlots(u); }
                else if (to != at || k < .3 || u.Busy > 2) return Stay(u, ref gx, ref gz);      // 還沒過完，或上面正在打，先站住
            }
            if (at == to)
            {
                if (at == Ward.Wall) { gz = Walk; return false; }
                double o = Fort.O(u.Z);
                if (Fort.InDoor(u.X) && Math.Abs(o) < Fort.Block + 3 && !u.Breach) { gx = Fort.Gate; gz = Fort.ZOf(Math.Sign(o) * (Fort.Block + 4)); return true; }      // 先走出門洞再轉彎
                return at == Ward.In && Corner(u.X, u.Z, ref gx, ref gz);
            }
            bool storm = Attacks(u);
            if (at == Ward.Out)
            {
                if (!storm || Gate.Free && (to == Ward.In || u.T.Cav)) return Through(u, ref gx, ref gz);
                if (!u.T.Cav && Scale(u, ref gx, ref gz)) return true;
                if (Gate.Free) return Through(u, ref gx, ref gz);
                // 雲梯還在路上：跟在後面等，架好了就爬
                double hx = gx;
                Engine cart = Engines.Where(c => !c.Ram && c.Stair == null && c.Crew != null && c.Crew != u && c.Crew.Live).OrderBy(c => Math.Abs(c.X - u.X) + Math.Abs(c.X - hx) * .7).FirstOrDefault();
                if (!u.T.Cav && cart != null && !(u.T.Archer && u.Ammo > 0)) { gx = cart.Crew.Hook ?? cart.X; gz = Fort.ZOf(Math.Max(Aside, Fort.O(cart.Z) + 22) + Deep(u, u.Files)); return true; }
                if (!u.T.Cav && !(u.T.Archer && u.Ammo > 0) && Battered(u)) { gx = Fort.Gate + (u.X < Fort.Gate ? -1 : 1) * 14; gz = Fort.ZOf(Aside + Deep(u, u.Files)); return true; }
                // 沒有梯子，門也還關著：步兵去攻門，其他的在門外等
                if (!u.T.Cav && !(u.T.Archer && u.Ammo > 0)) { Unit f = u.Foe; OrderBreach(u, u.Run); gx = u.Goal.Value.X; gz = u.Goal.Value.Z; return true; }
                if (Math.Abs(Fort.O(u.Z)) < 34 && Math.Abs(u.X - Fort.Gate) < 30) return Stay(u, ref gx, ref gz);
                gx = Fort.Gate; gz = Fort.ZOf(32); return true;
            }
            if (at == Ward.In && to == Ward.Out) return Through(u, ref gx, ref gz);
            if (u.T.Cav) return Stay(u, ref gx, ref gz);      // 車騎不上牆
            Stair s = storm && at == Ward.Wall && to == Ward.Out ? Closest(Ladders, u.X, gx) : null;
            return Line(u, s ?? Closest(Ramps, u.X, gx), ref gx, ref gz);
        }

        /// <summary>順路的那一條。</summary>
        private static Stair Closest(IEnumerable<Stair> all, double x, double gx)
        {
            Stair best = null;
            double least = 1e9;
            foreach (Stair s in all) { double way = Math.Abs(s.X - x) + Math.Abs(s.X - gx) * .7; if (way < least) { least = way; best = s; } }
            return best;
        }

        /// <summary>走城門：先到門前，再直直過去。守方走近了門會開。</summary>
        private bool Through(Unit u, ref double gx, ref double gz)
        {
            double o = Fort.O(u.Z), side = Fort.Beyond(u.X, u.Z) ? 1 : -1;
            if (!Attacks(u) && Math.Abs(u.X - Fort.Gate) < 20 && Math.Abs(o) < 30) Gate.Want = T;
            bool lined = Math.Abs(u.X - Fort.Gate) < 1.5 && Math.Abs(o) < Fort.Block + 6;
            if (lined && !Gate.Free) return Stay(u, ref gx, ref gz);
            if (!lined && side < 0 && Corner(u.X, u.Z, ref gx, ref gz)) return true;
            gx = Fort.Gate; gz = Fort.ZOf((lined ? -side : side) * (Fort.Block + 5));
            return true;
        }

        /// <summary>城內從馬路轉進廣場，或從廣場轉回馬路，要繞過民居的轉角。</summary>
        private bool Corner(double x, double z, ref double gx, ref double gz)
        {
            double o = Fort.O(z), go = Fort.O(gz), line = -(Fort.Half + Fort.Street) + 1;
            double mid = Fort.Mid;
            bool side = Math.Abs(x - mid) > Fort.Plaza - 2, goal = Math.Abs(gx - mid) > Fort.Plaza - 2;
            if (!(side && go < line && o > line - 2) && !(goal && o < line)) return false;
            double way = Math.Sign((side ? x : gx) - mid);
            if (side && go < line) { gx = mid + way * (Fort.Plaza - 8); gz = Fort.ZOf(-(Fort.Half + Fort.Street * .6)); return Math.Abs(x - gx) > 1; }
            gx = mid + way * (Fort.Plaza - 8); gz = Fort.ZOf(-(Fort.Half + Fort.Street * .6));
            return true;
        }

        /// <summary>用雲梯上牆：自己有車就推去架，沒有就用最近一架架好的，或去接手丟在路上的車。一架都沒有就傳回 false。</summary>
        private bool Scale(Unit u, ref double gx, ref double gz)
        {
            Engine e = u.Engine;
            if (e == null || e.Ram || e.Stair != null)
            {
                Stair s = Closest(Ladders, u.X, gx);
                Engine cart = Engines.Where(c => !c.Ram && c.Crew == null && c.Stair == null).OrderBy(c => M.Hyp(c.X - u.X, c.Z - u.Z)).FirstOrDefault();
                if (cart == null || s != null && Math.Abs(s.X - u.X) < M.Hyp(cart.X - u.X, cart.Z - u.Z) + 40) return s != null && Line(u, s, ref gx, ref gz);
                if (!Near2(cart.X - u.Cx, cart.Z - u.Cz, 12)) { gx = cart.X; gz = cart.Z; return true; }
                Drop(u);
                cart.Crew = u; u.Engine = e = cart; u.Hook = null;
            }
            double x = u.Hook ?? (u.Hook = Berth(u, gx)).Value, want = Fort.CartAt + 4 + Deep(u, u.Files);
            gx = x; gz = Fort.ZOf(Math.Abs(u.X - x) > 1.5 ? want + 12 : want);      // 先走到正前方，再直直推上去
            if (!Near2(u.X - gx, u.Z - gz, .8)) return true;
            Steer(u, -Fort.Facing);
            if (!Near2(e.X - x, e.Z - Fort.ZOf(Fort.CartAt), .5)) return true;
            e.Up = Math.Min(1, e.Up + Dt / Storm.Raise);
            if (e.Up < 1) return true;
            e.X = x; e.Z = Fort.ZOf(Fort.CartAt); e.A = -Fort.Facing;
            Ladders.Add(e.Stair = Fort.Lean(x));
            u.Engine = null; e.Crew = null;
            return Line(u, e.Stair, ref gx, ref gz);
        }

        /// <summary>雲梯要架在哪裡：離要去的地方最近，又不和別架雲梯擠在一起。</summary>
        private double Berth(Unit u, double x)
        {
            double best = Fort.Hook(x), least = 1e9;
            for (double d = -60; d <= 60; d += 1)
            {
                double at = Fort.Hook(x + d);
                bool free = true;
                foreach (Stair s in Ladders) if (Math.Abs(s.X - at) < 7) free = false;
                foreach (Unit v in Units) if (v != u && v.Hook != null && v.Engine != null && Math.Abs(v.Hook.Value - at) < 14) free = false;
                if (free && Math.Abs(at - x) < least) { least = Math.Abs(at - x); best = at; }
            }
            return best;
        }

        /// <summary>走到通道口旁邊列隊，到了就開始過。</summary>
        private bool Line(Unit u, Stair s, ref double gx, ref double gz)
        {
            Goal g = Stage(u, s, !u.Up, u.Files);
            if (!Near2(u.X - g.X, u.Z - g.Z, 1)) { gx = g.X; gz = g.Z; if (!u.Up && !s.Ladder) Corner(u.X, u.Z, ref gx, ref gz); return true; }
            return Begin(u, s, ref gx, ref gz);
        }

        /// <summary>在通道的下面（low）或上面列隊的位置。</summary>
        private Goal Stage(Unit u, Stair s, bool low, int files)
        {
            if (!low) return new Goal(s.X, Walk, Fort.Facing);
            (double fx, double fz) = s.Foot;
            double deep = Deep(u, files);
            return s.Ladder ? new Goal(fx, Fort.ZOf(Fort.O(fz) + 1.5 + deep), -Fort.Facing) : new Goal(fx, Fort.ZOf(-(Fort.RampOut + 1.5 + deep)), Fort.Facing);
        }

        /// <summary>開始過：陣形先移到另一頭，人在這一頭照隊形等，輪到的才去。</summary>
        private bool Begin(Unit u, Stair s, ref double gx, ref double gz)
        {
            bool low = !u.Up;      // 現在在下面
            u.Waits = u.Files; u.Side0 = Stage(u, s, low, u.Files); u.Via = s;
            u.Up = low;
            if (low) { u.Ground = u.Files; u.Files = Abreast(u.Men.Count); } else u.Files = Math.Min(u.Ground > 0 ? u.Ground : 11, u.Men.Count);
            Goal g = Stage(u, s, !low, u.Files);
            u.X = gx = g.X; u.Z = gz = g.Z; u.A = g.A;
            u.Pool.Clear();
            foreach (Man m in u.Men) { m.Next = false; m.Spot = -1; if (m.On == null && Place(m) != Place(u)) u.Pool.Add(m); }
            u.Pool = Ranks(u.Pool, u.Side0.A, u.Waits);
            u.Row = u.Pool.Count;
            for (int i = 0; i < u.Row; i++) u.Pool[i].Spot = i;
            return true;
        }

        /* ---- 一個人怎麼過去 ---- */

        /// <summary>
        /// 叫下一批人去走。在下面等的，最前排最長的那一路先去，同一路後面的往前補，隊伍從後面慢慢變短；
        /// 在牆上等的，離通道近的先去，其他人不動。
        /// </summary>
        private void Call(Unit u)
        {
            Ward to = Place(u);
            List<Man> q = u.Pool;
            int due = 0;
            foreach (Man m in u.Men)
            {
                if (m.Next) due++;
                else if (m.Spot < 0 && m.On == null && Place(m) != to) { m.Spot = q.Count; q.Add(m); }      // 從別條路回來的，排到最後
            }
            bool below = u.Up;
            void Leave(int k) { q[k].Spot = -1; if (below) StepUp(q, u.Waits, k); else q.RemoveAt(k); }
            for (int k = q.Count - 1; k >= 0; k--) if (q[k].Hp <= 0 || q[k].Gone || q[k].On != null || Place(q[k]) == to) Leave(k);
            for (; due < u.Via.Lanes * 2 && q.Count > 0; due++)
            {
                int k = (q.Count - 1) % u.Waits;
                if (!below) { double least = 1e9; for (int i = 0; i < q.Count; i++) { double d = Math.Abs(q[i].X - u.Via.X); if (d < least) { least = d; k = i; } } }
                q[k].Next = true;
                Leave(k);
            }
            if (!below) return;
            u.Row = q.Count;
            for (int i = 0; i < q.Count; i++) q[i].Spot = i;
        }

        /// <summary>過到另一頭了：站到離通道最遠的空位，把路口讓給後面的人。</summary>
        private void Stand(Man m)
        {
            Unit u = m.U;
            Ward to = Place(u);
            m.Spot = -1;
            if (u.Via == null || Place(m) != to) return;
            int n = u.Men.Count, at = u.Men.IndexOf(m), best = at;
            double far = -1;
            for (int k = 0; k < n; k++)
            {
                Man o = u.Men[k];
                if (o != m && o.On == null && Place(o) == to) continue;      // 有人站了
                SlotPos(k, n, u.X, u.Z, u.A, u.Files, u.T, out double x, out double z);
                double d = (x - m.X) * (x - m.X) + (z - m.Z) * (z - m.Z);
                if (d > far) { far = d; best = k; }
            }
            u.Men[at] = u.Men[best]; u.Men[best] = m;
        }

        /// <summary>人和陣形不在同一個地方：往通道走。傳回 true 表示已經踏上去了，這一步不用再走。</summary>
        private bool Pass(Man m, Unit u, ref double tx, ref double tz)
        {
            Ward at = Place(m), to = Place(u);
            if (u.Via != null && Joins(u.Via, at, to))
            {
                if (m.Next) return Enter(m, u.Via, ref tx, ref tz);
                SlotPos(Math.Max(0, m.Spot), Math.Max(1, u.Row), u.Side0.X, u.Side0.Z, u.Side0.A, u.Waits, u.T, out tx, out tz);
                return false;
            }
            Stair s = Way(m, at, to);
            if (s != null) return Enter(m, s, ref tx, ref tz);
            Gateway(m, at, ref tx, ref tz);
            return false;
        }

        /// <summary>落單的人走哪一條：要經過牆就找最近的梯子或馬道，傳回 null 是走城門。</summary>
        private Stair Way(Man m, Ward at, Ward to)
        {
            bool storm = Attacks(m.U);
            if (at == Ward.Out) return storm && !Gate.Free || storm && to == Ward.Wall ? Closest(Ladders, m.X, m.X) : null;
            if (at == Ward.In) return to == Ward.Wall ? Closest(Ramps, m.X, m.X) : null;
            return (storm && to == Ward.Out ? Closest(Ladders, m.X, m.X) : null) ?? Closest(Ramps, m.X, m.X);
        }

        private bool Enter(Man m, Stair s, ref double tx, ref double tz)
        {
            (double x, double z) = m.Up ? s.Top : s.Foot;
            tx = x; tz = z;
            if (!Near2(m.X - x, m.Z - z, .9)) return false;
            int dir = m.Up ? -1 : 1;
            double at = dir > 0 ? 0 : s.Long, gap = s.Ladder ? Storm.Rung : Storm.RampGap;
            for (int lane = 0; lane < s.Lanes; lane++)
            {
                bool free = true;
                foreach (Man o in s.On) if (Math.Abs(o.Step - at) < gap && (o.U.Side != m.U.Side || o.Lane == lane && o.Dir == dir)) { free = false; break; }
                if (!free) continue;
                m.On = s; m.Step = at; m.Dir = dir; m.Lane = lane; m.Foe = null; m.Set = m.Next = false;
                s.On.Add(m);
                return true;
            }
            return false;
        }

        /// <summary>過城門：先對準門洞，再直直走過去。門還關著就在門前等。</summary>
        private void Gateway(Man m, Ward at, ref double tx, ref double tz)
        {
            double o = Fort.O(m.Z), side = at == Ward.Out ? 1 : -1, lane = Fort.Gate + (m.U.T.Big ? 0 : m.U.T.Cav ? (m.Id % 3 - 1) * 1.7 : (m.Id * 7 % 5 - 2) * 1.05);
            bool lined = Math.Abs(m.X - Fort.Gate) < Fort.Door - m.U.T.Body * .5 && Math.Abs(o) < Fort.Block + 3;
            if (!Attacks(m.U) && Math.Abs(m.X - Fort.Gate) < 14 && Math.Abs(o) < 18) Gate.Want = T;
            tx = lane; tz = Fort.ZOf(lined && Gate.Free ? -side * (Fort.Block + 3) : side * (Fort.Block + 1.5));
            if (at == Ward.In) Corner(m.X, m.Z, ref tx, ref tz);
        }

        /// <summary>站位要在能站的地方：牆上的在走道裡，地上的在牆外、不在房子裡。</summary>
        private void Fit(Man m, ref double tx, ref double tz)
        {
            if (m.Up) { Ledge(ref tx, ref tz); return; }
            bool free = Gate.Free;
            if (Fort.O(tz) > 0 != Fort.O(m.Z) > 0 && !(free && Fort.InDoor(tx))) tz = Fort.ZOf(Fort.O(m.Z) > 0 ? .1 : -.1);
            Fort.Clear(ref tx, ref tz, m.U.T.Body, !free);
        }

        private void Ledge(ref double x, ref double z)
        {
            x = M.Clamp(x, Fort.Mid - Fort.Edge, Fort.Mid + Fort.Edge);
            z = Fort.ZOf(M.Clamp(Fort.O(z), Fort.WalkIn + .35, Fort.WalkOut - .35));
        }

        /// <summary>梯子上、馬道上的一步：前面有自己人就跟著，碰到敵人就打，到頂了就跨上牆。</summary>
        private void Ride(Man m)
        {
            Unit u = m.U;
            Stair s = m.On;
            bool storm = Attacks(u);
            Ward to = u.Rout ? storm ? Ward.Out : Ward.In : Place(u);
            m.Dir = to == Ward.Wall || s.Ladder && to == Ward.In ? 1 : -1;
            double gap = s.Ladder ? Storm.Rung : Storm.RampGap, free = 1e9;
            Man foe = null;
            foreach (Man o in s.On)
            {
                if (o == m) continue;
                double d = (o.Step - m.Step) * m.Dir;
                if (o.U.Side != u.Side) { if (!o.U.Rout && Math.Abs(d) < u.T.Reach) foe = o; if (d > 0) free = Math.Min(free, d - 1); }
                else if (o.Lane == m.Lane && (o.Dir == m.Dir ? d > 0 || d == 0 && o.Id < m.Id : false)) free = Math.Min(free, d - gap);
            }
            if (foe != null) m.Foe = foe;
            else if ((m.Id + Tick) % 7 == 0) m.Foe = u.Rout ? null : FindFoe(m, u.T.Reach);      // 到了梯頂，搆得到牆上的人
            if (m.Foe != null && (m.Foe.Hp <= 0 || m.Foe.Gone)) m.Foe = null;
            if (m.Foe != null && m.Cd <= 0 && Near2(m.Foe.X - m.X, m.Foe.Z - m.Z, u.T.Reach + .3)) Strike(m, m.Foe, false);
            double v = s.Ladder ? Storm.Climb : Math.Min(3.2, u.T.Speed * (u.Running || u.Rout ? .75 : .5));
            m.Step += M.Clamp(free, 0, v * Dt) * m.Dir;
            bool top = m.Step >= s.Long && m.Dir > 0, foot = m.Step <= 0 && m.Dir < 0;
            s.At(m.Step, out double x, out double z, out double h);
            double side = (m.Lane - (s.Lanes - 1) / 2.0) * .85;
            if (s.Ladder) { m.X = x + side; m.Z = z; } else { m.X = x; m.Z = z + side; }
            m.H = h;
            double face = s.Ladder ? -Fort.Facing : M.Atan2(0, s.X - s.Path[0].X) + (m.Dir < 0 ? Math.PI : 0);
            Turn(m, m.Foe != null ? M.Atan2(m.Foe.Z - m.Z, m.Foe.X - m.X) : face);
            if (!top && !foot) return;
            s.On.Remove(m); m.On = null; m.Up = top;
            if (!u.Rout) Stand(m);
        }

        /// <summary>潰逃：攻方往城外跑，守方往城裡跑。不在那一邊的先找梯子、馬道或城門。</summary>
        private void Flee(Man m)
        {
            Unit u = m.U;
            bool storm = Attacks(u);
            Ward at = Place(m), to = storm ? Ward.Out : Ward.In;
            double tx = m.X, tz = m.Z;
            m.Foe = null;
            if (at != to)
            {
                Stair s = Way(m, at, to);
                if (s != null) { if (Enter(m, s, ref tx, ref tz)) return; } else Gateway(m, at, ref tx, ref tz);
            }
            else if (storm) tz = Fort.ZOf(Fort.O(m.Z) + 9);
            else { tx = M.Clamp(m.X, Fort.Mid - Fort.Plaza + 6, Fort.Mid + Fort.Plaza - 6); tz = Fort.ZOf(Fort.O(m.Z) - 9); Corner(m.X, m.Z, ref tx, ref tz); }
            Fit(m, ref tx, ref tz);
            if (!m.Up) Map.Around(m.X, m.Z, ref tx, ref tz, u.T.Body);
            Turn(m, M.Atan2(tz - m.Z, tx - m.X));
            MoveMan(m, tx, tz, u.T.Speed * 1.15, m.Up);
        }

        /* ---- 器械、城門、敵樓、旗臺 ---- */

        private void StepSiege()
        {
            foreach (Engine e in Engines) if (e.Stair == null) Push(e);
            foreach (Unit u in Units) if (u.Breach && u.Live && u.Goal == null) Batter(u);
            if (Tick % 15 == 0)
                foreach (Unit u in Units)
                {
                    if (!u.Live || u.T.Cav || !Attacks(u) || Place(u) != Ward.Out || u.Via != null) continue;
                    if (u.Second && u.Foe == null && u.Busy < 3)
                    {
                        if (Gate.Free) { u.Second = false; OrderMove(u, Fort.Gate, Fort.ZOf(-34), -Fort.Facing, 0, false, u.Run); }
                        else if (!Battered(u)) OrderBreach(u, u.Run);
                    }
                    else if (u.Breach && (u.Engine == null || !u.Engine.Ram) && Battered(u) && u.Busy < 3) OrderBreach(u, u.Run);      // 用兵器砍門的讓開
                }
            StepGate();
            if (!Quiet) Towers();
            if (Tick % 10 == 0) Square();
            if (Won == null && Sc.Limit > 0 && T >= Sc.Limit) Win(Fort.Holder);
        }

        private void Win(int side)
        {
            if (Open) { Fallen = true; return; }
            Won = side == 0;
            Events.Add(new BattleEvent { Kind = EventKind.Over });
        }

        /// <summary>車跟著推的人走；人散了、走遠了就留在原地。</summary>
        private void Push(Engine e)
        {
            Unit u = e.Crew;
            if (u == null) { e.Swing = 0; return; }
            if (!u.Live || u.Engine != e || u.Up || !Near2(e.X - u.Cx, e.Z - u.Cz, 40)) { e.Crew = null; if (u.Engine == e) u.Engine = null; return; }
            Lead(u, e, out double x, out double z);
            double near = e.Ram && Math.Abs(x - Fort.Gate) < 1.5 ? Fort.Leaf + 4.2 : e.Ram ? Fort.Block + 4.5 : Fort.CartAt;
            z = Fort.ZOf(Math.Max(near, Fort.O(z)));
            double dx = x - e.X, dz = z - e.Z, d = M.Hyp(dx, dz), v = Math.Min(d, u.T.Speed * .8 * Dt);
            if (d > .01) { e.X += dx / d * v; e.Z += dz / d * v; }
            e.A += M.Clamp(M.AngDiff(u.A - e.A), -.9 * Dt, .9 * Dt);
        }

        /// <summary>奉命攻門的隊伍到了門前：撞，或砍。</summary>
        private void Batter(Unit u)
        {
            if (Gate.Free)
            {
                // 門破了還站在門口只會挨射：丟下衝車衝進去
                u.Breach = false;
                if (Place(u) == Ward.Out && u.Foe == null) { Drop(u); OrderMove(u, Fort.Gate, Fort.ZOf(-34), -Fort.Facing, 0, false, u.Run); }
                return;
            }
            if (Place(u) != Ward.Out) return;      // 從裡面開門看 StepGate
            Engine e = u.Engine;
            if (e != null && e.Ram)
            {
                int hands = 0;
                foreach (Man m in u.Men) if (m.Foe == null && Near2(m.X - e.X, m.Z - e.Z, 9)) hands++;
                if (hands < Storm.Hands || !Near2(e.X - Fort.Gate, e.Z - Fort.ZOf(Fort.Leaf + 4.2), .6)) { e.Swing = 0; return; }
                e.Swing += Dt / Storm.Beat;
                if (e.Swing < 1) return;
                e.Swing = 0;
                Struck(1);
                return;
            }
            int n = 0;
            foreach (Man m in u.Men)
            {
                if (m.Foe != null || !Fort.InDoor(m.X) || Fort.O(m.Z) - Fort.Leaf > 2.1) continue;
                n++;
                if (m.Cd <= 0) { m.Swing = 1; m.Cd = Pace.Swing * u.T.Swing * (.8 + random() * .4); Events.Add(new BattleEvent { Kind = EventKind.Parry, X = m.X, Z = m.Z, H = m.H, U = u, By = u }); }
            }
            Gate.Hp -= n * Storm.Chop * Dt;
            if (Gate.Broken) Struck(0);
        }

        private void Struck(double k)
        {
            Gate.Hp -= k; Gate.Struck = T;
            Events.Add(new BattleEvent { Kind = Gate.Broken ? EventKind.Breach : EventKind.Ram, X = Fort.Gate, Z = Fort.ZOf(Fort.Leaf), H = 1.5 });
        }

        /// <summary>門開門關，和攻方有沒有從裡面摸到門邊。</summary>
        private void StepGate()
        {
            if (Gate.Broken) { Gate.Open = 1; return; }
            if (Tick % 5 == 0)
            {
                int inside = 0, guard = 0;
                foreach (Man m in Men)
                {
                    if (m.Up || m.On != null || m.U.Rout && !Attacks(m.U) || Math.Abs(m.X - Fort.Gate) > 12) continue;
                    double o = Fort.O(m.Z);
                    if (Math.Abs(o) < Fort.Block + .6 && Math.Abs(m.X - Fort.Gate) < Fort.Door && Gate.Open > 0) Gate.Want = Math.Max(Gate.Want, T - 1.5);      // 還有人在門洞裡，不能關
                    if (o > 0 || o < -14) continue;
                    if (!Attacks(m.U)) guard++; else if (Math.Abs(m.X - Fort.Gate) < 7 && o > -(Fort.Block + 6)) inside++;
                }
                if (!Gate.Seized && inside > 4 && inside > guard * 2) { Gate.Seized = true; Events.Add(new BattleEvent { Kind = EventKind.Breach, X = Fort.Gate, Z = Fort.ZOf(Fort.Leaf), H = 1.5, Order = true }); }
            }
            bool open = Gate.Seized || T - Gate.Want < 2.5;
            Gate.Open = M.Clamp(Gate.Open + (open ? Dt : -Dt) / Storm.Swing, 0, 1);
        }

        /// <summary>這座敵樓還在守方手上：旁邊的牆頭沒有被攻方佔住。</summary>
        public bool Held(double x)
        {
            int a = 0, d = 0;
            foreach (Man m in Men) if (m.Up && !m.U.Rout && Math.Abs(m.X - x) < 9) { if (Attacks(m.U)) a++; else d++; }
            return a <= d;
        }

        private void Towers()
        {
            for (int i = 0; i < Fort.Towers.Length; i++)
            {
                double x = Fort.Towers[i], z = Fort.ZOf(4);
                if (Math.Abs(x - Fort.Mid) > Fort.Edge || T < volley[i]) continue;
                volley[i] = T + Storm.Volley * (.85 + random() * .3);
                Unit best = null;
                double least = Storm.Reach;
                foreach (Unit u in Units)
                {
                    if (!Attacks(u) || !u.Live || Place(u) == Ward.In) continue;
                    double d = M.Hyp(u.Cx - x, u.Cz - z);
                    if (d < least) { least = d; best = u; }
                }
                if (best == null || !Held(x)) continue;
                for (int k = 0; k <= Fort.Level; k++) Loose(best.Men[(int)(random() * best.Men.Count)], x + (random() - .5) * 6, z, Fort.Top + 5, Fort.Holder, "nu", Bolter);
            }
        }

        /// <summary>攻方在旗臺邊的人夠多、守方不到三分之一，就一直累積；不然慢慢退回去。</summary>
        private void Square()
        {
            int a = 0, d = 0;
            foreach (Man m in Men) if (!m.U.Rout && !m.Up && m.On == null && Near2(m.X - Fort.FlagX, m.Z - Fort.FlagZ, Storm.Square)) { if (Attacks(m.U)) a++; else d++; }
            Hold = M.Clamp(Hold + (a >= Storm.Squad && d * 3 < a ? 1 : -.5) * 10 * Dt / Storm.Seize, 0, 1);
            if (Hold >= 1 && Won == null && !Fallen) Win(1 - Fort.Holder);
        }
    }
}
