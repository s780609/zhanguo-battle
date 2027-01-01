#!/usr/bin/env python3
"""產生遊戲用的字型、旗上的字、劍形游標和圖示。改了介面文字或旗上的字就要重跑：

    pip install fonttools pillow
    python3 tools/build_text.py

輸出：
- Assets/Resources/Fonts/*.ttf：Noto 字型縮成遊戲用到的字（OFL 授權，見同資料夾的 OFL.txt）
- Assets/Resources/Art/glyphs.bytes：軍旗的毛筆字。Kit.Glyphs 每個字一張 128×128 的灰階圖，由下往上，依序相接。
  字型是 Yuji Boku，它沒有的字用霞鶩文楷 TC 加粗（都是 OFL 授權，只用來畫圖，字型檔不放進遊戲）
- Assets/Resources/Art/sword.bytes：指著敵軍時的游標，32×32 RGBA，由下往上
- Assets/Resources/Art/hand.bytes：指著點得到的東西時的游標，格式相同
- Assets/Editor/Icon.png：執行檔圖示

只檢查字夠不夠用（CI 會跑這個）：python3 tools/build_text.py --check
"""
import re
import sys
import tempfile
import urllib.request
from pathlib import Path

from fontTools import subset
from fontTools.ttLib import TTFont
from fontTools.varLib import instancer

ROOT = Path(__file__).resolve().parent.parent
FONTS, ART = ROOT / "Assets/Resources/Fonts", ROOT / "Assets/Resources/Art"
SOURCE = "https://raw.githubusercontent.com/google/fonts/main/ofl/"
FACES = {
    "NotoSansTC-Regular": ("notosanstc/NotoSansTC%5Bwght%5D.ttf", 400),
    "NotoSansTC-Bold": ("notosanstc/NotoSansTC%5Bwght%5D.ttf", 700),
    "NotoSerifTC-Black": ("notoseriftc/NotoSerifTC%5Bwght%5D.ttf", 900),
}
BRUSH = [("yujiboku/YujiBoku-Regular.ttf", 1, .008), ("lxgwwenkaitc/LXGWWenKaiTC-Bold.ttf", .98, .022)]      # 前面的沒有這個字就用後面的；字級倍數、加粗多少
CELL, EM = 128, 1.12      # 旗字一格幾點、一格是字級的幾倍
FULL = .37      # 筆畫多的字加粗到墨占一格的這麼多就好，不然會糊成一團


def used_characters():
    """ASCII 加上 Assets/Scripts 裡註解以外所有的字。不只看引號裡的：字串裡再包字串（{"春夏秋冬"[n]}）時，引號會對錯。"""
    characters = {chr(c) for c in range(0x20, 0x7F)}
    token = re.compile(r'//[^\n]*|/\*.*?\*/|"(?:\\.|[^"\\\n])*"', re.S)
    for path in (ROOT / "Assets/Scripts").rglob("*.cs"):
        code = token.sub(lambda m: m[0] if m[0][0] == '"' else "", path.read_text(encoding="utf-8"))
        characters.update(c for c in code if ord(c) > 0x7F)
    return characters


def flag_characters():
    """旗上的字：Kit.Glyphs。每個國名和武將是不是都在裡面，由 FlagTests 對著名冊檢查。"""
    code = (ROOT / "Assets/Scripts/Game/Kit.cs").read_text(encoding="utf-8")
    return "".join(re.findall(r'"([^"]+)"', re.search(r"string Glyphs = ([^;]+);", code)[1]))


def check():
    want, glyphs = used_characters(), flag_characters()
    for name in FACES:
        path = FONTS / f"{name}.ttf"
        missing = sorted(want - {chr(c) for c in TTFont(path).getBestCmap()}) if path.exists() else ["（沒有檔案）"]
        if missing:
            sys.exit(f"{name} 缺少這些字：{''.join(missing)}\n請執行 python3 tools/build_text.py 後一起 commit")
    if (ART / "glyphs.bytes").stat().st_size != len(glyphs) * CELL * CELL:
        sys.exit("glyphs.bytes 和 Kit.cs 對不上，請執行 python3 tools/build_text.py 後一起 commit")
    print(f"字型完整，共 {len(want)} 個字；旗字 {len(glyphs)} 個")


def characters():
    """旗上的毛筆字，畫成圖"""
    from PIL import Image, ImageDraw, ImageFont
    out, fine = b"", 4
    with tempfile.TemporaryDirectory() as folder:
        faces = []
        for i, (url, size, bold) in enumerate(BRUSH):
            path = Path(folder) / f"{i}.ttf"
            urllib.request.urlretrieve(SOURCE + url, path)
            em = CELL / EM * fine
            faces.append((TTFont(path).getBestCmap(), ImageFont.truetype(str(path), round(em * size)), round(em * bold)))
        for ch in flag_characters():
            face = next((f for f in faces if ord(ch) in f[0]), None)
            if face is None:
                sys.exit(f"毛筆字型都沒有「{ch}」")
            for bold in range(face[2], -1, -1):
                big = Image.new("L", (CELL * fine * 2,) * 2)
                ImageDraw.Draw(big).text((CELL * fine,) * 2, ch, 255, font=face[1], anchor="mm", stroke_width=bold, stroke_fill=255)
                x0, y0, x1, y1 = big.getbbox()      # 以字的外框置中，每個字看起來才一樣正
                x, y, r = (x0 + x1) // 2, (y0 + y1) // 2, CELL * fine // 2
                cell = big.crop((x - r, y - r, x + r, y + r)).resize((CELL, CELL), Image.LANCZOS).transpose(Image.FLIP_TOP_BOTTOM)
                if sum(cell.tobytes()) <= FULL * 255 * CELL * CELL:
                    break
            out += cell.tobytes()
    (ART / "glyphs.bytes").write_bytes(out)


def build():
    from PIL import Image, ImageDraw, ImageFont
    FONTS.mkdir(parents=True, exist_ok=True)
    text = "".join(sorted(used_characters()))
    with tempfile.TemporaryDirectory() as folder:
        for name, (url, weight) in FACES.items():
            source = Path(folder) / url.split("/")[0]
            if not source.exists():
                urllib.request.urlretrieve(SOURCE + url, source)
            font = instancer.instantiateVariableFont(TTFont(source), {"wght": weight})      # Unity 只認得可變字型的預設字重，先固定
            options = subset.Options()
            options.layout_features, options.name_IDs = ["kern", "mark", "ccmp"], ["*"]
            s = subset.Subsetter(options)
            s.populate(text=text)
            s.subset(font)
            font.save(FONTS / f"{name}.ttf")
        urllib.request.urlretrieve(SOURCE + "notosanstc/OFL.txt", FONTS / "OFL.txt")
    characters()
    # 劍尖在左上角，那裡就是點擊的位置
    k = 8
    big = Image.new("RGBA", (32 * k, 32 * k))
    d = ImageDraw.Draw(big)
    for points, fill in (([(2, 2), (9, 4), (22, 17), (17, 22), (4, 9)], "#f7ecd6"), ([(13, 24), (24, 13), (27, 16), (16, 27)], "#e2bd74"), ([(21, 24), (24, 21), (30, 27), (27, 30)], "#7a4a35")):
        p = [(x * k, y * k) for x, y in points]
        d.polygon(p, fill)
        d.line(p + p[:2], "#1b0f0e", int(1.5 * k), "curve")
    (ART / "sword.bytes").write_bytes(big.resize((32, 32), Image.LANCZOS).transpose(Image.FLIP_TOP_BOTTOM).tobytes())
    # 手指：食指尖在 (11, 2)。先畫大一圈的深色當描邊，再畫手
    big = Image.new("RGBA", (32 * k, 32 * k))
    d = ImageDraw.Draw(big)
    hand = [(9, 2, 13, 20, 2), (13, 10, 17, 20, 2), (17, 11, 21, 20, 2), (21, 13, 25, 22, 2), (9, 15, 25, 26, 3)]
    thumb = [(9, 21), (4, 14.5), (5.5, 12.5), (8, 13), (11, 17)]
    for grow, fill in ((1.4, "#1b0f0e"), (0, "#f7ecd6")):
        for x0, y0, x1, y1, r in hand:
            d.rounded_rectangle([(v + g) * k for v, g in zip((x0, y0, x1, y1), (-grow, -grow, grow, grow))], (r + grow) * k, fill)
        p = [(x * k, y * k) for x, y in thumb]
        d.polygon(p, fill)
        d.line(p + p[:2], fill, int((1.5 + grow * 2) * k), "curve")
    for x, y0 in ((13, 12.5), (17, 13), (21, 15)):
        d.line([(x * k, y0 * k), (x * k, 18 * k)], "#1b0f0e", int(.9 * k))
    d.rounded_rectangle((9 * k, 25 * k, 25 * k, 30 * k), k, "#c9341d", "#1b0f0e", int(1.2 * k))      # 袖口
    (ART / "hand.bytes").write_bytes(big.resize((32, 32), Image.LANCZOS).transpose(Image.FLIP_TOP_BOTTOM).tobytes())
    icon = Image.new("RGBA", (256, 256))
    d = ImageDraw.Draw(icon)
    d.rounded_rectangle((6, 6, 249, 249), 34, "#c9341d", "#1b0f0e", 10)
    d.rounded_rectangle((22, 22, 233, 233), 20, None, "#e2bd74", 5)
    d.text((128, 128), "戰", "#f7ecd6", font=ImageFont.truetype(str(FONTS / "NotoSerifTC-Black.ttf"), 170), anchor="mm")
    icon.save(ROOT / "Assets/Editor/Icon.png")


if __name__ == "__main__":
    if "--check" not in sys.argv:
        build()
    check()
