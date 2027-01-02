using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Zhanguo.Core;

namespace Zhanguo.Art
{
    /// <summary>可以直接送進顯示卡的一塊靜物，範圍也先算好。</summary>
    public sealed class Block
    {
        public readonly Vtx[] V;
        /// <summary>最小和最大的角。</summary>
        public readonly (float X, float Y, float Z) Low, High;

        public Block(Vtx[] v)
        {
            V = v;
            if (v.Length == 0) return;
            float x0 = float.MaxValue, y0 = x0, z0 = x0, x1 = float.MinValue, y1 = x1, z1 = x1;
            foreach (Vtx p in v)
            {
                if (p.X < x0) x0 = p.X; if (p.X > x1) x1 = p.X;
                if (p.Y < y0) y0 = p.Y; if (p.Y > y1) y1 = p.Y;
                if (p.Z < z0) z0 = p.Z; if (p.Z > z1) z1 = p.Z;
            }
            Low = (x0, y0, z0); High = (x1, y1, z1);
        }

        public Block(MeshData m) : this(Packing.Still(m)) { }
    }

    /// <summary>
    /// 一張地圖要畫的所有東西，算到只剩上傳顯示卡。要花上一秒，所以遊戲在背景執行緒做；裡面不能碰引擎。
    /// </summary>
    public sealed class FieldPack
    {
        /// <summary>樹石草木每七十公尺合成一塊，鏡頭外的整塊不畫。</summary>
        public const int Size = 70;

        /// <summary>Kind：0 樹石、1 碎石、2 草、3 只有高畫質才有的草（四分之三）。只有樹石有遠看的簡化版。</summary>
        public sealed class Chunk { public int X, Z, Kind; public Block Near, Far; }

        public readonly FieldArt Art;
        /// <summary>地面也分塊，鏡頭外的不畫。</summary>
        public readonly List<Block> Land;
        public readonly Block Border, Ruts, Props, Marks, Clouds, Hills, Water, Sky;
        public readonly List<Chunk> Chunks = new List<Chunk>();
        /// <summary>攻城地圖的城，一塊一塊；其他地圖是空的。</summary>
        public readonly List<FortArt.Lot> City = new List<FortArt.Lot>();

        /// <summary>threads 是最多同時用幾條執行緒；read 讀樹石和攻城零件的模型檔；攻城地圖一定要有，樹石沒有就用程式捏的。</summary>
        public FieldPack(Map map, int threads = 1, Func<string, byte[]> read = null)
        {
            Art = new FieldArt(map, threads, read);
            Land = Split(Packing.Still(Art.Land), Size * 2); Border = new Block(Art.Border); Ruts = new Block(Art.Ruts);
            Props = new Block(MeshData.Merge(Art.Props)); Marks = new Block(Art.Marks);
            Clouds = new Block(Art.Clouds); Hills = new Block(Art.Hills); Sky = new Block(Art.Sky);
            if (Art.Water != null) Water = new Block(Art.Water);
            if (Art.City != null) City = Art.City.Build(read, threads);

            var lots = new Dictionary<(int X, int Z, int Kind), List<(Planting P, Spot S)>>();
            foreach (Planting p in Art.Plants)
                for (int i = 0; i < p.Spots.Count; i++)
                {
                    int kind = p.Grass ? (p.Spots.Count > 1000 && i * 4 >= p.Spots.Count ? 3 : 2) : p.Shadow ? 0 : 1;
                    var key = ((int)Math.Floor(p.Spots[i].X / Size), (int)Math.Floor(p.Spots[i].Z / Size), kind);
                    if (!lots.TryGetValue(key, out var lot)) lots[key] = lot = new List<(Planting, Spot)>();
                    lot.Add((p, p.Spots[i]));
                }
            foreach (var key in lots.Keys) Chunks.Add(new Chunk { X = key.X, Z = key.Z, Kind = key.Kind });
            Parallel.ForEach(Chunks, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, threads) }, c =>
            {
                List<(Planting P, Spot S)> lot = lots[(c.X, c.Z, c.Kind)];
                c.Near = Fill(lot, p => p.Mesh);
                if (c.Kind == 0) c.Far = Fill(lot, p => p.Far ?? p.Mesh);
            });
        }

        /// <summary>照三角形的第一個角分到邊長 size 的格子裡。</summary>
        private static List<Block> Split(Vtx[] v, int size)
        {
            var lots = new Dictionary<(int, int), List<Vtx>>();
            for (int i = 0; i < v.Length; i += 3)
            {
                var key = ((int)Math.Floor(v[i].X / size), (int)Math.Floor(v[i].Z / size));
                if (!lots.TryGetValue(key, out List<Vtx> lot)) lots[key] = lot = new List<Vtx>();
                lot.Add(v[i]); lot.Add(v[i + 1]); lot.Add(v[i + 2]);
            }
            return lots.Values.Select(l => new Block(l.ToArray())).ToList();
        }

        private static Block Fill(List<(Planting P, Spot S)> lot, Func<Planting, MeshData> pick)
        {
            var v = new Vtx[lot.Sum(e => pick(e.P).P.Count)];
            int at = 0;
            foreach ((Planting p, Spot s) in lot) at = Packing.Plant(v, at, pick(p), s);
            return new Block(v);
        }
    }
}
