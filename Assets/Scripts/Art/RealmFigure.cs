using System;
using System.IO;
using System.Runtime.InteropServices;

namespace Zhanguo.Art
{
    /// <summary>大地圖上的主將立像（WUZ7，格式見 docs/models.md）：自帶貼圖，會站著、會走。高約六單位，腳底在原點，面朝 +z。</summary>
    public sealed class RealmFigure
    {
        /// <summary>步行的給沒有主將的軍隊，騎馬的給有主將的。</summary>
        public static readonly string[] Files = { "realm-general-foot", "realm-general-horse" };
        /// <summary>骨頭最多幾根，和 RealmFigure.shader 的陣列一樣大。</summary>
        public const int Most = 64;
        /// <summary>怎麼動都不會超出的範圍：左右、高、前後。</summary>
        public const float Wide = 2, Tall = 7, Deep = 3.4f;

        /// <summary>一個頂點 40 位元組，和檔裡的排法一樣：位置、法線、貼圖座標、四根骨頭、四個權重。</summary>
        [StructLayout(LayoutKind.Sequential)]
        public struct Vertex
        {
            public float X, Y, Z, Nx, Ny, Nz, U, V;
            public byte B0, B1, B2, B3, W0, W1, W2, W3;
        }

        /// <summary>Skin 是 Size × Size 的貼圖，A 是染多少國色。</summary>
        public sealed class Level { public Vertex[] V; public int[] I; public int Size; public byte[] Skin; }

        private sealed class Clip { public int Frames; public float Seconds; public float[] M; }

        public readonly Level[] Levels;
        public readonly int Bones;
        private readonly Clip[] clips;      // 站著、走路

        private RealmFigure(BinaryReader r)
        {
            if (new string(r.ReadChars(4)) != "WUZ7") throw new InvalidDataException("立像檔的格式不對，見 docs/models.md");
            Levels = new Level[r.ReadInt32()]; Bones = r.ReadInt32(); clips = new Clip[r.ReadInt32()];
            for (int l = 0; l < Levels.Length; l++)
            {
                int n = r.ReadInt32(), m = r.ReadInt32(), size = r.ReadInt32();
                Level o = Levels[l] = new Level { V = Many<Vertex>(r, n), I = new int[m], Size = size };
                for (int i = 0; i < m; i++) o.I[i] = r.ReadUInt16();
                o.Skin = r.ReadBytes(size * size * 4);
            }
            for (int c = 0; c < clips.Length; c++) { int f = r.ReadInt32(); clips[c] = new Clip { Frames = f, Seconds = r.ReadSingle(), M = Many<float>(r, f * Bones * 12) }; }
        }

        private static T[] Many<T>(BinaryReader r, int n) where T : struct => MemoryMarshal.Cast<byte, T>(r.ReadBytes(n * Marshal.SizeOf<T>())).ToArray();

        public static RealmFigure Read(byte[] bytes) { using (var r = new BinaryReader(new MemoryStream(bytes))) return new RealmFigure(r); }

        /// <summary>一輪幾秒。</summary>
        public double Seconds(bool walk) => clips[walk ? 1 : 0].Seconds;

        /// <summary>這一刻每根骨頭的矩陣（三列四行）寫進 into。idle、walk 是兩個動作各走了幾秒，share 是走路佔多少（0 站著、1 走路）。</summary>
        public void Pose(double idle, double walk, double share, float[] into)
        {
            Array.Clear(into, 0, Bones * 12);
            Add(clips[0], idle, (float)(1 - share), into);
            Add(clips[1], walk, (float)share, into);
        }

        private void Add(Clip c, double time, float much, float[] into)
        {
            if (much <= 0) return;
            double at = time / c.Seconds;
            at = (at - Math.Floor(at)) * c.Frames;
            int n = Bones * 12, f = Math.Min((int)at, c.Frames - 1), a = f * n, b = (f + 1) % c.Frames * n;
            float k = (float)(at - f) * much, j = much - k;
            for (int i = 0; i < n; i++) into[i] += c.M[a + i] * j + c.M[b + i] * k;
        }
    }
}
