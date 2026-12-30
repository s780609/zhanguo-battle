using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;
using Zhanguo.Art;

namespace Zhanguo.Game
{
    /// <summary>從 Resources 載入的材質、字型和圖。材質由 Assets/Editor/ProjectSetup.cs 產生。</summary>
    internal static class Kit
    {
        /// <summary>旗上和白樹上的字，順序和 glyphs.bytes 相同（tools/build_font.py）。</summary>
        public const string Glyphs = "秦楚齊燕趙魏韓白項田樂李吳暴龐涓死于此樹之下";
        public const int GlyphSize = 96;

        private static byte[] glyphs;

        public static Material Load(string name)
        {
            var m = Resources.Load<Material>("Generated/" + name);
            if (m == null) Debug.LogError($"找不到材質 {name}：請在選單執行「戰國會戰/準備專案」");
            return m;
        }

        public static Font Font(string name) => Resources.Load<Font>("Fonts/" + name);

        public static PanelSettings Panel() => Resources.Load<PanelSettings>("Generated/Panel");

        public static Color Hex(int rgb, float a = 1) => new Color((rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f, a);

        public static Color Of(Rgb c) => new Color((float)c.R, (float)c.G, (float)c.B);

        /// <summary>把一個字畫到像素陣列上；cx、cy 是字中心（y 由下往上），em 是字級。</summary>
        public static void DrawGlyph(Color32[] px, int w, int h, char ch, float cx, float cy, float em, Color32 ink)
        {
            if (glyphs == null) glyphs = Resources.Load<TextAsset>("Art/glyphs").bytes;
            int at = Glyphs.IndexOf(ch);
            if (at < 0) return;
            float scale = GlyphSize / em;      // 圖裡的字級就是整格
            int x0 = Mathf.Max(0, (int)(cx - em / 2)), x1 = Mathf.Min(w, Mathf.CeilToInt(cx + em / 2)), y0 = Mathf.Max(0, (int)(cy - em / 2)), y1 = Mathf.Min(h, Mathf.CeilToInt(cy + em / 2));
            for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++)
                {
                    float u = (x + .5f - cx) * scale + GlyphSize / 2f - .5f, v = (cy - y - .5f) * scale + GlyphSize / 2f - .5f;
                    int i = (int)u, j = (int)v;
                    if (i < 0 || j < 0 || i >= GlyphSize - 1 || j >= GlyphSize - 1) continue;
                    int o = at * GlyphSize * GlyphSize + j * GlyphSize + i;
                    float a = Mathf.Lerp(Mathf.Lerp(glyphs[o], glyphs[o + 1], u - i), Mathf.Lerp(glyphs[o + GlyphSize], glyphs[o + GlyphSize + 1], u - i), v - j) / 255f;
                    px[y * w + x] = Color32.Lerp(px[y * w + x], ink, a);
                }
        }

        public static Texture2D Paint(int w, int h, Color32[] px)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            t.SetPixels32(px);
            t.Apply(true, true);
            return t;
        }

        private static readonly VertexAttributeDescriptor[] StillLayout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position), new VertexAttributeDescriptor(VertexAttribute.Normal),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
        };

        private static readonly VertexAttributeDescriptor[] MovingLayout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position), new VertexAttributeDescriptor(VertexAttribute.Normal),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4),
        };

        public static Mesh Still(MeshData m) => Build(Packing.Still(m), StillLayout);
        public static Mesh Still(List<Vtx> v) => Build(v.ToArray(), StillLayout);
        public static Mesh Moving(MeshData m) => Build(Packing.Moving(m), MovingLayout);

        private static Mesh Build<T>(T[] v, VertexAttributeDescriptor[] layout) where T : struct
        {
            var mesh = new Mesh { indexFormat = v.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertexBufferParams(v.Length, layout);
            mesh.SetVertexBufferData(v, 0, 0, v.Length);
            var ix = new int[v.Length];
            for (int i = 0; i < ix.Length; i++) ix[i] = i;
            mesh.SetTriangles(ix, 0);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }

        public static GameObject Show(Transform parent, string name, Mesh mesh, Material material, bool shadow = false)
        {
            var o = new GameObject(name);
            o.transform.SetParent(parent, false);
            o.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = o.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.receiveShadows = true;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return o;
        }
    }
}
