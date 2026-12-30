using System;
using System.Collections.Generic;
using System.IO;

namespace Zhanguo.Art
{
    /// <summary>魏武卒：讀 tools/wuzu/build_wuzu.py 從 Blender 模型轉出來的檔案（Resources/Art/wuzu.bytes）。由細到粗三級。</summary>
    public static class WuzuModel
    {
        public static List<MeshData> Read(byte[] bytes)
        {
            using (var r = new BinaryReader(new MemoryStream(bytes)))
            {
                if (new string(r.ReadChars(4)) != "WUZ2") throw new InvalidDataException("wuzu.bytes 的格式不對，請重跑 tools/wuzu/build_wuzu.py");
                var joints = new Dictionary<int, (V3, double)>();
                for (int n = r.ReadInt32(); n > 0; n--)
                {
                    int part = (int)r.ReadSingle();
                    joints[part] = (new V3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()), r.ReadSingle());
                }
                var lods = new List<MeshData>();
                for (int n = r.ReadInt32(); n > 0; n--)
                {
                    var m = new MeshData();
                    for (int t = r.ReadInt32(); t > 0; t--)
                    {
                        var c = new Rgb(r.ReadByte() / 255.0, r.ReadByte() / 255.0, r.ReadByte() / 255.0);
                        int part = r.ReadByte();
                        for (int k = 0; k < 3; k++)
                        {
                            m.P.Add(new V3(r.ReadInt16() / 1e4, r.ReadInt16() / 1e4, r.ReadInt16() / 1e4));
                            m.N.Add(new V3(r.ReadSByte() / 127.0, r.ReadSByte() / 127.0, r.ReadSByte() / 127.0));
                            m.C.Add(c); m.Part.Add(part); m.Joint.Add(joints[part]);
                        }
                    }
                    lods.Add(m);
                }
                return lods;
            }
        }
    }
}
