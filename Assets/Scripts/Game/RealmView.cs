using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using Zhanguo.Art;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;
using Ground = Zhanguo.Core.Campaign.Terrain;

namespace Zhanguo.Game
{
    /// <summary>
    /// 大地圖的畫面：地形、水、樹、城、軍旗、國界。所有東西在自己的圖層上，和戰場共用一台攝影機。
    /// 第一次進大地圖時在背景準備，之後留著。規則的 z 向南，Unity 的 z 取負。
    /// </summary>
    internal sealed class RealmView
    {
        public const int Layer = 8;
        private const float Plot = 92;      // 樹和村子一塊一塊做，一塊幾公里

        public RealmLand Land { get; private set; }
        /// <summary>滑鼠點得到的軍隊：編號、主將腳下的位置、旗杆頂的位置。</summary>
        public IEnumerable<(int Host, Vector3 Foot, Vector3 Top)> Banners => banners.Values.Select(b => (b.Id, b.Foot, b.Top));

        private readonly Transform root;
        private readonly Material ground = Kit.Load("RealmLand"), water = Kit.Load("RealmWater"), tree = Kit.Load("RealmTree"), shade = Kit.Load("RealmTreeShade"), road = Kit.Load("RealmRoad"), thing = Kit.Load("RealmThing"), town = Kit.Load("RealmTown"), figure = Kit.Load("RealmFigure"), fabric = Kit.Load("RealmFlag");
        private readonly Quads marks;

        public RealmView()
        {
            Kit.Flags();
            root = new GameObject("Realm").transform;
            marks = new Quads(root, "RealmMarks", Kit.Load("RealmMark"), 6000);
            foreach (Transform t in root) t.gameObject.layer = Layer;
            root.gameObject.SetActive(false);
            Application.quitting += Free;
        }

        public void Show(bool on) => root.gameObject.SetActive(on);

        private GameObject Put(Transform parent, string name, Mesh mesh, Material m)
        {
            GameObject o = Kit.Show(parent, name, mesh, m);
            o.layer = Layer;
            return o;
        }

        /* ---- 準備 ---- */

        private Task<(RealmLand Land, byte[] Shade, Bounds[] Boxes, byte[] Noise, ushort[] Slopes, byte[] Waves, List<ushort[]> Bumps, byte[] Fields, byte[] Skin, byte[] Grain, RealmFigure[] Figures)> work;
        private Bounds[] boxes;
        private GraphicsBuffer[] weaves;
        private int step;
        private const int Steps = 4;

        public bool Ready { get; private set; }
        public float Share => Ready ? 1 : work == null ? 0 : !work.IsCompleted ? .3f : .5f + .5f * step / Steps;

        public void Want()
        {
            if (work != null || Ready) return;
            byte[] file = Kit.Bytes("realm"), skin = Kit.Bytes("realmatlas"), grain = Kit.Bytes("realmatlasnormal");
            byte[][] models = RealmKit.Files.Select(Kit.Bytes).ToArray(), people = RealmFigure.Files.Select(Kit.Bytes).ToArray();
            work = Task.Run(() =>
            {
                var land = new RealmLand(file);
                for (int i = 0; i < models.Length; i++) kits[RealmKit.Files[i]] = RealmKit.Read(models[i]);
                hamlets = RealmKit.Hamlets.Select(f => kits[f]).ToArray();
                Ground _ = Ground.Shared;      // 規則的格子也順便算好
                byte[] light = land.Shade();
                int nx = (land.W - 1) / RealmMesh.Cols, nz = (land.H - 1) / RealmMesh.Rows;
                var all = new Bounds[nx * nz];
                Parallel.For(0, all.Length, k => all[k] = Box(land, k % nx * RealmMesh.Cols, k / nx * RealmMesh.Rows));
                var noise = new byte[256 * 256];
                new System.Random(350).NextBytes(noise);
                return (land, light, all, noise, land.Slopes(), RealmNoise.Waves(), RealmNoise.Shrink(RealmNoise.Bumps(), RealmNoise.Size, 2), RealmNoise.Fields(), RealmKit.Opaque(skin), RealmKit.Opaque(grain), people.Select(RealmFigure.Read).ToArray());
            });
        }

        /// <summary>一塊地佔的範圍，顯示卡靠它知道要不要畫。</summary>
        private static Bounds Box(RealmLand land, int i0, int j0)
        {
            float low = 99, high = -99;
            for (int j = j0; j <= j0 + RealmMesh.Rows; j++)
                for (int i = i0; i <= i0 + RealmMesh.Cols; i++) { float y = land.High[j * land.W + i]; low = Mathf.Min(low, y); high = Mathf.Max(high, y); }
            var b = new Bounds();
            const float k = (float)RealmLand.Step;
            b.SetMinMax(new Vector3(i0 * k, low, -(j0 + RealmMesh.Rows) * k), new Vector3((i0 + RealmMesh.Cols) * k, high, -j0 * k));
            return b;
        }

        private static GraphicsBuffer Buffer<T>(GraphicsBuffer.Target kind, T[] data) where T : struct
        {
            var b = new GraphicsBuffer(kind, Math.Max(1, data.Length), Marshal.SizeOf<T>());
            b.SetData(data);
            return b;
        }

        /// <summary>結束遊戲時把顯示卡上的東西還回去。</summary>
        private void Free()
        {
            foreach (GraphicsBuffer b in plots.Values.Select(o => o.Leaves).Append(leafIndex).Concat(weaves ?? new GraphicsBuffer[0])) b?.Dispose();
            plots.Clear();
            weaves = null; leafIndex = null;
            Ready = false;
        }

        /// <summary>把算好的東西交給顯示卡，late 說時間到了就先停，下一幀接著做。</summary>
        public bool Prepare(Func<bool> late)
        {
            if (Ready) return true;
            Want();
            if (!work.IsCompleted) return false;
            var got = work.Result;      // 背景出錯會在這裡丟出來
            const int n = RealmNoise.Size;
            while (step < Steps)
            {
                if (step == 0)
                {
                    Texture2D waves = Picture(n, n, TextureFormat.RGBA32, got.Waves, true, 2), fields = Picture(n, n, TextureFormat.RGBA32, got.Fields, true, 8);
                    var bumps = new Texture2D(n, n, TextureFormat.RG32, true, true) { filterMode = FilterMode.Trilinear, anisoLevel = 2 };
                    for (int l = 0; l < got.Bumps.Count; l++) bumps.SetPixelData(got.Bumps[l], l);
                    bumps.Apply(false);
                    waves.wrapMode = bumps.wrapMode = fields.wrapMode = TextureWrapMode.Repeat;
                    Shader.SetGlobalTexture("_RWave", waves); Shader.SetGlobalTexture("_RBump", bumps); Shader.SetGlobalTexture("_RField", fields);
                    Shader.SetGlobalTexture("_RSlope", Picture(got.Land.W, got.Land.H, TextureFormat.RG32, got.Slopes, false));
                }
                else if (step == 1)
                {
                    Land = got.Land;
                    Texture2D high = Picture(Land.W, Land.H, TextureFormat.RFloat, Land.High, false), light = Picture(Land.W, Land.H, TextureFormat.RGBA32, got.Shade, true), cover = Picture(Land.CoverW, Land.CoverH, TextureFormat.RGBA32, Land.Cover, true);
                    Texture2D noise = Picture(256, 256, TextureFormat.R8, got.Noise, true);
                    noise.wrapMode = TextureWrapMode.Repeat;
                    Shader.SetGlobalTexture("_RHigh", high); Shader.SetGlobalTexture("_RCover", cover); Shader.SetGlobalTexture("_RShade", light); Shader.SetGlobalTexture("_RNoise", noise);
                    Shader.SetGlobalTexture("_RBorder", border = Picture(Ground.Shared.W * RealmBorder.Fine, Ground.Shared.H * RealmBorder.Fine, TextureFormat.RGBA32, new byte[Ground.Shared.W * Ground.Shared.H * RealmBorder.Fine * RealmBorder.Fine * 4], false));
                    Shader.SetGlobalTexture("_RReach", reach = Picture(border.width, border.height, TextureFormat.RG16, new byte[border.width * border.height * 2], false));
                    Shader.SetGlobalVector("_RSun", new Vector4((float)RealmLand.Sun.X, (float)RealmLand.Sun.Y, (float)RealmLand.Sun.Z));
                }
                else if (step == 2)
                {
                    Texture2D trees = Picture(1280, 512, TextureFormat.RGBA32, Resources.Load<TextAsset>("Art/realmtree").bytes, true);
                    trees.mipMapBias = -.6f;      // 遠處的樹才不會糊成一團
                    tree.mainTexture = shade.mainTexture = trees;
                    Texture2D detail = Picture(n, n, TextureFormat.RGBA32, Resources.Load<TextAsset>("Art/realmdetail").bytes, true);
                    detail.wrapMode = TextureWrapMode.Repeat;
                    Shader.SetGlobalTexture("_RDetail", detail);
                    Texture2D skin = Picture(RealmKit.SkinWide, RealmKit.SkinHigh, TextureFormat.RGBA32, got.Skin, true, 8), grain = Picture(RealmKit.SkinWide, RealmKit.SkinHigh, TextureFormat.RGBA32, got.Grain, true, 8);
                    skin.wrapModeU = grain.wrapModeU = TextureWrapMode.Repeat;      // 圖集一列一種材料，只有左右重複
                    town.mainTexture = skin;
                    town.SetTexture("_Grain", grain);
                    figures = got.Figures;
                    bodies = figures.Select(f => f.Levels.Select(Kit.Figure).ToArray()).ToArray();
                    skins = figures.Select(f => f.Levels.Select(l => Picture(l.Size, l.Size, TextureFormat.RGBA32, l.Skin, true)).ToArray()).ToArray();
                }
                else
                {
                    boxes = got.Boxes;
                    weaves = RealmMesh.Every.Select(e => Buffer(GraphicsBuffer.Target.Index, RealmMesh.Weave(e))).ToArray();
                    var sea = new Mesh { vertices = new[] { new Vector3(-6000, 0, 6000), new Vector3(8000, 0, 6000), new Vector3(8000, 0, -8000), new Vector3(-6000, 0, -8000) }, triangles = new[] { 0, 1, 2, 0, 2, 3 } };
                    Put(root, "Water", sea, water);
                    Put(root, "Roads", Roads(), road);
                    Places();
                }
                step++;
                if (step < Steps && late()) return false;
            }
            work = null;      // 都在顯示卡上了，背景算的那幾十 MB 可以還回去
            return Ready = true;
        }

        /// <summary>路的長條。高低由著色器貼著地面，這裡只有中線和往哪邊展開。</summary>
        private Mesh Roads()
        {
            RealmRoads.Edge[] e = RealmRoads.Strips(Land.Roads, out int[] from);
            var ix = new List<int>();
            for (int r = 0; r + 1 < from.Length; r++) for (int i = from[r]; i + 3 < from[r + 1]; i += 2) ix.AddRange(new[] { i, i + 1, i + 2, i + 1, i + 3, i + 2 });
            var m = new Mesh { vertices = e.Select(v => new Vector3(v.X, 0, -v.Z)).ToArray() };
            m.SetUVs(0, e.Select(v => new Vector4(v.Dx, v.Dz, v.Side, v.Far)).ToList());
            m.SetTriangles(ix, 0);
            var box = new Bounds();
            box.SetMinMax(new Vector3(0, -6, -(float)Land.Deep), new Vector3((float)Land.Wide, 46, 0));
            m.bounds = box;
            return m;
        }

        private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        private static readonly int SlabId = Shader.PropertyToID("_RSlab"), LeavesId = Shader.PropertyToID("_RLeaves");

        private RenderParams Part(Material m, Bounds box) => new RenderParams(m) { layer = Layer, worldBounds = box, matProps = block, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false };

        /// <summary>地面一塊一塊畫，越遠越粗；畫質低的時候早一點變粗。</summary>
        private void Lay(Vector3 eye, float reach)
        {
            int nx = (Land.W - 1) / RealmMesh.Cols;
            for (int k = 0; k < boxes.Length; k++)
            {
                GraphicsBuffer b = weaves[RealmMesh.Level(Mathf.Sqrt(boxes[k].SqrDistance(eye)) / reach)];
                block.SetVector(SlabId, new Vector4(k % nx * RealmMesh.Cols, k / nx * RealmMesh.Rows));
                Graphics.RenderPrimitivesIndexed(Part(ground, boxes[k]), MeshTopology.Triangles, b, b.count);
            }
        }

        private static Texture2D Picture<T>(int w, int h, TextureFormat f, T[] data, bool mips, int aniso = 4) where T : struct
        {
            var t = new Texture2D(w, h, f, mips, true) { wrapMode = TextureWrapMode.Clamp, filterMode = mips ? FilterMode.Trilinear : FilterMode.Bilinear, anisoLevel = mips ? aniso : 1 };
            t.SetPixelData(data, 0);
            t.Apply(mips);
            return t;
        }

        /* ---- 城、關、資源地 ---- */

        /// <summary>地圖上會換樣子的東西。Look 是現在的樣子，-1 是還沒放。</summary>
        private sealed class Stand { public MeshFilter Face; public double X, Z; public int Look = -1; public string Realm; public readonly Dictionary<int, Mesh> Made = new Dictionary<int, Mesh>(); }

        private const float Close = 150;      // 鏡頭離城多近換成細的模型
        private readonly Dictionary<string, RealmKit> kits = new Dictionary<string, RealmKit>();
        private readonly List<(Stand At, double Turn)> passes = new List<(Stand, double)>(), ferries = new List<(Stand, double)>();
        private readonly Dictionary<int, (Stand At, double Turn, int Cell)> camps = new Dictionary<int, (Stand, double, int)>();      // 被圍的城、圍城營、圍城的軍隊站在哪一格
        private RealmKit[] hamlets;
        private static readonly int DyeId = Shader.PropertyToID("_Dye");
        private readonly Dictionary<int, Stand> towns = new Dictionary<int, Stand>(), yields = new Dictionary<int, Stand>();
        private readonly RealmYear year = new RealmYear();
        private bool fresh = true;      // 剛換一局，季節直接到位

        public Vector3 At(double x, double z, double lift = 0) => new Vector3((float)x, (float)(Land.Stand(x, z) + lift), -(float)z);
        public Vector3 At(int cell, double lift = 0) { (double x, double z) = Ground.Shared.Center(cell); return At(x, z, lift); }

        private void Places()
        {
            foreach (Place p in Atlas.Places)
            {
                (double x, double z, double turn) = p.Town ? (p.X, p.Z, 0) : RealmKit.Gate(Land, p.X, p.Z);
                Stand s = Set(p.Name, x, z);
                if (p.Town) towns[p.Id] = s; else passes.Add((s, turn));
            }
            foreach (KeyValuePair<int, (Yield Kind, double X, double Z)> s in Atlas.Sites)
                yields[s.Key] = Set(Atlas.Places[s.Key].Name + Works.Sites[s.Value.Kind].Name, s.Value.X, s.Value.Z);
            foreach ((double x, double z, double turn) in RealmFerries.Spots(Land)) ferries.Add((Set("Ferry", x, z), turn));
        }

        private Stand Set(string name, double x, double z)
        {
            GameObject o = Put(root, name, null, town);
            o.transform.position = At(x, z);
            return new Stand { Face = o.GetComponent<MeshFilter>(), X = x, Z = z };
        }

        /// <summary>哪座城被圍就在城外紮一座營，旗是圍城那一國的；解圍了就拆掉。</summary>
        private void Camps(World w, Vector3 eye, float near, ref int made)
        {
            foreach (int gone in camps.Keys.Where(k => !w.Hosts.Any(h => h.Siege == k && h.Cell == camps[k].Cell)).ToArray())
            {
                Stand s = camps[gone].At;
                foreach (Mesh m in s.Made.Values) UnityEngine.Object.Destroy(m);
                UnityEngine.Object.Destroy(s.Face.gameObject);
                camps.Remove(gone);
            }
            foreach (Host h in w.Hosts)
            {
                if (h.Siege < 0) continue;
                if (!camps.TryGetValue(h.Siege, out var c))
                {
                    (double hx, double hz) = Ground.Shared.Center(h.Cell);
                    (double x, double z, double turn) = RealmCamps.Spot(Land, Atlas.Places[h.Siege], hx, hz);
                    camps[h.Siege] = c = (Set(Atlas.Places[h.Siege].Name + "圍城營", x, z), turn, h.Cell);
                }
                if (c.Cell != h.Cell) continue;
                Model(c.At, 0, new[] { RealmKit.Camp }, c.Turn, eye, near, ref made);
                Hoist(c.At, h.Realm);
            }
        }

        /// <summary>換成編號 look 的樣子；沒做過的先做一個。</summary>
        private void Dress(Stand s, int look, Func<Mesh> make)
        {
            if (s.Look == look) return;
            s.Look = look;
            if (!s.Made.TryGetValue(look, out Mesh m)) s.Made[look] = m = make();
            s.Face.sharedMesh = m;
        }

        /// <summary>近看細的、遠看粗的。細的一幀最多做 made 個，還沒輪到的先用粗的。</summary>
        private void Model(Stand s, int look, IEnumerable<string> files, double turn, Vector3 eye, float near, ref int made)
        {
            int level = (s.Face.transform.position - eye).sqrMagnitude < near * near ? 0 : 1;
            if (level == 0 && !s.Made.ContainsKey(look * 2) && made-- <= 0) level = 1;
            Dress(s, look * 2 + level, () => Kit.Model(RealmKit.Build(files.Select(f => kits[f]), level, Land, s.X, s.Z, turn, RealmKit.Free(Land, s.X, s.Z))));
        }

        /// <summary>城頭換上主人的旗色。</summary>
        private static void Hoist(Stand s, string realm)
        {
            if (s.Realm == realm) return;
            s.Realm = realm;
            var dye = new MaterialPropertyBlock();
            dye.SetVector(DyeId, Kit.Hex(FlagArt.Of(realm).Cloth));      // 不用 SetColor，它會照專案設定換算亮度
            s.Face.GetComponent<MeshRenderer>().SetPropertyBlock(dye);
        }

        /// <summary>城看城牆和人口，資源地看等級；城頭的旗是主人的顏色，關歸那一帶的城管。reach 是畫質高低的距離倍數。</summary>
        private void Towns(World w, Vector3 eye, float reach)
        {
            int made = 1;
            foreach ((Stand s, double turn) in passes)
            {
                Model(s, 0, new[] { RealmKit.Pass }, turn, eye, Close * reach, ref made);
                int home = Ground.Shared.Region[Ground.Shared.At(s.X, s.Z)];
                if (home >= 0) Hoist(s, w.Towns[home].Realm);
            }
            foreach ((Stand s, double turn) in ferries) Model(s, 0, new[] { RealmKit.Ferry }, turn, eye, Close * reach, ref made);
            Camps(w, eye, Close * reach, ref made);
            foreach (Town t in w.Towns)
            {
                Stand s = towns[t.Place];
                int size = RealmProps.SizeOf(t);
                Model(s, (t.Wall * 3 + size) * 2 + (World.Capital(t) ? 1 : 0), RealmKit.Town(World.Capital(t), t.Wall, t.Place, size), 0, eye, Close * reach, ref made);
                Hoist(s, t.Realm);
                if (!yields.TryGetValue(t.Place, out Stand y)) continue;
                Yield kind = World.SiteOf(t);
                int level = t.Level[World.Site];
                Model(y, level, new[] { RealmKit.Site(kind, level, Atlas.Places[t.Place].Name) }, 0, eye, Close * reach, ref made);
            }
        }

        /* ---- 樹和小村子 ---- */

        private sealed class Patch
        {
            public Task<(RealmLand.Tree[] Trees, RealmKit.Shape Village)> Work;
            public Task<RealmKit.Shape> Finer;      // 村子細的那一級，鏡頭近了才在背景做
            public RealmLand.Tree[] Trees;
            public GraphicsBuffer Leaves;
            public Bounds Box;
            public MeshFilter Village;
            public Mesh Rough, Fine;
        }

        private readonly Dictionary<(int, int), Patch> plots = new Dictionary<(int, int), Patch>();
        private GraphicsBuffer leafIndex;      // 一棵樹兩個三角形，四個角
        private readonly bool leafy = SystemInfo.maxComputeBufferInputsVertex > 0;      // 很舊的顯示卡畫不了這種樹，就只靠地面上畫的樹冠
        private const float Hamlets = RealmWoods.Gone;     // 小村子和樹畫到一樣遠，那時只剩幾個像素，收掉也看不出來

        /// <summary>鏡頭附近的樹和村子都長好了沒，自動檢查截圖前等這個。</summary>
        public bool Grown { get; private set; }

        /// <summary>只做看得到的，走遠了就收掉。一幀最多交兩塊給顯示卡，畫得慢的電腦一幀本來就長，多交幾塊才不會等太久；樹每塊照遠近只畫前面一部分。reach 是畫質高低的距離倍數。</summary>
        private void Plant(Vector3 eye, float sight, float reach, float dt)
        {
            int hand = Mathf.Clamp(Mathf.RoundToInt(dt * 120), 2, 12);
            float ex = eye.x, ez = -eye.z, gone = RealmWoods.Gone * reach, most = Mathf.Min(sight, Mathf.Sqrt(Mathf.Max(0, gone * gone - eye.y * eye.y)));
            float Off(int i, int j) => new Vector2(Mathf.Max(0, Mathf.Max(i * Plot - ex, ex - (i + 1) * Plot)), Mathf.Max(0, Mathf.Max(j * Plot - ez, ez - (j + 1) * Plot))).magnitude;
            int growing = plots.Values.Count(o => o.Work != null), sent = 0, nx = Mathf.CeilToInt((float)Land.Wide / Plot), nz = Mathf.CeilToInt((float)Land.Deep / Plot);
            List<(int, int)> want = (from j in Enumerable.Range(0, nz) from i in Enumerable.Range(0, nx) let d = Off(i, j) where d < most && !plots.ContainsKey((i, j)) orderby d select (i, j)).ToList();
            foreach ((int i, int j) in want.Take(hand + 1 - growing))
            {
                double x = i * Plot, z = j * Plot;
                plots[(i, j)] = new Patch { Work = Task.Run(() => (RealmWoods.Plant(Land, x, z, Plot), RealmHamlets.Build(hamlets, 1, Land, x, z, Plot))) };
            }
            foreach (KeyValuePair<(int, int), Patch> e in plots.ToArray())
            {
                Patch o = e.Value;
                (int i, int j) = e.Key;
                if (o.Work != null)
                {
                    if (sent >= hand || !o.Work.IsCompleted) continue;
                    RealmKit.Shape village = o.Work.Result.Village;
                    o.Trees = o.Work.Result.Trees;
                    o.Work = null;
                    if (o.Trees.Length + village.V.Length > 0) sent++;
                    if (village.V.Length > 0) (o.Village = Put(root, "Village", o.Rough = Kit.Model(village), town).GetComponent<MeshFilter>()).transform.position = new Vector3(i * Plot, 0, -j * Plot);
                    if (o.Trees.Length > 0 && leafy)
                    {
                        o.Leaves = Buffer(GraphicsBuffer.Target.Structured, o.Trees);
                        o.Box.SetMinMax(new Vector3(o.Trees.Min(t => t.X) - 1, o.Trees.Min(t => t.Y) - 1, -o.Trees.Max(t => t.Z) - 1), new Vector3(o.Trees.Max(t => t.X) + 1, o.Trees.Max(t => t.Y) + 2, -o.Trees.Min(t => t.Z) + 1));
                    }
                }
                float off = Off(i, j);
                if (off > RealmWoods.Gone * 1.5f)
                {
                    o.Leaves?.Dispose();
                    if (o.Village != null) { UnityEngine.Object.Destroy(o.Rough); UnityEngine.Object.Destroy(o.Fine); UnityEngine.Object.Destroy(o.Village.gameObject); }
                    plots.Remove(e.Key);
                    continue;
                }
                if (o.Village != null)
                {
                    float away = new Vector2(off, eye.y).magnitude;
                    if (o.Village.gameObject.activeSelf != away < Hamlets * reach) o.Village.gameObject.SetActive(away < Hamlets * reach);
                    bool close = away < Close * reach;
                    if (close && o.Fine == null)
                    {
                        double x = i * Plot, z = j * Plot;
                        o.Finer ??= Task.Run(() => RealmHamlets.Build(hamlets, 0, Land, x, z, Plot));
                        if (o.Finer.IsCompleted) { o.Fine = Kit.Model(o.Finer.Result); o.Finer = null; }
                    }
                    Mesh shape = close && o.Fine != null ? o.Fine : o.Rough;
                    if (o.Village.sharedMesh != shape) o.Village.sharedMesh = shape;
                }
                if (o.Leaves == null) continue;
                float far = Mathf.Sqrt(o.Box.SqrDistance(eye));
                int n = RealmWoods.Upto(o.Trees, far / reach) * 6;
                if (n == 0) continue;
                if (leafIndex == null || leafIndex.count < o.Trees.Length * 6) { leafIndex?.Dispose(); leafIndex = Corners(Mathf.Max(30000, o.Trees.Length)); }
                block.SetBuffer(LeavesId, o.Leaves);
                Graphics.RenderPrimitivesIndexed(Part(tree, o.Box), MeshTopology.Triangles, leafIndex, n);
                if (reach == 1 && far < 240) Graphics.RenderPrimitivesIndexed(Part(shade, o.Box), MeshTopology.Triangles, leafIndex, n);      // 畫質低就不畫樹影
            }
            Grown = want.Count == 0 && plots.Values.All(o => o.Work == null && o.Finer == null);
        }

        private static GraphicsBuffer Corners(int trees)
        {
            var o = new uint[trees * 6];
            for (int k = 0; k < trees; k++) { uint q = (uint)(k * 4); int i = k * 6; o[i] = q; o[i + 1] = q + 1; o[i + 2] = q + 2; o[i + 3] = q; o[i + 4] = q + 2; o[i + 5] = q + 3; }
            return Buffer(GraphicsBuffer.Target.Index, o);
        }

        /* ---- 國界 ---- */

        private Texture2D border, reach;
        private Task<byte[]> painting;
        private string painted;

        private void Borders(World w)
        {
            if (painting != null)
            {
                if (!painting.IsCompleted) return;
                border.SetPixelData(painting.Result, 0);
                border.Apply(false);
                painting = null;
            }
            string now = string.Join(" ", w.Towns.Select(t => t.Realm));
            if (now == painted) return;
            painted = now;
            Ground g = Ground.Shared;
            var ids = w.Realms.Select(r => r.Id).ToList();
            int[] town = w.Towns.Select(t => ids.IndexOf(t.Realm)).ToArray(), dye = ids.Select(RealmProps.Dye).ToArray();
            painting = Task.Run(() =>
            {
                int[] own = g.Region.Select(r => r < 0 ? -1 : town[r]).ToArray();
                return RealmBorder.Paint(RealmBorder.Banks(own, g.Lands.Select(l => l == Core.Campaign.Land.River || l == Core.Campaign.Land.Sea).ToArray(), g.W, g.H), g.W, g.H, dye, out int _, out int _);
            });
        }

        private bool ranged;

        /// <summary>畫出走得到的範圍；on 的意思見 RealmBorder.Reach，null 是不畫。</summary>
        public void Range(byte[] on)
        {
            ranged = on != null;
            if (!ranged) return;
            reach.SetPixelData(RealmBorder.Reach(on, Ground.Shared.W, Ground.Shared.H), 0);
            reach.Apply(false);
        }

        /* ---- 軍旗和主將 ---- */

        private sealed class Banner
        {
            public int Id, Cell;
            public string Realm;
            public bool Lead;
            public Transform Root;
            public MeshRenderer Face, Man;
            public MeshFilter Body;
            public readonly MaterialPropertyBlock Props = new MaterialPropertyBlock(), Look = new MaterialPropertyBlock();
            public float Yaw, Walk;      // 主將面朝哪裡、走路佔多少（0 站著、1 走路）
            public int Level = -1;
            public Vector3 At, Top, Foot;
            public Vector2 Pos;      // 規則座標
            public readonly Queue<Vector2> Way = new Queue<Vector2>();
        }

        // 和戰場同一套旗，做成小旗：旗面是方的，字佔滿，邊和杆子相對就粗，遠看才清楚。單位是公尺，畫的時候整面放大
        private const float Staff = 2.05f, Side = 1, Streamer = .65f;
        private static readonly int Form = Shader.PropertyToID("_Form"), Air = Shader.PropertyToID("_Air");

        private readonly Dictionary<int, Banner> banners = new Dictionary<int, Banner>();
        private readonly Dictionary<(string, bool), Mesh> staffs = new Dictionary<(string, bool), Mesh>();
        private readonly Mesh[] cloths = new Mesh[2];

        // 主將站在旗杆前面：有名有姓的騎馬，沒有主將的軍隊由裨將步行帶隊
        private const float Stature = .75f, Front = .30f;      // 人是旗子的幾成高、站在杆子前面多遠
        private RealmFigure[] figures;
        private Mesh[][] bodies;
        private Texture2D[][] skins;
        private readonly float[] pose = new float[RealmFigure.Most * 12];
        private readonly Vector4[] bones = new Vector4[RealmFigure.Most * 3];
        private static readonly int BonesId = Shader.PropertyToID("_Bones"), SkinId = Shader.PropertyToID("_MainTex");

        /// <summary>主將站好、面朝走的方向，站定了慢慢轉回來面向南邊。</summary>
        private void Lead(Banner b, Vector2 step, float high, Vector3 eye, Quaternion view, float dt)
        {
            bool walk = step.sqrMagnitude > 1e-8f;
            b.Walk = Mathf.MoveTowards(b.Walk, walk ? 1 : 0, dt * 5);
            b.Yaw = Mathf.MoveTowardsAngle(b.Yaw, walk ? Mathf.Atan2(step.x, -step.y) * Mathf.Rad2Deg : 150 + b.Id % 5 * 9, dt * (walk ? 720 : 200));
            Vector3 foot = b.At - view * Vector3.forward * (high * Front);
            Transform t = b.Man.transform;
            t.SetPositionAndRotation(b.Foot = At(foot.x, -foot.z), Quaternion.Euler(0, b.Yaw, 0));
            t.localScale = Vector3.one * (high * Stature / 6);
            int kind = b.Lead ? 1 : 0, level = (t.position - eye).magnitude < high * 14 ? 0 : 1;      // 約七十像素高以上才用精細的
            if (b.Level != level) { b.Level = level; b.Body.sharedMesh = bodies[kind][level]; b.Look.SetTexture(SkinId, skins[kind][level]); }
            RealmFigure f = figures[kind];
            double now = Time.unscaledTimeAsDouble + b.Id * 1.7;
            f.Pose(now, now, b.Walk, pose);
            for (int i = 0; i < f.Bones * 3; i++) bones[i] = new Vector4(pose[i * 4], pose[i * 4 + 1], pose[i * 4 + 2], pose[i * 4 + 3]);
            b.Look.SetVectorArray(BonesId, bones);
            b.Man.SetPropertyBlock(b.Look);
        }

        /// <summary>還有旗子在路上。</summary>
        public bool Moving => banners.Values.Any(b => b.Way.Count > 0);

        /// <summary>換了一局：旗子直接到位，不用走。</summary>
        public void Reset()
        {
            foreach (Banner b in banners.Values) Strike(b);
            banners.Clear();
            painted = null;
            fresh = true;
            Range(null);
        }

        private static Vector2 Spot(World w, Host h)
        {
            (double x, double z) = Ground.Shared.Center(h.Cell);
            Town home = w.TownAt(h);
            if (home != null) { Place p = Atlas.Places[home.Place]; x = p.X; z = p.Z; }      // 在城裡就插在城門外
            int i = w.Hosts.Where(o => o.Cell == h.Cell).TakeWhile(o => o != h).Count();
            return new Vector2((float)x + (home != null ? 7.5f + i * 6 : i * 6), (float)z + (home != null ? 5 : 0));
        }

        private void Flags(World w, float dt, float scale, Vector3 ahead, Vector3 eye)
        {
            // 每一面都和畫面平行，不各自對著鏡頭，不然兩側的會往外倒。鏡頭是從上往下看的，旗杆要往後仰，不然字會被壓扁
            float yaw = Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg, back = Mathf.Atan2(-ahead.y, new Vector2(ahead.x, ahead.z).magnitude) * Mathf.Rad2Deg * .7f;
            foreach (int id in banners.Keys.Where(k => w.Hosts.All(h => h.Id != k)).ToList()) { Strike(banners[id]); banners.Remove(id); }
            foreach (Host h in w.Hosts)
            {
                Vector2 goal = Spot(w, h);
                bool lead = h.General != null;
                if (!banners.TryGetValue(h.Id, out Banner b)) banners[h.Id] = b = new Banner { Id = h.Id, Cell = h.Cell, Pos = goal, Yaw = 150 + h.Id % 5 * 9 };
                if (b.Root == null || b.Realm != h.Realm || b.Lead != lead) Raise(b, h.Realm, lead);
                if (b.Cell != h.Cell)
                {
                    List<int> path = Marching.Path(Ground.Shared, b.Cell, h.Cell, _ => Entry.Free);
                    b.Way.Clear();
                    if (path != null && path.Count < 60) foreach (int c in path.Take(path.Count - 1)) { (double x, double z) = Ground.Shared.Center(c); b.Way.Enqueue(new Vector2((float)x, (float)z)); }
                    else b.Pos = goal;
                    b.Way.Enqueue(goal);
                    b.Cell = h.Cell;
                }
                else if (b.Way.Count == 0 && (b.Pos - goal).sqrMagnitude > .01f) b.Way.Enqueue(goal);
                Vector2 was = b.Pos;
                float go = dt * Mathf.Max(70, b.Way.Count * 14);      // 路長就走快一點，不讓人等
                while (go > 0 && b.Way.Count > 0)
                {
                    Vector2 to = b.Way.Peek();
                    float d = (to - b.Pos).magnitude;
                    if (d <= go) { b.Pos = to; b.Way.Dequeue(); go -= d; } else { b.Pos += (to - b.Pos) / d * go; go = 0; }
                }
                float high = scale * (lead ? 17 : 14);
                b.At = At(b.Pos.x, b.Pos.y);
                b.Root.SetPositionAndRotation(b.At, Quaternion.Euler(back, yaw + Mathf.Sin(Time.unscaledTime * 1.3f + h.Id) * 7, 0));
                b.Root.localScale = Vector3.one * (high / Staff);
                b.Top = b.At + b.Root.up * high;
                b.Props.SetVector(Air, new Vector4(.62f, (float)((Time.unscaledTimeAsDouble * 3.4 + h.Id * 2.4) % Standard.Round), 0, 0));
                b.Face.SetPropertyBlock(b.Props);
                Lead(b, b.Pos - was, high, eye, Quaternion.Euler(0, yaw, 0), dt);
            }
        }

        private static void Strike(Banner b)
        {
            if (b.Root == null) return;
            UnityEngine.Object.Destroy(b.Root.gameObject);
            UnityEngine.Object.Destroy(b.Man.gameObject);
        }

        /// <summary>插上一面旗，旁邊站一個主將。軍隊換了主將，旗子也要換：有主將的飄帶多兩條、杆頂插羽毛。</summary>
        private void Raise(Banner b, string realm, bool lead)
        {
            Strike(b);
            Colours c = FlagArt.Of(realm);
            if (!staffs.TryGetValue((realm, lead), out Mesh staff)) staffs[(realm, lead)] = staff = Kit.Still(FlagArt.Staff(c, Staff, Side, Side, lead ? .7 : .56, lead ? 7 : 0, 1.3));
            Mesh cloth = cloths[lead ? 1 : 0] ??= Kit.Cloth(FlagArt.Cloth(FlagArt.Tails(lead)));
            b.Realm = realm; b.Lead = lead;
            b.Root = Put(root, "Banner", staff, thing).transform;
            GameObject o = Put(b.Root, "Cloth", cloth, fabric);
            o.transform.localPosition = new Vector3(0, Staff - (float)FlagArt.Hang, 0);
            b.Face = o.GetComponent<MeshRenderer>();
            o = Put(root, "General", null, figure);
            b.Body = o.GetComponent<MeshFilter>(); b.Man = o.GetComponent<MeshRenderer>(); b.Level = -1;
            b.Look.SetVector(DyeId, Kit.Hex(c.Cloth));
            Kit.Dress(b.Props, c, Lords.Name(realm)[0], null, .84f, .5f);
            b.Props.SetVector(Form, new Vector4(Side, Side, Streamer, b.Id % 7));
        }

        /* ---- 每幀 ---- */

        /// <summary>一條虛線：沿著格子一顆一顆的點，size 是點的半徑。每一季換一次深淺，看得出要走幾季。</summary>
        public void Trail(Vector2 from, List<int> path, List<int> seasons, Color32 c, float size)
        {
            Vector2 a = from;
            float left = size;
            for (int i = 0; i < path.Count; i++)
            {
                (double x, double z) = Ground.Shared.Center(path[i]);
                var b = new Vector2((float)x, (float)z);
                float d = (b - a).magnitude;
                Color32 k = c;
                if (seasons[i] > 0) k.a = (byte)(c.a * (seasons[i] % 2 == 1 ? .5f : .75f));
                for (; left < d; left += size * 3.4f)
                {
                    Vector2 p = Vector2.Lerp(a, b, left / d);
                    Dot(p, size * 1.5f, Shade(k));
                    Dot(p, size, k);
                }
                left -= d;
                a = b;
            }
            Ring(a, size * 2.6f, size, c);
        }

        /// <summary>貼著地面的一圈，外半徑 r、寬 wide。</summary>
        public void Ring(Vector2 p, float r, float wide, Color32 c)
        {
            float rim = wide * .45f;
            Dot(p, r + rim, Shade(c), 1 - (wide + rim * 2) / (r + rim));
            Dot(p, r, c, 1 - wide / r);
        }

        /// <summary>點和圈底下墊的深色邊，在麥田、雪地、樹林上才都看得清楚。</summary>
        private static Color32 Shade(Color32 c) => new Color32(26, 17, 10, (byte)(c.a * .6f));

        private void Dot(Vector2 p, float r, Color32 c, float inner = 0)
        {
            Vector3 at = At(p.x, p.y, .15 + r * .12), dx = At(p.x + r, p.y, .15 + r * .12) - at, dz = At(p.x, p.y + r, .15 + r * .12) - at;
            marks.Add(at, dx, dz, c, inner);
        }

        public Vector2? Where(int host) => banners.TryGetValue(host, out Banner b) ? b.Pos : (Vector2?)null;

        /// <summary>每幀一開始叫，之後才能畫點和線，最後叫 Flush。high 是畫質：低的時候地面早一點變粗，樹和村子近一點就收，沒有樹影。</summary>
        public void Frame(World w, RealmRig rig, Vector3 eye, float fov, float aspect, bool high, float dt)
        {
            marks.Clear();
            if (fresh) year.Set(w.Season % 4); else year.Turn(w.Season % 4, dt);
            fresh = false;
            Shader.SetGlobalVector("_RSeason", new Vector4((float)year.Share[0], (float)year.Share[1], (float)year.Share[2], (float)year.Share[3]));
            float reach = high ? 1 : RealmWoods.Light;
            Towns(w, eye, reach);
            Borders(w);
            Shader.SetGlobalVector("_RTree", new Vector4(RealmWoods.Fade, RealmWoods.Gone, RealmWoods.Near, RealmWoods.Thin) * reach);
            Lay(eye, reach);
            Plant(eye, (float)rig.Sight(fov, aspect) + Plot * .2f, reach, dt);
            Flags(w, dt, Mathf.Clamp((float)rig.D / 420, .22f, 2.6f), At((float)rig.X, (float)rig.Z) - eye, eye);
            Shader.SetGlobalVector("_RSize", new Vector4(Land.W, Land.H, (float)RealmLand.Step, Time.unscaledTime));
            Shader.SetGlobalVector("_RHaze", new Vector4(Mathf.Max(900, (float)rig.D * 4.5f), 0));
            Shader.SetGlobalVector("_RTint", new Vector4(Mathf.Lerp(.22f, .85f, (float)rig.Far), ranged ? 1 : 0));
        }

        public void Flush() => marks.Flush();
    }
}
