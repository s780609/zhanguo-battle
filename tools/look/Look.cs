using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Zhanguo.Art;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;

/// <summary>把大地圖畫面要用的貼圖、模型、樹倒出來給網頁畫，用法見 look.sh。貼圖只在地形檔或程式變了才重算。</summary>
internal static class Look
{
    static byte[] Bytes<T>(T[] a) where T : struct { var b = new byte[Buffer.ByteLength(a)]; Buffer.BlockCopy(a, 0, b, 0, b.Length); return b; }
    static string N(double v) => v.ToString("R", CultureInfo.InvariantCulture);

    static void Main(string[] a)
    {
        string repo = a[0], dir = a[1]; int season = int.Parse(a[2]);
        var land = new RealmLand(File.ReadAllBytes(repo + "/Assets/Resources/Art/realm.bytes"));
        void Put(string name, byte[] b) => File.WriteAllBytes(Path.Combine(dir, name), b);
        // 地形檔或這支程式比上次倒出來的新，貼圖才要重算
        string stamp = Path.Combine(dir, "stamp");
        DateTime fresh = new[] { repo + "/Assets/Resources/Art/realm.bytes", typeof(Look).Assembly.Location }.Max(File.GetLastWriteTimeUtc);
        bool all = !File.Exists(stamp) || File.GetLastWriteTimeUtc(stamp) < fresh;
        World w = World.Open("qin", 350, int.Parse(Environment.GetEnvironmentVariable("YEAR") ?? "350"));
        Terrain g = Terrain.Shared;
        if (all)
        {
            for (int k = 0; k < RealmMesh.Every.Length; k++) Put($"weave-{k}.u16", Bytes(RealmMesh.Weave(RealmMesh.Every[k])));
            Put("high.f32", Bytes(land.High)); Put("cover.u8", land.Cover); Put("shade.u8", land.Shade());
            Put("slope.f32", Bytes(land.Slopes().Select(v => v / 65535f).ToArray()));
            Put("wave.u8", RealmNoise.Waves());
            Put("bump.f32", Bytes(RealmNoise.Shrink(RealmNoise.Bumps(), RealmNoise.Size, 2).SelectMany(l => l).Select(v => v / 65535f).ToArray()));
            Put("field.u8", RealmNoise.Fields());
            var noise = new byte[256 * 256]; new Random(350).NextBytes(noise); Put("noise.u8", noise);
            var ids = w.Realms.Select(r => r.Id).ToList();
            int[] town = w.Towns.Select(t => ids.IndexOf(t.Realm)).ToArray(), dye = ids.Select(RealmProps.Dye).ToArray();
            int[] own = g.Region.Select(r => r < 0 ? -1 : town[r]).ToArray();
            Put("border.u8", RealmBorder.Paint(RealmBorder.Banks(own, g.Lands.Select(l => l == Land.River || l == Land.Sea).ToArray(), g.W, g.H), g.W, g.H, dye, out int _, out int _));
        }
        {
            RealmRoads.Edge[] e = RealmRoads.Strips(land.Roads, out int[] from);
            var tri = new List<float>();
            void V(RealmRoads.Edge q) => tri.AddRange(new[] { q.X, 0, -q.Z, q.Dx, q.Dz, q.Side, q.Far });
            for (int r = 0; r + 1 < from.Length; r++) for (int i = from[r]; i + 3 < from[r + 1]; i += 2) { V(e[i]); V(e[i + 1]); V(e[i + 2]); V(e[i + 1]); V(e[i + 3]); V(e[i + 2]); }
            Put("roads.f32", Bytes(tri.ToArray()));
        }
        // 村子，直接放到世界座標（z 取負）
        var v = new List<float>();
        // 有貼圖的城、關、資源地，近的遠的各倒一份，由網頁照鏡頭距離挑
        var kits = RealmKit.Files.ToDictionary(n => n, n => RealmKit.Read(File.ReadAllBytes($"{repo}/Assets/Resources/Art/{n}.bytes")));
        var model = new[] { new List<float>(), new List<float>() }; var span = new List<string>();
        int grow = int.Parse(Environment.GetEnvironmentVariable("SIZE") ?? "-1"), site = int.Parse(Environment.GetEnvironmentVariable("SITE") ?? "1"), wall = int.Parse(Environment.GetEnvironmentVariable("WALL") ?? "-1");
        void Kit(string[] files, double x, double z, double turn, string realm) =>
            Dump(Enumerable.Range(0, 2).Select(l => RealmKit.Build(files.Select(f => kits[f]), l, land, x, z, turn, RealmKit.Free(land, x, z))).ToArray(), x, land.Stand(x, z), z, x, z, realm);
        // 原點在 (x, y, z)；照 (mx, mz) 離鏡頭多遠挑粗細
        void Dump(RealmKit.Shape[] both, double x, double y, double z, double mx, double mz, string realm)
        {
            var at = new List<string>();
            Rgb dye = new Rgb(FlagArt.Of(realm).Cloth) * 1.25;
            for (int l = 0; l < 2; l++)
            {
                RealmKit.Shape m = both[l];
                at.Add($"{model[l].Count / 13},{m.I.Length}");
                foreach (int i in m.I)
                {
                    RealmKit.Vertex q = m.V[i]; double D(double c, byte b) => b / 255.0 * (q.Kind == RealmKit.Dye ? c : 1);
                    model[l].AddRange(new[] { (float)(x + q.X), (float)(y + q.Y), (float)(q.Z - z), q.Nx / 127f, q.Ny / 127f, q.Nz / 127f, (float)D(dye.R, q.R), (float)D(dye.G, q.G), (float)D(dye.B, q.B), q.Sun / 255f, q.U, q.V, q.Kind == RealmKit.Dye ? 0 : q.Kind });
                }
            }
            span.Add($"[{N(mx)},{N(land.Stand(mx, mz))},{N(-mz)},{at[0]},{at[1]}]");
        }
        foreach (Place p in Atlas.Places)
        {
            if (p.Town)
            {
                Town t = w.Towns[p.Id];
                Kit(RealmKit.Town(World.Capital(t), wall < 0 ? t.Wall : wall, t.Place, grow < 0 ? RealmProps.SizeOf(t) : grow), p.X, p.Z, 0, t.Realm);
                continue;
            }
            (double gx, double gz, double turn) = RealmKit.Gate(land, p.X, p.Z);
            Kit(new[] { RealmKit.Pass }, gx, gz, turn, g.Region[g.At(gx, gz)] is int home && home >= 0 ? w.Towns[home].Realm : "zhou");
        }
        foreach (var s in Atlas.Sites)
        {
            Town t = w.Towns[s.Key]; Yield kind = World.SiteOf(t);
            Kit(new[] { RealmKit.Site(kind, site, Atlas.Places[s.Key].Name) }, s.Value.X, s.Value.Z, 0, t.Realm);
        }
        foreach (var f in RealmFerries.Spots(land)) Kit(new[] { RealmKit.Ferry }, f.X, f.Z, f.Turn, "zhou");
        // CAMP=城名：那座城外面擺一座圍城營，齊國從東南邊圍
        if (Atlas.Places.FirstOrDefault(p => p.Name == Environment.GetEnvironmentVariable("CAMP")) is Place sacked)
        {
            (double cx, double cz, double turn) = RealmCamps.Spot(land, sacked, sacked.X + 10, sacked.Z + 8);
            Kit(new[] { RealmKit.Camp }, cx, cz, turn, "qi");
        }
        RealmKit[] hamlets = RealmKit.Hamlets.Select(n => kits[n]).ToArray();
        for (double hz = 0; hz < land.Deep; hz += 92)
            for (double hx = 0; hx < land.Wide; hx += 92)
            {
                RealmKit.Shape[] both = { RealmHamlets.Build(hamlets, 0, land, hx, hz, 92), RealmHamlets.Build(hamlets, 1, land, hx, hz, 92) };
                if (both[0].I.Length > 0) Dump(both, hx, 0, hz, hx + 46, hz + 46, "zhou");
            }
        Put("things-" + season + ".f32", Bytes(v.ToArray()));
        for (int l = 0; l < 2; l++) Put($"towns-{l}.f32", Bytes(model[l].ToArray()));
        var cams = new List<string>();
        foreach (string c in a.Skip(3))
        {
            string[] f = c.Split(':'); double D(int i) => i < f.Length && f[i] != "" ? double.Parse(f[i], CultureInfo.InvariantCulture) : 0;
            Place at = Atlas.Places.FirstOrDefault(p => p.Name == f[1]);
            var rig = at != null ? new RealmRig { X = at.X + D(2), Z = at.Z + D(3), D = D(4), Yaw = D(5), Tilt = D(6) } : new RealmRig { X = D(1), Z = D(2), D = D(3), Yaw = D(4), Tilt = D(5) };
            rig.Place(land, out double px, out double py, out double pz, out double look);
            const double Plot = 92;
            var trees = new List<float>(); var near = new List<float>();
            double Off(double x0, double x1, double y1, double z0, double z1) { double ox = Math.Max(0, Math.Max(x0 - px, px - x1)), oz = Math.Max(0, Math.Max(z0 - pz, pz - z1)), oy = Math.Max(0, py - y1); return Math.Sqrt(ox * ox + oy * oy + oz * oz); }
            double most = Math.Min(rig.Sight(42, 16 / 9.0) + Plot * .2, Math.Sqrt(Math.Max(0, RealmWoods.Gone * RealmWoods.Gone - py * py)));
            int plots = 0, had = 0;
            for (int j = 0; j * Plot < land.Deep; j++)
                for (int i = 0; i * Plot < land.Wide; i++)
                {
                    double ox = Math.Max(0, Math.Max(i * Plot - px, px - (i + 1) * Plot)), oz = Math.Max(0, Math.Max(j * Plot - pz, pz - (j + 1) * Plot));
                    if (py > RealmWoods.Gone || M.Hyp(ox, oz) >= most) continue;
                    RealmLand.Tree[] t = RealmWoods.Plant(land, i * Plot, j * Plot, Plot);
                    if (t.Length == 0) continue;
                    double far = Off(t.Min(k => k.X), t.Max(k => k.X), t.Max(k => k.Y) + 1, t.Min(k => k.Z), t.Max(k => k.Z));
                    int n = RealmWoods.Upto(t, far); plots++; had += t.Length;
                    for (int k = 0; k < n; k++) { float[] q = { t[k].X, t[k].Y, t[k].Z, t[k].Seed }; trees.AddRange(q); if (far < 240) near.AddRange(q); }
                }
            Put("trees-" + f[0] + ".f32", Bytes(trees.ToArray())); Put("shade-" + f[0] + ".f32", Bytes(near.ToArray()));
            var slabs = new List<float>();
            for (int j = 0; j < land.H - 1; j += RealmMesh.Rows)
                for (int i = 0; i < land.W - 1; i += RealmMesh.Cols)
                {
                    float top = -9; for (int z = j; z <= j + RealmMesh.Rows; z++) for (int x = i; x <= i + RealmMesh.Cols; x++) top = Math.Max(top, land.High[z * land.W + x]);
                    slabs.AddRange(new[] { (float)i, j, RealmMesh.Level(Off(i, i + RealmMesh.Cols, top, j, j + RealmMesh.Rows)) });
                }
            // 主將站在旗杆前面，位置和大小照 RealmView.Lead
            double high = Math.Clamp(rig.D / 420, .22, 2.6);
            string men = string.Join(",", w.Hosts.Select(h =>
            {
                Town home = w.TownAt(h); (double hx, double hz) = g.Center(h.Cell); double big = high * (h.General != null ? 17 : 14);
                if (home != null) { Place at2 = Atlas.Places[home.Place]; hx = at2.X + 7.5; hz = at2.Z + 5; }
                hx -= Math.Sin(rig.Yaw) * big * .3; hz += Math.Cos(rig.Yaw) * big * .3;
                Rgb dye = new Rgb(FlagArt.Of(h.Realm).Cloth);
                return $"[{N(hx)},{N(land.Stand(hx, hz))},{N(-hz)},{N(150 + h.Id % 5 * 9)},{N(big * .75 / 6)},{(h.General != null ? 1 : 0)},{N(dye.R)},{N(dye.G)},{N(dye.B)},{N(big * 14)},{h.Id}]";
            }));
            Put("slabs-" + f[0] + ".f32", Bytes(slabs.ToArray()));
            Console.WriteLine($"{f[0]}：種了 {plots} 塊 {had / 1000} 千棵，畫 {trees.Count / 4000} 千棵，影子 {near.Count / 4000} 千；地面三角形 {Enumerable.Range(0, slabs.Count / 3).Sum(k => 2 * RealmMesh.Cols * RealmMesh.Rows / (int)Math.Pow(4, slabs[k * 3 + 2])) / 1000} 千");
            cams.Add($"{{\"name\":\"{f[0]}\",\"season\":{season},\"eye\":[{N(px)},{N(py)},{N(-pz)}],\"look\":[{N(rig.X)},{N(look)},{N(-rig.Z)}],\"D\":{N(rig.D)},\"far\":{N(rig.Far)},\"men\":[{men}],\"trees\":{trees.Count / 4}}}");
        }
        File.WriteAllText(Path.Combine(dir, "cams.json"), $"{{\"walk\":{Environment.GetEnvironmentVariable("WALK") ?? "0"},\"towns\":[{string.Join(",", span)}],\"W\":{land.W},\"H\":{land.H},\"step\":{N(RealmLand.Step)},\"cw\":{land.CoverW},\"ch\":{land.CoverH},\"bw\":{g.W * RealmBorder.Fine},\"bh\":{g.H * RealmBorder.Fine},\"tree\":[{RealmWoods.Fade},{RealmWoods.Gone},{RealmWoods.Near},{RealmWoods.Thin}],\"sun\":[{N(RealmLand.Sun.X)},{N(RealmLand.Sun.Y)},{N(RealmLand.Sun.Z)}],\"cams\":[{string.Join(",", cams)}]}}");
        File.WriteAllText(stamp, "");
    }
}
