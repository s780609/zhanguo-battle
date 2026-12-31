using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core.Campaign
{
    public enum PlaceKind { Capital, City, Pass }

    /// <summary>道路的種類：平路、山路、渡河或沿江。</summary>
    public enum Way { Flat, Mountain, Water }

    /// <summary>城或關津。X、Z 是公里，x 向東，z 向南。</summary>
    public sealed class Place
    {
        public int Id;
        public string Name;
        public PlaceKind Kind;
        public double X, Z;
        public bool Town => Kind != PlaceKind.Pass;
    }

    /// <summary>
    /// 地圖的資料：城、關、路、山、河、海。位置是今天的經緯度，山脈、河道、海岸是手描的示意，不是考證過的古地形。
    /// 誰佔哪座城另外放（Start350），以後要加別的年份只要多一份。
    /// </summary>
    public static class Atlas
    {
        public const double West = 102.8, North = 41.6, East = 123, South = 27.6;

        /// <summary>經緯度換成公里，以北緯 35 度為準。</summary>
        public static (double X, double Z) Km(double lon, double lat) => ((lon - West) * 90.93, (North - lat) * 111);

        public static readonly Place[] Places = new (string Name, PlaceKind Kind, double Lon, double Lat)[]
        {
            ("咸陽", PlaceKind.Capital, 108.7, 34.35), ("雍", PlaceKind.City, 107.35, 34.55), ("狄道", PlaceKind.City, 103.9, 35.4), ("商", PlaceKind.City, 110.1, 33.8),
            ("大梁", PlaceKind.Capital, 114.35, 34.8), ("安邑", PlaceKind.City, 111.3, 35.1), ("少梁", PlaceKind.City, 110.2, 35.6), ("雕陰", PlaceKind.City, 109.4, 36.4),
            ("鄴", PlaceKind.City, 114.35, 36.1), ("新鄭", PlaceKind.Capital, 113.75, 34.2), ("宜陽", PlaceKind.City, 111.8, 34.2), ("平陽", PlaceKind.City, 111.5, 36.15),
            ("上黨", PlaceKind.City, 112.9, 36.4), ("邯鄲", PlaceKind.Capital, 114.45, 36.8), ("晉陽", PlaceKind.City, 112.5, 37.7), ("離石", PlaceKind.City, 111.1, 37.5),
            ("代", PlaceKind.City, 114.5, 39.95), ("臨淄", PlaceKind.Capital, 118.3, 36.85), ("即墨", PlaceKind.City, 120.0, 36.75), ("平陰", PlaceKind.City, 116.5, 36.3),
            ("饒安", PlaceKind.City, 117.0, 38.0), ("薊", PlaceKind.Capital, 116.4, 39.9), ("武陽", PlaceKind.City, 115.5, 39.25), ("孤竹", PlaceKind.City, 118.8, 39.95),
            ("郢", PlaceKind.Capital, 112.2, 30.4), ("上庸", PlaceKind.City, 110.2, 32.2), ("宛", PlaceKind.City, 112.5, 33.0), ("陳", PlaceKind.City, 114.9, 33.65),
            ("下蔡", PlaceKind.City, 116.75, 32.75), ("長沙", PlaceKind.City, 113.0, 28.3), ("洛陽", PlaceKind.City, 112.6, 34.7), ("濮陽", PlaceKind.City, 115.2, 35.65),
            ("曲阜", PlaceKind.City, 117.0, 35.6), ("睢陽", PlaceKind.City, 115.8, 34.4), ("靈壽", PlaceKind.City, 114.3, 38.3), ("吳", PlaceKind.City, 120.6, 31.3),
            ("義渠", PlaceKind.City, 107.6, 35.8), ("成都", PlaceKind.City, 104.06, 30.66), ("南鄭", PlaceKind.City, 107.0, 33.07), ("江州", PlaceKind.City, 106.55, 29.55),
            ("函谷", PlaceKind.Pass, 110.75, 34.6), ("武關", PlaceKind.Pass, 110.9, 33.4), ("方城", PlaceKind.Pass, 113.1, 33.45), ("冥阨", PlaceKind.Pass, 114.1, 31.8),
            ("井陘", PlaceKind.Pass, 113.5, 38.0), ("句注", PlaceKind.Pass, 112.8, 39.2), ("太行陘", PlaceKind.Pass, 112.8, 35.6), ("石牛道", PlaceKind.Pass, 105.7, 32.1),
            ("平原津", PlaceKind.Pass, 116.0, 37.1),
        }.Select((p, i) => { (double x, double z) = Km(p.Lon, p.Lat); return new Place { Id = i, Name = p.Name, Kind = p.Kind, X = x, Z = z }; }).ToArray();

        private static readonly Dictionary<string, Place> Names = Places.ToDictionary(p => p.Name);
        public static Place Of(string name) => Names[name];

        // 名字後面的 ~ 是山路，= 是渡河或沿江，沒有記號是平路
        private const string Lines =
            "咸陽-雍 雍-狄道~ 咸陽-義渠~ 咸陽-少梁 咸陽-函谷 咸陽-商~ 商-武關~ 武關-宛~ 雍-南鄭~" +
            " 南鄭-石牛道~ 石牛道-成都~ 成都-江州 江州-郢= 南鄭-上庸= 上庸-宛~ 上庸-郢~ 少梁-雕陰~ 雕陰-義渠~" +
            " 雕陰-離石= 少梁-安邑= 函谷-安邑= 函谷-宜陽~ 宜陽-洛陽 洛陽-新鄭 洛陽-太行陘= 安邑-平陽 平陽-晉陽" +
            " 平陽-上黨~ 太行陘-上黨~ 太行陘-鄴 上黨-鄴~ 上黨-晉陽 新鄭-大梁 新鄭-方城 方城-宛 新鄭-陳" +
            " 大梁-濮陽 濮陽-鄴= 濮陽-平陰 大梁-睢陽 大梁-陳 陳-睢陽 宛-郢 郢-冥阨 冥阨-陳~" +
            " 冥阨-下蔡 陳-下蔡 下蔡-吳= 郢-長沙= 睢陽-下蔡 睢陽-曲阜 曲阜-平陰 曲阜-臨淄~ 平陰-臨淄" +
            " 平陰-平原津 臨淄-即墨 臨淄-饒安 饒安-薊= 平原津-邯鄲= 平原津-饒安 鄴-邯鄲 邯鄲-靈壽 靈壽-井陘~" +
            " 井陘-晉陽~ 晉陽-離石~ 靈壽-武陽 晉陽-句注 句注-代~ 代-武陽~ 武陽-薊 代-薊~ 薊-孤竹";

        public static readonly (int A, int B, Way Way)[] Roads = Lines.Split(' ').Select(s =>
        {
            Way way = s.EndsWith("~") ? Way.Mountain : s.EndsWith("=") ? Way.Water : Way.Flat;
            string[] ends = s.TrimEnd('~', '=').Split('-');
            return (Of(ends[0]).Id, Of(ends[1]).Id, way);
        }).ToArray();

        /// <summary>從每座城沿路走出去，先到的是哪幾座城；關津不算，穿過去再看。</summary>
        public static readonly int[][] Next = Places.Where(p => p.Town).Select(p =>
        {
            var seen = new HashSet<int> { p.Id }; var todo = new Stack<int>(seen); var towns = new List<int>();
            while (todo.Count > 0)
            {
                int at = todo.Pop();
                foreach ((int a, int b, Way _) in Roads)
                {
                    int to = a == at ? b : b == at ? a : -1;
                    if (to < 0 || !seen.Add(to)) continue;
                    if (Places[to].Town) towns.Add(to); else todo.Push(to);
                }
            }
            return towns.OrderBy(i => i).ToArray();
        }).ToArray();

        /// <summary>前 350 年各國的城，照《戰國形勢圖》。第一座是都城。</summary>
        public static readonly Dictionary<string, string[]> Start350 = new Dictionary<string, string[]>
        {
            ["qin"] = new[] { "咸陽", "雍", "狄道", "商" },
            ["wei"] = new[] { "大梁", "安邑", "少梁", "雕陰", "鄴" },
            ["han"] = new[] { "新鄭", "宜陽", "平陽", "上黨" },
            ["zhao"] = new[] { "邯鄲", "晉陽", "離石", "代" },
            ["qi"] = new[] { "臨淄", "即墨", "平陰", "饒安" },
            ["yan"] = new[] { "薊", "武陽", "孤竹" },
            ["chu"] = new[] { "郢", "上庸", "宛", "陳", "下蔡", "長沙" },
            ["zhou"] = new[] { "洛陽" },
            ["wey"] = new[] { "濮陽" },
            ["lu"] = new[] { "曲阜" },
            ["song"] = new[] { "睢陽" },
            ["zhongshan"] = new[] { "靈壽" },
            ["yue"] = new[] { "吳" },
            ["yiqu"] = new[] { "義渠" },
            ["shu"] = new[] { "成都", "南鄭" },
            ["ba"] = new[] { "江州" },
        };

        /// <summary>每座城開局是哪一國的，用城的 Id 查。</summary>
        public static readonly string[] Natives = Places.Where(p => p.Town).Select(p => Start350.First(s => s.Value.Contains(p.Name)).Key).ToArray();

        /// <summary>
        /// 資源地，一座城最多一處，鍵是城的 Id。鐵和鹽照《漢書．地理志》裡設鐵官、鹽官的縣，木、馬、糧照同一篇講各地物產的話；
        /// 是用漢代的記載推定，不是戰國當時的紀錄。位置是示意，都在城外三十到五十公里的平地上：近到守得住，又遠到圍城和騷擾分得開。
        /// </summary>
        public static readonly Dictionary<int, (Yield Kind, double X, double Z)> Sites = new (string Town, Yield Kind, double Lon, double Lat)[]
        {
            ("咸陽", Yield.Grain, 108.96, 34.66), ("雍", Yield.Iron, 107.75, 34.28), ("狄道", Yield.Horse, 104.35, 35.2), ("商", Yield.Wood, 109.75, 33.95),
            ("大梁", Yield.Grain, 114.05, 34.95), ("安邑", Yield.Salt, 110.95, 35), ("少梁", Yield.Iron, 110.08, 35.38), ("鄴", Yield.Grain, 114.65, 36.35),
            ("宜陽", Yield.Iron, 111.6, 34.49), ("平陽", Yield.Iron, 111.48, 35.7), ("上黨", Yield.Wood, 113.15, 36.67),
            ("邯鄲", Yield.Iron, 114.1, 36.72), ("晉陽", Yield.Salt, 112.47, 37.39), ("離石", Yield.Wood, 111.2, 37.85), ("代", Yield.Horse, 114.86, 40.24),
            ("臨淄", Yield.Iron, 118, 36.61), ("即墨", Yield.Salt, 119.85, 37.12), ("饒安", Yield.Salt, 117.35, 38.25),
            ("薊", Yield.Horse, 116.06, 40.16), ("武陽", Yield.Grain, 115.95, 39.3), ("孤竹", Yield.Salt, 118.75, 39.55),
            ("郢", Yield.Grain, 112.6, 30.59), ("宛", Yield.Iron, 112.2, 33.25), ("下蔡", Yield.Grain, 116.7, 32.4), ("長沙", Yield.Wood, 113.35, 28.05),
            ("曲阜", Yield.Iron, 117.35, 35.85), ("睢陽", Yield.Grain, 115.45, 34.6), ("靈壽", Yield.Iron, 114.2, 38.6), ("吳", Yield.Salt, 120.9, 31),
            ("義渠", Yield.Horse, 107.22, 36.1), ("成都", Yield.Salt, 103.7, 30.4), ("南鄭", Yield.Iron, 106.65, 33.15), ("江州", Yield.Salt, 106.71, 29.87),
        }.ToDictionary(s => Of(s.Town).Id, s => { (double x, double z) = Km(s.Lon, s.Lat); return (s.Kind, x, z); });

        // 以下都是（東經, 北緯）

        /// <summary>走不過去的山脊：折線和半寬（公里）。路會從中間開出一條窄道。</summary>
        internal static readonly (double Half, (double Lon, double Lat)[] Line)[] Ridges =
        {
            (22, new[] { (104.6, 34.1), (107.3, 33.85), (109, 33.9), (110, 34.15) }),                          // 秦嶺
            (14, new[] { (110, 34.2), (110.8, 34.35), (111.35, 34.5) }),                                      // 崤山
            (18, new[] { (110, 34.1), (110.8, 33.85), (111.6, 33.75), (112.75, 33.6) }),                       // 熊耳、伏牛
            (16, new[] { (109, 33.8), (109.6, 33.55), (110.4, 33.3), (111.2, 33.05) }),                          // 丹水以南
            (10, new[] { (111.1, 33.75), (110.95, 33.4), (111, 33.1) }),                                        // 武關兩側
            (15, new[] { (113.45, 33.25), (113.4, 32.5), (113.95, 31.95) }),                                   // 桐柏
            (18, new[] { (113.95, 31.95), (114.4, 31.6), (115.4, 31.2), (116.2, 31.1) }),                      // 大別
            (22, new[] { (103.5, 33.1), (104.3, 33), (105.4, 32.35), (106.6, 32.4), (108.2, 32.2), (109.5, 31.7), (110.8, 31.6) }),      // 米倉、大巴
            (24, new[] { (109.5, 31.7), (109.5, 30.7), (109.2, 29.6), (109.1, 27.6) }),                        // 巫山、武陵
            (24, new[] { (103.4, 34.4), (103.6, 32.6), (102.9, 31) }),                                        // 岷山
            (12, new[] { (106.2, 36.6), (106.6, 35.4), (106.4, 34.4) }),                                      // 隴山
            (10, new[] { (108.5, 37), (108.7, 35.7) }),                                                      // 子午嶺
            (14, new[] { (111.7, 39), (111.5, 38), (111.6, 37.2), (111.05, 36.4) }),                           // 呂梁
            (10, new[] { (112.15, 37), (112.2, 36.2) }),                                                     // 太岳
            (15, new[] { (113.9, 39.3), (113.55, 38.6), (113.55, 37.6), (113.6, 36.6), (113.4, 35.9), (112.8, 35.6), (111.9, 35.3) }),      // 太行、王屋
            (12, new[] { (111.7, 39.2), (112.8, 39.2), (113.9, 39.3) }),                                      // 句注
            (15, new[] { (113.9, 39.3), (114.9, 39.5), (115.4, 40.2), (116.4, 40.5), (118, 40.5), (119.4, 40.6) }),      // 飛狐、燕山
            (12, new[] { (117.2, 36.25), (118, 36.15), (118.4, 35.7) }),                                      // 泰沂
        };

        /// <summary>丘陵：中心和半徑（公里）。</summary>
        internal static readonly (double Lon, double Lat, double R)[] Hills =
        {
            (109, 36.7, 130), (107.3, 36.2, 90), (105, 35.2, 120), (112, 36.8, 80), (111.3, 38.4, 90), (112.9, 36.3, 60), (111.7, 34.2, 60), (109.5, 33, 120), (107, 31, 130),
            (118.2, 35.7, 60), (114.2, 39.8, 80), (110.6, 30.2, 110), (111.2, 28.6, 120), (116.5, 29.2, 150), (119.5, 29.4, 130), (115.5, 31.3, 70), (113.4, 32.6, 50), (119.5, 41, 130), (113.8, 37.5, 60),
        };

        /// <summary>樹林：中心和半徑（公里），邊緣由 Terrain 打散。位置是示意：江南、巴蜀、秦嶺兩側、太行、呂梁、泰沂、燕山，和函谷西邊的桃林。</summary>
        internal static readonly (double Lon, double Lat, double R)[] Woods =
        {
            (111.4, 28.9, 120), (114.6, 28.6, 90), (116.8, 29.3, 140), (119.3, 29.6, 110), (110.3, 30.4, 90), (115.5, 31.3, 85), (113.5, 32.4, 50),
            (108.2, 32.5, 100), (106.2, 31.8, 90), (103.7, 30.2, 60), (107.6, 30.2, 80), (109.2, 33.5, 80), (111.8, 33.9, 60), (110.45, 34.4, 28), (106.4, 34.7, 65),
            (113.3, 36.9, 65), (112.3, 35.7, 45), (111.3, 38.2, 75), (108.9, 36, 55), (118.1, 36, 65), (117.6, 40.4, 95), (114.2, 39.4, 60), (120.7, 37.2, 45),
        };

        /// <summary>過不去的大河，只有路經過的地方有渡口。</summary>
        internal static readonly (double Lon, double Lat)[][] Rivers =
        {
            new[] { (103.4, 36), (104.8, 37.3), (106.4, 38.6), (107, 40.4), (109, 40.7), (111.2, 40.2), (110.6, 38.5), (110.4, 36), (110.4, 34.65), (112.4, 34.9), (113.7, 35.05), (114.7, 35.6), (115, 36.4), (116, 37.4), (116.8, 38.3), (117.5, 38.7) },      // 河
            new[] { (103.5, 29.6), (104.6, 28.8), (106.6, 29.6), (108.6, 30.8), (110.8, 30.9), (112.1, 30.2), (113.2, 29.5), (114.3, 30.5), (116, 29.8), (117.4, 30.9), (118.7, 32), (120, 32), (121.5, 31.7) },      // 江
            new[] { (107, 32.95), (109, 32.7), (111.2, 32.5), (112.1, 32), (112.7, 30.8), (114.2, 30.5) },      // 漢
            new[] { (113.4, 32.4), (115, 32.4), (116.7, 32.7), (118.2, 33.1), (119.5, 33.9), (120.2, 34) },      // 淮
        };

        internal static readonly (double Lon, double Lat)[] Sea = { (128, 42), (121.8, 40.9), (121, 40.8), (119.6, 39.9), (118, 39.1), (117.5, 38.6), (118.2, 37.9), (119, 37.3), (120.2, 37.65), (121.6, 37.5), (122.6, 37.3), (122, 36.9), (120.6, 36.3), (119.3, 35.2), (119.6, 34.6), (120.3, 33.6), (121, 32.6), (121.6, 31.5), (121.2, 30.6), (122, 29.8), (121, 27), (128, 26) };
        internal static readonly (double Lon, double Lat)[] Liaodong = { (121.8, 40.9), (122.2, 40.4), (121.4, 39.6), (121.2, 38.8), (122.6, 39.4), (124.2, 40), (128, 41), (128, 42) };
    }
}
