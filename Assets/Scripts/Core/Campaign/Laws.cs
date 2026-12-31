using System.Linq;

namespace Zhanguo.Core.Campaign
{
    /// <summary>一條法令。Gives 是好處，Costs 是代價，Note 是出處。</summary>
    public sealed class Law
    {
        public int Id;
        public string Branch, Name, Gives, Costs, Note;
        /// <summary>全國民心、每個武將的忠誠各加減多少。</summary>
        public int Mood, Loyal;
        /// <summary>開局就推行過的那一國，沒有是 null。</summary>
        public string From;
    }

    /// <summary>十二條法令，農、兵、法各四條。效果寫在收入、養兵、民心各自算的地方，用 Realm.Has 查。</summary>
    public static class Laws
    {
        /// <summary>法令的編號。存檔用的是這些數字，不能換。</summary>
        public const int Till = 1, Level = 2, Fields = 3, Plough = 4, Ranks = 5, Rolls = 6, Picked = 7, Riders = 8, Bail = 9, Counties = 10, Audit = 11, Merit = 12;

        /// <summary>照編號排。說明裡的數字都有測試對著（LawTests）。</summary>
        public static readonly Law[] All =
        {
            new Law { Id = Till, Branch = "農", Name = "盡地力", Gives = "秋收多兩成", Costs = "全國民心 −3", Mood = -3, From = "wei", Note = "李悝在魏國推行：教農民精耕，一畝多收三斗" },
            new Law { Id = Level, Branch = "農", Name = "平糴", Gives = "買糧、賣糧都是一金換一糧，國庫多存一半的糧", Costs = "每座城一季花 2 金", From = "qi", Note = "豐年官府收糧，荒年賣出。李悝提過，齊國早就有管仲「輕重」的做法" },
            new Law { Id = Fields, Branch = "農", Name = "廢井田", Gives = "田賦多一成二", Costs = "武將忠誠 −6", Loyal = -6, Note = "商鞅第二次變法：開阡陌封疆，土地可以買賣，照畝收稅" },
            new Law { Id = Plough, Branch = "農", Name = "重農抑商", Gives = "人口長得快三成，一級農田多住 750 戶（本來 500），農田便宜四分之一", Costs = "市的收入少一成半", Note = "商鞅：種田織布多的免徭役，經商而窮的罰為官奴" },
            new Law { Id = Ranks, Branch = "兵", Name = "軍功爵", Gives = "戰力多 3%，帶兵的功勞多一半", Costs = "養兵貴 5%", Note = "商鞅：斬一首賜爵一級，宗室沒有軍功也不能列入屬籍" },
            new Law { Id = Rolls, Branch = "兵", Name = "什伍編戶", Gives = "補員快一半", Costs = "全國民心 −4", Mood = -4, From = "qin", Note = "秦獻公十年（前 375 年）：為戶籍相伍，五家編成一伍" },
            new Law { Id = Picked, Branch = "兵", Name = "材官選練", Gives = "多帶一支軍隊；本國特色兵便宜四分之一，一級兵營就招得到", Costs = "養兵貴 3%", From = "zhao", Note = "趙烈侯時荀欣主張選練舉賢，挑有本事的人當兵" },
            new Law { Id = Riders, Branch = "兵", Name = "胡服騎射", Gives = "騎兵和戰車的招募、維護便宜兩成，全軍一季多走 5 公里", Costs = "全國民心 −3", Mood = -3, Note = "趙武靈王十九年（前 307 年）：穿胡人的衣服，學騎馬射箭" },
            new Law { Id = Bail, Branch = "法", Name = "連坐", Gives = "不會鬧盜賊，民心低於 12 才叛變", Costs = "全國民心 −5", Mood = -5, Note = "商鞅：一家犯法，同伍不告發的一起受罰" },
            new Law { Id = Counties, Branch = "法", Name = "郡縣", Gives = "貪耗減半，新攻下的城兩季後就照常收稅", Costs = "沒有郡守的城收入少 6%", From = "chu", Note = "楚國最早在新得的地方設縣，由國君派官，不再分封" },
            new Law { Id = Audit, Branch = "法", Name = "循名責實", Gives = "郡守的收入和民心效果加倍", Costs = "每人一季多領 6 金俸祿", From = "han", Note = "申不害在韓國為相：照職位查核實績" },
            new Law { Id = Merit, Branch = "法", Name = "廢世祿", Gives = "俸祿減半，建設便宜一成", Costs = "武將忠誠 −8", Loyal = -8, Note = "吳起在楚國、商鞅在秦國都做過：沒有功勞的貴族不再世代領俸" },
        };
        public static Law Of(int id) => All[id - 1];
        /// <summary>這一國開局就推行過的。</summary>
        internal static int Start(string realm) => All.Where(l => l.From == realm).Sum(l => 1 << l.Id);
    }

    public sealed partial class World
    {
        /// <summary>推行一條要幾季，這段時間全國民心少多少。</summary>
        public const int Reforming = 4, Upheaval = 5;

        /// <summary>這一國推行過哪些。</summary>
        public static System.Collections.Generic.IEnumerable<Law> LawsOf(Realm r) => Laws.All.Where(l => r.Has(l.Id));
        /// <summary>下一條要多少金：推行過的越多越貴。</summary>
        public int LawCost(string realm) => 400 + 150 * LawsOf(Of(realm)).Count();

        /// <summary>現在為什麼不能推行這一條；null 是可以。</summary>
        public string NoEnact(string realm, int law)
        {
            Realm r = Of(realm);
            if (law < 1 || law > Laws.All.Length || r.Minor || r.Dead) return "不能變法";
            if (r.Has(law)) return "已經推行過了";
            if (r.Law != 0) return $"正在推行{Laws.Of(r.Law).Name}，還要 {r.LawDue - Season} 季";
            return r.Broke ? "欠著維護費" : r.Gold < LawCost(realm) ? "金不夠" : null;
        }

        /// <summary>變法：馬上付錢，一年後生效，這一年全國民心會掉。</summary>
        public string Enact(string realm, int law)
        {
            string no = NoEnact(realm, law);
            if (no != null) return no;
            Realm r = Of(realm);
            r.Gold -= LawCost(realm);
            r.Law = law; r.LawDue = Season + Reforming;
            return null;
        }

        /// <summary>推行滿一年的，從這一季起生效。</summary>
        private void Reform()
        {
            foreach (Realm r in Realms)
            {
                if (r.Law == 0 || Season < r.LawDue) continue;
                r.Done |= 1 << r.Law;
                Tell($"{Lords.Name(r.Id)}變法，推行{Laws.Of(r.Law).Name}");
                r.Law = 0;
            }
        }

        /// <summary>這一國的法令說得通：編號都對，正在推行的還沒推行過，小國沒有。存檔讀進來時檢查。</summary>
        internal static bool Fits(Realm r) => (r.Done & ~(((1 << Laws.All.Length) - 1) << 1)) == 0 && (r.Law == 0 || !r.Has(r.Law)) && (!r.Minor || r.Done == 0 && r.Law == 0);
    }
}
