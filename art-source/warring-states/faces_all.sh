#!/bin/bash
# 平行生成指定的臉並出並排預覽: ./faces_all.sh "a,b c,d e,f g,h"
cd "$(dirname "$0")"; export OMP_NUM_THREADS=1 OPENBLAS_NUM_THREADS=1
for g in ${1:-a,b c,d e,f g,h}; do FACES=$g .venv/bin/python build_organic.py head hair > renders/org_$g.log 2>&1 & done; wait
grep -h "Error" -B4 renders/org_*.log
for y in 0 35 70; do OMP_NUM_THREADS=2 .venv/bin/python preview_faces.py renders/faces_$y.png abcdefgh $y > /dev/null 2>&1 & done; wait
.venv/bin/python -c "
from PIL import Image
a=[Image.open(f'renders/faces_{y}.png').convert('RGB') for y in (0,35,70)]
s=Image.new('RGB',(a[0].width,1020))
for i,x in enumerate(a): s.paste(x,(0,340*i))
s.save('renders/faces.png')"
