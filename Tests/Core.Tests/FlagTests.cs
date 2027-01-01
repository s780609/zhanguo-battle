using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Zhanguo.Art;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;

namespace Zhanguo.Tests
{
    /// <summary>軍旗的圖、花樣和形狀。</summary>
    public class FlagTests
    {
        private static byte[] Art(string file) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, file + ".bytes"));

        /// <summary>一格圖上有墨的面積占幾成。</summary>
        private static double Ink(byte[] b, int size, int cell) => b.Skip(cell * size * size).Take(size * size).Sum(v => v / 255.0) / (size * size);

        /// <summary>最外圈 wide 點裡最深的一點。</summary>
        private static int Rim(byte[] b, int size, int cell, int wide)
        {
            int most = 0;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    if (Math.Min(Math.Min(x, y), Math.Min(size - 1 - x, size - 1 - y)) < wide) most = Math.Max(most, b[(cell * size + y) * size + x]);
            return most;
        }

        /// <summary>七個旗徽都有畫、都不一樣，外圈是空的，貼在旗面上才不會有切邊；最後一張雲紋上下接得起來。</summary>
        [Test]
        public void The_marks_are_drawn_with_a_clear_edge()
        {
            const int size = 256;
            byte[] b = Art("emblems");
            Assert.That(b.Length, Is.EqualTo(8 * size * size));
            for (int i = 0; i < 7; i++)
            {
                Assert.That(Ink(b, size, i), Is.InRange(.08, .6), $"第 {i} 個");
                Assert.That(Rim(b, size, i, 4), Is.Zero, $"第 {i} 個的外圈");
                for (int j = 0; j < i; j++)
                    Assert.That(Enumerable.Range(0, size * size).Sum(k => Math.Abs(b[i * size * size + k] - b[j * size * size + k]) / 255.0) / (size * size), Is.GreaterThan(.1), $"{i} 和 {j} 太像");
            }
            Assert.That(Ink(b, size, 7), Is.InRange(.08, .6), "雲紋");
            for (int x = 0; x < size; x++) Assert.That(b[7 * size * size + x] + b[8 * size * size - 1 - x], Is.Zero, "雲紋上下要接得起來");
        }

        [Test]
        public void The_brush_characters_are_drawn_with_a_clear_edge()
        {
            const int size = 128;
            byte[] b = Art("glyphs");
            Assert.That(b.Length % (size * size), Is.Zero);
            for (int i = 0; i < b.Length / (size * size); i++)
            {
                Assert.That(Ink(b, size, i), Is.InRange(.1, .4), $"第 {i} 個字太細或糊成一團");
                Assert.That(Rim(b, size, i, 1), Is.Zero, $"第 {i} 個字的外圈");
            }
        }

        /// <summary>每個國名、每個帶兵的人的第一個字，旗上都寫得出來。少了字，那面旗就是空白的。</summary>
        [Test]
        public void Every_name_that_can_fly_on_a_flag_has_its_character()
        {
            string code = Regex.Match(File.ReadAllText(Path.Combine(Drill.Repo(), "Assets/Scripts/Game/Kit.cs")), "string Glyphs = ([^;]+);").Groups[1].Value;
            string glyphs = string.Concat(Regex.Matches(code, "\"([^\"]+)\"").Select(m => m.Groups[1].Value));
            Assert.That(glyphs.Distinct().Count(), Is.EqualTo(glyphs.Length), "Kit.Glyphs 有重複的字");
            var names = new List<string> { Clash.Nameless };
            names.AddRange(States.All.Values.SelectMany(s => new[] { s.Name, s.General }));
            names.AddRange(World.Open("", 1).Realms.Select(r => Lords.Name(r.Id)));
            names.AddRange(Epoch.All.SelectMany(e => e.People).Select(e => e.Name));
            names.AddRange(States.Order.SelectMany(s => Enumerable.Range(0, 60).Select(k => Roster.Name(s, k))));      // 名冊用完以後湊出來的人
            names.AddRange(Army.Maling().Armies.SelectMany(a => a.Units).Select(u => u.General));
            Assert.That(string.Concat(names.Where(n => n != null).Select(n => n[0]).Distinct().Where(c => glyphs.IndexOf(c) < 0)), Is.Empty, "Kit.Glyphs 少了這些字，補上後重跑 tools/build_text.py");
            Assert.That(Art("glyphs").Length, Is.EqualTo(glyphs.Length * 128 * 128), "glyphs.bytes 和 Kit.Glyphs 對不上，重跑 tools/build_text.py");
        }

        /* ---- 旗徽和配色 ---- */

        /// <summary>弩為狗旗、車為龍旗、騎為鳥旗、劍盾為羽旗、竟士（精銳）為虎旗；戟兵書上沒有，用交叉的戟。</summary>
        [Test]
        public void Every_unit_type_has_the_mark_from_Mozi()
        {
            var want = new Dictionary<string, Emblem>
            {
                ["nu"] = Emblem.Hound, ["jinnu"] = Emblem.Hound, ["che"] = Emblem.Dragon, ["qi"] = Emblem.Bird, ["beidi"] = Emblem.Bird, ["qishe"] = Emblem.Bird, ["dao"] = Emblem.Plumes, ["dun"] = Emblem.Plumes,
                ["wuzu"] = Emblem.Tiger, ["ruishi"] = Emblem.Tiger, ["xijia"] = Emblem.Tiger, ["jiji"] = Emblem.Tiger, ["ji"] = Emblem.Halberds,
            };
            Assert.That(want.Keys, Is.EquivalentTo(Units.Types.Keys), "加了兵種要決定它的旗徽");
            foreach (KeyValuePair<string, Emblem> w in want)
            {
                Assert.That(FlagArt.MarkOf(w.Key, false), Is.EqualTo(w.Value), w.Key);
                Assert.That(FlagArt.MarkOf(w.Key, true), Is.EqualTo(Emblem.Mask), "主將的旗一律是獸面");
            }
        }

        /// <summary>以後加的兵種照它的特性挑，不用改旗子的程式。</summary>
        [Test]
        public void A_new_kind_of_unit_still_gets_a_mark()
        {
            Assert.That(FlagArt.MarkOf(new UnitType { Arm = Arm.Pole }, false), Is.EqualTo(Emblem.Halberds));
            Assert.That(FlagArt.MarkOf(new UnitType { Arm = Arm.Pole }, true), Is.EqualTo(Emblem.Tiger));
            Assert.That(FlagArt.MarkOf(new UnitType { Arm = Arm.Bow }, true), Is.EqualTo(Emblem.Hound));
            Assert.That(FlagArt.MarkOf(new UnitType { Cav = true, Arm = Arm.Bow }, false), Is.EqualTo(Emblem.Bird));
        }

        private static double Light(int hex) { var c = new Rgb(hex); return c.R * .299 + c.G * .587 + c.B * .114; }

        [Test]
        public void The_seven_states_keep_their_colours([Values("qin", "chu", "qi", "yan", "zhao", "wei", "han")] string state)
        {
            Colours c = FlagArt.Of(state);
            Palette p = Palette.Of[state];
            Assert.That((c.Cloth, c.Dark, c.Trim), Is.EqualTo((p.Cloth, p.Dark, p.Trim)));
            Assert.That(Math.Abs(Light(c.Ink) - Light(c.Cloth)), Is.GreaterThan(.35), "字要從底色跳出來");
        }

        [Test]
        public void Small_realms_fly_their_own_colour([Values("zhou", "song", "wey", "lu", "zhongshan", "yue", "yiqu", "shu", "ba")] string realm)
        {
            Colours c = FlagArt.Of(realm);
            Assert.That(c.Cloth, Is.EqualTo(RealmProps.Dye(realm)));
            Assert.That(Math.Abs(Light(c.Ink) - Light(c.Cloth)), Is.GreaterThan(.35), "字要從底色跳出來");
            Assert.That(Light(c.Dark), Is.LessThan(Light(c.Cloth) * .7), "靠杆的邊要比底深");
        }

        /* ---- 形狀 ---- */

        [Test]
        public void The_tails_hang_side_by_side_from_the_outer_edge([Values(4, 6)] int tails)
        {
            ClothMesh m = FlagArt.Cloth(tails);
            Assert.That(m.T.Length / 3, Is.InRange(200, 700));
            Assert.That(m.T, Is.All.InRange(0, m.V.Length - 1));
            foreach (ClothVtx v in m.V) Assert.That(v.U, Is.InRange(0f, 1f));
            ClothVtx[] each = m.V.Where(v => v.Tail > 0).GroupBy(v => v.Tail).OrderBy(g => g.Key).Select(g => g.First()).ToArray();
            Assert.That(each.Select(v => v.Tail), Is.EqualTo(Enumerable.Range(1, tails)));
            double top = 1;
            foreach (ClothVtx v in each)      // 第一條在最上面
            {
                Assert.That(v.Root + v.Half, Is.LessThanOrEqualTo(top + 1e-6), $"第 {v.Tail} 條和上面那條疊到");
                Assert.That(v.Half, Is.GreaterThan(.05), "太細");
                top = v.Root - v.Half;
            }
            Assert.That(top, Is.GreaterThanOrEqualTo(0));
        }

        /// <summary>橫木撐住整條上緣，手握的那一段是細的；纓和羽毛會晃，杆子不會。</summary>
        [Test]
        public void The_staff_holds_the_whole_top_edge([Values(0, 5, 7)] int plumes)
        {
            const double length = 4.45;
            double big = plumes == 7 ? FlagArt.Grand : 1, wide = FlagArt.Wide * big, yard = length - FlagArt.Hang;
            MeshData m = FlagArt.Staff(FlagArt.Of("wei"), length, wide, FlagArt.High * big, big, plumes);
            double Off(V3 p) => Math.Sqrt(p.X * p.X + p.Z * p.Z);
            Assert.That(m.P.Min(p => p.Y), Is.EqualTo(0).Within(1e-6));
            Assert.That(m.P.Max(p => p.Y), Is.GreaterThan(length + (plumes == 7 ? .7 : .4)), "杆頂的矛頭或羽毛");
            Assert.That(m.P.Where(p => p.Y > yard && p.Y < yard + .12).Max(p => p.X), Is.GreaterThan(wide), "橫木要伸到旗面外緣");
            Assert.That(m.P.Where(p => p.Y < .85).Max(Off), Is.LessThan(.04), "手握的地方");
            Assert.That(m.P.Where(p => p.Y < yard - .1 && p.X < wide - .1).Max(Off), Is.LessThan(.3), "旗面前面不能有東西擋著");
            Assert.That(m.Sway.Count, Is.EqualTo(m.P.Count));
            Assert.That(m.P.Zip(m.Sway, (p, s) => (p, s)).Where(o => o.p.Y < 2).All(o => o.s == 0), "杆子不會晃");
            Assert.That(m.Sway.Max(), Is.GreaterThan(.1f));
            Assert.That(m.P.Count / 3 + FlagArt.Cloth(FlagArt.Tails(plumes == 7)).T.Length / 3, Is.LessThan(3000));
        }
    }
}
