using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Zhanguo.Art;
using Zhanguo.Core;

namespace Zhanguo.Game
{
    /// <summary>戰場景物和光線。換地圖時整組重建。</summary>
    internal sealed class FieldView
    {
        private const int Chunk = 70;      // 樹石草木每七十公尺合成一塊，鏡頭外的整塊不畫

        public Map Map { get; private set; }
        public Look Look { get; private set; }
        /// <summary>箭插在地上時的顏色已經算進光線。</summary>
        public Color32 StuckColor { get; private set; }

        private readonly Transform root;
        private readonly Light sun;
        private readonly Material lit = Kit.Load("Lit"), ground = Kit.Load("Ground"), grass = Kit.Load("Grass"), sky = Kit.Load("Sky"), far = Kit.Load("Far"), floor = Kit.Load("Floor"), line = Kit.Load("Line"), ruts = Kit.Load("Ruts"), water = Kit.Load("Water"), cloth = Kit.Load("Cloth");
        private const float Fine = 95, Blades = 170;      // 樹石多近換成精細的、草多遠就不畫

        private sealed class Patch { public Vector2 At; public GameObject Near, Far; public bool Grass, Lush; }

        private readonly List<Patch> patches = new List<Patch>();
        private bool best = true;
        private readonly List<Object> owned = new List<Object>();
        private GameObject field;
        private Transform dome, clouds;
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

        public void Show(Map map, bool high)
        {
            if (Map == map) return;
            Map = map;
            Clear();
            var art = new FieldArt(map);
            Look = art.Look;
            field = new GameObject("Field " + map.Id);
            field.transform.SetParent(root, false);
            Transform t = field.transform;
            Kit.Show(t, "Land", Own(Kit.Still(art.Land)), ground);
            Kit.Show(t, "Border", Own(Kit.Still(art.Border)), line);
            Kit.Show(t, "Ruts", Own(Kit.Still(art.Ruts)), ruts);
            Kit.Show(t, "Props", Own(Kit.Still(MeshData.Merge(art.Props))), lit, true);
            Kit.Show(t, "Landmarks", Own(Kit.Still(art.Marks)), lit, true);
            clouds = Kit.Show(t, "Clouds", Own(Kit.Still(art.Clouds)), far).transform;
            Kit.Show(t, "Hills", Own(Kit.Still(art.Hills)), far);
            if (art.Water != null) Kit.Show(t, "Water", Own(Kit.Still(art.Water)), water);
            dome = Kit.Show(t, "Sky", Own(Kit.Still(art.Sky)), sky).transform;
            // 地圖外一路鋪到霧裡，遠山才不會懸空
            var plane = new MeshData();
            var c = new Rgb(Look.Floor);
            plane.Tri(new V3(-700, -4, -700), new V3(-700, -4, 700), new V3(700, -4, -700), c, c, c);
            plane.Tri(new V3(700, -4, -700), new V3(-700, -4, 700), new V3(700, -4, 700), c, c, c);
            Kit.Show(t, "Floor", Own(Kit.Still(plane)), floor);
            Plant(t, art.Plants);
            if (map.Id == "maling") Sign(t);
            Light(map.Id == "maling");
            SetQuality(high);
        }

        private Mesh Own(Mesh m) { owned.Add(m); return m; }

        private void Clear()
        {
            if (field != null) Object.Destroy(field);
            foreach (Object o in owned) Object.Destroy(o);
            owned.Clear();
            patches.Clear();
        }

        private void Plant(Transform t, List<Planting> plants)
        {
            var chunks = new Dictionary<(int, int, int), (List<Vtx> Near, List<Vtx> Far)>();
            foreach (Planting p in plants)
                for (int i = 0; i < p.Spots.Count; i++)
                {
                    // 0 樹石、1 碎石、2 草、3 只有高畫質才有的草（四分之三）
                    int kind = p.Grass ? (p.Spots.Count > 1000 && i * 4 >= p.Spots.Count ? 3 : 2) : p.Shadow ? 0 : 1;
                    Spot s = p.Spots[i];
                    var key = (Mathf.FloorToInt((float)s.X / Chunk), Mathf.FloorToInt((float)s.Z / Chunk), kind);
                    if (!chunks.TryGetValue(key, out var v)) chunks[key] = v = (new List<Vtx>(), new List<Vtx>());
                    Packing.Plant(v.Near, p.Mesh, s);
                    if (kind == 0) Packing.Plant(v.Far, p.Far ?? p.Mesh, s);
                }
            foreach (var e in chunks)
            {
                int kind = e.Key.Item3;
                Material m = kind >= 2 ? grass : lit;
                patches.Add(new Patch
                {
                    At = new Vector2((e.Key.Item1 + .5f) * Chunk, -(e.Key.Item2 + .5f) * Chunk), Grass = kind >= 2, Lush = kind == 3,
                    Near = Kit.Show(t, "Plants", Own(Kit.Still(e.Value.Near)), m, kind == 0),
                    Far = e.Value.Far.Count == 0 ? null : Kit.Show(t, "Plants far", Own(Kit.Still(e.Value.Far)), m, true),
                });
            }
        }

        /// <summary>白樹上的字：龐涓死于此樹之下。</summary>
        private void Sign(Transform t)
        {
            const int w = 64, h = 512;
            const string text = "龐涓死于此樹之下";
            var px = new Color32[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = Kit.Hex(0xefe3c8);
            for (int i = 0; i < text.Length; i++) Kit.DrawGlyph(px, w, h, text[i], 32, h - 34 - i * 63, 50, Kit.Hex(0x2a1512));
            Texture2D tex = Kit.Paint(w, h, px);
            var m = new Material(cloth) { mainTexture = tex };
            m.SetColor("_Glow", Color.black);
            owned.Add(tex);
            owned.Add(m);
            Mesh board = Own(Board(.8f, 5.4f));
            V3 at = FieldArt.WhiteTree(Map);
            foreach (int s in new[] { 1, -1 })
            {
                GameObject o = Kit.Show(t, "Sign", board, m);
                o.transform.localPosition = new Vector3((float)at.X, (float)at.Y + 3.6f, -(float)at.Z - s * .9f);
                o.transform.localRotation = Quaternion.Euler(2.9f, s > 0 ? 0 : 180, 0);
            }
        }

        /// <summary>直立的板子，正面朝 -z（從南邊看過來字是正的）。</summary>
        public static Mesh Board(float w, float h)
        {
            var m = new Mesh
            {
                vertices = new[] { new Vector3(-w / 2, -h / 2), new Vector3(-w / 2, h / 2), new Vector3(w / 2, h / 2), new Vector3(w / 2, -h / 2) },
                uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) },
                normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back },
                triangles = new[] { 0, 1, 2, 0, 2, 3 },
            };
            m.RecalculateBounds();
            return m;
        }

        private void Light(bool dusk)
        {
            V3 d = Look.SunAt.Normalized;
            var dir = new Vector3((float)d.X, (float)d.Y, -(float)d.Z);
            sun.transform.rotation = Quaternion.LookRotation(-dir, Vector3.up);
            Color sunColor = Kit.Hex(Look.Sun) * (float)Look.SunPower, up = Kit.Hex(Look.HemiSky) * (float)Look.HemiPower;
            Shader.SetGlobalVector("_ZgSun", dir);
            Shader.SetGlobalVector("_ZgSunColor", sunColor);
            Shader.SetGlobalVector("_ZgSky", up);
            Shader.SetGlobalVector("_ZgGround", Kit.Hex(Look.HemiGround) * (float)Look.HemiPower);
            Shader.SetGlobalVector("_ZgFog", Kit.Hex(Look.Sky));
            Shader.SetGlobalVector("_ZgFogRange", dusk ? new Vector4(130, 400) : new Vector4(180, 500));
            Shader.SetGlobalVector("_ZgFireColor", Kit.Hex(0xff8a35));
            SetFire(0);
            Color stuck = Kit.Hex(0xb89b6c) * (up + sunColor * dir.y);
            stuck.a = 1;
            StuckColor = stuck;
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
            if (dome != null) dome.position = eye;
            if (clouds != null) clouds.rotation = Quaternion.Euler(0, Time.time * .12f, 0);
            QualitySettings.shadowDistance = Mathf.Clamp(distance * 2.2f, 60, 260);      // 只罩住鏡頭附近，拉近時影子才夠細
            foreach (Patch p in patches)
            {
                var to = new Vector2(Mathf.Max(0, Mathf.Abs(eye.x - p.At.x) - Chunk / 2f), Mathf.Max(0, Mathf.Abs(eye.z - p.At.y) - Chunk / 2f));
                float d = new Vector3(to.x, eye.y * .8f, to.y).magnitude;
                bool near = p.Grass ? d < Blades && (best || !p.Lush) : p.Far == null || d < (best ? Fine : Fine / 2);
                if (p.Near.activeSelf != near) p.Near.SetActive(near);
                if (p.Far != null && p.Far.activeSelf == near) p.Far.SetActive(!near);
            }
        }
    }
}
