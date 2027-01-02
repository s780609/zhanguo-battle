using System;
using System.Collections.Generic;
using System.IO;
using Zhanguo.Art;

/// <summary>
/// 把遊戲裡的模型倒出來給 Blender 搭建設圖的景（art-source/works）。一個模型一個檔：
/// 頂點數，接著每點十三個浮點數：位置、法線、顏色（sRGB）、貼圖座標、種類、多曬。三個點一個三角形。
/// </summary>
internal static class Props
{
    private static void Save(string path, int n, Action<int, Action<double>> put)
    {
        using var w = new BinaryWriter(File.Create(path));
        w.Write(n);
        for (int i = 0; i < n; i++) put(i, v => w.Write((float)v));
    }

    /// <summary>頂點色的模型：士兵、馬、攻城零件。</summary>
    public static void Save(string path, MeshData m) => Save(path, m.P.Count, (i, f) =>
    {
        f(m.P[i].X); f(m.P[i].Y); f(m.P[i].Z); f(m.N[i].X); f(m.N[i].Y); f(m.N[i].Z); f(m.C[i].R); f(m.C[i].G); f(m.C[i].B); f(0); f(0); f(-1); f(1);
    });

    /// <summary>大地圖有貼圖的模型，用近看的那一級。</summary>
    public static void Save(string path, RealmKit kit)
    {
        RealmKit.Level l = kit.Levels[0];
        Save(path, l.I.Length, (i, f) =>
        {
            RealmKit.Vertex v = l.V[l.I[i]];
            f(v.X); f(v.Y); f(v.Z); f(v.Nx / 127.0); f(v.Ny / 127.0); f(v.Nz / 127.0); f(v.R / 255.0); f(v.G / 255.0); f(v.B / 255.0); f(v.U); f(v.V); f(v.Kind); f(v.Sun / 255.0);
        });
    }
}
