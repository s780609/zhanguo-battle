using Zhanguo.Core.Theater;

namespace Zhanguo.Art
{
    /// <summary>一張天下的地從大地圖的地形檔切出來。</summary>
    public static class TheaterSite
    {
        public static Ground Survey(RealmLand l) => War.Survey(l.Height, (x, z) =>
        {
            double u = x / 2, v = z / 2;
            int i = (int)u, j = (int)v;
            double At(int a, int b) => l.Cover[(System.Math.Min(l.CoverH - 1, b) * l.CoverW + System.Math.Min(l.CoverW - 1, a)) * 4] / 255.0;
            u -= i; v -= j;
            return (At(i, j) * (1 - u) + At(i + 1, j) * u) * (1 - v) + (At(i, j + 1) * (1 - u) + At(i + 1, j + 1) * u) * v;
        });
    }
}
