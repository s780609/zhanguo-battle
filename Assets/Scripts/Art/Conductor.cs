using System;
using System.Collections.Generic;
using System.Linq;
using Zhanguo.Core;

namespace Zhanguo.Art
{
    /// <summary>現在該放哪一種音樂。</summary>
    public enum Mood { None, Menu, Eve, Battle, Fierce, Peril, Win, Lost }

    /// <summary>
    /// 選曲：看戰況決定放哪一種音樂，每一種有好幾首輪流放。不碰 Unity，實際播放在 Sounds。
    /// 開打前是佈陣的曲子；接戰換戰鼓；混戰到最激烈時再換；我方快撐不住時轉悲壯；分出勝負各有一首。
    /// </summary>
    public sealed class Conductor
    {
        /// <summary>一首至少放幾秒才會因為戰況換掉，不然戰況忽高忽低時會一直換。</summary>
        public const double Least = 22;
        /// <summary>打得越來越兇時不用等那麼久：氣氛要跟得上。</summary>
        public const double Rise = 10;
        /// <summary>同一種戰況拖得久，一首放這麼久就換下一首。曲子是越後面越激昂的，所以讓它放完。</summary>
        public const double Most = 150;
        /// <summary>多少比例的人正在打算激戰、降到多少才算緩下來；我方比對方多折損多少算危急。</summary>
        private const double Hot = .13, Warm = .08, Bad = .18, Better = .08, Quiet = 15;      // 量過九場：接戰時一成多，最激烈時兩到四成

        /// <summary>檔名在 Resources/Sound，原曲見 tools/build_sounds.py，自己編的見 tools/build_music.py。</summary>
        public static readonly IReadOnlyDictionary<Mood, string[]> Songs = new Dictionary<Mood, string[]>
        {
            [Mood.Menu] = new[] { "music_menu" },
            [Mood.Eve] = new[] { "music_eve1", "music_eve2" },
            [Mood.Battle] = new[] { "music_march", "music_battle1", "music_battle2" },
            [Mood.Fierce] = new[] { "music_storm", "music_gallop", "music_fierce1" },
            [Mood.Peril] = new[] { "music_stand", "music_peril1" },
            [Mood.Win] = new[] { "music_win" },
            [Mood.Lost] = new[] { "music_lost" },
        };

        private readonly Func<double> random;
        private readonly Dictionary<Mood, List<string>> bags = new Dictionary<Mood, List<string>>();
        private string last;
        private double held, calm, look;

        public Conductor(Func<double> random) { this.random = random; }

        public Mood Mood { get; private set; }
        /// <summary>該放的曲子，null 是安靜。</summary>
        public string Song { get; private set; }
        /// <summary>這種只有一首，要放到底，不必提早換。</summary>
        public bool Alone => Mood == Mood.None || Songs[Mood].Length == 1;
        /// <summary>打得多激烈，0 到 1，慢慢變。音樂的大小跟著它。</summary>
        public double Heat { get; private set; }

        /// <summary>雙方正在打的人佔全部的幾成。</summary>
        public static double Engaged(Battle w)
        {
            double busy = 0, all = 0;
            foreach (Unit u in w.Units) if (u.Live) { all += u.Men.Count; busy += Math.Min(u.Busy, u.Men.Count); }
            return all > 0 ? busy / all : 0;
        }

        /// <summary>我方比對方多折損多少（潰逃的也算折損），負的是我方佔上風。</summary>
        public static double Behind(Battle w)
        {
            double Left(int side) => w.Units.Where(u => u.Side == side && u.Live).Sum(u => u.Men.Count) / (double)Math.Max(1, w.Total[side]);
            return Left(1) - Left(0);
        }

        public void Menu() { if (Mood != Mood.Menu) Play(Mood.Menu); }
        public void End(bool win) => Play(win ? Mood.Win : Mood.Lost);
        /// <summary>新的一場。</summary>
        public void Reset() { if (Mood != Mood.Menu) { Mood = Mood.None; Song = null; } Heat = calm = look = 0; }      // 選單裡換地圖也會重來，曲子不用斷

        /// <summary>一首快放完了：同一種再挑一首。勝負的曲子只放一次。</summary>
        public void Next()
        {
            if (Mood == Mood.Win || Mood == Mood.Lost) Song = null;
            else if (Mood != Mood.None) Play(Mood);
        }

        /// <summary>戰鬥中每幀呼叫。</summary>
        public void Fight(Battle w, double dt)
        {
            held += dt;
            double now = Engaged(w);
            Heat += (now - Heat) * Math.Min(1, dt / 4);
            bool met = w.Units.Count(u => u.Busy > 4) > 1;
            calm = met ? 0 : calm + dt;
            if (Mood == Mood.None || Mood == Mood.Menu || Mood == Mood.Win || Mood == Mood.Lost) { Play(met ? Mood.Battle : Mood.Eve); return; }
            if ((look += dt) < .5) return;
            look = 0;
            Mood want = Mood;
            double behind = Behind(w);
            if (Mood == Mood.Eve ? !met : calm > Quiet) want = Mood.Eve;
            else if (behind > (Mood == Mood.Peril ? Better : Bad)) want = Mood.Peril;
            else want = Heat > (Mood == Mood.Fierce ? Warm : Hot) ? Mood.Fierce : Mood.Battle;
            if (want != Mood && held >= (Mood == Mood.Battle && want == Mood.Fierce ? Rise : Least) || held >= Most && want != Mood.Eve) Play(want);
        }

        private void Play(Mood mood)
        {
            if (!bags.TryGetValue(mood, out List<string> bag)) bags[mood] = bag = new List<string>();
            if (bag.Count == 0) bag.AddRange(Songs[mood]);
            var pick = bag.Where(s => s != last).ToList();
            if (pick.Count == 0) { bag.AddRange(Songs[mood].Where(s => !bag.Contains(s))); pick = bag.Where(s => s != last).ToList(); }
            if (pick.Count == 0) pick = bag;      // 這種只有一首
            Song = last = pick[Math.Min(pick.Count - 1, (int)(random() * pick.Count))];
            bag.Remove(Song);
            Mood = mood;
            held = 0;
        }
    }

    /// <summary>戰場上發生的事配哪一種短音效。</summary>
    public static class Clatter
    {
        /// <summary>每一種有幾個錄音，檔名是種類加編號。</summary>
        public static readonly (string Name, int Count)[] Kinds =
        {
            ("clash", 10), ("strike", 10), ("pole", 6), ("shield", 6), ("arrow", 4), ("die", 10), ("horse", 5), ("horn", 3), ("volley", 3), ("crash", 3), ("shout", 3),
            ("loose", 6), ("twang", 6), ("whiz", 6), ("cock", 4), ("bamboo", 5), ("unroll", 2), ("rollup", 2),
        };

        /// <summary>近戰的一擊。砍中皮甲是悶的；格擋看兩邊拿什麼：刀劍互碰是金屬聲，長兵互碰是木桿，一長一短各半。roll 是 0 到 1 的亂數。</summary>
        public static string Of(BattleEvent e, double roll)
        {
            if (e.Kind == EventKind.Block) return "shield";
            if (e.Kind == EventKind.Hit) return e.Arrow != null ? "arrow" : "strike";
            double wood = (Shaft(e.By) + Shaft(e.U)) / 2;
            return roll < wood ? "pole" : "clash";
        }

        private static double Shaft(Unit u) => u != null && u.T.Arm == Arm.Pole ? 1 : 0;

        /// <summary>射手放箭：騎射用弓，其他是弩。</summary>
        public static string Loose(UnitType t) => t.Cav ? "twang" : "loose";
    }
}
