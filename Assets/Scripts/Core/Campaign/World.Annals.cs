using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core.Campaign
{
    /// <summary>某一年春天，各國有幾座城：七國照 States.Order 的順序，最後一個是小國和叛民合計。</summary>
    public sealed class Year
    {
        public int Season;
        public int[] Towns;
    }

    /// <summary>逐年的紀錄、大事年表、玩家的戰績。只記，不影響規則；結局畫面和「各國的興衰」讀這些。</summary>
    public sealed partial class World
    {
        internal const int MostYears = 200, MostEpics = 200;

        /// <summary>開局一筆，之後每年春天一筆。太多了就隔一筆丟一筆，整條曲線還在。</summary>
        public List<Year> Years = new List<Year>();
        /// <summary>大事年表：亡國、復國、攻下都城、滅周、獨大、合縱、稱臣、名將戰死。</summary>
        public List<(int Season, string Text)> Epic = new List<(int, string)>();
        /// <summary>玩家打贏、打輸幾仗，得到、失去幾座城。</summary>
        public int Won, Lost, Took, Gave;
        /// <summary>玩家手下功勞最高的人，死了、走了也算。還沒有人立功是 null。</summary>
        public string Star;
        public int StarMerit;

        /// <summary>現在各國有幾座城。</summary>
        public Year Census()
        {
            var n = new int[States.Order.Length + 1];
            foreach (Town t in Towns) { int k = Array.IndexOf(States.Order, t.Realm); n[k < 0 ? States.Order.Length : k]++; }
            return new Year { Season = Season, Towns = n };
        }

        /// <summary>逐年的紀錄，最後一筆一定是現在的樣子：這個春天記過的，也換成現在的。第一筆是開局，不換。</summary>
        public List<Year> Annals() => Years.Where((y, i) => i == 0 || y.Season != Season).Append(Census()).ToList();

        private void Chronicle()
        {
            Years.Add(Census());
            if (Years.Count > MostYears) Years = Years.Where((y, i) => i % 2 == 0 || i == Years.Count - 1).ToList();
        }

        /// <summary>舊存檔沒有這些紀錄：從讀進來的這一季記起，功勞最高的人看現在還在的。</summary>
        internal void Reopen()
        {
            Chronicle();
            if (Player != "") foreach (Hero h in HeroesOf(Player)) Shine(h);
        }

        /// <summary>大事：和一般的消息一樣說一次，另外寫進年表。</summary>
        private void Mark(string text)
        {
            Tell(text);
            Epic.Add((Season, text));
            if (Epic.Count > MostEpics) Epic.RemoveAt(0);
        }

        /// <summary>玩家的人立了功，看看是不是最高的。</summary>
        private void Shine(Hero h) { if (Ours(h) && h.Merit > StarMerit) { Star = h.Name; StarMerit = h.Merit; } }
    }
}
