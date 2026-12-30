using System;
using System.Collections.Generic;

namespace Zhanguo.Core
{
    /// <summary>共用的小算式。單位是公尺；x 向東，z 向南，朝向 a 的方向是 (cos a, sin a)。</summary>
    public static class M
    {
        // 各平台的三角函數在最後一位可能不同，混戰會把差異放大。先捨入到 float，同樣的亂數在哪裡都打出同樣的結果。
        public static double Sin(double a) => (float)Math.Sin(a);
        public static double Cos(double a) => (float)Math.Cos(a);
        public static double Exp(double a) => (float)Math.Exp(a);
        public static double Atan2(double y, double x) => (float)Math.Atan2(y, x);

        public static double Hyp(double a, double b) => Math.Sqrt(a * a + b * b);

        public static double Clamp(double v, double a, double b) => v < a ? a : v > b ? b : v;

        public static double Smooth(double a, double b, double v)
        {
            double t = Clamp((v - a) / (b - a), 0, 1);
            return t * t * (3 - 2 * t);
        }

        public static double AngDiff(double d) => Atan2(Sin(d), Cos(d));

        public static double Gauss(Func<double> random) => (random() + random() + random() + random() - 2) * 1.2;

        public static double Mix(double a, double b, double k) => a + (b - a) * k;

        /// <summary>穩定排序：鍵相同時保留原本的先後。List.Sort 不保證這件事，隊形會因此亂跳。</summary>
        public static void StableSort<T>(List<T> list, Func<T, double> key)
        {
            int n = list.Count;
            var keys = new Key[n];
            var items = list.ToArray();
            for (int i = 0; i < n; i++) keys[i] = new Key { Value = key(items[i]), Index = i };
            Array.Sort(keys);
            for (int i = 0; i < n; i++) list[i] = items[keys[i].Index];
        }

        private struct Key : IComparable<Key>
        {
            public double Value;
            public int Index;

            public int CompareTo(Key o)
            {
                int c = Value.CompareTo(o.Value);
                return c != 0 ? c : Index.CompareTo(o.Index);
            }
        }
    }
}
