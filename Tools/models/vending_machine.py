"""NightOwl 자판기 — 애니메이션 사이버펑크 밤거리의 자판기 (cube-modeling 스킬의 bb_build 로 짓는다).
실행: python Tools/models/vending_machine.py  ->  Assets/Art/Models/Props/vending_machine_gen.bbmodel
16칸 = 1 m, 앞면은 north(-z), 보는 사람 기준 왼쪽 = +x. 높이 약 2 m(31칸).
읽혀야 하는 것: 남보라 강판 몸통 + 진분홍 앞면과 노란 간판 + 청록빛 진열창. 고점은 빛나는 진열창(색색의 캔, 유리 반사선).
"""
import kit
from kit import P, INK, PINK, YELLOW, CYAN, DARK, BODY, side_only, hazard, poster

PINKM = P.metal(PINK, edge=(26, -30))
m = kit.model('vending_machine')


def box(name, a, b, painter, glow=0, **kw):
    return kit.box(m, name, a, b, painter, glow, **kw)


# ---------- 칠

def can(col, label=None):
    label = label or ((246, 240, 228) if sum(col) < 420 else INK)

    def f(q):
        if q['face'] in ('up', 'down'):
            return P.add((182, 186, 200), -16 if q['face'] == 'down' else 0)
        t = q['j'] / max(1, q['ph'] - 1)
        c = (206, 210, 222) if q['j'] == 0 else (label if 0.42 < t < 0.7 else col)
        x = (q['i'] + 0.5) / q['pw']
        return P.add(c, 20 if 0.2 < x < 0.45 else (-24 if x > 0.75 else 0))
    return f


def backlight(q):
    t = q['j'] / max(1, q['ph'] - 1)
    c = P.lerp((214, 252, 255), (96, 204, 236), t)
    return P.add(c, -22 if q['i'] % 7 == 3 else 0)


def sheen(q):
    # 애니메이션 셀의 유리 반사: 왼쪽 위 귀퉁이에만 가는 사선 두 줄(캔을 덮지 않게), 나머지는 뚫는다
    if q['j'] > q['ph'] * 0.42:
        return None
    u = q['i'] + q['j']
    if 4 <= u < 6 or u == 8:
        return (236, 250, 255)
    return None


def price(q):
    return (255, 236, 120) if q['i'] % 4 == 1 and q['j'] == 0 else (30, 26, 44)


def marquee(q):
    if q['face'] != 'north':
        return DARK(q)
    i, j, pw, ph = q['i'], q['j'], q['pw'], q['ph']
    if j == 0 or j == ph - 1 or i == 0 or i == pw - 1:
        return INK
    mid = (ph - 1) / 2
    for x0 in (3, 7, 11):                                     # 왼쪽 >>> 화살표
        if 0 <= (i - x0) - abs(j - mid) < 1.6:
            return INK
    cx = pw // 2                                              # 가운데 캔 그림
    if cx - 2 <= i <= cx + 2 and 1 <= j <= ph - 2:
        edge = i in (cx - 2, cx + 2) or j in (1, ph - 2)
        return INK if edge else ((250, 250, 240) if j in (3, 4) else PINK)
    if i >= pw - 14 and ((i + j) // 2) % 2 == 0:              # 오른쪽 사선 줄무늬
        return INK
    return P.add(YELLOW, 8 if j <= 2 else 0)


def screen(q):
    if q['face'] != 'north':
        return DARK(q)
    i, j, pw, ph = q['i'], q['j'], q['pw'], q['ph']
    if i in (0, pw - 1) or j in (0, ph - 1):
        return (34, 92, 104)
    if j % 2 == 0 and 1 < i < pw - 2 and P.hsh(i // 3, j, 5) > 0.3:
        return (132, 255, 228)
    return (18, 54, 66)


def qr(q):
    if q['face'] != 'north':
        return DARK(q)
    i, j, pw, ph = q['i'], q['j'], q['pw'], q['ph']
    if i in (0, pw - 1) or j in (0, ph - 1):
        return (232, 232, 224)
    for cx, cy in ((1, 1), (pw - 4, 1), (1, ph - 4)):          # QR 의 세 귀퉁이 네모
        if cx <= i < cx + 3 and cy <= j < cy + 3:
            return INK if not (i == cx + 1 and j == cy + 1) else (232, 232, 224)
    return INK if P.hsh(i, j, 9) > 0.55 else (232, 232, 224)


def ad_can(q):
    # 반대쪽 옆면 라이트박스: 청록 바탕에 큰 캔 그림, 아래는 분홍 사선 띠
    i, j, pw, ph = q['i'], q['j'], q['pw'], q['ph']
    if i in (0, pw - 1) or j in (0, ph - 1):
        return INK
    cx, top, bot, half = pw // 2, int(ph * 0.12), int(ph * 0.72), max(3, pw // 5)
    if top <= j <= bot and abs(i - cx) <= half:
        if abs(i - cx) == half or j in (top, bot):
            return INK
        if (bot - top) * 0.4 < j - top < (bot - top) * 0.62:
            return (246, 240, 230)
        return P.add(PINK, 18 if i < cx - half // 2 else 0)
    if j > ph * 0.8 and ((i + j) // 2) % 2 == 0:
        return PINK
    return P.lerp(P.add(CYAN, 10), (34, 140, 170), j / ph)


def sticker(q):
    i, j, pw, ph = q['i'], q['j'], q['pw'], q['ph']
    if (i in (0, pw - 1)) and (j in (0, ph - 1)):
        return None
    return INK if abs(i - pw / 2) + abs(j - ph / 2) < 2 else CYAN


def grille(q):
    return P.add((38, 35, 50), -16 if q['j'] % 2 == 0 and q['face'] in ('north', 'south', 'east', 'west', 'up') else 0)


# ---------- 받침과 몸통
box('plinth', (-10, 0, -7.5), (10, 1.5, 6.5), side_only(hazard))
box('cabinet', (-9.5, 1.5, -3), (9.5, 28, 6.5), BODY, only=('east', 'west', 'south', 'up'))

# ---------- 앞면: 진분홍 틀
box('frame_top', (-9.5, 25, -6.5), (9.5, 27, -3), PINKM)
box('frame_bottom', (-2.5, 7, -6.5), (8.5, 8.5, -3), PINKM)
box('stile_left', (8.5, 1.5, -6.5), (9.5, 25, -3), PINKM)
box('mullion', (-3.5, 7, -6.5), (-2.5, 25, -3), PINKM)
box('stile_right', (-9.5, 1.5, -6.5), (-8.9, 25, -5.5), PINKM)
box('lower_panel', (-2.5, 1.5, -5.5), (8.5, 7, -3), P.plates([(214, 52, 140), (222, 58, 148), (206, 48, 134)], seam=(150, 30, 98), pw=10, ph=11))

# ---------- 진열창 (고점)
# 넓은 빛 면은 7 이하: 게임의 ACES 톤매핑에서 세게 빛나는 넓은 면은 하얗게 바래서 색이 사라진다(가는 네온관만 15)
box('backlight', (-2.5, 8.5, -3.3), (8.5, 25, -3.0), backlight, glow=6, only=('north',))
palette = [YELLOW, (232, 60, 150), CYAN, (150, 240, 74), (255, 132, 44), (152, 96, 255), (238, 62, 72)]
for r, base in enumerate((8.5, 13.8, 19.1)):
    box('shelf_%d' % r, (-2.5, base, -5.3), (8.5, base + 0.6, -3.3), DARK)
    box('price_%d' % r, (-2.4, base + 0.05, -5.42), (8.4, base + 0.55, -5.3), price, glow=5, only=('north',))
    for k in range(5):
        x = 7.0 - k * 2.0
        col = palette[(r * 2 + k * 3) % len(palette)]
        box('can_%d_%d' % (r, k), (x - 0.75, base + 0.6, -5.0), (x + 0.75, base + 3.8, -3.6), can(col), glow=3)
box('glass_sheen', (-2.5, 8.5, -6.0), (8.5, 25, -6.0), sheen, glow=4, only=('north',))

# ---------- 꺼내는 곳
box('slot', (0, 2.2, -5.6), (7.4, 5.8, -5.5), lambda q: INK)
box('flap', (0.3, 2.6, -6.0), (7.1, 5.6, -5.7), P.metal((58, 54, 76)), rot=(22.5, 0, 0), origin=(3.7, 5.6, -5.85))

# ---------- 오른쪽 조작판
box('control', (-9.5, 1.5, -5.5), (-3.5, 25, -3), P.plain((50, 48, 68), edge=(14, -18)), only=('north', 'west', 'up'))
box('screen', (-8.4, 20.6, -5.8), (-4.6, 23.8, -5.5), screen, glow=7)
keys = [(x, y) for y in (18.2, 17.0, 15.8) for x in (-5.4, -6.6, -7.8)]
for n, (x, y) in enumerate(keys):
    col = (230, 70, 80) if n == 8 else ((90, 230, 120) if n == 6 else (188, 190, 206))
    box('key_%d' % n, (x - 0.45, y - 0.45, -5.82), (x + 0.45, y + 0.45, -5.5), P.metal(col, edge=(24, -30)), glow=4 if n in (6, 8) else 0)
box('card_slot', (-8.4, 13.2, -5.9), (-4.6, 14.4, -5.5), lambda q: INK if (q['face'] == 'north' and q['j'] == q['ph'] // 2) else DARK(q))
box('card_led', (-5.1, 12.4, -5.62), (-4.7, 12.8, -5.5), lambda q: (120, 255, 140), glow=15)
box('coin_return', (-7.6, 9.0, -5.6), (-5.4, 10.6, -5.5), lambda q: INK)
box('qr', (-8.6, 3.0, -5.6), (-4.4, 7.2, -5.5), qr)

# ---------- 간판과 네온
box('marquee', (-10, 27, -7), (10, 31, -2), marquee, glow=7, only=('north',))
box('marquee_shell', (-10, 27, -7), (10, 31, -2), DARK, only=('east', 'west', 'up', 'down'))
box('neon_under', (-9.5, 26.6, -7), (9.5, 27, -6.6), lambda q: P.add(PINK, 30), glow=15)
box('neon_edge', (9.6, 2, -6.6), (10.0, 27, -6.2), lambda q: P.add(CYAN, 20), glow=15)
box('neon_edge_r', (-10.0, 2, -6.6), (-9.6, 27, -6.2), lambda q: P.add(PINK, 30), glow=15)

# ---------- 지붕 위와 뒤 (곁물건)
box('vent', (-7, 28, 0.5), (1, 29.6, 5), grille)
box('antenna', (7.0, 28, 4.0), (7.4, 35, 4.4), DARK)
box('antenna_tip', (6.9, 35, 3.9), (7.5, 35.6, 4.5), lambda q: (255, 70, 70), glow=15)
box('cable', (6.0, 4, 6.5), (6.6, 28.2, 7.1), lambda q: P.add((34, 32, 40), 8 if q['i'] == 0 else 0), only=('south', 'east', 'west', 'up', 'down'))
# 옆면 라이트박스: 거리에서는 옆으로 비스듬히 보는 일이 많아서, 어두운 강판만 두면 밤에 검은 덩어리로 읽힌다
box('ad_east', (9.5, 9.5, -1.8), (9.75, 24.5, 5.2), poster, glow=3, only=('east',))
box('ad_west', (-9.75, 9.5, -1.8), (-9.5, 24.5, 5.2), ad_can, glow=3, only=('west',))
box('sticker', (9.5, 5, 1.5), (9.6, 8, 4.5), sticker, only=('east',))
box('dropped_can', (5.6, 1.5, -7.3), (8.6, 2.7, -6.0), can((238, 62, 72)), rot=(0, 22.5, 0))

if __name__ == '__main__':
    kit.save(m, 'vending_machine_gen.bbmodel')
