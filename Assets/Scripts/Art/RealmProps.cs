using System;
using System.Collections.Generic;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;

namespace Zhanguo.Art
{
    /// <summary>大地圖上各國的顏色、城的大小（模型在 RealmKit）。一單位一公里。</summary>
    public static class RealmProps
    {
        private static readonly Dictionary<string, int> Minor = new Dictionary<string, int>
        {
            ["zhou"] = 0x8a7a2c, ["song"] = 0x4d8f8a, ["wey"] = 0x9a5f8c, ["lu"] = 0x6f8f3a, ["zhongshan"] = 0x8a5a3a, ["yue"] = 0x2f6f6a, ["yiqu"] = 0x7a6a5a, ["shu"] = 0x8f4a5a, ["ba"] = 0x5a5f8f, [Lords.Rebels] = 0x4a4038,
        };

        /// <summary>國色，白字放在上面看得清楚。</summary>
        public static int Dye(string realm) => Minor.TryGetValue(realm, out int c) ? c : Palette.Of[realm].Ui;
        /// <summary>畫在深漆底上的圖表用的顏色：七國和軍旗同一種布色，只有秦的黑布在深底上看不見，換成亮一階的。小國一律深棕。</summary>
        public static int Band(string realm) => realm == "qin" ? 0x5c5c70 : Palette.Of.TryGetValue(realm, out Palette p) ? p.Cloth : 0x4a3a32;

        /// <summary>城連同城外的屋舍，從中心到邊多遠。樹不能長進來。</summary>
        public static double TownWide(bool capital) => capital ? 8.9 : 7;
        /// <summary>資源地從中心到邊多遠。</summary>
        public const double SiteWide = 3.2;
        /// <summary>城的大小看人口：0 是人少了，都住在城裡；1 是城門外有街；2 是蓋了農田、人口超過沒有農田時的上限，城外一整圈。</summary>
        public static int SizeOf(Town t) => t.People < World.PlainPeople(t) * 3 / 4 ? 0 : t.People <= World.PlainPeople(t) ? 1 : 2;
    }
}
