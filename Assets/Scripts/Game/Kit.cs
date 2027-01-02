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
        /// <summary>軍旗上的字：國名、叛民、每個武將的第一個字，順序和 glyphs.bytes 相同。加了新的武將要補字、重跑 tools/build_text.py，少了發佈前會擋下來。</summary>
        public const string Glyphs = "秦楚齊燕趙魏韓白項田樂李吳暴龐商景孔裨周宋衛魯中義越蜀巴"
            + "叛公甘杜樗張司龍季太惠申許大肥鄒孫檀黔種段淳章子昭江彭州屈召劇蘇市孟西蹇百沈鬥莊國鮑晏東管栗鞠廉牛樓賈董須芒范馮嚴向羋蒙斯胡客王鄭將晉信唐侯朱新成陳靳平藺虞觸毛貂達荀騎凡郭卿淖黃庶";
        private const int GlyphSize = 128;

        public static Material Load(string name)
        {
            var m = Resources.Load<Material>("Generated/" + name);
            if (m == null) Debug.LogError($"找不到材質 {name}：請在選單執行「戰國會戰/準備專案」");
            return m;
        }

        /// <summary>Resources/Art 裡的一個檔；沒有就是 null。只能在主執行緒讀。</summary>
        public static byte[] Bytes(string name) => Resources.Load<TextAsset>("Art/" + name)?.bytes;

        public static Font Font(string name) => Resources.Load<Font>("Fonts/" + name);

        public static PanelSettings Panel() => Resources.Load<PanelSettings>("Generated/Panel");

        public static Color Hex(int rgb, float a = 1) => new Color((rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f, a);

        public static Color Of(Rgb c) => new Color((float)c.R, (float)c.G, (float)c.B);

        private const int MarkSize = 256;
        private static Texture2DArray glyphs, marks;
        private static readonly int Mark = Shader.PropertyToID("_Mark"), Ground = Shader.PropertyToID("_Cloth"), Dark = Shader.PropertyToID("_Dark"), Trim = Shader.PropertyToID("_Trim"), Ink = Shader.PropertyToID("_Ink");

        /// <summary>軍旗共用的兩疊圖：毛筆字，旗徽和雲紋。有旗子要畫之前叫一次。</summary>
        public static void Flags()
        {
            if (glyphs == null) glyphs = Stack("glyphs", GlyphSize, TextureWrapMode.Clamp);
            if (marks == null) marks = Stack("emblems", MarkSize, TextureWrapMode.Repeat);
            Shader.SetGlobalTexture("_ZgGlyphs", glyphs);
            Shader.SetGlobalTexture("_ZgMarks", marks);
        }

        private static Texture2DArray Stack(string file, int size, TextureWrapMode wrap)
        {
            byte[] b = Resources.Load<TextAsset>("Art/" + file).bytes, one = new byte[size * size];
            var t = new Texture2DArray(size, size, b.Length / one.Length, TextureFormat.R8, true, true) { name = file, wrapMode = wrap, filterMode = FilterMode.Trilinear, anisoLevel = 4, mipMapBias = -.5f };
            for (int i = 0; i < t.depth; i++)
            {
                System.Buffer.BlockCopy(b, i * one.Length, one, 0, one.Length);
                t.SetPixelData(one, 0, i);
            }
            t.Apply(true, true);
            return t;
        }

        private static bool grained;

        /// <summary>地面的草、土、岩（Art/GroundGrain.cs），一開遊戲就在背景畫，好了才交給著色器。</summary>
        public static async void Grain()
        {
            if (grained) return;
            grained = true;
            var all = new (string Name, System.Func<byte[]> Paint)[] { ("_ZgTurfTex", GroundGrain.Grass), ("_ZgSoilTex", GroundGrain.Dirt), ("_ZgRockTex", GroundGrain.Stone) };
            var plain = new Texture2D(1, 1, TextureFormat.RGBA32, false, true);      // 畫好以前先用不加不減的灰
            plain.SetPixelData(new byte[] { 128, 128, 128, 128 }, 0);
            plain.Apply();
            foreach (var a in all) Shader.SetGlobalTexture(a.Name, plain);
            var work = System.Array.ConvertAll(all, a => System.Threading.Tasks.Task.Run(a.Paint));
            for (int i = 0; i < all.Length; i++)
            {
                byte[] b = await work[i];
                var t = new Texture2D(GroundGrain.Size, GroundGrain.Size, TextureFormat.RGBA32, true, true) { name = all[i].Name, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8, mipMapBias = -.35f };
                t.SetPixelData(b, 0);
                t.Apply(true, true);
                Shader.SetGlobalTexture(all[i].Name, t);
            }
        }

        /// <summary>旗布的格子。頂點位置由著色器依風算，這裡只給它是布上的哪一點，和飄到哪裡都包得住的範圍。</summary>
        public static Mesh Cloth(ClothMesh c)
        {
            int n = c.V.Length;
            var at = new Vector4[n];
            var tail = new Vector2[n];
            for (int i = 0; i < n; i++) { ClothVtx v = c.V[i]; at[i] = new Vector4(v.U, v.V, v.Tail, v.Root); tail[i] = new Vector2(v.Half, v.Long); }
            var m = new Mesh { name = "Flag", vertices = new Vector3[n], normals = new Vector3[n] };
            m.SetUVs(0, at);
            m.SetUVs(1, tail);
            m.SetTriangles(c.T, 0);
            m.bounds = new Bounds(new Vector3(1.6f, -1.2f, 0), new Vector3(3.8f, 4, 3.4f));
            return m;
        }

        /// <summary>一面旗的顏色、字和旗徽。em 是字級，down 是字的中心離上緣多遠（公尺）；沒有旗徽時 mark 填 null。圖裡沒有的字留白。</summary>
        public static void Dress(MaterialPropertyBlock p, Colours c, char ch, Emblem? mark, float em, float down)
        {
            p.SetColor(Ground, Hex(c.Cloth)); p.SetColor(Dark, Hex(c.Dark)); p.SetColor(Trim, Hex(c.Trim)); p.SetColor(Ink, Hex(c.Ink));
            p.SetVector(Mark, new Vector4(Glyphs.IndexOf(ch), mark == null ? -1 : (int)mark, em, down));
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

        private static readonly VertexAttributeDescriptor[] TownLayout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position), new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 3),
        };

        /// <summary>大地圖的城、關、資源地：有貼圖座標，頂點共用，帶自己的索引。</summary>
        public static Mesh Model(RealmKit.Shape s) => Woven(s.V, TownLayout, s.I, new Vector3((float)s.Low.X, (float)s.Low.Y, (float)s.Low.Z), new Vector3((float)s.High.X, (float)s.High.Y, (float)s.High.Z));

        // 骨頭和權重放在貼圖座標裡：沒有用 Unity 的骨架，放在它自己的欄位可能會被拿掉
        private static readonly VertexAttributeDescriptor[] FigureLayout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position), new VertexAttributeDescriptor(VertexAttribute.Normal), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.UNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord2, VertexAttributeFormat.UNorm8, 4),
        };

        /// <summary>大地圖的主將立像，骨頭由著色器搬。</summary>
        public static Mesh Figure(RealmFigure.Level o) => Woven(o.V, FigureLayout, o.I, new Vector3(-RealmFigure.Wide, -.2f, -RealmFigure.Deep), new Vector3(RealmFigure.Wide, RealmFigure.Tall, RealmFigure.Deep));

        private static Mesh Woven<T>(T[] v, VertexAttributeDescriptor[] layout, int[] ix, Vector3 low, Vector3 high) where T : struct
        {
            var mesh = new Mesh();
            mesh.SetVertexBufferParams(v.Length, layout);
            mesh.SetVertexBufferData(v, 0, 0, v.Length, 0, Trust);
            mesh.SetIndexBufferParams(ix.Length, IndexFormat.UInt32);
            mesh.SetIndexBufferData(ix, 0, 0, ix.Length, Trust);
            var box = new Bounds((low + high) / 2, high - low);
            mesh.subMeshCount = 1;
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, ix.Length) { bounds = box, vertexCount = v.Length }, Trust);
            mesh.bounds = box;
            mesh.UploadMeshData(true);
            return mesh;
        }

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
