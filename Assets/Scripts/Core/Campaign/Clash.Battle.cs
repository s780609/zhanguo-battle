using System;
using System.Linq;

namespace Zhanguo.Core.Campaign
{
    /// <summary>接上戰場：把兩軍排好陣，打完再把傷亡讀回來。</summary>
    public sealed partial class Clash
    {
        /// <summary>沒有名字的主將。</summary>
        public const string Nameless = "裨將";

        /// <summary>我方永遠是戰場的第 0 邊；玩家是被打的一方時兩邊對調。</summary>
        private int Mine(string player) => Sides[1].Realm == player ? 1 : 0;

        /// <summary>戰場上還沒有主將的統率和特性，先用多帶幾名親衛代替：戰力該多多少，就多幾個人。打完就散了，不算進軍隊。</summary>
        public int Extra(int side) => (int)Math.Round(Odds.Might(Sides[side]) * (Odds.Edge(Sides[side], side, Wall) - 1) / Odds.GuardMight);

        public Scenario Open(string player, Skill skill)
        {
            int mine = Mine(player);
            Side me = Sides[mine], foe = Sides[1 - mine];
            string a = Lords.Look(me.Realm, foe.Realm), b = Lords.Look(foe.Realm, a);
            ArmyPlan Plan(Side s, string look, int side) => Army.Deploy(look, side, s.Troops.Select(t => (t.Id, t.Type, s.Up(t))).ToList(), s.General ?? Nameless, s.Guard + Extra(side == 0 ? mine : 1 - mine));
            return new Scenario
            {
                Field = true, Map = Map.Of(Field), Budget = 1500, Skill = skill, Names = new[] { Lords.Name(me.Realm), Lords.Name(foe.Realm) }, States = new[] { a, b },
                Bounds = new Bounds2(-Map.FieldX, Map.FieldX, -Map.FieldZ, Map.FieldZ), Armies = new[] { Plan(me, a, 0), Plan(foe, b, 1) },
            };
        }

        public Outcome Read(Battle w, string player)
        {
            int mine = Mine(player);
            var o = new Outcome { Won = w.Won == (mine == 0), Left = new int[2][], Guard = new int[2], LeadAlive = new bool[2] };
            for (int s = 0; s < 2; s++)
            {
                int side = s == mine ? 0 : 1;
                var all = w.Result(side);
                UnitResult lead = all.First(u => u.General != null);
                o.Left[s] = Sides[s].Troops.Select(t => all.First(u => u.General == null && u.Id == t.Id).Left).ToArray();
                o.Guard[s] = Math.Min(Sides[s].Guard, (int)Math.Round(lead.Left * Sides[s].Guard / (double)Math.Max(1, Sides[s].Guard + Extra(s)))); o.LeadAlive[s] = lead.GeneralAlive;
                o.Fled |= w.Fled(side);
            }
            return o;
        }
    }
}
