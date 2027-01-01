using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core.Campaign
{
    /// <summary>兩國可以簽的約：互市、借道、同盟。</summary>
    public enum Treaty { Trade, Pass, Ally }

    /// <summary>一件求援：Who 要在第 Until 季結束以前向 Foe 宣戰，幫 For。</summary>
    public sealed class Call
    {
        public string Who, Foe, For;
        public int Until;
    }

    /// <summary>邦交：各國怎麼看彼此、信用、條約、稱臣，和毀約的代價。小國只有宣戰和停戰。</summary>
    public sealed partial class World
    {
        public static readonly string[] Treaties = { "互市", "借道", "同盟" };
        /// <summary>開局的信用。比它低，別國就不太敢和你簽約。</summary>
        public const int Fair = 70;
        /// <summary>停戰幾季；解除條約以後幾季不能宣戰。</summary>
        public const int Armistice = 8, Parting = 4;
        /// <summary>稱臣的每季交出城收入的百分之幾。</summary>
        public const int Tithe = 15;
        /// <summary>盟國、臣國求援卻不出兵，信用少多少。</summary>
        public const int Failing = 20;

        /// <summary>兩國的關係，沒有就建一個。</summary>
        private Pact Tie(string a, string b)
        {
            Pact p = Between(a, b);
            if (p == null) Pacts.Add(p = new Pact { A = a, B = b });
            return p;
        }

        /* ---- 態度與信用 ---- */

        /// <summary>a 怎麼看 b，−100 到 100。</summary>
        public int Regard(string a, string b) => Between(a, b) is Pact p ? p.Mind[p.A == a ? 0 : 1] : 0;

        /// <summary>諸侯卑秦：秦推行滿 Civil 條法令以前，各國當它是夷狄，態度少 Disdain。</summary>
        public const int Civil = 4, Disdain = 15;
        public bool Scorned(string realm) => realm == "qin" && LawsOf(Of(realm)).Count() < Civil;

        /// <summary>遇到大事，a 對 b 的態度當場跳一下。</summary>
        public void Nudge(string a, string b, int by)
        {
            if (Of(a).Minor || Of(b).Minor) return;
            Pact p = Tie(a, b); int i = p.A == a ? 0 : 1;
            p.Mind[i] = (int)M.Clamp(p.Mind[i] + by, -100, 100);
        }

        /// <summary>a 對 b 的態度會慢慢走到哪裡。</summary>
        public int Leaning(string a, string b) => (int)M.Clamp(Motives(a, b).Sum(m => m.Points), -100, 100);

        /// <summary>a 為什麼這樣看 b，一項一項。</summary>
        public List<(string Why, int Points)> Motives(string a, string b)
        {
            var list = new List<(string, int)>();
            void Add(string why, int points) { if (points != 0) list.Add((why, points)); }
            Pact p = Between(a, b);
            bool war = p != null && p.War >= 0;
            Add("接壤", Borders(a, b) ? -10 : 0);
            Add("交戰", war ? -40 : 0);
            Add("獨大", b == Feared ? -40 : 0);
            Add("看不起秦", Scorned(b) ? -Disdain : 0);
            Add("佔著我們的故土", -Math.Min(40, 8 * Towns.Count(t => t.Realm == b && Atlas.Natives[t.Place] == a)));
            if (p != null && !war)
            {
                bool ally = p.Signed[(int)Treaty.Ally];
                Add("互市", p.Signed[(int)Treaty.Trade] ? 10 : 0);
                Add("借道", p.Signed[(int)Treaty.Pass] && !ally ? 5 : 0);
                Add("同盟", ally ? 25 : 0);
                Add("向我們稱臣", p.Vassal == b ? 10 : 0);
                Add("向他們稱臣", p.Vassal == a ? -10 : 0);
            }
            Add("一起合縱", Leagued(a, b) ? 20 : 0);
            Add("共同的敵人", Common(a, b) ? 15 : 0);
            Add("他們的質子在我國", Heroes.Any(h => h.Pledge && h.Realm == b && h.Holder == a) ? 10 : 0);
            Add("他們的使者", EnvoyOf(b, a) is Hero envoy ? envoy.Skill[Hero.Wit] / 5 : 0);
            Add("天子之怒", Son == b ? -Math.Max(0, 30 - 2 * (Season - SonAt)) : 0);
            Add("信用", (Of(b).Trust - Fair) / 2);
            foreach (Feud f in Epoch.Feuds) if (f.By == a && f.On == b && Year >= f.Until && (f.Over == null || Of(f.Over).Dead)) Add(f.Why, -f.Points);
            return list;
        }

        /// <summary>兩國都在和同一個大國打。</summary>
        public bool Common(string a, string b) => Realms.Any(r => !r.Minor && !r.Dead && AtWar(a, r.Id) && AtWar(b, r.Id));

        /// <summary>每季往目標走最多 3 點；信用每兩季回 1 點。</summary>
        private void Drift()
        {
            Realm[] great = Realms.Where(r => !r.Dead && !r.Minor).ToArray();
            for (int i = 0; i < great.Length; i++)
                for (int k = i + 1; k < great.Length; k++)
                {
                    Pact p = Tie(great[i].Id, great[k].Id);
                    p.Mind[0] += (int)M.Clamp(Leaning(p.A, p.B) - p.Mind[0], -3, 3);
                    p.Mind[1] += (int)M.Clamp(Leaning(p.B, p.A) - p.Mind[1], -3, 3);
                    p.Gifts[0] = p.Gifts[1] = 0;
                }
            if (Season % 2 == 1) foreach (Realm r in great) r.Trust = Math.Min(100, r.Trust + 1);
        }

        /* ---- 條約 ---- */

        /// <summary>有大路從 a 的城直接通到 b 的城。</summary>
        public bool Borders(string a, string b) => Towns.Any(t => t.Realm == a && Atlas.Next[t.Place].Any(n => Towns[n].Realm == b));

        /// <summary>這個約現在有沒有效。同盟、主從、一起合縱的，本來就能互相借道。</summary>
        public bool Bound(string a, string b, Treaty t) => t == Treaty.Pass && Leagued(a, b) || Between(a, b) is Pact p && p.War < 0 && (p.Signed[(int)t] || t == Treaty.Pass && (p.Signed[(int)Treaty.Ally] || p.Vassal != null));

        /// <summary>自己人：同盟、主從、一起合縱。打了就是背約。</summary>
        public bool Kin(string a, string b) => Leagued(a, b) || Sworn(a, b);
        /// <summary>同盟或主從。</summary>
        private bool Sworn(string a, string b) => Between(a, b) is Pact p && p.War < 0 && (p.Signed[(int)Treaty.Ally] || p.Vassal != null);

        /// <summary>這兩國為什麼不能簽這個約；null 是可以。truce：正在談停戰，談成了就不算在打。</summary>
        public string NoSign(string a, string b, Treaty t, bool truce = false)
        {
            if (a == b || Of(a).Dead || Of(b).Dead) return "沒有可以簽約的對象";
            if (Of(a).Minor || Of(b).Minor) return "小國不簽這種約";
            Pact p = Between(a, b);
            if (p != null && p.War >= 0 && !truce) return "還在打仗，要先停戰";
            if (p != null && p.Signed[(int)t]) return $"已經有{Treaties[(int)t]}的約";
            if (p != null && p.Vassal != null && t != Treaty.Trade) return "已經是宗主和臣國";
            return t == Treaty.Trade && !Borders(a, b) ? "兩國不接壤，貨運不過去" : null;
        }

        /// <summary>簽約，馬上生效。雙方都同意了才叫。</summary>
        public string Sign(string a, string b, Treaty t)
        {
            string no = NoSign(a, b, t);
            if (no != null) return no;
            Pact p = Tie(a, b);
            p.Signed[(int)t] = true; p.Made = Season;
            if (t == Treaty.Ally) Tell($"{Lords.Name(a)}和{Lords.Name(b)}結盟");
            return null;
        }

        /// <summary>先打招呼再解除，不算背約，但是四季內不能宣戰。兩國之間有求援的，仗照樣要打，不停戰。</summary>
        public string Revoke(string by, string to, Treaty t)
        {
            Pact p = Between(by, to);
            if (p == null || !p.Signed[(int)t]) return "沒有這個約";
            if (t == Treaty.Ally && Calls.Find(c => c.Who == by && c.For == to) is Call asked) { Forsake(asked); return null; }      // 人家正等著你出兵
            p.Signed[(int)t] = false;
            if (!Calls.Any(c => c.Who == by && c.Foe == to || c.Who == to && c.Foe == by)) p.TruceUntil = Math.Max(p.TruceUntil, Season + Parting);
            Nudge(to, by, -10);
            if (t == Treaty.Ally || by == Player || to == Player) Tell($"{Lords.Name(by)}解除了和{Lords.Name(to)}的{Treaties[(int)t]}");
            return null;
        }

        /* ---- 稱臣 ---- */

        /// <summary>這一國的宗主，沒有是 null。</summary>
        public string LordOf(string vassal) => Pacts.Find(p => p.Vassal == vassal) is Pact p ? p.A == vassal ? p.B : p.A : null;
        public IEnumerable<string> VassalsOf(string lord) => Pacts.Where(p => p.Vassal != null && p.Vassal != lord && (p.A == lord || p.B == lord)).Select(p => p.Vassal);

        /// <summary>vassal 為什麼不能向 lord 稱臣；null 是可以。</summary>
        public string NoSubmit(string vassal, string lord, bool truce = false)
        {
            if (vassal == lord || Of(vassal).Dead || Of(lord).Dead) return "沒有可以稱臣的對象";
            if (Of(vassal).Minor || Of(lord).Minor) return "小國不簽這種約";
            if (AtWar(vassal, lord) && !truce) return "還在打仗，要先停戰";
            if (LordOf(vassal) is string old) return $"{Lords.Name(vassal)}已經向{Lords.Name(old)}稱臣";
            if (VassalsOf(vassal).Any()) return $"{Lords.Name(vassal)}底下還有臣服的國家";
            return LordOf(lord) is string top ? $"{Lords.Name(lord)}自己也向{Lords.Name(top)}稱臣" : null;
        }

        public string Submit(string vassal, string lord)
        {
            string no = NoSubmit(vassal, lord);
            if (no != null) return no;
            Pact p = Tie(vassal, lord);
            p.Signed[(int)Treaty.Pass] = p.Signed[(int)Treaty.Ally] = false;      // 主從的約已經包含這兩樣
            p.Vassal = vassal; p.Made = Season;
            Mark($"{Lords.Name(vassal)}向{Lords.Name(lord)}稱臣");
            return null;
        }

        /// <summary>解除主從。宗主放手不算背約，四季內不能宣戰，臣國正在挨打時放手就是見死不救；臣國自己脫離算背約，停戰也作廢，宗主可以馬上討伐。</summary>
        public string Unbind(string by, string other)
        {
            Pact p = Between(by, other);
            if (p == null || p.Vassal == null) return "不是宗主和臣國";
            bool leaves = p.Vassal == by;
            if (!leaves && Calls.Find(c => c.Who == by && c.For == other) is Call asked) { Forsake(asked); return null; }
            p.Vassal = null;
            if (leaves) { p.TruceUntil = Math.Min(p.TruceUntil, Season); Shame(by, 40); Nudge(other, by, -40); }
            else { p.TruceUntil = Math.Max(p.TruceUntil, Season + Parting); Nudge(other, by, 10); }
            Tell(leaves ? $"{Lords.Name(by)}不再向{Lords.Name(other)}稱臣" : $"{Lords.Name(by)}不再要{Lords.Name(other)}稱臣");
            return null;
        }

        /* ---- 毀約 ---- */

        /// <summary>by 現在對 on 宣戰，會毀掉哪些約、信用各掉多少。</summary>
        private IEnumerable<(string What, int Trust)> Vows(string by, string on)
        {
            Pact p = Between(by, on);
            if (p == null || p.War >= 0) yield break;
            bool asked = Calls.Any(c => c.Who == by && c.Foe == on);      // 應盟國之請出兵，和敵人的互市、借道不算毀約
            if (Leagued(by, on)) yield return ("合縱", 40);
            if (Season < p.TruceUntil) yield return ($"停戰（還有 {p.TruceUntil - Season} 季）", 25);
            for (int t = 0; t < p.Signed.Length; t++) if (p.Signed[t] && !(asked && t != (int)Treaty.Ally)) yield return (Treaties[t], t == (int)Treaty.Ally ? 40 : 10);
            if (p.Vassal != null) yield return (p.Vassal == by ? "稱臣" : "收他們為臣國", 40);
        }
        /// <summary>現在宣戰會毀掉哪些約，沒有是 null。</summary>
        public string Breaks(string by, string on) => string.Join("、", Vows(by, on).Select(v => v.What)) is string s && s != "" ? s : null;
        /// <summary>現在宣戰會掉多少信用。</summary>
        public int Stain(string by, string on) => Math.Min(Of(by).Trust, Vows(by, on).Sum(v => v.Trust));

        /// <summary>失信於天下。</summary>
        private void Shame(string realm, int trust) { Realm r = Of(realm); r.Trust = Math.Max(0, r.Trust - trust); }

        /// <summary>亡國：它簽過的約、打到一半的仗都不算了，復國時從頭來過。</summary>
        private void Sever(string realm)
        {
            Pacts.RemoveAll(p => p.A == realm || p.B == realm);
            Calls.RemoveAll(c => c.Who == realm || c.Foe == realm || c.For == realm);
            Realm r = Of(realm);
            r.Trust = Fair; r.Away = r.Law = r.LawDue = 0;      // 推行過的法令留著給結局看，復國時才歸零
            if (Feared == realm) Feared = null;
            if (Union?.Target == realm) Disband($"{Lords.Name(realm)}亡了，合縱散了");
            else if (InUnion(realm)) Depart(realm);
        }

        /* ---- 盟國的義務 ---- */

        /// <summary>who 該不該保護 realm：同盟的，或 realm 是 who 的臣國。</summary>
        private bool Shields(string who, string realm) => Between(who, realm) is Pact p && p.War < 0 && (p.Signed[(int)Treaty.Ally] || p.Vassal == realm);

        /// <summary>foe 打 realm 的話，有哪些國家得來幫 realm：盟國、宗主；foe 是合縱要對付的那一國時，一起合縱的都來。和 foe 也是自己人的、還在停戰的不用。</summary>
        public IEnumerable<string> Backers(string realm, string foe) => Great.Where(r => r != realm && r != foe
            && (Shields(r, realm) || Union?.Target == foe && Leagued(r, realm)) && !AtWar(r, foe) && !(Between(r, foe)?.TruceUntil > Season)
            && !(Leagued(realm, foe) ? Sworn(r, foe) : Kin(r, foe)));      // foe 打合縱的同伴，自己就先出了合縱，別人不必再顧情面

        /// <summary>realm 被 foe 宣戰，盟國和宗主兩季內要出兵。合縱的在 Rouse 裡一起叫。</summary>
        private void Summon(string realm, string foe)
        {
            foreach (string r in Backers(realm, foe).Where(r => Shields(r, realm)).ToArray())
            {
                if (Calls.Any(c => c.Who == r && c.Foe == foe)) continue;
                Calls.Add(new Call { Who = r, Foe = foe, For = realm, Until = Season + 2 });
                if (r == Player) Tell($"{Lords.Name(realm)}被{Lords.Name(foe)}攻打，請我們出兵");
            }
        }

        /// <summary>這件求援還算數：那場仗還在打，約也還在，而且還沒出兵。</summary>
        private bool Stands(Call c) => AtWar(c.For, c.Foe) && (Shields(c.Who, c.For) || Banded(c)) && !AtWar(c.Who, c.Foe) && !Kin(c.Who, c.Foe) && !(Between(c.Who, c.Foe)?.TruceUntil > Season);

        /// <summary>期限過了還沒出兵的，約就沒了。</summary>
        private void Muster()
        {
            foreach (Call c in Calls.ToArray()) if (!Stands(c)) Calls.Remove(c); else if (Season > c.Until) Forsake(c);
            Rouse();
        }

        /// <summary>見死不救：約作廢，信用和交情都掉。</summary>
        private void Forsake(Call c)
        {
            Calls.Remove(c);
            if (Banded(c)) { Tell($"{Lords.Name(c.Who)}沒有出兵打{Lords.Name(c.Foe)}，不算在合縱裡了"); Walk(c.Who); }
            if (!Shields(c.Who, c.For)) return;
            Pact p = Tie(c.Who, c.For);
            p.Signed[(int)Treaty.Ally] = false; p.Vassal = null;
            Shame(c.Who, Failing); Nudge(c.For, c.Who, -30);
            Tell($"{Lords.Name(c.Who)}沒有出兵幫{Lords.Name(c.For)}，{Lords.Name(c.For)}和它絕交");
        }

        /* ---- 使者與質子 ---- */

        /// <summary>質子幾季後自己回來。</summary>
        public const int Term = 16;

        /// <summary>from 派在 at 的使者，人已經到了才算；沒有是 null。</summary>
        public Hero EnvoyOf(string from, string at) => Heroes.Find(h => h.Envoy == at && h.Realm == from && h.Due < 0);

        /// <summary>派人出使，下一季到。他在那裡，那一國對我們的態度會慢慢變好，也比較好談。</summary>
        public string Dispatch(Hero h, string to)
        {
            if (h.Realm == "" || h.Holder != null) return "他不在國裡";
            if (to == h.Realm || Of(to).Dead) return "沒有可以出使的國家";
            if (Of(to).Minor) return "小國不用派使者";
            if (h.Envoy == to) return h.Due >= 0 ? "他已經在路上了" : "他已經在那裡了";
            if (AtWar(h.Realm, to)) return "正在打仗，使者進不去";
            if (Heroes.Any(x => x.Envoy == to && x.Realm == h.Realm)) return $"已經有使者去{Lords.Name(to)}了";
            if (Stuck(h)) return "城被圍著，他出不來";
            Depart(h, to);
            return null;
        }

        /// <summary>放下手上的差事，動身去 to，下一季到。</summary>
        private void Depart(Hero h, string to)
        {
            int from = CellOf(h);
            Strip(h);
            Leave(h, from == CellOf(Seat(h.Realm).Place) ? -1 : from);
            h.Envoy = to; h.Due = Season + 1;
        }

        /// <summary>這個人為什麼不能送去 at 當質子；null 是可以。</summary>
        public string NoLodge(Hero h, string at, bool truce = false)
        {
            if (h.Realm == "" || h.Holder != null) return "他不在國裡";
            if (at == h.Realm || Of(at).Dead || Of(at).Minor) return "不能送去那裡";
            if (h.Realm == Player && Matter != null) return "還有事等著決定，先別把人送走";      // 不然送走「商君之死」的商鞅，就什麼代價都不用付
            if (HostOf(h) != null || TownOf(h) != null || h.Due >= 0 || h.Envoy != null) return "他身上有差事";
            if (Homeward(h)) return "他還沒回到都城";
            if (Heroes.Find(x => x.Pledge && x.Realm == h.Realm && x.Holder == at) is Hero there) return $"{there.Name}已經在那裡當質子了";
            return AtWar(h.Realm, at) && !truce ? "還在打仗，要先停戰" : null;
        }

        /// <summary>送去當質子。</summary>
        internal string Lodge(Hero h, string at)
        {
            string no = NoLodge(h, at);
            if (no != null) return no;
            Idle(h);
            h.Holder = at; h.Pledge = true;
            Tell($"{Lords.Name(h.Realm)}的{h.Name}到{Lords.Name(at)}當質子");
            return null;
        }

        /// <summary>by 對 on 開戰：兩邊的使者回國，正要潛入用計的照去；by 送出去的質子變成俘虜，on 送來的放回去。</summary>
        private void Recall(string by, string on)
        {
            foreach (Hero h in Heroes)
            {
                if (h.Envoy != null && !(h.Plot != 0 && h.Due >= 0) && (h.Realm == by && h.Envoy == on || h.Realm == on && h.Envoy == by)) Leave(h, CellOf(h));
                if (!h.Pledge) continue;
                if (h.Realm == on && h.Holder == by) Free(h);
                else if (h.Realm == by && h.Holder == on) { h.Pledge = false; h.Since = Season; }
            }
        }

        /// <summary>期滿的質子回國。</summary>
        private void Relieve()
        {
            foreach (Hero h in Heroes)
            {
                if (!h.Pledge || Season - h.Since < Term) continue;
                if (Ours(h) || h.Holder == Player) Tell($"{Lords.Name(h.Realm)}的{h.Name}當質子期滿，從{Lords.Name(h.Holder)}回國");
                Free(h);
            }
        }

        /* ---- 周天子 ---- */

        /// <summary>第一個攻下洛陽的大國得多少金。</summary>
        public const int Tripods = 600;

        /// <summary>第一次有大國攻下洛陽：得到周室的寶器，天下的大國都看不過去。</summary>
        private void Usurp(string realm)
        {
            if (Son != null || Of(realm).Minor) return;
            Son = realm; SonAt = Season;
            Of(realm).Gold += Tripods;
            foreach (Realm r in Realms) if (!r.Dead && !r.Minor && r.Id != realm) Nudge(r.Id, realm, -25);
            Mark($"{Lords.Name(realm)}滅周，取走九鼎，得 {Tripods} 金。各國都不服");
        }

        /// <summary>這一筆邦交說得通：有約的是兩個還在、沒在打仗的大國，臣服的是其中一國，而且一國最多一個宗主、宗主自己不是臣國。存檔讀進來時檢查。</summary>
        internal bool Fits(Pact p)
        {
            bool bound = p.Vassal != null || p.Signed.Any(s => s);
            if (bound && (p.War >= 0 || Of(p.A).Minor || Of(p.B).Minor || Of(p.A).Dead || Of(p.B).Dead)) return false;
            return p.Vassal == null || !p.Signed[(int)Treaty.Pass] && !p.Signed[(int)Treaty.Ally] && (p.Vassal == p.A || p.Vassal == p.B) && Pacts.Count(x => x.Vassal == p.Vassal) == 1 && !VassalsOf(p.Vassal).Any() && LordOf(p.Vassal == p.A ? p.B : p.A) == null;
        }

        /* ---- 進帳 ---- */

        /// <summary>兩國如果互市，兩邊一季各賺多少：較小那一國城收入的二十分之一。路不通就沒有。</summary>
        public int TradeWorth(string a, string b) => Borders(a, b) ? Math.Min(Income(a), Income(b)) / 20 : 0;
        /// <summary>現在的互市，兩邊一季各賺多少。</summary>
        public int TradeOf(string a, string b) => Bound(a, b, Treaty.Trade) ? TradeWorth(a, b) : 0;
        /// <summary>這一國一季要交給宗主多少。沒有宗主是 0。</summary>
        public int Tribute(string vassal) => LordOf(vassal) == null ? 0 : Income(vassal) * Tithe / 100;

        /// <summary>一季和別國的金錢往來，一項一項。</summary>
        public List<(string What, int Gold)> Dealings(string realm)
        {
            var list = new List<(string, int)>();
            if (Of(realm).Minor) return list;
            int trade = Realms.Where(r => r.Id != realm && !r.Dead && !r.Minor).Sum(r => TradeOf(realm, r.Id)), gain = VassalsOf(realm).Sum(Tribute), due = Tribute(realm);
            if (trade != 0) list.Add(("互市", trade));
            if (gain != 0) list.Add(("貢金", gain));
            if (due != 0) list.Add(("納貢", -due));
            return list;
        }
    }
}
