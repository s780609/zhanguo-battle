#!/usr/bin/env python3
"""自己編的四首戰鬥音樂，寫到 Assets/Resources/Sound。

用法：python3 tools/build_music.py [曲名…]（不給就全做）
需要 numpy、ffmpeg、fluidsynth 和 MuseScore_General 取樣音色（Ubuntu：apt install fluidsynth musescore-general-soundfont，MIT 授權）。
鼓是 0 A.D. 的 Taiko_2 裡一下一下剪出來的真實太鼓（CC BY-SA 3.0），所以做出來的曲子也是 CC BY-SA 3.0。

曲子寫成資料：旋律是「音名+八度:拍數」，和弦一小節一個。用五聲的羽調，配六級、七級回主音的進行，是一路往上衝的感覺。
"""
import struct, subprocess, sys, tempfile
from pathlib import Path
import numpy as np
import build_sounds as raw

raw.SRC = Path(tempfile.gettempdir()) / "0ad-audio"      # 它自己會把第一個參數當成資料夾
RATE, OUT = raw.RATE, raw.OUT
FONT = next((p for p in map(Path, ("/usr/share/sounds/sf3/MuseScore_General_Full.sf3", "/usr/share/sounds/sf3/MuseScore_General.sf3")) if p.exists()), None)
STEP = {"C": 0, "D": 2, "E": 4, "F": 5, "G": 7, "A": 9, "B": 11}

# 樂器：(音色庫, 編號, 左右 0–127, 混音時的分量 dB, 殘響)
BAND = {
    "basses": (50, 48, 78, -6, .16), "celli": (40, 48, 82, -4, .18), "violas": (30, 48, 70, -7, .20), "violins": (20, 48, 40, -6, .26), "violins2": (25, 48, 52, -8, .26),
    "horns": (0, 60, 46, 0, .34), "trombones": (0, 57, 84, -4, .26), "trumpets": (0, 56, 74, -4, .28), "tuba": (0, 58, 78, -8, .2),
    "choir": (0, 52, 64, -8, .42), "pad": (0, 49, 64, -12, .36), "timpani": (0, 47, 60, -5, .3),
}


def num(name):
    k = STEP[name[0]] + (1 if "#" in name else -1 if "b" in name[1:] else 0)
    return 12 * (int(name[-1]) + 1) + k


def tune(text):
    """「D4:1 A4:1.5 -:.5」變成 (第幾拍, 幾拍長, 音高)。"""
    at, out = 0, []
    for w in text.split():
        if w == "|": continue
        n, d = w.split(":")
        if n != "-": out.append((at, float(d), num(n)))
        at += float(d)
    return out


CHORDS = {"Dm": "D F A", "F": "F A C", "Bb": "Bb D F", "C": "C E G", "Am": "A C E", "Gm": "G Bb D", "Em": "E G B", "G": "G B D", "D": "D F# A", "Bm": "B D F#", "Cm": "C Eb G", "Ab": "Ab C Eb", "Eb": "Eb G Bb", "Fm": "F Ab C", "A": "A C# E"}


def chord(name): return [(STEP[w[0]] + (1 if "#" in w else -1 if "b" in w else 0)) % 12 for w in CHORDS[name].split()]


def near(pc, low): return low + (pc - low) % 12      # 不低於 low 的那個音


class Song:
    def __init__(self, bpm, bar, seed):
        self.bpm, self.bar, self.notes, self.hits, self.dice = bpm, bar, {k: [] for k in BAND}, [], np.random.default_rng(seed)

    def play(self, who, at, long_, note, vel): self.notes[who].append((at, long_, note, min(124, max(1, int(vel)))))

    def sing(self, who, at, melody, vel, up=0, short=.96):
        """一條旋律。長音和往上跳的音重一點，像真的在吹。"""
        last = 0
        for t, d, n in melody:
            self.play(who, at + t, d * short, n + up, vel + (6 if d >= 1.5 else 0) + (5 if n > last else -3) + self.dice.integers(-3, 4))
            last = n

    def hit(self, kind, at, force=1.0): self.hits.append((kind, at, force))


# ---- 固定的幾種織體：低音弦樂、銅管的重音、鼓 ----

def engine(s, bar, chords, vel=92, high=True):
    """低音弦樂一直跑的十六分音符：重音是三、三、二。四拍子和三連音的曲子各一種。"""
    three = s.bar == 4 and s.beat == 3
    n = 12 if three else 16
    for i, c in enumerate(chords):
        pcs = chord(c); r = near(pcs[0], 36); f = near(pcs[2], r); t = near(pcs[1], r + 12)
        for k in range(n):
            at = (bar + i) * 4 + k * 4 / n
            if three:
                if k % 3 == 1: continue                                  # 噠—噠噠—噠：馬蹄
                strong = k % 3 == 0; note = r if k % 6 < 5 else f
            else:
                strong = k in (0, 6, 12); note = [r, r, r + 12, r, r, r, f + 12, r, r, r + 12, r, r, t, r, f, r][k]
            v = vel + (18 if strong else -6 if k % 2 else 0)
            s.play("celli", at, 3.2 / n, note + 12 if note < 45 else note, v)
            if strong or k % 2 == 0: s.play("basses", at, 3.6 / n, note if note < 50 else note - 12, v - 4)
            if high and (three or k % 2 == 0 or k in (7, 15)): s.play("violas", at, 3.0 / n, near(pcs[(k // 2) % 3], 55), v - 16)


def stabs(s, bar, chords, vel=100, who=("trombones", "horns")):
    """銅管齊奏的重音，和低音弦樂的重音對在一起。"""
    spots = (0, 1.5, 3) if s.beat == 4 else (0, 2 / 3, 2)
    for i, c in enumerate(chords):
        pcs = chord(c)
        for j, p in enumerate(spots):
            for who_, low in zip(who, (48, 55)):
                for pc in (pcs[0], pcs[2]) if who_ == "trombones" else pcs: s.play(who_, (bar + i) * 4 + p, .42 if j else .7, near(pc, low), vel - 7 * j)
            s.play("tuba", (bar + i) * 4 + p, .5, near(pcs[0], 31), vel - 7 * j)


def hold(s, bar, chords, vel=70, who=("choir", "pad")):
    for i, c in enumerate(chords):
        pcs = chord(c)
        for w in who:
            for pc in pcs: s.play(w, (bar + i) * 4, 3.95, near(pc, 58 if w == "choir" else 50), vel)
            if w == "choir": s.play(w, (bar + i) * 4, 3.95, near(pcs[0], 46), vel + 6)


def runs(s, bar, chords, vel=78):
    """小提琴在上面飛快地跑。"""
    n = 12 if s.beat == 3 else 16
    for i, c in enumerate(chords):
        pcs = chord(c); ladder = sorted({near(pc, low) for pc in pcs for low in (62, 74)})
        for k in range(n):
            j = k % (2 * len(ladder) - 2); j = j if j < len(ladder) else 2 * len(ladder) - 2 - j
            s.play("violins", (bar + i) * 4 + k * 4 / n, 3.4 / n, ladder[j], vel + (12 if k % (n // 4) == 0 else 0))
            s.play("violins2", (bar + i) * 4 + k * 4 / n, 3.4 / n, ladder[max(0, j - 2)], vel - 8)


def drums(s, bar, bars, level=1.0, busy=1):
    """太鼓隊：大鼓打重音，小鼓填滿中間，每四小節最後一拍半滾奏推進下一句。busy 0 稀疏、1 平常、2 最滿。"""
    for i in range(bars):
        at = (bar + i) * 4; last = i % 4 == 3
        if s.beat == 3:
            big, mid, rim = (0, 2), (2 / 3, 1, 5 / 3, 8 / 3, 3, 11 / 3), (1 / 3, 1, 4 / 3, 7 / 3, 3, 10 / 3)
            fill = [2 + k / 3 for k in range(6)]
        else:
            big, mid, rim = (0, 1.5, 3), (.75, 1, 2, 2.5, 2.75, 3.5, 3.75), (.5, 1, 1.25, 2, 2.25, 3.5)
            fill = [2.5 + k / 4 for k in range(6)]
        for k, b in enumerate(big):
            if last and b >= 2.5: continue
            s.hit("don", at + b, level * (1 if k == 0 else .82))
        if busy:
            for b in mid:
                if not (last and b >= fill[0]): s.hit("mid", at + b, level * (.62 if b % 1 == 0 else .46))
        if busy > 1:
            for b in rim: s.hit("ka", at + b, level * .5)
        if last:
            for k, b in enumerate(fill): s.hit("mid", at + b, level * (.5 + .09 * k)); s.hit("don", at + b, level * (.25 + .09 * k))
        if busy: s.play("timpani", at, .9, near(s.root, 38), 96 * level); s.play("timpani", at + (3 if s.beat == 4 else 2), .7, near(s.root + 7, 38), 78 * level)


def swell(s, bar, force=1.0): s.hit("crash", bar * 4, force)


# ---- 四首曲子 ----

def march():
    """擊鼓進軍：剛接戰。鼓先起，號角吹出主題，第二段轉高，最後整個升一個全音。"""
    s = Song(140, 4, 1); s.beat = 4; s.root = 2
    one = tune("D4:1 A4:1.5 G4:.5 A4:1 | C5:1.5 A4:.5 G4:1 F4:1 | G4:1 A4:.5 C5:.5 D5:2 | A4:3 F4:.5 G4:.5 | A4:1 D5:1.5 C5:.5 D5:1 | F5:1.5 D5:.5 C5:1 A4:1 | C5:1 D5:.5 C5:.5 A4:1 G4:1 | D5:4")
    two = tune("D5:.75 D5:.25 D5:1 F5:1 G5:1 | A5:2 G5:.5 F5:.5 G5:1 | F5:1.5 D5:.5 C5:1 D5:1 | A4:1 C5:3 | D5:.75 D5:.25 F5:1 G5:1 A5:1 | C6:2 A5:.5 G5:.5 A5:1 | G5:1 A5:.5 G5:.5 F5:1 G5:1 | D5:4")
    a, b = "Dm F Bb Am Dm Bb C Dm".split(), "Bb C Dm F Bb F C Dm".split()
    b0 = 0
    for k, f in ((0, 1), (1.5, .7), (3, .8), (4, 1), (5.5, .7), (6, .6), (6.5, .7), (7, .8)): s.hit("don", k, f)
    drums(s, 2, 2, .9, 1)
    engine(s, 2, ["Dm"] * 2, 78, False)
    swell(s, 4); drums(s, 4, 8, .95, 1); engine(s, 4, a); stabs(s, 4, a, 92)
    swell(s, 12); drums(s, 12, 8, 1, 1); engine(s, 12, a); s.sing("horns", 48, one, 104); s.sing("trombones", 48, one, 88, -12); hold(s, 12, a, 58, ("pad",))
    swell(s, 20); drums(s, 20, 8, 1, 2); engine(s, 20, a); s.sing("horns", 80, one, 110); s.sing("trumpets", 80, one, 90); s.sing("trombones", 80, one, 92, -12); runs(s, 20, a, 70); hold(s, 20, a, 64)
    swell(s, 28); drums(s, 28, 16, 1, 2); engine(s, 28, b + b, 96)
    s.sing("trumpets", 112, two, 100); s.sing("horns", 112, two, 104, -12); hold(s, 28, b, 70)
    swell(s, 36); s.sing("trumpets", 144, two, 106); s.sing("horns", 144, two, 108, -12); s.sing("violins", 144, two, 96, 0); s.sing("trombones", 144, two, 92, -24); hold(s, 36, b, 78)
    drums(s, 44, 4, .9, 2); engine(s, 44, ["Dm", "Dm", "C", "C"], 88); stabs(s, 44, ["Dm", "Dm", "C", "C"], 104)
    up = "Em G C Bm Em C D Em".split(); s.root = 4
    for q, at in enumerate((48, 56)):
        swell(s, at); drums(s, at, 8, 1, 2); engine(s, at, up, 98); hold(s, at, up, 80); runs(s, at, up, 76 + 6 * q)
        s.sing("horns", at * 4, one, 112, 2); s.sing("trumpets", at * 4, one, 104, 2 + 12 * 0); s.sing("trombones", at * 4, one, 98, -10)
    swell(s, 64); s.hit("don", 256, 1.1); stabs(s, 64, ["Em"], 112); s.end = 66
    return s


def gallop():
    """破陣：騎兵衝起來的三連音，越來越高。"""
    s = Song(144, 4, 2); s.beat = 3; s.root = 4; T = "0.6667"; t = "0.3333"
    one = tune(f"E4:{T} E4:{t} G4:1 A4:1 B4:1 | D5:2 B4:{T} A4:{t} B4:1 | G4:{T} A4:{t} B4:1 E5:2 | D5:{T} B4:{t} A4:3 | E5:{T} E5:{t} D5:1 B4:1 D5:1 | E5:2 G5:{T} E5:{t} D5:1 | B4:1 D5:{T} B4:{t} A4:1 G4:1 | E4:{T} G4:{t} B4:1 E5:2")
    two = tune(f"G5:2 E5:{T} D5:{t} E5:1 | D5:2 B4:{T} D5:{t} E5:1 | G5:1 A5:1 B5:{T} A5:{t} G5:1 | A5:4 | B5:2 A5:{T} G5:{t} A5:1 | G5:{T} E5:{t} D5:1 E5:2 | G5:{T} G5:{t} E5:1 D5:1 B4:1 | E5:4")
    a, b = "Em D C D Em C D Em".split(), "C G C D G Em D Em".split()
    swell(s, 0); drums(s, 0, 4, .95, 2); engine(s, 0, ["Em"] * 4, 84, False); stabs(s, 2, ["Em"] * 2, 98)
    for at, q in ((4, 0), (12, 1)):
        swell(s, at); drums(s, at, 8, 1, 1 + q); engine(s, at, a, 94); s.sing("horns", at * 4, one, 106 + 5 * q); s.sing("trombones", at * 4, one, 90, -12)
        if q: s.sing("trumpets", at * 4, one, 98); hold(s, at, a, 72)
    for at, q in ((20, 0), (28, 1)):
        swell(s, at); drums(s, at, 8, 1, 2); engine(s, at, b, 98); hold(s, at, b, 76 + 6 * q); s.sing("trumpets", at * 4, two, 102 + 5 * q); s.sing("horns", at * 4, two, 106, -12)
        if q: runs(s, at, b, 80)
    drums(s, 36, 4, 1, 2); stabs(s, 36, "Em Em D D".split(), 106); engine(s, 36, "Em Em D D".split(), 96, False)
    s.root = 7; c = "Gm F Eb F Gm Eb F Gm".split()
    for at, q in ((40, 0), (48, 1)):
        swell(s, at); drums(s, at, 8, 1, 2); engine(s, at, c, 100); hold(s, at, c, 82); runs(s, at, c, 82); s.sing("horns", at * 4, one, 112, 3); s.sing("trumpets", at * 4, one, 106, 3); s.sing("trombones", at * 4, one, 100, -9)
    swell(s, 56); s.hit("don", 224, 1.1); stabs(s, 56, ["Gm"], 114); s.end = 58
    return s


def storm():
    """陷陣：最激烈的時候。短句一直往前逼，銅管和鼓一起砸。"""
    s = Song(152, 4, 3); s.beat = 4; s.root = 0
    one = tune("C5:.5 C5:.5 Eb5:.5 C5:.5 F5:1 Eb5:1 | G5:1.5 F5:.5 Eb5:1 C5:1 | Eb5:.5 F5:.5 G5:1 Bb5:1 G5:1 | F5:3 Eb5:.5 F5:.5 | G5:1 C5:.5 Eb5:.5 F5:1 G5:1 | Bb5:1.5 G5:.5 F5:1 Eb5:1 | F5:.5 Eb5:.5 C5:1 Bb4:1 Eb5:1 | C5:4")
    two = tune("C5:2 G4:1 C5:1 | Eb5:2 F5:1 Eb5:1 | G5:3 F5:1 | F5:1 Eb5:1 Bb4:2 | C5:2 Eb5:1 F5:1 | G5:2 Bb5:1 G5:1 | C6:2 Bb5:1 G5:1 | C6:4")
    a, b = "Cm Ab Eb Bb Cm Eb Bb Cm".split(), "Ab Bb Eb Bb Ab Eb Bb Cm".split()
    swell(s, 0); drums(s, 0, 4, 1, 2); stabs(s, 0, ["Cm"] * 2 + ["Ab", "Bb"], 104); engine(s, 0, ["Cm"] * 2 + ["Ab", "Bb"], 92, False)
    for at, q in ((4, 0), (12, 1)):
        swell(s, at); drums(s, at, 8, 1, 2); engine(s, at, a, 98); s.sing("horns", at * 4, one, 108, -12); s.sing("trumpets", at * 4, one, 98 + 6 * q); hold(s, at, a, 62 + 14 * q)
        if q: s.sing("trombones", at * 4, one, 96, -24); s.sing("violins", at * 4, one, 98)
    for at, q in ((20, 0), (28, 1)):
        swell(s, at); drums(s, at, 8, 1, 1 + q); engine(s, at, b, 96); runs(s, at, b, 78 + 8 * q); hold(s, at, b, 80); s.sing("horns", at * 4, two, 112, -12); s.sing("trombones", at * 4, two, 98, -24)
        if q: s.sing("trumpets", at * 4, two, 104)
    drums(s, 36, 4, 1.05, 2); stabs(s, 36, "Cm Cm Ab Bb".split(), 112)
    s.root = 2; c, d = "Dm Bb F C Dm F C Dm".split(), "Bb C F C Bb F C Dm".split()
    swell(s, 40); drums(s, 40, 16, 1, 2); engine(s, 40, c + d, 102); hold(s, 40, c + d, 84)
    s.sing("horns", 160, one, 112, -10); s.sing("trumpets", 160, one, 106, 2); s.sing("trombones", 160, one, 100, -22); runs(s, 40, c, 82)
    swell(s, 48); s.sing("horns", 192, two, 114, -10); s.sing("trumpets", 192, two, 108, 2); s.sing("trombones", 192, two, 102, -22); runs(s, 48, d, 88)
    swell(s, 56); s.hit("don", 224, 1.1); stabs(s, 56, ["Dm"], 114); s.end = 58
    return s


def stand():
    """背水：撐不住了還在撐。慢一點、沉一點，人聲和大鼓，後半又站起來。"""
    s = Song(120, 4, 4); s.beat = 4; s.root = 9
    one = tune("A4:2 C5:1 D5:1 | E5:3 D5:1 | C5:1.5 D5:.5 C5:1 A4:1 | G4:3 A4:1 | A4:2 E5:1 G5:1 | A5:3 G5:1 | E5:1 G5:.5 E5:.5 D5:1 C5:1 | A4:4")
    a = "Am F C G F Am G Am".split(); CHORDS.setdefault("Am", "A C E")
    drums(s, 0, 4, .8, 0); hold(s, 0, ["Am", "Am", "F", "G"], 62)
    swell(s, 4, .7); drums(s, 4, 8, .9, 0); engine(s, 4, a, 78, False); hold(s, 4, a, 66); s.sing("celli", 16, one, 104, -12); s.sing("horns", 16, one, 84, -12)
    swell(s, 12); drums(s, 12, 8, 1, 1); engine(s, 12, a, 90); hold(s, 12, a, 76); s.sing("horns", 48, one, 108, -12); s.sing("violins", 48, one, 96)
    swell(s, 20); drums(s, 20, 8, 1, 2); engine(s, 20, a, 96); stabs(s, 20, a, 100); hold(s, 20, a, 84)
    for at, q in ((28, 0), (36, 1)):
        swell(s, at); drums(s, at, 8, 1, 2); engine(s, at, a, 98); hold(s, at, a, 86); runs(s, at, a, 74 + 8 * q); s.sing("horns", at * 4, one, 112, -12); s.sing("trumpets", at * 4, one, 98 + 8 * q); s.sing("trombones", at * 4, one, 98, -24)
    swell(s, 44); s.hit("don", 176, 1.1); stabs(s, 44, ["Am"], 110); hold(s, 44, ["Am"], 80); s.end = 46
    return s


# ---- 變成聲音 ----

def midi(s, who):
    """一種樂器一個檔。人不會剛好踩在拍子上，所以每個音差個幾毫秒。"""
    bank, prog, pan, _, _ = BAND[who]
    tick = lambda beat: max(0, int(round(beat * 480)))
    ev = []
    for at, d, n, v in s.notes[who]:
        j = s.dice.normal(0, .004) * s.bpm / 60 + .02
        ev += [(tick(at + j), 1, bytes([0x90, n, v])), (tick(at + j + d), 0, bytes([0x80, n, 0]))]
    ev.sort(key=lambda e: (e[0], e[1]))
    def var(n):
        out = [n & 127]
        while n > 127: n >>= 7; out.append(n & 127 | 128)
        return bytes(reversed(out))
    body, last = b"\x00\xff\x51\x03" + int(6e7 / s.bpm).to_bytes(3, "big") + bytes([0, 0xB0, 0, bank, 0, 0xC0, prog, 0, 0xB0, 10, pan, 0, 0xB0, 7, 110]), 0
    for t, _, e in ev: body += var(t - last) + e; last = t
    body += var(960) + b"\xff\x2f\x00"
    return b"MThd" + struct.pack(">IHHH", 6, 0, 1, 480) + b"MTrk" + struct.pack(">I", len(body)) + body


def perform(s, who, where):
    (where / f"{who}.mid").write_bytes(midi(s, who))
    subprocess.run(["fluidsynth", "-ni", "-q", "-R", "0", "-C", "0", "-g", "0.5", "-r", str(RATE), "-o", "synth.dynamic-sample-loading=1", "-o", "synth.polyphony=512", "-T", "raw", "-O", "float", "-F", str(where / f"{who}.raw"), str(FONT), str(where / f"{who}.mid")], check=True, capture_output=True)
    return np.fromfile(where / f"{who}.raw", dtype=np.float32).reshape(-1, 2).astype(np.float64)


# Taiko_2 裡前後都空著的單獨一下：(第幾秒, 是鼓面還是鼓邊)
SKIN = (129.51, 134.06, 84.61, 90.40, 136.75)
RIM = (131.58, 135.30, 91.02, 87.71, 134.68)


def kit():
    """從真的太鼓錄音剪出單獨一下。大鼓是同樣的鼓放慢（鼓越大音越低），底下再墊一點低頻的晃動。"""
    x = raw.load("music/Taiko_2.ogg")
    def cut(at):
        y = x[int((at - .03) * RATE):int((at + .56) * RATE)].copy()
        a = int(np.argmax(np.abs(y) > .25 * np.abs(y).max())); y = y[max(0, a - 60):]
        y[-4000:] *= np.linspace(1, 0, 4000)
        return y / np.abs(y).max()
    skin, rim = [cut(a) for a in SKIN], [cut(a) for a in RIM]
    t = np.arange(int(1.1 * RATE)) / RATE
    def don(y, k):
        z = raw.pitch(y, k); body = np.sin(2 * np.pi * (52 * t + 9 * (1 - np.exp(-t * 16)))) * np.exp(-t * 4.6) * np.minimum(1, t * 500)
        out = body * .75; out[:min(len(z), len(out))] += z[:len(out)] * .9
        return out / np.abs(out).max()
    return {"don": [don(y, k) for y, k in zip(skin * 2, (.52, .56, .5, .6, .54, .48, .58, .53, .55, .5))], "mid": [raw.pitch(y, k) for y, k in zip(skin * 2, (.8, .86, .78, .92, .84, .9, .82, .88, .76, .94))], "ka": rim}


def drumming(s, n):
    """一個人打不出氣勢：每一下由好幾個人一起打，前後差幾毫秒、左右散開。"""
    k, out = kit(), np.zeros((n, 2))
    crowd = {"don": (4, .010, .55), "mid": (3, .007, .8), "ka": (3, .008, .9)}
    for kind, at, force in s.hits:
        if kind == "crash": continue
        men, loose, wide = crowd[kind]
        for m in range(men):
            y = k[kind][int(s.dice.integers(len(k[kind])))]
            a = int((at * 60 / s.bpm + .02 + abs(s.dice.normal(0, loose))) * RATE); y = y[:n - a]
            p = np.pi / 4 * (1 + wide * s.dice.uniform(-1, 1)); g = force ** 1.4 * s.dice.uniform(.8, 1.1) / men ** .6 * {"don": 1, "mid": .62, "ka": .4}[kind]
            out[a:a + len(y), 0] += y * g * np.cos(p); out[a:a + len(y), 1] += y * g * np.sin(p)
    return out


def cymbals(s, where, n):
    """段落開頭的大鑼和鈸，還有之前兩拍漸強的滾奏。"""
    s.notes["cym"] = []; out = np.zeros((n, 2))
    ev = [(at, f) for kind, at, f in s.hits if kind == "crash"]
    body, last = bytes([0, 0xC9, 48, 0, 0xB9, 7, 110]), 0
    notes = sorted([(at, 57, int(104 * f)) for at, f in ev] + [(at, 49, int(92 * f)) for at, f in ev])
    def var(v):
        o = [v & 127]
        while v > 127: v >>= 7; o.append(v & 127 | 128)
        return bytes(reversed(o))
    for at, key, v in notes: t = int(at * 480) + 10; body += var(t - last) + bytes([0x99, key, v]); last = t
    body = b"\x00\xff\x51\x03" + int(6e7 / s.bpm).to_bytes(3, "big") + body + var(2400) + b"\xff\x2f\x00"
    (where / "cym.mid").write_bytes(b"MThd" + struct.pack(">IHHH", 6, 0, 1, 480) + b"MTrk" + struct.pack(">I", len(body)) + body)
    subprocess.run(["fluidsynth", "-ni", "-q", "-R", "0", "-C", "0", "-g", "0.5", "-r", str(RATE), "-o", "synth.dynamic-sample-loading=1", "-T", "raw", "-O", "float", "-F", str(where / "cym.raw"), str(FONT), str(where / "cym.mid")], check=True, capture_output=True)
    y = np.fromfile(where / "cym.raw", dtype=np.float32).reshape(-1, 2)[:n]; out[:len(y)] = y
    return out


def hall(x, seconds, dice, low=180, high=5200):
    """大廳的殘響：衰減的雜訊，低頻去掉免得糊。"""
    m = int(seconds * RATE); t = np.arange(m) / RATE; n = len(x) + m; size = 1 << int(np.ceil(np.log2(n))); f = np.fft.rfftfreq(size, 1 / RATE)
    shape = 1 / np.sqrt(1 + (low / np.maximum(f, 1)) ** 4) / np.sqrt(1 + (f / high) ** 4); out = np.zeros_like(x)
    for c in range(2):
        ir = dice.standard_normal(m) * np.exp(-6.9 * t / seconds); ir[:int(.018 * RATE)] = 0; ir /= np.sqrt((ir ** 2).sum())
        out[:, c] = np.fft.irfft(np.fft.rfft(x[:, c], size) * np.fft.rfft(ir, size) * shape, size)[:len(x)]
    return out


def loud(x): return np.sqrt(np.mean(x[np.abs(x).max(1) > 1e-4] ** 2)) if np.abs(x).max() > 1e-4 else 1


def finish(s, name):
    n = int((s.end * 4 * 60 / s.bpm + 2) * RATE); dry, wet = np.zeros((n, 2)), np.zeros((n, 2)); tell = []
    with tempfile.TemporaryDirectory() as tmp:
        tmp = Path(tmp)
        for who, (_, _, _, db, far) in BAND.items():
            if not s.notes[who]: continue
            x = perform(s, who, tmp)[:n]; x = x * (.1 * 10 ** (db / 20) / loud(x)); dry[:len(x)] += x; wet[:len(x)] += x * far; tell.append(f"{who} {db}")
        d = drumming(s, n); d *= .1 * 10 ** (4.5 / 20) / loud(d); dry += d; wet += d * .16
        c = cymbals(s, tmp, n); c *= .1 * 10 ** (-7 / 20) / loud(c); dry += c; wet += c * .2
    x = dry + hall(wet, 1.9, s.dice) * 1.3
    x /= np.abs(x).max(); x = np.tanh(x * 2.6)      # 大家一起響的時候稍微擠一下，聽起來才有力
    fade = int(1.8 * RATE); x[-fade:] *= np.linspace(1, 0, fade)[:, None] ** 2
    said = subprocess.run(["ffmpeg", "-hide_banner", "-f", "f32le", "-ar", str(RATE), "-ac", "2", "-i", "-", "-af", "ebur128", "-f", "null", "-"], input=x.astype(np.float32).tobytes(), capture_output=True, check=True).stderr.decode()
    gain = -15 - float(said.rsplit("I:", 1)[1].split()[0])
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "f32le", "-ar", str(RATE), "-ac", "2", "-i", "-", "-af", f"volume={gain:.2f}dB,alimiter=limit=.89:level=false", "-map_metadata", "-1", "-c:a", "libvorbis", "-q:a", "4", str(OUT / f"{name}.ogg")], input=x.astype(np.float32).tobytes(), check=True)
    print(f"{name:14} {len(x) / RATE:.0f} 秒，{s.bpm} 拍，{gain:+.1f} dB")


SONGS = {"music_march": march, "music_gallop": gallop, "music_storm": storm, "music_stand": stand}

if __name__ == "__main__":
    for name in sys.argv[1:] or SONGS: finish(SONGS[name](), name)
