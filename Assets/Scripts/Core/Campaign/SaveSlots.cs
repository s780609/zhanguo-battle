using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Zhanguo.Core.Campaign
{
    /// <summary>存檔放在哪個檔案：三份輪流的自動存檔和十個手動欄位。先寫暫存檔再換名，寫到一半當掉也不會弄壞舊的。</summary>
    public sealed class SaveSlots
    {
        public const int Autos = 3, Slots = 10;

        public sealed class Entry
        {
            public string Name, Player, Date;
            public int Season;
            public DateTime When;
            public bool Empty;
            /// <summary>讀不了的原因，好的是 null。</summary>
            public string Broken;
            public bool Auto => Name.StartsWith("auto", StringComparison.Ordinal);
        }

        private readonly string folder;

        public SaveSlots(string folder) { this.folder = folder; }

        public static string Slot(int i) => "slot" + i;
        private static string AutoName(int season) => "auto" + season % Autos;
        private string PathOf(string name) => Path.Combine(folder, name + ".txt");

        /// <summary>成功是 null，失敗是原因。</summary>
        public string Save(string name, World w)
        {
            try
            {
                Directory.CreateDirectory(folder);
                string path = PathOf(name), temp = path + ".tmp";
                File.WriteAllText(temp, SaveFile.Write(w));
                if (File.Exists(path)) File.Replace(temp, path, null); else File.Move(temp, path);
                return null;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return "存檔失敗：" + e.Message; }
        }

        public string Auto(World w) => Save(AutoName(w.Season), w);

        public World Load(string name, out string why)
        {
            string text;
            try { text = File.ReadAllText(PathOf(name)); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { why = "讀不到檔案：" + e.Message; return null; }
            return SaveFile.Read(text, out why);
        }

        /// <summary>全部的欄位，空的也列出來。</summary>
        public List<Entry> List() => Enumerable.Range(0, Autos).Select(AutoName).Concat(Enumerable.Range(1, Slots).Select(Slot)).Select(Look).ToList();

        private Entry Look(string name)
        {
            var e = new Entry { Name = name, Empty = !File.Exists(PathOf(name)) };
            if (e.Empty) return e;
            e.When = File.GetLastWriteTimeUtc(PathOf(name));
            World w = Load(name, out e.Broken);
            if (w != null) { e.Player = w.Player; e.Date = w.Date; e.Season = w.Season; }
            return e;
        }

        /// <summary>最近存的一份好的存檔，沒有是 null。</summary>
        public Entry Latest() => List().Where(e => !e.Empty && e.Broken == null).OrderByDescending(e => e.When).ThenByDescending(e => e.Season).FirstOrDefault();
    }
}
