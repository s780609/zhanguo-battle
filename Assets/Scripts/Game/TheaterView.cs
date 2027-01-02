using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using Zhanguo.Art;
using Zhanguo.Core;
using Zhanguo.Core.Theater;
using Object = UnityEngine.Object;

namespace Zhanguo.Game
{
    /// <summary>
    /// 一張天下的地、河、樹、城和城外的建設。整塊地的粗版一開始就做好；鏡頭拉近的地方才在背景做細的，走遠了就丟掉。
    /// </summary>
    internal sealed class TheaterView
    {
        /// <summary>地形、樹多近換成細的；真的樹多近用最細的；草多遠就不畫。</summary>
        private const float Sharp = 520, Woods = 420, Fine = 95, Blades = 150;
        private const int Keep = 26, Lawns = 60, Stands = 24;

        /// <summary>一塊地。Coarse 一直都在，Near 是走近才做的。</summary>
        private sealed class Patch
        {
            public int I, J;
            public Vector2 At;
            public GameObject Soil, Canopy, SoilNear;
            public Task<(Block Soil, List<WorldArt.Grove> Trees)> Work;
            /// <summary>這塊地上的樹；Rest 是還沒上傳的，一幀上傳一小塊，全部好了才換掉樹冠。</summary>
            public readonly List<Wood> Woods = new List<Wood>();
            public Queue<WorldArt.Grove> Rest;
            public readonly List<Object> Owned = new List<Object>();
            public float Used;
            public bool Made => SoilNear != null;
        }

        /// <summary>一小塊樹：遠看的一直在，近看的走近了才做。</summary>
        private sealed class Wood { public Vector2 At; public WorldArt.Grove Grove; public GameObject Far, Near; public Mesh Mesh; public Task<Block> Work; public float Used; }

        private sealed class Lawn { public Vector2 At; public GameObject Box; public Task<Block> Work; public float Used; public Mesh Mesh; }

        /// <summary>一座城：一塊一塊的城牆和房子，城外三樣建設。</summary>
        private sealed class Town
        {
            public City City;
            public Transform Root;
            public int Level, Holder;
            public Task<List<FortArt.Lot>> Work;
            public readonly List<(Vector3 At, GameObject[] Levels)> Lots = new List<(Vector3, GameObject[])>();
            public readonly int[] Built = { -1, -1, -1 };
            public readonly GameObject[] Plots = new GameObject[3];
            public readonly List<Object> Owned = new List<Object>();
        }

        public Look Look { get; private set; }
        public Ground Land { get; private set; }

        private readonly Transform parent;
        private readonly Material lit = Kit.Load("Lit"), ground = Kit.Load("Ground"), grass = Kit.Load("Grass"), sky = Kit.Load("Sky"), far = Kit.Load("Far"), floor = Kit.Load("Floor"), water = Kit.Load("Water");
        private GameObject root, dome, clouds, tracks;
        private WorldArt art;
        private Patch[] patches;
        private readonly Dictionary<(int, int), Lawn> lawns = new Dictionary<(int, int), Lawn>();
        private readonly List<Town> towns = new List<Town>();
        private readonly List<Object> owned = new List<Object>();
        private Dictionary<string, byte[]> files;
        private Task<Ground> survey;
        private Task<Made> making;
        private Queue<Action> todo;
        private int all;
        private bool best = true;

        /// <summary>背景算好、等著上傳的整塊地。</summary>
        private sealed class Made { public WorldArt Art; public Block[] Soil, Canopy, Stream; public Block Tracks, Hills, Clouds, Sky; }

        public TheaterView(Transform parent) { this.parent = parent; }

        /// <summary>開始量地。整塊地的規則資料只算一次，重新開始不用再算。</summary>
        public void Want()
        {
            if (Land != null || survey != null) return;
            byte[] map = Kit.Bytes("realm");
            survey = Task.Run(() => TheaterSite.Survey(new RealmLand(map)));
        }

        /// <summary>地量好了沒有。</summary>
        public bool Surveyed
        {
            get
            {
                if (Land == null && survey != null && survey.IsCompleted) { Land = survey.GetAwaiter().GetResult(); survey = null; }
                return Land != null;
            }
        }

        public double Share => Land == null ? 0 : todo == null ? .25 : .5 + .5 * (1 - todo.Count / (double)Math.Max(1, all));

        /// <summary>世界的粗版和三座城都好了嗎；還沒好就上傳到 late() 為止。</summary>
        public bool Ready(War war, Func<bool> late)
        {
            if (!Surveyed || war == null) return false;
            if (towns.Count == 0)
            {
                files = war.Cities.SelectMany(c => Enumerable.Range(1, 3).SelectMany(l => FortArt.Files(Fort.Stand(l, 0, 1, 0, 0)))).Distinct().ToDictionary(n => n, Kit.Bytes);
                foreach (City c in war.Cities) towns.Add(new Town { City = c, Work = Raise(c.Fort), Level = c.Fort.Level, Holder = c.Fort.Holder });
            }
            if (root == null)
            {
                if (making == null) { Ground g = Land; making = Task.Run(() => Make(g)); }
                if (!making.IsCompleted) return false;
                Lay(making.GetAwaiter().GetResult());
                making = null;
            }
            while (todo.Count > 0) { if (late()) return false; todo.Dequeue()(); }
            foreach (Town t in towns) if (t.Work != null) { if (!t.Work.IsCompleted || late()) return false; Settle(t); }
            return true;
        }

        private Task<List<FortArt.Lot>> Raise(Fort f) { Dictionary<string, byte[]> read = files; return Task.Run(() => WorldArt.Town(f).Build(n => read[n], 2)); }

        private static Made Make(Ground g)
        {
            var a = new WorldArt(g);
            int n = WorldArt.Wide * WorldArt.Deep;
            var m = new Made { Art = a, Soil = new Block[n], Canopy = new Block[n], Stream = new Block[n], Tracks = a.Tracks() };
            Parallel.For(0, n, new ParallelOptions { MaxDegreeOfParallelism = Mathf.Max(1, Environment.ProcessorCount - 1) }, k =>
            {
                int i = k % WorldArt.Wide, j = k / WorldArt.Wide;
                m.Soil[k] = a.Soil(i, j, a.Wet(i, j) ? 8 : 20);
                m.Canopy[k] = a.Canopy(i, j);
                m.Stream[k] = a.Stream(i, j);
            });
            m.Hills = new Block(WorldArt.Far(Props.Mountains(a.Look, 12), 14, 4.5));
            m.Clouds = new Block(WorldArt.Far(Props.Clouds(a.Look, 9), 12, 5));
            m.Sky = new Block(WorldArt.Far(Props.Sky(a.Look.Top, a.Look.Sky), 12, 12));
            return m;
        }

        private void Lay(Made m)
        {
            art = m.Art;
            Look = art.Look;
            root = new GameObject("Theater");
            root.transform.SetParent(parent, false);
            root.SetActive(false);
            Transform t = root.transform;
            todo = new Queue<Action>();
            patches = new Patch[m.Soil.Length];
            Mesh Own(Mesh q) { owned.Add(q); return q; }
            for (int k = 0; k < patches.Length; k++)
            {
                int i = k % WorldArt.Wide, j = k / WorldArt.Wide;
                (double x, double z) = WorldArt.Corner(i, j);
                var p = patches[k] = new Patch { I = i, J = j, At = new Vector2((float)x + WorldArt.Tile / 2f, -(float)z - WorldArt.Tile / 2f) };
                Block soil = m.Soil[k], canopy = m.Canopy[k], stream = m.Stream[k];
                todo.Enqueue(() =>
                {
                    p.Soil = Kit.Show(t, "Soil", Own(Kit.Still(soil)), ground);
                    if (canopy != null) p.Canopy = Kit.Show(t, "Canopy", Own(Kit.Still(canopy)), lit);
                    if (stream != null) Kit.Show(t, "Stream", Own(Kit.Still(stream)), water);
                });
            }
            todo.Enqueue(() =>
            {
                tracks = Kit.Show(t, "Tracks", Own(Kit.Still(m.Tracks)), lit);
                Kit.Show(t, "Hills", Own(Kit.Still(m.Hills)), far);
                clouds = Kit.Show(t, "Clouds", Own(Kit.Still(m.Clouds)), far);
                dome = Kit.Show(t, "Sky", Own(Kit.Still(m.Sky)), sky);
                var plane = new MeshData();
                var c = new Rgb(Look.Floor).Lerp(new Rgb(Look.Sky), .4);
                const double e = 14000;
                plane.Tri(new V3(-e, -9, -e), new V3(-e, -9, e), new V3(e, -9, -e), c, c, c);
                plane.Tri(new V3(e, -9, -e), new V3(-e, -9, e), new V3(e, -9, e), c, c, c);
                Kit.Show(t, "Floor", Own(Kit.Still(plane)), floor);
            });
            all = todo.Count;
        }

        /// <summary>這一局的城換上去（重新開始時城牆和建設要重來）。</summary>
        public void Muster(War war)
        {
            for (int i = 0; i < towns.Count; i++)
            {
                Town t = towns[i];
                t.City = war.Cities[i];
                for (int k = 0; k < 3; k++) t.Built[k] = -1;
            }
        }

        public void Show(bool on) { if (root != null) root.SetActive(on); }

        public void SetQuality(bool high) => best = high;

        /// <summary>城牆和房子上傳好，換掉舊的。</summary>
        private void Settle(Town t)
        {
            List<FortArt.Lot> made = t.Work.GetAwaiter().GetResult();
            t.Work = null;
            if (t.Root != null) Object.Destroy(t.Root.gameObject);
            foreach (Object o in t.Owned) Object.Destroy(o);
            t.Owned.Clear(); t.Lots.Clear();
            t.Root = new GameObject("City " + t.City.Name).transform;
            t.Root.SetParent(root.transform, false);
            t.Root.localPosition = new Vector3((float)t.City.Fort.Mid, 0, -(float)t.City.Fort.Z);
            foreach (FortArt.Lot l in made)
            {
                var levels = new GameObject[3];
                for (int k = 0; k < 3; k++)
                {
                    Mesh m = Kit.Still(l.Levels[k]);
                    t.Owned.Add(m);
                    levels[k] = Kit.Show(t.Root, "City", m, lit, true);
                    levels[k].SetActive(k == 2);
                }
                t.Lots.Add((t.Root.localPosition + new Vector3((float)l.X, 0, -(float)l.Z), levels));
            }
        }

        /// <summary>建設變了（等級、正在蓋、換主人）就重做那一塊。</summary>
        private void Works(Town t)
        {
            City c = t.City;
            if (t.Work == null && (c.Fort.Level != t.Level)) { t.Level = c.Fort.Level; t.Work = Raise(c.Fort); }
            if (t.Work != null && t.Work.IsCompleted) Settle(t);
            for (int k = 0; k < 3; k++)
            {
                var w = (Work)k;
                bool rising = c.Building != null && c.Building.Type == null && c.Building.Work == w;
                int now = c.Built[k] * 4 + (rising ? 2 : 0) + c.Side;
                if (now == t.Built[k]) continue;
                t.Built[k] = now;
                var p = c.Plot(w);
                if (t.Plots[k] != null) { Object.Destroy(t.Plots[k].GetComponent<MeshFilter>().sharedMesh); Object.Destroy(t.Plots[k]); }
                MeshData m = Estate.Make(w, c.Built[k], rising, FlagArt.Of(c.Side == 0 ? "qin" : "wei").Cloth, c.Id);
                t.Plots[k] = Kit.Show(root.transform, "Works", m.P.Count == 0 ? null : Kit.Still(m), lit, true);
                t.Plots[k].transform.localPosition = new Vector3((float)p.X, 0, -(float)p.Z);
            }
        }

        private static float Away(Vector2 at, float half, Vector3 eye)
        {
            var to = new Vector2(Mathf.Max(0, Mathf.Abs(eye.x - at.x) - half), Mathf.Max(0, Mathf.Abs(eye.z - at.y) - half));
            return new Vector3(to.x, eye.y * .8f, to.y).magnitude;
        }

        private static void Set(GameObject o, bool on) { if (o != null && o.activeSelf != on) o.SetActive(on); }

        /// <summary>每幀：跟著鏡頭換粗細，背景做好的一次上傳一塊。</summary>
        public void Follow(Vector3 eye, float distance, float now)
        {
            dome.transform.position = eye;
            clouds.transform.rotation = Quaternion.Euler(0, now * .05f, 0);
            tracks.SetActive(distance > 380);
            QualitySettings.shadowDistance = Mathf.Clamp(distance * 2.2f, 60, distance > 900 ? 60 : 700);
            bool up = false;
            int busy = 0;
            foreach (Patch p in patches) if (p.Work != null) busy++;
            Patch want = null;
            float least = Sharp;
            foreach (Patch p in patches)
            {
                float d = Away(p.At, WorldArt.Tile / 2f, eye);
                bool near = d < Sharp;
                if (near) p.Used = now;
                if (p.Work != null && p.Work.IsCompleted && !up)
                {
                    up = true;
                    (Block soil, List<WorldArt.Grove> trees) = p.Work.GetAwaiter().GetResult();
                    p.Work = null;
                    Mesh m = Kit.Still(soil);
                    p.Owned.Add(m);
                    p.SoilNear = Kit.Show(root.transform, "Soil near", m, ground);
                    p.Rest = new Queue<WorldArt.Grove>(trees);
                }
                else if (near && p.Made && p.Rest.Count > 0 && !up)
                {
                    up = true;
                    WorldArt.Grove g = p.Rest.Dequeue();
                    Mesh m = Kit.Still(g.Far);
                    p.Owned.Add(m);
                    var w = new Wood { At = new Vector2((float)g.X, -(float)g.Z), Grove = g, Far = Kit.Show(root.transform, "Trees far", m, lit, true) };
                    w.Far.SetActive(false);
                    p.Woods.Add(w);
                }
                if (near && !p.Made && p.Work == null && d < least) { least = d; want = p; }
                bool sharp = near && p.Made, wood = sharp && d < Woods && p.Rest.Count == 0;
                Set(p.SoilNear, sharp); Set(p.Soil, !sharp);
                Set(p.Canopy, !wood);
                foreach (Wood w in p.Woods) up |= Grow(w, wood, eye, now, up);
            }
            if (want != null && busy < 2)
            {
                int i = want.I, j = want.J;
                WorldArt a = art;
                want.Work = Task.Run(() => { var t = a.Trees(i, j); return (a.Soil(i, j, 4), t); });
            }
            Thin();
            List<Patch> made = patches.Where(p => p.Made).ToList();
            if (made.Count > Keep) Drop(made.OrderBy(p => p.Used).First());
            Mow(eye, now, up);
            foreach (Town t in towns)
            {
                Works(t);
                foreach ((Vector3 at, GameObject[] levels) in t.Lots)
                {
                    float d = Mathf.Max(0, (eye - at).magnitude - 24) * (best ? 1 : 2);
                    int on = d < FortView.Fine ? 0 : d < FortView.Plain ? 1 : 2;
                    for (int k = 0; k < 3; k++) Set(levels[k], k == on);
                }
            }
        }

        private readonly List<Wood> grown = new List<Wood>();

        /// <summary>一小塊樹換粗細。近看的在背景做，這一幀上傳了東西就傳回 true。</summary>
        private bool Grow(Wood w, bool on, Vector3 eye, float now, bool up)
        {
            float d = Away(w.At, WorldArt.Stand / 2f, eye), reach = best ? Fine : Fine / 2;
            bool close = on && d < reach, sent = false;
            if (on && d < reach * 1.5f)      // 早一點開始做，走到的時候剛好換上
            {
                w.Used = now;
                if (w.Near == null && w.Work == null && grown.Count(g => g.Work != null) < 2) { WorldArt.Grove g = w.Grove; w.Work = Task.Run(() => g.Near()); grown.Add(w); }
            }
            if (w.Work != null && w.Work.IsCompleted && !up)
            {
                sent = true;
                w.Mesh = Kit.Still(w.Work.GetAwaiter().GetResult());
                w.Work = null;
                w.Near = Kit.Show(root.transform, "Trees", w.Mesh, lit, true);
            }
            Set(w.Near, close);
            Set(w.Far, on && !(close && w.Near != null));
            return sent;
        }

        /// <summary>近看的樹留太多了，丟掉最久沒走近的。</summary>
        private void Thin()
        {
            if (grown.Count <= Stands) return;
            Wood old = grown.Where(w => w.Work == null).OrderBy(w => w.Used).FirstOrDefault();
            if (old == null) return;
            Cut(old);
        }

        private void Cut(Wood w)
        {
            if (w.Near != null) { Object.Destroy(w.Near); Object.Destroy(w.Mesh); }
            w.Near = null; w.Mesh = null; w.Work = null;
            grown.Remove(w);
        }

        private void Drop(Patch p)
        {
            foreach (Wood w in p.Woods) { Cut(w); Object.Destroy(w.Far); }
            p.Woods.Clear();
            p.Rest = null;
            Object.Destroy(p.SoilNear);
            foreach (Object o in p.Owned) Object.Destroy(o);
            p.Owned.Clear();
            p.SoilNear = null;
            p.Soil.SetActive(true);
            Set(p.Canopy, true);
        }

        /// <summary>鏡頭附近的草。</summary>
        private void Mow(Vector3 eye, float now, bool up)
        {
            const float size = WorldArt.Lawn;
            if (best && eye.y < 130)
            {
                int i0 = Mathf.FloorToInt(eye.x / size), j0 = Mathf.FloorToInt(-eye.z / size), r = Mathf.CeilToInt(Blades / size), busy = lawns.Values.Count(l => l.Work != null);
                for (int k = 0; k <= r && busy < 3; k++)
                    for (int i = i0 - k; i <= i0 + k && busy < 3; i++)
                        for (int j = j0 - k; j <= j0 + k && busy < 3; j++)
                        {
                            if (Mathf.Max(Mathf.Abs(i - i0), Mathf.Abs(j - j0)) != k || lawns.ContainsKey((i, j))) continue;
                            var l = new Lawn { At = new Vector2((i + .5f) * size, -(j + .5f) * size), Used = now };
                            if (Away(l.At, size / 2, eye) > Blades) continue;
                            int a = i, b = j;
                            WorldArt w = art;
                            l.Work = Task.Run(() => w.Meadow(a, b));
                            lawns[(i, j)] = l;
                            busy++;
                        }
            }
            foreach (Lawn l in lawns.Values)
            {
                if (l.Work != null && l.Work.IsCompleted && !up)
                {
                    up = true;
                    Block b = l.Work.GetAwaiter().GetResult();
                    l.Work = null;
                    if (b != null) l.Box = Kit.Show(root.transform, "Lawn", l.Mesh = Kit.Still(b), grass);
                }
                bool near = best && Away(l.At, size / 2, eye) < Blades;
                if (near) l.Used = now;
                Set(l.Box, near);
            }
            if (lawns.Count <= Lawns) return;
            var old = lawns.Where(p => p.Value.Work == null).OrderBy(p => p.Value.Used).First();
            if (old.Value.Box != null) { Object.Destroy(old.Value.Box); Object.Destroy(old.Value.Mesh); }
            lawns.Remove(old.Key);
        }

        /// <summary>拉得越高看得越遠，霧也跟著退開。</summary>
        public static void Haze(float distance) => Shader.SetGlobalVector("_ZgFogRange", new Vector4(distance * 1.6f + 350, distance * 4 + 1800));
    }
}
