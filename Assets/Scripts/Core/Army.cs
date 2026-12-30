using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core
{
    /// <summary>開戰前的一隊。</summary>
    public sealed class Squad
    {
        public string Type, Name, General, State;
        public int N, Files;
        /// <summary>自由會戰是絕對座標；馬陵是離山道中線的距離。</summary>
        public double Dx, Z, Face;
        internal double X, W, D;
    }

    public sealed class ArmyPlan
    {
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
        public string[] Names, States;
        public Bounds2 Bounds;
        /// <summary>伏擊圈的南北範圍，沒有伏擊是 null。</summary>
        public (double Z0, double Z1)? Trap;
        public ArmyPlan[] Armies;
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
                    if (n < MaxUnits && CostOf(t) <= left) { p[t] = Count(p, t) + 1; left -= CostOf(t); n++; }

            // 隊數滿了錢還有剩：先把重複的一般兵升成特色兵，再把重複的隊伍換成更貴的車騎，直到換不動。
            // 每種一般兵至少留一隊，特色兵至少留三隊（本來不到三隊就全留），車騎合計最多四隊（特色兵是騎兵的國家五隊）、戰車最多三隊，普通騎兵不加買。
            bool eliteCav = Units.Types[s.Elite].Cav;
            int cap = eliteCav ? 5 : 4;
            int Cavs() => p.Sum(e => Units.Types[e.Key].Cav ? e.Value : 0);
            foreach (string from in new[] { "ji", "dao", "nu", "dun" })
            {
                int d = CostOf(s.Elite) - CostOf(from);
                while (Count(p, from) > 1 && d > 0 && d <= left && !(eliteCav && Cavs() >= cap)) { p[from]--; p[s.Elite] = Count(p, s.Elite) + 1; left -= d; }
            }
            int keep = Math.Min(3, Count(p, s.Elite));
            for (int k = 0; k < 40; k++)
            {
                string bestFrom = null, bestTo = null;
                int best = 0;
                foreach (string from in new[] { "dun", "dao", "ji", "nu", s.Elite, "qi" })
                    foreach (string to in new[] { s.Elite, s.Mount, "che" })
                    {
                        int d = CostOf(to) - CostOf(from), least = from == s.Elite ? keep : from == "qi" && to == "che" && budget > 1500 ? 0 : 1;      // 軍費最高那檔，騎兵也可以全換成戰車
                        if (to == from || d <= 0 || d > left || Count(p, from) <= least) continue;
                        if (Units.Types[to].Cav && ((to != s.Elite && Count(p, to) >= (to == "che" ? 3 : 1)) || (!Units.Types[from].Cav && Cavs() >= cap))) continue;
                        if (d > best) { best = d; bestFrom = from; bestTo = to; }
                    }
                if (bestFrom == null) break;
                p[bestFrom]--;
                p[bestTo] = Count(p, bestTo) + 1;
                left -= best;
            }
            return p;
        }

        /// <summary>把一份編制排成陣：近戰步兵在前，弓弩在後，車騎放兩翼，主將殿後。全部以我方座標算，敵方鏡射。</summary>
        public static ArmyPlan Deploy(string id, int side, Dictionary<string, int> picks)
        {
            State s = States.All[id];
            double f = side == 1 ? -1 : 1, face = side == 1 ? Math.PI / 2 : -Math.PI / 2;
            var list = new List<Squad>();
            foreach (string t in Roster(id))
                for (int i = 0; i < Count(picks, t) && list.Count < MaxUnits; i++) list.Add(new Squad { Type = t });
            var seen = new Dictionary<string, int>();
            foreach (Squad u in list)
            {
                seen[u.Type] = Count(seen, u.Type) + 1;
                u.Name = Units.Types[u.Type].Name + (list.Count(v => v.Type == u.Type) > 1 ? Num[seen[u.Type] - 1].ToString() : "");
            }
            if (s.Extra) list.Add(new Squad { Type = "ji", Name = "後戟" });
            foreach (Squad u in list)
            {
                UnitType t = Units.Types[u.Type];
                u.N = UnitSize(u.Type);
                u.Files = t.Big ? 3 : t.Cav ? 7 : t.Arm == Arm.Bow ? 20 : 11;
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
            var g = new Squad { Type = "qi", Name = s.General, General = s.General, N = 32, Files = 11 };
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

        private static void Measure(Squad u, UnitType t)
        {
            u.W = u.Files * t.Gap;
            u.D = Math.Ceiling(u.N / (double)u.Files) * t.Gap;
        }

        public static Scenario Field(string a, string b, string map, int budget = 1500, Dictionary<string, int> mine = null, Dictionary<string, int> theirs = null) => new Scenario
        {
            Field = true, Map = Map.All[map], Budget = budget, Names = new[] { States.All[a].Name, States.All[b].Name }, States = new[] { a, b },
            Bounds = new Bounds2(-Map.FieldX, Map.FieldX, -Map.FieldZ, Map.FieldZ),
            Armies = new[] { Deploy(a, 0, mine ?? AutoPicks(a, budget)), Deploy(b, 1, theirs ?? AutoPicks(b, budget)) },
        };

        /// <summary>第一關：馬陵之戰。</summary>
        public static Scenario Maling()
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
                    new ArmyPlan { Side = 1, Column = true, Head = -70, Space = 5, Units = {
                        Q("qi", "龐涓", 36, 6, general: "龐涓"), Q("wuzu", "武卒一", 92, 10), Q("wuzu", "武卒二", 92, 10),
                        Q("ji", "魏戟一", 92, 10), Q("nu", "魏弩", 92, 10), Q("ji", "魏戟二", 92, 10) } },
                },
            };
        }
    }
}
