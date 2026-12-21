"""NightOwl 잡동사니 소품 — 무료 키트(Quaternius Sci-Fi MegaKit) 소품 자리를 그대로 이어받는 큐브 모델 6종.
실행: python Tools/models/clutter.py [crate barrel roof_fan floor_vent pipe_column railing] -> Assets/Art/Models/Props/<이름>_gen.bbmodel
크기와 원점은 바꿀 키트 모델의 경계 상자와 같다(NightOwlArenaBuilder.DumpKitBounds 로 잰 값). 그래서 C# Kit() 의 자리·회전·배율을
그대로 써도 같은 곳에 놓인다. 16칸 = 1 m, 앞 = -z.
  crate       Prop_Crate4(1.12 m 정육면체, 원점 가운데) / Prop_Crate3(1 m) — 쇠 모서리 화물 상자 + 스텐실 표 + 잠금 불
  barrel      Prop_Barrel_Large(높이 1.1 m, 반지름 0.26 m, 원점 바닥) — 팔각 드럼통 + 띠 둘 + 경고 표 + 녹물
  roof_fan    Prop_Fan_Small(1.68 × 0.44 × 1.68 m, 원점 바닥) — 옥상 환풍기: 네모 틀 + 격자 너머 날개 + 모터
  floor_vent  Prop_Vent_Big(2 × 0.07 × 0.98 m, 원점 윗면) — 납작한 바닥 환기구: 테 + 살
  pipe_column Column_Pipes(0.88 × 5 × 0.88 m, 원점 바닥) — 굵기가 다른 배관 셋 + 이음 테 + 밸브 + 분전함
  railing     Prop_Rail_2(길이 1.94 m 가 -z 로, 높이 0.86 m) — 노란 안전 난간 + 경고 발판
"""
import sys
import kit
from kit import P, DARK, hazard, octagon, YELLOW, INK, CYAN, PAPER

STEEL = P.metal((120, 126, 140))
DSTEEL = P.metal((58, 62, 74))


def crate():
    m = kit.model('crate', density=2)
    side = P.plates([(64, 84, 86), (68, 88, 90), (60, 80, 82), (72, 92, 94)], (40, 54, 56), pw=6, ph=34)

    def body(q):
        c = side(q)
        if q['face'] in ('north', 'south'):
            x, y = q['wx'], q['wy']
            if -6 < x < 1 and 0 < y < 6:                                     # 붙인 화물표
                return INK if (q['j'] % 3 == 0 and q['i'] % 5) else PAPER
            if -7.6 < y < -5.6:
                return hazard(q)
        if q['face'] in ('east', 'west') and -3 < q['wy'] < 3 and -5 < q['wz'] < 5:   # 스텐실 번호 자리
            return P.add(c, 26) if (q['i'] + q['j']) % 4 == 0 else c
        return c
    E, I = 8.96, 7.86
    kit.box(m, 'body', (-8.4, -8.4, -8.4), (8.4, 8.4, 8.4), body)
    for sy in (-1, 1):
        for sz in (-1, 1):
            y0, y1 = sorted((sy * I, sy * E))
            z0, z1 = sorted((sz * I, sz * E))
            kit.box(m, 'rail_x_%d%d' % (sy, sz), (-E, y0, z0), (E, y1, z1), DSTEEL)
            x0, x1 = sorted((sy * I, sy * E))
            kit.box(m, 'rail_z_%d%d' % (sy, sz), (x0, y0, -I), (x1, y1, I), DSTEEL)
            kit.box(m, 'post_%d%d' % (sy, sz), (x0, -I, z0), (x1, I, z1), DSTEEL)
    kit.box(m, 'lock', (2.5, -1.2, -8.9), (5.5, 1.8, -8.4), DSTEEL)
    kit.box(m, 'lock_led', (3.4, 0.4, -9.1), (4.6, 1.2, -8.9), lambda q: (80, 255, 140), glow=15)
    return m


def barrel():
    m = kit.model('barrel', density=2)
    red = P.plates([(150, 44, 38), (156, 48, 40), (144, 40, 36)], (110, 30, 28), pw=4, ph=40)

    def drum(q):
        c = red(q)
        x, y = q['wx'], q['wy']
        if q['face'] == 'north' and 7 < y < 11.5 and abs(x) < 2.4:            # 노란 경고 마름모
            return INK if abs(x) + abs(y - 9.25) < 1.2 else YELLOW
        if y < 9 and P.hsh(int(x * 2), 3, 7) < 0.25 and y > 9 - 8 * P.hsh(int(x * 2), 5, 9):   # 녹물
            return P.add((120, 60, 36), -10)
        return c
    octagon(m, 'drum', (0, 8.96, 0), 8.2, 17.4, drum)
    for k, y in enumerate((5.4, 12.2)):
        octagon(m, 'rib%d' % k, (0, y, 0), 8.8, 0.8, P.metal((118, 40, 36)))
    octagon(m, 'lid', (0, 17.5, 0), 8.6, 0.7, P.metal((128, 46, 40)))
    kit.box(m, 'bung', (1.2, 17.8, -2.2), (2.6, 18.2, -0.8), STEEL)
    return m


def roof_fan():
    m = kit.model('roof_fan', density=2)
    E = 13.44

    def grille(q):
        if q['face'] != 'up':
            return DARK(q)
        x, z = q['wx'], q['wz']
        if int(x * 2) % 3 == 0 or int(z * 2) % 3 == 0:
            return (120, 124, 136)                                          # 격자 살
        import math
        a = math.atan2(z, x)
        r = (x * x + z * z) ** 0.5
        if 2.2 < r < 11 and int((a + 3.2) * 4 / 3.1416) % 2 == 0:            # 격자 너머 날개
            return (84, 88, 98)
        return (26, 26, 32)
    kit.box(m, 'base', (-E, -0.8, -E), (E, 1.2, E), DSTEEL)
    for s in (-1, 1):
        a, b = sorted((s * (E - 1.2), s * E))
        kit.box(m, 'wall_x%d' % s, (a, 1.2, -E), (b, 5.6, E), kit.BODY)
        kit.box(m, 'wall_z%d' % s, (-E + 1.2, 1.2, a), (E - 1.2, 5.6, b), kit.BODY)
    kit.box(m, 'grille', (-E + 1.2, 5.0, -E + 1.2), (E - 1.2, 5.4, E - 1.2), grille)
    kit.box(m, 'hub', (-1.6, 5.4, -1.6), (1.6, 6.24, 1.6), STEEL)
    kit.box(m, 'label', (-4, 2.6, -E - 0.1), (4, 4.2, -E), lambda q: CYAN if q['i'] < 2 else (220, 224, 230), glow=4)
    return m


def floor_vent():
    m = kit.model('floor_vent', density=2)
    kit.box(m, 'frame', (-16, -1.12, -7.8), (16, -0.5, 7.8), DSTEEL)
    for k in range(7):
        z = -6.3 + k * 2.1
        kit.box(m, 'slat%d' % k, (-14.6, -0.5, z - 0.6), (14.6, 0, z + 0.6), STEEL)
    return m


def pipe_column():
    m = kit.model('pipe_column', density=1)
    big = P.metal((96, 104, 112))
    gas = P.metal((214, 170, 50))
    octagon(m, 'pipe_big', (-2.0, 40, -1.0), 5.0, 80, big)
    octagon(m, 'pipe_gas', (3.6, 40, 2.6), 2.8, 80, gas)
    octagon(m, 'pipe_thin', (4.2, 40, -4.4), 1.6, 80, DSTEEL)
    for k, y in enumerate((6, 32, 58)):
        octagon(m, 'flange%d' % k, (-2.0, y, -1.0), 5.8, 1.2, P.metal((70, 76, 86)))
    for k, y in enumerate((18, 44, 70)):
        kit.box(m, 'bracket%d' % k, (-5.2, y, -5.6), (5.6, y + 1.2, -4.2 + 0.5), DSTEEL)
    kit.box(m, 'valve_stem', (-2.6, 26, -4.4), (-1.4, 27.2, -3.4), DSTEEL)
    kit.box(m, 'valve', (-4.4, 24.8, -5.2), (0.4, 28.4, -4.4), lambda q: (200, 40, 40) if (q['i'] + q['j']) % 5 else (240, 90, 80))
    kit.box(m, 'box', (1.0, 46, -7.0), (6.8, 56, -4.6), kit.BODY)
    kit.box(m, 'box_led', (4.6, 53.4, -7.2), (5.8, 54.6, -7.0), lambda q: (255, 70, 60), glow=15)
    kit.box(m, 'box_tag', (1.8, 47.4, -7.1), (5.8, 49, -7.0), hazard)
    return m


def railing():
    m = kit.model('railing', density=2)
    rail = P.metal((226, 182, 46))
    for k, z in enumerate((-1.0, -15.5, -30.0)):
        kit.box(m, 'post%d' % k, (-0.5, 0, z - 0.5), (0.6, 12.8, z + 0.5), DSTEEL)
    kit.box(m, 'top', (-0.6, 12.8, -31.5), (0.7, 13.8, -0.5), rail)
    kit.box(m, 'mid', (-0.4, 7.0, -31.0), (0.5, 7.8, -1.0), rail)
    kit.box(m, 'toe', (-0.3, 0, -31.0), (0.4, 2.0, -1.0), hazard)
    return m


BUILD = {'crate': crate, 'barrel': barrel, 'roof_fan': roof_fan, 'floor_vent': floor_vent, 'pipe_column': pipe_column, 'railing': railing}

if __name__ == '__main__':
    for name, build in BUILD.items():
        if len(sys.argv) < 2 or name in sys.argv[1:]:
            kit.save(build(), name + '_gen.bbmodel')
