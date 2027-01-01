using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;

/// <summary>
/// 大地圖規則的檢查工具。
/// dotnet run --project tools/campaign -- map 輸出.html [城名…]：畫出規則用的地形和領土，並標出從這些城出發，一季和兩季走得到的範圍。
/// dotnet run -c Release --project tools/campaign -- odds 輸出.csv [對手組數，200] [每組場數，10] [種子]：真的打很多場，留下編制、勝負、剩餘兵力，給 Odds 的公式對照。種子從 1000000 起用各國預設編制（84 組一輪）。
/// dotnet run -c Release --project tools/campaign -- hero [場數，112] [統，90] [勇，90] [特性]：同樣的兵，一邊由這樣的主將帶、一邊由裨將帶，真的打，對照自動結算說的勝率。
/// dotnet run -c Release --project tools/campaign -- storm [每組場數，40] [等級，2] [戰力倍數，1.5/2/2.5] [種子]：拿電腦在大地圖上真的會遇到的強攻（誰攻誰守、帶什麼兵），把兩邊調成攻方戰力是守方的幾倍，真的打，對照自動結算說的勝率。
/// dotnet run -c Release --project tools/campaign -- join [場數，120] [種子]：大局裡真的會發生、有援軍的野戰，真的打完，和自動結算說的勝算比。
/// dotnet run -c Release --project tools/campaign -- play [局數，50] [種子]：七國全由電腦玩完整局，看有沒有出錯、誰贏、會不會來回晃、一季算多久。加環境變數 LOG=1 印出第一局的大事。
/// dotnet run -c Release --project tools/campaign -- relief Assets/Resources/Art/realm.bytes：重算大地圖的立體地形。改了 Atlas 的山、河、海、路或樹林就要重跑。
/// </summary>
internal static class Program
{
    private const int Px = 8;      // 一格畫成幾個像素
    private static readonly Dictionary<Land, int> Ground = new Dictionary<Land, int>
    {
        [Land.Plain] = 0xc9b988, [Land.Hill] = 0xa8996b, [Land.Peak] = 0x5f5a42, [Land.River] = 0x4f7383, [Land.Sea] = 0x4f7383, [Land.Road] = 0x6b4a2c, [Land.Trail] = 0x8c4a34, [Land.Ferry] = 0x8fc3da,
    };

    private static int Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "odds") return Measure(args);
        if (args.Length > 1 && args[0] == "check") return Check(args[1]);
        if (args.Length > 0 && args[0] == "hero") return Better(args);
        if (args.Length > 0 && args[0] == "storm") return Storms(args);
        if (args.Length > 0 && args[0] == "join") return Joins(args);
        if (args.Length > 0 && args[0] == "play") return Play(args);
        if (args.Length > 1 && args[0] == "relief") { var r = new Relief(); r.Write(args[1]); Console.WriteLine($"{r.W} × {r.H}，最高 {r.High.Max():0.0}"); return 0; }
        if (args.Length < 2 || args[0] != "map") { Console.WriteLine("用法：map 輸出.html [城名…]"); return 1; }
        Terrain t = Terrain.Shared;
        var dye = new Dictionary<string, int> { ["qin"] = 0x3b3b4a, ["chu"] = 0x2f9a62, ["qi"] = 0x6a63dd, ["yan"] = 0x2f86cc, ["zhao"] = 0xdd9f1e, ["wei"] = 0xd2422a, ["han"] = 0xf4ecd8 };
        var owner = Atlas.Start350.SelectMany(s => s.Value.Select(n => (Id: Atlas.Of(n).Id, s.Key))).ToDictionary(e => e.Id, e => e.Key);
        var one = new HashSet<int>(); var two = new HashSet<int>();
        foreach (string name in args.Skip(2))
        {
            int from = t.At(Atlas.Of(name).X, Atlas.Of(name).Z);
            foreach (var e in Marching.Reach(t, from, Marching.Season * 2, _ => Entry.Free)) { two.Add(e.Key); if (e.Value <= Marching.Season) one.Add(e.Key); }
        }
        var svg = new StringBuilder();
        for (int c = 0; c < t.Lands.Length; c++)
        {
            Land l = t.Lands[c];
            int col = Ground[l];
            if (t.Wood[c] && l != Land.Road && l != Land.Trail && l != Land.Ferry) col = Mix(col, 0x2f5a2c, .6);
            if (t.Region[c] >= 0 && l != Land.Road && l != Land.Trail && l != Land.Ferry) col = Mix(col, dye.TryGetValue(owner[t.Region[c]], out int d) ? d : 0x8a5f7a, .4);
            if (one.Contains(c)) col = Mix(col, 0xffffff, .62); else if (two.Contains(c)) col = Mix(col, 0xffffff, .3);
            svg.Append($"<rect x='{c % t.W * Px}' y='{c / t.W * Px}' width='{Px}' height='{Px}' fill='#{col:x6}'/>");
        }
        foreach (Place p in Atlas.Places)
        {
            double x = p.X / Terrain.Cell * Px, y = p.Z / Terrain.Cell * Px, r = p.Kind == PlaceKind.Capital ? 8 : p.Town ? 6 : 4;
            svg.Append($"<rect x='{x - r}' y='{y - r}' width='{2 * r}' height='{2 * r}' fill='{(p.Town ? "#c9341d" : "#1b0f0e")}' stroke='#f7ecd6' stroke-width='1.5'/><text x='{x}' y='{y - r - 3}' font-size='{(p.Town ? 17 : 13)}'>{p.Name}</text>");
        }
        File.WriteAllText(args[1], $"<meta charset='utf-8'><style>body{{margin:0}}rect{{shape-rendering:crispEdges}}text{{font-family:'WenQuanYi Zen Hei',sans-serif;text-anchor:middle;paint-order:stroke;stroke:#1b0f0e;stroke-width:3px;fill:#f7ecd6}}</style><svg width='{t.W * Px}' height='{t.H * Px}'>{svg}</svg>");
        Console.WriteLine($"{t.W} × {t.H} 格，{t.W * Px} × {t.H * Px} 像素");
        return 0;
    }

    /// <summary>一組隨機的對手：軍費 300 到 1,500，比例 1：1 到 1：2，每隊人數四成到滿編。</summary>
    internal static Clash Draw(int seed)
    {
        var d = new Dice((ulong)seed * 977 + 13);
        if (seed >= Usual) return Default(seed - Usual, d);
        double big = 300 + 1200 * d.Next(), small = big / (1 + d.Next());
        Side One(double budget)
        {
            string id = States.Order[(int)(d.Next() * 7)];
            var side = new Side { Realm = id, General = "將", Guard = d.Next() < .5 ? 32 : 8 + (int)(d.Next() * 24) };
            string[] roster = Army.Roster(id);
            bool full = d.Next() < .4;
            for (int n = 0, tries = 0; side.Troops.Count < 10 && tries < 30; tries++)
            {
                string t = roster[(int)(d.Next() * roster.Length)];
                int size = Army.UnitSize(t), men = full ? size : Math.Max(1, (int)(size * (.4 + .6 * d.Next())));
                double cost = Army.CostOf(t) * men / (double)size;
                if (cost > budget + 30) continue;
                budget -= cost;
                side.Troops.Add(new Troop { Id = ++n, Type = t, N = men });
            }
            if (side.Troops.Count == 0) side.Troops.Add(new Troop { Id = 1, Type = "ji", N = 40 });
            return side;
        }
        Side a = One(big), b = One(small);
        if (d.Next() < .5) (a, b) = (b, a);
        int cell; do cell = (int)(d.Next() * Terrain.Shared.Lands.Length); while (double.IsInfinity(Terrain.Shared.Cost(cell)));
        return new Clash { Kind = ClashKind.Field, Sides = new[] { a, b }, Cell = cell };
    }

    /// <summary>種子從這裡起，改成電腦在大地圖上真的會帶的兵：各國預設編制，七國兩兩輪流，1,000 和 1,500 金，84 組一輪。</summary>
    private const int Usual = 1000000;
    private static Clash Default(int k, Dice d)
    {
        int a = k % 42 / 6, b = (a + 1 + k % 6) % 7, gold = k % 84 < 42 ? 1000 : 1500, id = 0;
        Side One(string s) => new Side { Realm = s, General = "將", Guard = 32, Troops = Army.AutoPicks(s, gold).SelectMany(e => Enumerable.Repeat(e.Key, e.Value)).Select(t => new Troop { Id = ++id, Type = t, N = Army.UnitSize(t) }).ToList() };
        int cell; do cell = (int)(d.Next() * Terrain.Shared.Lands.Length); while (double.IsInfinity(Terrain.Shared.Cost(cell)));
        return new Clash { Kind = ClashKind.Field, Sides = new[] { One(States.Order[a]), One(States.Order[b]) }, Cell = cell };
    }

    private static int Measure(string[] args)
    {
        int pairs = args.Length > 2 ? int.Parse(args[2]) : 200, reps = args.Length > 3 ? int.Parse(args[3]) : 10, seed = args.Length > 4 ? int.Parse(args[4]) : 1;
        using var file = new StreamWriter(args[1]);
        int done = 0;
        Parallel.For(0, pairs * reps, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount }, i =>
        {
            Clash c = Draw(seed + i / reps);
            Scenario sc = c.Open("", Skill.Hard);
            string kind = sc.Map.Id;
            sc.Map = Map.Of($"{kind}:{seed + i}");      // 同一組對手每場換一張圖
            var w = new Battle(sc, new Random(seed * 31 + i).NextDouble);
            w.Appoint(0, new Commander(w, 0, Skill.Hard)); w.Appoint(1, new Commander(w, 1, Skill.Hard));
            while (w.Won == null && w.T < 600) { w.Step(); w.Events.Clear(); }
            if (w.Won == null) w.Won = w.Alive[0] / (double)w.Total[0] > w.Alive[1] / (double)w.Total[1];
            Outcome o = c.Read(w, "");
            string Text(int s) => string.Join(" ", c.Sides[s].Troops.Select((t, k) => $"{t.Type}:{t.N}:{o.Left[s][k]}"));
            lock (file)
            {
                file.WriteLine($"{seed + i / reps},{kind},{(o.Won ? 1 : 0)},{c.Sides[0].Guard}:{o.Guard[0]}:{(o.LeadAlive[0] ? 1 : 0)},{c.Sides[1].Guard}:{o.Guard[1]}:{(o.LeadAlive[1] ? 1 : 0)},{Text(0)},{Text(1)}");
                if (++done % 50 == 0) file.Flush();
            }
        });
        return 0;
    }

    /// <summary>拿 odds 量出來的檔，比對自動結算的勝率和剩餘兵力。同一組打的場數不多，所以也算出「就算完全準也會有的誤差」。</summary>
    private static int Check(string path)
    {
        var luck = new Random(5);
        var rows = File.ReadAllLines(path).Select(l => l.Split(',')).GroupBy(f => f[0]).ToArray();
        double win = 0, noise = 0, left = 0, stay = 0; int n = 0;
        var bins = new (double P, double Won, int N)[5];
        foreach (var g in rows)
        {
            Clash c = Draw(int.Parse(g.Key));
            double p = Odds.Chance(c), won = g.Average(f => double.Parse(f[2])), pure = 0;
            int k = g.Count(), b = Math.Min(4, (int)(p * 5));
            bins[b] = (bins[b].P + p * k, bins[b].Won + won * k, bins[b].N + k);
            for (int t = 0; t < 200; t++) pure += Math.Abs(Enumerable.Range(0, k).Count(_ => luck.NextDouble() < p) / (double)k - p);
            win += Math.Abs(won - p); noise += pure / 200; n++;
            for (int s = 0; s < 2; s++)
            {
                double all = c.Sides[s].Troops.Sum(t => t.N), real = g.Average(f => f[5 + s].Split(' ').Sum(x => double.Parse(x.Split(':')[2]))) / all;
                double roll = Enumerable.Range(0, 200).Average(i => Odds.Roll(c, new Dice((ulong)(i * 7919 + n))).Left[s].Sum()) / all;
                left += Math.Abs(real - roll); stay += real - roll;
            }
        }
        Console.WriteLine($"{n} 組：勝率平均差 {win / n:P1}（完全準也會差 {noise / n:P1}），剩餘兵力平均差 {left / n / 2:P1}，偏差 {stay / n / 2:+0.0%;-0.0%}");
        foreach (var b in bins) if (b.N > 0) Console.WriteLine($"  估 {b.P / b.N:P0}　實際 {b.Won / b.N:P0}　{b.N} 場");
        return 0;
    }

    /// <summary>hero 場數 統 勇 特性：同樣的兵，一邊由這樣的主將帶、一邊由裨將帶，真的打，看勝率差多少。南北兩邊輪流。</summary>
    private static int Better(string[] args)
    {
        int n = args.Length > 1 ? int.Parse(args[1]) : 112, lead = args.Length > 2 ? int.Parse(args[2]) : 90, valor = args.Length > 3 ? int.Parse(args[3]) : 90;
        Trait trait = args.Length > 4 ? Enum.Parse<Trait>(args[4]) : Trait.None;
        var won = new bool[n]; var said = new double[n]; int done = 0;
        Parallel.For(0, n, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 1) }, i =>
        {
            int up = i % 2, gold = i / 14 % 2 == 0 ? 1500 : 1000, id = 0; string realm = States.Order[i / 2 % 7];
            Side One(bool hero)
            {
                var h = new Host { Realm = realm, Hero = hero ? new Hero { Name = "名將", Skill = new[] { lead, valor, 30, 30 }, Trait = trait } : null };
                h.Guard = World.GuardMost(h);
                h.Troops.AddRange(Army.AutoPicks(realm, gold).SelectMany(e => Enumerable.Repeat(e.Key, e.Value)).Select(t => new Troop { Id = ++id, Type = t, N = Army.UnitSize(t) }));
                return new World().SideOf(h);
            }
            var c = new Clash { Kind = ClashKind.Field, Sides = new[] { One(up == 0), One(up == 1) }, Cell = Draw(i).Cell };
            Scenario sc = c.Open("", Skill.Hard);
            var w = new Battle(sc, new Random(7000 + i).NextDouble);
            w.Appoint(0, new Commander(w, 0, Skill.Hard)); w.Appoint(1, new Commander(w, 1, Skill.Hard));
            while (w.Won == null && w.T < 600) { w.Step(); w.Events.Clear(); }
            if (w.Won == null) w.Won = w.Alive[0] / (double)w.Total[0] > w.Alive[1] / (double)w.Total[1];
            won[i] = w.Won == (up == 0); said[i] = up == 0 ? Odds.Chance(c) : 1 - Odds.Chance(c);
            if (System.Threading.Interlocked.Increment(ref done) % 28 == 0) Console.WriteLine($"{done} 場");
        });
        Console.WriteLine($"統 {lead} 勇 {valor} {Traits.Name(trait)}：實際 {won.Count(x => x)}／{n} = {won.Count(x => x) / (double)n:P0}，自動結算說 {said.Average():P0}（{n} 場的誤差約 ±{50 / Math.Sqrt(n):0}%）；在南邊 {won.Where((_, i) => i % 2 == 0).Count(x => x)}、在北邊 {won.Where((_, i) => i % 2 == 1).Count(x => x)}");
        return 0;
    }

    private static int Storms(string[] args)
    {
        int n = args.Length > 1 ? int.Parse(args[1]) : 40, level = args.Length > 2 ? int.Parse(args[2]) : 2, seed = args.Length > 4 ? int.Parse(args[4]) : 1;
        double[] times = (args.Length > 3 ? args[3] : "1.5/2/2.5").Split('/').Select(double.Parse).ToArray();
        Side Copy(Side s, double k) => new Side { Realm = s.Realm, General = s.General, Hero = s.Hero, Guard = (int)Math.Round(s.Guard * k), Fit = s.Fit, Drill = s.Drill, Low = s.Low, Troops = s.Troops.Select(t => new Troop { Id = t.Id, Type = t.Type, N = (int)Math.Round(t.N * k) }).Where(t => t.N > 0).ToList() };
        var found = new System.Collections.Concurrent.ConcurrentBag<(int, int, Side, Side, int, int)>();
        Parallel.For(0, 6, g =>
        {
            World w = World.Open("", (ulong)(seed * 100 + g), g % 2 == 0 ? 350 : 286); int k = 0;
            while (w.End == Ending.None && w.Season < 60) { Clash c = w.Next(); if (c != null && c.Kind == ClashKind.Storm) found.Add((g, k++, Copy(c.Sides[0], 1), Copy(c.Sides[1], 1), c.Town, c.Cell)); Regent.Step(w); }
        });
        var all = found.OrderBy(f => f.Item1).ThenBy(f => f.Item2).ToArray(); Console.WriteLine($"收集到 {all.Length} 場強攻");
        var rows = new (bool Won, double Said, double Time, double Left, bool Low, bool Led)[times.Length * n];
        Parallel.For(0, rows.Length, i =>
        {
            double want = times[i / n]; var f = all[(int)((uint)(i % n * 7919) % all.Length)];
            Side a = Copy(f.Item3, 1), b = Copy(f.Item4, 1);
            double Now() => Odds.Might(a) * Odds.Edge(a, 0, 2) / (Odds.Might(b) * Odds.Edge(b, 1, 2));
            void Trim(Side s, Func<bool> big)      // 兵太多的一邊，先整隊拿掉，剩下的零頭再一起減：十隊各剩三成的軍隊不像樣
            {
                while (big() && s.Troops.Count > 1) { Troop last = s.Troops[s.Troops.Count - 1]; s.Troops.RemoveAt(s.Troops.Count - 1); if (!big()) { s.Troops.Add(last); break; } }
            }
            Trim(a, () => Now() > want); Trim(b, () => Now() < want);
            double now = Now(); a = Copy(a, Math.Min(1, want / now)); b = Copy(b, Math.Min(1, now / want));
            var c = new Clash { Kind = ClashKind.Storm, Sides = new[] { a, b }, Town = f.Item5, Cell = f.Item6, Level = level, Wall = World.Rampart[level] };
            string me = i % 2 == 0 ? a.Realm : b.Realm;
            var w = new Battle(c.Open(me, Skill.Hard), new Random(seed * 9000 + i).NextDouble);
            for (int s = 0; s < 2; s++) w.Appoint(s, w.General(s, Skill.Hard));
            while (w.Won == null && w.T < 1000) { w.Step(); w.Events.Clear(); }
            if (w.Won == null) w.Won = w.Alive[0] / (double)w.Total[0] > w.Alive[1] / (double)w.Total[1];
            Outcome o = c.Read(w, me);
            int win = o.Won ? 0 : 1; rows[i] = (o.Won, Odds.Chance(c), w.T, (o.Left[win].Sum() + o.Guard[win]) / (double)c.Sides[win].Out, b.Low > 0, b.Hero != null);
        });
        string Rate(IEnumerable<(bool Won, double, double, double, bool, bool)> l) => l.Any() ? $"{l.Average(x => x.Won ? 1.0 : 0):P0}（{l.Count()} 場）" : "沒有";
        for (int k = 0; k < times.Length; k++)
        {
            var r = rows.Skip(k * n).Take(n).ToArray(); double p = r.Average(x => x.Won ? 1.0 : 0);
            Console.WriteLine($"{level} 級 {times[k]:0.00} 倍：攻下 {p:P0}（±{Math.Sqrt(p * (1 - p) / n):P0}），自動結算說 {r.Average(x => x.Said):P0}，{r.Average(x => x.Time):0} 秒，勝方剩 {r.Average(x => x.Left):P0}；守軍餓著 {Rate(r.Where(x => x.Low))}、沒餓 {Rate(r.Where(x => !x.Low))}，有主將 {Rate(r.Where(x => x.Led))}、沒有 {Rate(r.Where(x => !x.Led))}");
        }
        return 0;
    }

    private static int Joins(string[] args)
    {
        int n = args.Length > 1 ? int.Parse(args[1]) : 120, seed = args.Length > 2 ? int.Parse(args[2]) : 1, fights = 0;
        var found = new System.Collections.Concurrent.ConcurrentBag<(int G, int K, Clash C)>();
        Parallel.For(0, 12, g =>
        {
            World w = World.Open("", (ulong)(seed * 100 + g), g % 2 == 0 ? 350 : 286); int k = 0;
            while (w.End == Ending.None && w.Season < 100) { Clash c = w.Next(); if (c != null) { System.Threading.Interlocked.Increment(ref fights); if (c.Kind != ClashKind.Storm && (c.Sides[0].Aid != null || c.Sides[1].Aid != null)) found.Add((g, k++, Frozen(c))); } Regent.Step(w); }
        });
        // 勝算五五波附近的才看得出準不準
        var all = found.Where(f => Odds.Chance(f.C) is double p && p > .03 && p < .97).OrderBy(f => f.G).ThenBy(f => f.K).ToArray();
        Console.WriteLine($"{fights} 場仗，有援軍的野戰 {found.Count} 場（雙方都有 {found.Count(f => f.C.Sides.All(s => s.Aid != null))}），勝算在 3% 到 97% 之間的 {all.Length} 場");
        if (all.Length == 0) return 0;
        var rows = new (double Said, bool Won, int Who, double Share, double Time)[n];
        Parallel.For(0, n, i =>
        {
            Clash c = all[(int)((uint)(i * 7919) % all.Length)].C; string me = c.Sides[i % 2].Realm;
            var w = new Battle(c.Open(me, Skill.Hard), new Random(seed * 9000 + i).NextDouble); for (int s = 0; s < 2; s++) w.Appoint(s, w.General(s, Skill.Hard));
            while (w.Won == null && w.T < 1000) { w.Step(); w.Events.Clear(); }
            if (w.Won == null) w.Won = w.Alive[0] / (double)w.Total[0] > w.Alive[1] / (double)w.Total[1];
            int who = c.Sides[0].Aid == null ? 1 : c.Sides[1].Aid == null ? 0 : 2;
            rows[i] = (Odds.Chance(c), c.Read(w, me).Won, who, 0, w.T);
        });
        foreach (int who in new[] { 0, 1, 2 }) if (rows.Count(r => r.Who == who) is int m && m > 0) Console.WriteLine($"{new[] { "攻方有援軍", "守方有援軍", "雙方都有" }[who]} {m} 場：公式說攻方贏 {rows.Where(r => r.Who == who).Average(r => r.Said):P0}，真打 {rows.Where(r => r.Who == who).Average(r => r.Won ? 1.0 : 0):P0}（±{.5 / Math.Sqrt(m):P0}），{rows.Where(r => r.Who == who).Average(r => r.Time):0} 秒");
        for (int b = 0; b < 4; b++) { var l = rows.Where(r => (int)(r.Said * 3.999) == b).ToArray(); if (l.Length > 0) Console.WriteLine($"公式說 {b * 25}%–{b * 25 + 25}%：{l.Length} 場，平均 {l.Average(r => r.Said):P0}，真打 {l.Average(r => r.Won ? 1.0 : 0):P0}"); }
        return 0;
    }

    /// <summary>把這一場的兵力抄下來，之後大地圖怎麼走都不影響。</summary>
    private static Clash Frozen(Clash c)
    {
        Side Copy(Side s) => s == null ? null : new Side { Realm = s.Realm, General = s.General, Hero = s.Hero, Guard = s.Guard, Fit = s.Fit, Drill = s.Drill, Low = s.Low, Late = s.Late, From = s.From, Aid = Copy(s.Aid), Troops = s.Troops.Select(t => new Troop { Id = t.Id, Type = t.Type, N = t.N }).ToList() };
        return new Clash { Kind = c.Kind, Town = c.Town, Cell = c.Cell, Wall = c.Wall, Level = c.Level, Sides = c.Sides.Select(Copy).ToArray() };
    }

    private sealed class Game {
        /// <summary>每二十季各國有幾座城、國力多少。</summary>
        public readonly Dictionary<(string, int), int> Seats = new Dictionary<(string, int), int>();
        public readonly Dictionary<(string, int), double> Might = new Dictionary<(string, int), double>();
 public string[] Rank; public int[] Towns, Fought; public int Sway, Dead, Hands, Wars; public double Slow; public string Where = "", Error; public World W;
        /// <summary>Built：每種建設開工幾次。Revolt、Reborn：叛變和復國。Calm：沒在打仗的大國過了幾季，Poor：其中付不出錢或糧的，Streak：最長連續幾季。</summary>
        public int[] Built = new int[World.Kinds], Tax = new int[3]; public int Revolt, Reborn, Bandit, Calm, Poor, Streak; public double Gold, Grain, Upkeep, Income; public int Count;
        /// <summary>People：每季每個大國平均幾人；Led：軍隊有主將的比例；Fate：戰死、被俘、歸順、贖回、出走、老死、錄用各幾次。Out：軍隊在別國地界的季數，Trip：連續待最久的那趟，Dry：補給見底的季數，Cut、Lost：糧道被截斷、太遠或沒有路的季數，Hosts：軍隊總季數。</summary>
        public double People, Led; public int Checks, Armies, Out, Trip, Trips, Dry, Cut, Lost, Hosts; public int[] Fate = new int[7]; public SortedDictionary<int, (double Income, double Upkeep, double People, double Gold, int N)> Years = new SortedDictionary<int, (double, double, double, double, int)>();
        /// <summary>外交和變法的次數，照名字記。Alone：每一段獨大撐了幾季、有沒有遇到合縱；Bands：每次合縱成立時和十二季後，對象是第二名的幾倍；Rose：每次有一國獨大時和十二季後的倍數、城數。</summary>
        public Dictionary<string, int> Did = new Dictionary<string, int>(); public void Add(string what) => Did[what] = Did.TryGetValue(what, out int n) ? n + 1 : 1; public int Of(string what) => Did.TryGetValue(what, out int n) ? n : 0;
        /// <summary>史事：這一局條件成立過的。</summary>
        public HashSet<string> Could = new HashSet<string>(); public List<(int Seasons, bool Met)> Alone = new List<(int, bool)>(); public List<(double At, double Later)> Bands = new List<(double, double)>(); public List<(double At, double Later, int Had, int Has)> Rose = new List<(double, double, int, int)>(); }

    /// <summary>大事裡有這些字的，外交統計各記一次。</summary>
    private static readonly string[] Talk = { "停戰", "割讓", "向秦稱臣", "向楚稱臣", "向齊稱臣", "向燕稱臣", "向趙稱臣", "向魏稱臣", "向韓稱臣", "不再", "合縱，聯手", "加入合縱", "退出合縱", "合縱散了", "沒有出兵打", "沒有出兵幫", "毀約", "滅周" };
    /// <summary>這一國的國力是其他大國裡最強的幾倍。</summary>
    private static double Lead(World w, string realm) => w.Power(realm) / Math.Max(1, States.Order.Where(r => r != realm && !w.Of(r).Dead).Select(w.Power).DefaultIfEmpty(1).Max());

    /// <summary>量哪一個開局：play 局數 種子 年份。</summary>
    private static int began = 350;
    private static Tale[] Stories => Epoch.Of(began).Stories.Concat(Tales.Mishaps).ToArray();

    private static Game One(int seed)
    {
        var g = new Game();
        World w = g.W = World.Open("", (ulong)seed, began);
        w.Answered = (t, _, i) => g.Add($"{t.Id}/{i}");
        w.Tried = (h, on, plot, done) => { g.Add($"計{plot}{(done == null ? "空" : done.Value ? "成" : "敗")}"); g.Add("用" + h.Realm); g.Add("被" + on); if (w.Season < 60) g.Add("早"); };
        var fought = new HashSet<string>(); var trail = new Dictionary<int, List<int>>();
        int season = 0; var clock = System.Diagnostics.Stopwatch.StartNew();
        var building = new int[w.Towns.Count]; var poor = new Dictionary<string, int>();
        var away = new Dictionary<int, int>(); Dictionary<string, (string Realm, string Holder, int Age, bool Guest)> old = null;
        var signed = new HashSet<(Pact, int)>(); var laws = States.Order.ToDictionary(r => r, r => w.Of(r).Done); int alone = 0, band = -1, rose = -1, seats = 0; bool met = false; double then = 0, high = 0; string at = null, king = null;
        string Near(int c) => Atlas.Places.OrderBy(p => World.Apart(Terrain.Shared.At(p.X, p.Z), c)).First().Name;
        try
        {
            while (w.End == Ending.None)
            {
                Clash c = w.Next();
                if (c != null && w.Season < 20) foreach (Side s in c.Sides) if (!Lords.IsMinor(s.Realm)) fought.Add(s.Realm);
                Regent.Step(w);
                for (int i = 0; i < building.Length; i++) { int b = w.Towns[i].Building; if (b != building[i] && b != 0) g.Built[b]++; building[i] = b; }
                if (w.Season == season) continue;
                season = w.Season;
                foreach (Tale t in Stories) if (t.Realm != null && (w.Told.ContainsKey(t.Id) || !w.Of(t.Realm).Dead && w.Ripe(t, t.Realm))) g.Could.Add(t.Id);
                if (season % 20 == 0) foreach (string id in States.Order) { g.Seats[(id, season)] = w.TownsOf(id).Count(); g.Might[(id, season)] = w.Power(id); }
                foreach (Realm r in w.Realms.Where(r => !r.Minor && !r.Dead))
                {
                    bool war = w.Realms.Any(x => !x.Dead && w.AtWar(r.Id, x.Id)), bad = r.Broke || r.Hungry;
                    g.Tax[r.Tax]++; g.Bandit += w.TownsOf(r.Id).Count(w.Bandits);
                    poor[r.Id] = bad && !war ? (poor.TryGetValue(r.Id, out int was) ? was : 0) + 1 : 0;
                    if (!war) { g.Calm++; if (bad) g.Poor++; }
                    if (poor[r.Id] > g.Streak) { g.Streak = poor[r.Id]; }
                    if (season % 20 == 0) { var y = g.Years.TryGetValue(season, out var v) ? v : default; g.Years[season] = (y.Income + w.Income(r.Id), y.Upkeep + w.Upkeep(r.Id), y.People + w.TownsOf(r.Id).Sum(t => t.People), y.Gold + r.Gold, y.N + 1); }
                }
                g.Slow = Math.Max(g.Slow, clock.Elapsed.TotalSeconds); clock.Restart();
                foreach (Pact p in w.Pacts) for (int t = 0; t < p.Signed.Length; t++) if (p.Signed[t] ? signed.Add((p, t)) : signed.Remove((p, t))) g.Add((p.Signed[t] ? "簽" : "解除") + World.Treaties[t]);
                foreach (string id in States.Order) { int done = w.Of(id).Done; foreach (Law l in Laws.All) if ((done & ~laws[id] & 1 << l.Id) != 0) g.Add(l.Name); laws[id] = done; }
                foreach ((int when, string text) in w.News) if (when == season - 1) foreach (string word in Talk) if (text.Contains(word)) g.Add(word.EndsWith("稱臣") && word != "不再" ? "稱臣" : word);
                if (w.Feared != null) { alone++; met |= w.Union != null; } else if (alone > 0) { g.Alone.Add((alone, met)); alone = 0; met = false; }
                if (w.Feared != null && rose < 0) { rose = season; king = w.Feared; high = Lead(w, king); seats = w.TownsOf(king).Count(); }
                if (rose >= 0 && season == rose + 12) g.Rose.Add((high, w.Of(king).Dead ? 0 : Lead(w, king), seats, w.TownsOf(king).Count()));
                if (rose >= 0 && season >= rose + 12 && w.Feared == null) rose = -1;
                if (w.Union != null) g.Add("合縱的季數");
                if (w.Union != null && band < 0) { band = season; at = w.Union.Target; then = Lead(w, at); }
                if (band >= 0 && season == band + 12) g.Bands.Add((then, w.Of(at).Dead ? 0 : Lead(w, at)));
                if (band >= 0 && season >= band + 12 && w.Union == null) band = -1;
                foreach (string id in States.Order.Where(id => !w.Of(id).Dead)) { g.People += w.HeroesOf(id).Count(); g.Checks++; foreach (Host h in w.HostsOf(id).Where(h => h.Troops.Count >= 4)) { g.Armies++; if (h.Hero != null) g.Led++; } }
                foreach (Host h in w.Hosts.Where(h => !Lords.IsMinor(h.Realm)))
                {
                    g.Hosts++;
                    int n = away.TryGetValue(h.Id, out int had) ? had : 0;
                    if (w.Lord(h.Cell) is string lord && lord != h.Realm) { g.Out++; if (n == 0) g.Trips++; n++; if (h.Supply == 0) g.Dry++; if (!w.Of(h.Realm).Minor) { var line = w.Line(h); if (line.Cut != null) g.Cut++; else if (line.From == null) g.Lost++; } } else n = 0;
                    away[h.Id] = n; g.Trip = Math.Max(g.Trip, n);
                }
                var now = w.Heroes.GroupBy(h => h.Name).ToDictionary(x => x.Key, x => (x.First().Realm, x.First().Holder, w.AgeOf(x.First()), x.First().Visit != null));
                if (old != null) foreach (var e in old)
                {
                    bool here = now.TryGetValue(e.Key, out var x);
                    if (!here) { if (e.Value.Realm != "") g.Fate[w.News.Any(q => q.Season >= season - 1 && q.Text.Contains(e.Key + "過世")) ? 5 : 0]++; continue; }
                    if (x.Holder != null && e.Value.Holder == null) g.Fate[1]++;
                    if (e.Value.Holder != null && x.Holder == null) g.Fate[x.Realm == e.Value.Holder ? 2 : 3]++;
                    else if (e.Value.Holder == null && x.Holder == null && e.Value.Realm != "" && x.Realm != "" && x.Realm != e.Value.Realm) g.Fate[4]++;
                    if (e.Value.Realm == "" && x.Realm != "" && e.Value.Guest) g.Fate[6]++;
                }
                old = now;
                foreach ((int when, string text) in w.News) if (when == season - 1) { if (text.Contains("攻下")) g.Hands++; if (text.Contains("宣戰")) g.Wars++; if (text.Contains("叛變")) g.Revolt++; if (text.Contains("復國")) g.Reborn++; if (seed == 1 && Environment.GetEnvironmentVariable("LOG") != null) Console.WriteLine($"{when} {text}"); }
                foreach (Host h in w.Hosts)
                {
                    if (!trail.TryGetValue(h.Id, out List<int> l)) trail[h.Id] = l = new List<int>();
                    l.Add(h.Cell);
                    int back = 0;
                    for (int k = l.Count - 1; k >= 2 && l[k] == l[k - 2] && l[k] != l[k - 1]; k--) back++;
                    if (back > g.Sway) { g.Sway = back; g.Where = $"第 {season} 季 {Lords.Name(h.Realm)} {Near(l[l.Count - 2])}（{World.Apart(l[l.Count - 1], l[l.Count - 2]):0} 公里外）{Near(l[l.Count - 1])} 目標 {(h.Aim < 0 ? "無" : w.Towns[h.Aim].Name)} {h.Troops.Count} 隊 {string.Join("、", w.Hosts.Where(e => w.Hostile(e.Realm, h.Realm) && World.Apart(e.Cell, h.Cell) < 200).Select(e => Lords.Name(e.Realm) + (int)World.Apart(e.Cell, h.Cell) + (e.Siege >= 0 ? "圍" + w.Towns[e.Siege].Name : "") + $" 勝算{Odds.Chance(w.SideOf(h), w.SideOf(e)):0.00}"))}"; }
                }
            }
        }
        catch (Exception e) { g.Error = e.ToString(); }
        if (alone > 0) g.Alone.Add((alone, met));
        g.Rank = w.Ranking().ToArray(); g.Towns = g.Rank.Select(r => w.TownsOf(r).Count()).ToArray(); g.Fought = new[] { fought.Count };
        return g;
    }

    private static int Play(string[] args)
    {
        int n = args.Length > 1 ? int.Parse(args[1]) : 50, seed = args.Length > 2 ? int.Parse(args[2]) : 1;
        if (args.Length > 3) began = int.Parse(args[3]);
        var all = new Game[n];
        Terrain.Shared.At(0, 0);
        Parallel.For(0, n, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount }, i => all[i] = One(seed + i));
        foreach (Game g in all.Where(g => g.Error != null).Take(3)) Console.WriteLine(g.Error);
        Console.WriteLine($"{n} 局：出錯 {all.Count(g => g.Error != null)}，統一 {all.Count(g => g.W.End == Ending.Unified)}，最慢一季 {all.Max(g => g.Slow):0.00} 秒（同時跑多局），前 20 季打過仗的大國平均 {all.Average(g => g.Fought[0]):0.0}、最少 {all.Min(g => g.Fought[0])}");
        Console.WriteLine($"每局：宣戰 {all.Average(g => g.Wars):0}、城易手 {all.Average(g => g.Hands):0}、剩下的大國 {all.Average(g => g.Rank.Length):0.0}、第一名平均 {all.Average(g => g.Towns.FirstOrDefault()):0.0} 城（最多 {all.Max(g => g.Towns.FirstOrDefault())}）");
        foreach (string id in States.Order) Console.WriteLine($"{States.All[id].Name}：第一 {100.0 * all.Count(g => g.Rank.FirstOrDefault() == id) / n,3:0}%　亡國 {100.0 * all.Count(g => !g.Rank.Contains(id)) / n,3:0}%　平均 {all.Average(g => g.W.TownsOf(id).Count()):0.0} 城");
        string Course(string id, Func<Game, int, double> of, string how) => string.Join(" ", new[] { 20, 40, 60, 80, 100, 120 }.Select(y => all.Average(g => of(g, y)).ToString(how)));
        foreach (string id in States.Order) Console.WriteLine($"  {Lords.Name(id)} 每二十季：城 {Course(id, (g, y) => g.Seats.TryGetValue((id, y), out int c) ? c : 0, "0.0")}　國力 {Course(id, (g, y) => g.Might.TryGetValue((id, y), out double c) ? c : 0, "0")}");
        int days = all.Sum(g => g.Tax.Sum());
        Console.WriteLine("開工（每局）：" + string.Join("、", Works.All.Select(k => $"{k.Name} {all.Average(g => g.Built[k.Kind]):0.0}")));
        Console.WriteLine($"每局叛變 {all.Average(g => g.Revolt):0.0}（最多 {all.Max(g => g.Revolt)}，沒有叛變的局 {all.Count(g => g.Revolt == 0)}）、復國 {all.Average(g => g.Reborn):0.0}、鬧盜賊的城季 {all.Average(g => g.Bandit):0}；稅輕 {100.0 * all.Sum(g => g.Tax[0]) / days:0}% 重 {100.0 * all.Sum(g => g.Tax[2]) / days:0}%；沒打仗時欠餉或缺糧 {100.0 * all.Sum(g => g.Poor) / Math.Max(1, all.Sum(g => g.Calm)):0.0}%，最長連續 {all.Max(g => g.Streak)} 季");
        foreach (int y in new[] { 20, 40, 60, 80, 100 }) { var v = all.Where(g => g.Years.ContainsKey(y)).Select(g => g.Years[y]).ToArray(); double c = v.Sum(x => x.N); if (c > 0) Console.WriteLine($"第 {y} 季每國平均：收入 {v.Sum(x => x.Income) / c:0}、維護 {v.Sum(x => x.Upkeep) / c:0}、人口 {v.Sum(x => x.People) / c:0}、存金 {v.Sum(x => x.Gold) / c:0}"); }
        Console.WriteLine($"武將：每國平均 {all.Sum(g => g.People) / all.Sum(g => g.Checks):0.0} 人，軍隊有主將的 {100 * all.Sum(g => g.Led) / all.Sum(g => g.Armies):0}%；每局 " + string.Join("、", new[] { "戰死", "被俘", "歸順", "放回或贖回", "出走", "老死", "錄用" }.Select((k, i) => $"{k} {all.Average(g => g.Fate[i]):0.0}")));
        Console.WriteLine($"補給：每局出境 {all.Average(g => g.Trips):0} 趟，平均 {all.Sum(g => g.Out) / (double)all.Sum(g => g.Trips):0.0} 季、最長 {all.Max(g => g.Trip)} 季；補給見底佔在外 {100.0 * all.Sum(g => g.Dry) / all.Sum(g => g.Out):0.0}%、佔全部 {100.0 * all.Sum(g => g.Dry) / all.Sum(g => g.Hosts):0.0}%；在外時糧道被截 {100.0 * all.Sum(g => g.Cut) / all.Sum(g => g.Out):0.0}%、太遠 {100.0 * all.Sum(g => g.Lost) / all.Sum(g => g.Out):0.0}%");
        double Each(string what) => all.Average(g => g.Of(what));
        Console.WriteLine($"外交（每局）：" + string.Join("、", World.Treaties.Select(t => $"{t} {Each("簽" + t):0.0}（解除 {Each("解除" + t):0.0}）")) + $"、停戰 {Each("停戰"):0.0}、割城 {Each("割讓"):0.0}、稱臣 {Each("稱臣"):0.0}、盟國沒來 {Each("沒有出兵幫"):0.0}、毀約 {Each("毀約"):0.00}、滅周 {Each("滅周"):0.00}");
        var alone = all.SelectMany(g => g.Alone).ToArray(); var lasted = alone.Where(a => a.Seasons > 4).ToArray(); var bands = all.SelectMany(g => g.Bands).ToArray();
        Console.WriteLine($"獨大：每局 {alone.Length / (double)n:0.00} 次、平均 {(alone.Length == 0 ? 0 : alone.Average(a => a.Seasons)):0.0} 季，超過四季的 {lasted.Length} 次裡遇到合縱的 {lasted.Count(a => a.Met)}；合縱成立每局 {Each("合縱，聯手"):0.00} 次、共 {Each("合縱的季數"):0.0} 季，加入 {Each("加入合縱"):0.0}、退出 {Each("退出合縱"):0.0}、沒出兵 {Each("沒有出兵打"):0.0}；成立時對第二名 {(bands.Length == 0 ? 0 : bands.Average(b => b.At)):0.00} 倍，十二季後 {(bands.Length == 0 ? 0 : bands.Average(b => b.Later)):0.00} 倍（{bands.Length} 次）");
        var rose = all.SelectMany(g => g.Rose).ToArray(); if (rose.Length > 0) Console.WriteLine($"獨大以後十二季：對第二名 {rose.Average(r => r.At):0.00} → {rose.Average(r => r.Later):0.00} 倍，城 {rose.Average(r => r.Had):0.0} → {rose.Average(r => r.Has):0.0}，倍數變小的 {100.0 * rose.Count(r => r.Later < r.At) / rose.Length:0}%、不到 1.2 倍的 {100.0 * rose.Count(r => r.Later < 1.2) / rose.Length:0}%（{rose.Length} 次）");
        Console.WriteLine($"變法：每國推行 {all.Average(g => Laws.All.Sum(l => g.Of(l.Name))) / 7:0.0} 條；每局 " + string.Join("、", Laws.All.Select(l => $"{l.Name} {Each(l.Name):0.0}")));
        int Plot(int k, string how) => all.Sum(g => g.Of($"計{k}{how}"));
        int[] kinds = { Plots.Divide, Plots.Court, Plots.Rumor, Plots.Discord }; string Rate(int won, int lost) => $"成 {100.0 * won / Math.Max(1, won + lost):0}%";
        Console.WriteLine($"用計：每局 {kinds.Sum(k => Plot(k, "成") + Plot(k, "敗") + Plot(k, "空")) / (double)n:0.0} 次（前十五年 {Each("早"):0.0}），{Rate(kinds.Sum(k => Plot(k, "成")), kinds.Sum(k => Plot(k, "敗")))}；" + string.Join("、", kinds.Select(k => $"{Plots.Name(k)} {(Plot(k, "成") + Plot(k, "敗") + Plot(k, "空")) / (double)n:0.0}（{Rate(Plot(k, "成"), Plot(k, "敗"))}，白跑 {Plot(k, "空") / (double)n:0.0}）"))
            + "；用的 " + string.Join(" ", States.Order.Select(r => $"{Lords.Name(r)}{Each("用" + r):0.0}")) + "；被用 " + string.Join(" ", States.Order.Select(r => $"{Lords.Name(r)}{Each("被" + r):0.0}")));
        Console.WriteLine($"史事和天災：每局 {all.Average(g => Stories.Sum(t => t.Options.Select((_, i) => g.Of($"{t.Id}/{i}")).Sum())):0.0} 件");
        foreach (Tale t in Stories)
        {
            int[] picks = t.Options.Select((_, i) => all.Sum(g => g.Of($"{t.Id}/{i}"))).ToArray(); int could = all.Count(g => g.Could.Contains(t.Id)), told = all.Count(g => g.W.Told.ContainsKey(t.Id));
            Console.WriteLine($"  {t.Title}{(t.Realm == null ? $"：每局 {picks.Sum() / (double)n:0.0} 次" : $"（{Lords.Name(t.Realm)}）：條件成立 {could} 局，發生 {told}（{100.0 * told / Math.Max(1, could):0}%）")}；" + string.Join("、", t.Options.Select((o, i) => $"{(o.Past ? "◎" : "")}{(o.Text.Length > 8 ? o.Text.Substring(0, 8) : o.Text)} {100.0 * picks[i] / Math.Max(1, picks.Sum()):0}%")));
        }
        Console.WriteLine($"來回晃：最長 {all.Max(g => g.Sway)} 季，超過 6 季的有 {all.Count(g => g.Sway > 6)} 局");
        foreach (Game g in all.Where(g => g.Sway > 6).Take(12)) Console.WriteLine($"  {g.Sway}：{g.Where}");
        return 0;
    }

    private static int Mix(int a, int b, double k)
    {
        int Of(int s) => (int)((a >> s & 255) * (1 - k) + (b >> s & 255) * k);
        return Of(16) << 16 | Of(8) << 8 | Of(0);
    }
}
