using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Zhanguo.Core;

/// <summary>
/// 量「部隊擠成一坨」：同一邊的隊伍疊在一起多少、多少人離站位很遠、陣線多寬多深、幾隊搶打同一隊，隨時間列出來。
/// 用法：dotnet run -c Release --project tools/crowd -- [場數，預設 12] [情況，預設全部] [圖檔資料夾，有給就把種子 1 的俯視圖存成 svg]
/// 要量別份規則（例如還沒定案的原型）就加 -p:Core=那份 Core 資料夾的絕對路徑。
/// </summary>
internal static class Crowd
{
    private const int Every = 10, End = 150;      // 每幾秒量一次，量到第幾秒
    private const double Away = 240;              // 情況八把不相干的隊伍搬到這麼遠，不算在內

    /// <summary>一邊在某一刻的樣子。比例都是 0 到 1，而且只算沒潰逃的。</summary>
    private sealed class Look
    {
        public double Mixed;      // 站在自己人別隊隊伍裡的人
        public double Foot;       // 同上，但只算步兵混進步兵隊伍
        public double Astray;     // 離站位 3 公尺以上（車騎 6）的人
        public double Wide, Deep; // 近戰步兵合起來的陣線：橫向、縱向各涵蓋中間八成的人（公尺）
        public double Gang;       // 最多幾隊同時打同一隊
        public double Idle;       // 已經到敵人跟前（中心 30 公尺內），卻幾乎沒人打得到的隊伍，佔有在打人的命令的隊伍幾成
        public double Fight;      // 近戰步兵裡，手上有對手的步兵
        public double Left;       // 剩下的人
        public double Lead;       // 剩下的比例減去對方剩下的比例
    }

    private sealed class Case { public string Name; public Func<int, Battle> Start; }

    private static readonly string[] States = { "qin", "chu", "qi", "yan", "zhao", "wei", "han" }, Maps = { "plain", "pass", "river" };

    private static Battle Field(int i, string map = null)
    {
        var w = new Battle(Army.Field(States[i % 7], States[(i + 1 + i / 7 % 6) % 7], map ?? $"{Maps[i % 3]}:{i}", 1500), new Random(i).NextDouble);
        w.Appoint(0, new Officers(w, 0));
        return w;
    }

    private static List<Unit> Foot(Battle w) => w.Units.Where(u => u.Side == 0 && u.Live && u.General == null && !u.T.Cav && !u.T.Archer).ToList();
    private static List<Unit> All(Battle w) => w.Units.Where(u => u.Side == 0 && u.Live && u.General == null).ToList();
    private static Unit Middle(Battle w) => w.Units.Where(u => u.Side == 1 && u.Live && !u.T.Cav && !u.T.Archer).OrderBy(u => Math.Abs(u.Cx)).ThenByDescending(u => u.Cz).FirstOrDefault();

    /// <summary>玩家反覆做同一件事：手上的目標垮了，就再框選、再點中間那一隊。</summary>
    private static Action<Battle> Again(Func<Battle, List<Unit>> pick)
    {
        Unit foe = null;
        return w =>
        {
            if (foe != null && foe.Live) return;
            foe = Middle(w);
            if (foe != null) Orders.Attack(w, pick(w), foe);
        };
    }

    /// <summary>落單的敵隊：其他敵人和我方其他隊伍都搬到戰場兩頭，看後到的隊伍會不會繞去側面。</summary>
    private static Battle Lone(int i)
    {
        Battle w = Field(i, "plain");
        w.Captains[0] = w.Captains[1] = null;
        Unit foe = Middle(w);
        List<Unit> us = Foot(w).Take(3).ToList();
        foreach (Unit u in w.Units)
        {
            if (u.Side == 1) { u.Cmd = false; u.Fire = u == foe; }
            if (us.Contains(u)) Put(u, (us.IndexOf(u) - 1) * 17, 30, -Math.PI / 2);
            else if (u == foe) Put(u, 0, -10, Math.PI / 2);
            else Put(u, u.X, u.Side == 0 ? Away : -Away, u.A);
        }
        Orders.Attack(w, us, foe);
        return w;
    }

    private static void Put(Unit u, double x, double z, double a)
    {
        u.X = u.Cx = x; u.Z = u.Cz = z; u.A = a;
        for (int k = 0; k < u.Men.Count; k++) { Man m = u.Men[k]; Battle.SlotPos(k, u.Men.Count, x, z, a, u.Files, u.T, out m.X, out m.Z); m.Px = m.X; m.Pz = m.Z; m.A = a; }
    }

    private static List<Case> Cases()
    {
        Battle Still(Battle w) { w.Captains[1] = null; foreach (Unit u in w.Units) if (u.Side == 1) u.Cmd = false; return w; }
        Battle Go(Battle w, Action<Battle> order) { order(w); return w; }
        return new List<Case>
        {
            new Case { Name = "一 框選全部步兵點同一個敵隊（敵軍站著不動，只點一次）", Start = i => Go(Still(Field(i, "plain")), w => Orders.Attack(w, Foot(w), Middle(w))) },
            new Case { Name = "二 框選全部步兵點同一個敵隊（敵將會動，垮了就再點）", Start = i => Field(i) },
            new Case { Name = "三 框選全軍往前方同一點移動（敵軍站著不動）", Start = i => Go(Still(Field(i, "plain")), w => Orders.Move(w, All(w), 0, 25, false)) },
            new Case { Name = "四 一隊一隊點到同一點附近（敵軍站著不動）", Start = i => Go(Still(Field(i, "plain")), w => { foreach (Unit u in Foot(w)) Orders.Move(w, new List<Unit> { u }, 0, 25, false); }) },
            new Case { Name = "五 玩家不下令，部隊長自己打", Start = i => Field(i) },
            new Case { Name = "六 按「全軍出擊」後不管", Start = i => Go(Field(i), Orders.AllOut) },
            new Case { Name = "七 雙方都是敵將 AI（看我方這邊）", Start = i => { Battle w = Field(i); w.Appoint(0, new Commander(w, 0, Skill.Hard)); return w; } },
            new Case { Name = "八 三隊步兵打落單的一隊（旁邊沒有別的敵人）", Start = Lone },
        };
    }

    /* ---- 量 ---- */

    private struct Box { public double X, Z, C, S, F0, F1, R0, R1; public bool Has(Man m) { double dx = m.X - X, dz = m.Z - Z, f = dx * C + dz * S, r = -dx * S + dz * C; return f > F0 && f < F1 && r > R0 && r < R1; } }

    private static double At(List<double> sorted, double k) => sorted[(int)Math.Min(sorted.Count - 1, k * sorted.Count)];

    /// <summary>一隊實際佔的地方：照隊伍的朝向，取中間八成的人，免得一兩個落單的把框拉大。</summary>
    private static Box Around(Unit u)
    {
        double c = M.Cos(u.A), s = M.Sin(u.A);
        List<double> f = u.Men.Select(m => (m.X - u.Cx) * c + (m.Z - u.Cz) * s).OrderBy(v => v).ToList(), r = u.Men.Select(m => -(m.X - u.Cx) * s + (m.Z - u.Cz) * c).OrderBy(v => v).ToList();
        return new Box { X = u.Cx, Z = u.Cz, C = c, S = s, F0 = At(f, .1), F1 = At(f, .9), R0 = At(r, .1), R1 = At(r, .9) };
    }

    private static Look Measure(Battle w, int side)
    {
        var k = new Look { Left = w.Alive[side] / (double)w.Total[side] };
        k.Lead = k.Left - w.Alive[1 - side] / (double)w.Total[1 - side];
        List<Unit> us = w.Units.Where(u => u.Side == side && u.Live && Math.Abs(u.Cz) < Away - 20).ToList(), melee = us.Where(u => !u.T.Archer && !u.T.Cav).ToList();      // 陣線只看近戰步兵
        if (us.Count == 0) return null;
        var box = us.Select(Around).ToList();
        int n = 0, mixed = 0, foot = 0, astray = 0;
        for (int a = 0; a < us.Count; a++)
            for (int i = 0; i < us[a].Men.Count; i++)
            {
                Unit u = us[a]; Man m = u.Men[i];
                n++;
                for (int b = 0; b < us.Count; b++) if (b != a && us[b].Men.Count > 5 && box[b].Has(m)) { mixed++; break; }
                if (!u.T.Cav) for (int b = 0; b < us.Count; b++) if (b != a && !us[b].T.Cav && us[b].Men.Count > 5 && box[b].Has(m)) { foot++; break; }
                Battle.SlotPos(i, u.Men.Count, u.X, u.Z, u.A, u.Files, u.T, out double x, out double z);
                if (M.Hyp(x - m.X, z - m.Z) > (u.T.Cav ? 6 : 3)) astray++;
            }
        k.Mixed = mixed / (double)n; k.Foot = foot / (double)n; k.Astray = astray / (double)n;
        if (melee.Count > 0)
        {
            // 陣線的方向：近戰隊伍的中心朝敵軍的中心
            List<Man> men = melee.SelectMany(u => u.Men).ToList();
            List<Unit> foes = w.Units.Where(u => u.Side != side && u.Live).ToList();
            double cx = men.Average(m => m.X), cz = men.Average(m => m.Z), way = foes.Count == 0 ? -Math.PI / 2 : M.Atan2(foes.Average(f => f.Cz) - cz, foes.Average(f => f.Cx) - cx), c = M.Cos(way), s = M.Sin(way);
            List<double> f = men.Select(m => (m.X - cx) * c + (m.Z - cz) * s).OrderBy(v => v).ToList(), r = men.Select(m => -(m.X - cx) * s + (m.Z - cz) * c).OrderBy(v => v).ToList();
            k.Wide = At(r, .9) - At(r, .1); k.Deep = At(f, .9) - At(f, .1);
            k.Fight = men.Count(m => m.Foe != null) / (double)men.Count;
            List<Unit> on = melee.Where(u => u.Foe != null).ToList();
            k.Gang = on.Count == 0 ? 0 : on.GroupBy(u => u.Foe).Max(g => g.Count());
            List<Unit> there = on.Where(u => u.Dist(u.Foe) < 30).ToList();
            k.Idle = there.Count == 0 ? 0 : there.Count(u => u.Men.Count(m => m.Foe != null) < u.Men.Count * .08) / (double)there.Count;
        }
        return k;
    }

    /* ---- 俯視圖 ---- */

    private static string Draw(Battle w)
    {
        string N(double v) => v.ToString("0.0", CultureInfo.InvariantCulture);
        List<Man> men = w.Men.Where(m => !m.U.Rout && Math.Abs(m.U.Cz) < Away - 20).ToList();
        List<Man> mine = men.Where(m => m.U.Side == 0 && !m.U.T.Archer).ToList();
        if (mine.Count == 0) mine = men;
        double cx = mine.Average(m => m.X), cz = mine.Average(m => m.Z) - 6;
        var b = new StringBuilder($"<svg xmlns='http://www.w3.org/2000/svg' viewBox='{N(cx - 60)} {N(cz - 38)} 120 76' width='1200' height='760'><rect x='{N(cx - 60)}' y='{N(cz - 38)}' width='120' height='76' fill='#f3efe4'/>");
        List<Unit> us = w.Units.Where(u => u.Side == 0).ToList();
        foreach (Man m in men)
        {
            string color = m.U.Side == 1 ? "#9a9a9a" : $"hsl({us.IndexOf(m.U) * 360 / us.Count},75%,42%)";
            double r = m.U.T.Big ? 1.6 : m.U.T.Cav ? .8 : .42;
            b.Append($"<circle cx='{N(m.X)}' cy='{N(m.Z)}' r='{r.ToString(CultureInfo.InvariantCulture)}' fill='{color}'/>");
        }
        return b.Append("</svg>").ToString();
    }

    private static void Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        int n = args.Length > 0 ? int.Parse(args[0]) : 12;
        string only = args.Length > 1 && args[1] != "全部" ? args[1] : "", folder = args.Length > 2 ? args[2] : null;
        if (folder != null) Directory.CreateDirectory(folder);
        foreach (Case c in Cases())
        {
            if (only != "" && !only.Contains(c.Name[0])) continue;
            var looks = new Look[n][];
            Parallel.For(0, n, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 1) }, i =>
            {
                Battle w = c.Start(i + 1);
                Action<Battle> each = c.Name[0] == '二' ? Again(Foot) : null;
                looks[i] = new Look[End / Every + 1];
                while (w.T < End + .01)
                {
                    if (w.Tick % 30 == 0) each?.Invoke(w);
                    if (w.Tick % (Every * 30) == 0)
                    {
                        if (w.Won == null) looks[i][w.Tick / 30 / Every] = Measure(w, 0);
                        if (folder != null && i == 0 && w.Tick / 30 % 10 == 0) File.WriteAllText(Path.Combine(folder, $"{"一二三四五六七八".IndexOf(c.Name[0]) + 1}-{w.Tick / 30:000}.svg"), Draw(w));
                    }
                    if (w.Won != null || c.Name[0] == '八' && !w.Units.Any(u => u.Side == 1 && u.Live && Math.Abs(u.Cz) < Away - 20)) break;      // 落單的那隊垮了就結束
                    w.Step(); w.Events.Clear();
                }
            });
            Console.WriteLine($"\n{c.Name}，{n} 場平均");
            Console.WriteLine("  秒 | 混進別隊 | 離站位遠 | 陣線寬×深(公尺) | 最多幾隊打一隊 | 到了卻打不到 | 有對手的人 | 剩下 | 領先 | 還在打的場數 | 步兵混步兵");
            for (int t = 0; t <= End / Every; t++)
            {
                List<Look> l = looks.Select(x => x[t]).Where(x => x != null).ToList();
                if (l.Count == 0) continue;
                Console.WriteLine($" {t * Every,3} | {l.Average(x => x.Mixed),8:P0} | {l.Average(x => x.Astray),8:P0} | {l.Average(x => x.Wide),7:0} × {l.Average(x => x.Deep),-5:0} | {l.Average(x => x.Gang),8:0.0} | {l.Average(x => x.Idle),10:P0} | {l.Average(x => x.Fight),8:P0} | {l.Average(x => x.Left),4:P0} | {l.Average(x => x.Lead),5:P0} | {l.Count} | {l.Average(x => x.Foot):P0}");
            }
        }
    }
}
