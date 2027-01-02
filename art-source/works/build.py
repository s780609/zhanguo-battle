"""重畫大地圖的建設圖：搭景、算圖、上色。

    dotnet run -c Release --project tools/cards -- --props art-source/works/props
    python3 art-source/works/build.py [名字…]
    dotnet run -c Release --project tools/cards -- --works

要裝 bpy、numpy、scipy、Pillow、OpenImageIO（bpy 附的那份就行）。圖存在 art-source/works/png：名字.png 是設色，名字-line.png 是白描。
環境變數 JOBS 是同時算幾張，SAMPLES 是每點取樣幾次，OUT 是存到哪裡。
"""
import os
import subprocess
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.environ.get('OUT', os.path.join(HERE, 'png'))
SIZE = (256, 192)                                            # 成品；算的時候大三倍


def one(name):
    import numpy as np
    from PIL import Image

    import ink
    import scenes
    from stage import Stage
    seed = sum(map(ord, name)) % 89 + 3
    s = Stage(seed, name)
    os.makedirs(OUT, exist_ok=True)
    raw = os.path.join(OUT, name + '.exr')
    scenes.SCENES[name](s, int(name[-1]))
    if not (os.environ.get('KEEP') and os.path.exists(raw)):
        s.shoot(raw, (SIZE[0] * 3, SIZE[1] * 3), int(os.environ.get('SAMPLES', 40)))
    for part, px in zip(('', '-line'), ink.picture(raw, seed, smoke=s.plumes(), **s.mood)):
        Image.fromarray((px * 255 + .5).astype(np.uint8)).resize(SIZE, Image.LANCZOS).save(os.path.join(OUT, name + part + '.png'))
        if os.environ.get('BIG'):
            Image.fromarray((px * 255 + .5).astype(np.uint8)).save(os.path.join(OUT, name + part + '-big.png'))
    if not os.environ.get('KEEP'):
        os.remove(raw)


if __name__ == '__main__':
    if sys.argv[1:2] == ['-']:
        one(sys.argv[2])
        sys.exit()
    import scenes
    names, jobs, run = sys.argv[1:] or list(scenes.SCENES), int(os.environ.get('JOBS', 2)), {}
    env = {**os.environ, 'CORES': str(max(1, (os.cpu_count() or 2) // jobs))}
    while names or run:
        while names and len(run) < jobs:
            n = names.pop(0)
            run[n] = subprocess.Popen([sys.executable, __file__, '-', n], env=env, stdout=subprocess.DEVNULL, stderr=subprocess.PIPE), time.time()
        for n, (p, t) in list(run.items()):
            if p.poll() is not None:
                err = p.stderr.read().decode()
                print(f'{n} {time.time() - t:.0f} 秒' + ('' if p.returncode == 0 else '　失敗\n' + err[-1500:]), flush=True)
                del run[n]
        time.sleep(.2)
