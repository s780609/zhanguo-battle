#!/usr/bin/env python3
"""從 0 A.D. 的錄音做出遊戲的音效和音樂，寫到 Assets/Resources/Sound。

用法：python3 tools/build_sounds.py [放原始錄音的資料夾]
需要 numpy 和 ffmpeg。原始錄音第一次會從 GitHub 下載固定的一版。
來源與授權見 Assets/Resources/Sound/LICENSE.txt（CC BY-SA 3.0）。做出來的檔案也是同樣的授權。
"""
import subprocess, sys, tempfile, urllib.request
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
import numpy as np

COMMIT = "61a3b9507d974084e6badb88a0826bd89a6d5b8b"
URL = f"https://raw.githubusercontent.com/0ad/0ad/{COMMIT}/binaries/data/mods/public/audio/"
RATE = 44100
OUT = Path(__file__).resolve().parent.parent / "Assets/Resources/Sound"
SRC = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(tempfile.gettempdir()) / "0ad-audio"
rng = np.random.default_rng(7)

SWORDS = [f"attack/weapon/swordhit_{n}.ogg" for n in ("10", "11", "12", "12b", "14a", "15b", "16", "16b", "17", "17a", "18")]
SHIELDS = [f"attack/impact/shield_wood_{n:02}.ogg" for n in (1, 2, 4, 5, 8, 9, 10, 13)]
METAL = [f"attack/impact/shield_metal_{n:02}.ogg" for n in (4, 5, 7, 8)]
ARROWS = [f"attack/impact/arrow_{n:02}.ogg" for n in range(1, 7)]
BOWS = [f"attack/weapon/bow_attack_{n:02}.ogg" for n in range(1, 13)]
FLY = [f"attack/weapon/arrowfly_{n:02}.ogg" for n in range(1, 10)]
HOOVES = [f"actor/mounted/movement/mstep{n}.ogg" for n in range(110, 116)]
STEPS = [f"actor/human/movement/hstep_dirt_MN_{n}.ogg" for n in (11, 12)] + ["actor/human/movement/hstep_run_dirt_MN_11.ogg"]
NEIGH = [f"actor/fauna/animal/horse_{n}.ogg" for n in ("attack1", "attack2", "attack3", "death1", "death2")]
SHORT = [f"actor/human/death/male_death_{n:02}.ogg" for n in (2, 5, 11, 12, 18, 19, 21, 37, 40, 47, 53, 60)]
LONG = [f"actor/human/death/male_death_{n:02}.ogg" for n in (34, 35, 36, 39, 42, 46, 49, 51, 52, 55, 57, 58)]
HORNS = ["interface/alarm/alarmalert0.ogg", "interface/alarm/alarmattackplayer_1.ogg", "interface/alarm/alarmvictory_1.ogg"]
MUSIC = {"music_menu": ("music/Eastern_Dreams.ogg", 0, None), "music_battle1": ("music/Taiko_1.ogg", 0, None), "music_battle2": ("music/Taiko_2.ogg", 0, None)}
AIR = {"air_wind": ("ambient/weather/wind_11.ogg", 60, 24), "air_river": ("ambient/water/river_med_21.ogg", 0, 24)}


def fetch(name):
    p = SRC / name
    if not p.exists():
        p.parent.mkdir(parents=True, exist_ok=True)
        urllib.request.urlretrieve(URL + name, p)
    return p


def load(name, rate=RATE):
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", str(fetch(name)), "-ac", "1", "-ar", str(rate), "-f", "f32le", "-"], capture_output=True, check=True).stdout
    return np.frombuffer(raw, dtype=np.float32).astype(np.float64)


def band(x, low, high):
    """去掉低頻的轟隆聲和太尖的聲音。"""
    f = np.fft.rfft(x)
    h = np.fft.rfftfreq(len(x), 1 / RATE)
    return np.fft.irfft(f * 1 / np.sqrt(1 + (low / np.maximum(h, 1)) ** 8) / np.sqrt(1 + (h / high) ** 8), len(x))


def trim(x, floor=.04):
    """頭尾安靜的部分切掉，尾巴淡出。"""
    loud = np.nonzero(np.abs(x) > floor * np.abs(x).max())[0]
    x = x[max(0, loud[0] - 60):min(len(x), loud[-1] + 2000)].copy()
    n = min(800, len(x) // 4)
    x[-n:] *= np.linspace(1, 0, n)
    return x


def pitch(x, k):
    """k 大於一：音高變高、變短。"""
    return np.interp(np.arange(0, len(x) - 1, k), np.arange(len(x)), x)


def level(x, peak=.9):
    return x * peak / max(1e-9, np.abs(x).max())


def loud(x, rms=.13):
    """連續的聲音照平均音量調，尖峰壓圓，不破音。"""
    return np.tanh(x * rms / max(1e-9, np.sqrt((x ** 2).mean())) * 1.1) / 1.1


def scatter(parts, seconds, n, spread=.12, gain=(.25, 1), when=None):
    """把短聲音隨機撒在一段首尾相接的循環裡。"""
    out = np.zeros(int(RATE * seconds))
    for i in range(n):
        x = pitch(parts[rng.integers(len(parts))], 1 + rng.uniform(-spread, spread)) * rng.uniform(*gain)
        t = when(i) if when else rng.uniform(0, seconds)
        at = (int(t * RATE) + np.arange(len(x))) % len(out)      # 超過結尾的接回開頭
        np.add.at(out, at, x)
    return out


def hits(name, gap=.07):
    """一段腳步或馬蹄錄音拆成一下一下。"""
    x = band(load(name), 60, 9000)
    e = np.convolve(np.abs(x), np.ones(400) / 400, "same")
    found, i = [], 0
    while i < len(x):
        if e[i] > .3 * e.max():
            a = max(0, i - 300)
            y = x[a:a + int(.16 * RATE)].copy()
            y *= np.exp(-np.arange(len(y)) / (.05 * RATE))
            if len(y) > 2000: found.append(level(y))
            i += int(gap * RATE)
        i += 50
    return found


def save(name, x, q=4):
    raw = np.clip(x, -1, 1).astype(np.float32).tobytes()
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "f32le", "-ar", str(RATE), "-ac", "1", "-i", "-", "-map_metadata", "-1", "-c:a", "libvorbis", "-q:a", str(q), str(OUT / f"{name}.ogg")], input=raw, check=True)
    print(f"{name:14} {len(x) / RATE:6.2f} 秒  尖峰 {np.abs(x).max():.2f}  平均 {np.sqrt((x ** 2).mean()):.3f}")


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    every = SWORDS + SHIELDS + METAL + ARROWS + BOWS + FLY + HOOVES + STEPS + NEIGH + SHORT + LONG + HORNS + [m[0] for m in [*MUSIC.values(), *AIR.values()]]
    with ThreadPoolExecutor(8) as ex: list(ex.map(fetch, every))

    sword = [level(trim(band(load(n), 250, 12000), .012)) for n in SWORDS]
    shield = [level(trim(band(load(n), 70, 9000))) for n in SHIELDS]
    metal = [level(trim(band(load(n), 200, 11000), .012)) for n in METAL]
    arrow = [level(trim(band(load(n), 80, 10000))) for n in ARROWS]
    short = [level(trim(band(load(n), 120, 8000), .06)) for n in SHORT]
    long = [level(trim(band(load(n), 120, 8000), .08)) for n in LONG]
    neigh = [level(trim(band(load(n), 150, 9000))) for n in NEIGH]
    hoof = [h for n in HOOVES for h in hits(n)]
    step = [h for n in STEPS for h in hits(n, .2)]
    print(f"馬蹄 {len(hoof)} 下，腳步 {len(step)} 下")

    for i, x in enumerate(sword[:8]): save(f"clash{i + 1}", level(x, .8))
    for i, x in enumerate(shield[:5]): save(f"shield{i + 1}", level(x, .8))
    for i, x in enumerate(arrow[:4]): save(f"arrow{i + 1}", level(x, .8))
    for i, x in enumerate(short[:10]): save(f"die{i + 1}", level(x, .7))
    for i, x in enumerate(neigh): save(f"horse{i + 1}", level(x, .7))
    for i, n in enumerate(HORNS): save(f"horn{i + 1}", level(band(load(n), 60, 9000), .8))

    # 一隊人放箭：很多張弓弩在半秒內先後放開，再加破空聲
    bow = [level(trim(band(load(n), 90, 9000)[int(1.45 * RATE):], .05)) for n in BOWS]
    fly = [level(band(load(n), 500, 9000)) for n in FLY]
    for k in range(3):
        out = np.zeros(int(1.3 * RATE))
        for parts, n, g in ((bow, 26, .9), (fly, 16, .5)):
            for _ in range(n):
                x = pitch(parts[rng.integers(len(parts))], rng.uniform(.85, 1.2)) * g * rng.uniform(.3, 1)
                at = int(abs(rng.normal(0, .16)) * RATE)
                x = x[:max(0, len(out) - at)]
                out[at:at + len(x)] += x
        out[-6000:] *= np.linspace(1, 0, 6000)
        save(f"volley{k + 1}", loud(out, .12))

    # 衝鋒撞上：盾、甲、馬蹄同時砸下來，壓低音高
    for k in range(3):
        out = np.zeros(int(1.4 * RATE))
        for parts, n, g, p in ((shield, 14, 1, (.45, .8)), (metal, 5, .4, (.6, .9)), (hoof, 10, .7, (.6, 1)), (sword, 4, .25, (.8, 1.1))):
            for _ in range(n):
                x = pitch(parts[rng.integers(len(parts))], rng.uniform(*p)) * g * rng.uniform(.4, 1)
                at = int(rng.exponential(.09) * RATE)
                x = x[:max(0, len(out) - at)]
                out[at:at + len(x)] += x
        out[-9000:] *= np.linspace(1, 0, 9000)
        save(f"crash{k + 1}", loud(out, .15))

    # 吶喊：很多人的長聲疊起來，先強後弱
    for k in range(3):
        out = np.zeros(int(3.6 * RATE))
        for _ in range(70):
            x = pitch(long[rng.integers(len(long))], rng.uniform(.78, 1.12)) * rng.uniform(.3, 1)
            at = int(abs(rng.normal(0, .35)) * RATE)
            x = x[:max(0, len(out) - at)]
            out[at:at + len(x)] += x
        t = np.arange(len(out)) / RATE
        out *= np.minimum(1, t / .15) * np.exp(-np.maximum(0, t - 1.6) / .8)
        out[-6000:] *= np.linspace(1, 0, 6000)
        save(f"shout{k + 1}", loud(out, .13))

    # 循環：肉搏的兵器聲、人聲、馬蹄、行軍
    melee = scatter(sword, 11, 190, gain=(.1, .8)) + scatter(shield, 11, 150, gain=(.2, .9)) + scatter(metal, 11, 40, gain=(.1, .5))
    save("loop_melee", loud(melee, .11))
    voices = scatter(long + short, 13, 150, .18, (.1, .8))
    save("loop_voices", loud(voices, .1))

    beat, horses = .46, 34      # 馬跑一步 .46 秒，三拍接騰空；每匹馬的節拍錯開
    phase, pace = rng.uniform(0, beat, horses), 16
    def gallop(i):
        h, k = i % horses, i // horses
        return phase[h] + k // 4 * beat + (0, .1, .19, .27)[k % 4] + rng.normal(0, .012)
    save("loop_hooves", loud(scatter(hoof, pace * beat, horses * pace * 4, .2, (.15, 1), gallop), .13))
    men, stride = 70, .54
    late = rng.normal(0, .055, men)
    def march(i): return late[i % men] + (i // men) * stride + rng.normal(0, .02)
    save("loop_march", loud(scatter(step, 14 * stride, men * 14, .2, (.15, 1), march), .1))

    for name, (src, start, seconds) in AIR.items():
        x = band(load(src), 50, 9000)[start * RATE:]
        n, fade = seconds * RATE, 2 * RATE
        x = x[:n + fade] if len(x) >= n + fade else x
        n = len(x) - fade
        y, k = x[:n].copy(), np.sqrt(np.linspace(0, 1, fade))
        y[:fade] = y[:fade] * k + x[n:n + fade] * k[::-1]      # 結尾淡接回開頭
        save(name, loud(y, .08), 3)

    for name, (src, *_ ) in MUSIC.items():
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", str(fetch(src)), "-map_metadata", "-1", "-map", "a", "-af", "loudnorm=I=-18:TP=-1.5", "-ar", str(RATE), "-c:a", "libvorbis", "-q:a", "3", str(OUT / f"{name}.ogg")], check=True)
    print("合計", sum(p.stat().st_size for p in OUT.glob("*.ogg")) // 1024, "KB")


if __name__ == "__main__":
    main()
