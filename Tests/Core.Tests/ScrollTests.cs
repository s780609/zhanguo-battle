using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Art;
using Zhanguo.Core;

namespace Zhanguo.Tests
{
    /// <summary>主選單的竹簡：怎麼攤開、怎麼捲起來。</summary>
    public class ScrollTests
    {
        private const int Slips = 7;

        [Test]
        public void Rolled_up_shows_nothing_and_unrolled_shows_every_slip()
        {
            for (int i = 0; i < Slips; i++)
            {
                Assert.That(Unroll.Shows(i, Unroll.Length(Slips, 0)), Is.False, $"還捲著就看得到第 {i} 支");
                Assert.That(Unroll.Shows(i, Unroll.Length(Slips, 1)), Is.True, $"攤開了卻看不到第 {i} 支");
            }
        }

        /// <summary>還沒完全攤平的那支簡要整支藏在捲筒底下，不能從左邊露出來，也不能突然冒出一截。</summary>
        [Test]
        public void A_slip_appears_only_while_the_roll_still_covers_it()
        {
            for (double share = 0; share <= 1; share += .001)
            {
                double length = Unroll.Length(Slips, share), middle = Unroll.Middle(length);
                for (int i = 0; i < Slips; i++)
                {
                    double right = i * Unroll.Pitch, left = right + Unroll.Pitch;
                    if (Unroll.Shows(i, length)) Assert.That(left <= length + .01 || left < middle + Unroll.Radius * .9, $"攤開 {share:P1} 時第 {i} 支從捲筒左邊露出來");
                    else Assert.That(right >= middle - Unroll.Radius - .01, $"攤開 {share:P1} 時第 {i} 支該出現了");
                }
            }
        }

        /// <summary>捲筒走多遠就要轉多少，不然看起來像在滑。走過一支簡背的寬度，剛好換成下一支簡背到同一個位置。</summary>
        [Test]
        public void The_roll_turns_exactly_as_far_as_it_travels()
        {
            double one = 2 * Math.PI * Unroll.Radius / Unroll.Staves;
            List<Unroll.Face> a = Unroll.Faces(100), b = Unroll.Faces(100 + one);
            Assert.That(b.Count, Is.EqualTo(a.Count));
            for (int i = 0; i < a.Count; i++)
            {
                Assert.That(b[i].Left, Is.EqualTo(a[i].Left).Within(1e-6));
                Assert.That(b[i].Stave, Is.EqualTo((a[i].Stave + 1) % Unroll.Staves), "轉過一支之後要換下一支簡背");
            }
            Unroll.Face before = Unroll.Faces(100).First(f => f.Stave == a[a.Count / 2].Stave), after = Unroll.Faces(104).First(f => f.Stave == before.Stave);
            Assert.That(after.Left, Is.LessThan(before.Left), "往左攤開時，看得見的這一面也往左轉");
        }

        [Test]
        public void The_roll_has_no_gaps_and_is_lit_from_the_left()
        {
            for (double length = 0; length < 400; length += 3.7)
            {
                List<Unroll.Face> f = Unroll.Faces(length);
                Assert.That(f.Count, Is.InRange(4, 6));
                for (int i = 1; i < f.Count; i++) Assert.That(f[i].Left, Is.EqualTo(f[i - 1].Right).Within(1e-9), "面和面之間有縫");
                Assert.That(f.All(x => x.Right > x.Left && x.Left >= -Unroll.Radius - 1e-9 && x.Right <= Unroll.Radius + 1e-9));
                Assert.That(f[0].Left, Is.LessThan(-Unroll.Radius * .8)); Assert.That(f[f.Count - 1].Right, Is.GreaterThan(Unroll.Radius * .8));
            }
        }

        /// <summary>看起來要是圓的：最亮的地方偏左，兩邊都暗下去，右邊最暗；相鄰兩面的明暗接得起來，又看得出一支一支。</summary>
        [Test]
        public void The_roll_looks_round()
        {
            for (double length = 0; length < 400; length += 3.7)
            {
                List<Unroll.Face> f = Unroll.Faces(length);
                Assert.That(f.All(x => Math.Min(x.From, x.To) > .1 && Math.Max(x.From, x.To) < 1.2));
                Unroll.Face top = f.OrderByDescending(x => x.From + x.To).First();
                Assert.That((top.Left + top.Right) / 2, Is.InRange(-45, 5), "光從左邊來");
                Assert.That(f[0].From, Is.LessThan(Math.Max(top.From, top.To) - .3), "左邊緣要暗下去");
                Assert.That(f[f.Count - 1].To, Is.LessThan(.35), "右邊緣最暗");
                for (int i = 1; i < f.Count; i++) Assert.That(Math.Abs(f[i].From - f[i - 1].To), Is.InRange(0, .32), "相鄰兩面差太多");
            }
        }

        /// <summary>換一篇要先捲起來，捲到底才換字，然後自己攤開。</summary>
        [Test]
        public void Turning_to_another_page_rolls_up_before_the_words_change()
        {
            var r = new Rolling();
            int swaps = 0;
            double Run(double seconds) { double t = 0; for (; t < seconds; t += .02) if (r.Step(.02)) { swaps++; Assert.That(r.Share, Is.Zero, "還看得到字就換掉了"); } return t; }
            Assert.That(r.Share, Is.Zero); Assert.That(r.Open, Is.False);
            Run(1.2);
            Assert.That(r.Open, Is.True); Assert.That(swaps, Is.Zero);
            r.Up(); r.Up();      // 連按兩下也只換一次
            Assert.That(r.Open, Is.False, "正在收的時候不能再按");
            Run(.3);
            Assert.That(swaps, Is.EqualTo(1));
            Run(.7);
            Assert.That(r.Open, Is.True); Assert.That(swaps, Is.EqualTo(1));
        }

        /// <summary>從別的頁面回主選單，不用再等剛開遊戲時那麼慢的一次。</summary>
        [Test]
        public void Coming_back_to_the_menu_unrolls_faster()
        {
            var r = new Rolling(true);
            for (int i = 0; i < 7; i++) r.Step(.1);
            Assert.That(r.Open, Is.True);
        }

        /// <summary>還沒攤開就換頁：不用等，馬上換字。</summary>
        [Test]
        public void Turning_the_page_while_still_rolled_up_changes_the_words_at_once()
        {
            var r = new Rolling();
            r.Up();
            Assert.That(r.Step(.016), Is.True);
        }

        /* ---- 圖 ---- */

        [Test]
        public void Pieces_on_the_sheet_do_not_overlap()
        {
            var all = ScrollSheet.Cells.ToList();
            Assert.That(all.Count, Is.EqualTo(ScrollSheet.Fronts + ScrollSheet.Backs + ScrollSheet.Strips.Length + 9));
            foreach (ScrollSheet.Cell c in all) Assert.That(c.X >= 4 && c.Y >= 4 && c.X + c.W <= ScrollSheet.SizeX - 4 && c.Y + c.H <= ScrollSheet.SizeY - 4, $"({c.X}, {c.Y}) 太靠邊");
            for (int i = 0; i < all.Count; i++)
                for (int j = 0; j < i; j++)
                {
                    ScrollSheet.Cell a = all[i], b = all[j];
                    Assert.That(a.X >= b.X + b.W + 4 || b.X >= a.X + a.W + 4 || a.Y >= b.Y + b.H + 4 || b.Y >= a.Y + a.H + 4, $"第 {i} 塊和第 {j} 塊太近，縮小時會混到旁邊");
                }
        }

        /// <summary>字要寫在兩道編繩之間，也不能寫出竹簡外面。</summary>
        [Test]
        public void Words_stay_between_the_cords()
        {
            foreach (ScrollSheet.Strip s in ScrollSheet.Strips)
                foreach (ScrollSheet.Column c in ScrollSheet.Columns(s))
                {
                    double top = c.Top + (c.Pitch - c.Size) / 2, low = c.Top + c.Pitch * c.Text.Length - (c.Pitch - c.Size) / 2;
                    Assert.That(Math.Abs(c.X) + c.Size / 2, Is.LessThan(ScrollSheet.SlipWide / 2 - 1), $"「{c.Text}」太寬");
                    foreach (double cord in Unroll.Cords) Assert.That(low < cord - 6 || top > cord + 8, $"「{c.Text}」（{top:F0}–{low:F0}）壓到 {cord} 那道繩");
                    Assert.That(top > 80 && low < 720, $"「{c.Text}」（{top:F0}–{low:F0}）超出上下兩道繩");
                }
            Assert.That(ScrollSheet.Strips.Select(s => s.Id).Distinct().Count(), Is.EqualTo(ScrollSheet.Strips.Length));
        }

        private static byte[] File() => System.IO.File.ReadAllBytes(Path.Combine(Drill.Repo(), "Assets/Resources/Art", ScrollSheet.File + ".bytes"));

        /// <summary>改了竹簡上的字，圖就要重畫。</summary>
        [Test]
        public void The_picture_was_made_from_the_current_words() =>
            Assert.That(ScrollSheet.StampOf(File()), Is.EqualTo(ScrollSheet.Stamp()), "請執行 dotnet run -c Release --project tools/cards -- --scroll 後一起 commit");

        [Test]
        public void The_sheet_opens_and_every_piece_is_drawn()
        {
            byte[] raw = ScrollSheet.Open(File());
            Assert.That(raw.Length, Is.EqualTo(ScrollSheet.Bytes));
            // DXT5 一塊 16 位元組，第一個是最不透明的那一階；從最底下一列排起
            int Alpha(double x, double y) => raw[((ScrollSheet.SizeY - 1 - (int)y) / 4 * (ScrollSheet.SizeX / 4) + (int)x / 4) * 16];
            double Full(ScrollSheet.Cell c) { int n = 0, on = 0; for (int y = c.Y + 2; y < c.Y + c.H; y += 4) for (int x = c.X + 2; x < c.X + c.W; x += 4) { n++; if (Alpha(x, y) > 100) on++; } return on / (double)n; }
            for (int i = 0; i < ScrollSheet.Fronts; i++) Assert.That(Full(ScrollSheet.Front(i)), Is.GreaterThan(.95), $"第 {i} 支簡");
            for (int i = 0; i < ScrollSheet.Backs; i++) Assert.That(Full(ScrollSheet.Back(i)), Is.GreaterThan(.95), $"第 {i} 支簡背");
            Assert.That(Full(ScrollSheet.Board), Is.GreaterThan(.97));
            Assert.That(Full(ScrollSheet.Cord), Is.InRange(.3, .8));
            for (int i = 0; i < 4; i++) Assert.That(Full(ScrollSheet.Tag(i / 2, i % 2 > 0)), Is.InRange(.6, .95));
            void Written(ScrollSheet.Cell c, ScrollSheet.Column l)
            {
                for (int k = 0; k < l.Text.Length; k++)
                {
                    double n = l.Size * ScrollSheet.Scale, x = c.X + c.W / 2.0 + l.X * ScrollSheet.Scale - n / 2, y = c.Y + (l.Top + l.Pitch * k + (l.Pitch - l.Size) / 2) * ScrollSheet.Scale;
                    Assert.That(Full(new ScrollSheet.Cell((int)x, (int)y, (int)n, (int)n)), Is.InRange(l.Text[k] == '一' ? .08 : .12, .95), $"「{l.Text[k]}」沒寫上去，或糊成一團");
                }
            }
            foreach (ScrollSheet.Strip s in ScrollSheet.Strips) foreach (ScrollSheet.Column l in ScrollSheet.Columns(s)) Written(ScrollSheet.Ink(s.Id), l);
            Written(ScrollSheet.Tree, ScrollSheet.Epitaph);
        }

        /// <summary>白樹上的字寫在樹幹中間，不會寫到圖外面去。</summary>
        [Test]
        public void The_words_for_the_tree_fit_their_piece()
        {
            ScrollSheet.Column e = ScrollSheet.Epitaph;
            Assert.That(e.Text, Is.EqualTo("龐涓死于此樹之下"));
            Assert.That(e.Top, Is.GreaterThan(4)); Assert.That((e.Top + e.Pitch * e.Text.Length) * ScrollSheet.Scale, Is.LessThan(ScrollSheet.Tree.H - 4));
            Assert.That(e.Size * ScrollSheet.Scale, Is.InRange(ScrollSheet.Tree.W * .6, ScrollSheet.Tree.W * .85));
            Assert.That(ScrollSheet.Tree.W / (double)ScrollSheet.Tree.H, Is.EqualTo(Scenery.WritingWide / Scenery.WritingHigh).Within(.003), "字會被拉寬或壓扁");
        }
    }
}
