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
        /// <summary>軍旗上的字，順序和 glyphs.bytes 相同（tools/build_text.py）。</summary>
        public const string Glyphs = "秦楚齊燕趙魏韓白項田樂李吳暴龐商景孔裨周宋衛魯中義越蜀巴";
        /// <summary>馬陵白樹上的字，順序和 sign.bytes 相同。</summary>
        public const string Sign = "龐涓死于此樹之下";
        private const int GlyphSize = 128, SignSize = 96;

        private static byte[] sign;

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

        /// <summary>把 Sign 的第幾個字畫到像素陣列上；cx、cy 是字中心（y 由下往上），em 是字級。</summary>
        public static void DrawSign(Color32[] px, int w, int h, int at, float cx, float cy, float em, Color32 ink)
        {
            if (sign == null) sign = Resources.Load<TextAsset>("Art/sign").bytes;
            float scale = SignSize / em;      // 圖裡的字級就是整格
            int x0 = Mathf.Max(0, (int)(cx - em / 2)), x1 = Mathf.Min(w, Mathf.CeilToInt(cx + em / 2)), y0 = Mathf.Max(0, (int)(cy - em / 2)), y1 = Mathf.Min(h, Mathf.CeilToInt(cy + em / 2));
            for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++)
                {
                    float u = (x + .5f - cx) * scale + SignSize / 2f - .5f, v = (cy - y - .5f) * scale + SignSize / 2f - .5f;
                    int i = (int)u, j = (int)v;
                    if (i < 0 || j < 0 || i >= SignSize - 1 || j >= SignSize - 1) continue;
                    int o = at * SignSize * SignSize + j * SignSize + i;
                    float a = Mathf.Lerp(Mathf.Lerp(sign[o], sign[o + 1], u - i), Mathf.Lerp(sign[o + SignSize], sign[o + SignSize + 1], u - i), v - j) / 255f;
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

        public static Mesh Still(MeshData m) => Still(new Block(m));
        public static Mesh Still(Block b) => Build(b.V, StillLayout, new Vector3(b.Low.X, b.Low.Y, b.Low.Z), new Vector3(b.High.X, b.High.Y, b.High.Z));
        /// <summary>範圍不用算：士兵一批一批畫，範圍另外給。</summary>
        public static Mesh Moving(JointVtx[] v) => Build(v, MovingLayout, Vector3.zero, Vector3.zero);

        // 每個模型的頂點編號都是 0、1、2……，共用一份就好
        private static ushort[] small = new ushort[0];
        private static uint[] large = new uint[0];
        private const MeshUpdateFlags Trust = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers;

        private static Mesh Build<T>(T[] v, VertexAttributeDescriptor[] layout, Vector3 low, Vector3 high) where T : struct
        {
            int n = v.Length;
            var mesh = new Mesh();
            mesh.SetVertexBufferParams(n, layout);
            mesh.SetVertexBufferData(v, 0, 0, n, 0, Trust);
            if (n <= 65535)
            {
                if (small.Length == 0) { small = new ushort[65535]; for (int i = 0; i < small.Length; i++) small[i] = (ushort)i; }
                mesh.SetIndexBufferParams(n, IndexFormat.UInt16);
                mesh.SetIndexBufferData(small, 0, 0, n, Trust);
            }
            else
            {
                if (large.Length < n) { large = new uint[Mathf.Max(n, 400000)]; for (int i = 0; i < large.Length; i++) large[i] = (uint)i; }
                mesh.SetIndexBufferParams(n, IndexFormat.UInt32);
                mesh.SetIndexBufferData(large, 0, 0, n, Trust);
            }
            var box = new Bounds((low + high) / 2, high - low);
            mesh.subMeshCount = 1;
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, n) { bounds = box, vertexCount = n }, Trust);
            mesh.bounds = box;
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
