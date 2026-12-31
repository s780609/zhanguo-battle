using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core.Campaign
{
    /// <summary>
    /// 自動結算：先算勝率，再擲骰子決定勝負和剩下多少人。
    /// 數字是讓電腦名將真的對打 950 場量出來的（tools/campaign 的 odds）。戰鬥規則改了就要重量。
    /// </summary>
    public static class Odds
    {
        /// <summary>滿編一隊的戰力，和仗打贏時這兵種剩得多不多（1 是平均）。</summary>
        private static readonly Dictionary<string, (double Might, double Lasts)> Of = new Dictionary<string, (double, double)>
        {
            ["ji"] = (152, 1.12), ["dao"] = (119, .69), ["dun"] = (104, 1.05), ["nu"] = (210, 1.05), ["qi"] = (104, .61), ["che"] = (189, .97), ["jiji"] = (171, 1.21),
            ["wuzu"] = (262, 1.44), ["ruishi"] = (175, 1.07), ["xijia"] = (131, 1.21), ["jinnu"] = (172, 1.23), ["beidi"] = (232, 1.05), ["qishe"] = (216, .89),
        };
        private const double GuardMight = 4.7, Steep = 12.4;      // 親衛一人的戰力；戰力差多少就穩贏

        /// <summary>這一方有多能打。和軍費不同：同樣的錢，各兵種的用處差很多。</summary>
        public static double Might(Side s) => s.Troops.Sum(t => Of[t.Type].Might * t.N / t.Full) + s.Guard * GuardMight;

        /// <summary>a 打贏 b 的機會，0 到 1。wall 是城牆讓 b 的戰力變成幾倍。</summary>
        public static double Chance(Side a, Side b, double wall = 1) => 1 / (1 + Math.Exp(-Lead(a, b, wall)));
        public static double Chance(Clash c) => Chance(c.Sides[0], c.Sides[1], c.Wall);

        private static double Lead(Side a, Side b, double wall) => Steep * Math.Log(Math.Max(1, Might(a)) / (Math.Max(1, Might(b)) * wall));

        public static Outcome Roll(Clash c, Dice d)
        {
            double lead = Lead(c.Sides[0], c.Sides[1], c.Wall);
            bool won = d.Next() < 1 / (1 + Math.Exp(-lead));
            double edge = won ? lead : -lead;      // 贏得越輕鬆，剩得越多
            var o = new Outcome { Won = won, Left = new int[2][], Guard = new int[2], LeadAlive = new bool[2] };
            for (int s = 0; s < 2; s++)
            {
                bool up = s == 0 == won;
                double keep = up ? .36 + .5 * (1 - Math.Exp(-Math.Max(0, edge) / 5.5)) : .14, luck = .8 + .4 * d.Next();
                int Rest(int n, double k) => (int)Math.Round(n * M.Clamp(k * luck * (.75 + .5 * d.Next()), 0, 1));
                o.Left[s] = c.Sides[s].Troops.Select(t => Rest(t.N, keep * Of[t.Type].Lasts)).ToArray();
                o.Guard[s] = Rest(c.Sides[s].Guard, up ? .9 : .54);
                o.LeadAlive[s] = d.Next() < (up ? .95 : .67);
            }
            return o;
        }
    }
}
