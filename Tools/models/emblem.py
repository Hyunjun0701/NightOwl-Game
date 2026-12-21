"""NightOwl 게임 그림(AI 그림 대신): 무전 초상화 2장, 올빼미 엠블럼(앱 아이콘), 키 아트(광고판·HQ 화면).
실행: python Tools/models/emblem.py [--keyart <게임 스크린샷.png>]
  - 미나(관제관)·레이븐(지휘관)의 큐브 상반신(chars.py 와 같은 얼굴 짜임)을 그려 48×56 무전 초상화로
    -> Assets/Art/Portraits/comms_mina.png, comms_raven.png (옛 portrait_*.png 는 지우지 않고 남겨 둔다)
  - 큐브 올빼미 머리 -> Assets/Art/Concept/NightOwl_Icon.png (256×256, 앱 아이콘)
  - --keyart: 실제 게임 화면 위에 올빼미 엠블럼과 픽셀 제목을 얹어 -> Assets/Art/Concept/NightOwl_KeyArt_Game.png
모델은 Assets/Art/Models/Busts/ 에 남긴다(게임에서 쓰지 않는다, 그리기용).
"""
import os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont
import kit
from kit import P
import chars as C
from chars import Ch, body, hair_cap, anime_eyes, face_ij, lit, flat, hexc, HX0, HX1, HY0, HY1, HZ0, HZ1, T, FRONT
import bb_io
import bb_raster as BR

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
ART = os.path.join(ROOT, 'Assets', 'Art')
BUSTS = os.path.join(ART, 'Models', 'Busts')


def mina():
    """관제관 미나: 검은 긴 생머리에 자홍 브릿지, 한쪽 귀의 헤드셋과 마이크, 자홍 눈, 깃 높은 검은 재킷에 청록 줄."""
    skin = C.SKIN_A

    def look(part, f, u, q):
        x, y, z = u
        if part == 'head':
            ij = face_ij(q)
            if ij:
                i, j = ij
                e = anime_eyes(i, j, (230, 70, 190), (150, 40, 130))
                if e:
                    return e
                if j == 6 and (3 <= i <= 5 or 9 <= i <= 11):
                    return (40, 28, 40)                          # 눈썹
                if j == 12 and 6 <= i <= 8:
                    return (196, 110, 120)                       # 입
                if j == 11 and i in (3, 11):
                    return P.add(skin, -16)                      # 볼 그늘
                return skin
            return skin
        if part in ('chest', 'belly', 'waist', 'upper_arm', 'fore_arm'):
            if f == FRONT and part == 'chest' and abs(x + 5.0) < 0.9:
                return C.CYAN                                    # 재킷 지퍼 줄
            return (30, 28, 40) if (q['j'] // 3) % 4 else (40, 36, 52)
        if part == 'neck':
            return (24, 22, 32)
        return (30, 28, 40)

    ch = Ch('bust_mina', look)
    body(ch, legs=False, feet=False, hands=False)
    hair = (26, 22, 34)
    hair_cap(ch, hair, front_drop=3, sides_to=13, back_to=15)
    # 자홍 브릿지(앞머리 한 가닥), 어깨까지 내려온 옆머리
    ch.box('Head', 'streak', (HX1 - 4 * T, HY1 - 4 * T, HZ1), (HX1 - 2 * T, HY1, HZ1 + 1.8), flat((236, 70, 190), 2, 6))
    for s in (-1, 1):
        x0, x1 = (HX1, HX1 + 1.6) if s > 0 else (HX0 - 1.6, HX0)
        ch.box('Neck', 'hair_long%d' % s, (x0, 140, HZ0 + 2), (x1, HY0 + 2, HZ1 - 2), flat(hair, 2, 10))
    # 헤드셋: 왼쪽 귀덮개 + 정수리 띠 + 마이크 대
    ch.box('Head', 'muff', (HX0 - 3.2, HY1 - 10 * T, 0), (HX0 - 1.2, HY1 - 5 * T, 8), flat((50, 52, 64), 2, 8))
    ch.box('Head', 'muff_led', (HX0 - 3.6, HY1 - 8.5 * T, 3), (HX0 - 3.2, HY1 - 6.5 * T, 5), flat(C.CYAN, 0, 0), glow=12)
    ch.box('Head', 'band', (HX0 - 2.4, HY1 + 2 * T, 3), (HX1 + 2.4, HY1 + 2 * T + 1.2, 5.4), flat((50, 52, 64), 2, 8))
    ch.box('Head', 'mic', (HX0 - 2.4, HY1 - 13 * T, 8), (HX0 - 1.4, HY1 - 12 * T, 16), flat((50, 52, 64), 2, 6))
    ch.box('Head', 'mic_tip', (HX0 - 2.8, HY1 - 13.4 * T, 15.6), (HX0 - 1.0, HY1 - 11.6 * T, 17.6), flat((236, 70, 190), 0, 0), glow=10)
    ch.box('Chest', 'collar', (-11.5, 148, -6.3), (11.5, 156, 12.4), flat((30, 28, 40), 2, 10))
    return ch


def raven():
    """지휘관 레이븐: 짧게 넘긴 회색 머리, 왼눈 위 흉터, 오른눈은 청록 의안, 굳게 다문 입, 남색 군용 코트와 쇠 견장."""
    skin = C.SKIN_B

    def look(part, f, u, q):
        x, y, z = u
        if part == 'head':
            ij = face_ij(q)
            if ij:
                i, j = ij
                if j == 6 and (2 <= i <= 5 or 9 <= i <= 12):
                    return (60, 58, 62)                          # 굵은 눈썹
                if j == 8 and i in (3, 4):
                    return (30, 26, 28) if i == 4 else (236, 232, 226)
                if j == 8 and i in (10, 11):
                    return (90, 236, 246) if i == 10 else (40, 140, 160)   # 의안
                if j == 9 and i in (9, 10, 11, 12):
                    return (60, 70, 84)                          # 의안 테
                if i == 4 and 4 <= j <= 10 and j != 8:
                    return P.add(skin, -40)                      # 흉터
                if j == 12 and 5 <= i <= 9:
                    return P.add(skin, -46)
                if j in (13, 14):
                    return P.add(skin, -22)                      # 턱 수염 그늘
                return skin
            return skin
        if part in ('chest', 'belly', 'waist', 'upper_arm', 'fore_arm'):
            if f == FRONT and part == 'chest' and 7 < x < 13 and 138 < y < 142:
                return C.AMBER                                   # 계급장
            return C.NAVY if (q['j'] // 2) % 5 else C.NAVY2
        return C.NAVY2

    ch = Ch('bust_raven', look)
    body(ch, legs=False, feet=False, hands=False)
    hair_cap(ch, (128, 128, 136), front_drop=1, sides_to=5, back_to=9, depth=1.2, jag=False)
    pad = lambda q: lit((150, 156, 170) if q['face'] == 'up' else (110, 116, 130), q, 2, 14)
    for s, L in ((-1, 'L'), (1, 'R')):
        x0, x1 = sorted((s * 13.0, s * 27.0))
        ch.box('UpperArm.' + L, 'epaulet', (x0, 148, -1.0), (x1, 152.6, 13.0), pad)
    ch.box('Chest', 'collar', (-12.5, 147, -7.3), (12.5, 158, 13.4), flat(C.NAVY2, 2, 10))
    return ch


def owl():
    """올빼미 엠블럼: 남색 쇠 머리, 밝은 얼굴판, 호박색으로 빛나는 큰 눈 둘, 노란 부리, 비스듬한 귀깃, 자홍 V 눈썹."""
    m = kit.model('bust_owl', density=4, tex=512)
    head = P.plates([(58, 54, 92), (62, 58, 98), (54, 50, 86), (66, 60, 102)], (36, 34, 58), pw=16, ph=12)
    disc = P.plates([(200, 188, 168), (206, 194, 174), (194, 182, 162)], (150, 140, 124), pw=8, ph=6)
    kit.box(m, 'head', (-8, 0, -6), (8, 14, 6), head)
    kit.box(m, 'crown', (-6, 14, -5), (6, 15.5, 5), head)
    kit.box(m, 'chest', (-6.5, -3, -5), (6.5, 0, 5), disc)
    kit.box(m, 'disc', (-7, 2, 6), (7, 11, 7), disc)
    for s in (-1, 1):
        x0 = 0.6 if s > 0 else -6.6
        kit.box(m, 'eye_ring%d' % s, (x0, 3.6, 7), (x0 + 6, 9.6, 7.6), flat((40, 36, 52), 1, 4))
        kit.box(m, 'eye%d' % s, (x0 + 1, 4.6, 7.6), (x0 + 5, 8.6, 8.0), lambda q: (255, 196, 60) if (q['i'] + q['j']) % 7 else (255, 230, 140), glow=15)
        kit.box(m, 'pupil%d' % s, (x0 + 2.2, 5.6, 8.0), (x0 + 3.8, 7.6, 8.2), flat((16, 12, 22), 0, 0))
        # 귀깃: 정수리 바깥 모서리에서 두 단으로 솟는다
        xa, xb = sorted((s * 4.5, s * 8.2))
        kit.box(m, 'tuft%d' % s, (xa, 14, -2.5), (xb, 17.5, 3), head)
        xa, xb = sorted((s * 6.4, s * 8.6))
        kit.box(m, 'tuft_tip%d' % s, (xa, 17.5, -1.5), (xb, 20.5, 2), head)
        kit.box(m, 'brow%d' % s, (s * 3.5 - 3.4, 10, 7), (s * 3.5 + 3.4, 11, 7.8), flat((255, 64, 190), 0, 0), glow=15, rot=(0, 0, s * 18), origin=(s * 3.5, 10.5, 7.4))
    kit.box(m, 'beak', (-1.2, 1.4, 7), (1.2, 4.8, 9), flat((250, 200, 60), 2, 8))
    return m


def render(path, yaw, pitch, center, px_per_unit, size, ss=4, bg=(0, 0, 0)):
    """모델 하나를 ss 배로 그려 size 로 줄인다(모서리가 계단지지 않게)."""
    items, texs, res = BR.load(bb_io.as_bbmodel(path))
    big = (size[0] * ss, size[1] * ss)
    im = BR.render(items, texs, res, yaw, pitch, px_per_unit * ss, big, np.array(center, float), bg=bg, light='bb')
    return im.convert('RGB').resize(size, Image.LANCZOS)


def comms(im, tint):
    """무전 화면 색: 원래 색에 화면 색을 30% 섞고, 두 줄마다 어두운 주사선."""
    c = np.asarray(im, float)
    a = c.mean(axis=2, keepdims=True) / 255.0
    mono = np.array(tint)[None, None, :] * (0.15 + 1.1 * a) * 255
    out = np.clip(c * 0.7 + mono * 0.3, 0, 255)
    out[1::2] *= 0.82
    return Image.fromarray(out.astype(np.uint8))


def owl_icon(owl_path):
    im = render(owl_path, 162, -10, (0, 8.4, 0), 9.2, (256, 256), bg=(14, 10, 26))
    d = ImageDraw.Draw(im)
    for r, c in ((124, (255, 64, 190)), (120, (70, 226, 238))):
        d.ellipse((128 - r, 128 - r, 128 + r, 128 + r), outline=c, width=3)
    return im


def pixel_text(text, px, scale, color, font=r'C:\Windows\Fonts\malgunbd.ttf'):
    """작게(px) 찍은 글자를 계단 그대로 scale 배로 키운 픽셀 글씨(투명 바탕)."""
    f = ImageFont.truetype(font, px)
    w, h = f.getbbox(text)[2] + 2, f.getbbox(text)[3] + 2
    small = Image.new('L', (w, h), 0)
    dr = ImageDraw.Draw(small)
    dr.fontmode = '1'
    dr.text((1, 0), text, fill=255, font=f)
    mask = small.resize((w * scale, h * scale), Image.NEAREST)
    out = Image.new('RGBA', mask.size, color + (0,))
    out.putalpha(mask)
    return out


def keyart(shot, owl_path, out):
    base = Image.open(shot).convert('RGB').resize((1672, 941), Image.LANCZOS)
    # 아래를 어둡게 눌러 제목 자리를 만든다
    g = np.linspace(0, 1, base.height)[:, None, None]
    a = np.asarray(base, float) * (1 - 0.7 * np.clip((g - 0.55) / 0.45, 0, 1))
    base = Image.fromarray(a.astype(np.uint8))
    emb = owl_icon(owl_path).resize((220, 220), Image.NEAREST)
    base.paste(emb, (70, base.height - 290))
    title = pixel_text('NIGHT OWL', 30, 6, (255, 230, 120))
    glow = pixel_text('NIGHT OWL', 30, 6, (255, 64, 190))
    base.paste(glow, (318, base.height - 268), glow)
    base.paste(title, (312, base.height - 274), title)
    sub = pixel_text('SECTOR 7  //  나이트 아울 대응팀', 14, 4, (70, 226, 238))
    base.paste(sub, (318, base.height - 92), sub)
    base.save(out)
    print('키 아트 ->', out)


if __name__ == '__main__':
    os.makedirs(BUSTS, exist_ok=True)
    paths = {}
    for name, build in (('mina', mina), ('raven', raven)):
        ch = build()
        paths[name] = kit.save(ch.m, 'bust_%s.bbmodel' % name, BUSTS)
    paths['owl'] = kit.save(owl(), 'bust_owl.bbmodel', BUSTS)
    # 초상화: 얼굴이 화면을 채우게(머리 가운데 높이, 칸당 4.6 px), 살짝 돌린 3/4
    head_y = (HY0 + HY1) / 2 * C.S - 1.0
    for name, tint, yaw in (('mina', (1.0, 0.36, 0.86), 166), ('raven', (0.32, 0.8, 1.0), 194)):
        im = render(paths[name], yaw, -4, (0, head_y - 0.6, 0), 5.4, (48, 56), bg=(22, 16, 34) if name == 'mina' else (12, 22, 36))
        p = os.path.join(ART, 'Portraits', 'comms_%s.png' % name)
        comms(im, tint).save(p)
        print('초상화 ->', p)
    icon = os.path.join(ART, 'Concept', 'NightOwl_Icon.png')
    owl_icon(paths['owl']).save(icon)
    print('아이콘 ->', icon)
    if '--keyart' in sys.argv:
        keyart(sys.argv[sys.argv.index('--keyart') + 1], paths['owl'], os.path.join(ART, 'Concept', 'NightOwl_KeyArt_Game.png'))
