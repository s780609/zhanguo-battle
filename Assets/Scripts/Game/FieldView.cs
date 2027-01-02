using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using Zhanguo.Art;
using Zhanguo.Core;
using Object = UnityEngine.Object;

namespace Zhanguo.Game
{
    /// <summary>
    /// 戰場景物和光線。換地圖時整組重建：Want 在背景開始算，Ready 每幀上傳一點，全部好了才由 Show 換上，中間照樣畫舊的地圖。
    /// </summary>
    internal sealed class FieldView
    {
        private const int Chunk = FieldPack.Size;

        public Map Map { get; private set; }
        public Look Look { get; private set; }

        private readonly Transform root;
        private readonly Light sun;
        private readonly Material lit = Kit.Load("Lit"), ground = Kit.Load("Ground"), grass = Kit.Load("Grass"), sky = Kit.Load("Sky"), far = Kit.Load("Far"), floor = Kit.Load("Floor"), line = Kit.Load("Line"), ruts = Kit.Load("Ruts"), water = Kit.Load("Water"), ink = Kit.Load("Ink");
        private const float Fine = 95, Blades = 170;      // 樹石多近換成精細的、草多遠就不畫

        private sealed class Patch { public Vector2 At; public GameObject Near, Far; public bool Grass, Lush; }
        private sealed class Lot { public Vector3 At; public readonly GameObject[] Levels = new GameObject[3]; public int On = 2; }

        /// <summary>一張地圖在場景裡的東西。</summary>
        private sealed class Stage
        {
            public Map Map;
            public Look Look;
            public Task<FieldPack> Work;
            public GameObject Root;
            public Transform Dome, Clouds;
            public Queue<Action> Todo;
            public int All;
            public CarpetView Carpet;
            public readonly List<Patch> Patches = new List<Patch>();
            public readonly List<Lot> City = new List<Lot>();
            public readonly List<Object> Owned = new List<Object>();

            public Mesh Own(Mesh m) { Owned.Add(m); return m; }

            public void Drop()
            {
                Carpet?.Drop();
                if (Root != null) Object.Destroy(Root);
                foreach (Object o in Owned) Object.Destroy(o);
            }
        }

        private Stage shown, next;
        private bool best = true;
        private Vector3 fire;

        public FieldView(Transform parent)
        {
            root = parent;
            sun = new GameObject("Sun").AddComponent<Light>();
            sun.transform.SetParent(parent, false);
            sun.type = LightType.Directional;
            sun.shadowStrength = 1;
            sun.shadowBias = .04f;
            sun.shadowNormalBias = .3f;
        }

        /// <summary>接下來要用這張地圖。</summary>
        public void Want(Map map)
        {
            if (next?.Map == map) return;
            next?.Drop();
            next = null;
            if (Map == map) return;
            int threads = Mathf.Max(1, SystemInfo.processorCount - 2);
            // 零件的檔只能在主執行緒讀
            Dictionary<string, byte[]> files = (map.Fort == null ? FieldKit.Files : FieldKit.Files.Concat(FortArt.Files(map.Fort))).ToDictionary(n => n, Kit.Bytes);
            next = new Stage { Map = map, Work = Task.Run(() => new FieldPack(map, threads, n => files[n])) };
        }

        /// <summary>準備好多少，0 到 1。算圖佔前三成，算不出中途進度；其餘是上傳。</summary>
        public double Share => next == null ? 1 : next.Todo == null ? 0 : .3 + .7 * (1 - next.Todo.Count / (double)Math.Max(1, next.All));

        /// <summary>可以換上了嗎。還沒好就上傳到 late() 為止，下一幀再來。</summary>
        public bool Ready(Func<bool> late)
        {
            if (next == null) return true;
            if (next.Todo == null)
            {
                if (!next.Work.IsCompleted) return false;
                Unpack(next, next.Work.GetAwaiter().GetResult());
                next.Work = null;
                next.All = next.Todo.Count;
            }
            while (next.Todo.Count > 0)
            {
                if (late()) return false;
                next.Todo.Dequeue()();
            }
            return true;
        }

        /// <summary>換上準備好的地圖。</summary>
        public void Show(bool high)
        {
            if (next != null)
            {
                shown?.Drop();
                shown = next;
                next = null;
                Map = shown.Map;
                Look = shown.Look;
                shown.Root.SetActive(true);
                Light(Look, Map.Id == "maling");
            }
            SetQuality(high);
        }

        /// <summary>換成一張天下時先收起來；回來時光線也要換回來。</summary>
        public void Visible(bool on)
        {
            if (shown == null) return;
            shown.Root.SetActive(on);
            if (on) Light(Look, Map.Id == "maling");
        }

        /// <summary>把要上傳的東西排成一件一件的小工作。</summary>
        private void Unpack(Stage s, FieldPack p)
        {
            s.Look = p.Art.Look;
            s.Root = new GameObject("Field " + s.Map.Id);
            s.Root.SetActive(false);
            Transform t = s.Root.transform;
            t.SetParent(root, false);
            s.Todo = new Queue<Action>();
            s.Carpet = new CarpetView(t, p.Art);
            void Put(string name, Block b, Material m, bool shadow = false, Action<Transform> done = null) => s.Todo.Enqueue(() =>
            {
                GameObject o = Kit.Show(t, name, s.Own(Kit.Still(b)), m, shadow);
                done?.Invoke(o.transform);
            });
            foreach (Block b in p.Land) Put("Land", b, ground);
            Put("Border", p.Border, line);
            Put("Ruts", p.Ruts, ruts);
            Put("Props", p.Props, lit, true);
            Put("Landmarks", p.Marks, lit, true);
            Put("Clouds", p.Clouds, far, false, o => s.Clouds = o);
            Put("Hills", p.Hills, far);
            if (p.Water != null) Put("Water", p.Water, water);
            Put("Sky", p.Sky, sky, false, o => s.Dome = o);
            // 地圖外一路鋪到霧裡，遠山才不會懸空
            var plane = new MeshData();
            var c = new Rgb(s.Look.Floor);
            plane.Tri(new V3(-1400, -4, -1400), new V3(-1400, -4, 1400), new V3(1400, -4, -1400), c, c, c);
            plane.Tri(new V3(1400, -4, -1400), new V3(-1400, -4, 1400), new V3(1400, -4, 1400), c, c, c);
            Put("Floor", new Block(plane), floor);
            foreach (FieldPack.Chunk k in p.Chunks)
            {
                Material m = k.Kind >= 2 ? grass : lit;
                var patch = new Patch { At = new Vector2((k.X + .5f) * Chunk, -(k.Z + .5f) * Chunk), Grass = k.Kind >= 2, Lush = k.Kind == 3 };
                Put("Plants", k.Near, m, k.Kind == 0, o => { patch.Near = o.gameObject; s.Patches.Add(patch); });
                if (k.Far != null) Put("Plants far", k.Far, m, true, o => patch.Far = o.gameObject);
            }
            foreach (FortArt.Lot l in p.City)
            {
                var lot = new Lot { At = new Vector3((float)l.X, 0, -(float)l.Z) };
                s.City.Add(lot);
                for (int k = 0; k < 3; k++) { int level = k; Put("City " + k, l.Levels[k], lit, true, o => { lot.Levels[level] = o.gameObject; o.gameObject.SetActive(level == lot.On); }); }
            }
            if (s.Map.Id == "maling") s.Todo.Enqueue(() => Sign(s));
        }

        /// <summary>白樹上的字：龐涓死于此樹之下。墨直接貼在樹幹的面上，南北兩面都有。</summary>
        private void Sign(Stage stage)
        {
            var m = new Material(ink) { mainTexture = Scroll.Art() };
            stage.Owned.Add(m);
            V3 at = FieldArt.WhiteTree(stage.Map);
            foreach (bool south in new[] { true, false })
                Kit.Show(stage.Root.transform, "Sign", stage.Own(Writing(south)), m).transform.localPosition = new Vector3((float)at.X, (float)at.Y, -(float)at.Z);
        }

        /// <summary>照著樹幹的稜角彎的一塊，從正前方看過去字不變形。</summary>
        private static Mesh Writing(bool south)
        {
            const int nx = 16, ny = 12;
            Rect uv = Scroll.Uv(ScrollSheet.Tree);
            var p = new List<Vector3>();
            var t = new List<Vector2>();
            var tri = new List<int>();
            for (int j = 0; j <= ny; j++)
                for (int i = 0; i <= nx; i++)
                {
                    double u = i / (double)nx, v = j / (double)ny, x = (u - .5) * Scenery.WritingWide, y = Scenery.WritingFoot + v * Scenery.WritingHigh, z = Scenery.Bole(x, y, south);
                    p.Add(south ? new Vector3((float)x, (float)y, -(float)z) : new Vector3(-(float)x, (float)y, (float)z));
                    t.Add(new Vector2(uv.x + (float)u * uv.width, uv.y + (float)v * uv.height));
                    if (i == nx || j == ny) continue;
                    int a = j * (nx + 1) + i, b = a + nx + 1;
                    tri.AddRange(new[] { a, b, b + 1, a, b + 1, a + 1 });
                }
            var m = new Mesh();
            m.SetVertices(p);
            m.SetUVs(0, t);
            m.SetTriangles(tri, 0);
            m.RecalculateBounds();
            return m;
        }

        public void Light(Look look, bool dusk)
        {
            V3 d = look.SunAt.Normalized;
            var dir = new Vector3((float)d.X, (float)d.Y, -(float)d.Z);
            sun.transform.rotation = Quaternion.LookRotation(-dir, Vector3.up);
            Color sunColor = Kit.Hex(look.Sun) * (float)look.SunPower, up = Kit.Hex(look.HemiSky) * (float)look.HemiPower;
            Shader.SetGlobalVector("_ZgSun", dir);
            Shader.SetGlobalVector("_ZgSunColor", sunColor);
            Shader.SetGlobalVector("_ZgSky", up);
            Shader.SetGlobalVector("_ZgGround", Kit.Hex(look.HemiGround) * (float)look.HemiPower);
            Shader.SetGlobalVector("_ZgFog", Kit.Hex(look.Sky));
            Shader.SetGlobalVector("_ZgFogRange", dusk ? new Vector4(130, 400) : new Vector4(230, 700));
            Shader.SetGlobalVector("_ZgFireColor", Kit.Hex(0xff8a35));
            SetFire(0);
        }

        /// <summary>白樹下的火把，0 是沒點。</summary>
        public void SetFire(float power)
        {
            V3 at = Map == null || Map.Id != "maling" ? default : FieldArt.WhiteTree(Map);
            fire = new Vector3((float)at.X - 1.4f, (float)at.Y, -(float)at.Z);
            Shader.SetGlobalVector("_ZgFire", new Vector4(fire.x, fire.y + 3, fire.z + 1.5f, power));
        }

        /// <summary>火苗的位置。</summary>
        public Vector3 Flame => fire + new Vector3(0, 1.6f, 1);

        /// <summary>高：即時陰影、草全長；低：沒有陰影、草剩四分之一、地面沒有細紋。</summary>
        public void SetQuality(bool high)
        {
            sun.shadows = high ? LightShadows.Soft : LightShadows.None;
            best = high;
            Shader.SetGlobalFloat("_ZgRich", high ? 1 : 0);
        }

        public void Follow(Vector3 eye, float distance)
        {
            shown.Dome.position = eye;
            shown.Carpet.Follow(eye, best);
            shown.Clouds.rotation = Quaternion.Euler(0, Time.time * .12f, 0);
            QualitySettings.shadowDistance = Mathf.Clamp(distance * 2.2f, 60, 260);      // 只罩住鏡頭附近，拉近時影子才夠細
            foreach (Patch p in shown.Patches)
            {
                var to = new Vector2(Mathf.Max(0, Mathf.Abs(eye.x - p.At.x) - Chunk / 2f), Mathf.Max(0, Mathf.Abs(eye.z - p.At.y) - Chunk / 2f));
                float d = new Vector3(to.x, eye.y * .8f, to.y).magnitude;
                bool near = p.Grass ? d < Blades && (best || !p.Lush) : p.Far == null || d < (best ? Fine : Fine / 2);
                if (p.Near.activeSelf != near) p.Near.SetActive(near);
                if (p.Far != null && p.Far.activeSelf == near) p.Far.SetActive(!near);
            }
            foreach (Lot l in shown.City)
            {
                float d = Mathf.Max(0, (eye - l.At).magnitude - 24) * (best ? 1 : 2);
                int want = d < FortView.Fine ? 0 : d < FortView.Plain ? 1 : 2;
                if (want == l.On) continue;
                l.Levels[l.On].SetActive(false);
                l.Levels[want].SetActive(true);
                l.On = want;
            }
        }
    }
}
