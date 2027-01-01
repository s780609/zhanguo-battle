#!/usr/bin/env python3
"""從 0 A.D. 的錄音做出遊戲的音效和音樂，寫到 Assets/Resources/Sound。

用法：python3 tools/build_sounds.py [放原始錄音的資料夾]
只重做竹簡的聲音：python3 -c "import sys; sys.path.insert(0, 'tools'); import build_sounds as b; b.bamboo()"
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
FLESH = [f"attack/impact/fleshimp_{n}.ogg" for n in (10, 11, 12)] + [f"attack/impact/fleshstab_{n:02}.ogg" for n in (1, 2, 3)]
SHAFT = [f"attack/impact/shield_wood_{n:02}.ogg" for n in (3, 6, 7, 9, 11, 12, 14, 16)] + [f"attack/impact/arrow_wood_{n:02}.ogg" for n in range(1, 4)]
# 曲名: (原檔, 從第幾秒開始, 到第幾秒)。哪種戰況放哪幾首寫在 Assets/Scripts/Art/Conductor.cs
MUSIC = {
    "music_menu": ("Eastern_Dreams", 0, None),
    "music_eve1": ("Red_Dawn", 24, None), "music_eve2": ("Hill_of_Sorrows", 0, None),
    "music_battle1": ("Taiko_1", 0, None), "music_battle2": ("Taiko_2", 0, None), "music_battle3": ("Harsh_Lands_Rugged_People", 0, 158), "music_battle4": ("Bandit_Country", 0, None),
    "music_fierce1": ("Expedition", 0, None), "music_fierce2": ("Alba_Longa_Burns", 0, None), "music_fierce3": ("Northern_Frontier", 5, None),
    "music_peril1": ("Only_300_Stood", 5, 143), "music_peril2": ("Point_of_No_Return", 5, 143),
    "music_win": ("You_are_Victorious!", 0, None), "music_lost": ("Dried_Tears", 0, None),
}
AIR = {"air_wind": ("ambient/weather/wind_11.ogg", 60, 24), "air_river": ("ambient/water/river_med_21.ogg", 0, 24)}


def fetch(name):
    p = SRC / name
    if not p.exists():
        p.parent.mkdir(parents=True, exist_ok=True)
        urllib.request.urlretrieve(URL + urllib.request.quote(name), p)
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


def low(x, cut):
    """只留低頻：悶的撞擊，或隔得遠的聲音。"""
    f = np.fft.rfft(x)
    return np.fft.irfft(f / np.sqrt(1 + (np.fft.rfftfreq(len(x), 1 / RATE) / cut) ** 4), len(x))


def mix(seconds, *layers):
    """疊聲音：每一層是 (聲音, 音量, 晚幾秒)。"""
    out = np.zeros(int(RATE * seconds))
    for x, g, late in layers:
        at = int(late * RATE)
        x = x[:max(0, len(out) - at)]
        out[at:at + len(x)] += x * g
    return out


def convolve(x, h):
    n = len(x) + len(h) - 1
    return np.fft.irfft(np.fft.rfft(x, n) * np.fft.rfft(h, n), n)


def blade(hit, base, ring):
    """
    刀身的餘音。錄音只有兩千赫以上的「叮」，沒有刀身的重量，所以用同一下撞擊去敲一根兩頭自由的金屬條：
    各個泛音照樑的振動比例排，越高的停得越快；手握著，低的幾個也撐不久。每個泛音是很近的一對，才有真的金屬那種抖動。
    """
    t = np.arange(int(RATE * .7)) / RATE
    h = np.zeros(len(t))
    for k in range(1, 15):
        f = base * ((2 * k + 1) / 3.011) ** 2 * rng.uniform(.97, 1.03)
        if f > 9500: break
        long_ = ring * min(1, f / 700) * (1200 / max(f, 1200)) ** .55
        for g in (1, .7): h += g * f ** -.35 * np.sin(2 * np.pi * f * (1 + rng.uniform(0, .006)) * t + rng.uniform(0, 6.28)) * np.exp(-t * 6.9 / long_)
    return level(convolve(hit[:int(.02 * RATE)], h))


def outdoors(x, wet=.1):
    """曠野裡的回音：幾個稀疏的反射，再一小段很快散掉的尾巴。完全乾的聲音聽起來像在耳機裡敲。"""
    t = np.arange(int(RATE * .45)) / RATE
    tail = rng.normal(0, 1, len(t)) * np.exp(-t / .07) * (t > .018) * .035
    for late, g in ((.023, .5), (.041, .34), (.067, .25)): tail[int(late * rng.uniform(.85, 1.15) * RATE)] += g * rng.choice((-1, 1))
    y = low(convolve(x, tail), 3200)
    y[:len(x)] = y[:len(x)] * wet * 2 + x
    return y


def onset(x, before=.012):
    """從最大聲那一下前面一點開始。"""
    e = np.convolve(np.abs(x), np.ones(200) / 200, "same")
    k = int(e.argmax())
    while k > 0 and e[k] > .12 * e.max(): k -= 1
    return x[max(0, k - int(before * RATE)):]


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


def tune(name):
    """音樂：剪掉頭尾太安靜的部分，整首一起調到同樣響度。不壓縮，原曲的強弱要留著。"""
    src, start, end = MUSIC[name]
    cut = ["-ss", str(start)] + (["-to", str(end)] if end else []) + ["-i", str(fetch(f"music/{src}.ogg"))]
    said = subprocess.run(["ffmpeg", "-hide_banner", *cut, "-map", "a", "-af", "ebur128", "-f", "null", "-"], capture_output=True, text=True, check=True).stderr
    gain = -18 - float(said.rsplit("I:", 1)[1].split()[0])
    fade = f"volume={gain:.2f}dB,alimiter=limit=.89:level=false" + (",afade=t=in:d=2" if start else "") + (f",afade=t=out:st={end - start - 4}:d=4" if end else "")
    subprocess.run(["ffmpeg", "-v", "error", "-y", *cut, "-map_metadata", "-1", "-map", "a", "-af", fade, "-ar", str(RATE), "-c:a", "libvorbis", "-q:a", "3", str(OUT / f"{name}.ogg")], check=True)
    print(f"{name:14} {src}，{gain:+.1f} dB")


def bamboo():
    """
    主選單的竹簡：碰到一支、整卷攤開、捲起來。竹片又薄又硬，碰在一起是短而亮的「喀」，
    所以把木盾和木桿被打到的錄音升高、切短。用自己的亂數，單獨重做時不會動到別的聲音。
    """
    dice = np.random.default_rng(11)
    knock = [level(trim(band(load(n), 420, 9500), .03)) for n in SHAFT]
    def tick(k, long_):
        x = pitch(knock[int(dice.integers(len(knock)))], k)[:int(.16 * RATE)].copy()
        return level(x * np.exp(-np.arange(len(x)) / (long_ * RATE)))
    def one(k): return mix(.22, (tick(k, .022), .8, 0), (tick(k * 1.35, .012), .35, dice.uniform(.004, .012)), (low(tick(k * .55, .03), 900), .3, 0))
    for i in range(5):
        save(f"bamboo{i + 1}", level(trim(outdoors(one(dice.uniform(1.5, 2.1)), .05), .01), .7))
    # 攤開：竹簡一支一支離開捲筒，速度先快後慢，密密的一串；底下墊一點滾動的悶聲
    for name, seconds, n, count in (("unroll", 1.0, 34, 2), ("rollup", .27, 13, 2)):
        for i in range(count):
            out = np.zeros(int((seconds + .25) * RATE))
            for k in range(n):
                u = (k + dice.uniform(-.35, .35) + .5) / n
                when = seconds * (.5 - np.sin(np.arcsin(1 - 2 * min(1, max(0, u))) / 3))      # 和畫面上攤開的快慢一樣
                x, g = tick(dice.uniform(1.35, 2.2), .016), dice.uniform(.25, 1) * (1 if k % 5 else 1.5)
                at = int(max(0, when) * RATE)
                out[at:at + len(x)] += x[:len(out) - at] * g
                y = low(tick(dice.uniform(.5, .7), .03), 700)
                out[at:at + len(y)] += y[:len(out) - at] * g * .3
            save(f"{name}{i + 1}", level(trim(outdoors(out, .05), .01), .7))


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    every = SWORDS + SHIELDS + METAL + FLESH + SHAFT + ARROWS + BOWS + FLY + HOOVES + STEPS + NEIGH + SHORT + LONG + HORNS + [f"music/{m[0]}.ogg" for m in MUSIC.values()] + [m[0] for m in AIR.values()]
    with ThreadPoolExecutor(8) as ex: list(ex.map(fetch, every))

    sword = [level(trim(band(load(n), 250, 12000), .012)) for n in SWORDS]
    wood = [level(trim(band(load(n), 70, 9000))) for n in SHIELDS]
    shaft = [level(trim(band(load(n), 180, 9000))) for n in SHAFT]
    flesh = [level(trim(band(load(n), 70, 7000), .06)) for n in FLESH]
    metal = [level(trim(band(load(n), 200, 11000), .012)) for n in METAL]
    arrow = [level(trim(band(load(n), 80, 10000))) for n in ARROWS]
    short = [level(trim(band(load(n), 120, 8000), .06)) for n in SHORT]
    long = [level(trim(band(load(n), 120, 8000), .08)) for n in LONG]
    neigh = [level(trim(band(load(n), 150, 9000))) for n in NEIGH]
    hoof = [h for n in HOOVES for h in hits(n)]
    step = [h for n in STEPS for h in hits(n, .2)]
    print(f"馬蹄 {len(hoof)} 下，腳步 {len(step)} 下")

    def pick(parts): return parts[rng.integers(len(parts))]
    def cut(x, floor=.012): return level(trim(x, floor), .8)

    # 刀劍互碰：兩把刀身的餘音打底，錄音壓低音高當撞擊，再加握柄的悶響；兩下之間常常會抖著再碰一次
    clash = []
    for i in range(10):
        hit = sword[i % len(sword)]
        ring = rng.uniform(.16, .5)
        body = mix(.75, (blade(hit, rng.uniform(150, 230), ring), .5, 0), (blade(hit, rng.uniform(190, 300), ring * .7), .36, .001),
                   (pitch(hit, rng.uniform(.58, .8)), .42, 0), (hit, .13, 0), (low(pitch(pick(wood), rng.uniform(.8, 1.1)), 1500), .5, 0))
        if i % 3: body += mix(.75, (body[:int(.3 * RATE)].copy(), rng.uniform(.2, .45), rng.uniform(.011, .045)))
        clash.append(cut(outdoors(body)))
    # 砍中皮甲：沒有金屬聲，是悶的一記加一點甲片碰撞
    strike = []
    for i in range(10):
        body = mix(.5, (low(pitch(pick(wood), rng.uniform(.45, .7)), 1500), .7, 0), (pitch(flesh[i % len(flesh)], rng.uniform(.8, 1.15)), .55, .002),
                   (pitch(pick(shaft), rng.uniform(.6, .85)), .22, .003), (pitch(pick(metal), rng.uniform(.7, 1)), .05, .006))
        strike.append(cut(outdoors(body, .07)))
    # 長兵的木桿相撞
    pole = []
    for i in range(6):
        body = mix(.45, (pitch(shaft[i % len(shaft)], rng.uniform(.75, 1.05)), .8, 0), (pitch(pick(shaft), rng.uniform(.9, 1.3)), .35, rng.uniform(.008, .03)), (low(pick(wood), 900), .3, 0))
        pole.append(cut(outdoors(body, .08)))
    # 打在盾上：木板的悶響
    shield = []
    for i in range(6):
        body = mix(.5, (pitch(wood[i % len(wood)], rng.uniform(.6, .85)), .8, 0), (low(pitch(pick(wood), rng.uniform(.4, .55)), 500), .6, .002), (pitch(pick(sword), .6), .05, .001))
        shield.append(cut(outdoors(body, .08)))
    for kind, parts in (("clash", clash), ("strike", strike), ("pole", pole), ("shield", shield)):
        for i, x in enumerate(parts): save(f"{kind}{i + 1}", x)
    for i, x in enumerate(arrow[:4]): save(f"arrow{i + 1}", level(x, .8))
    for i, x in enumerate(short[:10]): save(f"die{i + 1}", level(x, .7))
    for i, x in enumerate(neigh): save(f"horse{i + 1}", level(x, .7))
    for i, n in enumerate(HORNS): save(f"horn{i + 1}", level(band(load(n), 60, 9000), .8))

    # 單發：拉近時聽得到每個射手自己的弦聲。弩有木托，聲音短而硬；弓是弦的嗡聲
    bow = [level(trim(onset(band(load(n), 90, 9000)[int(1 * RATE):int(1.62 * RATE)]), .04)) for n in BOWS]
    fly = [level(band(load(n), 500, 9000)) for n in FLY]
    for i in range(6):
        x = bow[i]
        save(f"loose{i + 1}", cut(outdoors(mix(.5, (pitch(x, rng.uniform(.8, .95)), .7, 0), (pitch(pick(shaft), rng.uniform(1.05, 1.35)), .4, .001), (low(pitch(pick(wood), rng.uniform(.6, .8)), 500), .45, .001)), .08)))
        save(f"twang{i + 1}", cut(outdoors(mix(.5, (pitch(bow[i + 6], rng.uniform(1, 1.15)), .9, 0), (low(x, 700), .3, .002)), .06)))
        save(f"whiz{i + 1}", level(trim(band(load(FLY[i]), 700, 10000), .05), .7))
    # 弩上弦：弦拉緊的吱嘎聲，最後懸刀扣住「喀」一聲
    for i in range(4):
        creak = band(load(BOWS[i * 3 + 1]), 250, 7000)[int(.45 * RATE):int(1.05 * RATE)]
        creak = level(creak) * np.linspace(.35, 1, len(creak)) ** 1.5
        creak[-300:] *= np.linspace(1, 0, 300)
        click = mix(.25, (pitch(pick(shaft), rng.uniform(1.5, 1.9)), .8, 0), (pitch(pick(metal), rng.uniform(1.2, 1.5)), .3, .004), (pitch(pick(shaft), 1.6), .4, .03))
        save(f"cock{i + 1}", cut(outdoors(mix(1, (creak, .32, 0), (level(click), .8, .59)), .05), .02))

    # 一隊人放箭：很多張弓弩在半秒內先後放開，再加破空聲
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
    # 混戰：近的清楚、遠的悶又小聲，一陣密一陣疏。打中皮甲和木桿的比刀劍互碰多得多
    span = 23
    def far(parts, k): return [level(low(x, (9000, 2600, 1100)[k])) for x in parts]
    def surge(i):
        while True:
            t = rng.uniform(0, span)
            if rng.uniform(0, 1.6) < 1 + .35 * np.sin(2 * np.pi * t / span * 2) + .25 * np.sin(2 * np.pi * t / span * 5 + 1): return t
    melee = 0
    for k, (n, g) in enumerate(((.12, 1), (.33, .5), (1, .28))):
        for parts, many in ((clash, 90), (strike, 260), (pole, 200), (shield, 170)): melee = melee + scatter(far(parts, k), span, int(many * n), .15, (.25 * g, g), surge)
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

    bamboo()
    with ThreadPoolExecutor(3) as ex: list(ex.map(tune, MUSIC))
    print("合計", sum(p.stat().st_size for p in OUT.glob("*.ogg")) // 1024, "KB")


if __name__ == "__main__":
    main()
