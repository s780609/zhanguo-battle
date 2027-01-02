using System;
using System.Collections.Generic;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;

namespace Zhanguo.Art
{
    /// <summary>大地圖上各國的顏色、城的大小，和資源地、村子用的零件（城和關的模型在 RealmKit）。一單位一公里。</summary>
    public static partial class RealmProps
    {
        private static readonly Dictionary<string, int> Minor = new Dictionary<string, int>
        {
            ["zhou"] = 0x8a7a2c, ["song"] = 0x4d8f8a, ["wey"] = 0x9a5f8c, ["lu"] = 0x6f8f3a, ["zhongshan"] = 0x8a5a3a, ["yue"] = 0x2f6f6a, ["yiqu"] = 0x7a6a5a, ["shu"] = 0x8f4a5a, ["ba"] = 0x5a5f8f, [Lords.Rebels] = 0x4a4038,
        };

        /// <summary>國色，白字放在上面看得清楚。</summary>
        public static int Dye(string realm) => Minor.TryGetValue(realm, out int c) ? c : Palette.Of[realm].Ui;
        /// <summary>畫在深漆底上的圖表用的顏色：七國和軍旗同一種布色，只有秦的黑布在深底上看不見，換成亮一階的。小國一律深棕。</summary>
        public static int Band(string realm) => realm == "qin" ? 0x5c5c70 : Palette.Of.TryGetValue(realm, out Palette p) ? p.Cloth : 0x4a3a32;

        private const int Earth = 0xb59a70, Earth2 = 0xa0865e, Roof = 0x4c4640, Timber = 0x7a4634, Plaster = 0xcdbb98, Thatch = 0x917f5b, Bark = 0x6e5236;

        /// <summary>城連同城外的屋舍，從中心到邊多遠。樹不能長進來。</summary>
        public static double TownWide(bool capital) => capital ? 8.9 : 7;
        /// <summary>城的大小看人口：0 是人少了，都住在城裡；1 是城門外有街；2 是蓋了農田、人口超過沒有農田時的上限，城外一整圈。</summary>
        public static int SizeOf(Town t) => t.People < World.PlainPeople(t) * 3 / 4 ? 0 : t.People <= World.PlainPeople(t) ? 1 : 2;

        /// <summary>一間屋子。往地下多伸一點，坡上才不會懸空。</summary>
        private static void House(List<Piece> o, double x, double z, double w, double l, double tall, double turn, int roof = Roof)
        {
            o.Add(Piece.Box(w, tall + .3, l, x, tall / 2 - .15, z, Plaster, 0, 0, turn));
            o.Add(Top(w * 1.3, w * .55, l * 1.16, roof == Thatch ? 0 : l * .12, x, tall - .02, z, roof, turn));
        }

        /// <summary>斜屋頂：長 l 的一邊是屋脊，兩頭各縮 hip（0 是人字頂，大一點是四面坡）。底在 y。</summary>
        private static Piece Top(double w, double h, double l, double hip, double x, double y, double z, int color, double turn = 0)
        {
            w /= 2; l /= 2;
            double k = Math.Min(hip, l * .95);
            V3 a = new V3(w, 0, l), b = new V3(w, 0, -l), c = new V3(0, h, k - l), d = new V3(0, h, l - k), e = new V3(-w, 0, -l), f = new V3(-w, 0, l);
            return new Piece { Shape = new Shape(new[] { a, b, c, a, c, d, e, f, d, e, d, c, f, a, d, b, e, c }).RotY(turn).Move(x, y, z), Color = color };
        }

        /// <summary>模型的每一點跟著地面高低走，坡上才不會一邊懸空、一邊埋進土裡。原點還是放在 (x, z) 的地面上；模型的 +z 朝北。</summary>
        public static MeshData Drape(MeshData m, RealmLand land, double x, double z)
        {
            var o = new MeshData();
            double foot = land.Stand(x, z);
            V3 On(V3 p) => new V3(p.X, p.Y + land.Stand(x + p.X, z - p.Z) - foot, p.Z);
            for (int i = 0; i < m.P.Count; i += 3) o.Tri(On(m.P[i]), On(m.P[i + 1]), On(m.P[i + 2]), m.C[i], m.C[i + 1], m.C[i + 2]);
            return o;
        }
    }
}
