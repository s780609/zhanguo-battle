using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Zhanguo.Art;
using Zhanguo.Core;

/// <summary>
/// 做部隊牌（漆木牌）：原圖在 tools/cards/tally，一張一個兵種，這裡加上寫人數的槽和破損的樣子。
/// 每張有四種樣子：完整、裂開、快碎、斷成兩截。一國存一個檔 Assets/Resources/Art/tally-國名.bytes。
/// 換了原圖就重跑一次，只會重算換過的那幾國：dotnet run -c Release --project tools/cards
/// 改了牌的畫法要全部重算：後面加 -- --all；只想看圖：-- --png 資料夾 [國 [兵種,兵種]]
/// 大地圖的建設圖（改了 art-source/works 的畫或建設的名字）：-- --works；只想看圖：-- --works --png 檔名
/// 主選單的竹簡（改了上面的字或畫法）：-- --scroll；只想看圖：-- --scroll --png 檔名
/// 選單共用的漆板、漆鈕、竹片：-- --trim；只想看圖：-- --trim --png 資料夾
/// </summary>
internal static class Cards
{
    private const int W = CardSheet.Wide, H = CardSheet.High;

    /// <summary>搭景用的士兵，手臂要繞關節轉多少（弧度，負的往前倒），才看得清楚拿什麼兵器。</summary>
    private static (int Part, double Turn)[] Arms(string type) => type switch
    {
        "ji" => new[] { (Part.ArmThrust, -.98) },
        "dao" => new[] { (Part.ArmChop, .12) },
        "dun" => new[] { (Part.ArmChop, .05) },
        "qi" => new[] { (Part.ArmThrust, -.8) },
        "che" => new[] { (Part.ArmThrust, -.7) },
        _ => new (int, double)[0],
    };

    private static MeshData Pose(MeshData m, (int Part, double Turn)[] turns)
    {
        foreach ((int part, double turn) in turns)
            for (int i = 0; i < m.P.Count; i++)
            {
                if (m.Part[i] != part) continue;
                V3 j = m.Joint[i].J; double c = Math.Cos(turn), n = Math.Sin(turn);
                V3 On(V3 v) => new V3(v.X * c - v.Y * n, v.X * n + v.Y * c, v.Z);
                m.P[i] = On(m.P[i] - j) + j; m.N[i] = On(m.N[i]);
            }
        return m;
    }

    /// <summary>一張牌的四種樣子。seed 決定裂在哪裡，同一國每張都不一樣。</summary>
    private static Pic[] Cast(byte[] picture, int seed)
    {
        Relief r = Tablet.Put(picture), cracked = r.Copy(), ruined = r.Copy();
        Ruin.Damage(cracked, 1, seed);
        Ruin.Damage(ruined, 2, seed);
        return new[] { r.Wood(), cracked.Wood(), ruined.Wood(.96), Ruin.Snap(ruined, seed).Wood(.9) };
    }

    private static void Main(string[] args)
    {
        var watch = Stopwatch.StartNew();
        string root = ".", art = Path.Combine(root, "Assets/Resources/Art");
        byte[] Read(string name) { string p = Path.Combine(art, name + ".bytes"); return File.Exists(p) ? File.ReadAllBytes(p) : null; }
        byte[] Picture(string name) => File.ReadAllBytes(Path.Combine(root, "tools/cards", CardSheet.Picture(name)));
        int show = Array.IndexOf(args, "--png"), props = Array.IndexOf(args, "--props");
        if (props >= 0) { Hand(args[props + 1], art, Read); return; }
        if (args.Contains("--scroll"))
        {
            byte[] sheet = Scrolls.Sheet(Glyph.Boku());
            if (show >= 0) { File.WriteAllBytes(args[show + 1], Pic.Png(sheet, ScrollSheet.SizeX, ScrollSheet.SizeY)); Console.WriteLine($"{watch.ElapsedMilliseconds} ms"); return; }
            byte[] file = Scrolls.Pack(sheet);
            File.WriteAllBytes(Path.Combine(art, ScrollSheet.File + ".bytes"), file);
            Console.WriteLine($"竹簡 {file.Length / 1024} KB，{watch.ElapsedMilliseconds} ms");
            return;
        }
        if (args.Contains("--works"))
        {
            byte[] sheet = Paintings.Sheet(Environment.GetEnvironmentVariable("PICTURES") ?? Path.Combine(root, "art-source/works/png"), Glyph.Boku());
            if (show >= 0) { File.WriteAllBytes(args[show + 1], Pic.Png(sheet, WorkSheet.SizeX, WorkSheet.SizeY)); Console.WriteLine($"{watch.ElapsedMilliseconds} ms"); return; }
            byte[] file = Paintings.Pack(sheet);
            File.WriteAllBytes(Path.Combine(art, WorkSheet.File + ".bytes"), file);
            Console.WriteLine($"建設圖 {file.Length / 1024} KB，{watch.ElapsedMilliseconds} ms");
            return;
        }
        if (args.Contains("--trim"))
        {
            byte[][] trim = Trim.Draw();
            if (show >= 0) { Directory.CreateDirectory(args[show + 1]); for (int i = 0; i < trim.Length; i++) File.WriteAllBytes(Path.Combine(args[show + 1], TrimSheet.All[i].Name + ".png"), Pic.Png(trim[i], TrimSheet.All[i].W, TrimSheet.All[i].H)); return; }
            byte[] file = TrimSheet.Pack(trim);
            File.WriteAllBytes(Path.Combine(art, TrimSheet.File + ".bytes"), file);
            Console.WriteLine($"選單的料 {file.Length / 1024} KB，{watch.ElapsedMilliseconds} ms");
            return;
        }
        bool all = args.Contains("--all") || show >= 0;
        var stamp = States.Order.ToDictionary(s => s, s => CardSheet.Stamp(s, Picture));
        string[] states = States.Order.Where(s => all || !(Read(CardSheet.File(s)) is { } old) || CardSheet.StampOf(old) != stamp[s]).ToArray();
        if (show >= 0 && args.Length > show + 2) states = args[show + 2].Split(',');
        if (states.Length == 0) { Console.WriteLine("牌的原圖都沒換過，不用重算。"); return; }

        var jobs = (from s in states from t in Army.Roster(s).Append(CardSheet.General) where show < 0 || args.Length <= show + 3 || args[show + 3].Split(',').Contains(t) select (State: s, Type: t)).ToArray();
        var done = new Dictionary<(string, string), Pic[]>();
        Parallel.ForEach(jobs, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount) }, j =>
        {
            int seed = j.Type == CardSheet.General ? 0 : Array.IndexOf(Army.Roster(j.State), j.Type) + 1;
            Pic[] four = Cast(Picture(j.State + "-" + j.Type), seed);
            lock (done) done[j] = four;
        });
        if (show >= 0)
        {
            Directory.CreateDirectory(args[show + 1]);
            for (int i = 0; i < 2; i++) File.WriteAllBytes(Path.Combine(args[show + 1], $"coin-{i}.png"), Coin(i > 0).Png());
            foreach (var d in done) for (int i = 0; i < 4; i++) File.WriteAllBytes(Path.Combine(args[show + 1], $"{d.Key.Item1}-{d.Key.Item2}-{i}.png"), d.Value[i].Png());
            Console.WriteLine($"{done.Count} 張，{watch.ElapsedMilliseconds} ms");
            return;
        }
        foreach (string s in states)
        {
            var sheet = new byte[CardSheet.SizeX * CardSheet.SizeY * 4];
            foreach (string t in Army.Roster(s).Append(CardSheet.General))
                for (int crack = 0; crack < CardSheet.Down; crack++)
                {
                    byte[] one = done[(s, t)][crack].Rgba();
                    (int x, int y) = CardSheet.Cell(s, t, crack);
                    for (int row = 0; row < H; row++) Array.Copy(one, row * W * 4, sheet, ((y + row) * CardSheet.SizeX + x) * 4, W * 4);
                }
            var raw = new byte[CardSheet.Bytes];
            for (int l = 0, at = 0, w = CardSheet.SizeX, h = CardSheet.SizeY; l < CardSheet.Levels; l++, w /= 2, h /= 2)
            {
                at += Dxt.Encode(sheet, w, h, raw, at);
                sheet = Dxt.Half(sheet, w, h);
            }
            byte[] file = CardSheet.Pack(raw, stamp[s]);
            File.WriteAllBytes(Path.Combine(art, CardSheet.File(s) + ".bytes"), file);
            Console.WriteLine($"{s} {file.Length / 1024} KB");
        }
        File.WriteAllBytes(Path.Combine(art, CardSheet.Glow + ".bytes"), Glow(Tablet.Put(Picture("wei-wuzu"))));
        File.WriteAllBytes(Path.Combine(art, CardSheet.Coin + ".bytes"), Coin(false).Rgba().Concat(Coin(true).Rgba()).ToArray());
        Console.WriteLine($"{watch.ElapsedMilliseconds} ms");
    }

    /// <summary>倒出搭景用的模型：攻城零件、大地圖的資源地和村落、各國士兵（手臂擺成牌上的樣子）、樹。</summary>
    private static void Hand(string to, string art, Func<string, byte[]> read)
    {
        Directory.CreateDirectory(to);
        foreach (string f in Directory.GetFiles(art, "siege-*.bytes")) Props.Save(Path.Combine(to, Path.GetFileNameWithoutExtension(f) + ".mesh"), ModelFile.Read(File.ReadAllBytes(f))[0][0]);
        foreach (string f in Directory.GetFiles(art, "realm-*.bytes").Where(f => !f.Contains("general")).Concat(Directory.GetFiles(Path.Combine(art, "../../../art-source/realm/trees"), "realm-tree-*.bytes")))
            Props.Save(Path.Combine(to, Path.GetFileNameWithoutExtension(f) + ".mesh"), RealmKit.Read(File.ReadAllBytes(f)));
        foreach (string state in new[] { "qin", "zhao", "qi" })      // 沒有騎手的馬
        {
            MeshData m = ModelFile.Load("qi", state, false, read)[0][0], bare = new MeshData();
            for (int i = 0; i < m.P.Count; i++) if (new[] { Part.Body, Part.Neck, Part.LegA, Part.LegB, Part.ShinA, Part.ShinB }.Contains((int)m.Part[i])) { bare.P.Add(m.P[i]); bare.N.Add(m.N[i]); bare.C.Add(m.C[i]); }
            Props.Save(Path.Combine(to, $"horse-{state}.mesh"), bare);
        }
        foreach ((string type, string state) in new[] { ("ji", "qin"), ("ji", "wei"), ("dao", "qin"), ("nu", "qin"), ("dun", "qin"), ("qi", "qin"), ("qi", "zhao"), ("che", "qin"), ("che", "qi") })
        {
            List<MeshData> faces = ModelFile.Load(type, state, false, read)[0];
            for (int i = 0; i < faces.Count; i++) Props.Save(Path.Combine(to, $"{type}-{state}-{i}.mesh"), Pose(faces[i], Arms(type)));
        }
    }

    private static Pic Coin(bool lit) { var r = new Relief(CardSheet.CoinSize, CardSheet.CoinSize); Plate.Coin(r, lit); return r.Light(lit ? 1.1 : 1); }

    /// <summary>牌的外形糊開成一圈光。</summary>
    private static byte[] Glow(Relief r)
    {
        const int e = CardSheet.GlowEdge, w = W + 2 * e, h = H + 2 * e, gw = CardSheet.GlowWide, gh = CardSheet.GlowHigh;
        var a = new float[w * h];
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) a[(y + e) * w + x + e] = r.A[(y * Relief.Fine + 1) * r.Nw + x * Relief.Fine + 1];
        float[] near = Relief.Blur(a, w, h, 4), far = Relief.Blur(a, w, h, 11);
        var o = new byte[gw * gh];
        for (int y = 0; y < gh; y++) for (int x = 0; x < gw; x++) { int i = y * 2 * w + x * 2; o[y * gw + x] = (byte)(255 * Math.Min(1, near[i] * .75 + far[i] * .75)); }
        return o;
    }
}
