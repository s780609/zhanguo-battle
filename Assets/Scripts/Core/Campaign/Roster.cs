using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core.Campaign
{
    /// <summary>
    /// 有哪些人、什麼時候出現。史書上有的寫出處，查不到人的國家用虛構的補，說明一律以「虛構」開頭。
    /// 能力的數字都是為了好玩定的，不是史實。年代照《史記．六國年表》和《竹書紀年》，兩書差一兩年的取其一。
    /// </summary>
    public static class Roster
    {
        /// <summary>Entry.Post 的三個特別值：開局的主力軍、邊軍的主將，和一開始就在但還沒有人用。其他是守哪座城，null 是待命。</summary>
        public const string Army = "軍", Border = "邊", Wild = "野";

        public sealed class Entry
        {
            /// <summary>At：替哪一國做事，或先到哪一國求見。Year：前幾年出現。Age：那一年幾歲。</summary>
            public string Name, Home, At, Post, Note;
            public int Year, Age;
            /// <summary>這份名冊從前幾年開始。</summary>
            public int Base = 350;
            public int[] Skill;
            public Trait Trait;
            public int From => (Base - Year) * 4;
        }

        private static Entry E(string name, string home, string at, int year, int age, int lead, int valor, int wit, int rule, Trait trait, string post, string note) =>
            new Entry { Name = name, Home = home, At = at, Year = year, Age = age, Skill = new[] { lead, valor, wit, rule }, Trait = trait, Post = post, Note = note };

        public static readonly Entry[] All =
        {
            // 秦
            E("商鞅", "wey", "qin", 350, 40, 74, 46, 86, 94, Trait.Ruse, Army, "衛國公族，在秦國變法。前 340 年領兵伐魏，設計擒住公子卬。《史記．商君列傳》"),
            E("景監", "qin", "qin", 350, 46, 26, 30, 62, 60, Trait.None, "咸陽", "秦孝公的寵臣，把商鞅引見給孝公。《史記．商君列傳》"),
            E("公孫壯", "qin", "qin", 350, 34, 66, 66, 46, 38, Trait.Rush, null, "約前 354 年領兵伐韓，圍焦城，沒有攻下。《竹書紀年》"),
            E("公子虔", "qin", "qin", 350, 42, 58, 64, 44, 48, Trait.None, null, "太子的師傅，太子犯法，由他受刑。《史記．商君列傳》"),
            E("甘龍", "qin", "qin", 350, 58, 24, 22, 64, 68, Trait.Heart, Wild, "反對變法的老臣，主張順著民俗治國。《史記．商君列傳》"),
            E("杜摯", "qin", "qin", 350, 50, 30, 26, 56, 60, Trait.None, Wild, "反對變法的大臣。《史記．商君列傳》"),
            E("公孫賈", "qin", "qin", 350, 45, 26, 24, 58, 58, Trait.Till, Wild, "太子的老師，和公子虔一起受罰。《史記．商君列傳》"),
            E("公子少官", "qin", "qin", 342, 30, 58, 50, 50, 56, Trait.None, null, "前 342 年領兵到逢澤會合諸侯。《史記．秦本紀》"),
            E("公孫衍", "wei", "qin", 333, 32, 76, 54, 86, 66, Trait.Ruse, null, "魏國陰晉人，號犀首，前 333 年當秦國的大良造，後來主持合縱。《史記．秦本紀》《張儀列傳》"),
            E("樗里疾", "qin", "qin", 330, 24, 82, 66, 90, 72, Trait.Breach, null, "秦惠王的弟弟，滑稽多智，人稱「智囊」。《史記．樗里子甘茂列傳》"),
            E("張儀", "wei", "qin", 329, 36, 42, 34, 94, 80, Trait.None, null, "魏國人，前 328 年當秦相，主張連橫。《史記．張儀列傳》"),
            E("公子華", "qin", "qin", 328, 28, 68, 64, 50, 46, Trait.Breach, null, "和張儀一起攻下蒲陽。《史記．張儀列傳》"),
            E("魏章", "wei", "qin", 321, 34, 76, 70, 60, 40, Trait.Rush, null, "前 312 年領兵打敗楚軍，取漢中。《史記．樗里子甘茂列傳》"),
            E("司馬錯", "qin", "qin", 320, 28, 82, 66, 78, 58, Trait.Swift, null, "主張先取巴蜀，前 316 年領兵滅蜀。《史記．張儀列傳》"),
            E("甘茂", "chu", "qin", 320, 32, 78, 54, 82, 70, Trait.Breach, null, "下蔡人，後來攻下韓國的宜陽。《史記．樗里子甘茂列傳》"),
            // 魏
            E("龐涓", "wei", "wei", 350, 40, 84, 70, 58, 34, Trait.Rush, Army, "魏國的將軍，前 341 年死在馬陵。《史記．孫子吳起列傳》"),
            E("龍賈", "wei", "wei", 350, 42, 72, 60, 54, 50, Trait.Hold, Border, "約前 358 年在西邊築長城防秦，後來兵敗被秦軍俘虜。《竹書紀年》《史記．秦本紀》"),
            E("白圭", "zhou", "wei", 350, 40, 24, 20, 80, 86, Trait.Trade, "大梁", "周人，人棄我取、人取我與，是做買賣的祖師，也治過水。《史記．貨殖列傳》《孟子．告子下》"),
            E("公子卬", "wei", "wei", 350, 34, 60, 56, 38, 60, Trait.Care, null, "魏國公子，前 340 年赴商鞅的約，被伏兵擒住。《史記．商君列傳》"),
            E("公子景賈", "wei", "wei", 350, 48, 56, 56, 44, 44, Trait.None, Wild, "約前 365 年領兵伐韓，被韓明打敗。《竹書紀年》"),
            E("季梁", "wei", "wei", 346, 44, 28, 24, 72, 66, Trait.None, null, "用「南轅北轍」勸魏王不要攻邯鄲，年代不詳。《戰國策．魏策四》"),
            E("太子申", "wei", "wei", 343, 24, 46, 50, 42, 54, Trait.None, null, "魏惠王的太子，前 341 年當上將軍，在馬陵被齊軍俘虜。《史記．魏世家》"),
            E("惠施", "song", "wei", 343, 34, 22, 18, 88, 82, Trait.Heart, null, "宋國人，莊子的朋友，替魏惠王定法令、出使各國。《戰國策．魏策二》《淮南子．道應訓》"),
            // 韓
            E("孔夜", "han", "han", 350, 38, 66, 62, 52, 40, Trait.Care, Army, "約前 342 年和魏軍在梁赫交戰，兵敗。《竹書紀年》"),
            E("申不害", "han", "han", 350, 36, 34, 24, 84, 92, Trait.Heart, "新鄭", "鄭國的小官出身，當韓相十五年，諸侯不敢來犯。《史記．韓世家》《老子韓非列傳》"),
            E("韓明", "han", "han", 350, 45, 68, 60, 56, 46, Trait.Hold, null, "約前 365 年在陽地打敗魏軍。《竹書紀年》"),
            E("許息", "han", "han", 350, 40, 34, 30, 64, 62, Trait.None, null, "約前 359 年出使魏國，交割平丘、首垣等地。《竹書紀年》"),
            E("韓戎", "han", "han", 348, 26, 60, 66, 44, 36, Trait.Rush, null, "虛構的人物。"),
            E("張開地", "han", "han", 345, 28, 28, 24, 66, 76, Trait.Till, null, "張良的祖父，連做三代韓君的相國。《史記．留侯世家》"),
            E("公仲", "han", "han", 325, 34, 40, 34, 70, 68, Trait.None, null, "韓國的相國，在秦、楚之間周旋。《史記．韓世家》"),
            E("申差", "han", "han", 320, 30, 64, 64, 46, 38, Trait.None, null, "韓將，前 317 年左右在濁澤被秦軍俘虜。《史記．韓世家》"),
            // 趙
            E("趙澹", "zhao", "zhao", 350, 38, 70, 68, 52, 42, Trait.Hold, Army, "虛構的人物：查不到這一年趙國確定的將領。"),
            E("趙疵", "zhao", "zhao", 350, 26, 66, 64, 46, 40, Trait.Rush, Border, "趙將，前 328 年和秦軍作戰，死在河西。《史記．趙世家》"),
            E("大戊午", "zhao", "zhao", 350, 50, 28, 28, 70, 80, Trait.Till, "邯鄲", "趙國的相國，攔下出遊的趙侯：「耕事方急，一日不作，百日不食。」《史記．趙世家》"),
            E("趙朔方", "zhao", "zhao", 350, 27, 62, 70, 42, 34, Trait.Swift, null, "虛構的人物。"),
            E("公子成", "zhao", "zhao", 340, 22, 46, 42, 68, 74, Trait.None, null, "趙肅侯的弟弟，當相國，號奉陽君；晚年起先反對胡服。《史記．趙世家》《蘇秦列傳》"),
            E("韓舉", "zhao", "zhao", 332, 32, 62, 68, 42, 34, Trait.None, null, "趙將，和齊、魏作戰，死在桑丘；〈韓世家〉則說是韓將。《史記．趙世家》《竹書紀年》"),
            E("肥義", "zhao", "zhao", 330, 28, 58, 58, 78, 86, Trait.Heart, null, "趙國的老臣，後來輔佐武靈王，支持胡服騎射。《史記．趙世家》"),
            E("趙豹", "zhao", "zhao", 327, 32, 42, 40, 62, 74, Trait.Trade, null, "陽文君，前 325 年當趙國的相國。《史記．趙世家》"),
            // 齊
            E("田忌", "qi", "qi", 350, 42, 82, 70, 60, 42, Trait.Swift, Army, "齊國的將軍，前 353 年直奔大梁救趙，在桂陵大勝。《史記．孫子吳起列傳》"),
            E("鄒忌", "qi", "qi", 350, 44, 22, 22, 76, 90, Trait.Heart, "臨淄", "以彈琴求見齊威王，當了相國，封成侯。《史記．田敬仲完世家》"),
            E("田盼", "qi", "qi", 350, 34, 76, 62, 62, 60, Trait.Hold, null, "守高唐，趙國人不敢到黃河捕魚；後來在馬陵打敗魏軍。《史記．田敬仲完世家》《竹書紀年》"),
            E("孫臏", "qi", "qi", 350, 36, 60, 12, 97, 40, Trait.Ruse, null, "孫武的後代，受過臏刑，替田忌出主意。《史記．孫子吳起列傳》"),
            E("檀子", "qi", "qi", 350, 40, 70, 58, 54, 62, Trait.Hold, Wild, "守南城，楚國人不敢東來。《史記．田敬仲完世家》"),
            E("黔夫", "qi", "qi", 350, 38, 64, 50, 56, 70, Trait.Heart, Wild, "守徐州，燕、趙七千多戶搬來投靠。《史記．田敬仲完世家》"),
            E("種首", "qi", "qi", 350, 36, 48, 54, 58, 66, Trait.Heart, Wild, "負責抓盜賊，路上掉了東西沒人撿。《史記．田敬仲完世家》"),
            E("段干朋", "qi", "qi", 350, 48, 36, 28, 78, 58, Trait.None, Wild, "邯鄲之難時勸齊王先南攻襄陵。《史記．田敬仲完世家》"),
            E("淳于髡", "qi", "qi", 350, 36, 18, 16, 82, 64, Trait.None, Wild, "齊國的贅婿，滑稽多辯，出使從沒受過屈辱。《史記．滑稽列傳》"),
            E("田嬰", "qi", "qi", 343, 24, 54, 40, 68, 76, Trait.Trade, null, "齊威王的小兒子，靖郭君，孟嘗君的父親。《史記．孟嘗君列傳》"),
            E("章子", "qi", "qi", 336, 30, 80, 64, 74, 44, Trait.Ruse, null, "把旗號換得和秦軍一樣，混進去打敗秦軍。《戰國策．齊策一》"),
            // 楚
            E("景舍", "chu", "chu", 350, 42, 72, 62, 64, 50, Trait.Thrift, Army, "邯鄲之難時領兵救趙，趁機取了睢水、濊水之間。《戰國策．楚策一》"),
            E("子發", "chu", "chu", 350, 34, 80, 72, 58, 46, Trait.Care, Border, "楚將，攻下蔡國，把功勞讓給將士。年代有不同說法。《荀子．彊國》"),
            E("昭奚恤", "chu", "chu", 350, 46, 60, 44, 68, 82, Trait.Hold, "郢", "楚國的令尹，北方各國都怕他；「狐假虎威」說的就是他。《戰國策．楚策一》"),
            E("江乙", "wei", "chu", 350, 38, 22, 20, 82, 58, Trait.None, null, "魏國人，在楚國做官，說了「狐假虎威」的故事。《戰國策．楚策一》"),
            E("彭城君", "chu", "chu", 350, 45, 40, 36, 58, 60, Trait.None, Wild, "曾和昭奚恤在楚王面前爭論。《戰國策．楚策一》"),
            E("州侯", "chu", "chu", 347, 40, 30, 26, 56, 66, Trait.Trade, null, "楚國的相國，大權在握；年代不詳。《戰國策．楚策一》"),
            E("昭陽", "chu", "chu", 330, 34, 80, 68, 58, 60, Trait.Rush, null, "楚國的柱國，前 323 年在襄陵打敗魏軍，得八城。《史記．楚世家》"),
            E("屈丐", "chu", "chu", 320, 32, 70, 70, 44, 44, Trait.None, null, "楚將，前 312 年敗給秦軍。《史記．樗里子甘茂列傳》"),
            // 燕
            E("燕固", "yan", "yan", 350, 40, 70, 68, 50, 46, Trait.Hold, Army, "虛構的人物：查不到這一年燕國的將領。"),
            E("召和", "yan", "yan", 350, 46, 30, 26, 66, 80, Trait.Trade, "薊", "虛構的人物。"),
            E("劇成", "yan", "yan", 350, 30, 62, 66, 48, 40, Trait.Swift, null, "虛構的人物。"),
            E("蘇秦", "zhou", "yan", 334, 28, 30, 20, 95, 78, Trait.None, null, "周人，說動燕文公，後來佩六國相印；近代學者多認為他的年代要晚一些。《史記．蘇秦列傳》"),
            E("子之", "yan", "yan", 325, 34, 56, 50, 72, 78, Trait.Build, null, "燕國的相國，燕王噲把王位讓給他。《史記．燕召公世家》"),
            E("市被", "yan", "yan", 320, 36, 66, 68, 38, 36, Trait.None, null, "燕國的將軍，起兵攻打子之。《史記．燕召公世家》"),
        };

        /// <summary>虛構的人用的姓，各國取史書上在那一國出現過的。</summary>
        private static readonly Dictionary<string, string[]> Clans = new Dictionary<string, string[]>
        {
            ["qin"] = new[] { "孟", "西乞", "蹇", "白", "杜", "百里" }, ["chu"] = new[] { "屈", "景", "昭", "沈", "鬥", "莊" }, ["qi"] = new[] { "田", "國", "鮑", "晏", "東郭", "管" },
            ["yan"] = new[] { "劇", "召", "栗", "鞠", "燕", "秦" }, ["zhao"] = new[] { "趙", "廉", "牛", "樓", "賈", "董" }, ["wei"] = new[] { "魏", "須", "段", "芒", "范", "公孫" }, ["han"] = new[] { "韓", "馮", "暴", "嚴", "申" },
        };
        /// <summary>虛構的人用的名。一共 23 個，和每一國的姓的數目互質，照順序配才會每一對都輪到一次。</summary>
        private const string Given = "朔岑渠遂偃犁戎罕壬恪昆遼牟鈞彰懷啟貞騫邁瑕綽賀";
        /// <summary>湊出來剛好是歷史上別的人，或念起來好笑的。</summary>
        private static readonly HashSet<string> Taken = new HashSet<string> { "趙朔", "公孫遂", "東郭偃", "嚴遂", "韓遂", "沈恪", "沈遼", "段遼", "趙遂", "牛犁", "燕賀", "國賀" };

        /// <summary>這一國的第 k 個虛構名字，不能用的是 null。</summary>
        internal static string Name(string home, int k)
        {
            string name = Clans[home][k % Clans[home].Length] + Given[k % Given.Length];
            return Taken.Contains(name) || Epoch.All.Any(e => e.Who(name) != null) ? null : name;
        }

        /// <summary>虛構的人的三種長處：主項、次項、可能有的特性。照順序抽，文官和武將多，謀士少。</summary>
        internal static readonly (double Upto, int Best, int Next, Trait[] Traits)[] Kinds =
        {
            (.25, Hero.Lead, Hero.Valor, new[] { Trait.Hold, Trait.Rush, Trait.Care, Trait.Swift, Trait.Breach, Trait.Thrift }),
            (.4, Hero.Valor, Hero.Lead, new[] { Trait.Hold, Trait.Rush, Trait.Care, Trait.Swift, Trait.Breach }),
            (.6, Hero.Wit, Hero.Rule, new[] { Trait.Ruse, Trait.Swift, Trait.Thrift, Trait.Build }),
            (1, Hero.Rule, Hero.Wit, new[] { Trait.Till, Trait.Trade, Trait.Build, Trait.Heart }),
        };

        private static readonly Dictionary<string, Entry> ByName = All.ToDictionary(e => e.Name);
        public static Entry Of(string name) => ByName.TryGetValue(name, out Entry e) ? e : null;
        /// <summary>名冊裡沒有的是遊戲裡產生的，也是虛構的。</summary>
        public static bool Fictional(string name) => !(Of(name) is Entry e) || e.Note.StartsWith("虛構", StringComparison.Ordinal);
        /// <summary>這一國開局的主將。</summary>
        public static string Chief(string realm) => Array.Find(All, e => e.At == realm && e.Post == Army).Name;
    }
}
