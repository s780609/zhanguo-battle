using System;

namespace Zhanguo.Core.Campaign
{
    /// <summary>特性。一個人最多一個，效果寫在 Traits。</summary>
    public enum Trait { None, Hold, Rush, Ruse, Care, Swift, Breach, Thrift, Till, Trade, Build, Heart }

    /// <summary>
    /// 一位有名字的武將。人不記自己在哪：軍隊（Host.Hero）和城（Town.Keeper）指到他，要查就用 World.HostOf、TownOf，
    /// 才不會兩邊對不起來。
    /// </summary>
    public sealed class Hero
    {
        /// <summary>四項能力的編號：統、勇、智、政。Plain 是無名的裨將每一項的數字。</summary>
        public const int Lead = 0, Valor = 1, Wit = 2, Rule = 3, Plain = 30;
        /// <summary>能力最高到多少；最多升幾級。</summary>
        public const int Best = 100, Top = 5;
        public static readonly string[] Skills = { "統", "勇", "智", "政" };

        /* 一項能力有幾分，換成多少效果。規則和介面都用這幾條，說的才會和做的一樣。 */
        /// <summary>帶兵時戰力多幾成，和裨將比。</summary>
        public static double Might(int lead) => (lead - Plain) * .0005;
        /// <summary>每季多走幾公里、軍糧省幾成，和裨將比。</summary>
        public static double Stride(int wit) => (wit - Plain) / 5.0;
        public static double Saves(int wit) => (wit - Plain) / 200.0;
        /// <summary>守城時收入多幾成、民心多幾點，和沒有郡守比。</summary>
        public static double Yields(int rule) => rule / 1000.0;
        public static int Favor(int rule) => rule / 20;

        /// <summary>這項能力有 n 分，做得到什麼。by：法令讓郡守的效果變成幾倍（World.Weight）。</summary>
        public static string Gives(int skill, int n, int by = 1)
        {
            string By(double v, string more, string less) => (v < 0 ? less : more) + " " + Math.Round(Math.Abs(v), 1).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
            switch (skill)
            {
                case Lead: return n == Plain ? "帶兵和裨將一樣" : By(Might(n) * 100, "帶兵戰力多", "帶兵戰力少") + "%";
                case Valor: return $"親衛滿編 {World.GuardMost(n)} 人";
                case Wit: return n == Plain ? "行軍和裨將一樣" : By(Stride(n), "每季多走", "每季少走") + " 公里，" + By(Saves(n) * 100, "軍糧省", "軍糧多吃") + "%";
                default: return By(Yields(n) * by * 100, "守城收入多", "") + $"%，民心多 {Favor(n) * by}";
            }
        }

        /// <summary>Home 是哪一國的人；Realm 是在替誰做事，空字串是還沒有人用他。</summary>
        public string Name, Home, Realm = "";
        public int[] Skill = { Plain, Plain, Plain, Plain };
        public Trait Trait;
        /// <summary>哪一季出生，開局以前是負的。</summary>
        public int Born;
        /// <summary>功勞；升了幾級；還有幾級沒挑能力；忠誠 0 到 100。</summary>
        public int Merit, Level, Spare, Loyal = 70;
        /// <summary>正要去上任：哪一季到、去哪支軍隊或哪座城（出使看 Envoy）。沒有就是 -1。</summary>
        public int Due = -1, ToHost = -1, ToTown = -1;
        /// <summary>這一季才離開哪一格，人還在那裡，下一季才到都城或新的差事。-1 是沒有在路上，或從都城出發。</summary>
        public int From = -1;
        /// <summary>出使哪一國，沒有就是 null。Due 不是 -1 就是還在路上。</summary>
        public string Envoy;
        /// <summary>出使時要用的計（Plots 的編號，0 是沒有）、對誰用（人名、城的編號或國）、帶了多少金。下一季見分曉。</summary>
        public int Plot, Purse;
        public string Aim;
        /// <summary>被哪一國關著，沒有就是 null；Pledge 是在那裡當質子，不是俘虜。Since：從哪一季起在那裡，或從哪一季起閒著。</summary>
        public string Holder;
        public bool Pledge;
        public int Since;
        /// <summary>哪一季從別國歸順過來、哪一季領過賞、被關著時哪一季勸過，-99 是沒有。</summary>
        public int Turned = -99, Gift = -99, Asked = -99;
        /// <summary>還沒有人用他：今年在哪一國等著，null 是哪裡都不在。</summary>
        public string Visit;
    }

    public static class Traits
    {
        private static readonly (string Name, string Gives)[] All =
        {
            ("", ""),
            ("善守", "被攻打時戰力多 2%"), ("急攻", "主動攻打時戰力多 2%"), ("善謀", "野戰時戰力多 2%"),
            ("恤卒", "打完仗歸隊的傷兵比別人多"), ("疾行", "每季多走 15 公里"), ("善攻城", "強攻時城牆的效果少三成，多帶一輛衝車、兩架雲梯"),
            ("節糧", "補給少耗三分之一"), ("勸農", "所守的城秋收多兩成"), ("理財", "所守的城收入多一成"), ("營造", "所守的城建設便宜兩成"), ("得民", "所守的城民心多 8"),
        };
        public static string Name(Trait t) => All[(int)t].Name;
        public static string Gives(Trait t) => All[(int)t].Gives;
    }
}
