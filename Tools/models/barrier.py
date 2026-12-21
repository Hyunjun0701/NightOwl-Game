"""NightOwl 콘크리트 바리케이드 — 긴 축이 z, 3.5 m × 0.7 m × 1.2 m. C# Jersey() 가 상자 크기에 맞춰 늘인다.
실행: python Tools/models/barrier.py -> barrier_gen.bbmodel
읽혀야 하는 것: 3단 콘크리트 + 위쪽 경고 줄무늬. 고점은 옆면의 분홍 낙서와 반사판, 위의 녹슨 철근 고리.
"""
import kit
from kit import P, INK, PINK, CYAN, hazard

m = kit.model('barrier', density=1)
CONC = P.plain((132, 128, 126), amp=6, edge=(10, -14), speck=0.06)
RUST = P.metal((120, 70, 50), edge=(20, -20))


def box(*a, **kw):
    return kit.box(m, *a, **kw)


def concrete(q):
    c = CONC(q)
    a, b = int(q['wz'] * q['d'] + 1000), int(q['wy'] * q['d'] + 1000)
    if q['face'] in ('east', 'west') and (a + b * 2) % 23 == 0 and P.hsh(a // 4, b // 4, 7) > 0.55:   # 금
        return P.add(c, -42)
    return c


def upper(q):
    if q['face'] in ('east', 'west') and q['wy'] > 15.5:
        return hazard(q)
    if q['face'] == 'east' and 8 <= q['wy'] <= 14.5 and -20 <= q['wz'] <= 8:                          # 낙서: 거품 글자 넷
        for k in range(4):
            cx = -16 + k * 6.5
            r = (q['wz'] - cx) ** 2 / 9 + (q['wy'] - 11.2) ** 2 / 5
            if r < 0.7:
                return P.add(PINK, 20)
            if r < 1.2:
                return INK
        if abs(q['wy'] - 8.6) < 0.5:
            return CYAN
    return concrete(q)


box('base', (-5.6, 0, -28), (5.6, 3, 28), concrete)
box('mid', (-4.2, 3, -28), (4.2, 7, 28), concrete)
box('top', (-2.6, 7, -28), (2.6, 19, 28), upper)
for s in (1, -1):                                       # 단 모서리를 45도 막대로 깎는다
    box('chamfer_lo_%d' % s, (s * 4.9 - 0.8, 2.2, -27.9), (s * 4.9 + 0.8, 3.8, 27.9), concrete, rot=(0, 0, 45), origin=(s * 4.9, 3, 0))
    box('chamfer_hi_%d' % s, (s * 3.4 - 0.8, 6.2, -27.9), (s * 3.4 + 0.8, 7.8, 27.9), concrete, rot=(0, 0, 45), origin=(s * 3.4, 7, 0))
    for n, z in enumerate((-20, -6, 8, 22)):
        box('reflector_%d_%d' % (s, n), (s * 4.25 - 0.1, 4.2, z - 1), (s * 4.25 + 0.1, 5.8, z + 1), lambda q: (255, 170, 40), glow=5)
for n, z in enumerate((-18, 18)):
    box('rebar_a_%d' % n, (-1.4, 19, z - 0.25), (-0.9, 21.5, z + 0.25), RUST)
    box('rebar_b_%d' % n, (0.9, 19, z - 0.25), (1.4, 21.5, z + 0.25), RUST)
    box('rebar_t_%d' % n, (-1.4, 21.5, z - 0.25), (1.4, 22, z + 0.25), RUST)

if __name__ == '__main__':
    kit.save(m, 'barrier_gen.bbmodel')
