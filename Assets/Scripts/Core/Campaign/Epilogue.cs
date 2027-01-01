using System;
using System.Collections.Generic;

namespace Zhanguo.Core.Campaign
{
    /// <summary>結局的標題和結語，拿真正的歷史來對照。年代照《史記》，學者另有說法的，取通行的那一個。</summary>
    public static class Epilogue
    {
        private const int One = 221;      // 秦王政統一天下

        /// <summary>真正的歷史上，這一國後來怎麼亡的、在前幾年。</summary>
        private static readonly Dictionary<string, (int Year, string How)> Fell = new Dictionary<string, (int, string)>
        {
            ["han"] = (230, "韓國靠申不害撐了十五年，後來夾在大國中間年年割地，前 230 年第一個被秦國滅掉"),
            ["zhao"] = (228, "趙國靠胡服騎射強了一陣子，長平一敗以後再也站不起來，前 228 年邯鄲被秦軍攻破"),
            ["wei"] = (225, "魏國敗在馬陵以後一天不如一天，前 225 年秦軍挖開黃河淹了大梁"),
            ["chu"] = (223, "楚國的地方最大，前 223 年還是被王翦的六十萬大軍滅掉"),
            ["yan"] = (222, "燕國靠樂毅打下過齊國七十多座城，前 222 年也被秦國滅掉"),
            ["qi"] = (221, "齊國到最後都不肯幫別國，前 221 年秦軍一到就投降了"),
            ["qin"] = (206, "秦國在前 221 年滅掉六國，到了前 206 年才亡"),
        };

        /// <summary>真正的歷史上，這一國最強的時候怎麼樣。</summary>
        private static readonly Dictionary<string, string> Rose = new Dictionary<string, string>
        {
            ["qin"] = "秦國到前 325 年才稱王，張儀、司馬錯、白起一代一代往東打，前 221 年才統一天下",
            ["chu"] = "楚國在前 333 年打敗齊國，地方之大沒有人比得上，前 278 年郢都卻被白起攻破",
            ["qi"] = "齊國在馬陵打敗魏國，前 334 年和魏王互相稱王，前 284 年卻被五國聯軍打得只剩兩座城",
            ["yan"] = "燕國在前 314 年差點被齊國滅掉，燕昭王招賢養士將近三十年，才在前 284 年打下齊國七十多座城",
            ["zhao"] = "趙國等到前 307 年胡服騎射才強起來，前 260 年長平一戰，卻死了四十多萬人",
            ["wei"] = "魏國本來是最強的一國，前 341 年敗在馬陵，前 330 年又把河西獻給秦國，從此不再是霸主",
            ["han"] = "韓國最好的日子是申不害當相的十五年，沒有人敢來打；前 337 年他一死，就再也沒有強過",
        };

        /// <summary>真正的歷史上，三十年後這一國是什麼樣子。</summary>
        private static readonly Dictionary<string, string> Then = new Dictionary<string, string>
        {
            ["qin"] = "前 320 年的秦國已經稱王，拿到了河西和上郡，張儀正一國一國地拆散合縱",
            ["chu"] = "前 320 年的楚國剛從魏國手上拿了八座城，再過幾年，楚懷王就會被張儀用六百里地騙得團團轉",
            ["qi"] = "前 320 年前後齊宣王即位，稷下養了上千名學士，是齊國最熱鬧的時候",
            ["yan"] = "前 320 年燕王噲剛即位，沒幾年就把國家讓給相國子之，引來一場大亂",
            ["zhao"] = "前 320 年趙武靈王在位，還要再過十三年，才開始胡服騎射",
            ["wei"] = "前 320 年的魏國已經丟了河西和上郡，馬陵一敗以後再也沒有恢復",
            ["han"] = "前 320 年的韓國夾在秦、楚、魏中間，申不害死後，再也沒有出過那樣的相國",
        };

        /// <summary>這一局怎麼結束的。還沒結束是兩個 null。</summary>
        public static (string Title, string Text) Of(World w)
        {
            string me = w.Player, name = me == "" ? "" : Lords.Name(me);
            int year = 350 - w.Season / 4;
            switch (w.End)
            {
                case Ending.Fallen:
                    return ("亡國", $"{name}國的社稷到此為止。真正的歷史上，{Fell[me].How}。這一局{Apart(year, Fell[me].Year)}。");
                case Ending.Unified:
                    return ("一統天下", $"六國已滅，天下歸{name}。" + (me == "qin" ? $"真正的歷史上，統一天下的也是秦國，不過要等到前 {One} 年，秦王政的時候。這一局{Apart(year, One)}。"
                        : $"真正的歷史上，統一天下的是秦國，那是前 {One} 年的事；{Fell[me].How}。這一局，贏的是{name}國。"));
                case Ending.Hegemon:
                    return ("稱霸", $"{name}國號令諸侯，列國不敢不從，只用了 {Math.Max(1, w.Season / 4)} 年。真正的歷史上，{Rose[me]}。");
                case Ending.TimeUp:
                    return ("三十年", $"三十年過去，天下還沒有共主。{name}國有 {Count(w, me)} 城，排第 {w.Ranking().IndexOf(me) + 1}。真正的歷史上，{Then[me]}。");
                default:
                    return (null, null);
            }
        }

        private static int Count(World w, string realm) { int n = 0; foreach (Town t in w.TownsOf(realm)) n++; return n; }

        /// <summary>這一局是前 now 年，真正的歷史是前 then 年。</summary>
        private static string Apart(int now, int then) => now > then ? $"早了 {now - then} 年" : now < then ? $"晚了 {then - now} 年" : "剛好同一年";
    }
}
