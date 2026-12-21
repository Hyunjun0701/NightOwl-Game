"""NightOwl 외벽 조립 부품 — 애니메이션 사이버펑크 뒷골목 아파트·상가.
실행: python Tools/models/facade.py -> Assets/Art/Models/Props/Facade/<부품>_<벽색>.bbmodel (벽색 0 청회색 콘크리트, 1 베이지 타일, 2 남색 판)
한 칸은 폭 4 m(x -32..32), 한 층 3 m(y 0..48). 원점은 벽면(z=0)의 아래 가운데, 앞(거리 쪽)이 -z. 뒤 0.8 m 에 건물 몸통이 있다(z 12.8).
C# FacadeBay() 가 1층(g_*), 위층(u_*), 맨 위(t_*), 모서리(c_*)를 쌓는다. 같은 층 높이에 놓이는 조각은 이웃 칸과 이어진다(바닥 띠, 1층 전선).
1층은 플레이어가 지나가는 자리라 0.3 m 넘게 튀어나오는 것은 2.2 m 위에만 둔다.
"""
import math
import kit
from kit import P, INK, PINK, YELLOW, CYAN, PAPER, DARK, octagon, poster

W0, W1, H = -32, 32, 48
PALETTES = [
    dict(panel=[(84, 104, 110), (88, 109, 116), (80, 99, 105), (92, 112, 118), (86, 106, 112)], seam=(58, 72, 78), pw=32, ph=24,
         band=(58, 70, 78), trim=(118, 130, 134), led=(16, 150, 176)),
    dict(panel=[(160, 142, 120), (166, 148, 126), (154, 136, 116), (170, 152, 130), (158, 140, 118)], seam=(120, 106, 92), pw=16, ph=12,
         band=(110, 96, 86), trim=(196, 186, 170), led=(210, 96, 20)),
    dict(panel=[(62, 62, 92), (66, 66, 98), (58, 58, 86), (70, 70, 102), (64, 64, 95)], seam=(40, 40, 62), pw=32, ph=16,
         band=(42, 42, 64), trim=(112, 110, 142), led=(200, 30, 130)),
]
FRAME = (54, 58, 70)
METAL = P.metal((150, 156, 168))
WOOD = P.wood((110, 70, 44), along='y')


# ---------------------------------------------------------------- 벽
def wall_painter(pal, wins=()):
    """판 조각 벽 + 바닥 띠(아래 2칸) + 창턱 아래로 흘러내린 물때 + 바닥 근처 그을음. wins: (x0, x1, 창턱 y)."""
    base = P.plates(pal['panel'], pal['seam'], pw=pal['pw'], ph=pal['ph'], amp=4, bevel=9)
    band = P.plain(pal['band'], amp=3, edge=(10, -12))

    def f(q):
        if q['face'] != 'north':
            return P.add(base(q), -28)                          # 창·문 둘레의 안쪽 면은 그늘
        return band(q) if q['wy'] < 2 else base(q)

    def grime(q):
        if q['face'] != 'north':
            return 0.0
        col = math.floor(q['wx'] * 2)
        s = 0.0
        for x0, x1, ys in wins:
            if x0 <= q['wx'] < x1 and q['wy'] < ys:
                length = 5 + 16 * P.hsh(col, 3, 17)
                s = max(s, (1 - (ys - q['wy']) / length) * (0.2 + 0.5 * P.hsh(col, 5, 23)))
        if 2 <= q['wy'] < 9:
            s = max(s, 0.3 * (1 - (q['wy'] - 2) / 7) * (0.6 + 0.4 * P.hsh(col, 7, 29)))
        return max(0.0, min(1.0, s))
    return P.tint(f, grime, colour=(30, 28, 36))


def wall(m, pal, holes, wins=(), z1=4):
    """칸 전체(64×48)를 판 벽으로 채우되 holes(x0, y0, x1, y1)는 비운다. 앞면 + 구멍 둘레의 안쪽 면만 만든다."""
    paint = wall_painter(pal, wins)
    xs = sorted({W0, W1} | {h[0] for h in holes} | {h[2] for h in holes})
    strips = []
    for xa, xb in zip(xs, xs[1:]):
        cover = sorted((h for h in holes if h[0] <= xa and h[2] >= xb), key=lambda h: h[1])
        ys, y = [], 0
        for h in cover:
            if h[1] > y:
                ys.append((y, h[1]))
            y = max(y, h[3])
        if y < H:
            ys.append((y, H))
        if strips and strips[-1][2] == ys and strips[-1][1] == xa:
            strips[-1][1] = xb
        else:
            strips.append([xa, xb, ys])
    k = 0
    for xa, xb, ys in strips:
        for ya, yb in ys:
            faces = ['north']
            if any(h[2] == xa and h[1] < yb and h[3] > ya for h in holes):
                faces.append('west')
            if any(h[0] == xb and h[1] < yb and h[3] > ya for h in holes):
                faces.append('east')
            if any(h[1] == yb and h[0] < xb and h[2] > xa for h in holes):
                faces.append('up')
            if any(h[3] == ya and h[0] < xb and h[2] > xa for h in holes):
                faces.append('down')
            kit.box(m, 'wall_%d' % k, (xa, ya, 0), (xb, yb, z1), paint, only=tuple(faces))
            k += 1


def framed(painter, mullion=True):
    """창유리 칠 둘레에 어두운 새시(1텍셀)와 가운데 문설주."""
    def f(q):
        i, j, pw, ph = q['i'], q['j'], q['pw'], q['ph']
        if i == 0 or j == 0 or i == pw - 1 or j == ph - 1 or (mullion and abs(i - (pw - 1) / 2) < 1):
            return FRAME
        return painter(q)
    return f


def window(m, name, x0, y0, x1, y1, painter, glow, sill=True, depth=3, mullion=True):
    kit.box(m, name, (x0, y0, depth), (x1, y1, depth), framed(painter, mullion), glow, only=('north',))
    if sill:
        kit.box(m, name + '_sill', (x0 - 1, y0 - 1.5, -2), (x1 + 1, y0, 0), P.plain((150, 150, 156), edge=(16, -20)),
                only=('north', 'up', 'down', 'east', 'west'))


# ---------------------------------------------------------------- 창 안쪽 (넓은 빛 면은 발광 7 이하)
def win_warm(q):
    """반쯤 내린 블라인드 + 따뜻한 방 + 오른쪽 아래 화분 그림자."""
    i, j, pw, ph = q['i'], q['j'], q['pw'], q['ph']
    if j < ph * 0.42:
        return (176, 118, 66) if j % 3 == 2 else (226, 168, 98)
    if j < ph * 0.42 + 1:
        return (110, 72, 46)
    x = i / pw
    if x > 0.74 and j > ph * 0.6 and P.hsh(i // 2, j // 2, 4) > 0.3:
        return (44, 54, 42)
    return P.add(P.lerp((255, 204, 132), (236, 150, 92), j / ph), -12 if x < 0.08 or x > 0.92 else 0)


def win_tv(q):
    """어두운 방에 TV 빛이 번진다. 양옆은 자주색 커튼."""
    i, j, pw, ph = q['i'], q['j'], q['pw'], q['ph']
    x, y = i / pw, j / ph
    if x < 0.15 or x > 0.85:
        return (150, 62, 112) if (i + (j // 4)) % 3 else (118, 46, 90)
    g = max(0.0, 1 - math.hypot((x - 0.5) * 1.7, y - 0.78) * 1.9)
    return P.lerp((32, 38, 74), (128, 232, 240), g)


def win_dark(q):
    i, j, pw = q['i'], q['j'], q['pw']
    if (i + j * 0.6) % (pw * 0.9) < 2:
        return (78, 92, 128)
    return (28, 32, 52) if j > 2 else (20, 22, 36)


def win_pink(q):
    """닫힌 커튼 너머의 분홍 불빛, 주름 세로줄."""
    i, j, ph = q['i'], q['j'], q['ph']
    fold = (i // 3) % 2
    return P.add(P.lerp((246, 132, 190), (214, 92, 160), j / ph), -18 if fold else 0)


def win_frost(q):
    return P.add(P.lerp((176, 200, 186), (130, 158, 150), q['j'] / q['ph']), (P.hsh(q['i'], q['j'], 2) - 0.5) * 8)


def neon_tubes(m, name, x0, y0, x1, y1, z, col, t=0.8):
    for k, (a, b) in enumerate((((x0, y1 - t), (x1, y1)), ((x0, y0), (x1, y0 + t)), ((x0, y0 + t), (x0 + t, y1 - t)), ((x1 - t, y0 + t), (x1, y1 - t)))):
        kit.box(m, '%s_%d' % (name, k), (a[0], a[1], z - t), (b[0], b[1], z), lambda q: P.add(col, 20), 15)


def ground_common(m):
    """1층 공통: 간판 위로 지나가는 전선 묶음(이웃 칸과 이어진다)."""
    kit.box(m, 'cable_tray', (W0, 46.2, -1.2), (W1, 47.2, 0), lambda q: (34, 32, 40) if q['j'] else (60, 58, 66), only=('north', 'up', 'down'))


# ---------------------------------------------------------------- 1층
def g_ramen(m, pal):
    """라멘집: 격자 미닫이(따뜻한 빛) + 남색 노렌이 걸린 입구 + 빨간 그릇 그림 간판 + 양쪽 등불. 고점은 노렌과 간판."""
    wall(m, pal, [(-28, 0, 28, 34)])
    ground_common(m)

    def lattice(q):
        i, j, pw, ph = q['i'], q['j'], q['pw'], q['ph']
        if i % 8 == 0 or j % 10 == 0 or abs(i - pw // 2) < 2:
            return (92, 58, 36)
        return P.add(P.lerp((255, 222, 160), (236, 170, 104), j / ph), -10 if j > ph - 6 else 0)
    kit.box(m, 'lintel', (-28, 32, 0.5), (28, 34, 3), WOOD, only=('north', 'down'))
    kit.box(m, 'doors', (-28, 0, 3), (4, 32, 3), lattice, 5, only=('north',))
    # 열린 입구 안: 카운터와 주방 불빛
    def inside(q):
        i, j, pw, ph = q['i'], q['j'], q['pw'], q['ph']
        if j > ph * 0.62:
            return (96, 60, 40) if j > ph * 0.66 else (150, 100, 64)       # 카운터
        if j < ph * 0.2 and i % 10 < 6:
            return (250, 236, 200)                                        # 주방 등
        return P.lerp((210, 140, 90), (150, 90, 60), j / ph)
    kit.box(m, 'inside_back', (4, 1, 11), (28, 32, 11), inside, 4, only=('north',))
    kit.box(m, 'inside_l', (4, 1, 3), (4, 32, 11), lambda q: (120, 78, 52), only=('east',))
    kit.box(m, 'inside_r', (28, 1, 4), (28, 32, 11), lambda q: (104, 68, 46), only=('west',))
    kit.box(m, 'inside_top', (4, 32, 3), (28, 32, 11), lambda q: (70, 46, 34), only=('down',))
    kit.box(m, 'step', (4, 0, 0), (28, 1, 11), P.plain((96, 92, 96)), only=('north', 'up'))

    def noren(q):
        i, j, pw, ph = q['i'], q['j'], q['pw'], q['ph']
        if j >= 3 and i % 11 == 10:
            return None
        if (i - pw / 2) ** 2 + (j - ph * 0.45) ** 2 < 16 and (i - pw / 2) ** 2 + (j - ph * 0.45) ** 2 > 5:
            return PAPER
        return (196, 52, 44) if j >= ph - 2 else (38, 44, 110)
    kit.box(m, 'noren_rod', (4, 32.4, -1.2), (28, 33.2, -0.4), DARK)
    kit.box(m, 'noren', (5, 19, -0.8), (27, 32.4, -0.8), noren, only=('north', 'south'))

    meander = ('#######.', '......#.', '.####.#.', '.#..#.#.', '.#....#.', '.######.')   # 라멘 그릇의 번개무늬 한 마디

    def sign(q):
        i, j, pw, ph = q['i'], q['j'], q['pw'], q['ph']
        if q['face'] != 'north':
            return (60, 20, 24)
        if i in (0, pw - 1) or j in (0, ph - 1):
            return YELLOW
        cx = pw * 0.5
        if abs(i - cx) > ph * 1.3:                                       # 양옆: 흰 번개무늬 띠
            jj = j - (ph - 6) // 2
            return PAPER if 0 <= jj < 6 and meander[jj][i % 8] == '#' else (186, 34, 40)
        u, v = (i - cx) / (ph * 0.95), (j - ph * 0.5) / (ph * 0.42)
        if v > 0.05 and u * u + (v - 0.05) ** 2 < 1 and v < 1.05:       # 그릇: 흰 몸 + 빨간 번개 띠
            return (196, 40, 44) if 0.32 < v < 0.5 and int((u + 2) * 9) % 3 else PAPER
        if abs(v - 0.05) < 0.12 and abs(u) < 1.05:
            return (250, 214, 120)                                       # 국물 가장자리
        for sx in (-0.42, 0.0, 0.42):                                    # 구불구불 오르는 김
            if -1.15 < v < -0.15 and abs(u - sx - math.sin(v * 7 + sx * 4) * 0.12) < 0.07:
                return (255, 236, 236)
        return (186, 34, 40)
    kit.box(m, 'sign', (-26, 35.5, -4), (26, 45.5, 0), sign, 6, only=('north', 'up', 'down', 'east', 'west'))
    neon_tubes(m, 'sign_neon', -26.8, 34.7, 26.8, 46.3, -4, (255, 120, 60))
    for s in (1, -1):
        octagon(m, 'chochin_%d' % s, (s * 29.5, 28, -3), 3.8, 5, kit.paper((240, 60, 40)), glow=6)
        kit.box(m, 'chochin_hook_%d' % s, (s * 29.5 - 0.3, 30.5, -3.3), (s * 29.5 + 0.3, 35.2, -2.7), DARK)

    def menu(q):
        i, j, pw = q['i'], q['j'], q['pw']
        if i in (0, pw - 1):
            return (92, 58, 36)
        return INK if (j % 4 == 2 and 1 < i < pw - 2 and P.hsh(i, j, 6) > 0.3) else PAPER
    kit.box(m, 'menu', (-31.5, 8, -0.4), (-28.5, 24, 0), menu, only=('north',))


def corrugated(q):
    j = q['j']
    base = (112, 122, 132)
    c = P.add(base, 16 if j % 3 == 0 else (-14 if j % 3 == 2 else 0))
    # 낙서: X 눈에 톱니 입을 한 분홍 얼굴(흘러내린 물감) + 오른쪽의 청록 서명과 별
    x, y = q['wx'], q['wy']
    d = math.hypot(x + 13, (y - 17) * 1.1)
    if d < 8.4:
        for ex in (-16, -10):
            if abs(abs(x - ex) - abs(y - 19.5)) < 0.45 and abs(x - ex) < 1.8:
                return INK
        if 11.5 < y < 14 and -17.5 < x < -8.5 and abs((y - 12.75) - (1.1 if int(x * 2) % 4 < 2 else -1.1) * ((x * 2) % 2 - 0.5)) < 0.6:
            return INK
        return P.add(PINK, 22 if y > 20 else (-14 if y < 12 else 0))
    if d < 9.2:
        return INK
    col = math.floor(x * 2)
    if -20 < x < -6 and y < 9 and P.hsh(col, 1, 41) > 0.55 and y > 9 - 9 * P.hsh(col, 2, 43):
        return PINK                                                     # 물감 흘러내림
    if 0 < x < 8.5 and abs(y - 17 - math.sin(x * 1.3) * 2.2) < 0.55:
        return CYAN
    if abs(x - 6.5) + abs(y - 23) * 0.7 < 1.6 and (abs(x - 6.5) < 0.4 or abs(y - 23) < 0.4):
        return YELLOW
    if y < 6:
        return P.lerp(c, (90, 70, 56), (6 - y) / 8)                     # 아래쪽 녹
    return c


def g_shutter(m, pal):
    """문 닫은 가게: 낙서한 셔터 + 옆 철문(작은 창, 문등) + 바랜 옛 간판 + 셔터 위의 검은 고양이(고점)."""
    wall(m, pal, [(-28, 0, 10, 34), (14, 0, 28, 32)])
    ground_common(m)
    kit.box(m, 'shutter', (-28, 0, 2), (10, 31, 2), corrugated, only=('north',))
    kit.box(m, 'shutter_box', (-29, 31, -3), (11, 35, 1), P.metal((96, 104, 114)), only=('north', 'up', 'down', 'east', 'west'))

    def door(q):
        i, j, pw, ph = q['i'], q['j'], q['pw'], q['ph']
        if i in (0, pw - 1) or j == 0:
            return (40, 52, 50)
        if 3 <= i <= 4 and ph * 0.5 < j < ph * 0.56:
            return (190, 190, 196)                                      # 손잡이
        return P.add((70, 96, 90), -10 if j > ph - 4 else 0)
    kit.box(m, 'door', (14, 0, 2), (28, 32, 2), door, only=('north',))
    kit.box(m, 'door_window', (18, 19, 1.6), (24, 27, 1.6), lambda q: FRAME if (q['i'] + q['j']) % 4 == 0 else (250, 200, 130), 5, only=('north',))
    kit.box(m, 'door_lamp', (19.5, 33, -2.4), (22.5, 35.5, 0), lambda q: (255, 226, 160), 12)
    kit.box(m, 'door_lamp_cage', (19.2, 35.5, -2.7), (22.8, 36.2, 0), DARK)

    def faded(q):
        i, j, pw, ph = q['i'], q['j'], q['pw'], q['ph']
        if i in (0, pw - 1) or j in (0, ph - 1):
            return (70, 96, 100)
        if (j in (4, 5) or j in (ph - 6, ph - 5)) and 2 < i < pw - 3 and P.hsh(i // 3, j, 9) > 0.3:
            return (176, 196, 190)                                      # 바랜 줄 둘 (글자는 지워졌다)
        return P.add((96, 132, 134), (P.hsh(i // 3, j // 3, 1) - 0.5) * 16)
    kit.box(m, 'old_sign', (-28, 37, -0.6), (8, 45, 0), faded, only=('north', 'up', 'down', 'east', 'west'))
    kit.box(m, 'meter', (23, 37, -2), (29, 44, 0), lambda q: (40, 40, 44) if q['j'] in (0, q['ph'] - 1) else ((236, 236, 220) if 3 <= q['i'] <= 8 and 3 <= q['j'] <= 6 else (150, 152, 150)))
    kit.box(m, 'poster_a', (10.5, 8, -0.2), (13.5, 20, -0.2), poster, only=('north',))
    # 셔터 위 검은 고양이: 눈만 빛난다
    cat = lambda q: (30, 28, 38) if q['j'] else (52, 48, 62)
    kit.box(m, 'cat_body', (-22, 35, -2.6), (-16.5, 38, -0.4), cat)
    kit.box(m, 'cat_head', (-17, 36.5, -2.8), (-13.6, 39.8, -0.4), cat)
    kit.box(m, 'cat_ear_a', (-16.8, 39.8, -2), (-15.8, 41, -1.2), cat)
    kit.box(m, 'cat_ear_b', (-14.8, 39.8, -2), (-13.8, 41, -1.2), cat)
    kit.box(m, 'cat_tail', (-23, 28.5, -3.6), (-22.2, 36, -2.8), cat)
    for k, x in enumerate((-16.4, -14.8)):
        kit.box(m, 'cat_eye_%d' % k, (x, 38, -2.9), (x + 0.7, 38.7, -2.8), lambda q: (240, 255, 90), 15, only=('north',))


def konbini_glass(q):
    i, j, pw, ph = q['i'], q['j'], q['pw'], q['ph']
    x = i / pw
    if j < 2:
        return (250, 252, 246)                                          # 천장 등
    if 0.42 < x < 0.58:                                                 # 자동문: 바닥까지 트였다
        return FRAME if abs(x - 0.5) < 0.006 else P.lerp((232, 240, 236), (180, 190, 190), j / ph)
    if j > ph - 10 and (0.06 < x < 0.2 or 0.8 < x < 0.9):              # 유리에 붙인 광고
        return (250, 206, 64) if x < 0.5 else (236, 80, 160)
    row = (j - 3) % 11
    if row == 0:
        return (88, 94, 104)                                            # 선반
    if row >= 6:
        return P.add((70, 190, 200) if P.hsh(i // 2, (j - 3) // 11, 7) < 0.3 else ((240, 110, 80) if P.hsh(i // 2, (j - 3) // 11, 8) < 0.4 else (240, 220, 120)),
                     -20 if i % 2 else 0)                               # 상품 줄
    return (224, 234, 232)


def g_konbini(m, pal):
    """24시 편의점 '나이트오울 마트': 통유리(차가운 흰빛) 너머 상품 선반 + 청록·흰·분홍 줄 간판에 부엉이 얼굴."""
    wall(m, pal, [(-28, 2, 28, 34)])
    ground_common(m)
    kit.box(m, 'glass', (-28, 2, 3), (28, 34, 3), framed(konbini_glass, mullion=False), 6, only=('north',))
    for k, x in enumerate((-28, -7, 6, 27)):
        kit.box(m, 'mullion_%d' % k, (x, 2, 1.5), (x + 1, 34, 3), METAL, only=('north', 'east', 'west'))

    def stripe(q):
        i, j, pw, ph = q['i'], q['j'], q['pw'], q['ph']
        if q['face'] != 'north':
            return (40, 120, 130)
        u, v = i - 9, j - ph / 2                                        # 부엉이 얼굴
        for ex in (-3.2, 3.2):
            d = math.hypot(u - ex, v)
            if d < 1.4:
                return INK
            if d < 3.0:
                return YELLOW
        if abs(u) < 6.5 and abs(v) < 6 and (abs(u) > 5.4 or v < -4.6 or v > 4.6):
            return (110, 70, 160)
        if abs(u) < 6.5 and abs(v) < 6:
            return (236, 240, 240)
        return (60, 200, 210) if j < ph / 3 else ((240, 244, 240) if j < ph * 2 / 3 else (220, 60, 150))
    kit.box(m, 'stripe', (-30, 36, -1.5), (30, 44, 0), stripe, 5, only=('north', 'up', 'down', 'east', 'west'))


def g_entrance(m, pal):
    """아파트 입구: 깊이 들어간 유리문(따뜻한 로비) + 형광등 + 차양 + 왼쪽 포스터 + 오른쪽 노란 가스관과 계량기."""
    wall(m, pal, [(-10, 0, 10, 36)])
    ground_common(m)
    tile = P.plates([(196, 192, 182), (204, 200, 190), (190, 186, 176)], (150, 146, 138), pw=8, ph=8, amp=3, bevel=6)

    def lobby(q):
        i, j, pw, ph = q['i'], q['j'], q['pw'], q['ph']
        if i in (0, pw - 1) or j == 0 or abs(i - pw / 2) < 1:
            return FRAME
        if 3 <= i <= 4 or pw - 5 <= i <= pw - 4:
            if ph * 0.45 < j < ph * 0.6:
                return (200, 200, 206)                                  # 손잡이
        if j > ph * 0.3 and (i // 4) % 2 == 0 and j % 6 < 4 and pw * 0.15 < i < pw * 0.85 and j < ph * 0.6:
            return (170, 120, 80)                                       # 로비 안 우편함
        return P.lerp((255, 214, 150), (226, 160, 100), j / ph)
    kit.box(m, 'door', (-10, 1, 12), (10, 36, 12), lobby, 5, only=('north',))

    def mailbox(q):
        i, j = q['i'], q['j']
        if q['wy'] < 10 or q['wy'] > 30:
            return tile(q)
        if i % 5 == 0 or j % 4 == 0:
            return (90, 94, 104)
        return (150, 156, 170) if (i // 5 + j // 4) % 3 else (176, 182, 196)
    kit.box(m, 'side_l', (-10, 0, 4), (-10, 36, 12), mailbox, only=('east',))
    kit.box(m, 'side_r', (10, 0, 4), (10, 36, 12), lambda q: (40, 44, 52) if 18 < q['wy'] < 24 and 6 < q['wz'] < 8 else tile(q), only=('west',))
    kit.box(m, 'floor', (-10, 0, 0), (10, 1, 12), P.plain((120, 116, 120)), only=('north', 'up'))
    kit.box(m, 'ceiling', (-10, 36, 4), (10, 36, 12), lambda q: (90, 90, 96), only=('down',))
    kit.box(m, 'tube', (-6, 35, 6), (6, 35.8, 7), lambda q: (226, 244, 255), 15)
    kit.box(m, 'canopy', (-14, 36, -10), (14, 38.5, 0), P.plain(pal['trim'], edge=(16, -22)), only=('north', 'up', 'down', 'east', 'west'))
    kit.box(m, 'canopy_light', (-12, 35.4, -9.4), (12, 36, -8.6), lambda q: (255, 236, 200), 12, only=('north', 'down'))
    kit.box(m, 'number', (-13.8, 26, -0.4), (-11, 29, 0), lambda q: INK if (q['i'] + q['j']) % 3 == 0 and 0 < q['j'] < q['ph'] - 1 else (236, 240, 244), 6, only=('north',))
    kit.box(m, 'poster_a', (-27, 9, -0.2), (-19, 21, -0.2), poster, only=('north',))
    kit.box(m, 'poster_b', (-20, 14, -0.35), (-14, 24, -0.35), lambda q: (60, 200, 220) if q['j'] < q['ph'] - 3 else PAPER, only=('north',))
    gas = P.metal((236, 196, 60), edge=(24, -30))
    for k, x in enumerate((16, 22)):
        kit.box(m, 'meter_%d' % k, (x, 20, -2.4), (x + 5, 26, 0), lambda q: (236, 236, 220) if 1 <= q['i'] <= 3 and 2 <= q['j'] <= 3 else (150, 154, 156))
        kit.box(m, 'gas_%d' % k, (x + 2, 2, -1.6), (x + 3, 20, -0.6), gas)
        kit.box(m, 'gas_top_%d' % k, (x + 2, 26, -1.6), (x + 3, 44, -0.6), gas)


# ---------------------------------------------------------------- 위층
def u_windows(m, pal, flip=False):
    """창 둘(하나는 블라인드 너머 따뜻한 방, 하나는 TV 빛) + 창 사이 높이 단 작은 실외기 + 창턱 화분."""
    holes = [(-26, 10, -6, 38), (6, 10, 26, 38)]
    wall(m, pal, holes, wins=[(-27, -5, 8.5), (5, 27, 8.5)])
    a, b = (win_tv, win_warm) if flip else (win_warm, win_tv)
    window(m, 'win_l', -26, 10, -6, 38, a, 5 if a is win_warm else 4)
    window(m, 'win_r', 6, 10, 26, 38, b, 5 if b is win_warm else 4)

    def fan(q):
        if q['face'] != 'north':
            return (186, 182, 170) if q['face'] != 'down' else (130, 126, 118)
        x, y = (q['i'] + 0.5) / q['pw'] - 0.58, (q['j'] + 0.5) / q['ph'] - 0.5
        r = math.hypot(x * 1.2, y)
        if r < 0.36:
            return (60, 60, 66) if int(r * 30) % 2 else (90, 90, 96)
        return (196, 192, 180)
    kit.box(m, 'ac', (-5.5, 27, -6), (5.5, 35, 0), fan, only=('north', 'east', 'west', 'up', 'down'))
    kit.box(m, 'ac_bracket', (-5, 26, -5.5), (5, 27, 0), DARK, only=('north', 'east', 'west', 'down'))
    px = 20 if flip else -22
    kit.box(m, 'pot', (px, 10, -1.8), (px + 3, 12.5, 0), P.plain((176, 96, 64)), only=('north', 'east', 'west', 'up'))
    kit.box(m, 'leaves', (px - 1, 12.5, -2.4), (px + 4, 16.5, 0.6), lambda q: (60, 124, 70) if P.hsh(q['i'], q['j'], 3) > 0.35 else (90, 160, 84))


def u_balcony(m, pal):
    """발코니: 미닫이 유리문(커튼, 차가운 방 빛) + 빨래 + 화분 + 바닥에 둔 실외기. 고점은 빨래."""
    wall(m, pal, [(-24, 3, 12, 40)])

    def door(q):
        i, j, pw = q['i'], q['j'], q['pw']
        x = i / pw
        if x < 0.2 or x > 0.86:
            return (200, 214, 230) if (i // 3) % 2 else (176, 192, 212)    # 레이스 커튼
        return P.lerp((210, 236, 246), (120, 170, 210), j / q['ph'])
    window(m, 'door', -24, 3, 12, 40, door, 4, sill=False)
    slab = P.tint(P.plain(pal['trim'], edge=(14, -20)), lambda q: 0.5 if q['face'] == 'down' and P.hsh(math.floor(q['wx'] * 2), 0, 3) > 0.7 else 0.0, colour=(60, 56, 60))
    kit.box(m, 'slab', (-28, 0, -16), (18, 3, 0), slab, only=('north', 'up', 'down', 'east', 'west'))

    def rail(q):
        i, j, ph = q['i'], q['j'], q['ph']
        if j >= ph * 0.4:
            return P.add(pal['trim'], -10 if j == int(ph * 0.4) else 0)     # 아래쪽 막힌 판
        return (70, 74, 86) if i % 6 == 0 else None                     # 위쪽 살
    kit.box(m, 'rail_front', (-28, 3, -15.5), (18, 15, -15.5), rail, only=('north', 'south'))
    for k, x in enumerate((-27.5, 17.5)):
        kit.box(m, 'rail_side_%d' % k, (x, 3, -15.5), (x, 15, 0), rail, only=('east', 'west'))
    kit.box(m, 'rail_top', (-28.5, 15, -16.5), (18.5, 16, -14.5), METAL)
    kit.box(m, 'pole', (-26, 34, -12.5), (16, 34.8, -11.7), METAL)

    def shirt(q):
        i, j, pw, ph = q['i'], q['j'], q['pw'], q['ph']
        if j < ph * 0.3 and (i < pw * 0.12 or i > pw * 0.88):
            return (246, 244, 236)
        if pw * 0.22 <= i < pw * 0.78:
            return (246, 244, 236) if not (ph * 0.45 < j < ph * 0.55) else (236, 90, 120)
        return None

    def towel(q):
        return (60, 190, 200) if (q['j'] // 3) % 3 else (240, 240, 230)

    def pants(q):
        i, pw = q['i'], q['pw']
        if q['j'] > q['ph'] * 0.35 and abs(i - pw / 2) < 1:
            return None
        return (46, 56, 100)
    kit.box(m, 'shirt', (-22, 21, -12.1), (-13, 34, -12.1), shirt, only=('north', 'south'))
    kit.box(m, 'towel', (-11, 20, -12.1), (-5, 34, -12.1), towel, only=('north', 'south'))
    kit.box(m, 'pants', (-3, 18, -12.1), (3, 34, -12.1), pants, only=('north', 'south'))
    kit.box(m, 'sock_a', (5, 29, -12.1), (6.5, 34, -12.1), lambda q: YELLOW, only=('north', 'south'))
    kit.box(m, 'sock_b', (8, 29.5, -12.1), (9.5, 34, -12.1), lambda q: (236, 90, 120), only=('north', 'south'))
    kit.box(m, 'pot', (9, 3, -14), (14, 7, -9), P.plain((176, 96, 64)))
    octagon(m, 'plant', (11.5, 10, -11.5), 7, 6, lambda q: (60, 124, 70) if P.hsh(q['i'], q['j'], 5) > 0.4 else (92, 162, 86))

    def ac(q):
        if q['face'] != 'north':
            return (196, 190, 176)
        x, y = (q['i'] + 0.5) / q['pw'] - 0.4, (q['j'] + 0.5) / q['ph'] - 0.5
        r = math.hypot(x, y * 1.2)
        return ((60, 60, 66) if int(r * 30) % 2 else (90, 90, 96)) if r < 0.34 else (204, 198, 184)
    kit.box(m, 'ac', (-26, 3, -14), (-16, 11, -7), ac, only=('north', 'east', 'west', 'up'))


def cocktail(q):
    """네온 칵테일 잔: 분홍 잔 테두리, 청록 술 수면, 연두 올리브, 노란 반짝이. 관이 아닌 곳은 투명."""
    i, j, pw, ph = q['i'], q['j'], q['pw'], q['ph']
    u, v = i / pw, j / ph
    t = 0.035
    # 잔: 꼭짓점 (0.2,0.18) (0.8,0.18) (0.5,0.52)
    if abs(v - 0.18) < t * 0.8 and 0.2 <= u <= 0.8:
        return (255, 90, 196)
    for sx in (1, -1):
        uu = 0.5 + sx * (0.3 - (v - 0.18) / 0.34 * 0.3)
        if 0.18 <= v <= 0.52 and abs(u - uu) < t:
            return (255, 90, 196)
    if abs(u - 0.5) < t * 0.8 and 0.52 <= v <= 0.82:
        return (255, 90, 196)
    if abs(v - 0.82) < t * 0.8 and 0.32 <= u <= 0.68:
        return (255, 90, 196)
    if abs(v - 0.27) < t * 0.7 and 0.29 <= u <= 0.71:
        return (90, 240, 255)
    if math.hypot((u - 0.62) * 1.2, v - 0.22) < 0.05:
        return (210, 255, 90)
    if abs((u - 0.62) - (v - 0.22) * -1.1) < 0.02 and 0.06 < v < 0.22:
        return (210, 255, 90)
    for cx, cy in ((0.84, 0.08), (0.14, 0.62)):
        if (abs(u - cx) < 0.012 and abs(v - cy) < 0.06) or (abs(v - cy) < 0.012 and abs(u - cx) < 0.06):
            return (255, 236, 120)
    return None


def u_neon(m, pal):
    """창 하나(분홍 커튼) + 칸 절반을 덮은 바 간판: 어두운 판 위의 네온 칵테일 잔. 고점은 네온."""
    wall(m, pal, [(-26, 12, -10, 38)], wins=[(-27, -9, 10.5)])
    window(m, 'win', -26, 12, -10, 38, win_pink, 4)
    kit.box(m, 'board', (-5, 5, -3), (29, 45, 0), P.plates([(30, 28, 44), (34, 31, 48), (28, 26, 40)], (18, 16, 28), pw=16, ph=16, amp=2, bevel=6),
            only=('north', 'east', 'west', 'up', 'down'))
    kit.box(m, 'neon', (-4, 6, -3.3), (28, 44, -3.3), cocktail, 15, only=('north',))


def u_utility(m, pal, flip=False):
    """욕실 간유리 창 + 커튼 친 창 + 위성 안테나 + 환풍구 + 전기함과 전선관."""
    holes = [(-24, 22, -12, 36), (8, 12, 26, 38)]
    wall(m, pal, holes, wins=[(-25, -11, 20.5), (7, 27, 10.5)])
    window(m, 'frost', -24, 22, -12, 36, win_frost, 2, mullion=False)
    window(m, 'win', 8, 12, 26, 38, win_dark if flip else win_pink, 0 if flip else 4)

    def dish(q):
        x, y = (q['i'] + 0.5) / q['pw'] - 0.5, (q['j'] + 0.5) / q['ph'] - 0.5
        r = math.hypot(x, y)
        if r > 0.5:
            return None
        return P.add((214, 216, 222), -40 * r + (14 if x < -0.1 and y < -0.1 else 0))
    kit.box(m, 'dish', (-27, 9, -8), (-16, 20, -8), dish, rot=(-20, 0, 0), origin=(-21.5, 14.5, -8), only=('north', 'south'))
    kit.box(m, 'dish_arm', (-22, 14, -14), (-21, 15, -8), DARK, rot=(-20, 0, 0), origin=(-21.5, 14.5, -8))
    kit.box(m, 'dish_lnb', (-22.5, 13.5, -15.5), (-20.5, 15.5, -13.5), lambda q: (60, 64, 72), rot=(-20, 0, 0), origin=(-21.5, 14.5, -8))
    kit.box(m, 'dish_mast', (-22, 8, -7.5), (-21, 15, -6.5), DARK)
    kit.box(m, 'dish_wallarm', (-22, 8, -7.5), (-21, 9, 0), DARK)
    kit.box(m, 'vent', (-8, 30, -1), (0, 36, 0), lambda q: (40, 42, 50) if q['j'] % 2 else (120, 124, 132), only=('north', 'up', 'down', 'east', 'west'))
    kit.box(m, 'ebox', (27, 6, -2.5), (31, 18, 0), lambda q: (236, 200, 60) if 2 <= q['j'] <= 3 and q['face'] == 'north' else (150, 154, 160))
    kit.box(m, 'conduit', (28.5, 18, -1.5), (29.5, 44, -0.5), DARK)
    kit.box(m, 'conduit_in', (28.5, 43, -1.5), (29.5, 44, 0), DARK)


# ---------------------------------------------------------------- 맨 위, 모서리
def t_roof(m, pal):
    """걸어 다니는 옥상의 낮은 난간(0.56 m) + 갓돌 + 전선. 옥상 쪽 면도 칠한다."""
    kit.box(m, 'parapet', (W0, 0, 0), (W1, 8, 4), wall_painter(pal), only=('north', 'south'))
    kit.box(m, 'coping', (W0, 8, -1), (W1, 9.5, 5), P.plain(pal['trim'], edge=(16, -22)), only=('north', 'up', 'down', 'south'))
    kit.box(m, 'cable', (W0, 5, -1.6), (W1, 5.6, -1), lambda q: (30, 28, 36), only=('north', 'up', 'down'))


def t_cornice(m, pal):
    """상가 띠 위의 처마 띠. 몸통까지 덮어(깊이 0.9 m) 위에서 내려다봐도 틈이 없다."""
    kit.box(m, 'cornice', (W0, -2, -2), (W1, 2, 14), P.plain(pal['trim'], edge=(16, -22)), only=('north', 'up', 'down'))
    kit.box(m, 'drip', (W0, -3, -1.4), (W1, -2, -0.6), lambda q: (30, 28, 36), only=('north', 'down'))


def c_plain(m, pal):
    kit.box(m, 'column', (-7, 0, -7), (7, H, 7), wall_painter(pal), only=('north', 'south', 'east', 'west'))


def c_neon(m, pal):
    """모서리 기둥 + 네 모서리의 세로 LED 줄(바깥 둘만 보인다). 18 m 까지 서는 줄이라 짙은 색에 발광 8:
    밝은 청록(70,226,238)은 발광 8 에서도 팔레트의 흰색으로 떨어져 흰 막대가 됐다."""
    c_plain(m, pal)
    for sx in (-1, 1):
        for sz in (-1, 1):
            kit.box(m, 'led_%d_%d' % (sx, sz), (sx * 7 - 0.5, 0, sz * 7 - 0.5), (sx * 7 + 0.5, H, sz * 7 + 0.5), lambda q: pal['led'], 8,
                    only=('north', 'south', 'east', 'west'))


PARTS = {
    'g_ramen': g_ramen, 'g_shutter': g_shutter, 'g_konbini': g_konbini, 'g_entrance': g_entrance,
    'u_windows': u_windows, 'u_windows_b': lambda m, pal: u_windows(m, pal, flip=True), 'u_balcony': u_balcony, 'u_neon': u_neon,
    'u_utility': u_utility, 'u_utility_b': lambda m, pal: u_utility(m, pal, flip=True),
    't_roof': t_roof, 't_cornice': t_cornice, 'c_plain': c_plain, 'c_neon': c_neon,
}

if __name__ == '__main__':
    import sys
    only = sys.argv[1:]
    for name, build in PARTS.items():
        if only and name not in only:
            continue
        for k, pal in enumerate(PALETTES):
            m = kit.model('%s_%d' % (name, k), density=2, tex=512)
            build(m, pal)
            kit.save(m, 'Facade/%s_%d.bbmodel' % (name, k))
