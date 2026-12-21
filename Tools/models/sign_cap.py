"""NightOwl 세로 간판(블레이드 사인)의 위·아래 마감 — 폭 2.56 m(41칸), 깊이 0.4 m, 원점이 간판 몸통과 닿는 면의 가운데.
C# BladeSign() 이 위에는 그대로, 아래에는 앞축으로 뒤집어 단다. 글자와 세로 네온 테두리는 C# 이 그대로 그린다.
실행: python Tools/models/sign_cap.py -> sign_cap_gen.bbmodel
"""
import kit
from kit import P, DARK

m = kit.model('sign_cap', density=2, tex=256)
HOUSING = P.plates([(48, 46, 62), (52, 50, 66), (45, 43, 58)], seam=(32, 30, 42), pw=10, ph=6, rivet=(120, 116, 140))


def box(*a, **kw):
    return kit.box(m, *a, **kw)


box('housing', (-20.5, 0.6, -3.2), (20.5, 3, 3.2), HOUSING)
box('lip', (-21, 0, -3.6), (21, 0.6, 3.6), DARK)
for n in range(6):
    x = -17.5 + n * 7
    for side, (z0, z1) in (('f', (-3.9, -3.2)), ('b', (3.2, 3.9))):
        box('bulb_%s%d' % (side, n), (x - 0.8, 1.1, z0), (x + 0.8, 2.5, z1), lambda q: (255, 214, 140), glow=10)
box('mast', (14, 3, -0.3), (14.6, 9, 0.3), DARK)
box('mast_tip', (13.9, 9, -0.4), (14.7, 9.8, 0.4), lambda q: (255, 60, 60), glow=15)
box('cable', (-12, 3, -0.4), (-11.4, 5.4, 0.4), lambda q: (30, 28, 36))
box('cable_top', (-12, 5.4, -0.4), (-6, 6, 0.4), lambda q: (30, 28, 36))

if __name__ == '__main__':
    kit.save(m, 'sign_cap_gen.bbmodel')
