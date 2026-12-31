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

        /// <summary>多或少 n 份糧值多少：裝不下的只能賣掉，不夠吃到秋收的要花錢買。</summary>
        internal static double Eats(World w, string realm, int n)
        {
            Realm r = w.Of(realm);
            if (n > 0) { int fits = Math.Min(n, Math.Max(0, w.Barn(realm) - r.Grain)); return fits * .8 + (n - fits) * .4; }
            int need = w.EatOf(realm) * ((World.Autumn - w.Season % 4 + 4) % 4);
            return 1.5 * n - 1.5 * Math.Min(-n, Math.Max(0, need - (r.Grain + n)));
        }
    }
}
