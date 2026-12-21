"""Build a before/after gallery and review contact sheets from NightOwl autotest captures.

usage: python Tools/visual_gallery.py <after_dir> <out_dir> [--before <dir>] [--label <text>]
  after_dir : autotest output folder with NNN_<shot>.png captures
  out_dir   : gallery folder (index.html + jpg pairs + contact_*.jpg sheets)
Shots are matched by name without the NNN_ prefix; the last capture of a name wins.
"""
import argparse
import html
import os
import re
from PIL import Image

KEY_SHOTS = [
    ("title", "타이틀"),
    ("ui_class_select", "요원 선택"),
    ("beauty_overview", "도시 전경"),
    ("beauty_market_street", "시장 거리"),
    ("beauty_plaza", "중앙 광장"),
    ("beauty_arcade", "아케이드"),
    ("beauty_gate_east", "동쪽 게이트"),
    ("beauty_hq_deck", "HQ 데크"),
    ("beauty_z_megacity", "메가시티"),
    ("beauty_enemy_lineup", "감염체"),
    ("beauty_horde_lineup", "군단"),
    ("ready_start", "출격 직후 HUD"),
    ("Wave_w1", "1웨이브 전투"),
    ("ui_chest_reveal", "보급 상자"),
    ("ui_stats_panel", "빌드 현황"),
    ("ui_lab", "연구소"),
    ("ui_coop", "협동"),
    ("ui_shop", "상점"),
    ("ui_pause", "일시정지"),
    ("ui_settings", "설정"),
    ("hands", "1인칭 무기"),
    ("turret_closeup", "터렛"),
    ("result", "결과 화면"),
]

NAME = re.compile(r"^\d{3}_(.+)\.png$")


def index_shots(folder):
    shots = {}
    if not folder or not os.path.isdir(folder):
        return shots
    for f in sorted(os.listdir(folder)):
        m = NAME.match(f)
        if m:
            shots[m.group(1)] = os.path.join(folder, f)
    return shots


def save_jpg(src, dst, width):
    im = Image.open(src).convert("RGB")
    h = round(im.height * width / im.width)
    im.resize((width, h), Image.LANCZOS).save(dst, quality=88)


def build_clips(after_dir, out_dir, size=(640, 360)):
    """Turn <after_dir>/clips/<label>/f_NNN.jpg frame bursts into clip_<label>.gif (real-time speed from clip.txt)."""
    root = os.path.join(after_dir, "clips")
    clips = []
    if not os.path.isdir(root):
        return clips
    for label in sorted(os.listdir(root)):
        folder = os.path.join(root, label)
        frames = sorted(f for f in os.listdir(folder) if f.startswith("f_") and f.endswith(".jpg"))
        if not frames:
            continue
        with open(os.path.join(folder, "clip.txt"), encoding="utf-8") as fh:
            seconds = float(fh.read().strip())
        images = [Image.open(os.path.join(folder, f)).convert("RGB").resize(size, Image.LANCZOS)
                  .quantize(colors=128, method=Image.Quantize.MEDIANCUT) for f in frames]
        name = f"clip_{label}.gif"
        images[0].save(os.path.join(out_dir, name), save_all=True, append_images=images[1:],
                       duration=round(seconds * 1000 / len(frames)), loop=0, optimize=True)
        clips.append((label, name))
    return clips


def contact_sheets(shots, names, out_dir, cols=3, tile=(640, 360), per_sheet=12):
    paths = [shots[n] for n in names if n in shots]
    sheets = []
    for s in range(0, len(paths), per_sheet):
        chunk = paths[s:s + per_sheet]
        rows = (len(chunk) + cols - 1) // cols
        sheet = Image.new("RGB", (cols * tile[0], rows * tile[1]), (8, 8, 12))
        for i, p in enumerate(chunk):
            im = Image.open(p).convert("RGB").resize(tile, Image.LANCZOS)
            sheet.paste(im, ((i % cols) * tile[0], (i // cols) * tile[1]))
        dst = os.path.join(out_dir, f"contact_{len(sheets) + 1}.jpg")
        sheet.save(dst, quality=85)
        sheets.append(dst)
    return sheets


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("after")
    ap.add_argument("out")
    ap.add_argument("--before", default=None)
    ap.add_argument("--label", default="현재")
    a = ap.parse_args()
    os.makedirs(a.out, exist_ok=True)
    after, before = index_shots(a.after), index_shots(a.before)
    rows = []
    for key, title in KEY_SHOTS:
        if key not in after:
            continue
        aj = f"{key}_after.jpg"
        save_jpg(after[key], os.path.join(a.out, aj), 960)
        bj = None
        if key in before:
            bj = f"{key}_before.jpg"
            save_jpg(before[key], os.path.join(a.out, bj), 960)
        rows.append((title, key, bj, aj))
    sheets = contact_sheets(after, [k for k, _ in KEY_SHOTS], a.out)
    clips = build_clips(a.after, a.out)
    cards = []
    if clips:
        figs = "".join(f'<figure><img src="{n}" alt="{html.escape(l)} 움직임"><figcaption>{html.escape(l)}</figcaption></figure>' for l, n in clips)
        cards.append(f'<section><h2>움직임 클립 <small>자동 플레이 실제 속도</small></h2><div class="pair">{figs}</div></section>')
    for title, key, bj, aj in rows:
        left = f'<figure><img src="{bj}" alt="{html.escape(title)} 이전"><figcaption>이전</figcaption></figure>' if bj else '<figure class="empty"><figcaption>이전 캡처 없음</figcaption></figure>'
        cards.append(
            f'<section><h2>{html.escape(title)} <small>{html.escape(key)}</small></h2><div class="pair">{left}'
            f'<figure><img src="{aj}" alt="{html.escape(title)} {html.escape(a.label)}"><figcaption>{html.escape(a.label)}</figcaption></figure></div></section>')
    page = f"""<!doctype html><html lang="ko"><head><meta charset="utf-8"><title>NightOwl 화면 비교</title>
<style>
body{{margin:0;background:#07060d;color:#e8e6df;font:15px/1.5 "Segoe UI","Malgun Gothic",sans-serif}}
header{{padding:20px 28px;border-bottom:3px solid #1fbcbc;background:#0b0916}}
h1{{margin:0;font-size:22px;letter-spacing:.04em}} header p{{margin:4px 0 0;color:#a2a6b8}}
main{{padding:12px 28px 40px}} section{{margin:22px 0}}
h2{{font-size:17px;margin:0 0 8px;color:#ffdd7a}} h2 small{{color:#7c8095;font-weight:400;font-size:12px;margin-left:6px}}
.pair{{display:grid;grid-template-columns:1fr 1fr;gap:12px}}
figure{{margin:0;background:#141127;border:2px solid #28264f}} figure img{{display:block;width:100%;height:auto;image-rendering:pixelated}}
figcaption{{padding:4px 10px;font-size:13px;color:#a2a6b8}} figure.empty{{display:flex;align-items:center;justify-content:center;min-height:120px}}
</style></head><body><header><h1>NightOwl 화면 비교</h1><p>왼쪽: 이전 빌드 · 오른쪽: {html.escape(a.label)} — 실제 게임 자동 플레이 캡처</p></header>
<main>{''.join(cards)}</main></body></html>"""
    with open(os.path.join(a.out, "index.html"), "w", encoding="utf-8") as f:
        f.write(page)
    print(f"gallery: {os.path.join(a.out, 'index.html')}  pairs={len(rows)}  sheets={len(sheets)}  clips={len(clips)}")
    for s in sheets:
        print("sheet:", s)
    for _, n in clips:
        print("clip:", os.path.join(a.out, n))


if __name__ == "__main__":
    main()
