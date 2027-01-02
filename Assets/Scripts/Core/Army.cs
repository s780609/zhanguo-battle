using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core
{
    /// <summary>開戰前的一隊。</summary>
    public sealed class Squad
    {
        public string Type, Name, General, State;
        /// <summary>大地圖上的隊伍編號，打完靠它認回來；其他仗都是 0。</summary>
        public int Id;
        public int N, Files;
        /// <summary>開戰時的狀況：士氣先扣幾點（斷糧、久圍），疲勞 0 到 1（連夜趕路）。</summary>
        public double Spirit, Tired;
        /// <summary>主將的統和勇，0 到 100，50 是一般。只看主將那一隊的。統管能力圈，勇管親衛和主將自己多能打。</summary>
        public int Command = 50, Valor = 50;
        /// <summary>自由會戰是絕對座標；馬陵是離山道中線的距離。</summary>
        public double Dx, Z, Face;
        /// <summary>攻城時一開始就站在牆上。</summary>
        public bool Up;
        internal double X, W, D;
    }

    /// <summary>援軍從哪一邊進場，以這一方面向敵人來說。</summary>
    public enum Approach { Same, Left, Right, Behind }

    public sealed class ArmyPlan
    {
        /// <summary>開戰後第幾秒進場，0 是一開始就在場上；從哪一邊進來。一方最多兩支軍隊。</summary>
        public double Arrive;
        public Approach From;
        public int Side;
        public List<Squad> Units = new List<Squad>();
        /// <summary>縱隊行軍：從 Head 往北排，間隔 Space。</summary>
        public bool Column;
        public double Head, Space;
    }

    public sealed class Scenario
    {
        public bool Field, Torch;
        public Map Map;
        public int Budget;
        /// <summary>敵將的難度。</summary>
        public Skill Skill = Skill.Normal;
        public string[] Names, States;
        public Bounds2 Bounds;
        /// <summary>伏擊圈的南北範圍，沒有伏擊是 null。</summary>
        public (double Z0, double Z1)? Trap;
        public ArmyPlan[] Armies;
        /// <summary>攻城：攻方有幾輛衝車、幾架雲梯；打到幾秒還沒破城就算守方贏，0 是不限。</summary>
        public int Rams, Ladders;
        public double Limit;
        /// <summary>一張天下：戰場就是整塊地，不分勝負，城和部隊由 Theater.War 管。</summary>
        public bool Open;
    }

    /// <summary>選兵與佈陣。步兵每隊人數一律相同，精銳貴在造價。</summary>
    public static class Army
    {
        public const int Foot = 80, MaxUnits = 10;
        public const double TreeZ = 40;
        public static readonly int[] Budgets = { 1000, 1500, 1800 };
        private const string Num = "一二三四五六七八九十";

        public static int UnitSize(string t) => Units.Types[t].Big ? 12 : t == "qi" ? 40 : Units.Types[t].Cav ? 56 : Foot;

        /// <summary>可選的兵種：六種一般兵加本國特色兵。</summary>
        public static string[] Roster(string state) => new[] { "ji", "dao", "dun", "nu", "qi", "che", States.All[state].Elite };

        public static int CostOf(string t) => Units.Cost[t].Hire;

        public static int CostOf(Dictionary<string, int> picks) => picks.Sum(p => CostOf(p.Key) * p.Value);

        public static int Count(Dictionary<string, int> picks, string t) => picks.TryGetValue(t, out int n) ? n : 0;

        /// <summary>電腦的編制，也是「預設編制」：先湊齊各兵種，錢還夠就把重複的一般兵換成特色兵或車騎。</summary>
        public static Dictionary<string, int> AutoPicks(string id, int budget)
        {
            State s = States.All[id];
            var order = new[] { "dun", "ji", "dao", s.Elite, "nu", s.Mount, s.Elite, "nu", "ji", "dao", s.Elite, s.Mount, "dun" };
            var p = new Dictionary<string, int>();
            int left = budget, n = 0;
            for (int pass = 0; pass < 3; pass++)
                foreach (string t in order)
                    if (n < MaxUnits && CostOf(t) <= left && !(t == "che" && Count(p, t) > 0)) { p[t] = Count(p, t) + 1; left -= CostOf(t); n++; }

            // 隊數滿了錢還有剩：先把重複的一般兵升成特色兵，再把重複的隊伍換成更貴的車騎，直到換不動。
            // 每種一般兵至少留一隊、弩兵兩隊，特色兵至少留三隊（本來不到三隊就全留），車騎合計最多四隊（特色兵是騎兵的國家五隊）、戰車最多一隊，普通騎兵不加買。
            bool eliteCav = Units.Types[s.Elite].Cav;
            int cap = eliteCav ? 5 : 4;
            int Cavs() => p.Sum(e => Units.Types[e.Key].Cav ? e.Value : 0);
            foreach (string from in new[] { "ji", "dao", "nu", "dun" })
            {
                int d = CostOf(s.Elite) - CostOf(from);
                while (Count(p, from) > (from == "nu" ? 2 : 1) && d > 0 && d <= left && !(eliteCav && Cavs() >= cap)) { p[from]--; p[s.Elite] = Count(p, s.Elite) + 1; left -= d; }
            }
            // 特色兵不到三隊，少帶一隊重複的一般兵就湊得出來，就少帶一隊
            if (n >= MaxUnits && Count(p, s.Elite) == 2 && !(eliteCav && Cavs() >= cap))
                foreach (string drop in new[] { "dao", "ji" })
                {
                    string swap = new[] { "ji", "dao" }.FirstOrDefault(t => Count(p, t) > (t == drop ? 2 : 1));
                    int d = swap == null ? 0 : CostOf(s.Elite) - CostOf(swap) - CostOf(drop);
                    if (swap == null || Count(p, drop) < 2 || d > left) continue;
                    p[drop]--; p[swap]--; p[s.Elite]++; left -= d;
                    break;
                }
            int keep = Math.Min(3, Count(p, s.Elite));
            for (int k = 0; k < 40; k++)
            {
                string bestFrom = null, bestTo = null;
                int best = 0;
                foreach (string from in new[] { "dun", "dao", "ji", "nu", s.Elite, "qi" })
                    foreach (string to in new[] { s.Elite, s.Mount, "che" })
                    {
                        int d = CostOf(to) - CostOf(from), least = from == s.Elite ? keep : from == "qi" && to == "che" && budget > 1500 ? 0 : from == "nu" ? 2 : 1;      // 軍費最高那檔，騎兵也可以全換成戰車
                        if (to == from || d <= 0 || d > left || Count(p, from) <= least) continue;
                        if (Units.Types[to].Cav && ((to != s.Elite && Count(p, to) >= 1) || (!Units.Types[from].Cav && Cavs() >= cap))) continue;
                        if (d > best) { best = d; bestFrom = from; bestTo = to; }
                    }
                if (bestFrom == null) break;
                p[bestFrom]--;
                p[bestTo] = Count(p, bestTo) + 1;
                left -= best;
            }
            return p;
        }

        /// <summary>敵軍每次的偏好：重步兵、弓弩、車騎、精銳。數字是抽到的機會，E 是特色兵。沒抽到偏好就用 AutoPicks。</summary>
        private static readonly Dictionary<string, double>[] Tastes =
        {
            new Dictionary<string, double> { ["ji"] = 3, ["dao"] = 3, ["dun"] = 3, ["E"] = 2, ["nu"] = 1, ["qi"] = .4, ["che"] = .3 },
            new Dictionary<string, double> { ["nu"] = 5, ["dun"] = 2, ["ji"] = 2, ["dao"] = 1, ["E"] = 1.5, ["qi"] = .5 },
            new Dictionary<string, double> { ["qi"] = 3, ["che"] = 2.5, ["ji"] = 2, ["dao"] = 1, ["nu"] = 1, ["E"] = 1.5 },
            new Dictionary<string, double> { ["E"] = 6, ["ji"] = 1, ["dao"] = .5, ["dun"] = .7, ["nu"] = 1, ["qi"] = .4, ["che"] = .4 },
        };

        /// <summary>電腦的編制。只看自己是哪一國和有多少錢，不看玩家帶了什麼。</summary>
        public static Dictionary<string, int> EnemyPicks(string id, int budget, Func<double> random)
        {
            int taste = (int)(random() * (Tastes.Length + 1));
            if (taste >= Tastes.Length) return AutoPicks(id, budget);
            string elite = States.All[id].Elite;
            var want = Tastes[taste].ToDictionary(e => e.Key == "E" ? elite : e.Key, e => e.Value);
            var p = new Dictionary<string, int>();
            int left = budget, n = 0;
            bool Room(string t, bool rides = false)      // rides：拿一隊車騎去換，車騎總數不變
            {
                UnitType u = Units.Types[t];
                if (u.Cav) return Count(p, "che") < (t == "che" ? 3 : 99) && (rides ? -1 : 0) + p.Sum(e => Units.Types[e.Key].Cav ? e.Value : 0) < (Units.Types[elite].Cav ? 6 : 5);
                return !u.Archer || p.Sum(e => Units.Types[e.Key].Archer && !Units.Types[e.Key].Cav ? e.Value : 0) < 4;
            }
            void Add(string t) { p[t] = Count(p, t) + 1; left -= CostOf(t); n++; }
            string Draw(List<string> from)
            {
                double r = random() * from.Sum(t => want[t]);
                foreach (string t in from) if ((r -= want[t]) < 0) return t;
                return from[from.Count - 1];
            }
            // 至少兩隊近戰步兵、一隊弓弩，其他照偏好抽到沒錢或滿隊
            List<string> foot = want.Keys.Where(t => !Units.Types[t].Cav && !Units.Types[t].Archer && CostOf(t) <= 110).ToList();
            Add(Draw(foot)); Add(Draw(foot)); Add("nu");
            while (n < MaxUnits)
            {
                List<string> can = want.Keys.Where(t => CostOf(t) <= left && Room(t)).ToList();
                if (can.Count == 0) break;
                Add(Draw(can));
            }
            // 剩下的錢：隨機把便宜的隊伍換成貴的，花掉九成就停，不然每次都換成同一種樣子
            for (bool any = false; left > budget * .1;)
            {
                var swaps = new List<(string From, string To, int Gain)>();
                int feet = p.Sum(e => Units.Types[e.Key].Cav || Units.Types[e.Key].Archer ? 0 : e.Value);
                foreach (string from in p.Keys)
                {
                    if (p[from] < 1 || from == "nu" && p[from] < 2) continue;
                    bool walks = !Units.Types[from].Cav && !Units.Types[from].Archer;
                    foreach (string to in any ? Roster(id) : (IEnumerable<string>)want.Keys)
                    {
                        int d = CostOf(to) - CostOf(from);
                        if (walks && feet < 4 && (Units.Types[to].Cav || Units.Types[to].Archer)) continue;      // 步兵骨幹不能換光
                        if (d > 0 && d <= left && Room(to, Units.Types[from].Cav)) swaps.Add((from, to, d));
                    }
                }
                if (swaps.Count == 0) { if (any) break; any = true; continue; }      // 偏好的都換完了，再看全部兵種
                (string From, string To, int Gain) s = swaps[(int)(random() * swaps.Count)];
                p[s.From]--; p[s.To] = Count(p, s.To) + 1; left -= s.Gain;
            }
            return p;
        }

        /// <summary>把一份編制排成陣：近戰步兵在前，弓弩在後，車騎放兩翼，主將殿後。全部以我方座標算，敵方鏡射。</summary>
        public static ArmyPlan Deploy(string id, int side, Dictionary<string, int> picks)
        {
            State s = States.All[id];
            var list = new List<Squad>();
            foreach (string t in Roster(id))
                for (int i = 0; i < Count(picks, t) && list.Count < MaxUnits; i++) list.Add(new Squad { Type = t, N = UnitSize(t) });
            return Arrange(id, side, list, s.Extra, s.General, 32);
        }

        /// <summary>大地圖的軍隊：每隊有自己的編號和人數，主將由呼叫的人給，沒有免費的隊伍。</summary>
        public static ArmyPlan Deploy(string id, int side, IList<(int Id, string Type, int N)> troops, string general, int guard) =>
            Arrange(id, side, troops.Select(t => new Squad { Id = t.Id, Type = t.Type, N = t.N }).ToList(), false, general, Math.Max(2, guard));      // 主將站在第二個，至少要兩騎

        private static ArmyPlan Arrange(string id, int side, List<Squad> list, bool extra, string general, int guard)
        {
            double f = side == 1 ? -1 : 1, face = side == 1 ? Math.PI / 2 : -Math.PI / 2;
            var seen = new Dictionary<string, int>();
            foreach (Squad u in list)
            {
                seen[u.Type] = Count(seen, u.Type) + 1;
                u.Name = Units.Types[u.Type].Name + (list.Count(v => v.Type == u.Type) > 1 ? Num[seen[u.Type] - 1].ToString() : "");
            }
            if (extra) list.Add(new Squad { Type = "ji", Name = "後戟", N = UnitSize("ji") });
            foreach (Squad u in list)
            {
                UnitType t = Units.Types[u.Type];
                u.Files = Math.Min(u.N, t.Big ? 3 : t.Cav ? 7 : t.Arm == Arm.Bow ? 20 : 11);
                Measure(u, t);
            }
            var melee = new Queue<Squad>(list.Where(u => !Units.Types[u.Type].Cav && Units.Types[u.Type].Arm != Arm.Bow));
            var shots = new Queue<Squad>(list.Where(u => Units.Types[u.Type].Arm == Arm.Bow));
            var cav = new Queue<Squad>(list.Where(u => Units.Types[u.Type].Cav));
            var wings = new[] { new List<Squad>(), new List<Squad>() };
            for (int i = 0; i < 4 && cav.Count > 0; i++) wings[i % 2].Add(cav.Dequeue());      // 前四隊車騎分到左右兩翼，各自前後疊；再多的排在中央

            var rows = new List<List<Squad>>();
            bool any = wings[0].Count > 0;
            void Lines(Queue<Squad> q, int most)
            {
                while (q.Count > 0)
                {
                    var row = new List<Squad>();
                    while (row.Count < most && q.Count > 0) row.Add(q.Dequeue());
                    double x = -(row.Sum(u => u.W + 2) - 2) / 2;
                    foreach (Squad u in row) { u.X = x + u.W / 2; x += u.W + 2; }
                    rows.Add(row);
                }
            }
            Lines(melee, any ? 4 : 5);
            Lines(shots, any ? 2 : 3);
            Lines(cav, 4);
            var g = new Squad { Type = "qi", Name = general, General = general, N = guard, Files = Math.Min(guard, 11) };
            Measure(g, Units.Types["qi"]);
            rows.Add(new List<Squad> { g });

            double half = rows.Max(r => (r.Sum(u => u.W + 2) - 2) / 2);
            double[] deep = rows.Select(r => r.Max(u => u.D)).ToArray();
            double total = Math.Max(deep.Sum(d => d + 3) - 3, wings.Max(c => c.Sum(u => u.D + 3) - 3)), z0 = M.Clamp(Map.FieldZ - 4 - total, 40, 60);
            var army = new ArmyPlan { Side = side };
            void Put(Squad u, double at)
            {
                u.Dx = u.X * f; u.Z = (at + u.D / 2) * f; u.Face = face; u.State = id;
                army.Units.Add(u);
            }
            double z = z0;
            for (int i = 0; i < rows.Count; i++) { foreach (Squad u in rows[i]) Put(u, z); z += deep[i] + 3; }
            for (int i = 0; i < 2; i++)
            {
                z = z0;
                foreach (Squad u in wings[i]) { u.X = (half + 3 + u.W / 2) * (i == 1 ? -1 : 1); Put(u, z); z += u.D + 3; }
            }
            army.Units.Remove(g);
            army.Units.Add(g);      // 主將隊排在名單最後
            return army;
        }

        internal static void Measure(Squad u, UnitType t)
        {
            u.W = u.Files * t.Gap;
            u.D = Math.Ceiling(u.N / (double)u.Files) * t.Deep;
        }

        public static Scenario Field(string a, string b, string map, int budget = 1500, Dictionary<string, int> mine = null, Dictionary<string, int> theirs = null) => new Scenario
        {
            Field = true, Map = Map.Of(map), Budget = budget, Names = new[] { States.All[a].Name, States.All[b].Name }, States = new[] { a, b },
            Bounds = new Bounds2(-Map.FieldX, Map.FieldX, -Map.FieldZ, Map.FieldZ),
            Armies = new[] { Deploy(a, 0, mine ?? AutoPicks(a, budget)), Deploy(b, 1, theirs ?? AutoPicks(b, budget)) },
        };

        /// <summary>替這一方加一支晚到的軍隊。state 是哪一國的兵，general 是主將的名字。</summary>
        public static void Reinforce(Scenario s, int side, string state, Dictionary<string, int> picks, double arrive, Approach from, string general)
        {
            var troops = Roster(state).SelectMany(t => Enumerable.Repeat((0, t, UnitSize(t)), Count(picks, t))).Take(MaxUnits).ToList();
            Reinforce(s, side, Deploy(state, side, troops, general, 32), arrive, from);
        }

        /// <summary>大地圖用：排好的軍隊（見 Deploy）改成晚一點才進場。</summary>
        public static void Reinforce(Scenario s, int side, ArmyPlan army, double arrive, Approach from)
        {
            army.Arrive = arrive; army.From = from;
            s.Armies = s.Armies.Append(army).ToArray();
        }

        /// <summary>攻城時電腦帶什麼兵：馬爬不了牆，步兵和弓弩至少佔六成。</summary>
        public static Dictionary<string, int> SiegePicks(string id, int budget, Func<double> random)
        {
            for (int i = 0; i < 12; i++)
            {
                Dictionary<string, int> p = EnemyPicks(id, budget, random);
                if (p.Sum(e => Units.Types[e.Key].Cav ? CostOf(e.Key) * e.Value : 0) <= CostOf(p) * .4) return p;
            }
            return FootPicks(id, budget);
        }

        private static Dictionary<string, int> FootPicks(string id, int budget)
        {
            var p = new Dictionary<string, int>();
            string[] order = { "dao", "nu", "dun", "ji" };
            for (int i = 0; p.Values.Sum() < MaxUnits && CostOf(p) + CostOf(order[i % 4]) <= budget; i++) p[order[i % 4]] = Count(p, order[i % 4]) + 1;
            // 滿隊了還有錢：步兵換成特色兵，特色兵是馬的國家就換兩隊戰車
            string elite = States.All[id].Elite, up = Units.Types[elite].Cav ? "che" : elite;
            foreach (string t in new[] { "ji", "dao", "ji", "dun" })
            {
                if (Count(p, t) == 0 || CostOf(p) + CostOf(up) - CostOf(t) > budget || up == "che" && Count(p, up) > 1) continue;
                p[t]--; p[up] = Count(p, up) + 1;
            }
            return p;
        }

        /// <summary>自由攻城。map 是 siege:種子:城牆等級，最後加 :0 就是我方守城。</summary>
        public static Scenario Siege(string a, string b, string map, int budget = 1500, Dictionary<string, int> mine = null, Dictionary<string, int> theirs = null, int rams = 1, int ladders = 4)
        {
            Scenario s = Field(a, b, map, budget, mine, theirs);
            Besiege(s, rams, ladders);
            return s;
        }

        /// <summary>把野戰的佈陣改成攻城：攻方退到城外，守方上牆、守門、把車騎和主將放在廣場。地圖要有城，攻守看 Fort.Holder。</summary>
        public static void Besiege(Scenario s, int rams, int ladders)
        {
            Fort f = s.Map.Fort;
            s.Bounds = f.Bounds; s.Rams = rams; s.Ladders = ladders; s.Limit = Storm.Limit;
            foreach (ArmyPlan a in s.Armies)
            {
                if (a.Side == f.Holder) { Garrison(a, f); continue; }
                double by = Fort.Start - Fort.Away - a.Units.Min(u => Math.Abs(u.Z) - u.D / 2);
                foreach (Squad u in a.Units) { u.Z += by * f.Out; u.Face = -f.Facing; }
            }
        }

        internal static void Garrison(ArmyPlan a, Fort f)
        {
            List<Squad> shots = a.Units.Where(u => !Units.Types[u.Type].Cav && Units.Types[u.Type].Arm == Arm.Bow).ToList();
            List<Squad> foot = a.Units.Where(u => !Units.Types[u.Type].Cav && Units.Types[u.Type].Arm != Arm.Bow).OrderBy(u => Units.Types[u.Type].Arm == Arm.Pole ? 1 : 0).ToList();      // 牆上窄，長兵器留著守門
            List<Squad> rides = a.Units.Where(u => Units.Types[u.Type].Cav && u.General == null).ToList();
            // 牆上的位置：從城門往兩邊排，弓弩和步兵各兩隊輪流
            var spots = new Queue<double>(Enumerable.Range(0, 9).SelectMany(k => new[] { f.Gate - 13 - k * 25, f.Gate + 13 + k * 25 }).Where(x => Math.Abs(x - f.Mid) < Fort.Edge - 12));
            int hold = (int)Math.Ceiling(foot.Count * .6);
            var first = new Queue<Squad>(shots); var second = new Queue<Squad>(foot.Take(hold));
            var gate = foot.Skip(hold).ToList();
            for (int i = 0; first.Count + second.Count > 0; i++)
            {
                Squad u = (i % 4 < 2 && first.Count > 0 || second.Count == 0 ? first : second).Dequeue();
                if (spots.Count == 0) { gate.Add(u); continue; }
                u.Up = true; u.Dx = spots.Dequeue(); u.Z = f.ZOf(0);
            }
            void Row(List<Squad> all, double middle, double front, double space)
            {
                double x = -(all.Sum(u => u.W + space) - space) / 2;
                foreach (Squad u in all) { u.Dx = middle + x + u.W / 2; x += u.W + space; u.Z = f.ZOf(-(front + u.D / 2)); }
            }
            Row(gate, f.Gate, 15, 3);
            Row(rides, f.Mid, 38, 4);
            Row(a.Units.Where(u => u.General != null).ToList(), f.Gate, 82, 4);
            foreach (Squad u in a.Units) u.Face = f.Facing;
        }

        /// <summary>第一關：馬陵之戰。</summary>
        /// <param name="head">魏軍隊伍的前頭從哪裡開始走。</param>
        public static Scenario Maling(double head = -70)
        {
            Squad Q(string type, string name, int n, int files, double dx = 0, double z = 0, double face = 0, string general = null) =>
                new Squad { Type = type, Name = name, N = n, Files = files, Dx = dx, Z = z, Face = face, General = general };
            return new Scenario
            {
                Torch = true, Map = Map.All["maling"], Names = new[] { "齊", "魏" }, States = new[] { "qi", "wei" },
                Bounds = new Bounds2(-72, 72, -120, 112), Trap = (-62, 60),
                Armies = new[]
                {
                    new ArmyPlan { Side = 0, Units = {
                        Q("nu", "左弩", 92, 16, -34.2, 2, 0), Q("nu", "右弩", 92, 16, 34.2, 8, Math.PI), Q("jiji", "技擊", 92, 11, -41, -27, 0),
                        Q("ji", "右戟", 92, 11, 41, -20, Math.PI), Q("ji", "堵口", 92, 13, 0, 70, -Math.PI / 2), Q("qi", "田忌", 44, 8, -2, 89, -Math.PI / 2, "田忌") } },
                    new ArmyPlan { Side = 1, Column = true, Head = head, Space = 5, Units = {
                        Q("qi", "龐涓", 36, 6, general: "龐涓"), Q("wuzu", "武卒一", 92, 10), Q("wuzu", "武卒二", 92, 10),
                        Q("ji", "魏戟一", 92, 10), Q("nu", "魏弩", 92, 10), Q("ji", "魏戟二", 92, 10) } },
                },
            };
        }
    }
}
