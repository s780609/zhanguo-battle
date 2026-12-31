using System.Collections.Generic;

namespace Zhanguo.Core.Campaign
{
    /// <summary>資源地出什麼。</summary>
    public enum Yield : byte { None, Grain, Iron, Salt, Horse, Wood }

    /// <summary>一種建設。Sign 是牌子上的一個字，Brief 是挑選時的一句話，Slot 是佔不佔城裡的格子，Steps 是每一級的花費和要蓋幾季。</summary>
    public sealed class Work
    {
        public int Kind;
        public string Name, Sign, Brief, Gives;
        public bool Slot;
        public (int Gold, int Seasons)[] Steps;
        public int Most => Steps.Length;
    }

    /// <summary>建設表。想改花費和工期改這裡；效果在 World.Works.cs 和 World.People.cs。</summary>
    public static class Works
    {
        private static readonly (int, int)[] Plain = { (200, 1), (400, 2), (700, 3) }, Craft = { (250, 1), (500, 2), (800, 3) };

        /// <summary>照編號排，編號就是存檔裡的編號，不能換。</summary>
        public static readonly Work[] All =
        {
            new Work { Kind = World.Farm, Name = "農田", Brief = "多住人，多收糧", Sign = "農", Slot = true, Steps = Plain, Gives = "每級讓這座城多住 500 戶，秋收多四分之一" },
            new Work { Kind = World.Camp, Name = "兵營", Brief = "招得多，招得到好兵", Sign = "兵", Slot = true, Steps = Plain, Gives = "每級一季多招一隊。一級有騎兵和戰車，二級有本國的特色兵" },
            new Work { Kind = World.Wall, Name = "城牆", Brief = "守得久", Sign = "牆", Steps = new[] { (150, 1), (350, 2), (600, 3) }, Gives = "被圍時多撐 1、2、4 季，敵軍強攻時更難打" },
            new Work { Kind = World.Smith, Name = "冶鐵坊", Brief = "養兵便宜", Sign = "冶", Slot = true, Steps = Craft, Gives = "全國招兵、補員、養兵便宜 5%、10%、15%，只算最高的一座。三級要這座城有開發過的鐵山" },
            new Work { Kind = World.Market, Name = "市", Brief = "多收金", Sign = "市", Slot = true, Steps = Craft, Gives = "人口越多、通往別國的路越多，賺得越多。和鄰國打仗，那條路就斷了" },
            new Work { Kind = World.Stable, Name = "馬廄", Brief = "騎兵戰車便宜", Sign = "廄", Slot = true, Steps = new[] { (300, 2), (600, 3) }, Gives = "全國的騎兵和戰車再便宜 10%、20%，只算最高的一座。國內要有開發過的馬場" },
            new Work { Kind = World.Office, Name = "官署", Brief = "民心好，少貪耗", Sign = "署", Slot = true, Steps = Plain, Gives = "民心多 6、12、18，並且少掉三分之一、三分之二、全部的貪耗" },
            new Work { Kind = World.Granary, Name = "糧倉", Brief = "多存糧，守得久", Sign = "倉", Steps = new[] { (150, 1), (350, 2) }, Gives = "被圍時多撐 1、2 季，國庫多存 150、300 糧" },
            new Work { Kind = World.Site, Name = "資源地", Brief = "開發城外的產地", Sign = "產", Steps = new[] { (150, 1), (300, 2) }, Gives = "開發城外的資源地。敵軍站在旁邊就停產" },
        };
        public static Work Of(int kind) => All[kind - 1];

        /// <summary>五種資源地。</summary>
        public static readonly Dictionary<Yield, (string Name, string Sign, string Gives)> Sites = new Dictionary<Yield, (string, string, string)>
        {
            [Yield.Grain] = ("糧田", "糧", "每年秋天多收 60、120 糧"),
            [Yield.Iron] = ("鐵山", "鐵", "每季 15、30 金，這座城才蓋得了三級冶鐵坊"),
            [Yield.Salt] = ("鹽場", "鹽", "每季 30、60 金"),
            [Yield.Horse] = ("馬場", "馬", "每季 10、20 金，國內才蓋得了馬廄"),
            [Yield.Wood] = ("林場", "木", "每季 10、20 金，全國建設便宜 5%、10%，合計最多 20%"),
        };
    }
}
