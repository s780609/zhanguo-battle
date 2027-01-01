using System;
using System.Collections.Generic;

namespace Zhanguo.Core.Campaign
{
    /// <summary>一格進不進得去。Stop 是別人的控制範圍：走得進去，但這一季到此為止。</summary>
    public enum Entry { Free, Stop, Shut }

    /// <summary>自由行軍：移動範圍、找路、一季走到哪。誰擋住誰由呼叫的人用 rule 決定。</summary>
    public static class Marching
    {
        /// <summary>一季有幾點；沿平路一公里一點。想讓軍隊走遠或走近就改這裡。</summary>
        public const double Season = 100;
        /// <summary>軍隊、城、有守軍的關控制周圍幾公里。</summary>
        public const double Zone = 25;

        /// <summary>這麼多點走得到的每一格，和各要花幾點。</summary>
        public static Dictionary<int, double> Reach(Terrain t, int from, double points, Func<int, Entry> rule)
        {
            (double[] cost, _) = Spread(t, from, -1, points, rule);
            var reach = new Dictionary<int, double>();
            for (int c = 0; c < cost.Length; c++) if (!double.IsInfinity(cost[c])) reach[c] = cost[c];
            return reach;
        }

        /// <summary>從 from 攤開：每一格要花幾點（走不到是無限大）、是從哪一格走過來的。一次要問好幾個地方的路時用。</summary>
        public static (double[] Cost, int[] Back) Web(Terrain t, int from, double points, Func<int, Entry> rule) => Spread(t, from, -1, points, rule);

        /// <summary>最省的路，不含起點；到不了是 null。</summary>
        public static List<int> Path(Terrain t, int from, int to, Func<int, Entry> rule)
        {
            (double[] cost, int[] back) = Spread(t, from, to, double.MaxValue, rule);
            if (double.IsInfinity(cost[to])) return null;
            var path = new List<int>();
            for (int c = to; c != from; c = back[c]) path.Add(c);
            path.Reverse();
            return path;
        }

        /// <summary>照路走，回傳走了幾格。被擋住就停在前一格；走進控制範圍，剩下的點數歸零。</summary>
        public static int Advance(Terrain t, int from, List<int> path, double points, Func<int, Entry> rule, out double left)
        {
            left = points;
            for (int i = 0; i < path.Count; i++)
            {
                double step = Step(t, i == 0 ? from : path[i - 1], path[i]);
                Entry e = rule(path[i]);
                if (e == Entry.Shut || step > left + 1e-9) return i;
                left = Math.Max(0, left - step);      // 浮點誤差會扣到比零小一點點
                if (e == Entry.Stop) { left = 0; return i + 1; }
            }
            return path.Count;
        }

        /// <summary>走完要幾季。剩下不夠走一格的點數留到下一季。</summary>
        public static int Seasons(Terrain t, int from, List<int> path)
        {
            double total = 0;
            for (int i = 0; i < path.Count; i++) total += Step(t, i == 0 ? from : path[i - 1], path[i]);
            return (int)Math.Ceiling(total / Season - 1e-9);
        }

        private static double Step(Terrain t, int a, int b) => t.Cost(b) * Terrain.Cell * (a % t.W != b % t.W && a / t.W != b / t.W ? Math.Sqrt(2) : 1);

        private static (double[] Cost, int[] Back) Spread(Terrain t, int from, int to, double most, Func<int, Entry> rule)
        {
            var cost = new double[t.Lands.Length];
            var back = new int[cost.Length];
            for (int c = 0; c < cost.Length; c++) cost[c] = double.PositiveInfinity;
            var open = new Heap();
            cost[from] = 0;
            open.Push(from, 0);
            while (open.Count > 0)
            {
                (int c, double d) = open.Pop();
                if (d > cost[c]) continue;
                if (c == to) break;
                if (c != from && rule(c) == Entry.Stop) continue;
                int x = c % t.W, z = c / t.W;
                for (int j = -1; j <= 1; j++)
                    for (int i = -1; i <= 1; i++)
                    {
                        if (i == 0 && j == 0 || x + i < 0 || x + i >= t.W || z + j < 0 || z + j >= t.H) continue;
                        int n = c + j * t.W + i;
                        double next = d + Step(t, c, n);
                        if (next > most || next >= cost[n]) continue;      // 過不去的地方花費是無限大，也在這裡擋掉
                        if (i != 0 && j != 0 && double.IsInfinity(t.Cost(c + i)) && double.IsInfinity(t.Cost(c + j * t.W))) continue;      // 不從兩座山的縫裡擠過去
                        if (rule(n) == Entry.Shut) continue;
                        cost[n] = next;
                        back[n] = c;
                        open.Push(n, next);
                    }
            }
            return (cost, back);
        }

        /// <summary>最小堆積。Unity 的 .NET 沒有 PriorityQueue。一樣小時先取編號小的，結果才每次相同。</summary>
        private sealed class Heap
        {
            private readonly List<(int Cell, double Key)> list = new List<(int, double)>();
            public int Count => list.Count;

            private bool Less(int a, int b) => list[a].Key < list[b].Key || list[a].Key == list[b].Key && list[a].Cell < list[b].Cell;
            private void Swap(int a, int b) { (int, double) e = list[a]; list[a] = list[b]; list[b] = e; }

            public void Push(int cell, double key)
            {
                list.Add((cell, key));
                for (int i = list.Count - 1; i > 0 && Less(i, (i - 1) / 2); i = (i - 1) / 2) Swap(i, (i - 1) / 2);
            }

            public (int Cell, double Key) Pop()
            {
                (int, double) top = list[0];
                list[0] = list[list.Count - 1];
                list.RemoveAt(list.Count - 1);
                for (int i = 0; ;)
                {
                    int least = i, l = i * 2 + 1;
                    if (l < list.Count && Less(l, least)) least = l;
                    if (l + 1 < list.Count && Less(l + 1, least)) least = l + 1;
                    if (least == i) return top;
                    Swap(i, least);
                    i = least;
                }
            }
        }
    }
}
