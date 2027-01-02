using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using Zhanguo.Art;
using Zhanguo.Core;

namespace Zhanguo.Tests
{
    public class CardTests
    {
        private static byte[] Read(string name)
        {
            string file = Path.Combine(Drill.Repo(), "Assets/Resources/Art", name + ".bytes");
            return File.Exists(file) ? File.ReadAllBytes(file) : null;
        }

        [Test]
        public void Every_unit_has_its_own_place_on_the_sheet_for_each_look()
        {
            foreach (string s in States.Order)
            {
                var seen = new HashSet<(int, int)>();
                foreach (string t in Army.Roster(s).Append(CardSheet.General))
                    for (int crack = Tally.Whole; crack <= Tally.Snapped; crack++)
                    {
                        (int x, int y) = CardSheet.Cell(s, t, crack);
                        Assert.That(seen.Add((x, y)), $"{s} {t} {crack} 和別張重疊");
                        Assert.That(x >= 0 && y >= 0 && x + CardSheet.Wide <= CardSheet.SizeX && y + CardSheet.High <= CardSheet.SizeY);
                    }
            }
        }

        /// <summary>換了牌的圖卻忘了重算，遊戲裡看到的就還是舊的。</summary>
        [Test]
        public void Tallies_were_made_from_the_current_pictures()
        {
            byte[] Picture(string name) => File.ReadAllBytes(Path.Combine(Drill.Repo(), "tools/cards", CardSheet.Picture(name)));
            foreach (string s in States.Order)
            {
                byte[] file = Read(CardSheet.File(s));
                Assert.That(file, Is.Not.Null, s);
                Assert.That(CardSheet.StampOf(file), Is.EqualTo(CardSheet.Stamp(s, Picture)), $"{s} 的牌換過圖了，請重跑 dotnet run -c Release --project tools/cards");
            }
            Assert.That(Read(CardSheet.Glow)?.Length, Is.EqualTo(CardSheet.GlowWide * CardSheet.GlowHigh));
            Assert.That(Read(CardSheet.Coin)?.Length, Is.EqualTo(CardSheet.CoinSize * CardSheet.CoinSize * 8));
        }

        /// <summary>這一塊 4 × 4 裡有沒有看得穿的點。DXT5 每塊的第二個位元組是最低的透明度；圖是從最底下一列排起的。</summary>
        private static bool Open(byte[] raw, int x, int y) => raw[((CardSheet.SizeY - 1 - y) / 4 * (CardSheet.SizeX / 4) + x / 4) * 16 + 1] == 0;

        [Test]
        public void Every_tally_is_solid_until_it_snaps_in_two()
        {
            foreach (string s in States.Order)
            {
                byte[] raw = CardSheet.Open(Read(CardSheet.File(s)));
                Assert.That(raw.Length, Is.EqualTo(CardSheet.Bytes));
                foreach (string t in Army.Roster(s).Append(CardSheet.General))
                    for (int crack = Tally.Whole; crack <= Tally.Snapped; crack++)
                    {
                        (int x, int y) = CardSheet.Cell(s, t, crack);
                        // 牌身中間（避開右邊的齒和缺角）從上看到下，有幾行看得穿
                        int gaps = Enumerable.Range(10, 28).Count(c => Enumerable.Range(28, 36).Any(r => Open(raw, x + c * 4, y + r * 4)));
                        Assert.That(gaps, Is.EqualTo(crack == Tally.Snapped ? 28 : 0), $"{s} {t} {crack}");
                        Assert.That(Open(raw, x + 1, y + 1), "角落要是透明的");
                    }
            }
        }

        [Test]
        public void A_tally_cracks_as_morale_falls_and_snaps_on_rout()
        {
            int look = Tally.Whole;
            int Fall(double morale, bool rout = false) => look = Tally.Next(look, morale, rout);
            Assert.That(Fall(80), Is.EqualTo(Tally.Whole));
            Assert.That(Fall(Pace.Waver), Is.EqualTo(Tally.Whole), "還沒動搖");
            Assert.That(Fall(Pace.Waver - 1), Is.EqualTo(Tally.Cracked), "動搖就裂");
            Assert.That(Fall(Tally.Ruin - 1), Is.EqualTo(Tally.Ruined), "快要潰逃");
            Assert.That(Fall(Tally.Ruin - 1, true), Is.EqualTo(Tally.Snapped), "潰逃");
            Assert.That(Tally.Ruin, Is.InRange(Pace.RoutAt + 5, Pace.Waver - 5), "潰逃前要看得到");
        }

        [Test]
        public void A_tally_mends_when_the_men_rally()
        {
            Assert.That(Tally.Next(Tally.Snapped, 35, false), Is.EqualTo(Tally.Cracked), "整隊回來，還是動搖的");
            Assert.That(Tally.Next(Tally.Ruined, 90, false), Is.EqualTo(Tally.Whole));
            Assert.That(Tally.Next(Tally.Cracked, Pace.Waver + Tally.Heal, false), Is.EqualTo(Tally.Whole));
        }

        [Test]
        public void A_tally_does_not_flicker_when_morale_hovers_at_the_line()
        {
            foreach (double line in new[] { Pace.Waver, Tally.Ruin })
            {
                int look = Tally.Next(Tally.Whole, line + 1, false), changes = 0;
                for (int i = 0; i < 40; i++)
                {
                    int next = Tally.Next(look, line + (i % 2 == 0 ? -2 : 2), false);
                    if (next != look) changes++;
                    look = next;
                }
                Assert.That(changes, Is.EqualTo(1), $"士氣在 {line} 上下跳");
            }
        }

        [Test]
        public void Ordinary_words_stay_a_second_and_urgent_ones_cut_in()
        {
            var w = new Word();
            Assert.That(w.Say("迎敵", false, 10), Is.EqualTo("迎敵"));
            Assert.That(w.Say("交戰", false, 10.3), Is.EqualTo("迎敵"), "還不到一秒");
            Assert.That(w.Say("交戰", false, 11.1), Is.EqualTo("交戰"));
            Assert.That(w.Say("動搖", true, 11.2), Is.EqualTo("動搖"), "急的馬上換");
            Assert.That(w.Say("", false, 11.5), Is.EqualTo("動搖"), "換回來也要等");
            Assert.That(w.Say("", false, 12.3), Is.Empty);
        }

        /// <summary>擠在一起的小旗最多往上疊兩層，不能像塔一樣擋住戰場。</summary>
        [Test]
        public void Crowded_flags_do_not_pile_up_into_a_tower()
        {
            (double, double)[] at = Enumerable.Range(0, 12).Select(i => (500.0 + i, 400.0 + i * 2)).ToArray();
            Assert.That(Spread.Up(at, 30, 24).Max(), Is.GreaterThan(200), "不設上限會疊很高");
            Assert.That(Spread.Up(at, 30, 24, 48).Max(), Is.LessThanOrEqualTo(48));
            Assert.That(Spread.Up(new[] { (0.0, 0.0), (5.0, 0.0) }, 30, 24, 48).Max(), Is.EqualTo(24).Within(.01), "兩面還是要分開");
        }
    }
}
