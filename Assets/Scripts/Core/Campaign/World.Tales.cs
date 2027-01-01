using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core.Campaign
{
    /// <summary>史事和天災：什麼時候找上門、回答以後怎麼樣。有哪些事寫在 Tales.cs，電腦怎麼選寫在 Regent.Tales.cs。</summary>
    public sealed partial class World
    {
        /// <summary>一國遇到一件事以後，至少隔幾季才有下一件。</summary>
        public const int Lull = 3;
        /// <summary>每季有多少機會抽一種天災人事。抽到的還要合季節和情況，平均下來一季大約一成。</summary>
        private const double Hazard = .3;
        /// <summary>機會一閃就過的史事，條件成立的時候每季有多少機會發生。</summary>
        private const double Chance = .5;

        /// <summary>等玩家決定的那一件（Tale.Id），沒有是 null。</summary>
        public string Affair;
        /// <summary>等玩家決定的那一件。沒有，或局勢變了已經不成立（人走了、敵軍退了、城丟了），是 null。</summary>
        public Tale Matter => Affair != null && Tales.Of(Affair) is Tale t && ((t.Still ?? t.When)?.Invoke(this, Player) ?? true) ? t : null;
        /// <summary>發生過的史事，和是哪一季。</summary>
        public readonly Dictionary<string, int> Told = new Dictionary<string, int>();
        /// <summary>因為史事比名冊早來的人。時候到了不會再來一個。</summary>
        public readonly List<string> Early = new List<string>();

        /// <summary>賦：全國收中稅時一季的田賦。k 賦是多少金，湊成十的倍數，再少也有 10。國家大，花的和拿的都多。</summary>
        public int Levy(string realm, double k) => Tens(TownsOf(realm).Sum(t => t.People) / Hearth * k);
        /// <summary>收：全國一次秋收。k 收是多少糧。</summary>
        public int Harvest(string realm, double k) => Tens(TownsOf(realm).Sum(CropOf) * k);
        private static int Tens(double n) => Math.Sign(n) * Math.Max(10, (int)Math.Round(Math.Abs(n) / 10) * 10);

        /* ---- 找上門 ---- */

        /// <summary>換季以後，看各國遇到什麼事：先看史書上的，再抽天災人事。電腦當場決定，玩家的留著等他回答。</summary>
        private void Happen()
        {
            Affair = null;
            if (End != Ending.None) return;
            foreach (Realm r in Realms)
            {
                if (r.Minor || r.Dead || Season - r.Told < Lull) continue;
                Tale t = Epoch.Stories.FirstOrDefault(x => x.Realm == r.Id && Ripe(x, r.Id) && Luck.Next() < (x.Fleeting ? Chance : 1.0 / Math.Max(1, Slack(x)))) ?? Mishap(r.Id);
                if (t == null) continue;
                r.Told = Season;
                if (t.Realm != null) Told[t.Id] = Season;
                if (r.Id == Player) Affair = t.Id; else Resolve(t, r.Id, Regent.Choose(this, r.Id, t));
            }
            Moot();      // 同一季別國的決定，可能讓玩家這一件不成立了
        }

        /// <summary>這件事現在說得通。</summary>
        internal bool Ripe(Tale t, string realm) => !Told.ContainsKey(t.Id) && t.Dated(Season) && (t.When == null || t.When(this, realm));

        /// <summary>史事剩下幾季可以發生：平均分散在這幾季裡。最後留幾季，剛好被別的事擋住也來得及。</summary>
        private int Slack(Tale t) => Enumerable.Range(Season, Math.Max(0, t.Last - Lull - Season + 1)).Count(t.Dated);

        /// <summary>抽一種天災人事，不合季節或情況就沒有事。開局第一年先不來。</summary>
        private Tale Mishap(string realm)
        {
            if (Season < 4 || Luck.Next() >= Hazard) return null;
            Tale t = Tales.Mishaps[(int)(Luck.Next() * Tales.Mishaps.Length)];
            return Ripe(t, realm) ? t : null;
        }

        /* ---- 回答 ---- */

        /// <summary>等玩家回答的事已經不成立了：拿掉，回傳它的標題。沒有這種事是 null。</summary>
        public string Moot()
        {
            if (Affair == null || Matter != null) return null;
            string title = Tales.Of(Affair).Title;
            Affair = null;
            return title;
        }

        /// <summary>玩家現在為什麼不能這樣選，null 是可以。</summary>
        public string Bar(Option o) => Bar(o, Player);
        internal string Bar(Option o, string realm) => o.Deeds.Select(d => d.Bar(this, realm)).FirstOrDefault(s => s != null);

        /// <summary>玩家回答等著他決定的那一件。</summary>
        public string Answer(int option)
        {
            Tale t = Matter;
            if (t == null) return "現在沒有事要決定";
            if (option < 0 || option >= t.Options.Length) return "沒有這個選項";
            string no = Bar(t.Options[option]);
            if (no != null) return no;
            Affair = null;
            Resolve(t, Player, option);
            return null;
        }

        /// <summary>哪一國遇到哪件事、選了第幾個，量平衡的工具在聽。</summary>
        internal Action<Tale, string, int> Answered { get; set; }

        /// <summary>照這個選項做。史書上有的寫進大事年表，天災人事只告訴自己的玩家。</summary>
        internal void Resolve(Tale t, string realm, int option)
        {
            if (option < 0) return;
            Answered?.Invoke(t, realm, option);
            Option o = t.Options[option];
            string said = o.Words(this, realm);
            if (t.Realm != null) Mark(said); else if (realm == Player) Tell(said);
            foreach (Deed d in o.Deeds) d.Do(this, realm);
        }

        /* ---- 結果 ---- */

        /// <summary>這一國現在使喚得動的這個人；不在、被關著是 null。</summary>
        internal Hero Aide(string realm, string name) => Who(name) is Hero h && h.Realm == realm && h.Holder == null ? h : null;

        /// <summary>沒有人用這個人：在野的，或名冊上時候還沒到的。</summary>
        internal bool Unserved(string name) => Who(name) is Hero h ? h.Realm == "" : Epoch.Who(name) is Roster.Entry e && e.From > Season && !Early.Contains(name);

        /// <summary>這個人來替 realm 做事。名冊上還沒到的，年紀照名冊倒推。</summary>
        internal void Hail(string name, string realm, int loyal)
        {
            Hero h = Who(name);
            if (h?.Realm == realm) { h.Loyal = Math.Max(h.Loyal, loyal); return; }
            if (h == null)
            {
                Roster.Entry e = Epoch.Who(name);
                Heroes.Add(h = Make(e, e.From));
                Early.Add(name);
            }
            Join(h, realm, loyal);
        }

        /// <summary>這個人還活著：在做事、在野，或名冊上時候還沒到。</summary>
        internal bool Living(string name) => Who(name) != null || Unserved(name);

        /// <summary>讓這個人走，不管他在哪裡。</summary>
        internal void LetGo(Hero h) { Strip(h); Idle(h); h.Realm = ""; }

        /// <summary>一位能人從別國來求見：最好的一項至少 65。</summary>
        internal void Lure(string realm)
        {
            string[] from = Great.Where(r => r != realm).ToArray();
            Hero h = Invent(from.Length == 0 ? realm : from[(int)(Luck.Next() * from.Length)]);
            int best = Array.IndexOf(h.Skill, h.Skill.Max());
            h.Skill[best] = Math.Max(65, h.Skill[best]);
            h.Visit = realm;
        }

        /// <summary>最該築牆的 n 座邊城：旁邊是別國、沒被圍、牆還能再蓋一級，牆越矮越先。</summary>
        internal List<Town> Frontier(string realm, int n) => TownsOf(realm).Where(t => !Besieged(t) && Planned(t, Wall) < Works.Of(Wall).Most && Atlas.Next[t.Place].Any(x => Towns[x].Realm != realm))
            .OrderBy(t => t.Wall).ThenByDescending(t => Atlas.Next[t.Place].Count(x => Towns[x].Realm != realm && !Of(Towns[x].Realm).Minor)).ThenBy(t => t.Place).Take(n).ToList();

        /// <summary>by 向 to 談停戰；已經帶著條件來問過玩家的，不用再空手問一次。沒在打就四季內互不宣戰。</summary>
        internal void Calm(string by, string to)
        {
            if (!AtWar(by, to)) { Pact p = Tie(by, to); p.TruceUntil = Math.Max(p.TruceUntil, Season + Parting); }
            else if (!Asks.Any(d => d.From == by && d.To == to && d.Has(Good.Truce))) OfferTruce(by, to);
        }

        /// <summary>這支軍隊中了別國的計，每隊少掉百分之幾。是玩家的就說是哪一支、怎麼了。</summary>
        internal void Ruin(Host h, int percent, string how)
        {
            Cull(h, percent);
            if (h.Realm == Player) Tell($"{(h.General is string who ? who + "的軍隊" : "我們的一支軍隊")}{how}，損失{Tenths(percent)}");
        }

        /// <summary>這支軍隊每隊少掉百分之幾，最少留一個人。</summary>
        internal static void Cull(Host h, int percent) { foreach (Troop t in h.Troops) t.N = Math.Max(1, t.N - (int)Math.Round(t.N * percent / 100.0)); }
    }
}
