using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Zhanguo.Art;
using Zhanguo.Core;

namespace Zhanguo.Game
{
    /// <summary>每隊一面大旗，立在前排中央，一直轉向鏡頭。</summary>
    internal sealed class FlagView
    {
        private static readonly Dictionary<(string, char), Material> Cloths = new Dictionary<(string, char), Material>();
        private static Mesh pole, cloth;

        private readonly Transform root;
        private readonly Material wood = Kit.Load("Lit"), fabric = Kit.Load("Cloth");
        private readonly List<(Unit U, Transform T)> flags = new List<(Unit, Transform)>();

        public FlagView(Transform parent)
        {
            root = new GameObject("Flags").transform;
            root.SetParent(parent, false);
            if (pole != null) return;
            pole = Kit.Still(MeshData.Merge(new[] { Piece.Cyl(.06, .06, 6.4, 0, 3.2, 0, 0x3a241c, 0, 5) }));
            cloth = FieldView.Board(1.7f, 2.5f);
        }

        public void Muster(Battle w)
        {
            foreach ((_, Transform t) in flags) Object.Destroy(t.gameObject);
            flags.Clear();
            foreach (Unit u in w.Units)
            {
                Transform f = new GameObject(u.Name).transform;
                f.SetParent(root, false);
                Kit.Show(f, "Pole", pole, wood, true);
                GameObject c = Kit.Show(f, "Cloth", cloth, Cloth(u.State, (u.General ?? w.Sc.Names[u.Side])[0]), true);
                c.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.TwoSided;
                float s = u.General != null ? 1.35f : 1;
                c.transform.localScale = Vector3.one * s;
                c.transform.localPosition = new Vector3(.9f * s, 5.3f, 0);
                flags.Add((u, f));
            }
        }

        private Material Cloth(string state, char ch)
        {
            if (Cloths.TryGetValue((state, ch), out Material m)) return m;
            const int w = 128, h = 192;
            Palette p = Palette.Of[state];
            var px = new Color32[w * h];
            Color32 ground = Kit.Hex(p.Cloth), trim = Kit.Hex(p.Trim);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int e = Mathf.Min(Mathf.Min(x, w - 1 - x), Mathf.Min(y, h - 1 - y));
                    px[y * w + x] = e >= 4 && e < 13 ? trim : ground;
                }
            Kit.DrawGlyph(px, w, h, ch, 64, h - 97, 88, state == "han" ? Kit.Hex(0x2a1c14) : Kit.Hex(0xfff6e0));
            m = new Material(fabric) { mainTexture = Kit.Paint(w, h, px) };
            m.SetColor("_Glow", Kit.Hex(0x3a2a24));
            return Cloths[(state, ch)] = m;
        }

        public void Draw(float yaw, float al, float time)
        {
            foreach ((Unit u, Transform t) in flags)
            {
                bool on = u.Live;
                if (t.gameObject.activeSelf != on) t.gameObject.SetActive(on);
                if (!on) continue;
                Man m = u.Men[Mathf.Min(u.Men.Count - 1, u.Files / 2)];
                t.localPosition = new Vector3((float)(m.Px + (m.X - m.Px) * al), (float)m.H, -(float)(m.Pz + (m.Z - m.Pz) * al));
                t.localRotation = Quaternion.Euler(0, -(yaw + Mathf.Sin(time * 1.7f + (float)u.Cx) * .22f) * Mathf.Rad2Deg, 0);
            }
        }
    }
}
