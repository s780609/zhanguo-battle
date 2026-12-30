using System;
using System.Collections.Generic;
using System.IO;

namespace Zhanguo.Art
{
    /// <summary>
    /// 用 Blender 做的模型檔（Resources/Art/*.bytes）。由細到粗三級，每一級有一到三張臉，各是一個完整的人。
    /// 格式和檔名見 docs/models.md，轉檔的例子是 tools/wuzu/build_wuzu.py。
    /// </summary>
    public static class ModelFile
    {
        /// <summary>[精細度][臉]。依序找 兵種-國-lead、兵種-國、兵種；都沒有就用 Soldiers 拼的，只有一級一張臉。</summary>
        public static List<List<MeshData>> Load(string type, string state, bool lead, Func<string, byte[]> read)
        {
            byte[] b = lead ? read($"{type}-{state}-lead") : read($"{type}-{state}") ?? read(type);
            return b != null ? Read(b) : new List<List<MeshData>> { new List<MeshData> { Soldiers.Build(type, state, lead) } };
        }

        public static List<List<MeshData>> Read(byte[] bytes)
        {
            using (var r = new BinaryReader(new MemoryStream(bytes)))
            {
                string kind = new string(r.ReadChars(4));
                if (kind != "WUZ3" && kind != "WUZ4") throw new InvalidDataException("模型檔的格式不對，見 docs/models.md");
                // WUZ3：每個零件一個關節，三角形記零件編號。WUZ4：三角形記第幾個關節（馬有四條腿、戰車有四匹馬），座標還能放大。
                double unit = 1e-4 * (kind == "WUZ4" ? r.ReadSingle() : 1);
                var joints = new Dictionary<int, (int Part, V3 At, double Knee)>();
                for (int i = 0, n = r.ReadInt32(); i < n; i++)
                {
                    int part = (int)r.ReadSingle();
                    joints[kind == "WUZ4" ? i : part] = (part, new V3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()), r.ReadSingle());
                }
                var lods = new List<List<MeshData>>();
                for (int n = r.ReadInt32(); n > 0; n--)
                {
                    int faces = r.ReadInt32();
                    var body = new MeshData();
                    Append(body, r, joints, unit);
                    var level = new List<MeshData>();
                    for (int i = 0; i < faces; i++)
                    {
                        var m = new MeshData();
                        m.P.AddRange(body.P); m.N.AddRange(body.N); m.C.AddRange(body.C); m.Part.AddRange(body.Part); m.Joint.AddRange(body.Joint);
                        Append(m, r, joints, unit);
                        level.Add(m);
                    }
                    lods.Add(level);
                }
                return lods;
            }
        }

        private static void Append(MeshData m, BinaryReader r, Dictionary<int, (int Part, V3 At, double Knee)> joints, double unit)
        {
            for (int t = r.ReadInt32(); t > 0; t--)
            {
                (int part, V3 at, double knee) = joints[r.ReadByte()];
                for (int k = 0; k < 3; k++)
                {
                    m.P.Add(new V3(r.ReadInt16() * unit, r.ReadInt16() * unit, r.ReadInt16() * unit));
                    m.N.Add(new V3(r.ReadSByte() / 127.0, r.ReadSByte() / 127.0, r.ReadSByte() / 127.0));
                    m.C.Add(new Rgb(r.ReadByte() / 255.0, r.ReadByte() / 255.0, r.ReadByte() / 255.0));
                    m.Part.Add(part);
                    m.Joint.Add((at, knee));
                }
            }
        }
    }
}
