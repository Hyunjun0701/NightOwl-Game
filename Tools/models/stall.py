"""NightOwl 포장마차 노점 (색 4종) — 애니메이션 사이버펑크 밤시장.
실행: python Tools/models/stall.py -> stall_gen_0..3.bbmodel (색은 C# StallColors 순서: 빨강, 청록, 분홍, 주황)
꼭대기 간판(글자)과 조명은 C# Stall() 이 단다. 여기는 그 아래의 몸체. 폭 3.6 m 카운터, 앞(-z)이 손님 쪽.
읽혀야 하는 것: 색 슬랫 앞판 + 따뜻한 나무 카운터 + 줄무늬 차양과 남색 노렌. 고점은 김 나는 냄비와 빛나는 메뉴판.
"""
import math
import kit
from kit import P, INK, PAPER, YELLOW, DARK, octagon

ACCENTS = [(255, 64, 51), (51, 230, 255), (255, 77, 204), (255, 166, 38)]
WOOD = P.wood((150, 98, 60), along='x')
BACK = P.plates([(42, 40, 58), (46, 43, 62), (39, 37, 54)], seam=(28, 26, 40), pw=12, ph=12)


def steam(q):
    i, j, pw, ph = q['i'], q['j'], q['pw'], q['ph']
    for base, phase in ((pw * 0.35, 0.0), (pw * 0.68, 1.7)):
        x = base + math.sin(j * 0.55 + phase) * 1.3
        if abs(i - x) < 0.8 and P.hsh(i, j, 3) > 1 - (j / ph) * 0.95:     # 아래는 짙고 위로 갈수록 흩어진다
            return (236, 242, 250)
    return None


def bowl(q):
    if q['face'] == 'up':
        return PAPER
    return PAPER if q['j'] == 0 else (196, 40, 48)


def cat_face(q):
    i, j, pw = q['i'], q['j'], q['pw']
    if q['face'] == 'north' and j == 2 and i in (1, pw - 2):
        return INK
    if q['face'] == 'north' and j == 3 and i in (pw // 2 - 1, pw // 2):
        return (230, 90, 100)
    return (244, 240, 232)


def build(k, acc):
    m = kit.model('stall_%d' % k, density=1)

    def box(*a, **kw):
        return kit.box(m, *a, **kw)

    seam = tuple(int(c * 0.55) for c in acc)
    slats = P.plates([acc, P.add(acc, -14), P.add(acc, -26), P.add(acc, 8)], seam=seam, pw=6, ph=40)

    def awning(q):
        c = acc if int(q['wx'] * q['d'] + 1000) // 8 % 2 == 0 else PAPER
        return P.add(c, {'up': 6, 'down': -34}.get(q['face'], -12))

    def valance(q):
        i, j, ph = q['i'], q['j'], q['ph']
        if j >= ph - 1 and i % 8 in (0, 7):                                  # 물결 끝단
            return None
        return PAPER if j == 0 else P.add(acc, -10 if j > ph // 2 else 0)

    def noren(q):
        i, j, pw, ph = q['i'], q['j'], q['pw'], q['ph']
        if j >= 2 and i % 10 == 9:                                          # 천 자락 사이 틈
            return None
        if (i - pw / 2) ** 2 + (j - ph * 0.5) ** 2 < 7:
            return PAPER
        return P.add(acc, -20) if j >= ph - 1 else (40, 42, 104)

    def menu(q):
        i, j, pw, ph = q['i'], q['j'], q['pw'], q['ph']
        if i in (0, pw - 1) or j in (0, ph - 1):
            return acc
        if j % 3 == 2:
            if 2 <= i <= 4:
                return YELLOW if (j // 3) % 2 == 0 else acc
            if 6 <= i < int(pw * 0.62) and P.hsh(i // 2, j, 4) > 0.25:
                return PAPER
            if pw - 8 <= i <= pw - 3:
                return YELLOW
        return (30, 24, 40)

    # 카운터
    box('kick', (-28, 0, -8.4), (28, 1.5, 6), DARK)
    box('counter', (-28, 1.5, -8), (28, 15, 6), kit.side_only(slats), only=('north', 'east', 'west'))
    box('counter_top', (-29.5, 15, -10.5), (29.5, 17, 7), WOOD)
    # 카운터 위: 고점(김 나는 냄비), 그릇, 병, 마네키네코
    octagon(m, 'pot', (15, 21, -2), 7, 8, P.metal((150, 156, 170)))
    octagon(m, 'pot_rim', (15, 25.3, -2), 7.6, 0.6, P.metal((110, 116, 130)))
    box('steam', (11.5, 26, -2), (18.5, 38, -2), steam, glow=3, only=('north', 'south'))
    box('steam_x', (15, 26, -5.5), (15, 38, 1.5), steam, glow=3, only=('east', 'west'))
    for n in range(3):
        box('bowl_%d' % n, (0.4 + n * 0.3, 17 + n * 1.6, -4), (6 - n * 0.3, 18.5 + n * 1.6, 2), bowl)
    for n, glass in enumerate(((60, 150, 80), (196, 120, 40), (150, 190, 210))):
        x = -13 + n * 2.4
        box('bottle_%d' % n, (x, 17, -1), (x + 1.4, 24, 0.4), P.metal(glass, edge=(30, -20)))
        box('bottle_cap_%d' % n, (x + 0.3, 24, -0.7), (x + 1.1, 25, 0.1), DARK)
    box('cat_body', (-25, 17, -3), (-20, 22, 1), lambda q: (244, 240, 232) if q['j'] != 0 else (220, 60, 60))
    box('cat_head', (-25.5, 22, -3.5), (-19.5, 26.5, 1.5), cat_face)
    box('cat_ear_l', (-20.5, 26.5, -2.5), (-19.5, 28, -1), lambda q: (244, 240, 232))
    box('cat_ear_r', (-25.5, 26.5, -2.5), (-24.5, 28, -1), lambda q: (244, 240, 232))
    box('cat_paw', (-26.5, 22, -2.5), (-25, 27, -1), lambda q: (244, 240, 232))
    # 뒤 선반과 메뉴판
    box('back', (-27, 0, 14), (27, 44, 20), BACK, only=('north', 'east', 'west', 'up', 'south'))
    box('menu', (-20, 25, 13.4), (20, 36, 14), menu, glow=6, only=('north',))
    box('ledge', (-26, 19, 10), (26, 20, 14), WOOD)
    for n, x in enumerate((-20, -12, 8, 16)):
        box('jar_%d' % n, (x, 20, 11), (x + 3, 24, 13), P.metal(((200, 120, 60), (120, 180, 90), (220, 200, 120), (180, 80, 80))[n], edge=(26, -20)))
    # 기둥과 차양
    box('post_l', (26.4, 17, -9.6), (28, 44, -8), DARK)
    box('post_r', (-28, 17, -9.6), (-26.4, 44, -8), DARK)
    box('canopy', (-33.6, 44.5, -21), (33.6, 46, 17), awning, rot=(-12, 0, 0), origin=(0, 45.25, -2))
    box('valance', (-33.6, 37.6, -21.2), (33.6, 41, -21.2), valance, only=('north', 'south'))
    box('neon', (-33, 40.4, -21.8), (33, 41.2, -21.3), lambda q: P.add(acc, 30), glow=15)
    box('noren', (-25, 31, -20.4), (25, 39.5, -20.4), noren, only=('north', 'south'))
    for n in range(5):
        x = -20 + n * 10
        box('bulb_%d' % n, (x - 0.8, 34, -16.8), (x + 0.8, 35.8, -15.2), lambda q: (255, 214, 140), glow=10)
        box('wire_%d' % n, (x - 0.15, 35.8, -16.15), (x + 0.15, 42.2, -15.85), lambda q: INK)
    # 의자 둘, 기둥에 매단 등불
    for n, x in enumerate((16, -16)):
        octagon(m, 'seat_%d' % n, (x, 11, -18), 6, 1.6, P.metal((200, 48, 56), edge=(24, -26)))
        box('leg_%d' % n, (x - 0.6, 0, -18.6), (x + 0.6, 10.2, -17.4), DARK)
        octagon(m, 'foot_%d' % n, (x, 3, -18), 4.4, 0.5, DARK)
    octagon(m, 'chochin', (30.6, 35, -8.8), 4.4, 5.6, kit.paper((236, 72, 40)), glow=6)
    box('chochin_hook', (30.3, 37.8, -9.1), (30.9, 40, -8.5), DARK)
    box('chochin_arm', (28, 39.4, -9.1), (30.9, 40, -8.5), DARK)
    kit.save(m, 'stall_gen_%d.bbmodel' % k)


if __name__ == '__main__':
    for k, acc in enumerate(ACCENTS):
        build(k, acc)
