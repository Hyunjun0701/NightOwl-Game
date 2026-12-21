"""NightOwl 가로등 — 7 m 팔각 기둥, 팔은 -z 로 2.2 m, 등머리 아래가 빛난다. 조명(Light)은 C# Lamp() 가 단다.
실행: python Tools/models/street_lamp.py -> street_lamp_gen.bbmodel
읽혀야 하는 것: 어두운 강철 기둥 + 청록 LED 줄 + 세로 광고 깃발. 고점은 빛나는 등머리와 그 아래 감시 카메라.
"""
import kit
from kit import P, CYAN, DARK, octagon, hazard, poster

m = kit.model('street_lamp', density=1)
POLE = P.metal((46, 44, 60), edge=(20, -20))
CONC = P.plain((70, 68, 80), speck=0.05)


def box(*a, **kw):
    return kit.box(m, *a, **kw)


octagon(m, 'base', (0, 2.5, 0), 8, 5, lambda q: hazard(q) if q['face'] not in ('up', 'down') and q['wy'] > 3.5 else CONC(q))
octagon(m, 'pole', (0, 58, 0), 3, 106, POLE)
octagon(m, 'band_lo', (0, 20, 0), 3.8, 1.2, P.metal((150, 120, 80)))
octagon(m, 'band_hi', (0, 96, 0), 3.8, 1.2, P.metal((150, 120, 80)))
box('led', (-0.4, 10, -1.95), (0.4, 100, -1.55), lambda q: P.add(CYAN, 20), glow=12)
box('junction', (-2.5, 26, 1.5), (2.5, 34, 4.5), DARK)
box('junction_sticker', (-1.6, 29.5, 4.5), (1.6, 32.5, 4.6), poster, only=('south',))
box('flag_bracket_hi', (1.5, 86, -0.4), (11, 87, 0.4), DARK)
box('flag_bracket_lo', (1.5, 62, -0.4), (11, 63, 0.4), DARK)
box('flag', (2.5, 63, 0), (10.5, 86, 0), poster, glow=3, only=('north', 'south'))
box('arm', (-1, 110, -35), (1, 112, 0), POLE)
box('brace', (-0.6, 100, -16.8), (0.6, 101.5, 0), POLE, rot=(33.4, 0, 0), origin=(0, 100.75, 0))
box('head', (-6, 108, -40), (6, 111.5, -26), P.metal((52, 50, 66)), only=('north', 'south', 'east', 'west', 'up'))
box('lens', (-5, 107.6, -39), (5, 108, -27), lambda q: (255, 238, 208), glow=10, only=('down',))
box('head_neon', (-6, 109, -40.5), (6, 109.6, -40), lambda q: P.add(CYAN, 20), glow=15)
box('cable', (0.9, 60, 1.4), (1.4, 109, 1.9), lambda q: (30, 28, 36))
box('camera', (-1.2, 106, -20), (1.2, 108.5, -17), DARK)
box('camera_led', (-0.4, 106.6, -20.3), (0.4, 107.4, -20), lambda q: (255, 60, 60), glow=15)

if __name__ == '__main__':
    kit.save(m, 'street_lamp_gen.bbmodel')
