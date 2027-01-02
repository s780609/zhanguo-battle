#!/usr/bin/env python3
"""大地圖上「合軍」的游標：左上角一個箭頭，旁邊一方朱印寫「合」。存成 Assets/Resources/Art/join.bytes（32×32，RGBA，由下往上）。

    python3 tools/build_join.py      # 要 Pillow；字用主選單那套毛筆字，先跑過一次 tools/cards -- --scroll 才有
"""
import pathlib
import sys
import tempfile

from PIL import Image, ImageDraw, ImageFont

ROOT = pathlib.Path(__file__).resolve().parents[1]
K = 8                                                        # 畫大八倍再縮
im = Image.new('RGBA', (32 * K, 32 * K))
d = ImageDraw.Draw(im)
d.rounded_rectangle([12 * K, 12 * K, 31.4 * K, 31.4 * K], 3 * K, fill=(30, 14, 9, 255))
d.rounded_rectangle([12.9 * K, 12.9 * K, 30.5 * K, 30.5 * K], 2.4 * K, fill=(176, 40, 22, 255), outline=(244, 205, 120, 255), width=K)
font = ImageFont.truetype(str(pathlib.Path(tempfile.gettempdir()) / 'YujiBoku-Regular.ttf'), 16 * K)
d.text((21.7 * K, 21.7 * K), '合', font=font, fill=(255, 244, 214, 255), anchor='mm', stroke_width=K // 4, stroke_fill=(255, 244, 214, 255))
arrow = [(1.5, 1), (1.5, 15.5), (5.2, 12.4), (7.6, 17.6), (10.2, 16.3), (7.9, 11.4), (12.4, 11)]
d.polygon([(x * K, y * K) for x, y in arrow], fill=(255, 236, 190, 255))
d.line([(x * K, y * K) for x, y in arrow + arrow[:2]], fill=(30, 14, 9, 255), width=int(1.1 * K), joint='curve')
im = im.resize((32, 32), Image.LANCZOS)
if len(sys.argv) > 1:
    im.save(sys.argv[1])
(ROOT / 'Assets/Resources/Art/join.bytes').write_bytes(im.transpose(Image.FLIP_TOP_BOTTOM).tobytes())
