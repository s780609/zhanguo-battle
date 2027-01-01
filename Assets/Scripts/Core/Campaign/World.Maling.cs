using System;
using System.Linq;

namespace Zhanguo.Core.Campaign
{
    /// <summary>馬陵的局：魏國在打別國，那一國向齊國求救，龐涓正好帶兵在外。</summary>
    public sealed class Trap
    {
        /// <summary>向齊國求救的那一國。</summary>
        public string Prey;
        /// <summary>龐涓、孫臏。</summary>
        public Hero Bait, Sage;
        /// <summary>龐涓帶的軍隊、齊國派去的軍隊。</summary>
        public Host Chasers, Ambushers;
        /// <summary>伏擊成功的機會，比兩個人的智。</summary>
        public double Odds => M.Clamp(.5 + (Sage.Skill[Hero.Wit] - Bait.Skill[Hero.Wit]) / 100.0, .3, .9);
        /// <summary>齊國帶兵的人怎麼稱呼。</summary>
        public string Lead => Ambushers.General ?? "齊軍的裨將";
        /// <summary>親自指揮的話，幾種打完的結果。</summary>
        public string Stakes => $"打贏而且龐涓戰死：他的軍隊 −{World.Routed}%，和伏擊成功一樣。讓他逃了：−{World.Beaten}%。打輸：{Lead}的軍隊 −{World.Missed}%。不管輸贏，哪一邊的主將戰死就真的死了";
    }

    /// <summary>馬陵之戰：減灶誘敵湊不湊得成、打完怎麼樣。可以交給田忌、孫臏，也可以親自打現成的那一關。</summary>
    public sealed partial class World
    {
        /// <summary>龐涓中伏戰死、只是打敗他、伏擊失手，輸的那一邊各損失百分之幾。</summary>
        internal const int Routed = 70, Beaten = 50, Missed = 40;

        /// <summary>「減灶」問的是哪一支軍隊（Host.Id）：玩家先把龐涓調走，要撤圍的也還是它。</summary>
        public int Chase = -1;

        /// <summary>現在的馬陵的局，湊不成是 null。</summary>
        public Trap Maling() => Maling(out _);

        /// <summary>湊不成的話，why 說缺什麼。</summary>
        internal Trap Maling(out string why)
        {
            var t = new Trap { Bait = Aide("wei", "龐涓"), Sage = Aide("qi", "孫臏") };
            t.Chasers = t.Bait == null ? null : HostOf(t.Bait);
            t.Ambushers = HostsOf("qi").Where(h => h.Troops.Count > 0 && !Sealed(h.Cell)).OrderByDescending(h => h.General == "田忌").ThenByDescending(h => h.Hero != null).ThenByDescending(h => Worth(h.Troops, h.Guard)).FirstOrDefault();
            string siege = t.Chasers == null || t.Chasers.Siege < 0 ? null : Towns[t.Chasers.Siege].Realm, lord = t.Chasers == null ? null : Lord(t.Chasers.Cell);
            t.Prey = Realms.Where(r => !r.Minor && !r.Dead && r.Id != "qi" && Hostile("wei", r.Id) && !AtWar("qi", r.Id)).OrderByDescending(r => r.Id == siege).ThenByDescending(r => r.Id == lord).ThenBy(r => Power(r.Id)).FirstOrDefault()?.Id;
            why = t.Sage == null ? "孫臏不在齊國" : t.Prey == null ? "魏國沒有在打別國" : Breaks("qi", "wei") is string vows ? $"齊、魏有約：{vows}" : t.Ambushers == null ? "齊國沒有軍隊可以派"
                : t.Chasers == null || TownAt(t.Chasers) != null ? Absent : null;
            return why == null ? t : null;
        }
        private const string Absent = "龐涓沒有帶兵在外";

        /// <summary>「減灶」還要不要答。停戰了、打下城進城了、求救的那國或孫臏不在了，就不用；只是玩家自己先把龐涓調走，還是要答。</summary>
        internal bool Lured() { Maling(out string why); return (why == null || why == Absent) && Aide("wei", "龐涓") != null && Find(Chase) is Host h && TownAt(h) == null; }

        /// <summary>
        /// 玩家的齊國親自打完馬陵：won 打贏了，slain 龐涓死了，lost 我們帶兵的人死了。
        /// 回傳結果是什麼；現在不是在等這一仗，或已經湊不成，就什麼都不做，回傳 null。
        /// </summary>
        public string Spring(bool won, bool slain, bool lost)
        {
            if (Affair != "maling" || Bar(Matter.Options[0]) != null) return null;
            Trap t = Maling();
            Option o = Matter.Options[0];
            Affair = null;
            Mark(o.News);
            foreach (Deed d in o.Deeds.Take(o.Deeds.Length - 1)) d.Do(this, Player);      // 最後一筆就是伏擊，已經親自打過了
            return Spring(t, won, slain, lost);
        }

        /// <summary>照伏擊的機會擲骰。玩家是魏的話，先問他追不追。</summary>
        internal void Ambush(bool asked)
        {
            Trap t = Maling();
            if (!asked && Player == "wei") { Affair = "chase"; Chase = t.Chasers.Id; Of("wei").Told = Season; return; }
            bool won = Luck.Next() < t.Odds;
            Spring(t, won, won, false);
        }

        private string Spring(Trap t, bool won, bool slain, bool lost)
        {
            int merit = 30 + Math.Min(100, (int)(Worth(t.Chasers.Troops) / 20));
            Hero son = won && slain ? Aide("wei", "太子申") : null;
            string said;
            if (won)
            {
                Cull(t.Chasers, slain ? Routed : Beaten);
                said = slain ? $"龐涓中了齊軍的埋伏戰死，魏軍損失{Tenths(Routed)}" : $"魏軍中了齊軍的埋伏，損失{Tenths(Beaten)}，龐涓逃走";
                Laurel(t.Ambushers.Hero, merit);
                if (t.Ambushers.Hero != t.Sage) Laurel(t.Sage, merit);
            }
            else
            {
                Cull(t.Ambushers, Missed);
                said = $"齊軍伏擊失手，損失{Tenths(Missed)}" + (slain ? "，不過龐涓也戰死了" : "");
                if (!slain) Laurel(t.Bait, merit);
            }
            if (son != null) said += "，太子申被俘";
            if (lost) said += $"，{t.Lead}戰死";
            Mark("馬陵之戰：" + said);
            if (slain) Bury(t.Bait);
            if (son != null) Seize(son, "qi", 1);
            if (won) Flee(t.Chasers, "qi");
            if (lost && t.Ambushers.Hero != null) Bury(t.Ambushers.Hero);
            if (Player == "qi" ? won : Player == "wei" && !won) Won++; else if (Player == "qi" || Player == "wei") Lost++;
            return said;
        }

        private static string Tenths(int percent) => "零一二三四五六七八九"[percent / 10] + "成";
    }
}
