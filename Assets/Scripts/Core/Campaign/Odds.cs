using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core.Campaign
{
    /// <summary>
    /// 自動結算：先算勝率，再擲骰子決定勝負和剩下多少人。
    /// 數字是讓電腦名將真的對打 2,504 場量出來的；接戰規則改過以後，又用 2,020 場新的對打驗過還準。戰鬥規則再改就要重量（tools/campaign 的 odds、check）。
    /// </summary>
    public static class Odds
    {
        /// <summary>滿編一隊的戰力，和仗打贏時這兵種剩得多不多（1 是平均）。</summary>
        private static readonly Dictionary<string, (double Might, double Lasts)> Of = new Dictionary<string, (double, double)>
        {
            ["ji"] = (167, 1.13), ["dao"] = (108, .75), ["dun"] = (97, 1.08), ["nu"] = (197, 1.06), ["qi"] = (114, .59), ["che"] = (185, 1.01), ["jiji"] = (187, 1.27),
            ["wuzu"] = (243, 1.44), ["ruishi"] = (195, 1.09), ["xijia"] = (116, 1.25), ["jinnu"] = (194, 1.27), ["beidi"] = (213, 1.16), ["qishe"] = (185, .99),
        };
        /// <summary>親衛一人的戰力。</summary>
        internal const double GuardMight = 4.9;
        private const double Steep = 14.6, Climb = 8;      // 戰力差多少就穩贏：野戰、攻有牆的城（牆前的勝負比較說不準）

        /// <summary>這一方有多能打。和軍費不同：同樣的錢，各兵種的用處差很多。</summary>
        public static double Might(Side s) => s.Troops.Sum(t => Of[t.Type].Might * s.Up(t) / t.Full) + s.Guard * GuardMight;

        internal static double Might(string type) => Of[type].Might;
        /// <summary>開戰士氣少一點，戰力少幾成：少二十點，同樣的兵勝率三成三（戰鬥那邊量的）。</summary>
        private const double Gloom = .0024;

        /// <summary>晚到的援軍，戰力算幾成。</summary>
        internal const double LateShare = .85;

        /// <summary>主將的統率和特性讓這一方的戰力變成幾倍，裨將是 1。i 是第幾方，0 是動手的；wall 不是 1 就是強攻。</summary>
        public static double Edge(Side s, int i, double wall)
        {
            return 1 + Lift(s, i, wall) + s.Drill - s.Low * Gloom;
        }

        /// <summary>主將的統率和特性讓戰力多幾成。</summary>
        public static double Lift(Side s, int i, double wall) => s.Hero == null ? 0 : Hero.Might(s.Hero.Skill[Hero.Lead]) + Knack(s, i, wall);

        /// <summary>主將的特性讓戰力多幾成。</summary>
        internal static double Knack(Side s, int i, double wall)
        {
            Trait t = s.Hero?.Trait ?? Trait.None;
            return (t == Trait.Rush && i == 0 || t == Trait.Hold && i == 1 || t == Trait.Ruse && wall == 1 ? .02 : 0);
        }

        /// <summary>這支軍隊換這個人帶，戰力比裨將帶多幾成。親衛算滿編，特性不算。</summary>
        public static double Better(Host a, Hero h)
        {
            double troops = a.Troops.Sum(t => Of[t.Type].Might * t.N / t.Full);
            double With(int valor) => troops + World.GuardMost(valor) * GuardMight;
            return With(h.Skill[Hero.Valor]) * (1 + Hero.Might(h.Skill[Hero.Lead])) / With(Hero.Plain) - 1;
        }

        /// <summary>爬得上城牆的兵種：不騎馬、不駕車的。</summary>
        public static bool Climbs(UnitType t) => !t.Cav && !t.Big;

        /// <summary>有牆的時候攻方使得上多少力：梯子和衝車要步兵推、步兵爬，車騎要等城門開了才進得去，超過步兵一半的那些幫不上忙。</summary>
        private static double Reach(Side s)
        {
            double Of(Func<UnitType, bool> kind) => s.Troops.Where(t => kind(Units.Types[t.Type])).Sum(t => Might(t.Type) * s.Up(t) / t.Full);
            double foot = Of(Climbs);
            return foot <= 0 ? 0 : Might(s) - Math.Max(0, Of(t => t.Cav || t.Big) - foot / 2);
        }

        /// <summary>a 打贏 b 的機會，0 到 1。wall 是城牆讓 b 的戰力變成幾倍。</summary>
        public static double Chance(Side a, Side b, double wall = 1) => 1 / (1 + Math.Exp(-Lead(a, b, wall)));
        public static double Chance(Clash c) => Chance(c.Sides[0], c.Sides[1], c.Wall);

        /// <summary>城牆讓守方的戰力變成幾倍；攻方主將善攻城，效果少三成。</summary>
        public static double Worth(Side a, double wall) => a.Hero?.Trait == Trait.Breach ? 1 + (wall - 1) * .7 : wall;

        private static double Lead(Side a, Side b, double wall)
        {
            double climb = Worth(a, wall);
            bool high = wall > World.Rampart[0];
            double Force(Side s, int i) => s == null ? 0 : Math.Max(1, high && i == 0 ? Reach(s) : Might(s)) * Edge(s, i, wall);
            return (high ? Climb : Steep) * Math.Log((Force(a, 0) + LateShare * Force(a.Aid, 0)) / (Force(b, 1) * climb + LateShare * Force(b.Aid, 1)));      // 援軍都從城外來，靠不到牆
        }

        public static Outcome Roll(Clash c, Dice d)
        {
            double lead = Lead(c.Sides[0], c.Sides[1], c.Wall);
            bool won = d.Next() < 1 / (1 + Math.Exp(-lead));
            double edge = won ? lead : -lead;      // 贏得越輕鬆，剩得越多
            var o = new Outcome { Won = won };
            for (int s = 0; s < 4; s++)
            {
                if (!(c.Army(s) is Side side)) continue;
                bool up = s % 2 == 0 == won;
                double keep = up ? .36 + .5 * (1 - Math.Exp(-Math.Max(0, edge) / 5.5)) : .14, luck = .8 + .4 * d.Next();
                int Rest(int n, double k) => (int)Math.Round(n * M.Clamp(k * luck * (.75 + .5 * d.Next()), 0, 1));
                o.Left[s] = side.Troops.Select(t => Rest(side.Up(t), keep * Of[t.Type].Lasts)).ToArray();
                o.Guard[s] = Rest(side.Guard, up ? .9 : .54);
                o.LeadAlive[s] = d.Next() < (up ? .95 : .67);
            }
            return o;
        }
    }
}
