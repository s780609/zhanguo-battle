using System.IO;
using System.Linq;

namespace Zhanguo.Art
{
    /// <summary>戰場的樹和石頭的模型檔（field-*.bytes，格式 WUZ7，見 docs/models.md）。讀出來就是 Scenery 給的那種 MeshData，可以直接換上。</summary>
    public static class FieldKit
    {
        public const int Pines = 3, Leaves = 3, Bushes = 2, Rocks = 4, Crags = 3;
        public const string Willow = "field-willow", Scree = "field-scree";

        /// <summary>每一個模型檔。</summary>
        public static readonly string[] Files = new[] { ("pine", Pines), ("leaf", Leaves), ("bush", Bushes), ("rock", Rocks), ("crag", Crags) }
            .SelectMany(k => Enumerable.Range(0, k.Item2).Select(v => $"field-{k.Item1}{v}")).Concat(new[] { Willow, Scree }).ToArray();

        /// <summary>近看和遠看各一份。</summary>
        public static (MeshData Near, MeshData Far) Read(byte[] bytes)
        {
            using (var r = new BinaryReader(new MemoryStream(bytes)))
            {
                if (new string(r.ReadChars(4)) != "WUZ7") throw new InvalidDataException("戰場樹石的檔案格式不對，見 docs/models.md");
                double unit = r.ReadSingle();
                MeshData near = Level(r, unit);
                return (near, Level(r, unit));
            }
        }

        private static MeshData Level(BinaryReader r, double unit)
        {
            var m = new MeshData();
            for (int n = r.ReadInt32() * 3; n > 0; n--)
            {
                m.P.Add(new V3(r.ReadInt16() * unit, r.ReadInt16() * unit, r.ReadInt16() * unit));
                m.N.Add(new V3(r.ReadSByte(), r.ReadSByte(), r.ReadSByte()).Normalized);
                m.C.Add(new Rgb(r.ReadByte() / 255.0, r.ReadByte() / 255.0, r.ReadByte() / 255.0));
                m.Sway.Add(r.ReadByte() / 255f);
            }
            return m;
        }
    }
}
