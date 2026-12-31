using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core.Campaign
{
    /// <summary>合縱：幾國聯手對付獨大的那一國。同一時間最多一個。</summary>
    public sealed class League
    {
        public string Target;
        /// <summary>第一個是發起的那一國。</summary>
        public List<string> Members = new List<string>();
        /// <summary>哪一季成立；對象已經連續幾季不再獨大。</summary>
        public int Since, Calm;
    }

    /// <summary>獨大、合縱與連橫。</summary>
    public sealed partial class World
    {
        /// <summary>國力到了第二名的 Looms 倍，而且有 Vast 座城，就是一國獨大；掉到 Fades 倍以下才不算。</summary>
        public const double Looms = 1.4, Fades = 1.2;
        public const int Vast = 7;
        /// <summary>退出合縱以後幾季不能再加入；對象連續幾季不再獨大，合縱就散。</summary>
        public const int Shut = 8, Calmed = 4;
        /// <summary>合縱的國家和獨大的那國開戰以後，軍隊戰力多這麼多：同仇敵愾。</summary>
        public const double Fury = .06;

        /// <summary>一國獨大的是誰，沒有是 null。</summary>
        public string Feared;
        /// <summary>現在的合縱，沒有是 null。</summary>
        public League Union;

        /// <summary>還在的大國。</summary>
        public IEnumerable<string> Great => Realms.Where(r => !r.Dead && !r.Minor).Select(r => r.Id);
        public bool InUnion(string realm) => Union != null && Union.Members.Contains(realm);
        /// <summary>兩國一起合縱。</summary>
        public bool Leagued(string a, string b) => a != b && InUnion(a) && InUnion(b);
        /// <summary>合縱至少要幾國：三國；只剩三個大國時，兩國就行。</summary>
        public int Quorum => Great.Count() > 3 ? 3 : 2;

        /* ---- 獨大 ---- */

        private (string Who, double Power)[] Strongest() => Great.Select(r => (r, Power(r))).OrderByDescending(x => x.Item2).ToArray();

        /// <summary>國力第一的是誰、是第二名的幾倍。只剩一國時算 0 倍。</summary>
        public (string Who, double Times) Lead()
        {
            (string Who, double Power)[] rank = Strongest();
            return (rank.FirstOrDefault().Who, rank.Length < 2 ? 0 : rank[0].Power / Math.Max(1, rank[1].Power));
        }

        /// <summary>每季看一次：有沒有一國獨大，合縱該不該散。</summary>
        internal void Judge()
        {
            (string Who, double Power)[] rank = Strongest();
            if (Feared != null)
            {
                double mine = rank.FirstOrDefault(x => x.Who == Feared).Power, rest = rank.Where(x => x.Who != Feared).Select(x => x.Power).DefaultIfEmpty(0).Max();
                if (mine < rest * Fades) { Tell($"{Lords.Name(Feared)}不再一國獨大"); Feared = null; }
            }
            if (Feared == null && rank.Length > 1 && rank[0].Power >= rank[1].Power * Looms && TownsOf(rank[0].Who).Count() >= Vast)
            {
                Feared = rank[0].Who;
                foreach (var x in rank.Skip(1)) Nudge(x.Who, Feared, -20);
                Mark($"{Lords.Name(Feared)}一國獨大，各國都有戒心");
            }
            if (Union == null) return;
            Union.Calm = Feared == Union.Target ? 0 : Union.Calm + 1;
            if (Union.Calm >= Calmed) Disband($"{Lords.Name(Union.Target)}不再獨大，合縱散了");
        }

        /* ---- 合縱 ---- */

        /// <summary>by 請 to 加入合縱。還沒有合縱的，就是兩國一起發起。</summary>
        public static Deal Invite(string by, string to) => new Deal { From = by, To = to, Take = { new Term { Kind = Good.Join } } };

        /// <summary>realm 為什麼不能加入 with 的合縱（還沒有合縱時，是和它一起發起）；null 是可以。</summary>
        public string NoEnlist(string realm, string with)
        {
            string target = Union?.Target ?? Feared;
            if (target == null) return "沒有哪一國獨大，不用合縱";
            if (Of(realm).Dead || Of(with).Dead || Of(realm).Minor || Of(with).Minor) return "小國不會加入合縱";
            if (realm == target || with == target) return $"合縱就是要對付{Lords.Name(target)}";
            if (InUnion(realm)) return $"{Lords.Name(realm)}已經在合縱裡了";
            if (Union != null && !InUnion(with)) return $"{Lords.Name(with)}不在合縱裡";
            if (Season < Of(realm).Away) return $"{Lords.Name(realm)}退出過合縱，還要 {Of(realm).Away - Season} 季才能再加入";
            return Kin(realm, target) ? $"{Lords.Name(realm)}和{Lords.Name(target)}是自己人，要先解除同盟或主從" : null;
        }

        /// <summary>肯跟 by 一起合縱的電腦國家。玩家要問他本人，不算在裡面。</summary>
        public List<string> Eager(string by) => Great.Where(r => r != by && r != Player && NoEnlist(r, by) == null && Regent.Balance(this, Invite(by, r), r) >= 0).ToList();

        /// <summary>by 為什麼號召不了合縱；null 是可以。</summary>
        public string NoRally(string by)
        {
            if (Union != null) return "已經有合縱了";
            if (Feared == null) return "沒有哪一國獨大，不用合縱";
            string other = Great.FirstOrDefault(r => r != by && r != Feared);
            if (other == null) return "沒有別的國家了";
            return NoEnlist(by, other) ?? Short(Eager(by));
        }

        /// <summary>連發起的那一國在內，國數夠不夠。</summary>
        private string Short(List<string> with) => with.Count + 1 >= Quorum ? null : $"至少要 {Quorum} 國，現在肯加入的" + (with.Count == 0 ? "一國也沒有" : $"只有{string.Join("、", with.Select(Lords.Name))}");

        /// <summary>號召合縱：一國一國問，肯的一起加入。</summary>
        public string Rally(string by)
        {
            string no = NoRally(by);
            if (no == null) Found(by, Eager(by));
            return no;
        }

        private void Found(string by, List<string> with)
        {
            Union = new League { Target = Feared, Since = Season };
            int ended = with.Prepend(by).Sum(r => Enlist(r).Count);
            Mark($"{string.Join("、", Union.Members.Select(Lords.Name))}合縱，聯手對付{Lords.Name(Feared)}{(ended == 0 ? "" : "，彼此停戰")}");
        }

        /// <summary>加入合縱：和裡面的國家本來在打的仗都停下來。回傳停了哪幾國的。</summary>
        private List<string> Enlist(string realm)
        {
            List<string> foes = Union.Members.Where(m => AtWar(m, realm)).ToList();
            foreach (string m in foes) Peace(m, realm, true);
            Union.Members.Add(realm);
            return foes;
        }

        /// <summary>談成了加入合縱：已經有合縱就加進去，還沒有就和對方一起發起。</summary>
        private void JoinWith(string realm, string with)
        {
            if (Union == null) { Found(with, Eager(with).Append(realm).Distinct().ToList()); return; }
            List<string> foes = Enlist(realm);
            Tell($"{Lords.Name(realm)}加入合縱，對付{Lords.Name(Union.Target)}{(foes.Count == 0 ? "" : $"，和{string.Join("、", foes.Select(Lords.Name))}停戰")}");
        }

        /// <summary>自己退出合縱：失信，而且八季內不能再加入。</summary>
        public string Quit(string realm)
        {
            if (!InUnion(realm)) return "不在合縱裡";
            Tell($"{Lords.Name(realm)}退出合縱");
            Walk(realm);
            return null;
        }

        private void Walk(string realm)
        {
            Shame(realm, 15);
            foreach (string m in Union.Members) if (m != realm) Nudge(m, realm, -10);
            Depart(realm);
        }

        private void Depart(string realm)
        {
            Union.Members.Remove(realm);
            Of(realm).Away = Season + Shut;
            if (Union.Members.Count < 2) Disband("合縱只剩一國，散了");
        }

        /// <summary>合縱散了：曾經聯手的，四季內互不宣戰。</summary>
        private void Disband(string why)
        {
            List<string> was = Union.Members;
            Union = null;
            for (int i = 0; i < was.Count; i++)
                for (int k = i + 1; k < was.Count; k++)
                {
                    Pact p = Tie(was[i], was[k]);
                    if (p.War < 0) p.TruceUntil = Math.Max(p.TruceUntil, Season + Parting);
                }
            Tell(why);
        }

        /// <summary>合縱裡有一國在和對象打，其他國兩季內要跟進。還在停戰的不用。</summary>
        private void Rouse()
        {
            if (Union == null) return;
            string foe = Union.Target, first = Union.Members.Find(m => AtWar(m, foe));
            if (first == null) return;
            foreach (string m in Union.Members)
            {
                if (AtWar(m, foe) || Between(m, foe)?.TruceUntil > Season || Calls.Any(c => c.Who == m && c.Foe == foe)) continue;
                Calls.Add(new Call { Who = m, Foe = foe, For = first, Until = Season + 2 });
                if (m == Player) Tell($"合縱的{Lords.Name(first)}已經和{Lords.Name(foe)}開戰，請我們出兵");
            }
        }

        /// <summary>這件求援是合縱裡來的。</summary>
        private bool Banded(Call c) => Union != null && c.Foe == Union.Target && Leagued(c.Who, c.For);

        /// <summary>這個合縱說得通：至少兩國、都還在、不含對象，也沒有和對象是自己人或彼此在打的。存檔讀進來時檢查。</summary>
        internal bool Fits(League u) => u.Members.Count >= 2 && u.Members.Distinct().Count() == u.Members.Count && !Of(u.Target).Dead && !u.Members.Contains(u.Target)
            && u.Members.All(m => !Of(m).Dead && !Sworn(m, u.Target) && !u.Members.Any(x => AtWar(m, x)));
    }
}
