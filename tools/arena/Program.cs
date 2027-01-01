using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Zhanguo.Core;

/// <summary>
/// 電腦對電腦打很多場，看平衡和節奏。用法：dotnet run -c Release --project tools/arena -- [每組場數，預設 2] [起始種子] [軍費]
/// 驗收 AI：… -- ai [場數] [難度 easy|normal|hard] [起始種子]，新 AI 對舊 AI，兩邊同一國、同樣的兵，輪流當兩邊。
/// 驗收部隊長：… -- wits [場數，預設 28]，玩家完全不下命令，比較有沒有部隊長的兵力差（同一場比兩次，附誤差）。
/// 城牆值多少：… -- siege [場數] [城牆等級] [倍數] [種子] [軍費]，攻方的軍費是守方的幾倍，看攻方勝率。五成的那個倍數就是城牆的份量。
/// 主將能力和開戰狀況：… -- edge [場數] [甲方] [乙方] [種子]，一方寫成 統/勇/士氣先扣/疲勞，例如 90/90 30/30，或 50/50/20 50/50。
/// 每一組兩邊都當過先手。輸出七國勝率、平均戰鬥時間、接戰後的傷亡，和「身後有敵人」的比例。
/// 被包抄的隊伍身後本來就會有敵人，所以另外列出沒被包抄的隊伍（陣線完整時應接近 0）。
/// </summary>
internal static class Arena
{
    private sealed class Row { public string A, B, Map; public bool? Won; public double Time, Contact = -1, Mixed; public int Samples, Free, Loose, Loss0, Loss1; public double Left; public int[] Total; }

    private static int budget = 1500;

    /// <summary>和遊戲一樣每場隨機產生地圖；設了環境變數 FIXED 就用三張固定的。</summary>
    private static string Ground(string map, int seed) => Environment.GetEnvironmentVariable("FIXED") != null ? map : $"{map}:{seed}";

    private static Row Play(string a, string b, string map, int seed)
    {
        var r = new Random(seed);
        var w = new Battle(Army.Field(a, b, Ground(map, seed), budget), r.NextDouble);
        w.Appoint(0, new Commander(w, 0, Skill.Hard)); w.Appoint(1, new Commander(w, 1, Skill.Hard));
        var row = new Row { A = a, B = b, Map = map, Total = (int[])w.Total.Clone() };
        while (w.Won == null && w.T < 900)
        {
            w.Step(); w.Events.Clear();
            if (row.Contact < 0 && w.Units.Count(u => u.Busy > 5) >= 2) row.Contact = w.T;
            if (w.Tick % 150 == 0 && row.Contact >= 0) Mix(w, row);
        }
        row.Won = w.Won; row.Time = w.T; row.Loss0 = w.Kills[1]; row.Loss1 = w.Kills[0];
        row.Left = 100 * (w.Alive[0] / (double)w.Total[0] - w.Alive[1] / (double)w.Total[1]);
        return row;
    }

    private static void Mix(Battle w, Row row)
    {
        foreach (Unit u in w.Units)
        {
            if (u.Rout || u.T.Cav || u.Busy < u.Men.Count * .15) continue;
            foreach (Man m in u.Men)
            {
                row.Samples++;
                if (u.Sides == 0) row.Free++;
                double c = M.Cos(u.A), s = M.Sin(u.A);
                foreach (Man o in w.Men)
                {
                    if (o.U.Side == u.Side || o.U.T.Cav || o.U.Rout) continue;
                    double dx = o.X - m.X, dz = o.Z - m.Z, d = dx * dx + dz * dz;
                    if (d > 36 || d < 2.25 || (dx * c + dz * s) / Math.Sqrt(d) > -.7) continue;
                    row.Mixed++; if (u.Sides == 0) row.Loose++; break;
                }
            }
        }
    }

    private static void Wits(string[] args)
    {
        int n = args.Length > 1 ? int.Parse(args[1]) : 28;
        string[] s = { "qin", "chu", "qi", "yan", "zhao", "wei", "han" }, maps = { "plain", "pass", "river" };
        double Left(bool on, int i)
        {
            var w = new Battle(Army.Field(s[i % 7], s[(i + 1 + i / 7 % 6) % 7], maps[i % 3], budget), new Random(i + 1).NextDouble);
            if (on) w.Appoint(0, new Officers(w, 0));
            while (w.Won == null && w.T < 180) { w.Step(); w.Events.Clear(); }
            return w.Alive[0] / (double)w.Total[0] - w.Alive[1] / (double)w.Total[1];
        }
        var d = new double[n];
        Parallel.For(0, n, new ParallelOptions { MaxDegreeOfParallelism = 3 }, i => d[i] = Left(true, i) - Left(false, i));
        double mean = d.Average();
        Console.WriteLine($"{n} 場：有部隊長平均多剩 {mean:P1}（誤差 ±{Math.Sqrt(d.Sum(x => (x - mean) * (x - mean)) / n / Math.Max(1, n - 1)):P1}），{d.Count(x => x > 0)} 場較好");
    }

    private static void Duel(string[] args)
    {
        int games = args.Length > 1 ? int.Parse(args[1]) : 42;
        Skill skill = args.Length > 2 ? (Skill)Enum.Parse(typeof(Skill), args[2], true) : Skill.Hard;
        int seed = args.Length > 3 ? int.Parse(args[3]) : 500;
        string[] ids = { "qin", "chu", "qi", "yan", "zhao", "wei", "han" }, maps = { "plain", "pass", "river" };
        var rows = new (string Id, string Map, Style Style, bool? Won, double Time)[games];
        var left = new double[games];
        Parallel.For(0, games, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 1) }, i =>
        {
            string id = ids[i / 2 % 7], map = maps[i / 2 % 3];
            var r = new Random(seed + i / 2);
            var w = new Battle(Army.Field(id, id, Ground(map, seed + i / 2), 1500), r.NextDouble);
            int s = i % 2;
            var c = new Commander(w, s, skill);
            Style first = default;
            w.Appoint(s, c); w.Appoint(1 - s, new Zhanguo.Tests.OldCommander(w, 1 - s));
            while (w.Won == null && w.T < 300) { w.Step(); w.Events.Clear(); if (w.Tick == 31) first = c.Style; }
            double a = w.Alive[s] / (double)w.Total[s], b = w.Alive[1 - s] / (double)w.Total[1 - s];
            left[i] = a - b;
            rows[i] = (id, map, first, w.Won == null ? a > b : w.Won == (s == 0), w.T);      // 五分鐘還沒完，剩的人多算贏
        });
        string Rate(IEnumerable<(string Id, string Map, Style Style, bool? Won, double Time)> l) => $"{100.0 * l.Count(r => r.Won == true) / l.Count():0}%（{l.Count()}）";
        Console.WriteLine($"{skill} 對舊 AI：勝率 {Rate(rows)}，平均 {rows.Average(r => r.Time):0} 秒，超過五分鐘 {rows.Count(r => r.Time >= 300)}，剩餘兵力差 {100 * left.Average():+0.0;-0.0} ± {100 * Math.Sqrt(left.Select(d => (d - left.Average()) * (d - left.Average())).Average() / games):0.0} 個百分點");
        for (int i = 0; i < games; i++) if (rows[i].Won != true) Console.WriteLine($"  輸 {rows[i].Id} {rows[i].Map} 種子{seed + i / 2} 新AI在{i % 2} {rows[i].Style} {rows[i].Time:0}秒 {100 * left[i]:+0;-0}");
        Console.WriteLine(string.Join(" ", rows.GroupBy(r => r.Map).Select(g => $"{g.Key} {Rate(g)}")));
        Console.WriteLine(string.Join(" ", rows.GroupBy(r => r.Style).Select(g => $"{g.Key} {Rate(g)}")));
        Console.WriteLine(string.Join(" ", rows.GroupBy(r => r.Id).Select(g => $"{g.Key} {Rate(g)}")));
    }

    /// <summary>同一國、同樣的兵，只差主將的能力或開戰時的狀況，看勝率差多少。一邊寫成 統/勇/士氣先扣/疲勞，例如 90/90 或 50/50/20。</summary>
    private static void Edge(string[] args)
    {
        int games = args.Length > 1 ? int.Parse(args[1]) : 84, seed = args.Length > 4 ? int.Parse(args[4]) : 700;
        double[][] side = { Parse(args.Length > 2 ? args[2] : "90/90"), Parse(args.Length > 3 ? args[3] : "30/30") };
        double[] Parse(string t) { var v = new double[] { 50, 50, 0, 0 }; string[] f = t.Split('/'); for (int i = 0; i < f.Length; i++) v[i] = double.Parse(f[i]); return v; }
        string[] ids = { "qin", "chu", "qi", "yan", "zhao", "wei", "han" }, maps = { "plain", "pass", "river" };
        var won = new double[games];
        var left = new double[games];
        Parallel.For(0, games, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 1) }, i =>
        {
            string id = ids[i / 2 % 7];
            Scenario sc = Army.Field(id, id, Ground(maps[i / 2 % 3], seed + i / 2), budget);
            int a = i % 2;      // 同一張圖各當一次南邊
            for (int s = 0; s < 2; s++)
            {
                double[] v = side[s == a ? 0 : 1];
                foreach (Squad q in sc.Armies[s].Units) { q.Command = (int)v[0]; q.Valor = (int)v[1]; q.Spirit = v[2]; q.Tired = v[3]; }
            }
            var w = new Battle(sc, new Random(seed + i / 2).NextDouble);
            w.Appoint(0, new Commander(w, 0, Skill.Hard)); w.Appoint(1, new Commander(w, 1, Skill.Hard));
            while (w.Won == null && w.T < 600) { w.Step(); w.Events.Clear(); }
            left[i] = w.Alive[a] / (double)w.Total[a] - w.Alive[1 - a] / (double)w.Total[1 - a];
            won[i] = w.Won == null ? left[i] > 0 ? 1 : 0 : w.Won == (a == 0) ? 1 : 0;
        });
        double p = won.Average();
        Console.WriteLine($"{games} 場：{args.ElementAtOrDefault(2) ?? "90/90"} 對 {args.ElementAtOrDefault(3) ?? "30/30"} 勝率 {p:P0}（誤差 ±{Math.Sqrt(p * (1 - p) / games):P0}），剩餘兵力差 {100 * left.Average():+0.0;-0.0}");
    }

    private static void Siege(string[] args)
    {
        int games = args.Length > 1 ? int.Parse(args[1]) : 42, level = args.Length > 2 ? int.Parse(args[2]) : 2, seed = args.Length > 4 ? int.Parse(args[4]) : 500, gold = args.Length > 5 ? int.Parse(args[5]) : 1800;
        double times = args.Length > 3 ? double.Parse(args[3]) : new[] { 1.3, 1.5, 1.8, 2.2 }[level];
        string[] ids = { "qin", "chu", "qi", "yan", "zhao", "wei", "han" };
        var rows = new (bool Won, double Time, double A, double D, bool Gate, double Hold, int Up)[games];
        Parallel.For(0, games, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 1) }, i =>
        {
            string a = ids[i % 7], d = ids[(i % 7 + 1 + i / 7 % 6) % 7];
            int holder = i % 2;
            var r = new Random(seed + i);
            var mine = Army.SiegePicks(a, gold, r.NextDouble); var theirs = Army.SiegePicks(d, (int)(gold / times), r.NextDouble);      // 和遊戲裡電腦帶的一樣
            var w = new Battle(Army.Siege(holder == 1 ? a : d, holder == 1 ? d : a, $"siege:{seed + i}:{level}:{holder}", gold, holder == 1 ? mine : theirs, holder == 1 ? theirs : mine), r.NextDouble);
            for (int s = 0; s < 2; s++) w.Appoint(s, w.General(s, Skill.Hard));
            int up = 0;
            while (w.Won == null) { w.Step(); w.Events.Clear(); if (w.Tick % 300 == 0) up = Math.Max(up, w.Men.Count(m => m.Up && m.U.Side != holder && !m.U.Rout)); }
            rows[i] = (w.Won == (holder == 1), w.T, w.Alive[1 - holder] / (double)w.Total[1 - holder], w.Alive[holder] / (double)w.Total[holder], w.Gate.Free, w.Hold, up);
        });
        for (int i = 0; i < games; i++)
            if (rows[i].Time > 600) Console.WriteLine($"  拖很久：第 {i} 場 {ids[i % 7]} 攻 {ids[(i % 7 + 1 + i / 7 % 6) % 7]}，{rows[i].Time:F0} 秒，{(rows[i].Won ? "攻下" : "守住")}，攻剩 {100 * rows[i].A:F0} % 守剩 {100 * rows[i].D:F0} %，門{(rows[i].Gate ? "開" : "關")}，旗臺 {rows[i].Hold:F2}");
        double win = rows.Average(r => r.Won ? 1.0 : 0);
        Console.WriteLine($"{games} 場，{level} 級城牆，攻方軍費 {times:F2} 倍：攻方勝率 {100 * win:F0} %（誤差 ±{100 * Math.Sqrt(win * (1 - win) / games):F0}），{rows.Average(r => r.Time):F0} 秒（最長 {rows.Max(r => r.Time):F0}）");
        Console.WriteLine($"剩下 攻 {100 * rows.Average(r => r.A):F0} % 守 {100 * rows.Average(r => r.D):F0} %，門開 {100 * rows.Average(r => r.Gate ? 1.0 : 0):F0} %，佔旗臺破城 {100 * rows.Average(r => r.Hold >= 1 ? 1.0 : 0):F0} %，同時在牆上最多 {rows.Average(r => r.Up):F0} 人");
    }

    /// <summary>試數值：環境變數 TUNE="jinnu.Range=90,wuzu.Cost=240"，不必改程式就能比較。</summary>
    private static void Tune(string list)
    {
        foreach (string one in (list ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] a = one.Split('.', 2), b = a[1].Split('=');
            double v = double.Parse(b[1]);
            if (b[0] == "Cost") { Units.Cost[a[0]] = ((int)v, Units.Cost[a[0]].Keep); continue; }
            var f = typeof(UnitType).GetField(b[0]);
            f.SetValue(Units.Types[a[0]], Convert.ChangeType(v, f.FieldType));
        }
    }

    private static void Main(string[] args)
    {
        Tune(Environment.GetEnvironmentVariable("TUNE"));
        if (args.Length > 0 && args[0] == "ai") { Duel(args); return; }
        if (args.Length > 0 && args[0] == "wits") { Wits(args); return; }
        if (args.Length > 0 && args[0] == "edge") { Edge(args); return; }
        if (args.Length > 0 && args[0] == "siege") { Siege(args); return; }
        int games = args.Length > 0 ? int.Parse(args[0]) : 2, seed = args.Length > 1 ? int.Parse(args[1]) : 1000;
        if (args.Length > 2) budget = int.Parse(args[2]);
        string[] ids = { "qin", "chu", "qi", "yan", "zhao", "wei", "han" }, maps = { "plain", "pass", "river" };
        var jobs = new List<(string, string, string, int)>();
        foreach (string a in ids) foreach (string b in ids) if (a != b) for (int g = 0; g < games; g++) jobs.Add((a, b, maps[(jobs.Count + g) % 3], seed + jobs.Count));
        string only = Environment.GetEnvironmentVariable("ONLY");      // 只打和這一國有關的場次，調價時比較快
        if (only != null) jobs.RemoveAll(j => j.Item1 != only && j.Item2 != only);
        var rows = new Row[jobs.Count];
        Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 1) }, i => rows[i] = Play(jobs[i].Item1, jobs[i].Item2, jobs[i].Item3, jobs[i].Item4));
        double Avg(Func<Row, double> f) => rows.Average(f);
        Console.WriteLine($"{rows.Length} 場：接戰 {Avg(r => r.Contact):0} 秒，結束 {Avg(r => r.Time):0} 秒（最長 {rows.Max(r => r.Time):0}），沒分勝負 {rows.Count(r => r.Won == null)}，先手勝率 {100.0 * rows.Count(r => r.Won == true) / rows.Length:0}%");
        Console.WriteLine($"傷亡：勝方 {Avg(r => 100.0 * (r.Won == true ? r.Loss0 : r.Loss1) / r.Total[r.Won == true ? 0 : 1]):0}%，敗方 {Avg(r => 100.0 * (r.Won == true ? r.Loss1 : r.Loss0) / r.Total[r.Won == true ? 1 : 0]):0}%；身後有敵人 {100 * rows.Sum(r => r.Mixed) / Math.Max(1, rows.Sum(r => r.Samples)):0.0}%，沒被包抄的隊伍 {100.0 * rows.Sum(r => r.Loose) / Math.Max(1, rows.Sum(r => r.Free)):0.0}%");
        foreach (string id in ids)
        {
            List<Row> mine = rows.Where(r => r.A == id || r.B == id).ToList();
            if (mine.Count == 0) continue;
            Console.WriteLine($"{States.All[id].Name} 勝率 {100.0 * mine.Count(r => r.Won == (r.A == id)) / mine.Count,3:0}%  兵力差 {mine.Average(r => r.A == id ? r.Left : -r.Left),5:+0;-0}  " + string.Join(" ", maps.Select(m => { var k = mine.Where(r => r.Map == m).ToList(); return $"{m} {100.0 * k.Count(r => r.Won == (r.A == id)) / Math.Max(1, k.Count):0}%"; })));
        }
    }
}
