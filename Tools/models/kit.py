"""NightOwl 소품 모델 공통: cube-modeling 스킬 도구 불러오기, 밤거리 팔레트, from/to 상자, 저장.
모든 소품: 16칸 = 1 m, 앞면은 north(-z), 보는 사람 기준 왼쪽 = +x. 결과는 Assets/Art/Models/Props/<이름>_gen.bbmodel.
"""
import os, sys
sys.path.insert(0, os.path.expanduser(r'~\.mixdog\data\skills\cube-modeling\scripts'))
from bb_build import BB
import bb_paint as P

PROPS = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'Assets', 'Art', 'Models', 'Props'))

INK = (24, 18, 36)
PINK = (222, 56, 146)
YELLOW = (250, 212, 44)
CYAN = (70, 226, 238)
PAPER = (246, 238, 226)
DARK = P.metal((40, 37, 54))
BODY = P.plates([(48, 44, 72), (52, 47, 78), (45, 41, 66), (56, 50, 82), (50, 45, 74)], seam=(30, 27, 46), pw=12, ph=10, rivet=(100, 94, 128))


def model(name, density=2, tex=512):
    m = BB(name, tex)
    m.density = density
    return m


def box(m, name, a, b, painter, glow=0, **kw):
    """from(a)/to(b) 로 상자를 놓는다. glow: light_emission(0~15). 넓은 빛 면은 7 이하(게임의 ACES 에서 하얗게 바랜다), 가는 네온관만 15."""
    el = m.paint(name, tuple((a[k] + b[k]) / 2 for k in range(3)), tuple(b[k] - a[k] for k in range(3)), painter, **kw)
    if glow:
        el['light_emission'] = glow
    return el


def octagon(m, name, center, w, h, painter, glow=0, **kw):
    """팔각 기둥(상자 + 세로축 45도 상자): 통, 기둥, 등불, 의자 방석."""
    x, y, z = center
    a, b = (x - w / 2, y - h / 2, z - w / 2), (x + w / 2, y + h / 2, z + w / 2)
    box(m, name, a, b, painter, glow, **kw)
    s = w * 0.83 / 2
    # 윗면·아랫면을 0.12칸 안으로: 두 상자의 윗면이 거의 같은 높이면 게임에서 깜빡인다
    box(m, name + '_45', (x - s, y - h / 2 + 0.12, z - s), (x + s, y + h / 2 - 0.12, z + s), painter, glow, rot=(0, 45, 0), origin=center, **kw)


def side_only(face_painter, other=DARK, face='north'):
    return lambda q: face_painter(q) if q['face'] == face else other(q)


def hazard(q):
    return P.add(YELLOW if ((q['i'] + q['j']) // 3) % 2 == 0 else INK, -10 if q['j'] == q['ph'] - 1 else 0)


def poster(q):
    """분홍 바탕에 노란 해, 검은 사선, 흰 글줄. 아래 귀퉁이가 찢어져 있다."""
    i, j, pw, ph = q['i'], q['j'], q['pw'], q['ph']
    if i + j > pw + ph - 7 and i > pw - 5:
        return None
    cx, cy, r = pw * 0.5, ph * 0.36, pw * 0.3
    if (i - cx) ** 2 + (j - cy) ** 2 < r * r:
        return P.add(YELLOW, -18 if j > cy + r * 0.4 else 0)
    if abs((i - j * 0.55) - pw * 0.15) < 1.2:
        return INK
    if j > ph - 5 and j % 2 == 0 and 2 <= i < pw - 4 + (j % 3):
        return PAPER
    return P.add((206, 38, 136), 10 if j < 3 else 0)


def paper(col):
    """등불 종이: 가로 살대 줄(세 줄에 하나 어둡게), 가운데가 밝고 가장자리가 어두운 원통 명암."""
    def f(q):
        if q['face'] in ('up', 'down'):
            return P.add(col, -40)
        c = P.add(col, -38) if int(q['wy'] * q['d'] + 1000) % 3 == 0 else col
        x = (q['i'] + 0.5) / q['pw']
        return P.add(c, 14 if 0.3 < x < 0.6 else (-18 if x > 0.8 or x < 0.12 else 0))
    return f


def save(m, file, folder=PROPS):
    path = os.path.join(folder, file)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    print('큐브', m.save(path), '->', path)
    return path


# ---------------------------------------------------------------- 캐릭터(뼈에 붙는 큐브 몸)
# 리그 자료: Tools/models/rigs/<id>.json (UMC 몸의 기본 자세, Unity 축, 미터). 지금은 emblem.py 의 무전 초상화만 쓴다.
# 규칙: 뿌리 묶음 'bone:<뼈 이름>' 의 원점 = 그 뼈 자리. 그 아래 큐브는 기본 자세 그대로의 모델 좌표에 놓는다.
# 게임은 묶음마다 메시 하나로 떼어 그 뼈에 단다(뼈에 대한 자리를 그대로 지킨다).
CHARS = os.path.normpath(os.path.join(PROPS, '..', 'Characters'))
RIGS = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'rigs')


def rig(rid):
    import json
    return json.load(open(os.path.join(RIGS, rid + '.json'), encoding='utf8'))


def U(p):
    """Unity 미터 → Blockbench 칸(16칸 = 1 m, x 는 거울)."""
    return (-p[0] * 16.0, p[1] * 16.0, p[2] * 16.0)


def joint(r, bone):
    return U(r['bones'][bone]['pos'])


def part(m, r, bone):
    """뼈 하나의 묶음을 만들고 이름을 돌려준다(paint/box 의 group= 에 넣는다)."""
    g = 'bone:' + bone
    m.bone(g, joint(r, bone))
    return g


def seg(m, name, p0, p1, w, t, painter, group, hint=(0, 0, -1), glow=0, ext=(0.0, 0.0), **kw):
    """p0→p1(Blockbench 좌표) 을 잇는 상자. w 는 hint 에 수직인 폭, t 는 hint 쪽 두께. ext=(앞끝, 뒤끝) 만큼 더 늘인다."""
    import numpy as np
    a, b = np.array(p0, float), np.array(p1, float)
    d = (b - a) / max(np.linalg.norm(b - a), 1e-9)
    a, b = a - d * ext[0], b + d * ext[1]
    c = (a + b) / 2
    el = m.paint(name, tuple(c), (w, float(np.linalg.norm(b - a)), t), painter, rot=m.limb_rot(a, b, hint), origin=tuple(c), group=group, **kw)
    if glow:
        el['light_emission'] = glow
    return el


def save_char(m, file):
    return save(m, file, CHARS)
