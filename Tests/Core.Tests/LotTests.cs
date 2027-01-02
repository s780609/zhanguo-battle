using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Art;
using Zhanguo.Core.Campaign;

namespace Zhanguo.Tests
{
    /// <summary>城的圖卡：每一塊地現在是什麼樣子，和圖集裡有沒有它要的畫、字。</summary>
    public class LotTests
    {
        private static (World W, Town Home) Open(int gold = 5000)
        {
            World w = World.Open("qin", 7, 350);
            w.Of("qin").Gold = gold;
            Town t = w.Towns.First(x => x.Name == "咸陽");
            Array.Clear(t.Level, 0, t.Level.Length);
            t.Building = 0; t.Queue.Clear();
            return (w, t);
        }

        private static Lot Of(World w, Town t, int kind) => w.Lots(t).First(l => l.Kind == kind);

        /// <summary>城裡有幾格就有幾張，蓋了的排前面，空地在後面；城牆、糧倉、資源地固定在最後。</summary>
        [Test]
        public void Every_slot_has_a_card()
        {
            (World w, Town t) = Open();
            t.Level[World.Market] = 2;
            Assert.That(w.Build(t.Place, World.Farm), Is.Null);
            Lot[] all = w.Lots(t).ToArray();
            Assert.That(all.Select(l => l.Kind), Is.EqualTo(new[] { World.Farm, World.Market, 0, 0, 0, World.Wall, World.Granary, World.Site }));
            Assert.That(all.Select(l => l.State).Take(3), Is.EqualTo(new[] { LotState.Rising, LotState.Built, LotState.Empty }));
        }

        [Test]
        public void Towns_without_a_site_have_no_site_card()
        {
            World w = World.Open("qin", 7, 350);
            foreach (Town t in w.Towns)
            {
                Lot[] all = w.Lots(t).ToArray();
                Assert.That(all.Any(l => l.Kind == World.Site), Is.EqualTo(World.SiteOf(t) != Yield.None), t.Name);
                Assert.That(all.Count(l => l.Kind == 0 || Works.Of(l.Kind).Slot), Is.EqualTo(Math.Max(World.Slots(t), w.Filled(t))), t.Name);
            }
        }

        /// <summary>正在蓋的：還剩幾季、蓋了幾成，一季一季往上長。</summary>
        [Test]
        public void A_rising_building_shows_how_far_it_got()
        {
            (World w, Town t) = Open();
            t.Level[World.Farm] = 1;
            Assert.That(w.Build(t.Place, World.Farm), Is.Null);
            Lot l = Of(w, t, World.Farm);
            Assert.That((l.State, l.Level, l.Left), Is.EqualTo((LotState.Rising, 1, 2)));
            Assert.That(l.Share, Is.EqualTo(0));
            w.Season++;
            l = Of(w, t, World.Farm);
            Assert.That(l.Left, Is.EqualTo(1)); Assert.That(l.Share, Is.EqualTo(.5).Within(1e-9));
        }

        /// <summary>錢不夠要說差多少，剛好夠就能蓋。</summary>
        [Test]
        public void Says_how_much_gold_is_missing()
        {
            (World w, Town t) = Open(0);
            int price = w.PriceOf(t, World.Wall).Gold;
            w.Of("qin").Gold = price - 30;
            Lot l = Of(w, t, World.Wall);
            Assert.That((l.State, l.Short, l.Ready), Is.EqualTo((LotState.Bare, 30, false)));
            Assert.That(w.Build(t.Place, World.Wall), Is.EqualTo("金不夠"));
            w.Of("qin").Gold = price;
            Assert.That(Of(w, t, World.Wall).Ready);
            Assert.That(w.Build(t.Place, World.Wall), Is.Null);
        }

        /// <summary>前面還有在蓋的，就先排著，輪到才付錢，所以不算差錢。</summary>
        [Test]
        public void Queued_work_is_paid_when_its_turn_comes()
        {
            (World w, Town t) = Open();
            Assert.That(w.Build(t.Place, World.Wall), Is.Null);
            w.Of("qin").Gold = 0;
            Assert.That(Of(w, t, World.Granary).Short, Is.EqualTo(0));
            Assert.That(Of(w, t, World.Granary).Ready);
            Assert.That(w.Build(t.Place, World.Granary), Is.Null);
            Assert.That(Of(w, t, World.Granary).State, Is.EqualTo(LotState.Waiting));
        }

        /// <summary>卡上說能不能蓋，和真的下命令的結果一樣。</summary>
        [Test]
        public void Ready_means_the_order_is_accepted()
        {
            var dice = new Random(5);
            for (int round = 0; round < 60; round++)
            {
                (World w, Town t) = Open(dice.Next(0, 900));
                for (int k = 1; k < World.Kinds; k++) if (k != World.Site || World.SiteOf(t) != Yield.None) t.Level[k] = dice.Next(Works.Of(k).Most + 1) * dice.Next(2);
                for (int i = dice.Next(7); i > 0; i--) w.Build(t.Place, dice.Next(1, World.Kinds));
                w.Of("qin").Gold = dice.Next(0, 900);
                for (int k = 1; k < World.Kinds; k++)
                {
                    Lot l = w.LotOf(t, k);
                    int gold = w.Of("qin").Gold;
                    string save = SaveFile.Write(w), no = w.Build(t.Place, k);
                    Assert.That(no == null, Is.EqualTo(l.Ready), $"第 {round} 回的{Works.Of(k).Name}：卡上說{(l.Ready ? "能蓋" : l.Why ?? $"差 {l.Short}")}，下命令卻是「{no}」");
                    w = SaveFile.Read(save, out _); t = w.Towns[t.Place];
                    Assert.That(w.Of("qin").Gold, Is.EqualTo(gold));
                }
            }
        }

        /// <summary>一級一級列出來：蓋好的、正在蓋的、排隊的、下一級、以後的，價錢照現在算。</summary>
        [Test]
        public void Lists_every_level_of_a_building()
        {
            (World w, Town t) = Open();
            t.Level[World.Camp] = 1;
            Assert.That(w.Steps(t, World.Camp).Select(s => s.State), Is.EqualTo(new[] { StepState.Done, StepState.Next, StepState.Later }));
            Assert.That(w.Steps(t, World.Camp)[1].Gold, Is.EqualTo(w.PriceOf(t, World.Camp).Gold));
            w.Build(t.Place, World.Camp);
            Assert.That(w.Steps(t, World.Camp).Select(s => s.State), Is.EqualTo(new[] { StepState.Done, StepState.Rising, StepState.Next }));
            w.Build(t.Place, World.Camp);
            Assert.That(w.Steps(t, World.Camp).Select(s => s.State), Is.EqualTo(new[] { StepState.Done, StepState.Rising, StepState.Waiting }));
        }

        /* ---- 圖集 ---- */

        private static string Art => Path.Combine(TestContext.CurrentContext.TestDirectory, "../../../../../Assets/Resources/Art");

        /// <summary>每座城的每一種建設、每一級都有設色和白描，名字也都寫過。</summary>
        [Test]
        public void Every_building_has_its_picture_and_its_name()
        {
            World w = World.Open("qin", 7, 350);
            foreach (Town t in w.Towns)
                foreach (Work k in Works.All)
                {
                    if (k.Kind == World.Site && World.SiteOf(t) == Yield.None) continue;
                    for (int n = 1; n <= k.Most; n++) Assert.That(WorkSheet.Pictures, Does.Contain(WorkSheet.Picture(t, k.Kind, n)), $"{t.Name}的{k.Name} {n} 級");
                    Assert.That(WorkSheet.Words, Does.Contain(k.Kind == World.Site ? Works.Sites[World.SiteOf(t)].Name : k.Name));
                }
            Assert.That(WorkSheet.Picture(w.Towns.First(t => t.Name == "成都"), World.Site, 1), Is.EqualTo("well1").Or.EqualTo("grain1").Or.EqualTo("iron1"));
        }

        /// <summary>格子都在圖裡面，也不會互相蓋到。</summary>
        [Test]
        public void Cells_fit_and_do_not_overlap()
        {
            ScrollSheet.Cell[] all = WorkSheet.Cells.ToArray();
            for (int i = 0; i < all.Length; i++)
            {
                ScrollSheet.Cell a = all[i];
                Assert.That(a.X >= 0 && a.Y >= 0 && a.X + a.W <= WorkSheet.SizeX && a.Y + a.H <= WorkSheet.SizeY, $"第 {i} 格超出去了");
                for (int j = 0; j < i; j++) Assert.That(a.X + a.W <= all[j].X || all[j].X + all[j].W <= a.X || a.Y + a.H <= all[j].Y || all[j].Y + all[j].H <= a.Y, $"第 {i} 格和第 {j} 格疊在一起");
            }
        }

        /// <summary>圖檔是照現在的排法拼的，解得開，每張畫都畫滿了，白描比設色單調。</summary>
        [Test]
        public void The_sheet_is_up_to_date()
        {
            byte[] file = File.ReadAllBytes(Path.Combine(Art, WorkSheet.File + ".bytes"));
            Assert.That(WorkSheet.StampOf(file), Is.EqualTo(WorkSheet.Stamp()), "加了建設或改了名字，要重拼：dotnet run -c Release --project tools/cards -- --works");
            byte[] raw = WorkSheet.Open(file);
            Assert.That(raw.Length, Is.EqualTo(WorkSheet.Bytes));
            // 一格 4×4 點的兩個端點色（565）紅藍相差多少、差得多不平均（白描整張一個色調），和平均多透明；貼圖是由下往上存的
            (double Spread, double Solid) Look(ScrollSheet.Cell c)
            {
                double sum = 0, square = 0, solid = 0; int n = 0;
                for (int y = c.Y / 4 + 2; y < (c.Y + c.H) / 4 - 2; y++)
                    for (int x = c.X / 4 + 2; x < (c.X + c.W) / 4 - 2; x++, n++)
                    {
                        int at = ((WorkSheet.SizeY / 4 - 1 - y) * (WorkSheet.SizeX / 4) + x) * 16, v = raw[at + 8] | raw[at + 9] << 8;
                        double tone = (v >> 11) / 31.0 - (v & 31) / 31.0;
                        sum += tone; square += tone * tone;
                        solid += Math.Max(raw[at], raw[at + 1]) / 255.0;
                    }
                return (Math.Sqrt(Math.Max(0, square / n - sum / n * sum / n)), solid / n);
            }
            foreach (string p in WorkSheet.Pictures)
            {
                var colour = Look(WorkSheet.At(p, false)); var line = Look(WorkSheet.At(p, true));
                Assert.That(colour.Solid, Is.GreaterThan(.99), p + " 沒有畫滿");
                Assert.That(line.Solid, Is.GreaterThan(.99), p + " 的白描沒有畫滿");
                Assert.That(colour.Spread, Is.GreaterThan(line.Spread * 1.5), p + " 的設色和白描放反了");
            }
            foreach (string t in WorkSheet.Words) Assert.That(Look(WorkSheet.Word(t)).Solid, Is.InRange(.02, .8), $"「{t}」沒寫上去");
        }
    }
}
