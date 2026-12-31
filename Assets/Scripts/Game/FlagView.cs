using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Zhanguo.Art;
using Zhanguo.Core;

namespace Zhanguo.Game
{
    /// <summary>軍旗：旗杆在旗手手上（Standard），旗面隨風飄。風向大家一樣，扛旗的人走動時旗子會往後拖。</summary>
    internal sealed class FlagView
    {
        private const float Wide = 1.35f, High = 1.95f, Tail = .5f;      // 旗面寬、高，旗尾再多出的長度（公尺）
        private const int Across = 12, Down = 9;

        private static readonly Dictionary<(string, char), Material> Cloths = new Dictionary<(string, char), Material>();
        private static readonly int Wind = Shader.PropertyToID("_Flutter");
        private static Mesh cloth;
        private static readonly Dictionary<(string, int), Mesh> Poles = new Dictionary<(string, int), Mesh>();

        private sealed class Flag
        {
            public Standard S;
            public Transform Pole, Cloth;
            public MeshRenderer Face;
            public readonly MaterialPropertyBlock Props = new MaterialPropertyBlock();
            public Vector3 Last;
            public Vector2 Air;
            public float Size, Phase;
        }

        private readonly Transform root;
        private readonly Material wood = Kit.Load("Lit"), fabric = Kit.Load("Cloth");
        private readonly List<Flag> flags = new List<Flag>();

        public IEnumerable<Standard> Standards { get { foreach (Flag f in flags) yield return f.S; } }

        public FlagView(Transform parent)
        {
            root = new GameObject("Flags").transform;
            root.SetParent(parent, false);
            if (cloth == null) cloth = Weave();
        }

        /// <summary>旗面的格子。uv.x 從旗杆往外，1 以後是三條旗尾；頂點位置由著色器算，這裡只放大概的樣子。</summary>
        private static Mesh Weave()
        {
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            void Sheet(int nx, int ny, System.Func<float, float, Vector2> at)
            {
                int from = v.Count;
                for (int j = 0; j <= ny; j++)
                    for (int i = 0; i <= nx; i++)
                    {
                        Vector2 q = at(i / (float)nx, j / (float)ny);
                        uv.Add(q);
                        v.Add(new Vector3(q.x * Wide, (q.y - 1) * High, 0));
                    }
                for (int j = 0; j < ny; j++)
                    for (int i = 0; i < nx; i++)
                    {
                        int a = from + j * (nx + 1) + i, b = a + nx + 1;
                        t.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                    }
            }
            Sheet(Across, Down, (x, y) => new Vector2(x, y));
            for (int k = 0; k < 3; k++)
            {
                int n = k;
                Sheet(5, 1, (x, y) => new Vector2(1 + x * Tail / Wide, Mathf.Lerp(n / 3f, (n + 1) / 3f, .5f + (y - .5f) * (1 - x * .96f))));
            }
            var m = new Mesh { name = "Flag" };
            m.SetVertices(v);
            m.SetUVs(0, uv);
            m.SetNormals(v.ConvertAll(_ => Vector3.back));
            m.SetTriangles(t, 0);
            m.bounds = new Bounds(new Vector3(0, -High / 2, 0), Vector3.one * 5);      // 飄到哪邊都算在內
            return m;
        }

        /// <summary>旗杆：木杆、掛旗的橫木、銅矛頭和底下的纓。</summary>
        private static Mesh Pole(string state, float length)
        {
            var key = (state, Mathf.RoundToInt(length * 100));
            if (Poles.TryGetValue(key, out Mesh m)) return m;
            int trim = Palette.Of[state].Trim;
            return Poles[key] = Kit.Still(MeshData.Merge(new[]
            {
                Piece.Cyl(.026, .032, length, 0, length / 2, 0, 0x5a3620, 0, 7),
                Piece.Cyl(.036, .036, .05, 0, length - .12, 0, 0xb08a3e, 0, 7),
                Piece.Cyl(.036, .036, .05, 0, length - .12 - High, 0, 0xb08a3e, 0, 7),
                Piece.Cyl(.045, .1, .2, 0, length - .02, 0, trim, 0, 8),
                Piece.Cyl(.05, .034, .1, 0, length + .13, 0, 0xc9a24e, 0, 6),
                Piece.Cyl(.004, .05, .26, 0, length + .31, 0, 0xddb65a, 0, 4),
            }));
        }

        public void Muster(Battle w)
        {
            foreach (Flag f in flags) { Object.Destroy(f.Pole.gameObject); Object.Destroy(f.Cloth.gameObject); }
            flags.Clear();
            foreach (Unit u in w.Units)
            {
                var s = new Standard(u);
                var f = new Flag { S = s, Size = u.General != null ? 1.28f : 1, Phase = flags.Count * 1.7f % 6.28f };
                f.Pole = Kit.Show(root, "Pole", Pole(u.State, (float)s.Length), wood, true).transform;
                GameObject c = Kit.Show(root, "Cloth", cloth, Cloth(u.State, (u.General ?? w.Sc.Names[u.Side])[0]), true);
                f.Cloth = c.transform;
                f.Face = c.GetComponent<MeshRenderer>();
                f.Face.shadowCastingMode = ShadowCastingMode.TwoSided;
                flags.Add(f);
            }
        }

        private Material Cloth(string state, char ch)
        {
            if (Cloths.TryGetValue((state, ch), out Material m)) return m;
            const int w = 256, h = 384;
            Palette p = Palette.Of[state];
            var px = new Color32[w * h];
            Color ground = Kit.Hex(p.Cloth), trim = Kit.Hex(p.Trim), dark = Kit.Hex(p.Dark);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int e = Mathf.Min(Mathf.Min(x, w - 1 - x), Mathf.Min(y, h - 1 - y));
                    Color c = e >= 10 && e < 26 ? trim : e >= 31 && e < 35 ? Color.Lerp(ground, trim, .7f) : ground;
                    // 染布的深淺不勻、經緯線、下緣沾的灰
                    float n = Mathf.PerlinNoise(x * .022f + 3, y * .022f) * .6f + Mathf.PerlinNoise(x * .09f, y * .09f + 7) * .4f;
                    c = Color.Lerp(c, dark, Mathf.Clamp01((n - .45f) * .7f + Mathf.Max(0, .16f - y / (float)h) * 1.4f));
                    c *= 1 - ((x & 3) == 0 ? .05f : 0) - ((y & 3) == 0 ? .05f : 0);
                    c.a = 1;
                    px[y * w + x] = c;
                }
            Kit.DrawGlyph(px, w, h, ch, w / 2, h - 192, 168, state == "han" ? Kit.Hex(0x2a1c14) : Kit.Hex(0xfff6e0));
            m = new Material(fabric) { mainTexture = Kit.Paint(w, h, px) };
            m.SetColor("_Glow", Kit.Hex(0x2a1e1a));
            m.SetVector("_Size", new Vector4(Wide, High, 0, 0));
            return Cloths[(state, ch)] = m;
        }

        /// <summary>要在士兵更新之後呼叫，旗杆才會剛好在手上。</summary>
        public void Draw(System.Func<Man, Figure> figure, Map map, float dt, float time)
        {
            // 風大致從西往東吹，慢慢偏、一陣一陣的
            float way = Mathf.Sin(time * .11f) * .35f + Mathf.Sin(time * .37f) * .15f, gust = 3.4f + Mathf.Sin(time * .7f) * .8f + Mathf.Sin(time * 1.9f) * .4f;
            var wind = new Vector2(Mathf.Cos(way), Mathf.Sin(way)) * gust;
            foreach (Flag f in flags)
            {
                Standard s = f.S;
                s.Ground = map.Height(s.Foot.X, -s.Foot.Z);
                s.Update(figure, dt, time);
                bool on = s.Bearer != null;
                if (f.Pole.gameObject.activeSelf != on) { f.Pole.gameObject.SetActive(on); f.Cloth.gameObject.SetActive(on); }
                if (!on) continue;
                var foot = new Vector3((float)s.Foot.X, (float)s.Foot.Y, (float)s.Foot.Z);
                Vector3 up = new Vector3((float)s.Top.X, (float)s.Top.Y, (float)s.Top.Z) - foot;
                float k = up.magnitude / (float)s.Length;
                up.Normalize();
                Quaternion lean = Quaternion.FromToRotation(Vector3.up, up);
                f.Pole.SetPositionAndRotation(foot, lean);
                f.Pole.localScale = Vector3.one * k;
                Vector3 v = dt > 1e-4f && f.Last != Vector3.zero ? (foot - f.Last) / dt : Vector3.zero;
                f.Last = foot;
                if (v.magnitude > 15) v = Vector3.zero;
                f.Air = Vector2.Lerp(f.Air, wind - new Vector2(v.x, v.z), Mathf.Min(1, dt * 2.2f));
                float blow = Mathf.Clamp01(f.Air.magnitude / 6) * (1 - (float)s.Fallen);
                f.Cloth.SetPositionAndRotation(foot + up * ((float)s.Length - .12f) * k, lean * Quaternion.Euler(0, -Mathf.Atan2(f.Air.y, f.Air.x) * Mathf.Rad2Deg, 0));
                f.Cloth.localScale = Vector3.one * (k * f.Size);
                f.Props.SetVector(Wind, new Vector4(blow, f.Phase, 1, (float)s.Torn));
                f.Face.SetPropertyBlock(f.Props);
            }
        }
    }
}
