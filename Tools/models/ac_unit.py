"""NightOwl 벽걸이 실외기 — 1 × 0.8 × 0.7 m, 원점이 몸통 한가운데, 앞(-z)에 팬, 뒤(+z)가 벽.
실행: python Tools/models/ac_unit.py -> ac_unit_gen.bbmodel
읽혀야 하는 것: 바랜 베이지 케이스 + 팬 그릴. 고점은 팬(동심원 그릴 너머 날개)과 아래로 번진 물때.
"""
import math
import kit
from kit import P, DARK

m = kit.model('ac_unit', density=2)
CASE = P.tint(P.plates([(198, 192, 178), (190, 184, 170), (204, 198, 184), (186, 180, 168)], seam=(150, 144, 132), pw=16, ph=14),
              P.soft_box((-8, -6.4, -6), (8, -3.6, 6), feather=3), colour=(96, 88, 80))
COPPER = P.metal((176, 102, 62))


def box(*a, **kw):
    return kit.box(m, *a, **kw)


def casing(q):
    c = CASE(q)
    if q['face'] in ('east', 'west') and q['j'] % 3 == 1 and 2 < q['i'] < q['pw'] - 2:       # 옆 통풍구
        return P.add(c, -60)
    return c


def grille(q):
    if q['face'] != 'north':
        return DARK(q)
    x, y = q['wx'] - 1.0, q['wy']
    r = math.hypot(x, y) * q['d']
    if r > 9.2:
        return (150, 146, 140)
    if r < 6.5 and int(math.atan2(y, x) * 3 / math.pi + 6) % 2 == 0 and r > 1.5:        # 그릴 너머 팬 날개
        return (120, 120, 128) if int(r) % 2 else (96, 96, 104)
    return (62, 60, 66) if int(r) % 2 == 0 else (34, 32, 38)


box('case', (-8, -6.4, -5.6), (8, 6.4, 5.6), casing, only=('north', 'east', 'west', 'up', 'down'))
box('grille', (-4, -5, -6.2), (6, 5, -5.6), grille)
box('grille_45', (-3.15, -4.15, -6.18), (5.15, 4.15, -5.62), grille, rot=(0, 0, 45), origin=(1, 0, -5.9))
box('hub', (0.4, -0.6, -6.5), (1.6, 0.6, -6.2), P.metal((170, 170, 176)))
box('label', (-7.2, 2, -5.7), (-5, 5, -5.6), lambda q: (40, 90, 200) if q['j'] in (0, 1) else (236, 232, 224), only=('north',))
box('led', (-6.6, -4.4, -5.75), (-6, -3.8, -5.6), lambda q: (90, 255, 120), glow=15)
box('pipe_a', (-11, -3, 2.5), (-8, -2, 3.5), COPPER)
box('pipe_a2', (-11.5, -3, 3.5), (-10.5, -2, 5.6), COPPER)
box('pipe_b', (-11, -1, 2.6), (-8, 0.4, 4.0), lambda q: (220, 214, 200))
box('pipe_b2', (-12.6, -1, 2.6), (-11, 0.4, 5.6), lambda q: (214, 208, 194))
box('hose', (6, -9.5, -1), (6.6, -6.4, -0.4), lambda q: (40, 40, 44))
box('bracket', (-7, -7.2, -5), (7, -6.4, 5.6), DARK)
box('strut_l', (5.5, -11, 4.8), (6.3, -7.2, 5.6), DARK)
box('strut_r', (-6.3, -11, 4.8), (-5.5, -7.2, 5.6), DARK)

if __name__ == '__main__':
    kit.save(m, 'ac_unit_gen.bbmodel')
