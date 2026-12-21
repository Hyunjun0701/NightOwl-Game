# Lays the frames of a hit-feel run (NightOwl.exe -autotest-fx, see NOAutoTestFx.cs) out as sheets, one scene a sheet:
# its frames left to right and top to bottom in the order they were filmed, with what was measured beside the name.
# A close scene shows the middle of the view, a wide one all of it. With --before <fx dir of an earlier run> the same
# scene from that run goes above it.
#
#   python Tools/fx_sheet.py <shots>/fx [out dir] [--before <shots>/fx]
import os, sys
from PIL import Image, ImageDraw, ImageFont

args = sys.argv[1:]
before = None
if '--before' in args:
    i = args.index('--before')
    before = args[i + 1]
    del args[i:i + 2]
src = args[0]
out = args[1] if len(args) > 1 else os.path.join(src, 'sheets')
os.makedirs(out, exist_ok=True)
font = ImageFont.truetype(r'C:\Windows\Fonts\malgunbd.ttf', 20)
CW, CH, COLS, ROWS, HEAD = 240, 135, 8, 3, 30


def scenes(d):
    rows = [l.rstrip('\n').split('\t') for l in open(os.path.join(d, 'fx.txt'), encoding='utf-8') if not l.startswith('#')]
    return {r[0]: r[1:] for r in rows}


def strip(d, name, facts):
    frames = sorted(f for f in os.listdir(os.path.join(d, name)) if f.endswith('.jpg'))
    n = COLS * ROWS
    # a close scene is filmed every frame: the first 24 are the hit itself; a wide one is spread over its length
    picks = frames[:n] if facts[0] == 'tight' else [frames[round(i * (len(frames) - 1) / (n - 1))] for i in range(n)] if len(frames) > n else frames
    img = Image.new('RGB', (COLS * CW, ROWS * CH), (10, 10, 16))
    for i, f in enumerate(picks):
        im = Image.open(os.path.join(d, name, f))
        if facts[0] == 'tight':
            im = im.crop((im.width // 4, im.height // 4, im.width * 3 // 4, im.height * 3 // 4))
        img.paste(im.resize((CW, CH), Image.LANCZOS), ((i % COLS) * CW, (i // COLS) * CH))
    return img


now = scenes(src)
old = scenes(before) if before else {}
for name, facts in now.items():
    parts = ([('전', before, old[name])] if name in old else []) + [('후' if before else '', src, facts)]
    sheet = Image.new('RGB', (COLS * CW, len(parts) * (ROWS * CH + HEAD)), (10, 10, 16))
    d = ImageDraw.Draw(sheet)
    for row, (tag, folder, f) in enumerate(parts):
        y = row * (ROWS * CH + HEAD)
        d.text((8, y + 3), f"{tag}  {name}   {'   '.join(f[3:])}", fill=(255, 110, 110) if tag == '전' else (110, 235, 190), font=font)
        sheet.paste(strip(folder, name, f), (0, y + HEAD))
    path = os.path.join(out, f'fx_{name}.jpg')
    sheet.save(path, quality=90)
    print(path, sheet.size, ' | '.join(' '.join(f[3:]) for _, _, f in parts))
