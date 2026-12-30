using System.Collections.Generic;
using System.IO;

namespace Zhanguo.Art
{
    /// <summary>
    /// 魏武卒：讀 tools/wuzu/build_wuzu.py 從 Blender 模型轉出來的檔案（Resources/Art/wuzu.bytes）。
    /// 由細到粗三級，每一級有一到三張臉，各是一個完整的人。
    /// </summary>
    public static class WuzuModel
    {
        public static List<List<MeshData>> Read(byte[] bytes)
        {
            using (var r = new BinaryReader(new MemoryStream(bytes)))
            {
                if (new string(r.ReadChars(4)) != "WUZ3") throw new InvalidDataException("wuzu.bytes 的格式不對，請重跑 tools/wuzu/build_wuzu.py");
                var joints = new Dictionary<int, (V3, double)>();
                for (int n = r.ReadInt32(); n > 0; n--)
                {
                    int part = (int)r.ReadSingle();
                    joints[part] = (new V3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()), r.ReadSingle());
                }
                var lods = new List<List<MeshData>>();
                for (int n = r.ReadInt32(); n > 0; n--)
                {
                    int faces = r.ReadInt32();
                    var body = new MeshData();
                    Append(body, r, joints);
                    var level = new List<MeshData>();
                    for (int i = 0; i < faces; i++)
                    {
                        var m = new MeshData();
                        m.P.AddRange(body.P); m.N.AddRange(body.N); m.C.AddRange(body.C); m.Part.AddRange(body.Part); m.Joint.AddRange(body.Joint);
                        Append(m, r, joints);
                        level.Add(m);
                    }
                    lods.Add(level);
                }
                return lods;
            }
        }

        private static void Append(MeshData m, BinaryReader r, Dictionary<int, (V3, double)> joints)
        {
            for (int t = r.ReadInt32(); t > 0; t--)
            {
                int part = r.ReadByte();
                for (int k = 0; k < 3; k++)
                {
                    m.P.Add(new V3(r.ReadInt16() / 1e4, r.ReadInt16() / 1e4, r.ReadInt16() / 1e4));
                    m.N.Add(new V3(r.ReadSByte() / 127.0, r.ReadSByte() / 127.0, r.ReadSByte() / 127.0));
                    m.C.Add(new Rgb(r.ReadByte() / 255.0, r.ReadByte() / 255.0, r.ReadByte() / 255.0));
                    m.Part.Add(part);
                    m.Joint.Add(joints[part]);
                }
            }
        }
    }
}
