using System;
using System.Collections.Generic;

namespace Zhanguo.Core.Campaign
{
    /// <summary>結局的標題和結語，拿真正的歷史來對照。年代照《史記》，學者另有說法的，取通行的那一個。</summary>
    public static class Epilogue
    {
        private const int One = 221;      // 秦王政統一天下

        /// <summary>這一局怎麼結束的。還沒結束是兩個 null。</summary>
        public static (string Title, string Text) Of(World w)
        {
            string me = w.Player, name = me == "" ? "" : Lords.Name(me);
            int year = w.Year;
            Dictionary<string, (int Year, string How)> Fell = w.Epoch.Fell;
            switch (w.End)
            {
                case Ending.Fallen:
                    return ("亡國", $"{name}國的社稷到此為止。真正的歷史上，{Fell[me].How}。這一局{Apart(year, Fell[me].Year)}。");
                case Ending.Unified:
                    return ("一統天下", $"六國已滅，天下歸{name}。" + (me == "qin" ? $"真正的歷史上，統一天下的也是秦國，不過要等到前 {One} 年，秦王政的時候。這一局{Apart(year, One)}。"
                        : $"真正的歷史上，統一天下的是秦國，那是前 {One} 年的事；{Fell[me].How}。這一局，贏的是{name}國。"));
                case Ending.Hegemon:
                    return ("稱霸", $"{name}國號令諸侯，列國不敢不從，只用了 {Math.Max(1, w.Season / 4)} 年。真正的歷史上，{w.Epoch.Rose[me]}。");
                case Ending.TimeUp:
                    return ("三十年", $"三十年過去，天下還沒有共主。{name}國有 {Count(w, me)} 城，排第 {w.Ranking().IndexOf(me) + 1}。真正的歷史上，{w.Epoch.Then[me]}。");
                default:
                    return (null, null);
            }
        }

        private static int Count(World w, string realm) { int n = 0; foreach (Town t in w.TownsOf(realm)) n++; return n; }

        /// <summary>這一局是前 now 年，真正的歷史是前 then 年。</summary>
        private static string Apart(int now, int then) => now > then ? $"早了 {now - then} 年" : now < then ? $"晚了 {then - now} 年" : "剛好同一年";
    }
}
