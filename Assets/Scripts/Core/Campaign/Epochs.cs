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
                // 魏為了防秦，在河西築過長城；晉陽被水灌了三年也沒有破，邯鄲守了很久才丟。三晉四面都是鄰國，沒有牆的話常常撐不住（一樣是互打幾百局調出來的）
                Ramparts = new Dictionary<string, int> { ["少梁"] = 2, ["雕陰"] = 2, ["安邑"] = 2, ["大梁"] = 2, ["鄴"] = 1, ["晉陽"] = 2, ["邯鄲"] = 2, ["代"] = 1, ["新鄭"] = 2 },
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
                Fell = new Dictionary<string, (int, string)>
                {
                ["han"] = (230, "韓國靠申不害撐了十五年，後來夾在大國中間年年割地，前 230 年第一個被秦國滅掉"),
                ["zhao"] = (228, "趙國靠胡服騎射強了一陣子，長平一敗以後再也站不起來，前 228 年邯鄲被秦軍攻破"),
                ["wei"] = (225, "魏國敗在馬陵以後一天不如一天，前 225 年秦軍挖開黃河淹了大梁"),
                ["chu"] = (223, "楚國的地方最大，前 223 年還是被王翦的六十萬大軍滅掉"),
                ["yan"] = (222, "燕國靠樂毅打下過齊國七十多座城，前 222 年也被秦國滅掉"),
                ["qi"] = (221, "齊國到最後都不肯幫別國，前 221 年秦軍一到就投降了"),
                ["qin"] = (206, "秦國在前 221 年滅掉六國，到了前 206 年才亡"),
                },
                Rose = new Dictionary<string, string>
                {
                ["qin"] = "秦國到前 325 年才稱王，張儀、司馬錯、白起一代一代往東打，前 221 年才統一天下",
                ["chu"] = "楚國在前 333 年打敗齊國，地方之大沒有人比得上，前 278 年郢都卻被白起攻破",
                ["qi"] = "齊國在馬陵打敗魏國，前 334 年和魏王互相稱王，前 284 年卻被五國聯軍打得只剩兩座城",
                ["yan"] = "燕國在前 314 年差點被齊國滅掉，燕昭王招賢養士將近三十年，才在前 284 年打下齊國七十多座城",
                ["zhao"] = "趙國等到前 307 年胡服騎射才強起來，前 260 年長平一戰，卻死了四十多萬人",
                ["wei"] = "魏國本來是最強的一國，前 341 年敗在馬陵，前 330 年又把河西獻給秦國，從此不再是霸主",
                ["han"] = "韓國最好的日子是申不害當相的十五年，沒有人敢來打；前 337 年他一死，就再也沒有強過",
                },
                Then = new Dictionary<string, string>
                {
                ["qin"] = "前 320 年的秦國已經稱王，拿到了河西和上郡，張儀正一國一國地拆散合縱",
                ["chu"] = "前 320 年的楚國剛從魏國手上拿了八座城，再過幾年，楚懷王就會被張儀用六百里地騙得團團轉",
                ["qi"] = "前 320 年前後齊宣王即位，稷下養了上千名學士，是齊國最熱鬧的時候",
                ["yan"] = "前 320 年燕王噲剛即位，沒幾年就把國家讓給相國子之，引來一場大亂",
                ["zhao"] = "前 320 年趙武靈王在位，還要再過十三年，才開始胡服騎射",
                ["wei"] = "前 320 年的魏國已經丟了河西和上郡，馬陵一敗以後再也沒有恢復",
                ["han"] = "前 320 年的韓國夾在秦、楚、魏中間，申不害死後，再也沒有出過那樣的相國",
                },
                People = Roster.All, Stories = Tales.All.Where(t => t.Realm != null).ToArray(),
            },
            new Epoch
            {
                Year = 286, Title = "五國伐齊", Brief = "齊國剛剛吞掉宋國，各國又怕又恨；燕國等了二十八年，就等這個機會。秦國已經拿下巴蜀和宜陽，比誰都強。",
                Towns = new Dictionary<string, string[]>
                {
                    ["qin"] = new[] { "咸陽", "雍", "商", "少梁", "雕陰", "宜陽", "宛", "南鄭", "成都", "江州" },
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
                    ["yiqu"] = new[] { "義渠", "狄道" },      // 秦國到前 279 年才設隴西郡
                    ["shu"] = new string[0], ["ba"] = new string[0],      // 前 316 年亡於秦
                },
                Outposts = new[] { ("wei", "安邑", "wuzu wuzu ji ji nu nu dun"), ("zhao", "代", "qishe qishe ji ji nu dun"), ("qi", "睢陽", "jiji ji ji nu nu dun"), ("chu", "陳", "xijia ji ji nu nu dun") },
                Ramparts = new Dictionary<string, int> { ["安邑"] = 2 },
                Homes = new Dictionary<string, int>
                {
                    ["咸陽"] = 4600, ["大梁"] = 4600, ["新鄭"] = 4600, ["邯鄲"] = 4600, ["臨淄"] = 4600, ["薊"] = 4600, ["郢"] = 4600, ["睢陽"] = 2300, ["靈壽"] = 2300, ["吳"] = 2300,
                    ["成都"] = 1900, ["江州"] = 1200, ["南鄭"] = 1200, ["雕陰"] = 1400, ["商"] = 1400, ["上庸"] = 1400, ["長沙"] = 1400, ["離石"] = 1500, ["代"] = 1700, ["鄴"] = 2300, ["安邑"] = 2300, ["上黨"] = 2200, ["平陽"] = 2200, ["武陽"] = 2300,
                },
                Fresh = new Dictionary<string, int> { ["睢陽"] = 1 },
                Reforms = new Dictionary<string, int>
                {
                    ["qin"] = Passed(Laws.Rolls, Laws.Fields, Laws.Plough, Laws.Ranks, Laws.Bail, Laws.Counties), ["wei"] = Passed(Laws.Till, Laws.Level), ["han"] = Passed(Laws.Audit), ["zhao"] = Passed(Laws.Picked, Laws.Riders),
                    ["qi"] = Passed(Laws.Level), ["yan"] = Passed(Laws.Merit), ["chu"] = Passed(Laws.Counties),
                },
                Feuds = new[] { "qin", "zhao", "wei", "han", "chu" }.Select(id => F(id, "qi", 20, 276, "齊國滅了宋國", "song"))
                    .Append(F("yan", "qi", 45, 276, "齊軍攻破過薊城")).Append(F("chu", "qin", 25, 266, "懷王死在秦國"))
                    .Append(F("wei", "qin", 20, 266, "伊闕一戰死了二十四萬人")).Append(F("han", "qin", 20, 266, "伊闕一戰死了二十四萬人")).ToArray(),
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
                Fell = new Dictionary<string, (int, string)>
                {
                    ["han"] = (230, "韓國年年割地給秦國，前 262 年丟了上黨，前 230 年第一個被滅掉"),
                    ["zhao"] = (228, "趙國在長平死了四十多萬人，靠李牧又撐了一陣子，前 228 年邯鄲被秦軍攻破"),
                    ["wei"] = (225, "魏國靠信陵君贏過一次，後來再也沒有人擋得住秦軍，前 225 年大梁被黃河水淹沒"),
                    ["chu"] = (223, "楚國丟了郢都，搬了三次都城，前 223 年被王翦的六十萬大軍滅掉"),
                    ["yan"] = (222, "燕國派荊軻去刺殺秦王，沒有成功，前 222 年被秦國滅掉"),
                    ["qi"] = (221, "齊國復國以後不再管別國的事，前 221 年秦軍一到就投降了"),
                    ["qin"] = (206, "秦國前 221 年統一天下，才過了十五年，前 206 年就亡了"),
                },
                Rose = new Dictionary<string, string>
                {
                    ["qin"] = "秦國前 278 年攻破郢都，前 260 年在長平打垮趙國，前 221 年才統一天下",
                    ["chu"] = "楚國前 278 年丟了郢都，搬到陳，靠春申君撐了二十幾年，再也沒有回去過",
                    ["qi"] = "齊國前 284 年被五國聯軍打得只剩兩座城，靠田單的火牛陣收復失地，從此不敢再出頭",
                    ["yan"] = "燕國前 284 年打下齊國七十多座城，五年以後又全部丟掉",
                    ["zhao"] = "趙國靠廉頗、藺相如和趙奢擋了秦國二十年，前 260 年卻在長平死了四十多萬人",
                    ["wei"] = "魏國最風光的一次，是前 247 年信陵君帶五國聯軍把秦軍趕回函谷關，也就只有那一次",
                    ["han"] = "韓國年年割地給秦國，前 262 年連上黨也保不住，從來沒有稱霸過",
                },
                Then = new Dictionary<string, string>
                {
                    ["qin"] = "前 256 年的秦國剛在邯鄲城下吃了敗仗，逼死了白起，轉頭就滅了西周",
                    ["chu"] = "前 256 年的楚國已經把都城搬到陳，春申君當相，正要去滅魯國",
                    ["qi"] = "前 256 年的齊國由君王后當家，小心伺候秦國，別國來借糧也不敢給",
                    ["yan"] = "前 256 年的燕國還算平靜，再過五年會去打趙國，反而被廉頗打到薊城底下",
                    ["zhao"] = "前 256 年的趙國好不容易守住了邯鄲，可是壯丁在長平死得差不多了",
                    ["wei"] = "前 256 年，信陵君偷兵符救了趙國，不敢回魏國，一個人留在邯鄲",
                    ["han"] = "前 256 年的韓國又丟了陽城和負黍，只能看秦國的臉色過日子",
                },
                People = Roster286.All, Stories = Tales286.All,
            },
        };
    }
}
