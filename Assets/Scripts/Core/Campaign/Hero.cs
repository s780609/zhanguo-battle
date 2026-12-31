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

        /// <summary>Home 是哪一國的人；Realm 是在替誰做事，空字串是還沒有人用他。</summary>
        public string Name, Home, Realm = "";
        public int[] Skill = { Plain, Plain, Plain, Plain };
        public Trait Trait;
        /// <summary>哪一季出生，開局以前是負的。</summary>
        public int Born;
        /// <summary>功勞；升了幾級；還有幾級沒挑能力；忠誠 0 到 100。</summary>
        public int Merit, Level, Spare, Loyal = 70;
        /// <summary>正要去上任：哪一季到、去哪支軍隊或哪座城。沒有就是 -1。</summary>
        public int Due = -1, ToHost = -1, ToTown = -1;
        /// <summary>被哪一國關著，沒有就是 null。Since：從哪一季起被關，或從哪一季起閒著。</summary>
        public string Holder;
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
            ("恤卒", "打完仗歸隊的傷兵比別人多"), ("疾行", "每季多走 15 公里"), ("善攻城", "強攻時城牆的效果少三成"),
            ("節糧", "補給少耗三分之一"), ("勸農", "所守的城秋收多兩成"), ("理財", "所守的城收入多一成"), ("營造", "所守的城建設便宜兩成"), ("得民", "所守的城民心多 8"),
        };
        public static string Name(Trait t) => All[(int)t].Name;
        public static string Gives(Trait t) => All[(int)t].Gives;
    }
}
