using System;
using System.Collections.Generic;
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

        /// <summary>法令和主將的特性，戰場上用多帶幾名親衛代替：戰力該多多少，就多幾個人。打完就散了，不算進軍隊。</summary>
        public int Extra(int side) => (int)Math.Round(Odds.Might(Sides[side]) * (Odds.Knack(Sides[side], side, Wall) + Sides[side].Drill) / Odds.GuardMight);

        /// <summary>沒有城牆的城，百姓拿起傢伙一起守：戰力多到 World.Rampart[0] 倍。編號是負的，打完就回家，不算守軍。</summary>
        private IEnumerable<(int Id, string Type, int N)> People()
        {
            if (Kind != ClashKind.Storm || Level > 0) yield break;
            double more = Odds.Might(Sides[1]) * (Wall - 1);
            // 哪一種少就補哪一種：同一種超過十隊，戰場上排不出名字
            var had = Sides[1].Troops.GroupBy(t => t.Type).ToDictionary(g => g.Key, g => g.Count());
            int Of(string type) => had.TryGetValue(type, out int k) ? k : 0;
            for (int i = 1; i <= Army.MaxUnits; i++)
            {
                string type = Of("ji") <= Of("nu") ? "ji" : "nu"; double one = Odds.Might(type);
                int n = (int)Math.Round(Math.Min(1, more / one) * Army.Foot);
                if (n < 1) yield break;
                yield return (-i, type, n); had[type] = Of(type) + 1;
                more -= one;
            }
        }

        public Scenario Open(string player, Skill skill)
        {
            int mine = Mine(player);
            Side me = Sides[mine], foe = Sides[1 - mine];
            string a = Lords.Look(me.Realm, foe.Realm), b = Lords.Look(foe.Realm, a);
            ArmyPlan Plan(Side s, string look, int side)
            {
                int k = side == 0 ? mine : 1 - mine;
                ArmyPlan p = Army.Deploy(look, side, s.Troops.Select(t => (t.Id, t.Type, s.Up(t))).Concat(k == 1 ? People() : Array.Empty<(int, string, int)>()).ToList(), s.General ?? Nameless, s.Guard + Extra(k));
                foreach (Squad u in p.Units) { u.Spirit = s.Low; if (u.Id < 0) u.Name = "百姓"; }
                Squad lead = p.Units.Last(); lead.Command = s.Hero?.Skill[Hero.Lead] ?? Hero.Plain; lead.Valor = s.Hero?.Skill[Hero.Valor] ?? Hero.Plain;
                return p;
            }
            var sc = new Scenario
            {
                Field = true, Map = Map.Of(FieldFor(player)), Budget = 1500, Skill = skill, Names = new[] { Lords.Name(me.Realm), Lords.Name(foe.Realm) }, States = new[] { a, b },
                Bounds = new Bounds2(-Map.FieldX, Map.FieldX, -Map.FieldZ, Map.FieldZ), Armies = new[] { Plan(me, a, 0), Plan(foe, b, 1) },
            };
            if (sc.Map.Fort != null) Army.Besiege(sc, Rams, Ladders);
            return sc;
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
