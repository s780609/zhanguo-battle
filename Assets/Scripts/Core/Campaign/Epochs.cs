using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core.Campaign
{
    public sealed partial class Epoch
    {
        private static Plight P(int hard, string text) => new Plight { Hard = hard, Text = text };
        private static Feud F(string by, string on, int points, int until, string why, string over = null) => new Feud { By = by, On = on, Points = points, Until = until, Why = why, Over = over };

        /// <summary>有哪幾個開局，第一個是預設的。</summary>
        public static readonly Epoch[] All =
        {
            new Epoch
            {
                Year = 350, Title = "商鞅變法", Brief = "商鞅正在秦國變法，魏國還是最強的一國。七國的城差不多多，誰都有機會。",
                Towns = Atlas.Start350,
                // 地方散、鄰國多的三國，開局另有一支邊軍：魏的武卒守河西，趙守代郡，楚守陳。人數是讓各國互打幾百局調出來的（tools/campaign 的 play）
                Outposts = new[] { ("wei", "安邑", "wuzu wuzu wuzu ji ji nu nu dun che"), ("zhao", "代", "qishe qishe ji ji nu dun"), ("chu", "陳", "xijia ji ji nu nu dun") },
                // 魏為了防秦，在河西築過長城，這幾座城開局就有牆
                Ramparts = new Dictionary<string, int> { ["少梁"] = 2, ["雕陰"] = 2, ["安邑"] = 2 },
                Reforms = States.Order.ToDictionary(id => id, Laws.Start),
                Plights = new Dictionary<string, Plight>
                {
                    ["qin"] = P(2, "躲在函谷關後面，背後沒有敵人，可是諸侯都看不起秦國"),
                    ["chu"] = P(2, "地方最大，卻也最散，城和城之間要走很久"),
                    ["qi"] = P(2, "靠海，只有兩三面有敵人，又有鹽鐵和名將"),
                    ["yan"] = P(3, "躲在北邊，沒人來打，也沒有多少城和人"),
                    ["zhao"] = P(4, "四面都是鄰國，代郡離邯鄲太遠，顧得了這頭顧不了那頭"),
                    ["wei"] = P(4, "兵最精，城最多，可是四面受敵，河西緊貼著秦國"),
                    ["han"] = P(4, "最小的一國，夾在秦、楚、魏中間"),
                },
                People = Roster.All, Stories = Tales.All.Where(t => t.Realm != null).ToArray(),
            },
            new Epoch
            {
                Year = 286, Title = "五國伐齊", Brief = "齊國剛剛吞掉宋國，各國又怕又恨；燕國等了二十八年，就等這個機會。秦國已經拿下巴蜀和宜陽，比誰都強。",
                Towns = new Dictionary<string, string[]>
                {
                    ["qin"] = new[] { "咸陽", "雍", "狄道", "商", "少梁", "雕陰", "宜陽", "宛", "南鄭", "成都", "江州" },
                    ["wei"] = new[] { "大梁", "安邑", "鄴" },
                    ["han"] = new[] { "新鄭", "平陽", "上黨" },
                    ["zhao"] = new[] { "邯鄲", "晉陽", "離石", "代", "靈壽" },
                    ["qi"] = new[] { "臨淄", "即墨", "平陰", "饒安", "睢陽" },
                    ["yan"] = new[] { "薊", "武陽", "孤竹" },
                    ["chu"] = new[] { "郢", "上庸", "陳", "下蔡", "長沙", "吳" },
                    ["zhou"] = new[] { "洛陽" },
                    ["wey"] = new[] { "濮陽" },
                    ["lu"] = new[] { "曲阜" },
                    ["song"] = new string[0], ["zhongshan"] = new string[0], ["yue"] = new string[0],      // 前 286 年亡於齊、前 296 年亡於趙、約前 306 年亡於楚
                    ["yiqu"] = new[] { "義渠" },
                    ["shu"] = new string[0], ["ba"] = new string[0],      // 前 316 年亡於秦
                },
                Outposts = new[] { ("qin", "宜陽", "ruishi ji ji nu nu dun"), ("wei", "安邑", "wuzu wuzu ji ji nu nu dun"), ("zhao", "代", "qishe qishe ji ji nu dun"), ("qi", "睢陽", "jiji ji ji nu nu dun"), ("chu", "陳", "xijia ji ji nu nu dun") },
                Ramparts = new Dictionary<string, int> { ["安邑"] = 2 },
                Homes = new Dictionary<string, int>
                {
                    ["咸陽"] = 4600, ["大梁"] = 4600, ["新鄭"] = 4600, ["邯鄲"] = 4600, ["臨淄"] = 4600, ["薊"] = 4600, ["郢"] = 4600, ["睢陽"] = 2300, ["靈壽"] = 2300, ["吳"] = 2300,
                    ["成都"] = 1900, ["江州"] = 1200, ["南鄭"] = 1200, ["狄道"] = 1200, ["雕陰"] = 1400, ["商"] = 1400, ["上庸"] = 1400, ["長沙"] = 1400, ["離石"] = 1500, ["代"] = 1500,
                },
                Fresh = new Dictionary<string, int> { ["睢陽"] = 1 },
                Reforms = new Dictionary<string, int>
                {
                    ["qin"] = Passed(Laws.Rolls, Laws.Fields, Laws.Plough, Laws.Ranks, Laws.Bail, Laws.Counties), ["wei"] = Passed(Laws.Till, Laws.Level), ["han"] = Passed(Laws.Audit), ["zhao"] = Passed(Laws.Picked, Laws.Riders),
                    ["qi"] = Passed(Laws.Level), ["yan"] = Passed(Laws.Merit), ["chu"] = Passed(Laws.Counties),
                },
                Feuds = new[] { "qin", "zhao", "wei", "han", "chu" }.Select(id => F(id, "qi", 20, 276, "齊國滅了宋國", "song"))
                    .Append(F("yan", "qi", 45, 276, "齊軍攻破過薊城")).Append(F("chu", "qin", 15, 266, "懷王死在秦國")).ToArray(),
                Plights = new Dictionary<string, Plight>
                {
                    ["qin"] = P(1, "變法七十年，沒有一國單獨擋得住，可是人人都防著他們"),
                    ["chu"] = P(3, "地方還是很大，可是懷王被騙去死在秦國，郢都離秦軍太近"),
                    ["qi"] = P(3, "地廣人多，剛吞掉宋國，也得罪了所有的人"),
                    ["yan"] = P(4, "樂毅練好了兵，城和人卻最少，就差一起動手的盟友"),
                    ["zhao"] = P(3, "胡服騎射二十年，滅了中山，是東方最能打的一國"),
                    ["wei"] = P(4, "河西早就丟了，安邑緊貼著秦國，大梁四面都是平地"),
                    ["han"] = P(5, "最小的一國，宜陽已經是秦國的，上黨孤懸在北邊"),
                },
                People = new Roster.Entry[0], Stories = new Tale[0],
            },
        };
    }
}
