using System;
using System.Collections.Generic;
using System.IO;
using Zhanguo.Core;

namespace Zhanguo.Art
{
    /// <summary>
    /// 用 Blender 做的模型檔（Resources/Art/*.bytes）。由細到粗三級，每一級有一到三張臉，各是一個完整的人。
    /// 一個兵種一個檔，七國共用：衣甲的顏色在這裡染，頭飾見 Headgear。格式和檔名見 docs/models.md，轉檔在 tools/models。
    /// </summary>
    public static class ModelFile
    {
        /// <summary>[精細度][臉]。一般士兵依序找 兵種-國、兵種，主將找 兵種-國-lead、lead；都沒有就用 Soldiers 拼的，只有一級一張臉。</summary>
        public static List<List<MeshData>> Load(string type, string state, bool lead, Func<string, byte[]> read)
        {
            return Make(Find(type, state, lead, read), type, state, lead);
        }

        /// <summary>這支部隊的人穿哪一種：主將隊除了主將都是親衛（guard），其他就是兵種。</summary>
        public static string Dress(Unit u) => u.General != null ? "guard" : u.Type;

        /// <summary>近身拔劍後換成哪個模型：弩背到身後、短劍在手上。沒有第二個模型的兵是 null。</summary>
        public static string Drawn(string type) => type == "nu" || type == "jinnu" ? type + "blade" : null;

        /// <summary>找出這種兵用哪個檔，沒有是 null。遊戲裡讀檔要在主執行緒，所以和 Make 分開。</summary>
        public static byte[] Find(string type, string state, bool lead, Func<string, byte[]> read) => lead ? read($"{type}-{state}-lead") ?? read("lead") : read($"{type}-{state}") ?? read(type);

        /// <summary>由 Find 找到的檔做出模型，可以在背景執行緒做。</summary>
        public static List<List<MeshData>> Make(byte[] b, string type, string state, bool lead) =>
            b != null ? Read(b, state, lead, !lead && (type == "dun" || type == "xijia")) : new List<List<MeshData>> { new List<MeshData> { Soldiers.Build(type, state, lead) } };

        public static List<List<MeshData>> Read(byte[] bytes, string state = "wei", bool lead = false, bool shield = false)
        {
            using (var r = new BinaryReader(new MemoryStream(bytes)))
            {
                string kind = new string(r.ReadChars(4));
                if (kind != "WUZ3" && kind != "WUZ4" && kind != "WUZ5") throw new InvalidDataException("模型檔的格式不對，見 docs/models.md");
                // WUZ3：每個零件一個關節，三角形記零件編號。WUZ4：三角形記第幾個關節（馬有四條腿、戰車有四匹馬），座標還能放大。
                // WUZ5：三角形多記一個染色代號，另外記下每個人的頭頂。
                bool dyed = kind == "WUZ5";
                double unit = 1e-4 * (kind != "WUZ3" ? r.ReadSingle() : 1);
                var joints = new Dictionary<int, (int Part, V3 At, double Knee)>();
                for (int i = 0, n = r.ReadInt32(); i < n; i++)
                {
                    int part = (int)r.ReadSingle();
                    joints[kind != "WUZ3" ? i : part] = (part, new V3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()), r.ReadSingle());
                }
                Rgb[] dye = dyed ? Dyes(state, lead) : null;
                var tops = new List<(V3 At, bool Helmet)>();
                for (int n = dyed ? r.ReadInt32() : 0; n > 0; n--) tops.Add((new V3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()), r.ReadSingle() > .5f));
                (int Part, V3 At, double Knee) wearer = default;      // 頭飾跟著誰：騎兵是騎手，其他是身體
                foreach (var j in joints.Values) if (j.Part == Part.Rider) wearer = j;
                var lods = new List<List<MeshData>>();
                for (int n = r.ReadInt32(); n > 0; n--)
                {
                    int faces = r.ReadInt32();
                    var body = new MeshData();
                    Append(body, r, joints, unit, dye);
                    if (shield) Sleeve(body);
                    int bare = body.P.Count;
                    foreach ((V3 at, bool helmet) in tops) body.Add(Headgear.Build(state, lead, at, helmet, lods.Count));
                    if (wearer.Part != 0) for (int i = bare; i < body.P.Count; i++) { body.Part[i] = wearer.Part; body.Joint[i] = (wearer.At, 0); }
                    var level = new List<MeshData>();
                    for (int i = 0; i < faces; i++)
                    {
                        var m = new MeshData();
                        m.Add(body);
                        Append(m, r, joints, unit, dye);
                        level.Add(m);
                    }
                    lods.Add(level);
                }
                return lods;
            }
        }

        /// <summary>
        /// 持盾的左上臂（袖子和披膊）在檔案裡屬於身體。結盾牆時要跟著盾舉起來，所以在這裡認出來：和身體其他部分不相連、整塊都貼著左上臂的那一塊。
        /// </summary>
        private static void Sleeve(MeshData m)
        {
            V3 s = Stance.Strap.S, d = Stance.Strap.E - s;
            bool Near(V3 p) { double t = Math.Max(0, Math.Min(1, V3.Dot(p - s, d) / V3.Dot(d, d))); return (p - s - d * t).Length < .105; }
            var spot = new Dictionary<(int, int, int), int>();
            var up = new List<int>();
            int Top(int i) { while (up[i] != i) i = up[i] = up[up[i]]; return i; }
            int At(V3 p)
            {
                var k = ((int)Math.Round(p.X * 5000), (int)Math.Round(p.Y * 5000), (int)Math.Round(p.Z * 5000));
                if (!spot.TryGetValue(k, out int i)) { spot[k] = i = up.Count; up.Add(i); }
                return Top(i);
            }
            var near = new List<int>();      // 附近的三角形；一塊裡有一個角超出範圍，整塊就不是
            var other = new HashSet<int>();
            for (int i = 0; i < m.P.Count; i += 3)
            {
                if (m.Part[i] != Part.Body || Math.Min(m.P[i].Z, Math.Min(m.P[i + 1].Z, m.P[i + 2].Z)) > -.1 || m.P[i].Y < 1 || m.P[i].Y > 1.55) continue;
                int a = At(m.P[i]), b = At(m.P[i + 1]), c = At(m.P[i + 2]);
                up[a] = c; up[Top(b)] = c;
                near.Add(i);
            }
            foreach (int i in near) for (int k = 0; k < 3; k++) if (!Near(m.P[i + k])) other.Add(At(m.P[i]));
            double Low(int top) { double y = 9; foreach (int i in near) if (At(m.P[i]) == top) y = Math.Min(y, Math.Min(m.P[i].Y, Math.Min(m.P[i + 1].Y, m.P[i + 2].Y))); return y; }
            var all = new Dictionary<int, bool>();
            foreach (int i in near)
            {
                int top = At(m.P[i]);
                if (other.Contains(top)) continue;
                if (!all.TryGetValue(top, out bool arm)) all[top] = arm = Low(top) < 1.15 && Math.Abs(m.P[i].Y - 1.25) < .25;
                if (!arm) continue;
                for (int k = 0; k < 3; k++) { m.Part[i + k] = Part.Sleeve; m.Joint[i + k] = (s, 0); }
            }
        }

        /// <summary>染色代號：1 衣、2 褲、3 甲、4 飾邊、5 馬毛。</summary>
        private static Rgb[] Dyes(string state, bool lead)
        {
            Palette p = Palette.Of[state];
            bool red = lead && state == "qin";      // 秦軍一身玄色，主將照原作：玄袍、朱紅披風、織金緣
            return new[] { default, new Rgb(red ? p.Trim : p.Cloth), new Rgb(p.Dark), new Rgb(p.Plate), new Rgb(red ? 0xd8b45a : p.Trim), new Rgb(Soldiers.Coat(state, lead)) };
        }

        private static void Append(MeshData m, BinaryReader r, Dictionary<int, (int Part, V3 At, double Knee)> joints, double unit, Rgb[] dyes)
        {
            int more = r.ReadInt32();
            m.Reserve(more * 3);
            for (int t = more; t > 0; t--)
            {
                (int part, V3 at, double knee) = joints[r.ReadByte()];
                int dye = dyes != null ? r.ReadByte() : 0;
                for (int k = 0; k < 3; k++)
                {
                    m.P.Add(new V3(r.ReadInt16() * unit, r.ReadInt16() * unit, r.ReadInt16() * unit));
                    m.N.Add(new V3(r.ReadSByte() / 127.0, r.ReadSByte() / 127.0, r.ReadSByte() / 127.0));
                    var c = new Rgb(r.ReadByte() / 255.0, r.ReadByte() / 255.0, r.ReadByte() / 255.0);
                    m.C.Add(dye == 0 ? c : new Rgb(Math.Min(1, dyes[dye].R * c.R * 2), Math.Min(1, dyes[dye].G * c.G * 2), Math.Min(1, dyes[dye].B * c.B * 2)));      // 檔案裡 0.5 是原色
                    m.Part.Add(part);
                    m.Joint.Add((at, knee));
                }
            }
        }
    }
}
