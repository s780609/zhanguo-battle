#!/usr/bin/env python3
"""戰略大地圖的草圖：檢查路網，再畫成網頁；用瀏覽器開 1600×900 截圖就是 map.png。

    python3 docs/strategy-map/draw.py 輸出.html

座標是今天的經緯度，城址取大概位置；海岸和河道是手描的示意，正式做的時候要重描。
"""
import sys
from math import hypot, cos, radians
from pathlib import Path

COLOR = dict(qin="#3b3b4a", chu="#2f9a62", qi="#6a63dd", yan="#2f86cc", zhao="#dd9f1e", wei="#d2422a", han="#d9d0bb", small="#8a5f7a")
NAME = dict(qin="秦", chu="楚", qi="齊", yan="燕", zhao="趙", wei="魏", han="韓", small="小國")
# 名稱: (國, 東經, 北緯, 是不是都城)。領土照前 350 年的形勢圖
CITY = {
    "咸陽": ("qin", 108.7, 34.35, 1), "雍": ("qin", 107.35, 34.55, 0), "狄道": ("qin", 103.9, 35.4, 0), "商": ("qin", 110.1, 33.8, 0),
    "大梁": ("wei", 114.35, 34.8, 1), "安邑": ("wei", 111.3, 35.1, 0), "少梁": ("wei", 110.2, 35.6, 0), "雕陰": ("wei", 109.4, 36.4, 0), "鄴": ("wei", 114.35, 36.1, 0),
    "新鄭": ("han", 113.75, 34.2, 1), "宜陽": ("han", 111.8, 34.2, 0), "平陽": ("han", 111.5, 36.15, 0), "上黨": ("han", 112.9, 36.4, 0),
    "邯鄲": ("zhao", 114.45, 36.8, 1), "晉陽": ("zhao", 112.5, 37.7, 0), "離石": ("zhao", 111.1, 37.5, 0), "代": ("zhao", 114.5, 39.95, 0),
    "臨淄": ("qi", 118.3, 36.85, 1), "即墨": ("qi", 120.0, 36.75, 0), "平陰": ("qi", 116.5, 36.3, 0), "饒安": ("qi", 117.0, 38.0, 0),
    "薊": ("yan", 116.4, 39.9, 1), "武陽": ("yan", 115.5, 39.25, 0), "孤竹": ("yan", 118.8, 39.95, 0),
    "郢": ("chu", 112.2, 30.4, 1), "上庸": ("chu", 110.2, 32.2, 0), "宛": ("chu", 112.5, 33.0, 0), "陳": ("chu", 114.9, 33.65, 0), "下蔡": ("chu", 116.75, 32.75, 0), "長沙": ("chu", 113.0, 28.3, 0),
    "洛陽": ("small", 112.6, 34.7, 0), "濮陽": ("small", 115.2, 35.65, 0), "曲阜": ("small", 117.0, 35.6, 0), "睢陽": ("small", 115.8, 34.4, 0), "靈壽": ("small", 114.3, 38.3, 0),
    "吳": ("small", 120.6, 31.3, 0), "義渠": ("small", 107.6, 35.8, 0), "成都": ("small", 104.06, 30.66, 0), "南鄭": ("small", 107.0, 33.07, 0), "江州": ("small", 106.55, 29.55, 0),
}
# 小國各叫什麼
SMALL = {"洛陽": "周", "濮陽": "衛", "曲阜": "魯", "睢陽": "宋", "靈壽": "中山", "吳": "越", "義渠": "義渠", "成都": "蜀", "南鄭": "蜀", "江州": "巴"}
PASS = {
    "函谷": (110.75, 34.6), "武關": (110.9, 33.4), "方城": (113.1, 33.45), "冥阨": (114.1, 31.8), "井陘": (113.5, 38.0), "句注": (112.8, 39.2),
    "太行陘": (112.8, 35.6), "石牛道": (105.7, 32.1), "平原津": (116.0, 37.1),
}
# 路：平是平地，山是山路（走得慢），水是要渡河或沿江
ROAD = """咸陽-雍 平;雍-狄道 山;咸陽-義渠 山;咸陽-少梁 平;咸陽-函谷 平;咸陽-商 山;商-武關 山;武關-宛 山;雍-南鄭 山;南鄭-石牛道 山;石牛道-成都 山;成都-江州 平;江州-郢 水;南鄭-上庸 水;上庸-宛 山;上庸-郢 山
少梁-雕陰 山;雕陰-義渠 山;雕陰-離石 水;少梁-安邑 水;函谷-安邑 水;函谷-宜陽 山;宜陽-洛陽 平;洛陽-新鄭 平;洛陽-太行陘 水;安邑-平陽 平;平陽-晉陽 平;平陽-上黨 山
太行陘-上黨 山;太行陘-鄴 平;上黨-鄴 山;上黨-晉陽 平;新鄭-大梁 平;新鄭-方城 平;方城-宛 平;新鄭-陳 平;大梁-濮陽 平;濮陽-鄴 水;濮陽-平陰 平;大梁-睢陽 平;大梁-陳 平;陳-睢陽 平
宛-郢 平;郢-冥阨 平;冥阨-陳 山;冥阨-下蔡 平;陳-下蔡 平;下蔡-吳 水;郢-長沙 水;睢陽-下蔡 平;睢陽-曲阜 平;曲阜-平陰 平;曲阜-臨淄 山;平陰-臨淄 平;平陰-平原津 平
臨淄-即墨 平;臨淄-饒安 平;饒安-薊 水;平原津-邯鄲 水;平原津-饒安 平;鄴-邯鄲 平;邯鄲-靈壽 平;靈壽-井陘 山;井陘-晉陽 山;晉陽-離石 山;靈壽-武陽 平;晉陽-句注 平;句注-代 山;代-武陽 山;武陽-薊 平;代-薊 山;薊-孤竹 平"""
SEA = [(128, 42), (121.8, 40.9), (121, 40.8), (119.6, 39.9), (118, 39.1), (117.5, 38.6), (118.2, 37.9), (119, 37.3), (120.2, 37.65), (121.6, 37.5), (122.6, 37.3), (122, 36.9), (120.6, 36.3), (119.3, 35.2), (119.6, 34.6), (120.3, 33.6), (121, 32.6), (121.6, 31.5), (121.2, 30.6), (122, 29.8), (121, 27), (128, 26)]
LIAODONG = [(121.8, 40.9), (122.2, 40.4), (121.4, 39.6), (121.2, 38.8), (122.6, 39.4), (124.2, 40), (128, 41), (128, 42)]
HE = [(103.4, 36), (104.8, 37.3), (106.4, 38.6), (107, 40.4), (109, 40.7), (111.2, 40.2), (110.6, 38.5), (110.4, 36), (110.4, 34.65), (112.4, 34.9), (113.7, 35.05), (114.7, 35.6), (115, 36.4), (116, 37.4), (116.8, 38.3), (117.5, 38.7)]
JIANG = [(103.5, 29.6), (104.6, 28.8), (106.6, 29.6), (108.6, 30.8), (110.8, 30.9), (112.1, 30.2), (113.2, 29.5), (114.3, 30.5), (116, 29.8), (117.4, 30.9), (118.7, 32), (120, 32), (121.5, 31.7)]
HAN = [(107, 32.95), (109, 32.7), (111.2, 32.5), (112.1, 32), (112.7, 30.8), (114.2, 30.5)]
HUAI = [(113.4, 32.4), (115, 32.4), (116.7, 32.7), (118.2, 33.1), (119.5, 33.9), (120.2, 34)]
RANGE = [(107.5, 34, 3.2), (110, 33.85, 2), (104.8, 32.4, 1.6), (108.5, 31.9, 2.4), (113.3, 37.2, .9), (113.5, 36, .7), (113.8, 38.7, .9), (115.4, 40.5, 1.6), (114.8, 31.4, 1.2), (118, 36.2, .9), (111, 37, .9), (109, 30, 1.6), (119.6, 41, 1.6)]

W, H = 1600, 900
def at(lon, lat): return ((lon - 103) * cos(radians(35)) * 84 + 15, (41 - lat) * 62 + 78)

def main():
    spot = {**{k: v[1:3] for k, v in CITY.items()}, **PASS}
    roads = [(*r.split()[0].split("-"), r.split()[1]) for line in ROAD.splitlines() for r in line.split(";")]
    near = {k: set() for k in spot}
    for a, b, _ in roads: near[a].add(b); near[b].add(a)      # 名字打錯會在這裡出錯
    seen, todo = set(), ["咸陽"]
    while todo:
        k = todo.pop()
        if k not in seen: seen.add(k); todo += near[k]
    assert seen == set(spot), set(spot) - seen
    km = [(round(hypot((spot[a][0] - spot[b][0]) * cos(radians(35)), spot[a][1] - spot[b][1]) * 111), a, b, t) for a, b, t in roads]
    print(len(CITY), "城", len(PASS), "關津", len(roads), "條路；最短、最長：", min(km), max(km))
    print("只有一條路的：", [k for k in near if len(near[k]) == 1])

    s = []
    def line(pts, c, w, dash=""): s.append(f'<polyline points="{" ".join("%.0f,%.0f" % at(*p) for p in pts)}" fill="none" stroke="{c}" stroke-width="{w}" stroke-linejoin="round" stroke-linecap="round" {f"stroke-dasharray={chr(34)}{dash}{chr(34)}" if dash else ""}/>')
    def poly(pts, c): s.append(f'<polygon points="{" ".join("%.0f,%.0f" % at(*p) for p in pts)}" fill="{c}"/>')
    s.append('<rect width="1600" height="900" fill="#b9a878"/>')
    # 領土：每一小格歸最近的城
    for i in range(0, W, 10):
        for j in range(0, H, 10):
            best = min(CITY, key=lambda k: hypot(at(*CITY[k][1:3])[0] - i - 5, at(*CITY[k][1:3])[1] - j - 5))
            if hypot(at(*CITY[best][1:3])[0] - i, at(*CITY[best][1:3])[1] - j) < 150: s.append(f'<rect x="{i}" y="{j}" width="10" height="10" shape-rendering="crispEdges" fill="{COLOR[CITY[best][0]]}" opacity=".42"/>')
    poly(SEA, "#4f7383"); poly(LIAODONG, "#b9a878")
    for lon, lat, w in RANGE:
        x, y = at(lon, lat)
        for i in range(int(w * 7)):
            px, py, r = x + (i - w * 3.5) * 13, y + (i * 37 % 23) - 10, 11 + i * 7 % 9
            s.append(f'<path d="M{px-r:.0f},{py+r*.8:.0f} L{px:.0f},{py-r:.0f} L{px+r:.0f},{py+r*.8:.0f}Z" fill="#8a8160"/><path d="M{px:.0f},{py-r:.0f} L{px+r:.0f},{py+r*.8:.0f} L{px+r*.1:.0f},{py+r*.8:.0f}Z" fill="#5f5a42"/>')
    for r, w in ((HE, 7), (JIANG, 7), (HAN, 4), (HUAI, 4)): line(r, "#4f7383", w)
    for a, b, t in roads: line([spot[a], spot[b]], {"平": "#5b4128", "山": "#8c2f1c", "水": "#1f4c63"}[t], 3, "" if t == "平" else "7 6")
    for k, p in PASS.items():
        x, y = at(*p)
        s.append(f'<path d="M{x-7},{y+6} v-9 h4 v-4 h6 v4 h4 v9Z" fill="#33191a" stroke="#f7ecd6"/><text x="{x}" y="{y+20}" class="p">{k}</text>')
    for k, (n, lon, lat, cap) in CITY.items():
        x, y = at(lon, lat); r = 11 if cap else 8
        s.append(f'<rect x="{x-r}" y="{y-r}" width="{2*r}" height="{2*r}" fill="{COLOR[n]}" stroke="{"#e2bd74" if cap else "#f7ecd6"}" stroke-width="{3 if cap else 1.5}"/><text x="{x}" y="{y-r-5}" class="{"c" if cap else "t"}">{k}{"（" + SMALL[k] + "）" if SMALL.get(k, k) != k else ""}</text>')
    for n, lon, lat in (("秦", 105.6, 35.3), ("楚", 114.6, 30.2), ("齊", 118.9, 36.1), ("燕", 117.6, 39.3), ("趙", 111.3, 38.6)):
        x, y = at(lon, lat); s.append(f'<text x="{x}" y="{y}" class="n">{n}</text>')
    legend = "".join(f'<b style="background:{COLOR[k]}"></b>{NAME[k]} {sum(c[0] == k for c in CITY.values())} 城　' for k in COLOR)
    html = f'''<meta charset="utf-8"><style>
body{{margin:0;width:1600px;height:900px;position:relative;overflow:hidden;font-family:"Noto Serif CJK TC","WenQuanYi Zen Hei",serif;color:#f7ecd6}}
text{{text-anchor:middle;paint-order:stroke;stroke:#1b0f0e;stroke-width:4px;fill:#f7ecd6}} .t{{font-size:16px}} .c{{font-size:20px;fill:#e2bd74}} .p{{font-size:12px;stroke-width:3px}} .n{{font-size:54px;opacity:.5;stroke-width:0;fill:#1b0f0e}}
.box{{position:absolute;background:#1b0f0ee8;border:1px solid #7a4a35;box-shadow:inset 0 0 0 3px #1b0f0e,inset 0 0 0 4px #7a4a35;padding:12px 18px;box-sizing:border-box;font-size:16px;line-height:1.75}}
h3{{margin:0;color:#e2bd74;font-size:22px;font-weight:400}} .g{{color:#e2bd74}} .go{{background:#c9341d;border:1px solid #f08a5c;padding:8px 18px;text-align:center;font-size:20px;margin-top:8px}}
b{{display:inline-block;width:13px;height:13px;margin-right:5px;border:1px solid #f7ecd6}} .s{{display:inline-block;border:1px solid #7a4a35;background:#33191a;padding:3px 10px;margin:3px 5px 3px 0}}</style>
<svg width="1600" height="900" style="position:absolute">{"".join(s)}</svg>
<div class="box" style="left:0;right:0;top:0;padding:5px 18px;border-width:0 0 1px"><span class="g">秦　公元前 350 年 春</span>　　金 1,240（+310）　糧 860（+120）　　{legend}</div>
<div class="box" style="left:1318px;top:585px;width:268px"><h3>咸陽</h3>秦的都城　民心 72<br>守軍 戟兵、弩兵<br>城牆二級，守得住 4 季<br><span class="s">農田 二級</span><span class="s">冶鐵坊 一級</span><span class="s">＋ 建設</span><div class="go">結束這一季</div></div>
<div class="box" style="left:14px;top:62px;font-size:14px;line-height:1.6"><span style="color:#d8a878">━</span> 平路　<span style="color:#e0705a">┅</span> 山路，慢　<span style="color:#7fb4cc">┅</span> 渡河、沿江<br>金框是都城，小門樓是關和津</div>
'''
    Path(sys.argv[1]).write_text(html, encoding="utf-8")

main()
