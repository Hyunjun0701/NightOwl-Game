# Lays the frames of a motion capture run (NightOwl.exe -autotest-motion, see NOAutoTestMotion.cs) out as sheets:
# two moves a sheet, each eight frames left to right with the side view over the front-quarter view, and the move's
# speed and foot slide beside its name. A gait shows eight frames in a row (20 a second: most of a stride); a
# one-off move shows eight spread over its whole length.
#
#   python Tools/motion_sheet.py <shots>/motion [out dir]
import os, sys
from PIL import Image, ImageDraw, ImageFont

src = sys.argv[1]
out = sys.argv[2] if len(sys.argv) > 2 else os.path.join(src, 'sheets')
os.makedirs(out, exist_ok=True)
moves = [l.rstrip('\n').split('\t') for l in open(os.path.join(src, 'motion.txt'), encoding='utf-8') if not l.startswith('#')]
font = ImageFont.truetype('arial.ttf', 22)
GAITS = ('idle', 'walk', 'run', 'sprint', 'fire', 'cut', 'look')
# each view fills half of a 1280 x 720 frame with the body at its centre: keep the middle of it
CW, CH, COLS, ROWS, HEAD = 240, 480, 8, 2, 34
for page in range(0, len(moves), ROWS):
    part = moves[page:page + ROWS]
    sheet = Image.new('RGB', (COLS * CW, len(part) * (2 * CH + HEAD)), (10, 10, 16))
    d = ImageDraw.Draw(sheet)
    for row, (name, *facts) in enumerate(part):
        frames = sorted(f for f in os.listdir(os.path.join(src, name)) if f.endswith('.jpg'))
        picks = frames[4:4 + COLS] if name.startswith(GAITS) else [frames[round(i * (len(frames) - 1) / (COLS - 1))] for i in range(COLS)]
        y = row * (2 * CH + HEAD)
        d.text((8, y + 4), f"{name}   {'   '.join(facts)}   frames {picks[0][2:4]}-{picks[-1][2:4]} of {len(frames)}", fill=(255, 230, 60), font=font)
        for col, f in enumerate(picks):
            im = Image.open(os.path.join(src, name, f))
            for view in range(2):
                cx = 320 + 640 * view
                sheet.paste(im.crop((cx - CW // 2, 360 - CH // 2, cx + CW // 2, 360 + CH // 2)), (col * CW, y + HEAD + view * CH))
    path = os.path.join(out, f'sheet_{page // ROWS + 1:02d}.jpg')
    sheet.save(path, quality=88)
    print(path, sheet.size, [m[0] for m in part])
