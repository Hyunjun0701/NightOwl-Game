"""NightOwl 주인공급 구조물 — 중앙 반응로 둘레, 반응로 단말기, HQ 콘솔, 바깥 게이트 방폭문(왼쪽·오른쪽).
실행: python Tools/models/landmarks.py [이름...] -> Assets/Art/Models/Props/Landmarks/<이름>.bbmodel
게임 코드가 이름으로 찾는 것(빛나는 코어 원기둥 'Steam Arc Core' — 맞으면 빨갛게 번쩍인다, 유리관, 충돌체, 'Blast Door L/R')은 C# 이 그대로 두고,
이 모델은 그 둘레의 겉모습만 맡는다. 16칸 = 1 m, 앞이 -z, 보는 사람 기준 왼쪽 = +x(게임에서는 x 가 뒤집힌다).
"""
import math
import kit
from kit import P, INK, PINK, YELLOW, CYAN, PAPER, DARK, octagon

GUN = P.plates([(52, 54, 66), (56, 58, 70), (48, 50, 62), (60, 62, 74), (54, 56, 68)], seam=(32, 34, 44), pw=12, ph=10, rivet=(120, 124, 140))
BRASS = P.engraved((200, 152, 72))
CHROME = P.metal((176, 182, 196))
MAGENTA = (255, 70, 190)


def ring(m, name, cy, r, t, h, painter, n=8, glow=0, phase=0.0):
    """n 조각 고리: r 는 조각 가운데까지의 거리, t 는 두께(바깥쪽으로), h 는 높이."""
    w = 2 * r * math.tan(math.pi / n)
    for k in range(n):
        kit.box(m, '%s_%d' % (name, k), (-w / 2, cy - h / 2, r - t / 2), (w / 2, cy + h / 2, r + t / 2), painter, glow,
                rot=(0, 360.0 / n * k + phase, 0), origin=(0, cy, 0))


def radial(m, name, a, lo, hi, painter, glow=0, **kw):
    """+z 쪽에 그린 상자를 원점 축으로 a 도 돌린다(둘레에 같은 것을 늘어놓을 때)."""
    kit.box(m, name, lo, hi, painter, glow, rot=(0, a, 0), origin=(0, (lo[1] + hi[1]) / 2, 0), **kw)


def ui_screen(kind):
    """단말기 화면: 0 파형과 막대, 1 지도와 경로, 2 상태 막대. 글자 대신 도형만 쓴다."""
    def f(q):
        i, j, pw, ph = q['i'], q['j'], q['pw'], q['ph']
        if i in (0, pw - 1) or j in (0, ph - 1):
            return (20, 24, 36)
        bg = (14, 22, 44)
        if kind == 0:
            y = ph * 0.42 + math.sin(i * 0.55) * ph * 0.2 * math.sin(i * 0.08 + 0.6)
            if abs(j - y) < 0.8:
                return (90, 240, 255)
            if j > ph * 0.7 and i % 4 and j > ph - 2 - (ph * 0.28) * P.hsh(i // 4, 1, 3):
                return (255, 90, 190)
            return (24, 46, 70) if j % 6 == 0 else bg
        if kind == 1:
            if abs(j - (ph * 0.75 - i * 0.45)) < 0.7 and i > 2:
                return (255, 210, 80)
            d = math.hypot(i - pw * 0.72, j - ph * 0.3)
            if 2.2 < d < 3.4:
                return (255, 70, 110)
            return (26, 56, 80) if i % 6 == 0 or j % 6 == 0 else bg
        r = j // 4
        if j % 4 in (1, 2) and 2 < i < pw * (0.25 + 0.65 * P.hsh(r, 1, 7)):
            return (90, 240, 255) if r % 3 else (120, 255, 140)
        return bg
    return f


def keys(q):
    if q['face'] != 'up':
        return (40, 42, 52)
    return (30, 32, 40) if q['i'] % 3 == 2 or q['j'] % 3 == 2 else ((120, 220, 236) if (q['i'] // 3 + q['j'] // 3) % 7 == 0 else (150, 156, 170))


# ---------------------------------------------------------------- 반응로 (원점 = 받침대 윗면 가운데, 빛나는 코어는 반지름 1.6 m = 25.6칸)
def reactor():
    m = kit.model('reactor', density=1, tex=1024)            # 9 m 높이라 1칸 1텍셀로도 360p 화면 픽셀보다 촘촘하다

    def floor_ring(q):
        if q['face'] == 'up' and math.hypot(q['wx'], q['wz']) > 66:
            return kit.hazard({**q, 'i': q['i'] // 2, 'j': q['j'] // 2, 'ph': 99})
        return GUN(q)
    no_down = ('up', 'north', 'south', 'east', 'west')        # 받침대 위에 놓인 단: 아랫면은 안 보인다
    octagon(m, 'floor', (0, 0.3, 0), 150, 0.6, floor_ring, only=no_down, density=1)

    def tier1(q):
        if q['face'] not in ('up', 'down') and q['wy'] < 2.6:
            return kit.hazard(q)
        return GUN(q)
    octagon(m, 'tier1', (0, 3.6, 0), 112, 6, tier1, only=no_down, density=1)
    octagon(m, 'tier2', (0, 10, 0), 92, 7, GUN, only=no_down)
    octagon(m, 'tier3', (0, 15.5, 0), 72, 4, BRASS, only=no_down)
    for k in range(8):                                       # 2단 둘레의 빛나는 통풍구
        radial(m, 'vent_%d' % k, k * 45, (-6, 8.5, 45.8), (6, 11.5, 46.6), lambda q: (90, 240, 255) if q['j'] % 2 == 0 else (40, 150, 180), 10)
    for k in range(4):                                       # 단말기로 가는 바닥 배관과 황동 죔쇠
        a = 45 + 90 * k
        radial(m, 'pipe_%d' % k, a, (-3, 0.6, 56), (3, 6.6, 112), GUN)
        for c in range(4):
            z = 64 + c * 13
            radial(m, 'clamp_%d_%d' % (k, c), a, (-3.6, 0.6, z), (3.6, 7.2, z + 2), BRASS)
    # 코일: 빛나는 코어를 감은 황동 띠
    for c in range(6):
        ring(m, 'coil_%d' % c, 26 + c * 14, 28.5, 3, 2.5, BRASS)
    # 케이지: 칼라 둘, 모서리 기둥 여덟, 기둥 안쪽의 분홍 네온
    for c, y in enumerate((40, 82)):
        ring(m, 'collar_%d' % c, y, 44, 5, 4, GUN)
        ring(m, 'collar_trim_%d' % c, y + 2.5, 44, 5.6, 1, BRASS)
    for k in range(8):
        a = 22.5 + 45 * k
        radial(m, 'rib_%d' % k, a, (-2.5, 17.5, 41.5), (2.5, 112, 46.5), GUN)
        radial(m, 'rib_neon_%d' % k, a, (-0.6, 20, 40.7), (0.6, 109, 41.5), lambda q: MAGENTA, 12)

    def bolt(q):
        """코어에서 케이지로 튀는 번개 셋: 지그재그 한 줄(흰 심 + 청록 테), 나머지는 투명."""
        i, j, pw, ph = q['i'], q['j'], q['pw'], q['ph']
        for k in range(3):
            row = ph * (0.18 + 0.3 * k) + 3 * (abs((i / 4 + k * 1.7) % 2 - 1) * 2 - 1) + (P.hsh(i // 3, k, 5) - 0.5) * 2
            d = abs(j - row)
            if d < 0.9:
                return (230, 255, 255)
            if d < 1.9:
                return (80, 230, 255)
        return None
    for k in range(4):
        radial(m, 'arc_%d' % k, k * 90, (0, 30, 27), (0, 100, 41), bolt, 15, only=('east', 'west'), density=2)
    # 덮개: 세 단으로 좁아지고 맨 위에 빛나는 방출구, 둘레에 왕관 지느러미
    octagon(m, 'cap1', (0, 115, 0), 84, 6, GUN)
    octagon(m, 'cap2', (0, 121, 0), 66, 6, BRASS)
    octagon(m, 'cap3', (0, 127, 0), 44, 6, GUN)
    octagon(m, 'emitter', (0, 134, 0), 18, 8, lambda q: (220, 255, 255) if q['j'] % 3 else (90, 240, 255), glow=15)
    for k in range(8):
        a = k * 45
        radial(m, 'fin_%d' % k, a, (-1, 118, 26), (1, 138, 42), GUN)
        radial(m, 'fin_tip_%d' % k, a, (-1.3, 135, 38), (1.3, 140, 43), lambda q, k=k: (90, 240, 255) if k % 2 else MAGENTA, 15)
    kit.save(m, 'Landmarks/reactor.bbmodel')


def reactor_terminal():
    """반응로 둘레의 서서 쓰는 단말기(1.4 m 폭): 받침 + 기울인 자판 + 화면 + 경고 띠 + 뒤의 굵은 선."""
    m = kit.model('reactor_terminal', density=2, tex=512)
    kit.box(m, 'base', (-10, 0, -5), (10, 14, 6), lambda q: kit.hazard({**q, 'i': q['i'] // 2, 'j': q['j'] // 2}) if q['wy'] < 2.5 and q['face'] != 'up' else GUN(q))
    kit.box(m, 'desk', (-12, 14, -9), (12, 16, 6), keys, rot=(-18, 0, 0), origin=(0, 15, -1))
    kit.box(m, 'screen_frame', (-11.5, 17, 2), (11.5, 32, 5), GUN)
    kit.box(m, 'screen', (-10.5, 18, 1.8), (10.5, 31, 1.8), ui_screen(0), 6, only=('north',))
    kit.box(m, 'lamp', (-1.5, 32, 2.5), (1.5, 34, 4.5), lambda q: (255, 70, 60), 15)
    kit.box(m, 'cable', (-2, 0, 6), (2, 12, 10), DARK)
    kit.box(m, 'side_light_l', (10, 3, -5.2), (10.6, 13, -4.6), lambda q: (90, 240, 255), 12)
    kit.box(m, 'side_light_r', (-10.6, 3, -5.2), (-10, 13, -4.6), lambda q: (90, 240, 255), 12)
    kit.save(m, 'Landmarks/reactor_terminal.bbmodel')


def hq_console():
    """HQ 지휘 콘솔(3.6 m × 1.2 m): 책상 + 아래 청록 띠 + 자판 둘 + 모니터 셋(파형·지도·상태) + 머그컵과 메모지."""
    m = kit.model('hq_console', density=2, tex=512)
    kit.box(m, 'body', (-28.8, 0, -9.6), (28.8, 15, 9.6), GUN)
    kit.box(m, 'kick_neon', (-28, 1.2, -10.2), (28, 2, -9.6), lambda q: (90, 240, 255), 12, only=('north', 'up', 'down'))
    kit.box(m, 'top', (-29.4, 15, -10.4), (29.4, 17, 10), CHROME)
    for k, x in enumerate((-20, 6)):
        kit.box(m, 'keys_%d' % k, (x, 17, -8.5), (x + 14, 18, -3), keys)
    for k, (x0, x1, rot) in enumerate(((-10, 10, 0), (-28, -12, -22), (12, 28, 22))):
        cx = (x0 + x1) / 2
        kit.box(m, 'monitor_%d' % k, (x0, 19, 1), (x1, 31, 3), GUN, rot=(0, rot, 0), origin=(cx, 25, 2))
        kit.box(m, 'screen_%d' % k, (x0 + 1, 20, 0.8), (x1 - 1, 30, 0.8), ui_screen(k), 6, rot=(0, rot, 0), origin=(cx, 25, 2), only=('north',))
        kit.box(m, 'stand_%d' % k, (cx - 1, 17, 2), (cx + 1, 19, 4), DARK)
    kit.box(m, 'note_a', (-9.5, 27, 0.6), (-7, 29.5, 0.6), lambda q: (250, 226, 90), only=('north',))
    kit.box(m, 'note_b', (7.5, 21, 0.6), (9.5, 23, 0.6), lambda q: (255, 140, 190), only=('north',))
    octagon(m, 'mug', (22.5, 19, -6), 3, 4, lambda q: PINK if 18.4 < q['wy'] < 19.4 else PAPER)
    kit.box(m, 'mug_handle', (20.6, 18, -6.4), (21.2, 20, -5.6), lambda q: PAPER)
    kit.box(m, 'cables', (-20, 0, 9.6), (-14, 17, 12), DARK)
    kit.save(m, 'Landmarks/hq_console.bbmodel')


# ---------------------------------------------------------------- 방폭문 (한 짝 9 m × 13 m × 0.8 m, 원점 = 문짝 한가운데)
DIGITS = {
    '0': ('##.##', '#...#', '#...#', '#...#', '#...#', '#...#', '##.##'),
    '7': ('#####', '....#', '...#.', '..##.', '..#..', '.##..', '.#...'),
}


def blast_door(side):
    """side 'L'/'R'. 두 짝이 닫히면 가운데서 맞물림 이빨이 엇갈리고 '07'(7구역)이 하나로 읽힌다.
    맞닿는 쪽 x: L 은 -72, R 은 +72 (게임에서 x 가 뒤집혀 둘 다 문 한가운데 쪽이 된다)."""
    m = kit.model('blast_door_' + side, density=1, tex=1024)
    e = -1 if side == 'L' else 1                              # 맞닿는 쪽 부호
    plate = P.plates([(62, 66, 78), (66, 70, 82), (58, 62, 74), (70, 72, 86), (64, 68, 80)], seam=(34, 36, 46), pw=24, ph=16, rivet=(140, 146, 160))

    def dirt(q):
        s = max(0.0, 1 - (q['wy'] + 104) / 70) * 0.7                     # 아래에서 올라온 흙때
        col = math.floor(q['wx'])
        if P.hsh(col // 2, 3, 11) > 0.8 and q['wy'] < 40 - 60 * P.hsh(col // 2, 4, 13):
            s = max(s, 0.35)                                               # 녹물 줄
        return s if q['face'] == 'north' else 0.0
    rim = lambda q: 0.55 if q['face'] == 'north' and (abs(q['wx']) > 64 or abs(q['wy']) > 96) else 0.0   # 가장자리 어두운 테
    slab = P.tint(P.tint(plate, dirt, colour=(70, 52, 40)), rim, colour=(24, 24, 32))
    kit.box(m, 'slab', (-72, -104, -6.4), (72, 104, 6.4), slab)

    def chevron(q):
        k = (q['i'] * -e + q['j']) // 6 % 2
        return P.add(YELLOW if k == 0 else INK, -14 if q['j'] > q['ph'] - 2 else 0)
    kit.box(m, 'hazard', (-72, -100, -7.2), (72, -80, -6.4), chevron, only=('north', 'up', 'down', 'east', 'west'))
    for k, y in enumerate((-56, 4, 64)):                       # 가로 보강재: 리벳 박힌 굵은 띠
        kit.box(m, 'rib_%d' % k, (-70, y - 5, -11), (70, y + 5, -6.4), P.plates([(46, 48, 58), (50, 52, 62)], (30, 32, 40), pw=10, ph=10, rivet=(150, 156, 170)),
                only=('north', 'up', 'down', 'east', 'west'))
    for k in range(10):                                        # 맞물림 이빨: 한 짝은 짝수 칸, 다른 짝은 홀수 칸
        if (k % 2 == 0) != (side == 'L'):
            continue
        y0 = -100 + k * 20
        x0 = e * 72
        kit.box(m, 'tooth_%d' % k, (min(x0, x0 - e * 14), y0 + 1, -12), (max(x0, x0 - e * 14), y0 + 19, -6.4), lambda q: kit.hazard({**q, 'i': q['i'] // 2, 'j': q['j'] // 2}),
                only=('north', 'up', 'down', 'east', 'west'))
    kit.box(m, 'edge_neon', (min(e * 70.5, e * 72), -102, -7.4), (max(e * 70.5, e * 72), 102, -6.4), lambda q: (255, 50, 60), 12, only=('north', 'east', 'west'))
    digit = DIGITS['0' if side == 'L' else '7']

    def stencil(q):
        c, r = int(q['i'] * 5 / q['pw']), int(q['j'] * 7 / q['ph'])
        if digit[r][c] != '#':
            return None
        return P.add((226, 222, 206), -30 if P.hsh(q['i'] // 2, q['j'] // 2, 9) > 0.86 else 0)  # 벗겨진 자리
    xd = e * 38                                                # 잠금 바퀴(가장자리에서 30칸) 바깥: "0 ◉ 7"
    kit.box(m, 'number', (min(xd, xd - e * 33), 11, -6.6), (max(xd, xd - e * 33), 57, -6.6), stencil, only=('north',))   # 가운데·위 보강재 사이
    xo = -e * 58                                               # 바깥쪽(경첩 쪽): 유압 피스톤 둘 + 경고등
    for k, y in enumerate((-70, 30)):
        kit.box(m, 'piston_house_%d' % k, (xo - 5, y, -12), (xo + 5, y + 14, -6.4), GUN)
        octagon(m, 'piston_rod_%d' % k, (xo, y + 30, -9), 5, 32, CHROME)
    octagon(m, 'beacon', (xo, 94, -10), 8, 6, lambda q: (255, 90, 40) if q['j'] % 2 else (255, 150, 60), glow=15)
    kit.box(m, 'beacon_base', (xo - 5, 88, -14), (xo + 5, 91, -6.4), DARK)
    kit.box(m, 'slit', (-e * 10 - 10, 46, -6.6), (-e * 10 + 10, 52, -6.6), lambda q: (40, 120, 150) if q['j'] else (20, 40, 60), 3, only=('north',))

    def hub(q):
        """맞닿는 쪽에 반원 잠금 바퀴: 두 짝이 닫히면 원 하나가 된다. 노랑·검정 부채꼴 + 동심 테 + 볼트 + 가운데 붉은 줄."""
        x, y = abs(q['wx'] - e * 72), q['wy'] - 4
        r = math.hypot(x, y)
        if r > 30:
            return None
        if x < 1.2:
            return (255, 60, 60)
        if r > 27:
            return (36, 38, 48)
        if 22 < r < 25.5:
            return (200, 204, 214) if int(math.degrees(math.atan2(y, x)) + 90) % 30 < 6 else (90, 94, 108)
        if r > 12:
            return P.add(YELLOW if int((math.degrees(math.atan2(y, x)) + 90) // 30) % 2 else INK, -18 if r > 20 else 0)
        return (120, 124, 138) if r > 8 else (60, 62, 74)
    kit.box(m, 'hub', (min(e * 72, e * 42), -26, -12.4), (max(e * 72, e * 42), 34, -12.4), hub, only=('north',), density=2)
    for k in range(9):                                         # 위 가장자리 호박색 경고등 줄
        x = -64 + k * 16
        kit.box(m, 'top_light_%d' % k, (x - 2, 98, -9), (x + 2, 101, -6.4), lambda q: (255, 170, 50), 12)
    kit.save(m, 'Landmarks/blast_door_%s.bbmodel' % side)


BUILDS = {'reactor': reactor, 'reactor_terminal': reactor_terminal, 'hq_console': hq_console,
          'blast_door_L': lambda: blast_door('L'), 'blast_door_R': lambda: blast_door('R')}

if __name__ == '__main__':
    import sys
    for name, build in BUILDS.items():
        if len(sys.argv) < 2 or name in sys.argv[1:]:
            build()
