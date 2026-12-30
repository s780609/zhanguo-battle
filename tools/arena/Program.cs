using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Zhanguo.Core;

/// <summary>
/// 電腦對電腦打很多場，看平衡和節奏。用法：dotnet run -c Release --project tools/arena -- [每組場數，預設 2]
/// 每一組兩邊都當過先手。輸出七國勝率、平均戰鬥時間、接戰後的傷亡，和「身後有敵人」的比例（陣線完整時應接近 0）。
/// </summary>
internal static class Arena
{
    private sealed class Row { public string A, B, Map; public bool? Won; public double Time, Contact = -1, Mixed; public int Samples, Loss0, Loss1; public int[] Total; }

    private static Row Play(string a, string b, string map, int seed)
    {
        var r = new Random(seed);
        var w = new Battle(Army.Field(a, b, map, 1500), r.NextDouble);
        foreach (Unit u in w.Units) u.Cmd = true;
        var row = new Row { A = a, B = b, Map = map, Total = (int[])w.Total.Clone() };
        while (w.Won == null && w.T < 900)
        {
            w.Step(); w.Events.Clear();
            if (row.Contact < 0 && w.Units.Count(u => u.Busy > 5) >= 2) row.Contact = w.T;
            if (w.Tick % 150 == 0 && row.Contact >= 0) Mix(w, row);
        }
        row.Won = w.Won; row.Time = w.T; row.Loss0 = w.Kills[1]; row.Loss1 = w.Kills[0];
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
                double c = M.Cos(u.A), s = M.Sin(u.A);
                foreach (Man o in w.Men)
                {
                    if (o.U.Side == u.Side || o.U.T.Cav || o.U.Rout) continue;
                    double dx = o.X - m.X, dz = o.Z - m.Z, d = dx * dx + dz * dz;
                    if (d > 36 || d < 2.25 || (dx * c + dz * s) / Math.Sqrt(d) > -.7) continue;
                    row.Mixed++; break;
                }
            }
        }
    }

    private static void Main(string[] args)
    {
        int games = args.Length > 0 ? int.Parse(args[0]) : 2;
        string[] ids = { "qin", "chu", "qi", "yan", "zhao", "wei", "han" }, maps = { "plain", "pass", "river" };
        var jobs = new List<(string, string, string, int)>();
        foreach (string a in ids) foreach (string b in ids) if (a != b) for (int g = 0; g < games; g++) jobs.Add((a, b, maps[(jobs.Count + g) % 3], 1000 + jobs.Count));
        var rows = new Row[jobs.Count];
        Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 1) }, i => rows[i] = Play(jobs[i].Item1, jobs[i].Item2, jobs[i].Item3, jobs[i].Item4));
        double Avg(Func<Row, double> f) => rows.Average(f);
        Console.WriteLine($"{rows.Length} 場：接戰 {Avg(r => r.Contact):0} 秒，結束 {Avg(r => r.Time):0} 秒（最長 {rows.Max(r => r.Time):0}），沒分勝負 {rows.Count(r => r.Won == null)}，先手勝率 {100.0 * rows.Count(r => r.Won == true) / rows.Length:0}%");
        Console.WriteLine($"傷亡：勝方 {Avg(r => 100.0 * (r.Won == true ? r.Loss0 : r.Loss1) / r.Total[r.Won == true ? 0 : 1]):0}%，敗方 {Avg(r => 100.0 * (r.Won == true ? r.Loss1 : r.Loss0) / r.Total[r.Won == true ? 1 : 0]):0}%；身後有敵人 {100 * rows.Sum(r => r.Mixed) / Math.Max(1, rows.Sum(r => r.Samples)):0.0}%");
        foreach (string id in ids)
        {
            List<Row> mine = rows.Where(r => r.A == id || r.B == id).ToList();
            Console.WriteLine($"{States.All[id].Name} 勝率 {100.0 * mine.Count(r => r.Won == (r.A == id)) / mine.Count,3:0}%  " + string.Join(" ", maps.Select(m => { var k = mine.Where(r => r.Map == m).ToList(); return $"{m} {100.0 * k.Count(r => r.Won == (r.A == id)) / Math.Max(1, k.Count):0}%"; })));
        }
    }
}
