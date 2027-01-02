using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core.Campaign
{
    /// <summary>野戰；強攻；守軍出城（輸了退回城裡）；糧盡決戰（輸了城就沒了）。</summary>
    public enum ClashKind { Field, Storm, Sally, Last }

    public sealed class Side
    {
        public string Realm, General;
        /// <summary>帶兵的人，null 是裨將。</summary>
        public Hero Hero;
        /// <summary>Host 是帶兵的軍隊，Town 是出兵的城，沒有是 -1。</summary>
        public int Host = -1, Town = -1, Guard;
        /// <summary>有多少人上得了場：補給不夠時有人餓得打不動。</summary>
        public double Fit = 1;
        /// <summary>法令讓戰力多幾成。</summary>
        public double Drill;
        /// <summary>斷糧或被圍久了，開戰時士氣少幾點。</summary>
        public double Low;
        public List<Troop> Troops = new List<Troop>();
        /// <summary>趕來參戰的第二支軍隊，沒有是 null。Late 是開戰後幾秒才到，From 是從哪一邊進場（以這一方面向敵人來說）。</summary>
        public Side Aid;
        public double Late;
        public Approach From;
        public double Worth => World.Worth(Troops, Guard);
        /// <summary>這一隊上得了場的人數。</summary>
        public int Up(Troop t) => t.N == 0 ? 0 : Math.Max(1, (int)(t.N * Fit + 1e-9));
        /// <summary>實際上場的人數，連親衛。</summary>
        public int Out => Troops.Sum(Up) + Guard;
    }

    /// <summary>
    /// 一場待打的仗。Sides[0] 是動手的一方。
    /// 野戰：Host 打 Foe。強攻：Host 打 Town。出城與決戰：Town 打 Host。
    /// </summary>
    public sealed partial class Clash
    {
        public ClashKind Kind;
        public int Host = -1, Foe = -1, Town = -1;
        /// <summary>輪到這場仗時才由 World.Next 填上，前一場的傷亡才算得進來。</summary>
        public Side[] Sides;
        /// <summary>城牆讓 Sides[1] 的戰力變成幾倍，不是強攻就是 1。</summary>
        public double Wall = 1;
        public int Cell;
        /// <summary>強攻的城，城牆幾級。</summary>
        public int Level;
        /// <summary>攻城帶幾輛衝車、幾架雲梯：擅長攻城的主將多帶一些。</summary>
        public int Rams => Kind != ClashKind.Storm || Level == 0 ? 0 : Sides[0].Hero?.Trait == Trait.Breach ? 2 : 1;
        public int Ladders => Rams == 0 ? 0 : Rams == 2 ? 6 : 4;
        /// <summary>從 player 這一邊看的戰場：強攻有牆的城是那座城，其他看地點。</summary>
        public string FieldFor(string player) => Kind == ClashKind.Storm && Level > 0 ? $"siege:{Town * 7919 % 99991 + 1}:{Level}{(Mine(player) == 1 ? ":0" : "")}" : FieldAt(Cell);
        /// <summary>第幾支軍隊：0、1 是雙方，2、3 是雙方的援軍，沒有是 null。</summary>
        public Side Army(int i) => i < 2 ? Sides[i] : Sides[i - 2].Aid;
        /// <summary>這一仗輸了，城就沒了。</summary>
        public bool Stakes(string realm) => Kind != ClashKind.Sally && Sides.Any(s => s.Realm == realm && s.Town >= 0);
        public bool Has(string realm) => Sides[0].Realm == realm || Sides[1].Realm == realm;

        /// <summary>戰線附近有多少樹（平方公尺）。</summary>
        internal static double Trees(string field) => Map.Of(field).Woods.Where(g => Math.Abs(g.X) < 130 && Math.Abs(g.Z) < 110).Sum(g => g.Rx * g.Rz * Math.PI);

        /// <summary>這個地點打仗用哪張戰場。同一格每次都一樣。</summary>
        public static string FieldAt(int cell)
        {
            Terrain t = Terrain.Shared;
            int seed = cell * 7919 % 99991 + 1;
            int[] near = t.Around(cell).ToArray();
            bool Hills(int c) => t.Around(c).SelectMany(t.Around).Any(n => t.Lands[n] == Land.Peak);
            Place gate = Array.Find(Atlas.Places, p => p.Kind == PlaceKind.Pass && World.Apart(t.At(p.X, p.Z), cell) < 15);
            if (gate != null) return (Hills(t.At(gate.X, gate.Z)) ? "pass:" : "river:") + seed;      // 旁邊沒有山的關津就是渡口
            if (t.Lands[cell] == Land.Ferry || near.Any(n => t.Lands[n] == Land.River)) return "river:" + seed;
            if (near.Count(n => t.Lands[n] == Land.Peak) >= 2) return "pass:" + seed;
            if (!t.Wood[cell]) return "plain:" + seed;
            return Enumerable.Range(0, 12).Select(i => "plain:" + (seed + i * 100003)).OrderByDescending(Trees).First();      // 林子裡：挑樹最多的一張
        }
    }

    /// <summary>一場仗的結果，照 Clash.Army 的順序。Left[k][i] 對應第 k 支軍隊的 Troops[i]，還沒算歸隊的人；沒有援軍的是 null。</summary>
    public sealed class Outcome
    {
        /// <summary>Won：Sides[0] 贏。Fled：輸的一方是下令撤退的，Left 就是帶回來的人，不再有人歸隊。</summary>
        public bool Won, Fled;
        public int[][] Left = new int[4][];
        public int[] Guard = new int[4];
        public bool[] LeadAlive = { true, true, true, true };
    }
}
