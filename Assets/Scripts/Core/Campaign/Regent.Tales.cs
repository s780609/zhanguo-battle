using System;
using System.Linq;

namespace Zhanguo.Core.Campaign
{
    /// <summary>電腦遇到史事和天災怎麼選：每個選項的結果折成金，加起來最高的那個。</summary>
    public static partial class Regent
    {
        /// <summary>史書上那樣做的，多加這麼多金。</summary>
        private const double Precedent = 60;
        /// <summary>一戶值幾金：八季的田賦。</summary>
        internal const double Hand = .5;

        /// <summary>選第幾個，都付不起是 −1。照亂數現在的狀態加一點那一年的心思，但是不會用掉亂數，所以同一刻再問一次答案一樣。</summary>
        public static int Choose(World w, string realm, Tale t)
        {
            var whim = new Dice(~w.Luck.State);
            double swing = w.Levy(realm, .2), high = double.NegativeInfinity;
            int pick = -1;
            for (int i = 0; i < t.Options.Length; i++)
            {
                double mood = whim.Next();
                if (w.Bar(t.Options[i], realm) != null) continue;
                double sum = t.Options[i].Deeds.Sum(d => d.Worth(w, realm)) + (t.Options[i].Past ? Precedent : 0) + mood * swing;
                if (sum > high) { high = sum; pick = i; }
            }
            return pick;
        }

        /// <summary>這座城的民心多 n 點值多少：收入跟著變，過幾季就淡掉。本來就快鬧盜賊的，怕的是叛變。</summary>
        internal static double Heart(World w, Town t, int n) => n * w.IncomeOf(t) * .02 * (t.Mood + Math.Min(0, n) < World.Unrest + 5 ? 2.5 : 1);

        /// <summary>多或少 n 份糧值多少，算到下一次秋收入倉。</summary>
        internal static double Eats(World w, string realm, int n) => Larder(w, realm, w.Of(realm).Grain + n, Till(w)) - Larder(w, realm, w.Of(realm).Grain, Till(w));
        /// <summary>今年的秋收多或少百分之 percent 值多少，算到明年秋收入倉。</summary>
        internal static double Reaps(World w, string realm, int percent)
        {
            int crop = w.TownsOf(realm).Sum(w.CropOf), had = w.Of(realm).Grain + crop;
            return Larder(w, realm, had + crop * percent / 100, Till(w) + 4) - Larder(w, realm, had, Till(w) + 4);
        }
        /// <summary>還要吃幾季才有秋收入倉。</summary>
        private static int Till(World w) => (World.Autumn - w.Season % 4 + 4) % 4 + 1;
        /// <summary>手上有這麼多糧值多少：要吃的照買價，留著備用的折一半，糧倉裝不下的照賣價。</summary>
        private static double Larder(World w, string realm, int grain, int seasons)
        {
            (double buy, double sell) = World.Grains(w.Of(realm));
            int need = w.EatOf(realm) * seasons, barn = Math.Max(need, w.Barn(realm));
            return Math.Min(grain, need) * buy + Math.Max(0, Math.Min(grain, barn) - need) * (buy + sell) / 2 + Math.Max(0, grain - barn) * sell;
        }
    }
}
