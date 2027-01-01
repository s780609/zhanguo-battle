using System.Linq;
using static Zhanguo.Core.Campaign.Deeds;
using static Zhanguo.Core.Campaign.Tales;

namespace Zhanguo.Core.Campaign
{
    /// <summary>前 286 年開局的史事。規矩和 Tales 一樣：經過和出處照古書，引的話是白話轉述，數字是為了好玩定的。</summary>
    public static class Tales286
    {
        private static Tale T(string id, string title, string realm, int from, int until, string source) => new Tale { Id = id, Title = title, Realm = realm, Base = 286, From = from, Until = until, Source = source };
        private static Tale If(this Tale t, System.Func<World, string, bool> when, bool fleeting = false) { t.When = when; t.Fleeting = fleeting; return t; }
        private static Tale Say(this Tale t, System.Func<World, string, string> story, params Option[] options) { t.Story = story; t.Options = options; return t; }
        private static Tale Say(this Tale t, string story, params Option[] options) => t.Say((w, r) => story, options);

        /// <summary>這一行要看情況寫：when 成立就寫 words。</summary>
        private static Option Else(this Option o, System.Func<World, string, bool> when, string words) { o.Instead = (w, r) => when(w, r) ? words : null; return o; }
        /// <summary>要等玩家答應的，寫成還沒有結果。</summary>
        private static Option Asked(this Option o, string player, string words) => o.Else((w, r) => w.Player == player, words);

        private static Town At(World w, string town) => w.Towns[Atlas.Of(town).Id];
        private static bool Ours(World w, string r, string town) => At(w, town).Realm == r;
        private static System.Func<World, string, Town> Hold(string town) => (w, r) => Ours(w, r, town) ? At(w, town) : null;
        private static bool Calm(World w, string r, params string[] with) => with.All(o => Alive(w, o) && !w.AtWar(r, o));
        /// <summary>打得起來：還沒在打，也沒有約擋著。</summary>
        private static bool Free(World w, string r, string on) => Calm(w, r, on) && w.Breaks(r, on) == null;
        /// <summary>這個人是我們的，或還沒有人用。</summary>
        private static bool Near(World w, string r, string who) => w.Aide(r, who) != null || w.Unserved(who);

        /// <summary>被敵國佔走的齊國故土。</summary>
        private static Town[] Lost(World w, string r) => w.Towns.Where(t => t.Realm != r && Atlas.Natives[t.Place] == r && w.Hostile(r, t.Realm)).ToArray();
        /// <summary>站在齊國故土上的敵軍。</summary>
        private static Host[] Camped(World w, string r) => w.Hosts.Where(h => w.Hostile(r, h.Realm) && Terrain.Shared.Region[h.Cell] is int place && place >= 0 && Atlas.Natives[place] == r).ToArray();
        /// <summary>在這幾國地界上的秦軍。</summary>
        private static Host[] Raiders(World w, params string[] lands) => w.HostsOf("qin").Where(h => lands.Contains(w.Lord(h.Cell))).ToArray();
        private static Host[] AtYuyu(World w, string r) => Raiders(w, "zhao", "han");
        private static Host[] AtHandan(World w, string r) => Raiders(w, "zhao");
        /// <summary>上黨的路斷了：旁邊的城是秦國的，或秦軍已經在韓國境內。</summary>
        private static bool CutOff(World w) => Atlas.Next[At(w, "上黨").Place].Any(n => w.Towns[n].Realm == "qin") || Raiders(w, "han").Length > 0;
        /// <summary>魏國割得出去的邊城，戶數最少的那一座。</summary>
        private static Town Edge(World w, string r) => w.TownsOf(r).Where(t => w.NoCede(r, "qin", t.Place) == null).OrderBy(t => t.People).FirstOrDefault();
        /// <summary>正在打韓國、秦國又肯去打的那一國。</summary>
        private static string Bully(World w, string r) => w.Great.Where(o => o != r && o != "qin" && w.Hostile(o, r) && w.NoJoin("qin", r, o) == null).OrderByDescending(w.Power).FirstOrDefault();
        private static readonly string[] Lords4 = { "魏冉", "羋戎", "公子市", "公子悝" };

        public static readonly Tale[] All =
        {
            /* ---- 燕 ---- */
            T("humble", "縞素謝罪", "yan", 285, 284, "《呂氏春秋．行論》").If((w, r) => w.Living("凡繇") && Free(w, r, "qi")).Say(
                "齊國攻宋的時候，燕國派張魁帶兵去幫忙，齊王卻把他殺了。燕王哭著要發兵。凡繇說：先王死在齊國手上，大王都忍著，是因為力量還不夠。現在為了一個張魁就打，是把他看得比先王還重。",
                Did("穿上素服，派人去賠罪", "燕王穿著素服，派人向齊國賠罪", Deed.Mind(20, "qi"), Deed.Others(4)),
                Or("忍不下去，馬上出兵", "齊王殺了燕國的使者，燕王發兵攻齊", ToWar("qi"), Deed.Mood(5), Deed.Others(6))),
            T("five", "五國伐齊", "yan", 286, 282, "《史記．樂毅列傳》").If((w, r) => Serve(w, r, "樂毅") && Free(w, r, "qi"), true).Say(
                "燕王問樂毅能不能打齊國。樂毅說：齊國地大人多，單獨打不容易。大王一定要打，不如約趙、楚、魏一起動手。齊王驕傲，諸侯都受不了他，一約就會來。",
                Did("派樂毅去約各國，一起伐齊", "樂毅約各國一起出兵，攻打齊國", Deed.Gold(-.3), ToWar("qi"), Along("qi", "qin", "zhao", "wei", "han", "chu")),
                Or("還不到時候，先把兵練好", "燕國沒有急著伐齊，繼續練兵", Deed.Gold(-.2), Filled(10), Deed.Others(4)),
                Or("舊帳一筆勾銷，兩國和好", "燕國和齊國講和，不提舊仇", Deed.Both(20, "qi"), Deed.Mood(-5))),
            T("qinkai", "秦開卻胡", "yan", 283, 272, "《史記．匈奴列傳》").If((w, r) => Serve(w, r, "秦開") && Ours(w, r, "孤竹") && w.Frontier(r, 1).Count > 0).Say(
                "秦開在東胡當過人質，胡人很信任他，那邊的山川道路他都記在心裡。他回國以後說：現在去打，東胡一定擋不住。",
                Did("讓他去打，再築一道長城", "秦開打退東胡一千多里，燕國築長城", Deed.Gold(-.5), Deed.FolkAt(Hold("孤竹"), 700), Deed.Walls(1), Deed.Mood(5)),
                Or("南邊要緊，北邊先放著", "秦開想打東胡，燕王沒有答應")),
            T("qijie", "騎劫代將", "yan", 282, 274, "《史記．田單列傳》").If((w, r) => Serve(w, r, "樂毅", "騎劫") && w.HostOf(w.Who("樂毅")) != null && w.Hostile(r, "qi") && w.TownsOf(r).Any(t => Atlas.Natives[t.Place] == "qi")).Say(
                "齊國的城還有幾座打不下來。有人傳話說：樂毅不是打不下，是想留在齊國當王，齊國人只怕換別的將軍來。朝裡不少人勸燕王換掉他。",
                Did("換騎劫去領兵", "燕王中了反間計，換騎劫代替樂毅", Instead("樂毅", "騎劫"), Turned("樂毅", "zhao", 75), Deed.Natives(10), Deed.Gold(.4)),
                Or("殺了傳話的人，照用樂毅", "有人說樂毅要自立，燕王不信", Deed.Faith("樂毅", 20), Deed.Natives(-12))),
            /* ---- 齊 ---- */
            T("huxuan", "檀衢之諫", "qi", 285, 284, "《戰國策．齊策六》").Say(
                "臨淄城外有個叫狐咺的人，當面批評齊王：打宋國打得百姓窮了，諸侯也都得罪光了，再這樣下去，國家就危險了。齊王聽了大怒。",
                Did("拖到檀衢斬了", "狐咺直言進諫，齊王把他斬在檀衢", Deed.Mood(-8), Deed.Others(-6), Deed.Gold(.3)),
                Or("他說得對：減稅，派人去各國賠禮", "齊王聽了狐咺的話，減稅，和各國修好", Deed.Gold(-.4), Deed.Mood(10), Deed.Mind(12, "zhao", "wei", "han", "chu")),
                Or("把宋國還給宋人", "齊國把睢陽還給宋人，各國不再記恨", Restored("睢陽", "song"), Deed.Mind(25, "qin", "zhao", "wei", "han", "chu"))),
            T("ox", "火牛陣", "qi", 286, 268, "《史記．田單列傳》").If((w, r) => Near(w, r, "田單") && Camped(w, r) is var all && all.Length > 0 && (Lost(w, r).Length > 0 || all.Any(h => h.Siege >= 0 && w.Towns[h.Siege].Realm == r)), true).Say(
                (w, r) => $"{(Lost(w, r).Length > 0 ? $"{string.Join("、", Lost(w, r).Select(t => t.Name))}丟了，剩下的城還在守" : $"{string.Join("、", w.TownsOf(r).Where(w.Besieged).Select(t => t.Name))}被圍住了，外面沒有救兵")}。田單收了城裡一千多頭牛，披上畫了龍紋的紅綢，角上綁刀，尾巴綁上浸了油的蘆葦。他說：半夜點火，讓牛衝出去，五千壯士跟在後面。",
                Did("點火，放牛", "田單擺火牛陣，大破敵軍", Deed.Come("田單", 85), Falls("yan", "騎劫", Camped), Repelled(Camped, 50, "齊國故土上的敵軍", "被火牛衝散，退回自己的城"), Embers(35), Deed.Mood(10)),
                Or("太冒險，守好剩下的城", "田單想用火牛出城，齊王不敢冒險", Deed.Mood(5))),
            T("diaobo", "貂勃保田單", "qi", 278, 266, "《戰國策．齊策六》").If((w, r) => Serve(w, r, "田單", "貂勃")).Say(
                (w, r) => "齊王身邊有九個寵臣，都說田單收買人心，想要自己當王。齊王把田單叫來，他光著頭赤著腳請罪。貂勃說：" + (w.Told.ContainsKey("ox")
                    ? "大王當年逃到山裡，是誰把國家拿回來的？亡國的話，不該從大王嘴裡說出來。" : "周文王得到呂尚，尊他做太公；齊桓公得到管仲，稱他仲父。大王有了田單，卻聽小人的話懷疑他，這是亡國的話。"),
                Did("殺掉進讒言的九個人，加封田單", "齊王殺了九個進讒言的人，加封田單", Deed.Faith("田單", 30), Deed.Others(-4, "田單"), Deed.Gold(-.1)),
                Or("還是收回一些兵權才放心", "齊王聽信讒言，收回田單的兵權", Deed.Faith("田單", -35), Deed.Natives(6))),
            T("teeth", "脣亡齒寒", "qi", 264, 257, "《史記．田敬仲完世家》").If((w, r) => w.Hostile("qin", "zhao") && Calm(w, r, "zhao")).Say(
                "秦、趙打得難分難解。趙國沒有糧了，來向齊國借。周子說：趙國替齊、楚擋著秦國，就像嘴脣護著牙齒，沒有了嘴脣，牙齒就要受凍。今天趙國亡了，明天就輪到我們。",
                Did("不借，不要惹秦國", "趙國向齊國借糧，齊王不肯", Deed.Mind(-20, "zhao")),
                Or("借，救趙國就是救自己", "齊國運糧給趙國，幫他們擋住秦軍", Lent(.5, "zhao"), Deed.Mind(30, "zhao"), Deed.Mind(-10, "qin"))),
            /* ---- 楚 ---- */
            T("dian", "莊蹻入滇", "chu", 284, 277, "《史記．西南夷列傳》，年代有別的說法").If((w, r) => Serve(w, r, "莊蹻") && Ours(w, r, "長沙")).Say(
                "西南邊的滇池一帶，地方平坦肥沃，有好幾千里。莊蹻願意帶兵沿著江往上走，把那裡打下來。只是路太遠，去了不知道什麼時候才回得來。",
                Did("讓他去", "莊蹻領兵沿江西上，一直打到滇池", Deed.Slain("莊蹻", "留在滇國當王，不回來了"), Deed.Gold(.5), Deed.FolkAt(Hold("長沙"), 600)),
                Or("國裡少不了他，留下", "莊蹻想領兵去西南，楚王把他留在國裡", Deed.Faith("莊蹻", 8))),
            T("arrow", "弱弓微繳", "chu", 281, 279, "《史記．楚世家》").If((w, r) => Calm(w, r, "qin")).Say(
                "有個楚國人，用小弓細繩就射得到大雁。楚王叫他來問。他說：射小鳥算什麼？大王用聖人當弓，用勇士當箭，射的是秦、魏、燕、趙。先王受了秦國的騙，死在外面，大王怎麼能坐著不動？",
                Did("派人去各國，重新談合縱", "楚王聽了射雁人的話，派人約各國對付秦國", Deed.Gold(-.2), Deed.Mind(12, "zhao", "wei", "han", "qi", "yan"), Deed.Mind(-25, "qin"), Deed.Mood(5)),
                Or("笑一笑，賞他幾隻雁", "射雁人勸楚王報仇，楚王當作笑話聽", Deed.Mind(8, "qin"))),
            T("minions", "幸臣論", "chu", 280, 279, "《戰國策．楚策四》").If((w, r) => Serve(w, r, "莊辛")).Say(
                "莊辛對楚王說：大王左邊是州侯，右邊是夏侯，出門跟著鄢陵君和壽陵君，只顧玩樂，不管國政，郢都一定保不住。楚王說：先生是老糊塗了，還是存心咒楚國？",
                Did("不聽。他要走就讓他走", "楚王不聽莊辛的勸，莊辛去了趙國", Turned("莊辛", "zhao", 60), Deed.Others(5)),
                Or("趕走四個寵臣，管起國政", "楚王聽了莊辛的話，趕走四個寵臣", Deed.Faith("莊辛", 20), Deed.Gold(.1), Deed.Mood(6), Deed.Others(-5, "莊辛"))),
            T("fold", "亡羊補牢", "chu", 278, 262, "《戰國策．楚策四》").If((w, r) => !Ours(w, r, "郢") && w.TownsOf(r).Any()).Say(
                "郢都丟了，楚王逃到東邊，想起莊辛說過的話。有人說：看見兔子才回頭找狗，還不算晚；羊跑掉了再補羊圈，也不算遲。從前湯、武只有一百里地就興起來，楚國還有好幾千里。",
                Did("還來得及：把莊辛找回來，收東邊的兵", "楚王請回莊辛，在東邊收兵十幾萬", Deed.Gold(-.2), When((w, r) => w.Aide("zhao", "莊辛") != null ? Brought("莊辛", "zhao", 85) : Deed.Come("莊辛", 85)), Filled(20), Deed.Mood(10)).Else((w, r) => w.Aide(r, "莊辛") == null && !w.Unserved("莊辛") && (w.Aide("zhao", "莊辛") == null || w.Player == "zhao"), "楚王在東邊收兵十幾萬，重新站穩"),
                Or("先和佔了郢都的那一國談和", "楚國丟了郢都，派人去談和", When((w, r) => At(w, "郢").Realm is string o && !w.Of(o).Minor && w.AtWar(r, o) ? Deed.Truce(o) : null)),
                Or("什麼都晚了", "楚國丟了郢都，楚王沒有振作起來", Deed.Mood(-5))),
            T("prince", "太子歸楚", "chu", 263, 262, "《史記．春申君列傳》").If((w, r) => Serve(w, r, "黃歇") && Calm(w, r, "qin")).Say(
                "楚王病重，太子卻在秦國當人質，秦王不放他回來。黃歇陪在太子身邊，他想了一個辦法：讓太子換上車夫的衣服，跟著使者出關，自己留下來，說太子病了不見客。",
                Did("換衣服，混出關去", "楚國的太子扮成車夫逃出秦國，黃歇留下斷後", Deed.Faith("黃歇", 20), Deed.Natives(8), Deed.Mind(-15, "qin")),
                Or("等秦王點頭再走", "楚國的太子留在秦國，等秦王放人", Deed.Mind(10, "qin"), Deed.Natives(-10))),
            /* ---- 魏 ---- */
            T("anyi", "安邑歸秦", "wei", 285, 283, "《史記．秦本紀》").If((w, r) => Alive(w, "qin") && Ours(w, r, "安邑") && w.NoCede(r, "qin", At(w, "安邑").Place) == null && (w.AtWar(r, "qin") ? w.Hostile(r, "qin") : w.Regard("qin", r) < 0)).Say(
                "秦軍年年來打河內。安邑是從前的都城，可是早就孤零零地伸在秦國旁邊。秦國派人來說：把安邑交出來，就讓魏國安靜幾年；城裡的百姓想走，可以帶走。",
                Did("獻出安邑，百姓遷去大梁", "魏國把安邑獻給秦國，換幾年太平", Deed.FolkAt(Hold("大梁"), 500), Deed.Mood(-4), Ceded(Hold("安邑"), "qin")).Asked("qin", "魏國想把安邑獻給秦國，換幾年太平"),
                Or("河東是祖宗的地，守住", "秦國來要安邑，魏國不給，加緊修城", Deed.Gold(-.3), Deed.Walls(1), Deed.Mood(5), Deed.Mind(-10, "qin"))),
            T("fanju", "范雎受辱", "wei", 279, 271, "《史記．范雎蔡澤列傳》").If((w, r) => Serve(w, r, "須賈") && w.Living("魏齊") && w.Unserved("范雎") && Alive(w, "qin")).Say(
                "須賈出使齊國，帶著門客范雎。齊王聽說范雎口才好，送他金子和酒，他不敢收。須賈以為他把魏國的機密賣給了齊國，回來告訴了魏齊。",
                Did("打一頓，丟進廁所", "范雎被打得半死，改名換姓逃去秦國", Flees("范雎", "qin", 80), Deed.Faith("須賈", 10), Deed.Faith("魏齊", 10)),
                Or("查清楚再說，留他做事", "魏國查明范雎沒有賣國，留他做事", Deed.Gold(-.1), Deed.Come("范雎", 60), Deed.Faith("須賈", -20), Deed.Faith("魏齊", -15))),
            T("fuel", "抱薪救火", "wei", 275, 271, "《史記．魏世家》").If((w, r) => w.Living("蘇代") && w.Living("段干子") && w.Hostile(r, "qin") && Edge(w, r) != null).Say(
                "打了敗仗，段干子主張割地給秦國講和。蘇代說：想要官印的是段干子，想要土地的是秦國。拿土地去討好秦國，就像抱著柴去救火，柴沒有燒完，火不會熄。",
                Did("道理是對，可是事情已經定了", "魏國割地給秦國求和", Ceded(Edge, "qin")).Asked("qin", "魏國想割地給秦國求和"),
                Or("一寸都不割", "魏王聽了蘇代的話，不肯割地給秦國", Deed.Mood(8), Deed.Mind(8, "zhao", "han"))),
            T("seal", "竊符救趙", "wei", 260, 257, "《史記．魏公子列傳》").If((w, r) => Serve(w, r, "信陵君", "晉鄙") && w.Living("平原君") && w.Hostile("qin", "zhao") && Free(w, r, "qin") && Calm(w, r, "zhao") && AtHandan(w, r).Length > 0, true).Say(
                "秦軍打進趙國，平原君一封接一封地寫信來求救。魏王派晉鄙帶十萬人去，秦王放話說：誰敢救趙，打完趙國就打誰。魏王怕了。信陵君怎麼勸都沒有用，帶著門客要自己去和秦軍拚命。",
                Did("叫晉鄙停在鄴城觀望", "信陵君偷了兵符，殺晉鄙，領兵救趙", ToWar("qin"), Repelled(AtHandan, 25, "趙國境內的秦軍", "敗給信陵君，退回自己的城"), Deed.Slain("晉鄙", "被鐵椎打死"), Turned("信陵君", "zhao", 80), Deed.Mind(35, "zhao")),
                Or("不用偷，光明正大去救", "魏國出兵救趙，向秦國開戰", ToWar("qin"), Deed.Faith("信陵君", 20), Deed.Mind(25, "zhao")),
                Or("不救，把兵符收好", "趙國向魏國求救，魏王不敢出兵", Deed.Faith("信陵君", -30), Deed.Mind(-25, "zhao"), Deed.Mind(10, "qin"))),
            /* ---- 韓 ---- */
            T("kaifeng", "暴鳶救魏", "han", 276, 274, "《史記．韓世家》").If((w, r) => Serve(w, r, "暴鳶") && w.Hostile("qin", "wei") && Free(w, r, "qin")).Say(
                "秦國攻打魏國，魏國來求救。暴鳶說：魏國倒了，下一個就是我們。可是秦國離新鄭也很近。",
                Did("派暴鳶去救", "暴鳶領韓軍救魏，和秦國開戰", ToWar("qin"), Deed.Mind(30, "wei"), Deed.Others(4)),
                Or("自己都顧不了，不去", "魏國向韓國求救，韓國沒有出兵", Deed.Mind(-15, "wei"), Deed.Mind(8, "qin"))),
            T("errand", "冠蓋相望", "han", 274, 268, "《史記．韓世家》").If((w, r) => Serve(w, r, "陳筮") && Calm(w, r, "qin") && Bully(w, r) != null).Say(
                (w, r) => $"{(Bully(w, r) is string o ? Lords.Name(o) : "敵國")}來攻打韓國。去秦國求救的使者一個接一個，車蓋都連在一起，秦國就是不出兵。有人對陳筮說：事情太急了，先生雖然病著，還是請走一趟。",
                Did("請陳筮抱病去一趟", "陳筮抱病出使，說動秦國出兵救韓", Deed.Gold(-.15), Joins("qin", Bully), Deed.Faith("陳筮", 15)).Asked("qin", "陳筮抱病出使，向秦國求救"),
                Or("求人不如求和", "韓國等不到秦國的救兵，派人求和", When((w, r) => Bully(w, r) is string o ? Deed.Truce(o) : null)),
                Or("靠自己守", "秦國遲遲不救，韓國靠自己死守", Deed.Mood(5))),
            T("raid", "從秦伐燕", "han", 273, 271, "《史記．秦本紀》《韓世家》").If((w, r) => w.Player != "qin" && w.Hostile("qin", "yan") && Free(w, r, "yan") && Calm(w, r, "qin")).Say(
                "秦國和燕國開戰了，邀韓、魏、楚一起去打燕國。燕國在最北邊，和韓國一點仇也沒有，可是不去，就得罪秦國。",
                Did("派一支兵跟著去", "韓國跟著秦國去打燕國", ToWar("yan"), Deed.Mind(12, "qin", "wei", "chu")),
                Or("太遠了，不去", "秦國邀韓國一起打燕國，韓國推掉了", Deed.Mind(-10, "qin"), Deed.Mind(15, "yan"))),
            T("fengting", "馮亭獻上黨", "han", 264, 260, "《戰國策．趙策一》").If((w, r) => r == w.Player && w.Living("馮亭") && Ours(w, r, "上黨") && w.Hostile(r, "qin") && CutOff(w) && Calm(w, r, "zhao") && w.NoCede(r, "zhao", At(w, "上黨").Place) == null, true).Say(
                "秦軍切斷了上黨和新鄭之間的路，上黨守不住了。本來說好割給秦國，可是郡守馮亭派人來說：百姓都不想當秦國人，情願歸趙國。趙國收下，秦國一定去打他們，到時候韓、趙就是一邊的了。",
                Did("讓馮亭把上黨獻給趙國", "馮亭把上黨獻給趙國，秦國去打趙國", Ceded(Hold("上黨"), "zhao"), Joins("zhao", "qin"), Deed.Mind(30, "zhao")),
                Or("照約定割給秦國", "韓國把上黨割給秦國求和", Ceded(Hold("上黨"), "qin")),
                Or("不給，守到最後一個人", "上黨的路斷了，韓國還是不肯放手", Deed.MoodAt(Hold("上黨"), 15), Deed.Mood(5))),
            /* ---- 趙 ---- */
            T("bi", "完璧歸趙", "zhao", 284, 281, "《史記．廉頗藺相如列傳》").If((w, r) => Calm(w, r, "qin") && Near(w, r, "藺相如")).Say(
                "趙王得到和氏璧，秦王說願意拿十五座城來換。給了璧，怕拿不到城；不給，又怕秦軍打過來。有人推薦藺相如，他說：城給了趙國，璧就留在秦國；城不給，我把璧完好地帶回來。",
                Did("派藺相如帶璧去", "藺相如帶璧去秦國，又完好地帶回來", Deed.Come("藺相如", 80), Deed.Mood(5), Deed.Mind(-8, "qin")),
                Or("一塊石頭而已，送給秦王", "趙王把和氏璧送給秦王，城沒有拿到", Deed.Gold(-.25), Deed.Mood(-4), Deed.Mind(18, "qin")),
                Or("不給，也不派人去", "秦王要和氏璧，趙王沒有理他", Deed.Mind(-15, "qin"))),
            T("mianchi", "澠池之會", "zhao", 280, 277, "《史記．廉頗藺相如列傳》").If((w, r) => Serve(w, r, "藺相如") && w.Living("廉頗") && Alive(w, "qin") && "qin" != w.Player && (Calm(w, r, "qin") || w.Hostile(r, "qin"))).Say(
                "秦王約趙王到澠池喝酒講和。趙王怕去了回不來。廉頗和藺相如說：不去，就顯得趙國又弱又膽小。",
                Did("去，讓藺相如跟著", "秦、趙在澠池相會，藺相如不讓秦王佔便宜", Deed.Truce("qin"), Deed.Faith("藺相如", 10), Deed.Mood(5)),
                Or("太危險，不去", "秦王約在澠池相會，趙王不敢去", Deed.Mind(-15, "qin"), Deed.Others(-4))),
            T("thorns", "負荊請罪", "zhao", 279, 274, "《史記．廉頗藺相如列傳》").If((w, r) => Serve(w, r, "廉頗", "藺相如")).Say(
                "藺相如的位子排到廉頗前面。廉頗說：我攻城野戰，他只動一張嘴，遇到他一定要給他難看。藺相如處處躲著他，對門客說：秦國不敢來打，就是因為有我們兩個在。",
                Did("不用管，他們自己會想通", "廉頗背著荊條去請罪，和藺相如成了生死之交", Deed.Faith("廉頗", 15), Deed.Faith("藺相如", 15), Deed.Others(4, "廉頗", "藺相如")),
                Or("把藺相如的位子降下來", "趙王降了藺相如的位子，讓廉頗消氣", Deed.Faith("廉頗", 25), Deed.Faith("藺相如", -30)),
                Or("責備廉頗不懂事", "趙王當眾責備廉頗，廉頗很不服氣", Deed.Faith("廉頗", -30), Deed.Faith("藺相如", 25))),
            T("stewards", "奉公如法", "zhao", 282, 272, "《史記．廉頗藺相如列傳》").If((w, r) => Serve(w, r, "平原君") && Near(w, r, "趙奢")).Say(
                "平原君家不肯繳田租，管收租的趙奢依法殺了他家九個管事的。平原君要殺他，趙奢說：你家不守法，法就壞了；法壞了，國家就弱了，那時候你還能有這些富貴嗎？",
                Did("讓趙奢去管全國的賦稅", "趙王讓趙奢管全國賦稅，百姓富足，國庫充實", Deed.Come("趙奢", 80), Deed.Gold(.4), Deed.Mood(5)),
                Or("給平原君一個面子，不用趙奢", "趙奢得罪了平原君，趙王沒有重用他", Deed.Faith("平原君", 15), Deed.Faith("趙奢", -20), Deed.Mood(-5))),
            T("clam", "鷸蚌相爭", "zhao", 283, 266, "《戰國策．燕策二》").If((w, r) => w.Living("蘇代") && Free(w, r, "yan") && w.Regard("yan", r) < 10).Say(
                "趙國準備打燕國。蘇代來說：我過易水的時候，看見一隻蚌出來曬太陽，鷸啄牠的肉，蚌合起來夾住鷸的嘴，誰也不肯放，漁夫一來就把兩個都抓走了。我怕秦國就是那個漁夫。",
                Did("說得好，不打了", "趙王聽了鷸蚌相爭的故事，不打燕國了", Deed.Both(15, "yan"), Deed.Truce("yan")),
                Or("漁夫還遠，照打", "蘇代勸不住，趙國還是去打燕國", ToWar("yan"), Deed.Mind(6, "qin"), Deed.Others(4))),
            T("eyu", "閼與之戰", "zhao", 272, 266, "《史記．廉頗藺相如列傳》").If((w, r) => Serve(w, r, "趙奢") && w.Living("廉頗") && w.Hostile(r, "qin") && AtYuyu(w, r).Length > 0, true).Say(
                "秦軍圍了閼與。趙王問廉頗能不能救，他說路又遠又險，很難。問趙奢，趙奢說：路遠地險，就像兩隻老鼠在洞裡打架，哪一邊的將軍勇敢，哪一邊就贏。",
                Did("派趙奢去", "趙奢在閼與大破秦軍", Deed.Gold(-.15), Repelled(AtYuyu, 40, "趙、韓境內的秦軍", "被趙奢打敗，退回自己的城"), Honor("趙奢", 40), Deed.Others(5)),
                Or("路遠地險，不救", "秦軍壓境，趙王不敢出兵", Deed.Mood(-5), Deed.Mind(-10, "han"))),
            T("dowager", "觸龍說趙太后", "zhao", 265, 264, "《戰國策．趙策四》").If((w, r) => w.Living("觸龍") && w.Hostile(r, "qin") && Calm(w, r, "qi") && w.NoJoin("qi", r, "qin") == null).Say(
                "秦軍攻得很急。齊國說：要長安君去當人質，才肯出兵。太后捨不得小兒子，誰勸就要吐誰口水。觸龍慢慢走進來說：父母疼孩子，就要替他想得遠。長安君不替國家立點功，將來靠什麼站得住？",
                Did("送長安君去齊國", "長安君去齊國當人質，齊國出兵", Joins("qi", "qin"), Deed.Mind(20, "qi"), Deed.Others(6)).Asked("qi", "趙國送長安君來當人質，請齊國出兵"),
                Or("誰再提這件事就趕出去", "趙太后捨不得長安君，齊國沒有出兵", Deed.Mind(-10, "qi"), Deed.Mood(-4))),
            T("gift", "上黨歸趙", "zhao", 264, 260, "《史記．趙世家》《戰國策．趙策一》").If((w, r) => w.Player != "han" && w.Living("馮亭") && w.Living("平原君") && Ours(w, "han", "上黨") && w.Hostile("qin", "han") && CutOff(w) && Calm(w, r, "han") && Free(w, r, "qin") && w.NoCede("han", r, At(w, "上黨").Place) == null, true).Say(
                "韓國的上黨被秦軍切斷了。郡守馮亭派人來說：百姓都不想當秦國人，情願歸趙國。平陽君說：平白得來的好處是大禍，秦國出了力，好處卻給我們，他們不會罷休。平原君說：白白拿一大塊地，怎麼能不要？",
                Did("收下", "趙國收下韓國的上黨，秦國大怒", Given("上黨"), Brought("馮亭", "han", 75), ToWar("qin")),
                Or("平白得來的是禍，不要", "韓國要獻上黨，趙王不敢收", Deed.Mind(8, "han"), Deed.Mind(10, "qin"))),
            T("paper", "紙上談兵", "zhao", 264, 258, "《史記．廉頗藺相如列傳》").If((w, r) => Serve(w, r, "廉頗", "趙括") && w.HostOf(w.Who("廉頗")) != null && w.Hostile(r, "qin")).Say(
                "廉頗一直守著不打，糧食一天天吃掉。秦國派人傳話：秦國誰都不怕，只怕趙括當將軍。趙括的母親卻說：他父親說過，打仗是要命的事，這孩子說得太輕鬆了，千萬不要用他。",
                Did("換趙括去打", "趙王中了反間計，換趙括代替廉頗", Instead("廉頗", "趙括"), Deed.Faith("廉頗", -30), Deed.Grain(.35)),
                Or("照用廉頗，繼續守", "有人勸趙王換掉廉頗，趙王不聽", Deed.Faith("廉頗", 20), Deed.Grain(-.25)),
                Or("照用廉頗，糧食讓他自己想辦法", "趙王不換廉頗，也不多給糧食", Deed.Faith("廉頗", -10))),
            T("awl", "毛遂自薦", "zhao", 259, 257, "《史記．平原君虞卿列傳》").If((w, r) => w.Living("平原君") && w.Hostile(r, "qin") && Calm(w, r, "chu") && w.NoJoin("chu", r, "qin") == null && Near(w, r, "毛遂")).Say(
                "平原君要去楚國求救，挑二十個門客，還差一個。毛遂說：帶我去。平原君說：有本事的人像錐子放在袋子裡，馬上就露出來，先生來了三年，我沒聽說過。毛遂說：我今天才請你把我放進袋子裡。",
                Did("讓他跟去", "毛遂按著劍上前，說動楚王出兵救趙", Deed.Come("毛遂", 80), Joins("chu", "qin"), Deed.Mind(15, "chu")).Asked("chu", "毛遂按著劍上前，向楚王求救"),
                Or("不差他一個", "毛遂推薦自己，平原君沒有帶他去")),
            /* ---- 秦 ---- */
            T("ganquan", "誘殺義渠王", "qin", 275, 268, "《史記．匈奴列傳》").If((w, r) => !w.Of("yiqu").Dead && !w.TownsOf("yiqu").Any(w.Besieged)).Say(
                "義渠王和宣太后相好多年，還生了兩個兒子。可是只要義渠還在，秦國往東邊打的時候，背後就有人。太后說：請他到甘泉宮來，我來動手。",
                Did("在甘泉宮殺了他，接著出兵", "宣太后在甘泉宮殺了義渠王，秦國滅義渠", Deed.Gold(-.2), Deed.Trust(-10), Annexed("yiqu")),
                Or("留著這門親，西邊安安靜靜", "宣太后留著義渠王，西邊沒有打仗", Deed.Mood(3))),
            T("libing", "鑿離堆", "qin", 277, 258, "《史記．河渠書》《華陽國志．蜀志》").If((w, r) => Ours(w, r, "成都") && !w.Besieged(At(w, "成都")) && Near(w, r, "李冰")).Say(
                "岷江年年淹水，水一退又鬧旱災。李冰沿著江走了一趟，說：把離堆鑿開，讓江水分成兩條，水大的時候排得掉，水小的時候引得進來，成都的田就再也不怕了。",
                Did("鑿開離堆，引水灌田", "李冰鑿開離堆，成都的田不再怕水旱", Deed.Gold(-.25), Deed.Come("李冰", 80), Deed.Grain(.6), Deed.FolkAt(Hold("成都"), 500), Tilled("成都", 2), Deed.MoodAt(Hold("成都"), 20)),
                Or("工程太大，不做", "李冰想鑿開離堆，秦王嫌工程太大")),
            T("far", "遠交近攻", "qin", 270, 266, "《史記．范雎蔡澤列傳》").If((w, r) => Near(w, r, "范雎")).Say(
                "范雎見到秦王，說：越過韓、魏去打齊國，打贏了也守不住那塊地。不如和遠的交朋友，打近的。得一寸，就是大王的一寸；得一尺，就是大王的一尺。",
                Did("拜他做客卿，照他說的辦", "范雎獻上遠交近攻，秦王拜他做客卿", Deed.Come("范雎", 85), Deed.Mind(12, "qi", "yan", "chu"), Deed.Mind(-12, "han", "wei")),
                Or("照穰侯的辦法，先打齊國", "范雎勸秦王遠交近攻，秦王沒有採用", Deed.Mind(-15, "qi"), Deed.Faith("魏冉", 10), Deed.Faith("范雎", -25))),
            T("four", "逐四貴", "qin", 266, 263, "《史記．范雎蔡澤列傳》").If((w, r) => Serve(w, r, "范雎") && Lords4.Count(n => w.Aide(r, n) != null) >= 2).Say(
                "范雎對秦王說：我在東邊的時候，只聽說秦國有太后、穰侯、華陽君、涇陽君、高陵君，沒聽說有大王。樹上的果子太多，會壓斷樹枝；臣子的家太富，會壓倒君王。",
                Did("把他們都趕出關去", "秦王把太后的親信都趕出關，拜范雎為相", Deed.Gone("魏冉"), Deed.Gone("羋戎"), Deed.Gone("公子市"), Deed.Gone("公子悝"), Deed.Gold(.6), Deed.Faith("范雎", 25)),
                Or("太后的人動不得", "范雎勸秦王收回大權，秦王不敢動太后的人", Deed.Faith("范雎", -30), Deed.Natives(6))),
            T("duyou", "杜郵賜劍", "qin", 258, 257, "《史記．白起王翦列傳》").If((w, r) => Serve(w, r, "白起", "范雎") && w.Hostile(r, "zhao")).Say(
                "秦王要白起去攻邯鄲，白起說打不下來，推說有病不肯去。邯鄲一直沒有消息，他說：不聽我的話，現在怎麼樣？這話傳到秦王耳朵裡。范雎說：他心裡不服，還有怨言。",
                Did("賜他一把劍", "秦王賜劍給白起，白起在杜郵自殺", Deed.Slain("白起", "在杜郵自殺"), Deed.Faith("范雎", 20), Deed.Mood(-6)),
                Or("讓他養病，不再提這件事", "白起稱病不肯出戰，秦王沒有怪他", Deed.Faith("白起", 15), Deed.Faith("范雎", -20))),
        };
    }
}
