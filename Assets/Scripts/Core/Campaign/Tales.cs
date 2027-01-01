using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core.Campaign
{
    /// <summary>
    /// 有哪些史事和天災人事。史事的年份、經過、出處照《史記》《戰國策》和諸子，引的話是白話轉述；選項給的數字是為了好玩定的。
    /// 史書沒寫怎麼答的，就沒有標「史書如此」的選項。天災人事是虛構的，沒有出處。
    /// </summary>
    public static class Tales
    {
        private static Option Did(string text, string news, params Deed[] deeds) => new Option { Text = text, News = news, Past = true, Deeds = deeds };
        private static Option Or(string text, string news, params Deed[] deeds) => new Option { Text = text, News = news, Deeds = deeds };

        private static bool Serve(World w, string realm, params string[] names) => names.All(n => w.Aide(realm, n) != null);
        private static bool Alive(World w, params string[] realms) => realms.All(r => !w.Of(r).Dead);

        public static readonly Tale[] All =
        {
            /* ---- 齊 ---- */
            new Tale
            {
                Id = "mirror", Title = "門庭若市", Realm = "qi", From = 349, Until = 342, Source = "《戰國策．齊策一》", When = (w, r) => Serve(w, r, "鄒忌"),
                Story = (w, r) => "鄒忌照鏡子，家裡的人都說他比城北的徐公好看，見了徐公才知道不是。他想通了：妻子偏愛他，妾怕他，客人有求於他。他進宮說：全國上下不是偏愛大王，就是怕大王、有求於大王，大王聽不到真話了。",
                Options = new[]
                {
                    Did("懸賞求諫：當面指出過錯的，受上賞", "齊王懸賞求諫，門庭若市", Deed.Gold(-.25), Deed.Mood(10), Deed.Mind(8, "yan", "zhao", "han", "wei")),
                    Or("誇他說得好，照舊過日子", "鄒忌勸齊王聽真話，齊王沒放在心上", Deed.Faith("鄒忌", -15)),
                },
            },
            new Tale
            {
                Id = "jixia", Title = "稷下學宮", Realm = "qi", From = 340, Until = 322, Seasons = new[] { 0 }, Source = "《史記．田敬仲完世家》", When = (w, r) => w.Towns[Atlas.Of("臨淄").Id].Realm == r,
                Story = (w, r) => "臨淄的稷門外住著許多讀書人，各家的學說都有。有人提議：給他們蓋大宅子，封上大夫，不必管事，只管議論。",
                Options = new[]
                {
                    Did("蓋大宅，養學士", "齊國在稷下蓋大宅，養天下的學士", Deed.Gold(-.4), Deed.Mood(5), Deed.Lure(2)),
                    Or("養不起閒人", "齊國沒有擴建稷下學宮"),
                },
            },
            new Tale
            {
                Id = "maling", Title = "減灶誘敵", Realm = "qi", From = 343, Until = 338, Source = "《史記．孫子吳起列傳》", Fleeting = true, Still = (w, r) => true,      // 缺了什麼，做法自己會說；不去救沒有代價
                When = (w, r) => w.Maling() != null && (w.Player != "wei" || w.Affair == null),      // 玩家是魏的話要留給他回答「追不追」，那一季不能已經有別的事
                Story = (w, r) => $"魏國派龐涓攻打{(w.Maling() is Trap t ? Lords.Name(t.Prey) : "別國")}，{(w.Maling() is Trap p ? Lords.Name(p.Prey) : "那一國")}派人來求救。孫臏說：魏軍一向看不起齊軍。我們直奔大梁，龐涓一定回頭來追；再把每天的灶一路減少，讓他以為士兵都逃了，然後在馬陵設伏。",
                Options = new[]
                {
                    Did("直奔大梁，減灶設伏", "齊國出兵救援，直奔大梁", ToWar("wei"), Thanks(25), Trapped(false)),
                    Or("不去蹚這趟渾水", "有國家向齊國求救，齊國沒有出兵", Thanks(-15)),
                },
            },
            /* ---- 楚 ---- */
            new Tale
            {
                Id = "fox", Title = "狐假虎威", Realm = "chu", From = 349, Until = 342, Source = "《戰國策．楚策一》，沒有寫楚王怎麼答", When = (w, r) => Serve(w, r, "昭奚恤", "江乙"),
                Story = (w, r) => "楚王問群臣：聽說北方各國都怕昭奚恤，真的嗎？江乙說：狐狸走在老虎前面，百獸看見就逃，老虎還以為牠們怕的是狐狸。北方怕的不是昭奚恤，是大王交給他的百萬大軍。",
                Options = new[]
                {
                    Or("把兵權收回來一些，防著昭奚恤", "楚王聽了狐假虎威的故事，對昭奚恤起了戒心", Deed.Faith("昭奚恤", -25), Deed.Faith("江乙", 20)),
                    Or("照樣信任昭奚恤", "江乙說昭奚恤狐假虎威，楚王照樣信任他", Deed.Faith("昭奚恤", 20), Deed.Faith("江乙", -25)),
                },
            },
            new Tale
            {
                Id = "merit", Title = "子發辭賞", Realm = "chu", From = 349, Until = 338, Source = "《荀子．彊國》", Fleeting = true, When = (w, r) => w.Aide(r, "子發")?.Merit >= 40,
                Story = (w, r) => "子發打了勝仗，楚王要賞他。他推辭說：命令一到敵人就退，是君主的威望；大軍一動敵人就退，是將領的威望；拚殺以後敵人才退，是士兵的功勞。我不該拿士兵的功勞領賞。",
                Options = new[]
                {
                    Did("成全他，不賞了", "子發把功勞讓給士兵，不肯受賞", Deed.Faith("子發", 10), Deed.Others(-4, "子發")),
                    Or("有功就要賞，他和手下的人都有份", "楚王重賞子發和他手下的將士", Deed.Gold(-.05), Deed.Others(8)),
                },
            },
            new Tale
            {
                Id = "jade", Title = "楚相丟璧", Realm = "chu", From = 333, Until = 330, Source = "《史記．張儀列傳》", When = (w, r) => w.Who("張儀") == null && w.Unserved("張儀"),
                Story = (w, r) => "楚相請客，席上丟了一塊璧。門客都說：張儀窮，品行又不好，一定是他偷的。他們抓住張儀，等著發落。",
                Options = new[]
                {
                    Did("打一頓，他不認就趕走", "楚相丟了璧，門客把張儀打了一頓趕走"),
                    Or("沒有證據就不要冤枉人，留他做事", "楚國沒有冤枉張儀，還留他做事", Deed.Gold(-.15), Deed.Come("張儀", 65), Deed.Faith((w, r) => w.Towns.Find(t => t.Realm == r && World.Capital(t) && World.Native(t))?.Keeper, -15)),
                },
            },
            /* ---- 韓 ---- */
            new Tale
            {
                Id = "clerk", Title = "論功按序", Realm = "han", From = 349, Until = 338, Source = "《戰國策．韓策一》", When = (w, r) => Serve(w, r, "申不害"),
                Story = (w, r) => "申不害想替堂兄求一個官。可是教韓侯照功勞給賞、照次序用人的，正是申不害自己。",
                Options = new[]
                {
                    Did("不給：是聽你的請求，還是照你教的辦法？", "申不害替堂兄求官，韓侯不給，說要照他教的規矩", Deed.Faith("申不害", -5), Deed.Mood(5)),
                    Or("給他這個面子", "申不害的堂兄靠關係做了官", Deed.Faith("申不害", 20), Deed.Others(-5, "申不害")),
                },
            },
            new Tale
            {
                Id = "crown", Title = "典冠加衣", Realm = "han", From = 347, Until = 336, Source = "《韓非子．二柄》",
                Story = (w, r) => "韓侯喝醉睡著了。替他管帽子的典冠怕他著涼，給他蓋了衣服。韓侯醒來很高興，一問才知道，蓋衣服的不是管衣服的典衣。",
                Options = new[]
                {
                    Did("兩個都罰：典衣失職，典冠越權。人人守本分，國庫少漏一些", "韓侯罰了替他蓋衣服的典冠，說越權比受凍還糟", Deed.Others(-6), Deed.Gold(.05)),
                    Or("賞典冠：他是好意", "韓侯賞了替他蓋衣服的典冠", Deed.Gold(-.05), Deed.Others(8)),
                },
            },
            new Tale
            {
                Id = "gate", Title = "時絀舉贏", Realm = "han", From = 335, Until = 333, Source = "《史記．韓世家》",
                Story = (w, r) => "正鬧旱災，韓侯還要蓋一座高大的門。屈宜臼說：君上走不出這座門。不是日子不吉利，是時候不對。百姓正苦，不去救急，反而更擺闊。",
                Options = new[]
                {
                    Did("照蓋", "韓國鬧旱災，韓侯照樣蓋高門", Deed.Gold(-.25), Deed.Mood(-5), Deed.Others(10)),
                    Or("停工，開倉救旱", "韓侯停下高門的工程，開倉救旱", Deed.Grain(-.25), Deed.Mood(10)),
                    Or("停工，但是也拿不出糧來", "韓國鬧旱災，高門停工", Deed.Mood(-5)),
                },
            },
            /* ---- 魏 ---- */
            new Tale
            {
                Id = "fengze", Title = "逢澤之會", Realm = "wei", From = 344, Until = 342, Source = "《戰國策．齊策五》《史記．秦本紀》", When = (w, r) => Alive(w, "qin") && w.TownsOf(r).Count() >= 6,
                Story = (w, r) => $"秦國派{(Serve(w, "qin", "商鞅") ? "商鞅" : "人")}來說：大王號令天下，可是跟著來朝見的都是小國。不如先穿上王者的衣服，擺出天子的排場，再去圖謀齊、楚。",
                Options = new[]
                {
                    Did("穿上王服，在逢澤會合諸侯", "魏王在逢澤會合諸侯，擺出天子的排場", Deed.Gold(.15), Deed.Mood(5), Deed.Mind(-30, "qi", "chu"), Deed.Mind(-10, "han", "zhao", "yan"), Deed.Mind(10, "qin")),
                    Or("秦國是想讓齊、楚來打我們，不上當", "秦國勸魏王稱王，魏王沒有上當", Deed.Mind(8, "qi", "chu")),
                },
            },
            new Tale
            {
                Id = "chase", Title = "減灶", Realm = "wei", From = 343, Until = 338, Source = "《史記．孫子吳起列傳》", When = (w, r) => false, Still = (w, r) => w.Lured(),      // 只有齊國設了伏才會問
                Story = (w, r) => "齊軍直奔大梁，龐涓趕回來追。齊軍第一天留下十萬人的灶，第二天剩五萬，第三天剩三萬。龐涓高興地說：我早就知道齊軍膽小，才三天，士兵就逃了一半。不過，替齊軍出主意的是孫臏。",
                Options = new[]
                {
                    Did("丟下步兵，帶輕騎日夜追趕", "龐涓丟下步兵，帶輕騎日夜追趕齊軍", Trapped(true)),
                    Or("等大軍到齊再走", "龐涓沒有急著追趕齊軍", Homeward(), Deed.Faith("龐涓", -15)),
                },
            },
            new Tale
            {
                Id = "mencius", Title = "何必曰利", Realm = "wei", From = 336, Until = 334, Source = "《孟子．梁惠王上》《史記．孟子荀卿列傳》",
                Story = (w, r) => "孟子來到魏國。魏王問他：老先生走了一千里路來，有什麼對我國有利的辦法？孟子說：大王何必談利，有仁義就夠了。省刑罰、少收稅，百姓自然會替大王出力。",
                Options = new[]
                {
                    Did("道理是好，做起來不切實際", "孟子來見魏王，魏王覺得他說的不切實際"),
                    Or("照他說的做：省刑罰，少收稅", "魏王聽了孟子的話，省刑罰，少收稅", Deed.Gold(-.25), Deed.Mood(15)),
                },
            },
            new Tale
            {
                Id = "xuzhou", Title = "徐州相王", Realm = "wei", From = 335, Until = 333, Source = "《戰國策．魏策二》《史記．魏世家》", When = (w, r) => Alive(w, "qi"),
                Story = (w, r) => $"{(Serve(w, r, "惠施") ? "惠施" : "有人")}勸魏王：脫下王服，低頭去朝見齊王，互相承認稱王。楚王最愛面子，一定會發火，轉頭去打齊國。",
                Options = new[]
                {
                    Did("去徐州朝見齊王，互相稱王", "魏、齊在徐州相會，互相稱王", Deed.Truce("qi"), Deed.Both(25, "qi"), Deed.Gold(-.2), Deed.Between("chu", "qi", -30), Deed.Mind(-5, "chu"), Deed.Mind(-10, "zhao")),
                    Or("不低這個頭", "魏王不肯去朝見齊王", Deed.Mood(5)),
                },
            },
            new Tale
            {
                Id = "kings", Title = "五國相王", Realm = "wei", From = 324, Until = 322, Source = "《戰國策．中山策》", When = (w, r) => new[] { "han", "zhao", "yan" }.Count(o => Alive(w, o)) >= 2,
                Story = (w, r) => $"{(Serve(w, r, "公孫衍") ? "公孫衍" : "有人")}提議：約韓、趙、燕、中山一起稱王，互相撐腰，秦、齊、楚就不敢小看我們。",
                Options = new[]
                {
                    Did("一起稱王", "魏國邀各國一起稱王，互相撐腰", Deed.Both(15, "han", "zhao", "yan"), Deed.Mind(-12, "qin", "qi", "chu")),
                    Or("不出這個頭", "有人邀魏國一起稱王，魏王沒有答應", Deed.Mind(4, "qin", "qi", "chu")),
                },
            },
            /* ---- 秦 ---- */
            new Tale
            {
                Id = "pact", Title = "設盟擒將", Realm = "qin", From = 341, Until = 338, Source = "《史記．商君列傳》", Fleeting = true, When = (w, r) => Serve(w, r, "商鞅") && Serve(w, "wei", "公子卬") && w.Hostile(r, "wei"),
                Story = (w, r) => "秦、魏交戰。商鞅寫信給魏國的公子卬：我們從前交情好，如今各為一國的將領，不忍心相攻。不如見面訂盟，喝杯酒，各自收兵。公子卬信了。",
                Options = new[]
                {
                    Did("埋伏甲士，當場擒住他", "商鞅假裝訂盟，擒住了魏國的公子卬", Rout("wei", "公子卬", 40), Caught("wei", "公子卬"), Deed.Trust(-20), Deed.Mind(-20, "wei")),
                    Or("喝完酒放他回去，戰場上再見", "商鞅和公子卬喝了酒，各自回營", Deed.Trust(5)),
                },
            },
            new Tale
            {
                Id = "shang", Title = "商君之死", Realm = "qin", From = 338, Until = 337, Source = "《史記．商君列傳》", When = (w, r) => Serve(w, r, "商鞅"),
                Story = (w, r) => "秦公過世，太子即位。商鞅變法得罪了許多宗室貴戚，公子虔的人告發他要造反。",
                Options = new[]
                {
                    Did("車裂商鞅，平息眾怒", "秦國車裂商鞅", Deed.Slain("商鞅", "被車裂"), Deed.Natives(12), Deed.Mood(8)),
                    Or("保住他：新法不能沒有他", "秦國的貴族要殺商鞅，新君保住了他", Deed.Faith("商鞅", 25), Deed.Natives(-25), Deed.Mood(-10)),
                    Or("放他走，不追究", "商鞅離開秦國", Deed.Gone("商鞅"), Deed.Natives(6), Deed.Trust(8)),
                },
            },
            new Tale
            {
                Id = "zhangyi", Title = "張儀相秦", Realm = "qin", From = 328, Until = 326, Source = "《史記．張儀列傳》", When = (w, r) => w.Unserved("張儀") || Serve(w, r, "張儀"),
                Story = (w, r) => "張儀來見秦君。他說：諸侯說要聯合起來對付秦國，心卻不齊。一國一國地去拉攏，合縱就散了。",
                Options = new[]
                {
                    Did("拜他為相", "張儀當了秦國的相", Deed.Gold(-.2), Deed.Come("張儀", 85), Deed.Mind(10, "wei"), Deed.Mind(-5, "qi", "chu")),
                    Or("只會說話的人，用不上", "張儀遊說秦國，秦君沒有重用他", Deed.Faith("張儀", -20)),
                },
            },
            /* ---- 燕 ---- */
            new Tale
            {
                Id = "suqin", Title = "蘇秦說燕", Realm = "yan", From = 334, Until = 332, Source = "《史記．蘇秦列傳》，近代學者多認為他的年代要晚一些", When = (w, r) => w.Unserved("蘇秦") && w.Who("蘇秦") != null && Alive(w, "zhao"),
                Story = (w, r) => "蘇秦等了一年多才見到燕公。他說：秦國打燕國，要走幾千里；趙國打燕國，走不到百里。近的不防，反而去防遠的，沒有比這更錯的了。不如和趙國結好。",
                Options = new[]
                {
                    Did("給他車馬金帛，請他去趙國", "燕國資助蘇秦，請他去各國談合縱", Deed.Gold(-.3), Deed.Come("蘇秦", 75), Deed.Both(20, "zhao"), Deed.Mind(8, "wei", "han", "qi", "chu"), Deed.Mind(-15, "qin")),
                    Or("聽聽就好", "蘇秦勸燕國和趙國結好，燕公沒有採用"),
                },
            },
            new Tale
            {
                Id = "bride", Title = "秦女嫁燕", Realm = "yan", From = 334, Until = 332, Source = "《史記．燕召公世家》", When = (w, r) => Alive(w, "qin") && !w.AtWar(r, "qin"),
                Story = (w, r) => "秦國派人來，要把公主嫁給燕國的太子，嫁妝也帶來了。",
                Options = new[]
                {
                    Did("娶", "秦國的公主嫁給燕國的太子", Deed.Both(20, "qin"), Deed.Gold(.1), Deed.Mind(-20, "zhao", "qi")),
                    Or("回絕", "燕國回絕了秦國的婚事", Deed.Mind(-10, "qin"), Deed.Mind(10, "zhao", "qi")),
                },
            },
            /* ---- 趙 ---- */
            new Tale
            {
                Id = "plough", Title = "耕事方急", Realm = "zhao", From = 337, Until = 333, Seasons = new[] { 0, 1 }, Source = "《史記．趙世家》", When = (w, r) => Serve(w, r, "大戊午"),
                Story = (w, r) => "正是農忙的時候，趙侯要去大陵巡遊，順路看看晉陽一帶的百姓。大戊午拉住馬說：現在耕種正急，一天不做，一百天沒飯吃。",
                Options = new[]
                {
                    Did("下車認錯，回宮", "大戊午攔下出遊的趙侯，趙侯下車認錯", Deed.Faith("大戊午", 10)),
                    Or("照樣出遊", "農忙的時候，趙侯不聽大戊午的勸，照樣出遊", Deed.MoodAt((w, r) => w.Towns[Atlas.Of("晉陽").Id] is Town t && t.Realm == r ? t : null, 30), Deed.Faith("大戊午", -10), Deed.Others(6, "大戊午"), Deed.Grain(-.05)),
                },
            },
            new Tale
            {
                Id = "wall", Title = "趙築長城", Realm = "zhao", From = 333, Until = 331, Source = "《史記．趙世家》", When = (w, r) => w.Frontier(r, 1).Count > 0,
                Story = (w, r) => "趙國四面都是強敵。有人提議在邊境築長城。",
                Options = new[] { Did("築", "趙國築長城", Deed.Gold(-.6), Deed.Walls(2)), Or("太花錢，不築", "趙國嫌太花錢，沒有築長城") },
            },
            new Tale
            {
                Id = "flood", Title = "決河灌敵", Realm = "zhao", From = 335, Until = 328, Source = "《史記．趙世家》", Fleeting = true, When = (w, r) => Invaders(w, r).Length > 0,
                Story = (w, r) => $"{string.Join("、", Invaders(w, r).Select(h => Lords.Name(h.Realm)).Distinct())}的軍隊打進來了。有人獻計：挖開河堤，放大水去淹他們。可是{Soaked(w, r).Name}的百姓也會遭殃。",
                Options = new[]
                {
                    Did("決河", "趙國挖開河堤灌敵，敵軍退走",
                        Deed.MoodAt(Soaked, -25), Deed.ShareAt(Soaked, -12),      // 敵軍退走以後就不知道淹的是哪座城，這兩筆要先做
                        new Deed((w, r) => Invaders(w, r).Length > 0 ? "境內的敵軍 −30%，退回自己的城" : null, (w, r) => { foreach (Host h in Invaders(w, r)) { w.Ruin(h, 30, "被大水淹了，退回自己的城"); h.Hold = w.Season + 4; w.Flee(h, null); } }, (w, r) => Invaders(w, r).Sum(h => World.Worth(h.Troops)) * .5)),
                    Or("不能這樣對自己的百姓", "有人勸趙侯挖開河堤灌敵，趙侯不肯", Deed.Mood(5)),
                },
            },

            /* ---- 天災人事：沒有出處，七國都可能遇到 ---- */
            new Tale
            {
                Id = "drought", Title = "大旱", Seasons = new[] { 1 }, Story = (w, r) => "從春天到現在沒下過幾場雨，田裡的苗都黃了。",
                Options = new[] { Or("開倉賑濟", "大旱，開倉賑濟", Deed.Grain(-.3), Deed.Mood(5)), Or("免一季的田賦", "大旱，免了一季的田賦", Deed.Gold(-.4), Deed.Mood(5)), Or("聽天由命", "大旱，百姓各自逃荒", Deed.Mood(-10), Deed.Folk(-3)) },
            },
            new Tale
            {
                Id = "locust", Title = "蝗災", Seasons = new[] { 2 }, Story = (w, r) => "蝗蟲一大片飛過來，天都暗了。再不想辦法，秋收就沒了。",
                Options = new[] { Or("懸賞捕蝗，抓一斗給一斗的錢", "蝗災，懸賞捕蝗", Deed.Gold(-.25)), Or("放著不管", "蝗災，吃掉了三成的莊稼", Deed.Reap(-30), Deed.Mood(-5)) },
            },
            new Tale
            {
                Id = "breach", Title = "河水決口", Seasons = new[] { 1, 2 }, When = (w, r) => River(w, r) != null,
                Story = (w, r) => $"大雨連下了十天，河水在{River(w, r).Name}附近決口。" + (Serve(w, r, "白圭") ? "白圭會治水，修堤只要花一半的錢。" : ""),
                Options = new[]
                {
                    Or("徵工修堤", "河水決口，徵工修堤", Deed.Gold((w, r) => Serve(w, r, "白圭") ? -.15 : -.3), Deed.MoodAt(River, 5)),
                    Or("把水往鄰國那邊放", "河水決口，把水放到鄰國去", Deed.Trust(-10), new Deed((w, r) => Beside(w, r) is string o ? $"{Lords.Name(o)}的態度 −30" : null, (w, r) => w.Nudge(Beside(w, r), r, -30), (w, r) => -90, (w, r) => Beside(w, r) == null ? "旁邊沒有鄰國" : null)),
                    Or("等水自己退", "河水決口，淹了田地和房子", Deed.MoodAt(River, -20), Deed.ShareAt(River, -10)),
                },
            },
            new Tale
            {
                Id = "plague", Title = "大疫", Seasons = new[] { 0, 3 }, Story = (w, r) => "城裡和軍營裡都有人發熱病倒，一天比一天多。",
                Options = new[] { Or("發藥，把病人隔開", "大疫，發藥給病人", Deed.Gold(-.3), Deed.Troops(-3)), Or("照常過日子", "大疫，死了許多人", Deed.Troops(-10), Deed.Folk(-4)) },
            },
            new Tale
            {
                Id = "bumper", Title = "豐年", Seasons = new[] { 2 }, Story = (w, r) => "今年風調雨順，穀子堆得滿地，穀價跌了一半。",
                Options = new[] { Or("官府照平常的價錢買進", "豐年，官府買進穀子", Deed.Gold(-.2), Deed.Reap(50)), Or("讓百姓自己多留一些", "豐年，百姓家裡有餘糧", Deed.Mood(5), Deed.Folk(1)) },
            },
            new Tale
            {
                Id = "refugee", Title = "流民", Seasons = new[] { 0, 1 }, When = (w, r) => Shelter(w, r).At != null,
                Story = (w, r) => $"{Lords.Name(Shelter(w, r).From)}在打仗，成群的百姓逃到{Shelter(w, r).At.Name}城外，想留下來。",
                Options = new[] { Or("分田給他們", "收留了逃難的百姓", Deed.Gold(-.15), Deed.FolkAt((w, r) => Shelter(w, r).At, 400)), Or("關上城門", "把逃難的百姓擋在城外", Deed.Mood(-3)) },
            },
        };

        /// <summary>天災人事。</summary>
        public static readonly Tale[] Mishaps = All.Where(t => t.Realm == null).ToArray();

        private static readonly Dictionary<string, Tale> ById = All.ToDictionary(t => t.Id);
        /// <summary>沒有這一件是 null。</summary>
        public static Tale Of(string id) => ById.TryGetValue(id, out Tale t) ? t : null;

        /* ---- 只有一兩件事用得到的結果和條件 ---- */

        /// <summary>那一國的這個人帶的軍隊少百分之幾。他沒帶兵就沒有作用。</summary>
        private static Deed Rout(string realm, string who, int percent)
        {
            Host Led(World w) => w.Aide(realm, who) is Hero h ? w.HostOf(h) : null;
            return new Deed((w, r) => Led(w) == null ? null : $"{who}的軍隊 −{percent}%", (w, r) => w.Ruin(Led(w), percent, "沒了主將"), (w, r) => World.Worth(Led(w).Troops) * percent / 200.0);
        }
        /// <summary>抓住那一國的這個人。</summary>
        private static Deed Caught(string realm, string who) => new Deed((w, r) => w.Aide(realm, who) == null ? null : $"{who}被俘", (w, r) => w.Seize(w.Aide(realm, who), r, 1), (w, r) => World.Price(w.Aide(realm, who)) * .6);
        /// <summary>向那一國開戰，已經在打就沒有作用。有誰會來幫他們、哪個質子會變成俘虜，也先說。</summary>
        private static Deed ToWar(string on) => new Deed((w, r) => w.AtWar(r, on) ? null : $"和{Lords.Name(on)}開戰" + (w.Backers(on, r).ToArray() is var b && b.Length > 0 ? $"，{string.Join("、", b.Select(Lords.Name))}有義務幫他們" : "") + string.Concat(w.Heroes.Where(h => h.Pledge && h.Realm == r && h.Holder == on).Select(h => $"，{h.Name}在那裡會變成俘虜")), (w, r) => w.Declare(r, on), (w, r) => -150 * Math.Min(3, w.Power(on) / Math.Max(1, w.Power(r))));
        /// <summary>向齊國求救的那一國對我們的態度。</summary>
        private static Deed Thanks(int n) => new Deed((w, r) => w.Maling() is Trap t ? Deed.Mind(n, t.Prey).Say(w, r) : null, (w, r) => w.Nudge(w.Maling().Prey, r, n), (w, r) => n * 2);
        /// <summary>馬陵的伏擊。chased 是由魏國那一邊決定要追。</summary>
        private static Deed Trapped(bool chased) => new Deed(
            (w, r) => !(w.Maling() is Trap t) ? null
                : chased ? $"追上的話，{t.Lead}的軍隊 −{World.Missed}%；中了埋伏的話，龐涓戰死，他的軍隊 −{World.Routed}%"
                : $"{Math.Round(t.Odds * 100)}% 的機會：龐涓戰死，他的軍隊 −{World.Routed}%{(w.Aide("wei", "太子申") == null ? "" : "，太子申被俘")}；失手的話，{t.Lead}的軍隊 −{World.Missed}%",
            (w, r) => w.Ambush(chased),
            (w, r) =>
            {
                Trap t = w.Maling();
                double prize = World.Price(t.Bait) + World.Worth(t.Chasers.Troops) * World.Routed / 100 * .8 + (w.Aide("wei", "太子申") is Hero son ? World.Price(son) * .6 : 0), loss = World.Worth(t.Ambushers.Troops) * World.Missed / 100 * .8;
                return (chased ? -1 : 1) * (t.Odds * prize - (1 - t.Odds) * loss);
            },
            (w, r) => { w.Maling(out string why); return why; });
        /// <summary>問「減灶」的時候龐涓帶的那支軍隊退回自己的城，正在圍的城就不圍了。</summary>
        private static Deed Homeward() => new Deed(
            (w, r) => w.Find(w.Chase) is Host h ? $"{h.General ?? "龐涓留下的軍隊"}{(h.Siege < 0 ? "" : "撤圍，")}退回自己的城" : null, (w, r) => w.Flee(w.Find(w.Chase), null), (w, r) => w.Find(w.Chase).Siege < 0 ? -20 : -80);

        /// <summary>打進 realm 地界的敵軍。</summary>
        private static Host[] Invaders(World w, string realm) => w.Hosts.Where(h => w.Hostile(h.Realm, realm) && w.Lord(h.Cell) == realm).ToArray();
        /// <summary>放水會淹到的城：敵軍站的那塊地。</summary>
        private static Town Soaked(World w, string realm) => Invaders(w, realm).FirstOrDefault() is Host h ? w.Towns[Terrain.Shared.Region[h.Cell]] : null;

        /// <summary>河水下游的城，從上游排起。</summary>
        private static readonly int[] Downriver = new[] { "大梁", "濮陽", "鄴", "平陰", "饒安" }.Select(n => Atlas.Of(n).Id).ToArray();
        private static Town River(World w, string realm) => Downriver.Select(i => w.Towns[i]).FirstOrDefault(t => t.Realm == realm && !w.Besieged(t));
        /// <summary>決口那座城旁邊的大國，沒有是 null。</summary>
        private static string Beside(World w, string realm) => River(w, realm) is Town t ? Atlas.Next[t.Place].Select(n => w.Towns[n].Realm).FirstOrDefault(o => o != realm && !w.Of(o).Minor) : null;

        /// <summary>至少住得下這麼多戶，流民才會來。</summary>
        private const int Few = 100;
        /// <summary>逃難的人會到哪座邊城、從哪一國來：還住得下人，旁邊那座別國的城，主人正在和人打仗。</summary>
        private static (Town At, string From) Shelter(World w, string realm)
        {
            foreach (Town t in w.TownsOf(realm))
                if (!w.Besieged(t) && w.MostPeople(t) - t.People >= Few) foreach (int n in Atlas.Next[t.Place]) if (w.Towns[n].Realm is string o && o != realm && o != Lords.Rebels && w.Realms.Any(x => !x.Dead && w.Hostile(o, x.Id))) return (t, o);
            return (null, null);
        }
    }
}
