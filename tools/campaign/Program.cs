using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;

/// <summary>
/// 大地圖規則的檢查工具。
/// dotnet run --project tools/campaign -- map 輸出.html [城名…]：畫出規則用的地形和領土，並標出從這些城出發，一季和兩季走得到的範圍。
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

    private static int Mix(int a, int b, double k)
    {
        int Of(int s) => (int)((a >> s & 255) * (1 - k) + (b >> s & 255) * k);
        return Of(16) << 16 | Of(8) << 8 | Of(0);
    }
}
