"""NightOwl 종이 등불 (색 3종, C# LanternColors 순서: 진주황, 빨강, 호박색). 원점이 등불 한가운데(줄에 매다는 자리 아래 0.28 m).
실행: python Tools/models/lantern.py -> lantern_gen_0..2.bbmodel. 지름 0.3 m, 살대 줄이 있는 팔각 종이 등 + 검은 뚜껑 + 붉은 술.
"""
import kit
from kit import DARK, octagon

COLORS = [(255, 107, 31), (255, 56, 20), (255, 158, 51)]

if __name__ == '__main__':
    for k, col in enumerate(COLORS):
        m = kit.model('lantern_%d' % k, density=2, tex=128)
        octagon(m, 'body', (0, 0, 0), 4.8, 5.4, kit.paper(col), glow=6)
        octagon(m, 'cap_top', (0, 3.05, 0), 3.2, 0.7, DARK)
        octagon(m, 'cap_bot', (0, -3.05, 0), 3.2, 0.7, DARK)
        kit.box(m, 'hook', (-0.3, 3.4, -0.3), (0.3, 4.5, 0.3), DARK)
        kit.box(m, 'tassel', (-0.4, -6.6, -0.4), (0.4, -3.4, 0.4), lambda q: (200, 40, 48))
        kit.save(m, 'lantern_gen_%d.bbmodel' % k)
