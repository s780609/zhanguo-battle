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
        private const int QuadsX = 92, QuadsZ = 120;      // 一塊地幾格，剛好整除 1840 × 1560
        private const float Plot = 92, TreeNear = 300, TreeFar = 420;

        public RealmLand Land { get; private set; }
        /// <summary>滑鼠點得到的軍旗：軍隊編號、旗在地上的位置、旗有多高。</summary>
        public IEnumerable<(int Host, Vector3 Foot, float High)> Banners => banners.Values.Select(b => (b.Id, b.At, b.High));

        private readonly Transform root;
        private readonly Material ground = Kit.Load("RealmLand"), water = Kit.Load("RealmWater"), tree = Kit.Load("RealmTree"), thing = Kit.Load("RealmThing"), cloth = Kit.Load("RealmCloth");
        private readonly Quads marks;

        public RealmView()
        {
            root = new GameObject("Realm").transform;
            marks = new Quads(root, "RealmMarks", Kit.Load("RealmMark"), 6000);
            foreach (Transform t in root) t.gameObject.layer = Layer;
            root.gameObject.SetActive(false);
        }

        public void Show(bool on) => root.gameObject.SetActive(on);

        private GameObject Put(Transform parent, string name, Mesh mesh, Material m)
        {
            GameObject o = Kit.Show(parent, name, mesh, m);
            o.layer = Layer;
            return o;
        }

        /* ---- 準備 ---- */

        private sealed class Slab { public Vector3[] V; public Bounds Box; }

        private Task<(RealmLand Land, byte[] Shade, Slab[] Slabs, byte[] Noise, ushort[] Slopes, byte[] Waves, List<ushort[]> Bumps)> work;
        private readonly List<Mesh[]> slabs = new List<Mesh[]>();
        private readonly List<MeshFilter> faces = new List<MeshFilter>();
        private int step;
        private bool coarse;

        public bool Ready { get; private set; }
        public float Share => Ready ? 1 : work == null ? 0 : !work.IsCompleted ? .3f : .5f + .5f * faces.Count / (20 * 13);

        public void Want()
        {
            if (work != null || Ready) return;
            byte[] file = Resources.Load<TextAsset>("Art/realm").bytes;
            work = Task.Run(() =>
            {
                var land = new RealmLand(file);
                Ground _ = Ground.Shared;      // 規則的格子也順便算好
                byte[] shade = land.Shade();
                int nx = (land.W - 1) / QuadsX, nz = (land.H - 1) / QuadsZ;
                var all = new Slab[nx * nz];
                Parallel.For(0, all.Length, k => all[k] = Cut(land, k % nx * QuadsX, k / nx * QuadsZ));
                var noise = new byte[256 * 256];
                new System.Random(350).NextBytes(noise);
                return (land, shade, all, noise, land.Slopes(), RealmNoise.Waves(), RealmNoise.Shrink(RealmNoise.Bumps(), RealmNoise.Size, 2));
            });
        }

        private static Slab Cut(RealmLand land, int i0, int j0)
        {
            var s = new Slab { V = new Vector3[(QuadsX + 1) * (QuadsZ + 1)] };
            float low = 99, high = -99;
            for (int j = 0; j <= QuadsZ; j++)
                for (int i = 0; i <= QuadsX; i++)
                {
                    float y = land.High[(j0 + j) * land.W + i0 + i];
                    low = Mathf.Min(low, y); high = Mathf.Max(high, y);
                    s.V[j * (QuadsX + 1) + i] = new Vector3((i0 + i) * (float)RealmLand.Step, y, -(j0 + j) * (float)RealmLand.Step);
                }
            s.Box.SetMinMax(new Vector3(s.V[0].x, low, s.V[s.V.Length - 1].z), new Vector3(s.V[s.V.Length - 1].x, high, s.V[0].z));
            return s;
        }

        /// <summary>every 是隔幾點取一點：近看每點都用，遠看減半，省顯示卡。</summary>
        private static ushort[] Weave(int every)
        {
            var o = new List<ushort>();
            const int w = QuadsX + 1;
            for (int j = 0; j < QuadsZ; j += every)
                for (int i = 0; i < QuadsX; i += every)
                {
                    int a = j * w + i, b = a + every, c = a + every * w, d = c + every;
                    // 兩種斜法交錯，山脊才不會全往同一邊斜
                    int[] t = (i / every + j / every) % 2 == 0 ? new[] { a, b, d, a, d, c } : new[] { a, b, c, b, d, c };
                    foreach (int v in t) o.Add((ushort)v);
                }
            return o.ToArray();
        }

        private ushort[] fine, half;

        /// <summary>把算好的東西交給顯示卡，late 說時間到了就先停，下一幀接著做。</summary>
        public bool Prepare(Func<bool> late)
        {
            if (Ready) return true;
            Want();
            if (!work.IsCompleted) return false;
            var got = work.Result;      // 背景出錯會在這裡丟出來
            if (step == 0)
            {
                const int n = RealmNoise.Size;
                Texture2D waves = Picture(n, n, TextureFormat.RGBA32, got.Waves, true, 2);
                var bumps = new Texture2D(n, n, TextureFormat.RG32, true, true) { filterMode = FilterMode.Trilinear, anisoLevel = 2 };
                for (int l = 0; l < got.Bumps.Count; l++) bumps.SetPixelData(got.Bumps[l], l);
                bumps.Apply(false);
                waves.wrapMode = bumps.wrapMode = TextureWrapMode.Repeat;
                Shader.SetGlobalTexture("_RWave", waves); Shader.SetGlobalTexture("_RBump", bumps);
                Shader.SetGlobalTexture("_RSlope", Picture(got.Land.W, got.Land.H, TextureFormat.RG32, got.Slopes, false));
                step = 1;
                if (late()) return false;
            }
            if (step == 1)
            {
                Land = got.Land;
                Texture2D high = Picture(Land.W, Land.H, TextureFormat.RFloat, Land.High, false), shade = Picture(Land.W, Land.H, TextureFormat.RGBA32, got.Shade, true), cover = Picture(Land.CoverW, Land.CoverH, TextureFormat.RGBA32, Land.Cover, true);
                Texture2D noise = Picture(256, 256, TextureFormat.R8, got.Noise, true);
                noise.wrapMode = TextureWrapMode.Repeat;
                Texture2D trees = Picture(1280, 512, TextureFormat.RGBA32, Resources.Load<TextAsset>("Art/realmtree").bytes, true);
                trees.mipMapBias = -.6f;      // 遠處的樹才不會糊成一團
                tree.mainTexture = trees;
                Texture2D detail = Picture(1024, 1024, TextureFormat.RGBA32, Resources.Load<TextAsset>("Art/realmdetail").bytes, true);
                detail.wrapMode = TextureWrapMode.Repeat;
                Shader.SetGlobalTexture("_RDetail", detail);
                Shader.SetGlobalTexture("_RHigh", high); Shader.SetGlobalTexture("_RCover", cover); Shader.SetGlobalTexture("_RShade", shade); Shader.SetGlobalTexture("_RNoise", noise);
                Shader.SetGlobalTexture("_RBorder", border = Picture(Ground.Shared.W * RealmBorder.Fine, Ground.Shared.H * RealmBorder.Fine, TextureFormat.RGBA32, new byte[Ground.Shared.W * Ground.Shared.H * RealmBorder.Fine * RealmBorder.Fine * 4], false));
                Shader.SetGlobalTexture("_RReach", reach = Picture(border.width, border.height, TextureFormat.RG16, new byte[border.width * border.height * 2], false));
                Shader.SetGlobalVector("_RSun", new Vector4((float)RealmLand.Sun.X, (float)RealmLand.Sun.Y, (float)RealmLand.Sun.Z));
                Shader.SetGlobalVector("_RTree", new Vector4(TreeNear, TreeFar));
                fine = Weave(1); half = Weave(2);
                var sea = new Mesh { vertices = new[] { new Vector3(-6000, 0, 6000), new Vector3(8000, 0, 6000), new Vector3(8000, 0, -8000), new Vector3(-6000, 0, -8000) }, triangles = new[] { 0, 1, 2, 0, 2, 3 } };
                Put(root, "Water", sea, water);
                Places();
                step = 2;
            }
            while (faces.Count < got.Slabs.Length)
            {
                if (late()) return false;
                Slab s = got.Slabs[faces.Count];
                Mesh Make(ushort[] ix)
                {
                    var m = new Mesh { vertices = s.V, bounds = s.Box };
                    m.SetIndices(ix, MeshTopology.Triangles, 0, false);
                    m.UploadMeshData(true);
                    return m;
                }
                slabs.Add(new[] { Make(fine), Make(half) });
                faces.Add(Put(root, "Land", slabs[slabs.Count - 1][0], ground).GetComponent<MeshFilter>());
            }
            work = null;      // 都在顯示卡上了，背景算的那幾十 MB 可以還回去
            return Ready = true;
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
        private sealed class Stand { public MeshFilter Face; public double X, Z; public int Look = -1; public readonly Dictionary<int, Mesh> Made = new Dictionary<int, Mesh>(); }

        private readonly Dictionary<int, Stand> towns = new Dictionary<int, Stand>(), yields = new Dictionary<int, Stand>();
        private readonly RealmYear year = new RealmYear();
        private bool fresh = true;      // 剛換一局，季節直接到位

        public Vector3 At(double x, double z, double lift = 0) => new Vector3((float)x, (float)(Land.Stand(x, z) + lift), -(float)z);
        public Vector3 At(int cell, double lift = 0) { (double x, double z) = Ground.Shared.Center(cell); return At(x, z, lift); }

        private void Places()
        {
            Mesh gate = Kit.Still(RealmProps.Gate());
            foreach (Place p in Atlas.Places)
            {
                GameObject o = Put(root, p.Name, p.Town ? null : gate, thing);
                o.transform.position = At(p.X, p.Z);
                if (p.Town) { towns[p.Id] = new Stand { Face = o.GetComponent<MeshFilter>(), X = p.X, Z = p.Z }; continue; }
                // 關門順著路的方向
                (int a, int b, _) = Atlas.Roads.FirstOrDefault(r => r.A == p.Id || r.B == p.Id);
                Place to = Atlas.Places[a == p.Id ? b : a];
                o.transform.rotation = Quaternion.LookRotation(new Vector3((float)(to.X - p.X), 0, -(float)(to.Z - p.Z)));
            }
            foreach (KeyValuePair<int, (Yield Kind, double X, double Z)> s in Atlas.Sites)
            {
                GameObject o = Put(root, Atlas.Places[s.Key].Name + Works.Sites[s.Value.Kind].Name, null, thing);
                o.transform.position = At(s.Value.X, s.Value.Z);
                yields[s.Key] = new Stand { Face = o.GetComponent<MeshFilter>(), X = s.Value.X, Z = s.Value.Z };
            }
        }

        /// <summary>換成編號 look 的樣子；沒做過的先做一個，跟著地面高低擺好。</summary>
        private void Dress(Stand s, int look, Func<MeshData> make)
        {
            if (s.Look == look) return;
            s.Look = look;
            if (!s.Made.TryGetValue(look, out Mesh m)) s.Made[look] = m = Kit.Still(RealmProps.Drape(make(), Land, s.X, s.Z));
            s.Face.sharedMesh = m;
        }

        /// <summary>城看城牆和人口，資源地看等級，糧田還看季節。</summary>
        private void Towns(World w)
        {
            int season = w.Season % 4;
            foreach (Town t in w.Towns)
            {
                Stand s = towns[t.Place];
                int size = RealmProps.SizeOf(t);
                Dress(s, t.Wall * 3 + size, () => RealmProps.Town(World.Capital(t), t.Wall, t.Place, size, (x, z) => Land.Height(s.X + x, s.Z - z) > .3));
                if (!yields.TryGetValue(t.Place, out Stand y)) continue;
                Yield kind = World.SiteOf(t);
                int level = t.Level[World.Site], now = kind == Yield.Grain ? season : 0;
                Dress(y, level * 4 + now, () => RealmProps.Site(kind, level, now, t.Place));
            }
        }

        /* ---- 樹 ---- */

        [StructLayout(LayoutKind.Sequential)]
        private struct Leaf { public Vector3 P, Uv; }

        private sealed class Wood { public Task<Leaf[]> Work; public GameObject Obj; public Mesh Mesh; }

        private readonly Dictionary<(int, int), Wood> woods = new Dictionary<(int, int), Wood>();
        private uint[] leafIndex = new uint[0];

        private Leaf[] Grow(double x0, double z0)
        {
            List<RealmLand.Tree> all = Land.Trees(x0, z0, Plot, .62);
            var v = new Leaf[all.Count * 4];
            for (int i = 0; i < all.Count; i++)
            {
                RealmLand.Tree t = all[i];
                var p = new Vector3(t.X, t.Y, -t.Z);
                v[i * 4] = new Leaf { P = p, Uv = new Vector3(-.5f, 0, t.Seed) };
                v[i * 4 + 1] = new Leaf { P = p, Uv = new Vector3(-.5f, 1, t.Seed) };
                v[i * 4 + 2] = new Leaf { P = p, Uv = new Vector3(.5f, 1, t.Seed) };
                v[i * 4 + 3] = new Leaf { P = p, Uv = new Vector3(.5f, 0, t.Seed) };
            }
            return v;
        }

        /// <summary>只種鏡頭附近的樹，走遠了就收掉。一幀最多交一塊給顯示卡。</summary>
        private void Trees(Vector3 eye)
        {
            float ex = eye.x, ez = -eye.z, most = Mathf.Sqrt(Mathf.Max(0, TreeFar * TreeFar - eye.y * eye.y));
            float Off(int i, int j) => new Vector2(Mathf.Max(0, Mathf.Max(i * Plot - ex, ex - (i + 1) * Plot)), Mathf.Max(0, Mathf.Max(j * Plot - ez, ez - (j + 1) * Plot))).magnitude;
            int growing = woods.Values.Count(o => o.Obj == null);
            int nx = Mathf.CeilToInt((float)Land.Wide / Plot), nz = Mathf.CeilToInt((float)Land.Deep / Plot);
            if (eye.y < TreeFar)
                foreach ((int i, int j) in from j in Enumerable.Range(0, nz) from i in Enumerable.Range(0, nx) let d = Off(i, j) where d < most && !woods.ContainsKey((i, j)) orderby d select (i, j))
                {
                    if (growing++ >= 3) break;
                    double x = i * Plot, z = j * Plot;
                    woods[(i, j)] = new Wood { Work = Task.Run(() => Grow(x, z)) };
                }
            bool sent = false;
            foreach (KeyValuePair<(int, int), Wood> e in woods.ToArray())
            {
                Wood o = e.Value;
                float d = Off(e.Key.Item1, e.Key.Item2);
                if (o.Obj == null)
                {
                    if (sent || !o.Work.IsCompleted) continue;
                    Sprout(o, o.Work.Result);
                    sent = true;
                }
                if (d > TreeFar * 1.7f) { UnityEngine.Object.Destroy(o.Obj); UnityEngine.Object.Destroy(o.Mesh); woods.Remove(e.Key); continue; }
                bool on = d < most;
                if (o.Obj.activeSelf != on) o.Obj.SetActive(on);
            }
        }

        private void Sprout(Wood o, Leaf[] v)
        {
            int n = v.Length / 4 * 6;
            if (leafIndex.Length < n)
            {
                leafIndex = new uint[Mathf.Max(n, 150000)];
                for (int k = 0; k + 5 < leafIndex.Length; k += 6) { uint q = (uint)(k / 6 * 4); leafIndex[k] = q; leafIndex[k + 1] = q + 1; leafIndex[k + 2] = q + 2; leafIndex[k + 3] = q; leafIndex[k + 4] = q + 2; leafIndex[k + 5] = q + 3; }
            }
            o.Mesh = new Mesh();
            if (v.Length > 0)
            {
                o.Mesh.SetVertexBufferParams(v.Length, new VertexAttributeDescriptor(VertexAttribute.Position), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 3));
                o.Mesh.SetVertexBufferData(v, 0, 0, v.Length);
                o.Mesh.SetIndexBufferParams(n, IndexFormat.UInt32);
                o.Mesh.SetIndexBufferData(leafIndex, 0, 0, n);
                o.Mesh.subMeshCount = 1;
                o.Mesh.SetSubMesh(0, new SubMeshDescriptor(0, n));
                o.Mesh.RecalculateBounds();
                Bounds b = o.Mesh.bounds;
                b.Expand(3);
                o.Mesh.bounds = b;
            }
            o.Mesh.UploadMeshData(true);
            o.Obj = Put(root, "Trees", o.Mesh, tree);
            o.Work = null;
        }

        /// <summary>附近的樹都種好了沒，自動檢查截圖前等這個。</summary>
        public bool Grown => woods.Values.All(o => o.Obj != null);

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
                return RealmBorder.Paint(RealmBorder.Banks(own, g.Lands.Select(l => l == Core.Campaign.Land.River).ToArray(), g.W, g.H), g.W, g.H, dye, out int _, out int _);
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

        /* ---- 軍旗 ---- */

        private sealed class Banner
        {
            public int Id, Cell;
            public string Realm;
            public Transform Root, Cloth;
            public MeshRenderer Face;
            public Vector3 At;
            public Vector2 Pos;      // 規則座標
            public float High;
            public readonly Queue<Vector2> Way = new Queue<Vector2>();
        }

        private readonly Dictionary<int, Banner> banners = new Dictionary<int, Banner>();
        private readonly Dictionary<string, Material> cloths = new Dictionary<string, Material>();
        private Mesh pole, flag;

        /// <summary>還有旗子在路上。</summary>
        public bool Moving => banners.Values.Any(b => b.Way.Count > 0);

        /// <summary>換了一局：旗子直接到位，不用走。</summary>
        public void Reset()
        {
            foreach (Banner b in banners.Values) UnityEngine.Object.Destroy(b.Root.gameObject);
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

        private void Flags(World w, float dt, float scale, Vector3 eye)
        {
            pole ??= Kit.Still(RealmProps.Pole());
            flag ??= Bend();
            foreach (int id in banners.Keys.Where(k => w.Hosts.All(h => h.Id != k)).ToList()) { UnityEngine.Object.Destroy(banners[id].Root.gameObject); banners.Remove(id); }
            foreach (Host h in w.Hosts)
            {
                Vector2 goal = Spot(w, h);
                if (!banners.TryGetValue(h.Id, out Banner b))
                {
                    banners[h.Id] = b = new Banner { Id = h.Id, Cell = h.Cell, Realm = h.Realm, Pos = goal };
                    b.Root = Put(root, "Banner", pole, thing).transform;
                    GameObject c = Put(b.Root, "Cloth", flag, Cloth(h.Realm));
                    b.Cloth = c.transform; b.Face = c.GetComponent<MeshRenderer>();
                }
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
                float go = dt * Mathf.Max(70, b.Way.Count * 14);      // 路長就走快一點，不讓人等
                while (go > 0 && b.Way.Count > 0)
                {
                    Vector2 to = b.Way.Peek();
                    float d = (to - b.Pos).magnitude;
                    if (d <= go) { b.Pos = to; b.Way.Dequeue(); go -= d; } else { b.Pos += (to - b.Pos) / d * go; go = 0; }
                }
                b.High = scale * (h.General != null ? 17 : 14);
                b.At = At(b.Pos.x, b.Pos.y);
                b.Root.position = b.At;
                Vector3 away = b.At - eye;
                b.Root.rotation = Quaternion.Euler(0, Mathf.Atan2(away.x, away.z) * Mathf.Rad2Deg + Mathf.Sin(Time.unscaledTime * 1.3f + h.Id) * 7, 0);
                b.Root.localScale = Vector3.one * b.High;
            }
        }

        /// <summary>旗面：高 1 的杆上掛一塊，微微彎著。</summary>
        private static Mesh Bend()
        {
            const int n = 10;
            var v = new Vector3[(n + 1) * 2]; var uv = new Vector2[v.Length]; var nor = new Vector3[v.Length]; var col = new Color32[v.Length]; var t = new int[n * 6];
            for (int i = 0; i <= n; i++)
            {
                float k = i / (float)n, z = Mathf.Sin(k * 5) * .035f * k;
                for (int j = 0; j < 2; j++)
                {
                    int a = i * 2 + j;
                    v[a] = new Vector3(.012f + k * .36f, .46f + j * .5f - k * k * .03f, z); uv[a] = new Vector2(k, j); nor[a] = new Vector3(Mathf.Cos(k * 5) * .35f, .25f, -1).normalized; col[a] = Color.white;
                }
                if (i == n) break;
                int o = i * 6, q = i * 2;
                t[o] = q; t[o + 1] = q + 1; t[o + 2] = q + 3; t[o + 3] = q; t[o + 4] = q + 3; t[o + 5] = q + 2;
            }
            return new Mesh { vertices = v, uv = uv, normals = nor, colors32 = col, triangles = t };
        }

        private Material Cloth(string realm)
        {
            if (cloths.TryGetValue(realm, out Material m)) return m;
            const int w = 192, h = 256;
            Color ground = Kit.Hex(RealmProps.Dye(realm)), trim = Kit.Hex(0xe2bd74);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int e = Mathf.Min(Mathf.Min(x, w - 1 - x), Mathf.Min(y, h - 1 - y));
                    Color c = e >= 6 && e < 15 ? trim : ground * (.86f + .28f * Mathf.PerlinNoise(x * .03f, y * .03f));
                    c.a = 1;
                    px[y * w + x] = c;
                }
            Kit.DrawGlyph(px, w, h, Lords.Name(realm)[0], w / 2, h / 2, 150, Kit.Hex(0xfff6e0));
            return cloths[realm] = new Material(cloth) { mainTexture = Kit.Paint(w, h, px) };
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

        /// <summary>每幀一開始叫，之後才能畫點和線，最後叫 Flush。</summary>
        public void Frame(World w, RealmRig rig, Vector3 eye, float dt)
        {
            marks.Clear();
            if (fresh) year.Set(w.Season % 4); else year.Turn(w.Season % 4, dt);
            fresh = false;
            Shader.SetGlobalVector("_RSeason", new Vector4((float)year.Share[0], (float)year.Share[1], (float)year.Share[2], (float)year.Share[3]));
            Towns(w);
            Borders(w);
            Trees(eye);
            Flags(w, dt, Mathf.Clamp((float)rig.D / 420, .22f, 2.6f), eye);
            bool far = rig.D > 620;
            if (far != coarse) { coarse = far; for (int i = 0; i < faces.Count; i++) faces[i].sharedMesh = slabs[i][far ? 1 : 0]; }
            Shader.SetGlobalVector("_RSize", new Vector4(Land.W, Land.H, (float)RealmLand.Step, Time.unscaledTime));
            Shader.SetGlobalVector("_RHaze", new Vector4(Mathf.Max(900, (float)rig.D * 4.5f), 0));
            Shader.SetGlobalVector("_RTint", new Vector4(Mathf.Lerp(.22f, .85f, (float)rig.Far), ranged ? 1 : 0));
        }

        public void Flush() => marks.Flush();
    }
}
