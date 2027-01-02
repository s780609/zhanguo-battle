using System;
using System.Collections.Generic;

namespace Zhanguo.Core.Theater
{
    public enum Work { Farm, Camp, Market, Wall }

    /// <summary>正在蓋的東西，或正在練的一隊。</summary>
    public sealed class Job
    {
        public Work Work;
        /// <summary>招兵時是兵種，建設時是 null。</summary>
        public string Type;
        public double Done, Need;
        public double Part => Math.Min(1, Done / Need);
    }

    /// <summary>一座城，和城外歸它的地。</summary>
    public sealed class City
    {
        public readonly int Id;
        public readonly string Name;
        /// <summary>城圈。換人守、牆升級時整個換掉，位置不變。</summary>
        public Fort Fort { get; internal set; }
        public Gate Gate { get; internal set; }
        public int Side => Fort.Holder;
        /// <summary>農田、兵營、市各幾級；城牆看 Fort.Level。</summary>
        public readonly int[] Built = new int[3];
        /// <summary>正在蓋的，一次一樣。</summary>
        public Job Building { get; internal set; }
        /// <summary>排著隊練的兵，一次練一隊。</summary>
        public readonly List<Job> Hiring = new List<Job>();
        /// <summary>還能徵多少人。</summary>
        public double People;
        /// <summary>城下有敵軍；正在攻防；攻方的器械造好幾成。</summary>
        public bool Threat { get; internal set; }
        public bool Siege { get; internal set; }
        public double Craft { get; internal set; }
        /// <summary>上一次看到敵軍是什麼時候；名字叫到第幾隊。</summary>
        internal double Seen = -999;
        internal int Count;

        internal City(int id, string name, Fort fort, params int[] built)
        {
            Id = id; Name = name; Fort = fort; Gate = new Gate(Storm.Gate[fort.Level]);
            Array.Copy(built, Built, built.Length);
            People = Most * .6;
        }

        public int Level(Work w) => w == Work.Wall ? Fort.Level : Built[(int)w];

        public double Most => 240 + Built[(int)Work.Farm] * 160;
        /// <summary>每一季收多少金、多少人可以徵。</summary>
        public double Gold => 160 + Built[(int)Work.Market] * 90 + Built[(int)Work.Farm] * 30;
        public double Births => 90 + Built[(int)Work.Farm] * 80;

        /// <summary>城外的建設蓋在哪裡：中心、從中心到邊（東西、南北）。城牆沒有自己的地方。</summary>
        public (double X, double Z, double Rx, double Rz) Plot(Work w) => Plot(Fort, w);

        public static (double X, double Z, double Rx, double Rz) Plot(Fort f, Work w) =>
            w == Work.Farm ? (f.West - 100, f.ZOf(-50), 78, 84) :
            w == Work.Camp ? (f.Mid + 176, f.ZOf(58), 27, 30) : (f.Mid - 182, f.ZOf(66), 30, 28);

        /// <summary>這一點是哪一種建設的地，都不是就是 null。</summary>
        public Work? On(double x, double z)
        {
            for (int k = 0; k < 3; k++) { var p = Plot((Work)k); if (Math.Abs(x - p.X) < p.Rx && Math.Abs(z - p.Z) < p.Rz) return (Work)k; }
            return null;
        }

        public double X => Fort.Mid;
        public double Z => Fort.ZOf(-Fort.Back / 2);
    }

    /// <summary>建設和招兵的價錢、工期，還有什麼時候招得到什麼兵。</summary>
    public static class Prices
    {
        /// <summary>一季幾秒。</summary>
        public const double Season = 600;
        private static readonly int[][] Gold = { new[] { 200, 400, 700 }, new[] { 200, 400, 700 }, new[] { 250, 500, 800 }, new[] { 150, 350, 600 } };
        private static readonly double[] Seasons = { .4, .8, 1.2 };
        public static readonly string[] Names = { "農田", "兵營", "市", "城牆" };
        public static readonly string[] Gives =
        {
            "多住人：每級每季多 80 人可以徵，多收 30 金。",
            "練兵快三分之一。一級能招弩兵和騎兵，二級能招戰車和本國的精兵。",
            "每級每季多收 90 金。",
            "牆更高，門更厚。",
        };

        public const int Most = 3;
        /// <summary>再升一級要多少金、幾秒；滿級是 null。</summary>
        public static (int Gold, double Time)? Next(Work w, int level) => level >= Most ? ((int, double)?)null : (Gold[(int)w][level], Seasons[level] * Season);

        public static int Hire(string type) => Units.Cost[type].Hire;
        /// <summary>招一隊要徵多少人。戰車一輛三個人。</summary>
        public static int Men(string type) => Army.UnitSize(type) * (Units.Types[type].Big ? 3 : 1);
        public static double Time(string type, int camp) => (60 + Hire(type) * .4) / (1 + camp / 3.0);
        /// <summary>兵營要幾級才招得到。</summary>
        public static int Needs(string type, string state) => type == States.All[state].Elite || type == "che" ? 2 : type == "nu" || type == "qi" ? 1 : 0;
    }
}
