"""Cut the gameplay video from -autotest-trailer footage (Assets/Scripts/NightOwl/NOAutoTestTrailer.cs).

  record: Tools/visual_pass.ps1 -Tag tr_rifle -Seconds 1800 -Flags -view,3,-pixel,4,-quality,3,-autotest-trailer,-autotest-class,Rifleman
          the other operatives add -autotest-trailer-fight (fight only)
  look:   python Tools/make_trailer.py --sheet tr_rifle    one frame a second with its time, to pick scenes from
  cut:    python Tools/make_trailer.py                     -> docs/trailer/out/NightOwl_gameplay.mp4

Needs ffmpeg on PATH. Scene lengths are written in beats of the music, so every cut falls on a beat.
"""
import argparse
import os
import subprocess
import sys

from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, 'docs', 'trailer', 'out')
FONTS = os.path.join(ROOT, 'Assets', 'ThirdParty', 'Fonts')
PIXEL = os.path.join(FONTS, 'Galmuri', 'Galmuri11-Bold.ttf')
SANS = os.path.join(FONTS, 'NotoSansKR', 'NotoSansKR-Medium.ttf')
# CC0: "system_overload_154bpm" by tricksntraps (Assets/ThirdParty/CREDITS.md). Twelve quiet seconds, then the drop.
MUSIC = os.path.join(ROOT, 'Assets', 'ThirdParty', 'Music', 'Combat_SystemOverload_154bpm.ogg')
BEAT = 60 / 154
FPS = 60
W, H = 1920, 1080
INK, TEXT, DIM, YELLOW, CYAN, PINK = (6, 5, 15), (240, 238, 230), (169, 171, 207), (252, 238, 10), (5, 217, 232), (255, 42, 109)

# (footage tag, mark, seconds after the mark, beats, volume of the game's own sound)
EDIT = [
    # the quiet intro: title and operative select, with the street ambience turned down or it buries the track's opening
    ('tr58_rifle', 'title', 0.3, 17, 0.35),
    ('tr58_rifle', 'select', 0.25, 12, 0.35),
    # the last 1.17 s (3 beats) of the 2.2 s fly-in, after the title has faded: the camera lands in the plaza exactly
    # as the bass comes in (bar 8), and the shot runs on into the walk round it
    ('tr58_rifle', 'intro', 1.03, 19, 0.8),
    # bar 12, the track at full tilt: the first wave
    ('tr58_rifle', 'wave', 0.8, 8, 0.8),
    ('tr58_rifle', 'wave', 4.8, 16, 0.8),
    ('tr58_rifle', 'wave', 20.8, 16, 0.8),
    ('tr58_rifle', 'wave', 26.6, 20, 0.8),
    # bar 27, a one-bar break in the track: the level-up cards
    ('tr58_rifle', 'levelup', 0.9, 4, 0.8),
    # the other operatives, then first person
    ('tr58_sam', 'wave', 34.4, 16, 0.8),
    ('tr58_gun', 'wave', 8.3, 12, 0.8),
    ('tr58_rifle', 'wave', 34.4, 16, 0.8),
    ('tr58_rifle', 'first', 0.1, 16, 0.8),   # ends as the wave is cleared
]
# bar 43 is the next break: the title lands on it, and the track comes back under it and fades
CARD_BEATS = 14
CARD_BACK = ('tr58_rifle', 'intro', 1.5)   # the frame behind the end card: the fly-in, before the HUD is up
MUSIC_VOLUME = 0.6


def footage(tag):
    return os.path.join(ROOT, 'TestResults', 'visual', tag, 'shots', 'trailer')


def pairs(path, sep):
    with open(path, encoding='utf-8') as f:
        return [line.rstrip('\n').split(sep) for line in f if line.strip()]


def marks(tag):
    found = {}
    for label, frame in pairs(os.path.join(footage(tag), 'marks.txt'), '\t'):
        found.setdefault(label, int(frame))   # the first of a repeated mark
    return found


def info(tag):
    return {k: int(v) for k, v in pairs(os.path.join(footage(tag), 'info.txt'), '=')}


def grab(tag, frame):
    """One frame of the footage as an image."""
    raw = subprocess.run(['ffmpeg', '-loglevel', 'error', '-ss', f'{(frame - 0.5) / FPS:.4f}', '-i', os.path.join(footage(tag), 'video.mp4'),
                          '-frames:v', '1', '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-'], check=True, capture_output=True).stdout
    return Image.frombytes('RGB', (W, H), raw)


def spaced(draw, cx, y, text, font, gap, fill):
    """Centred text with letter spacing; returns its left edge and width."""
    widths = [font.getlength(c) for c in text]
    total = sum(widths) + gap * (len(text) - 1)
    x = cx - total / 2
    for c, w in zip(text, widths):
        draw.text((x, y), c, font=font, fill=fill)
        x += w + gap
    return cx - total / 2, total


def end_card(path):
    """The poster's title block (docs/panel_a0/panel.html) over a darkened frame of the game."""
    tag, mark, after = CARD_BACK
    back = grab(tag, marks(tag)[mark] + round(after * FPS)).filter(ImageFilter.GaussianBlur(4))
    card = Image.blend(Image.new('RGB', (W, H), INK), back, 0.34).convert('RGBA')
    title = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(title)
    logo = ImageFont.truetype(PIXEL, 250)
    top = 372
    for dx, dy, colour in ((14, 14, INK), (-8, 0, CYAN), (8, 0, PINK), (0, 0, YELLOW)):
        left, width = spaced(d, W / 2 + dx, top + dy, 'NIGHT OWL', logo, 18, colour)
    # the broken lines through the letters: cut out, so the city shows through instead of a bar across the gaps
    d.rectangle((left - 24, top + 108, left + width + 24, top + 115), fill=(0, 0, 0, 0))
    d.rectangle((left + width * 0.38, top + 176, left + width + 24, top + 180), fill=(0, 0, 0, 0))
    card = Image.alpha_composite(card, title).convert('RGB')
    d = ImageDraw.Draw(card)
    kr = ImageFont.truetype(PIXEL, 36)
    box = d.textbbox((0, 0), '나이트 오울', font=kr)
    bw = box[2] - box[0] + 9 * 4 + 44
    d.rectangle((W / 2 - bw / 2, 262, W / 2 + bw / 2, 262 + 62), fill=PINK)
    spaced(d, W / 2, 262 + 31 - (box[1] + box[3]) / 2, '나이트 오울', kr, 9, INK)
    spaced(d, W / 2, 692, '밤이 끝날 때까지, 방어선을 사수하라', ImageFont.truetype(PIXEL, 40), 14, TEXT)
    d.line((W / 2 - 520, 826, W / 2 + 520, 826), fill=(84, 83, 88), width=2)
    bill = ImageFont.truetype(SANS, 26)
    parts = ['3인칭 생존 액션', '/', 'PC', '/', '1~4인 협동']
    widths = [sum(bill.getlength(c) + 10 for c in p) for p in parts]
    x = W / 2 - (sum(widths) + 30 * (len(parts) - 1)) / 2
    for p, w in zip(parts, widths):
        spaced(d, x + w / 2, 856, p, bill, 10, PINK if p == '/' else DIM)
        x += w + 30
    card.save(path)


def sheet(tag):
    """Contact sheet: one frame a second, the second in the corner, a coloured bar where a mark falls."""
    import cv2
    cap = cv2.VideoCapture(os.path.join(footage(tag), 'video.mp4'))
    seconds = int(cap.get(cv2.CAP_PROP_FRAME_COUNT)) // FPS
    at = {frame // FPS: label for label, frame in marks(tag).items()}
    cols, tw, th = 10, 384, 216
    font = ImageFont.truetype(SANS, 22)
    pages = []
    for first in range(0, seconds, 60):
        rows = (min(60, seconds - first) + cols - 1) // cols
        page = Image.new('RGB', (cols * tw, rows * th), INK)
        d = ImageDraw.Draw(page)
        for s in range(first, min(first + 60, seconds)):
            cap.set(cv2.CAP_PROP_POS_FRAMES, s * FPS)
            ok, frame = cap.read()
            if not ok:
                break
            x, y = (s - first) % cols * tw, (s - first) // cols * th
            page.paste(Image.fromarray(cv2.cvtColor(cv2.resize(frame, (tw, th), interpolation=cv2.INTER_AREA), cv2.COLOR_BGR2RGB)), (x, y))
            label = f'{s}' + (f' {at[s]}' if s in at else '')
            d.rectangle((x, y, x + 14 + font.getlength(label), y + 30), fill=PINK if s in at else INK)
            d.text((x + 6, y), label, font=font, fill=TEXT)
        name = os.path.join(OUT, f'sheet_{tag}_{first // 60}.jpg')
        page.save(name, quality=85)
        pages.append(name)
    print('\n'.join(pages))
    print({label: round(frame / FPS, 2) for label, frame in marks(tag).items()})


def cut(out):
    card = os.path.join(OUT, 'end_card.png')
    end_card(card)
    inputs, graph, frame, beats = [], [], 0, 0
    for i, (tag, mark, after, n, sfx) in enumerate(EDIT):
        meta = info(tag)
        start = marks(tag)[mark] + round(after * FPS)
        beats += n
        count = round(beats * BEAT * FPS) - frame   # from the running total: the cuts cannot drift off the beat
        frame += count
        length = f'{count / FPS + 0.5:.4f}'
        inputs += ['-ss', f'{(start - 0.5) / FPS:.4f}', '-t', length, '-i', os.path.join(footage(tag), 'video.mp4'),
                   '-ss', f'{start / FPS:.6f}', '-t', length, '-f', 'f32le', '-ar', str(meta['rate']), '-ac', str(meta['channels']), '-i', os.path.join(footage(tag), 'audio.f32')]
        graph.append(f'[{2 * i}:v]trim=end_frame={count},setpts=PTS-STARTPTS,fps={FPS},format=yuv420p,setsar=1[v{i}]')
        graph.append(f'[{2 * i + 1}:a]aresample=48000,aformat=sample_fmts=fltp:channel_layouts=stereo,atrim=end_sample={count * 48000 // FPS},asetpts=PTS-STARTPTS,volume={sfx}[a{i}]')
        print(f'{frame / FPS - count / FPS:6.2f}s  {count / FPS:5.2f}s  {tag} {mark}+{after}')
    n = len(EDIT)
    card_frames = round((beats + CARD_BEATS) * BEAT * FPS) - frame
    total = (frame + card_frames) / FPS
    inputs += ['-loop', '1', '-framerate', str(FPS), '-t', f'{card_frames / FPS + 0.5:.4f}', '-i', card, '-t', f'{total + 1:.3f}', '-i', MUSIC]
    graph.append(f'[{2 * n}:v]trim=end_frame={card_frames},setpts=PTS-STARTPTS,fade=t=in:st=0:d=0.3,fps={FPS},format=yuv420p,setsar=1[v{n}]')
    graph.append(f'anullsrc=r=48000:cl=stereo,aformat=sample_fmts=fltp,atrim=end_sample={card_frames * 48000 // FPS}[a{n}]')
    graph.append(''.join(f'[v{i}][a{i}]' for i in range(n + 1)) + f'concat=n={n + 1}:v=1:a=1[cv][ca]')
    graph.append(f'[cv]fade=t=in:st=0:d=0.5,fade=t=out:st={total - 0.8:.3f}:d=0.8[v]')
    graph.append(f'[{2 * n + 1}:a]aresample=48000,volume={MUSIC_VOLUME},afade=t=out:st={total - 2.6:.3f}:d=2.6[m]')
    graph.append('[ca][m]amix=inputs=2:normalize=0:duration=first,alimiter=limit=0.95[a]')
    subprocess.run(['ffmpeg', '-y', '-loglevel', 'error', '-stats'] + inputs + ['-filter_complex', ';'.join(graph), '-map', '[v]', '-map', '[a]',
                   # the dithered pixel look is costly to encode: capped, or a minute runs past half a gigabyte
                   '-c:v', 'libx264', '-preset', 'medium', '-crf', '21', '-maxrate', '18M', '-bufsize', '36M', '-pix_fmt', 'yuv420p', '-r', str(FPS), '-c:a', 'aac', '-b:a', '192k', '-movflags', '+faststart', out], check=True)
    print(f'{out}  {total:.1f}s  {os.path.getsize(out) / 1048576:.1f} MB')


if __name__ == '__main__':
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument('--sheet', metavar='TAG', help='contact sheet of one footage run instead of cutting')
    ap.add_argument('--out', default=os.path.join(OUT, 'NightOwl_gameplay.mp4'))
    args = ap.parse_args()
    os.makedirs(OUT, exist_ok=True)
    sheet(args.sheet) if args.sheet else cut(args.out)
    sys.exit(0)
