using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Core.Campaign;

namespace Zhanguo.Tests
{
    public class SaveSlotsTests
    {
        private string folder;
        private SaveSlots slots;

        [SetUp]
        public void Make() => slots = new SaveSlots(folder = Path.Combine(Path.GetTempPath(), "zg" + Guid.NewGuid().ToString("N")));

        [TearDown]
        public void Clean() { if (Directory.Exists(folder)) Directory.Delete(folder, true); }

        [Test]
        public void Nothing_saved_yet()
        {
            Assert.That(slots.Latest(), Is.Null);
            Assert.That(slots.List().Count, Is.EqualTo(SaveSlots.Autos + SaveSlots.Slots));
            Assert.That(slots.List().All(s => s.Empty));
        }

        [Test]
        public void Saved_game_comes_back()
        {
            World w = World.Open("qi", 7);
            w.Season = 5;
            Assert.That(slots.Save(SaveSlots.Slot(3), w), Is.Null);
            SaveSlots.Entry e = slots.List().Single(s => !s.Empty);
            Assert.That((e.Name, e.Player, e.Date), Is.EqualTo((SaveSlots.Slot(3), "qi", w.Date)));
            Assert.That(SaveFile.Write(slots.Load(e.Name, out string why)), Is.EqualTo(SaveFile.Write(w)));
            Assert.That(why, Is.Null);
        }

        /// <summary>自動存檔輪流用三份，留下最近的三次；同一季再存蓋掉同一份。</summary>
        [Test]
        public void Auto_saves_keep_the_last_three()
        {
            World w = World.Open("qi", 7);
            for (int s = 0; s < 5; s++) { w.Season = s; Assert.That(slots.Auto(w), Is.Null); Assert.That(slots.Auto(w), Is.Null); }
            Assert.That(slots.List().Where(e => !e.Empty).Select(e => e.Season).OrderBy(s => s), Is.EqualTo(new[] { 2, 3, 4 }));
            Assert.That(slots.Load(slots.Latest().Name, out _).Season, Is.EqualTo(4));
        }

        /// <summary>新開一局從頭自動存，最新的要認得是新的那局，不是季數大的那局。</summary>
        [Test]
        public void Latest_is_by_time_not_by_season()
        {
            World old = World.Open("qi", 7), fresh = World.Open("chu", 8);
            old.Season = 50;
            slots.Save(SaveSlots.Slot(1), old);
            File.SetLastWriteTimeUtc(Path.Combine(folder, SaveSlots.Slot(1) + ".txt"), DateTime.UtcNow.AddMinutes(-5));
            slots.Auto(fresh);
            Assert.That(slots.Latest().Player, Is.EqualTo("chu"));
        }

        [Test]
        public void Broken_file_says_why_and_is_skipped_by_continue()
        {
            slots.Auto(World.Open("qi", 7));
            slots.Save(SaveSlots.Slot(1), World.Open("chu", 7));
            string path = Path.Combine(folder, SaveSlots.Slot(1) + ".txt");
            File.WriteAllText(path, File.ReadAllText(path).Substring(0, 400));
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(5));
            Assert.That(slots.Load(SaveSlots.Slot(1), out string why), Is.Null);
            Assert.That(why, Is.Not.Null);
            Assert.That(slots.List().Single(e => e.Name == SaveSlots.Slot(1)).Broken, Is.EqualTo(why));
            Assert.That(slots.Latest().Player, Is.EqualTo("qi"));
        }

        /// <summary>寫到一半當掉留下的暫存檔不影響原本的存檔。</summary>
        [Test]
        public void Leftover_temp_file_is_harmless()
        {
            slots.Save(SaveSlots.Slot(1), World.Open("qi", 7));
            File.WriteAllText(Path.Combine(folder, SaveSlots.Slot(1) + ".txt.tmp"), "半");
            Assert.That(slots.Load(SaveSlots.Slot(1), out _), Is.Not.Null);
            Assert.That(slots.Save(SaveSlots.Slot(1), World.Open("chu", 7)), Is.Null);
            Assert.That(slots.Load(SaveSlots.Slot(1), out _).Player, Is.EqualTo("chu"));
        }

        [Test]
        public void Unwritable_folder_reports_instead_of_throwing()
        {
            File.WriteAllText(folder + "x", "");
            try { Assert.That(new SaveSlots(folder + "x").Save(SaveSlots.Slot(1), World.Open("qi", 7)), Is.Not.Null); }
            finally { File.Delete(folder + "x"); }
        }
    }
}
