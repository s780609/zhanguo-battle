"""大地圖近看的地面紋理：把 Poly Haven 的四張空照（CC0）的明暗合成一張 1024×1024 的圖。

紅：草地 rocky_terrain_02，綠：岩壁 marble_cliff_05，藍：泥土 dirt_aerial_03，透明度：碎石坡 aerial_rocks_04。
只留明暗，顏色由著色器決定；大片的深淺先抹平，鋪滿整張地圖才看不出重複。128 是不加不減。
用法：python3 tools/campaign/detail.py Assets/Resources/Art/realmdetail.bytes（要 numpy、pillow，會從 dl.polyhaven.org 下載）
"""
import io
import sys
import urllib.request

import numpy as np
from PIL import Image

NAMES = ["rocky_terrain_02", "marble_cliff_05", "dirt_aerial_03", "aerial_rocks_04"]
SPREAD = [26, 44, 24, 38]      # 每張的對比


def load(name):
    url = f"https://dl.polyhaven.org/file/ph-assets/Textures/jpg/1k/{name}/{name}_diff_1k.jpg"
    ask = urllib.request.Request(url, headers={"User-Agent": "Mozilla/5.0"})
    img = Image.open(io.BytesIO(urllib.request.urlopen(ask, timeout=60).read())).convert("RGB").resize((1024, 1024))
    return np.asarray(img, float) @ [.3, .59, .11]


def flatten(a, spread):
    f = np.fft.fftfreq(1024)
    low = np.exp(-(f[:, None] ** 2 + f[None] ** 2) * (2 * np.pi * 70) ** 2 / 2)      # 首尾相接的模糊，接縫才不會跑出來
    a = a - .85 * np.fft.ifft2(np.fft.fft2(a) * low).real
    a = (a - a.mean()) / a.std()
    return np.clip(128 + np.clip(a, -1.9, 2.8) * spread, 0, 255).round().astype(np.uint8)


if __name__ == "__main__":
    out = np.dstack([flatten(load(n), s) for n, s in zip(NAMES, SPREAD)])
    open(sys.argv[1], "wb").write(out.tobytes())
    print(out.shape, out.reshape(-1, 4).mean(0))
