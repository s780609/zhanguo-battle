using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core.Campaign
{
    /// <summary>只有一兩件史事用得到的結果。寫法和 Deed 裡常用的一樣：說的、做的、值多少，由同一筆負責。</summary>
    internal static class Deeds
    {
        /// <summary>對象要看當時的情況才知道的，到時候再挑；挑不到（null）就沒有作用。</summary>
        internal static Deed When(Func<World, string, Deed> pick) => new Deed(
            (w, r) => pick(w, r)?.Say(w, r), (w, r) => pick(w, r).Do(w, r), (w, r) => pick(w, r).Worth(w, r), (w, r) => pick(w, r)?.Bar(w, r));

        private static Town At(World w, string town) => w.Towns[Atlas.Of(town).Id];

        /* ---- 打仗 ---- */

        /// <summary>這幾國裡，和 on 有過節、又沒有約擋著的，也一起向 on 開戰。玩家是其中之一就派人去約他，帶 200 金。</summary>
        internal static Deed Along(string on, params string[] who) => Join((w, r) => who.Where(o => w.Regard(o, on) < 0), (w, r) => on);
        /// <summary>這一國也向 foe 開戰，不看交情。</summary>
        internal static Deed Joins(string ally, string foe) => Joins(ally, (w, r) => foe);
        internal static Deed Joins(string ally, Func<World, string, string> foe) => Join((w, r) => new[] { ally }, foe);

        private static Deed Join(Func<World, string, IEnumerable<string>> who, Func<World, string, string> foe)
        {
            string[] Now(World w, string r) => foe(w, r) is string on ? who(w, r).Where(o => o != r && !w.Of(o).Dead && w.NoJoin(o, r, on) == null && (o != w.Player || w.Bars(Ask(w, r, on)) == null)).ToArray() : new string[0];
            string Names(IEnumerable<string> l) => string.Join("、", l.Select(Lords.Name));
            return new Deed(
                (w, r) =>
                {
                    string[] all = Now(w, r), go = all.Where(o => o != w.Player).ToArray();
                    if (all.Length == 0) return null;
                    string on = Lords.Name(foe(w, r));
                    return string.Join("；", new[] { go.Length > 0 ? $"{Names(go)}也向{on}開戰" : null, go.Length < all.Length ? $"約{Lords.Name(w.Player)}一起打{on}" : null }.Where(s => s != null));
                },
                (w, r) =>
                {
                    string on = foe(w, r);
                    foreach (string o in Now(w, r)) if (o == w.Player) w.Propose(Ask(w, r, on)); else w.Declare(o, on);
                },
                (w, r) => Now(w, r).Sum(o => 140 * Math.Min(1.5, w.Power(o) / Math.Max(1, w.Power(r))) * (o == w.Player ? .5 : 1)));
        }
        private static Deal Ask(World w, string from, string foe)
        {
            var d = new Deal { From = from, To = w.Player, Take = { new Term { Kind = Good.War, Who = foe } } };
            if (w.Of(from).Gold >= 200) d.Give.Add(new Term { Kind = Good.Gold, N = 200 });
            return d;
        }

        /// <summary>這些軍隊各少百分之幾，撤圍，退回自己的城。where 是說哪裡的，how 是怎麼輸的。</summary>
        internal static Deed Repelled(Func<World, string, Host[]> which, int percent, string where, string how) => new Deed(
            (w, r) => which(w, r).Length > 0 ? $"{where} −{percent}%，退回自己的城" : null,
            (w, r) => { foreach (Host h in which(w, r)) { w.Ruin(h, percent, how); h.Hold = w.Season + 4; w.Flee(h, null); } },
            (w, r) => which(w, r).Sum(h => World.Worth(h.Troops)) * (.2 + percent / 100.0));

        /// <summary>敵國手上的本國故土，民心少 n。</summary>
        internal static Deed Embers(int n)
        {
            Town[] All(World w, string r) => w.Towns.Where(t => t.Realm != r && Atlas.Natives[t.Place] == r && w.Hostile(r, t.Realm)).ToArray();
            return new Deed((w, r) => All(w, r).Length > 0 ? $"被佔走的城，民心 −{n}" : null, (w, r) => { Town[] all = All(w, r); foreach (Town t in all) t.Mood = Math.Max(0, t.Mood - n);
                string[] ours = all.Where(t => t.Realm == w.Player).Select(t => t.Name).ToArray(); if (ours.Length > 0) w.Tell($"{Lords.Name(r)}國人看到火牛，又有了指望：{string.Join("、", ours)}的民心 −{n}"); }, (w, r) => All(w, r).Length * 120);
        }

        /// <summary>把缺的兵補上，每隊最多補滿編的百分之幾。都滿了就沒有作用。</summary>
        internal static Deed Filled(int percent)
        {
            int By(Troop t) => Math.Min(t.Full - t.N, (int)Math.Round(t.Full * percent / 100.0));
            IEnumerable<Troop> All(World w, string r) => w.HostsOf(r).SelectMany(h => h.Troops);
            return new Deed((w, r) => All(w, r).Sum(By) is int n && n > 0 ? $"補上士兵 {n} 人" : null, (w, r) => { foreach (Troop t in All(w, r)) t.N += By(t); }, (w, r) => All(w, r).Sum(t => By(t) * (double)Army.CostOf(t.Type) / t.Full) * .8);
        }

        /* ---- 城 ---- */

        /// <summary>把一座城給那一國，正在打的話一起停戰。照談判的規矩：都城、被圍的、不接壤的都不能給。那一國是玩家，就派人去問。</summary>
        internal static Deed Ceded(Func<World, string, Town> town, string to)
        {
            Deal Of(World w, string r)
            {
                if (to == r || w.Of(to).Dead || !(town(w, r) is Town t)) return null;
                var d = new Deal { From = r, To = to, Give = { new Term { Kind = Good.Town, N = t.Place } } };
                if (w.AtWar(r, to)) d.Both.Add(new Term { Kind = Good.Truce });
                return d;
            }
            return new Deed(
                (w, r) => Of(w, r) is Deal d ? $"{(to == w.Player ? "提議" : "")}把{town(w, r).Name}給{Lords.Name(to)}{(d.Has(Good.Truce) ? "，停戰" : "")}" : null,
                (w, r) => w.Propose(Of(w, r)),
                (w, r) => -Regent.Prize(w, town(w, r), r) * .3 + (w.AtWar(r, to) ? Regent.WantsPeace(w, r, to) ? 600 : -200 : 0),
                (w, r) => !(Of(w, r) is Deal d) ? "沒有城可以給" : w.Bars(d) ?? (to != w.Player && Regent.Balance(w, d, to) < 0 ? "他們不肯" : null));
        }
        /// <summary>別國把一座城送給我們，兩國停戰八季。</summary>
        internal static Deed Given(string town) => new Deed(
            (w, r) => At(w, town).Realm != r && w.NoCede(At(w, town).Realm, r, At(w, town).Place) == null ? $"{town}歸我們，和{Lords.Name(At(w, town).Realm)}停戰八季" : null, (w, r) => w.Cede(At(w, town), r), (w, r) => Regent.Prize(w, At(w, town), r) * .3);

        /// <summary>把城還給亡了的國家：那一國復國，和我們停戰八季。</summary>
        internal static Deed Restored(string town, string to)
        {
            string No(World w, string r) => At(w, town).Realm != r ? $"{town}不在我們手上" : w.Besieged(At(w, town)) ? $"{town}被圍著" : !w.Of(to).Dead ? $"{Lords.Name(to)}還在" : w.TownsOf(r).Count() < 2 ? $"{town}是最後一座城，不能給" : null;
            return new Deed((w, r) => No(w, r) == null ? $"把{town}還給{Lords.Name(to)}人，{Lords.Name(to)}復國，停戰八季" : null, (w, r) => w.Restore(At(w, town), to), (w, r) => -Regent.Prize(w, At(w, town), r) * .3, No);
        }
        /// <summary>小國的城都歸我們，這一國就沒了。</summary>
        internal static Deed Annexed(string minor) => new Deed(
            (w, r) => w.Of(minor).Dead ? null : $"{string.Join("、", w.TownsOf(minor).Select(t => t.Name))}歸我們，{Lords.Name(minor)}亡國", (w, r) => w.Absorb(minor, r), (w, r) => w.TownsOf(minor).Sum(t => Regent.Prize(w, t, r)) * .4);
        /// <summary>這座城的農田多幾級，最多到頂。</summary>
        internal static Deed Tilled(string town, int n)
        {
            int By(World w, string r) => At(w, town) is Town t && t.Realm == r && w.Bars(t, World.Farm) == null ? Math.Min(n, Works.Of(World.Farm).Most - World.Planned(t, World.Farm)) : 0;
            return new Deed((w, r) => By(w, r) is int k && k > 0 ? $"{town}的農田 +{k} 級" : null, (w, r) => At(w, town).Farm += By(w, r), (w, r) => By(w, r) * 250);
        }

        /* ---- 人 ---- */

        /// <summary>這個人投奔那一國；那一國不在了就只是離開。</summary>
        internal static Deed Turned(string who, string to, int loyal) => new Deed(
            (w, r) => w.Aide(r, who) == null || to == r ? null : w.Of(to).Dead ? $"{who}離開" : $"{who}投奔{Lords.Name(to)}",
            (w, r) => { w.LetGo(w.Aide(r, who)); if (!w.Of(to).Dead) w.Hail(who, to, loyal); Came(w, who, to); }, (w, r) => -World.Price(w.Aide(r, who)) * 1.2);
        /// <summary>來投奔玩家的，跟玩家說一聲。</summary>
        private static void Came(World w, string who, string to) { if (to == w.Player && w.Aide(to, who) != null) w.Tell($"{who}投奔我們"); }
        /// <summary>還沒有人用的這個人，去了那一國。</summary>
        internal static Deed Flees(string who, string to, int loyal) => new Deed(
            (w, r) => w.Unserved(who) && !w.Of(to).Dead ? $"{who}逃到{Lords.Name(to)}" : null, (w, r) => { w.Hail(who, to, loyal); Came(w, who, to); }, (w, r) => -World.Price(w.Epoch.Who(who).Skill) * .2);
        /// <summary>替 from 做事的這個人（還沒有人用也行）跟著過來。玩家的人不會就這樣被叫走。</summary>
        internal static Deed Brought(string who, string from, int loyal) => new Deed(
            (w, r) => w.Aide(from, who) != null && from != w.Player || w.Unserved(who) ? $"{who}替我們做事" : null, (w, r) => { if (w.Aide(from, who) is Hero h) w.LetGo(h); w.Hail(who, r, loyal); }, (w, r) => World.Price(w.Epoch.Who(who).Skill) * .8);
        /// <summary>換 by 去帶 who 的軍隊，who 回都城。</summary>
        internal static Deed Instead(string who, string by)
        {
            Host Led(World w, string r) => w.Aide(r, by) != null && w.Aide(r, who) is Hero h ? w.HostOf(h) : null;
            return new Deed((w, r) => Led(w, r) == null ? null : $"{by}接掌{who}的軍隊", (w, r) => w.Relay(w.Aide(r, by), Led(w, r)), (w, r) => (w.Aide(r, by).Skill[Hero.Lead] - w.Aide(r, who).Skill[Hero.Lead]) * 4);
        }
        /// <summary>記功。</summary>
        internal static Deed Honor(string who, int merit) => new Deed((w, r) => w.Aide(r, who) == null ? null : $"{who}的功勞 +{merit}", (w, r) => w.Credit(w.Aide(r, who), merit), (w, r) => merit);
        /// <summary>那一國的這個人帶兵在外，戰死。</summary>
        internal static Deed Falls(string realm, string who, Func<World, string, Host[]> among)
        {
            Hero Now(World w, string r) => w.Aide(realm, who) is Hero h && among(w, r).Any(x => x.Hero == h) ? h : null;
            return new Deed((w, r) => Now(w, r) == null ? null : $"{who}戰死", (w, r) => { w.Bury(Now(w, r)); if (realm == w.Player) w.Tell($"{who}戰死"); }, (w, r) => World.Price(Now(w, r)) * .4);
        }

        /* ---- 糧 ---- */

        /// <summary>送 k 收的糧給那一國。</summary>
        internal static Deed Lent(double k, string to) => new Deed(
            (w, r) => w.Of(to).Dead ? null : $"糧 −{w.Harvest(r, k)}，送給{Lords.Name(to)}", (w, r) => { int n = w.Harvest(r, k); w.Of(r).Grain -= n; w.Of(to).Grain += n; },
            (w, r) => Regent.Eats(w, r, -w.Harvest(r, k)), (w, r) => w.Of(r).Grain < w.Harvest(r, k) ? "糧不夠" : null);
    }
}
