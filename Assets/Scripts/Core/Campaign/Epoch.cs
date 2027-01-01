using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core.Campaign
{
    /// <summary>一筆舊怨：By 記恨 On，態度的目標少 Points，記到前 Until 年為止。Over 是哪一國又活過來就算了，沒有是 null。</summary>
    public sealed class Feud
    {
        public string By, On, Why, Over;
        public int Points, Until;
    }

    /// <summary>這一國開局的處境，和拿它來玩有多難：1 最容易，5 最難。</summary>
    public sealed class Plight
    {
        public string Text;
        public int Hard;
    }

    /// <summary>
    /// 一個開局：哪一年、誰佔哪座城、邊軍、法令、舊怨、有哪些人、會遇到哪些史事。規則不分年代，差別全在這裡；有哪幾個寫在 Epochs.cs。
    /// 「故土」不分年代，一律照前 350 年的圖（Atlas.Natives），所以開局就亡了的國家，城叛變時還是會復國。
    /// </summary>
    public sealed partial class Epoch
    {
        /// <summary>前幾年開局。</summary>
        public int Year;
        public string Title, Brief;
        /// <summary>各國的城，第一座是都城。空的是開局就已經亡國。國家和順序每個開局都一樣。</summary>
        public Dictionary<string, string[]> Towns;
        /// <summary>開局另外有一支邊軍的國家、在哪座城、有哪些兵。</summary>
        public (string Realm, string Town, string Types)[] Outposts;
        /// <summary>開局就有城牆的城，和幾級。</summary>
        public Dictionary<string, int> Ramparts;
        /// <summary>開局戶數和別的城不一樣的。</summary>
        public Dictionary<string, int> Homes = new Dictionary<string, int>();
        /// <summary>開局不久前才打下來的城，和是幾季以前。</summary>
        public Dictionary<string, int> Fresh = new Dictionary<string, int>();
        /// <summary>各國推行過的法令，寫法和 Realm.Done 一樣。</summary>
        public Dictionary<string, int> Reforms;
        public Feud[] Feuds = new Feud[0];
        public Dictionary<string, Plight> Plights;
        /// <summary>結語用的，年代照《史記》。真正的歷史上，這一國後來怎麼亡的、在前幾年；最強的時候怎麼樣；三十年後是什麼樣子。</summary>
        public Dictionary<string, (int Year, string How)> Fell;
        public Dictionary<string, string> Rose, Then;
        public Roster.Entry[] People;
        public Tale[] Stories;

        /// <summary>沒有這個開局是 null。</summary>
        public static Epoch Of(int year) => Array.Find(All, e => e.Year == year);

        /// <summary>名冊上的這個人，沒有是 null。</summary>
        public Roster.Entry Who(string name) => Array.Find(People, e => e.Name == name);
        /// <summary>名冊裡沒有的是遊戲裡產生的，也是虛構的。</summary>
        public bool Fictional(string name) => !(Who(name) is Roster.Entry e) || e.Note.StartsWith("虛構", StringComparison.Ordinal);
        /// <summary>這一國開局的主將。</summary>
        public string Chief(string realm) => Array.Find(People, e => e.At == realm && e.Post == Roster.Army)?.Name;

        private static int Passed(params int[] laws) => laws.Sum(l => 1 << l);
    }
}
