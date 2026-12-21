"""NightOwl 사람형 큐브 캐릭터 — 요원 5종(agent_*)과 감염자 11종(zombie_*).
실행: python Tools/models/chars.py [이름...] -> Assets/Art/Models/Characters/<이름>.bbmodel
모두 UMC 몸(Tools/models/rigs/umc_Worker.json)의 T자세 위에 그린다: 앞 = Unity +Z(Blockbench 'south'), 캐릭터 왼쪽 = Unity -X.
요원은 Unity 가 같은 뼈 이름의 Ind_ 몸에 옮겨 단다(손은 Wrist 뼈로). 좌표는 Unity cm 로 적고 그릴 때 바꾼다.
한 칸(텍셀) = 100/48 cm(1칸에 3텍셀). 얼굴은 머리 앞면 15×15 칸에 칸 단위로 그린다.
감염자는 게임에서 불투명 감염 셰이더(테두리 빛·붉은 외곽선)를 입으니 투명 텍셀을 쓰지 않고, 빛나는 것(눈)은 작은 발광 큐브로 둔다.
"""
import math
import kit
from kit import P

R = kit.rig('umc_Worker')
S = 0.16                     # Unity cm -> Blockbench 칸
T = 100.0 / 48               # 텍셀 한 칸(cm)
FRONT, BACK = 'south', 'north'

# 머리 상자(칸 단위로 맞춤): 앞면 15×15 칸
HX0, HX1 = -7.5 * T, 7.5 * T
HY0, HY1 = 157.5, 157.5 + 15 * T
HZ0, HZ1 = 4.17 - 7 * T, 4.17 + 7 * T


def hexc(s):
    s = s.lstrip('#')
    return tuple(int(s[k:k + 2], 16) for k in (0, 2, 4))


def bbox(lo, hi):
    a = (-lo[0] * S, lo[1] * S, lo[2] * S)
    b = (-hi[0] * S, hi[1] * S, hi[2] * S)
    return tuple(min(a[k], b[k]) for k in range(3)), tuple(max(a[k], b[k]) for k in range(3))


def UQ(q):
    return (-q['wx'] / S, q['wy'] / S, q['wz'] / S)


def lit(c, q, amp=3, edge=10):
    """칸 결 + 큐브 가장자리 한 칸 어둡게 + 면 방향 명암. c 가 None 이면 투명."""
    if c is None:
        return None
    i, j, pw, ph = q['i'], q['j'], q['pw'], q['ph']
    d = {'up': 6, 'down': -16, FRONT: 0, BACK: -6, 'east': -3, 'west': -3}[q['face']]
    e = -edge if (i == 0 or j == 0 or i == pw - 1 or j == ph - 1) else 0
    return P.add(c, d + e + (P.hsh(i, j, q['seed']) - 0.5) * 2 * amp)


def flat(c, amp=3, edge=10):
    return lambda q: lit(c, q, amp, edge)


class Ch:
    """캐릭터 하나: 뼈 묶음 + 몸 + 장비. look(part, face, u, q) -> 색 이 몸 칠을 맡는다."""

    def __init__(self, name, look, bulk=1.0, zombie=False):
        self.name, self.look, self.bulk, self.zombie = name, look, bulk, zombie
        self.m = kit.model(name, density=3, tex=512)
        self.groups = {}

    def g(self, bone):
        if bone not in self.groups:
            self.groups[bone] = kit.part(self.m, R, bone)
        return self.groups[bone]

    def box(self, bone, name, lo, hi, painter, glow=0, only=None):
        a, b = bbox(lo, hi)
        kw = {'only': only} if only else {}
        return kit.box(self.m, name, a, b, painter, glow, group=self.g(bone), **kw)

    def seg(self, bone, name, p0, p1, w, t, painter, hint=(0, 0, -1), glow=0):
        """Unity cm 두 점을 잇는 상자(폭 w, 두께 t cm). hint 는 Blockbench 좌표 방향."""
        a = (-p0[0] * S, p0[1] * S, p0[2] * S)
        b = (-p1[0] * S, p1[1] * S, p1[2] * S)
        return kit.seg(self.m, name, a, b, w * S, t * S, painter, self.g(bone), hint=hint, glow=glow)

    def body_paint(self, part):
        return lambda q: lit(self.look(part, q['face'], UQ(q), q), q)

    def save(self):
        return kit.save_char(self.m, self.name + '.bbmodel')


# ---------------------------------------------------------------- 몸 틀 (Unity cm, T자세)
def body(ch, arms=True, legs=True, head=True, neck=True, hands=True, feet=True):
    k = ch.bulk
    w = lambda x: x * k
    box = lambda bone, part, lo, hi: ch.box(bone, part, lo, hi, ch.body_paint(part))
    box('Hips', 'pelvis', (-w(15.6), 85.4, -6.2), (w(15.6), 101, 14.6))
    box('Abdomen', 'waist', (-w(14.6), 100, -5.2), (w(14.6), 114.6, 13.5))
    box('Torso', 'belly', (-w(15.6), 113.5, -6.2), (w(15.6), 129.2, 14.6))
    box('Chest', 'chest', (-w(16.7), 128.1, -7.3), (w(16.7), 152.1, 15.6))
    if neck:
        box('Neck', 'neck', (-6.2, 149, -2.1), (6.2, 160.4, 10.4))
    if head:
        box('Head', 'head', (HX0, HY0, HZ0), (HX1, HY1, HZ1))
    for s, L in ((-1, 'L'), (1, 'R')):
        X = lambda a, b: (min(s * a, s * b), max(s * a, s * b))
        # arms stay on their joints (elbow 33.4, wrist 56.8); bulk only thickens them
        if arms:
            x0, x1 = X(14.6, 35.4)
            box('UpperArm.' + L, 'upper_arm', (x0, 143.2 - w(5.2), 6 - w(5.2)), (x1, 143.2 + w(5.2), 6 + w(5.2)))
            x0, x1 = X(33.3, 57.2)
            box('LowerArm.' + L, 'fore_arm', (x0, 143.2 - w(4.7), 6.6 - w(4.7)), (x1, 143.2 + w(4.7), 6.6 + w(4.7)))
        if hands:
            x0, x1 = X(55.4, 65.8)
            box('Hand.' + L, 'hand', (x0, 143.2 - w(5.2), 7.5 - w(5.0)), (x1, 143.2 + w(5.2), 7.5 + w(5.0)))
        if legs:
            x0, x1 = X(2.6, 16.1 * k)
            box('UpperLeg.' + L, 'thigh', (x0, 52, -2.1), (x1, 99, 12.5))
            x0, x1 = X(3.1, 15.6 * k)
            box('LowerLeg.' + L, 'shin', (x0, 8.3, -0.6), (x1, 54.1, 13.5))
        if feet:
            x0, x1 = X(2.1, 16.6 * k)
            box('Foot.' + L, 'boot', (x0, 0, -3.1), (x1, 11.5, 25))


def side(u):
    """캐릭터 기준 'L'(왼쪽, Unity -X) / 'R'."""
    return 'L' if u[0] < 0 else 'R'


def face_ij(q):
    """머리 앞면의 칸 자리(i 는 보는 사람 왼쪽부터, j 는 위부터). 앞면이 아니면 None."""
    if q['face'] != FRONT:
        return None
    u = UQ(q)
    return int((HX1 - u[0]) / T), int((HY1 - u[1]) / T)


# ---------------------------------------------------------------- 얼굴
def anime_eyes(i, j, iris, iris_lo, lash=(30, 22, 34), white=(242, 240, 236), row=7):
    """3×3 눈 둘(보는 사람 왼쪽 눈 i 3..5, 오른쪽 i 9..11). 윗줄 속눈썹, 가운데 진한 눈동자 + 반짝임, 아랫줄 밝은 눈동자."""
    for x0, outer in ((3, 3), (9, 11)):
        if x0 <= i <= x0 + 2 and row <= j <= row + 2:
            k = j - row
            if k == 0:
                return lash
            inner = 5 if outer == 3 else 9
            if i == outer:
                return white if k == 1 else P.add(white, -24)
            if k == 1:
                return (250, 250, 255) if i == inner else iris
            return iris_lo
    return None


def zombie_sockets(i, j, row=7):
    for x0 in (3, 9):
        if x0 <= i <= x0 + 2 and row <= j <= row + 2:
            return (38, 26, 34) if j > row else (58, 40, 48)
    return None


def eye_glow(ch, color=(255, 40, 30), row=8, w=2):
    """감염자의 빛나는 눈: 눈구멍 가운데 칸에서 0.5 cm 나온 작은 발광 큐브 둘."""
    y1 = HY1 - row * T
    for x0 in (4, 9):                                    # 보는 사람 왼쪽 눈 i 4..5, 오른쪽 i 9..10
        ux1 = HX1 - x0 * T
        ch.box('Head', 'eye_%d' % x0, (ux1 - w * T, y1 - T, HZ1), (ux1, y1, HZ1 + 0.6), flat(color, 0, 0), glow=15)


# ---------------------------------------------------------------- 공용 칠
def tear(q, rate=0.035):
    """찢긴 칸: 서너 칸 무리로, 드물게(고르게 흩으면 점박이 벽지가 된다)."""
    return P.hsh(q['i'] // 3, q['j'] // 3, q['seed'] + 31) < rate


def blood(q, rate=0.03):
    """핏자국: 세로로 흐른 무리(위가 짙다)."""
    return P.hsh(q['i'] // 2, q['j'] // 4, q['seed'] + 47) < rate


# ---------------------------------------------------------------- 머리카락·모자 공용
def hair_cap(ch, col, front_drop=3, sides_to=9, back_to=12, depth=1.6, jag=True, name='hair'):
    """머리 위·옆·뒤를 감싸는 머리카락. front_drop: 앞머리가 이마에서 내려오는 칸 수, sides_to/back_to: 옆·뒤가 위에서 내려오는 칸 수.
    jag: 앞머리 끝을 칸마다 들쭉날쭉하게(투명 칸을 쓰니 요원만. 감염자는 불투명 셰이더라 False)."""
    if ch.zombie:
        jag = False
    hc = lambda q: lit(P.add(col, 10 if q['face'] == 'up' else (-8 if (q['i'] + q['j'] // 2) % 3 == 0 else 0)), q, 2, 12)
    d = depth
    ch.box('Head', name + '_top', (HX0 - d, HY1, HZ0 - d), (HX1 + d, HY1 + 2 * T, HZ1 + d), hc)
    for s in (-1, 1):
        x0, x1 = (HX1, HX1 + d) if s > 0 else (HX0 - d, HX0)
        ch.box('Head', '%s_side%d' % (name, s), (x0, HY1 - sides_to * T, HZ0 - d), (x1, HY1, HZ1 + d * 0.5), hc)
    ch.box('Head', name + '_back', (HX0 - d * 0.5, HY1 - back_to * T, HZ0 - d), (HX1 + d * 0.5, HY1, HZ0), hc)

    def fringe(q):
        if q['face'] != FRONT:
            return hc(q)
        u = UQ(q)
        i, jj = int((HX1 - u[0]) / T), int((HY1 - u[1]) / T)
        # 가닥 끝이 들쭉날쭉: 가르마 옆이 짧고 바깥·가운데가 길다
        cut = front_drop - (1 if (jag and i in (5, 6)) else 0) + (1 if (jag and i in (0, 1, 13, 14, 9)) else 0)
        return hc(q) if jj < cut else None
    rows = front_drop + 1 if jag else front_drop
    ch.box('Head', name + '_fringe', (HX0 - d * 0.5, HY1 - rows * T, HZ1), (HX1 + d * 0.5, HY1, HZ1 + d), fringe if jag else hc)


# ================================================================ 요원
NAVY = hexc('263248'); NAVY2 = hexc('1b2436'); STEEL = hexc('5c6678'); BLACK = hexc('1c1c24')
CYAN = hexc('46e2ee'); AMBER = hexc('ffb43c'); MAGENTA = hexc('ff46be'); SKIN_A = hexc('f0c8a8'); SKIN_B = hexc('d9a07e')


def rifleman():
    """전술 경찰 '나이트오울 대응팀': 남색 방탄복 + 청록 LED 줄 + 호박색 바이저 헬멧 + 어깨 보호대 + 무릎 보호대."""
    def look(part, f, u, q):
        x, y, z = u
        if part == 'head':
            ij = face_ij(q)
            if ij:
                i, j = ij
                if j >= 11:                                     # 아래 얼굴: 검은 마스크
                    return BLACK if j != 11 else P.add(BLACK, 14)
                return SKIN_A
            return SKIN_A
        if part in ('chest', 'belly'):
            if f == FRONT and 4.0 < x < 6.2 and 118 < y < 148:   # 오른쪽 가슴(보는 사람 왼쪽) 청록 LED 줄
                return CYAN
            if f == FRONT and -10 < x < -2 and 132 < y < 140:     # 왼쪽 가슴 휘장 자리
                return hexc('3a4a66') if (int(x) + int(y)) % 3 else AMBER
            plate = (int((y - 112) / (3 * T)) % 3 == 0) or (abs(x) < 1.2 and f == FRONT)
            return NAVY2 if plate else NAVY
        if part == 'waist':
            return BLACK
        if part == 'pelvis':
            if 96 < y < 101:
                return hexc('3c3c46') if int(x / T) % 5 else hexc('8a8f9c')   # 벨트 + 버클
            return hexc('30323e')
        if part in ('upper_arm', 'fore_arm'):
            return hexc('2a2c38') if part == 'upper_arm' else hexc('30323e')
        if part == 'hand':
            return hexc('3a3d48')
        if part == 'thigh':
            return hexc('30323e')
        if part == 'shin':
            return hexc('2c2e3a')
        if part == 'boot':
            return hexc('151519') if y > 2.1 else hexc('5c5e66')
        if part == 'neck':
            return BLACK
        return NAVY

    ch = Ch('agent_rifleman', look)
    body(ch)
    # 헬멧: 머리를 감싸는 껍데기 + 앞의 호박색 바이저(발광) + 귀 쪽 청록 등
    hel = lambda q: lit(NAVY2 if q['face'] != 'up' else P.add(NAVY, 8), q, 2, 14)
    ch.box('Head', 'helmet_top', (HX0 - 1.6, HY1 - 2 * T, HZ0 - 1.6), (HX1 + 1.6, HY1 + 2.6, HZ1 + 1.6), hel)
    for s in (-1, 1):
        x0, x1 = (HX1, HX1 + 1.6) if s > 0 else (HX0 - 1.6, HX0)
        ch.box('Head', 'helmet_side%d' % s, (x0, HY1 - 10 * T, HZ0 - 1.6), (x1, HY1 - 2 * T, HZ1 + 1.2), hel)
        ch.box('Head', 'helmet_led%d' % s, (x0 + (1.6 if s > 0 else -0.5), HY1 - 7 * T, 3), (x1 + (0.5 if s > 0 else -1.6), HY1 - 5 * T, 9), flat(CYAN, 0, 0), glow=12)
    ch.box('Head', 'helmet_back', (HX0 - 1, HY1 - 11 * T, HZ0 - 1.6), (HX1 + 1, HY1 - 2 * T, HZ0), hel)
    visor = lambda q: (255, 214, 120) if q['j'] == 0 else P.add(AMBER, -12 if q['i'] % 4 == 0 else 0)
    ch.box('Head', 'visor', (HX0 + 0.5, HY1 - 7 * T, HZ1), (HX1 - 0.5, HY1 - 3.6 * T, HZ1 + 1.8), visor, glow=7)
    ch.box('Head', 'visor_rim', (HX0 - 1.0, HY1 - 3.6 * T, HZ1), (HX1 + 1.0, HY1 - 2 * T, HZ1 + 2.6), hel)
    # 어깨 보호대, 무릎 보호대, 가슴 주머니, 등 무전기
    pad = lambda q: lit(P.add(NAVY, 6) if q['face'] == 'up' else NAVY, q, 2, 14)
    for s, L in ((-1, 'L'), (1, 'R')):
        x0, x1 = sorted((s * 14.0, s * 27.5))
        ch.box('UpperArm.' + L, 'shoulder_pad', (x0, 146.8, -0.4), (x1, 152.4, 12.4), pad)
        ch.box('UpperArm.' + L, 'pad_stripe', (min(s * 20.5, s * 22.5), 147.2, 12.4), (max(s * 20.5, s * 22.5), 152.0, 12.9), flat(CYAN, 0, 0), glow=10)
        x0, x1 = sorted((s * 2.6, s * 15.6))
        ch.box('LowerLeg.' + L, 'knee_pad', (x0 - 0.5, 44, 12.5), (x1 + 0.5, 54.6, 15.6), pad)
        ch.box('UpperLeg.' + L, 'thigh_pouch', (min(s * 15.6, s * 18.2), 66, 0), (max(s * 15.6, s * 18.2), 80, 9), flat(hexc('3a3d48')))
    for k, x in enumerate((-10.4, -4.2, 2.1)):
        ch.box('Torso', 'pouch_%d' % k, (x, 116, 14.6), (x + 5.2, 124, 17.7), flat(hexc('1f2838')))
    ch.box('Chest', 'radio', (-10, 128, -12.4), (6, 147, -7.3), flat(hexc('2a2c38')))
    ch.box('Chest', 'antenna', (-8.5, 147, -10.4), (-7.0, 168, -8.9), flat(BLACK))
    ch.box('Chest', 'antenna_tip', (-8.9, 168, -10.8), (-6.6, 170, -8.5), flat(hexc('ff4040'), 0, 0), glow=15)
    return ch


def sniper():
    """검은 정장의 요원: 긴 코트(뒷자락) + 흰 셔츠 + 붉은 넥타이 + 청록 선 선글라스 + 넘긴 검은 머리 + 귀의 통신기."""
    def look(part, f, u, q):
        x, y, z = u
        if part == 'head':
            ij = face_ij(q)
            if ij:
                i, j = ij
                if j == 7 and 2 <= i <= 12:
                    return (20, 22, 30)                          # 선글라스 테
                if j == 8 and (2 <= i <= 6 or 8 <= i <= 12):
                    return (36, 40, 56) if i not in (3, 9) else (90, 226, 236)
                if j == 5 and (3 <= i <= 5 or 9 <= i <= 11):
                    return hexc('1e1a1c')                        # 짙은 눈썹
                if j == 12 and 6 <= i <= 8:
                    return P.add(SKIN_A, -34)
                return SKIN_A
            return SKIN_A
        if part in ('chest', 'belly'):
            if f == FRONT:
                v = 3.6 + (152 - y) * 0.14                       # 가운데 V 깃: 아래로 좁아진다
                if abs(x) < v and y > 124:
                    if abs(x) < 1.6 and y < 147:
                        return hexc('b8202c') if int(y / T) % 4 else hexc('8e1822')   # 넥타이
                    return hexc('ecebe6')
                if abs(abs(x) - v) < 1.3 and y > 124:
                    return hexc('3a3a46')                        # 옷깃
            return BLACK if (int(y / T) + int(x / T)) % 7 else hexc('24242e')
        if part in ('waist', 'pelvis'):
            if part == 'pelvis' and 97 < y < 101:
                return hexc('101014') if abs(x) > 2 else hexc('c8b070')
            return BLACK
        if part in ('upper_arm', 'fore_arm'):
            if part == 'fore_arm' and abs(x) > 54:
                return hexc('ecebe6')                            # 소매 끝 셔츠
            return BLACK
        if part == 'hand':
            return SKIN_A
        if part in ('thigh', 'shin'):
            return hexc('222230')
        if part == 'boot':
            return hexc('101014') if y > 1.5 else hexc('3a3a40')
        if part == 'neck':
            return SKIN_A
        return BLACK

    ch = Ch('agent_sniper', look)
    body(ch)
    hair = hexc('1a1820')
    hair_cap(ch, hair, front_drop=2, sides_to=6, back_to=10, jag=False)
    ch.box('Head', 'hair_swoop', (HX0 - 1, HY1 + 2 * T - 1, HZ1 - 4), (HX1 * 0.2, HY1 + 2 * T + 1.6, HZ1 + 2.2), flat(P.add(hair, 12), 2, 10))
    ch.box('Head', 'earpiece', (HX0 - 1.8, HY1 - 10 * T, 6), (HX0, HY1 - 8 * T, 10), flat((90, 226, 236), 0, 0), glow=10)
    coat = lambda q: lit(BLACK if q['j'] % 6 else hexc('26262e'), q, 2, 12)
    # 코트 뒷자락과 옆자락(엉덩이 뼈에 달려 다리 뒤로 떨어진다)
    ch.box('Hips', 'coat_back', (-17.7, 62, -11.4), (17.7, 90, -7.3), coat)
    for s in (-1, 1):
        x0, x1 = sorted((s * 15.6, s * 18.7))
        ch.box('Hips', 'coat_side%d' % s, (x0, 66, -9.4), (x1, 90, 8.3), coat)
    ch.box('Chest', 'collar', (-12.5, 148, -8.3), (12.5, 156, -2.1), coat)
    return ch


def samurai():
    """네온 낭인: 분홍 모히칸 상투 + 흰 오니 반가면 + 검은 가죽 재킷과 자홍 테 + 오른팔 사이보그(자홍 이음새 발광) + 넓은 하카마."""
    def look(part, f, u, q):
        x, y, z = u
        cyber = side(u) == 'R'
        if part == 'head':
            ij = face_ij(q)
            if ij:
                i, j = ij
                if j >= 10:                                     # 아래 얼굴: 흰 반가면 + 자홍 테 + 가운데 숨구멍
                    if j == 10:
                        return (206, 40, 110)
                    if j == 12 and 6 <= i <= 8:
                        return (60, 50, 64)
                    return (232, 230, 226) if (i + j) % 5 else (214, 212, 210)
                e = anime_eyes(i, j, hexc('d83c8a'), hexc('ff8cc8'))
                if e:
                    return e
                if j == 6 and (3 <= i <= 5 or 9 <= i <= 11):
                    return hexc('2a1830')
                return SKIN_B
            return SKIN_B
        if part in ('chest', 'belly', 'waist'):
            if f == FRONT and abs(x) < 2.2 and y > 102:
                return hexc('c8c4bc')                            # 속 흰 천
            if f == FRONT and abs(abs(x) - 3.2) < 1.1 and y > 102:
                return MAGENTA                                   # 재킷 앞 자홍 테
            return hexc('1e1a24') if (int(y / T) % 5) else hexc('2c2632')
        if part == 'pelvis':
            if 95 < y < 101:
                return hexc('d83c8a')                            # 허리띠(오비)
            return hexc('2a2038')
        if part in ('upper_arm', 'fore_arm', 'hand') and cyber:
            seam = (int(abs(x) / (3 * T)) % 3 == 0)
            if seam and f in (FRONT, 'up'):
                return (255, 120, 210)
            return hexc('9aa0b0') if part != 'hand' else hexc('6a7080')
        if part in ('upper_arm', 'fore_arm'):
            if part == 'fore_arm' and abs(x) > 50:
                return hexc('d8d4cc')                            # 붕대
            return hexc('1e1a24')
        if part == 'hand':
            return SKIN_B
        if part in ('thigh', 'shin'):
            pleat = int((x + 40) / (2 * T)) % 2 == 0
            return hexc('2a2038') if pleat else hexc('342a46')
        if part == 'boot':
            return hexc('d8d4cc') if y > 7 else hexc('2a2026')  # 각반 + 짚신
        if part == 'neck':
            return SKIN_B
        return hexc('1e1a24')

    ch = Ch('agent_samurai', look)
    body(ch)
    hair = hexc('ff4cb4')
    hc = lambda q: lit(P.add(hair, 12 if q['face'] == 'up' else (-16 if q['i'] % 2 else 0)), q, 2, 12)
    shave = lambda q: lit(hexc('3a2a36'), q, 2, 8)
    ch.box('Head', 'shaved_top', (HX0 - 0.6, HY1, HZ0 - 0.6), (HX1 + 0.6, HY1 + 1.0, HZ1 + 0.6), shave)
    ch.box('Head', 'mohawk', (-3.2, HY1 + 1.0, HZ0 + 1), (3.2, HY1 + 9.4, HZ1 - 1), hc)
    ch.box('Head', 'topknot', (-2.6, HY1 + 3, HZ0 - 7.3), (2.6, HY1 + 8.4, HZ0 + 1), hc)
    ch.box('Head', 'headband', (HX0 - 0.8, HY1 - 4 * T, HZ0 - 0.8), (HX1 + 0.8, HY1 - 3 * T, HZ1 + 0.8), flat(hexc('f2f0ea'), 2, 6))
    ch.box('Head', 'band_tail', (-4, HY1 - 9 * T, HZ0 - 2.6), (-1, HY1 - 4 * T, HZ0 - 0.8), flat(hexc('e8e4dc'), 2, 6))
    # 왼어깨 갑옷판(자홍 끈), 넓은 하카마 자락, 허리의 칼집
    ch.box('UpperArm.L', 'sode', (-28, 140, -1.5), (-13.5, 153.5, 13.5), flat(hexc('2c2632'), 2, 14))
    ch.box('UpperArm.L', 'sode_cord', (-28.2, 140, 5.0), (-13.3, 141.6, 7.5), flat(MAGENTA, 0, 0), glow=8)
    for s, L in ((-1, 'L'), (1, 'R')):
        x0, x1 = sorted((s * 1.6, s * 18.7))
        ch.box('UpperLeg.' + L, 'hakama', (x0, 56, -4.2), (x1, 90, 14.6), lambda q: lit(hexc('2a2038') if (q['i'] // 2) % 2 else hexc('342a46'), q, 2, 12))
    ch.seg('Hips', 'saya', (-16, 96, 16), (-20, 82, -26), 3.1, 3.1, flat(hexc('1a141e'), 2, 8), hint=(0, 1, 0))
    ch.seg('Hips', 'saya_band', (-16.6, 94.6, 11), (-17.2, 92.6, 6.6), 3.8, 3.8, flat(MAGENTA, 0, 0), hint=(0, 1, 0), glow=8)
    return ch


def engineer():
    """터렛 기술자: 주황 작업복(검정·노랑 경고 띠) + 이마에 올린 청록 고글 + 짧은 갈색 머리 + 공구 벨트 + 배낭(초록 배터리, 안테나)."""
    ORANGE = hexc('e8782c')

    def look(part, f, u, q):
        x, y, z = u
        if part == 'head':
            ij = face_ij(q)
            if ij:
                i, j = ij
                e = anime_eyes(i, j, hexc('3c6a2c'), hexc('7ab450'))
                if e:
                    return e
                if j == 6 and (3 <= i <= 5 or 9 <= i <= 11):
                    return hexc('4a2c1c')
                if j == 12 and 6 <= i <= 8:
                    return P.add(SKIN_B, -30) if i != 8 else P.add(SKIN_B, -18)
                if j == 10 and i in (2, 12):
                    return P.add(SKIN_B, -10)                     # 볼 그늘(주근깨 자리)
                return SKIN_B
            return SKIN_B
        if part in ('chest', 'belly', 'waist', 'pelvis', 'thigh', 'shin', 'upper_arm', 'fore_arm'):
            if part in ('upper_arm',) and 145 < y < 147.5:
                return YELLOW_BLACK(q)
            if part in ('shin',) and 30 < y < 36:
                return YELLOW_BLACK(q)
            if part == 'pelvis' and 95 < y < 101:
                return hexc('4a3a2a')                            # 공구 벨트
            if f == FRONT and part in ('chest', 'belly') and abs(x) < 1.0:
                return hexc('b0b4bc')                            # 지퍼
            if f == FRONT and part == 'chest' and -12 < x < -4 and 136 < y < 144:
                return hexc('f2d23c') if (int(x / T) + int(y / T)) % 2 else hexc('2a2a2a')   # 가슴 경고 패치
            return ORANGE if (int(y / T) % 6) else P.add(ORANGE, -22)
        if part == 'hand':
            return hexc('3a3d48')                                # 장갑
        if part == 'boot':
            return hexc('5a3a22') if y > 3 else hexc('2a2220')
        if part == 'neck':
            return SKIN_B
        return ORANGE

    def YELLOW_BLACK(q):
        return hexc('f2d23c') if ((q['i'] + q['j']) // 2) % 2 == 0 else hexc('22222a')

    ch = Ch('agent_engineer', look)
    body(ch)
    hair = hexc('6a3e22')
    hair_cap(ch, hair, front_drop=3, sides_to=7, back_to=10)
    for k, (x0, x1) in enumerate(((HX0 - 0.4, -1.0), (1.0, HX1 + 0.4))):
        ch.box('Head', 'goggle_%d' % k, (x0, HY1 - 2 * T, HZ1 + 1.4), (x1, HY1 + 0.4, HZ1 + 3.6), lambda q: (120, 236, 246) if q['j'] == 0 else (60, 190, 210), glow=6)
    ch.box('Head', 'goggle_strap', (HX0 - 1.8, HY1 - 2 * T, HZ0 - 1.8), (HX1 + 1.8, HY1 - 0.6, HZ1 + 1.4), flat(hexc('2a2a30'), 2, 6))
    # 배낭 + 배터리 창 + 안테나, 벨트 주머니와 렌치
    ch.box('Chest', 'backpack', (-12.5, 120, -16.6), (12.5, 150, -7.3), flat(hexc('3a3d48'), 2, 14))
    ch.box('Chest', 'battery', (-5.2, 126, -17.7), (5.2, 142, -16.6), lambda q: (120, 255, 140) if q['j'] % 3 else (40, 140, 70), glow=8)
    ch.box('Chest', 'antenna', (8, 150, -12.5), (9.4, 176, -11.1), flat(hexc('1c1c24')))
    ch.box('Chest', 'antenna_tip', (7.6, 176, -12.9), (9.8, 178.2, -10.7), flat((255, 64, 64), 0, 0), glow=15)
    for k, x in enumerate((-15.6, 8.3)):
        ch.box('Hips', 'tool_pouch_%d' % k, (x, 86, 12), (x + 7.3, 97, 17.7), flat(hexc('5a4630'), 2, 12))
    ch.seg('Hips', 'wrench', (12.5, 98, 17.7), (13.5, 80, 18.7), 2.1, 1.0, flat(hexc('b0b4bc'), 2, 6), hint=(0, 0, -1))
    for s, L in ((-1, 'L'), (1, 'R')):
        x0, x1 = sorted((s * 2.6, s * 15.6))
        ch.box('LowerLeg.' + L, 'knee_pad', (x0 - 0.5, 44, 12.5), (x1 + 0.5, 54.6, 15.6), flat(hexc('2a2a30'), 2, 14))
    return ch


def gunslinger():
    """사이버 총잡이: 보라 롱더스터(금 테) + 네온 띠 챙모자 + 붉은 반다나 + 흰 머리 + 허벅지 권총집 둘."""
    PURPLE = hexc('5a3c8c'); PURPLE2 = hexc('46306e'); GOLD = hexc('e8c060')

    def look(part, f, u, q):
        x, y, z = u
        if part == 'head':
            ij = face_ij(q)
            if ij:
                i, j = ij
                if j >= 10:
                    return hexc('c8303c') if (i + j) % 4 else hexc('a01e2a')   # 반다나
                e = anime_eyes(i, j, hexc('c89a2c'), hexc('ffd870'))
                if e:
                    return e
                if j == 6 and (3 <= i <= 5 or 9 <= i <= 11):
                    return hexc('d8d6e0')                        # 흰 눈썹
                return SKIN_A
            return SKIN_A
        if part in ('chest', 'belly', 'waist'):
            if f == FRONT and abs(x) < 3.2 and y > 112:
                return hexc('2a2236') if abs(x) > 1 else GOLD   # 속 조끼 + 단추 줄
            if f == FRONT and abs(abs(x) - 4.2) < 1.0 and y > 104:
                return GOLD
            return PURPLE if int(y / T) % 6 else PURPLE2
        if part == 'pelvis':
            if 94 < y < 100:
                return hexc('4a2e20') if int(x / T) % 4 else GOLD
            return hexc('2e2840')
        if part in ('upper_arm', 'fore_arm'):
            if part == 'fore_arm' and abs(x) > 52:
                return GOLD
            return PURPLE
        if part == 'hand':
            return hexc('3a2a22')
        if part in ('thigh', 'shin'):
            return hexc('2e2840')
        if part == 'boot':
            return hexc('4a2e20') if y > 2 else hexc('1e1816')
        if part == 'neck':
            return hexc('c8303c')
        return PURPLE

    ch = Ch('agent_gunslinger', look)
    body(ch)
    hair = hexc('e6e4ee')
    hair_cap(ch, hair, front_drop=2, sides_to=10, back_to=13)
    hat = lambda q: lit(hexc('2a2236') if q['face'] != 'up' else hexc('342a44'), q, 2, 12)
    ch.box('Head', 'hat_brim', (HX0 - 7.3, HY1 + 1.0, HZ0 - 7.3), (HX1 + 7.3, HY1 + 2.6, HZ1 + 7.3), hat)
    ch.box('Head', 'hat_crown', (HX0 + 1, HY1 + 2.6, HZ0 + 1), (HX1 - 1, HY1 + 12.5, HZ1 - 1), hat)
    ch.box('Head', 'hat_band', (HX0 + 0.6, HY1 + 2.6, HZ0 + 0.6), (HX1 - 0.6, HY1 + 4.7, HZ1 - 0.6), flat(MAGENTA, 0, 0), glow=10)
    duster = lambda q: lit(PURPLE if q['j'] % 7 else PURPLE2, q, 2, 12)
    ch.box('Hips', 'duster_back', (-18.2, 50, -11.4), (18.2, 90, -7.3), duster)
    for s in (-1, 1):
        x0, x1 = sorted((s * 15.6, s * 18.7))
        ch.box('Hips', 'duster_side%d' % s, (x0, 56, -9.4), (x1, 90, 6.2), duster)
        ch.box('Hips', 'duster_hem%d' % s, (x0, 50, -11.6), (x1, 52.1, -7.1), flat(GOLD, 0, 6))
    for s, L in ((-1, 'L'), (1, 'R')):
        x0, x1 = sorted((s * 15.6, s * 19.8))
        ch.box('UpperLeg.' + L, 'holster', (x0, 70, 2), (x1, 86, 11), flat(hexc('4a2e20'), 2, 12))
        ch.box('UpperLeg.' + L, 'grip', (x0, 86, 4), (x1, 92, 8.3), flat(hexc('1e1816'), 2, 6))
    ch.box('Chest', 'collar', (-13.5, 146, -9.4), (13.5, 157, -3.1), duster)
    return ch


# ================================================================ 감염자
ZSKIN = hexc('8fa58a'); ZSKIN2 = hexc('76906e'); ROT = hexc('4a3a40'); BLOOD = hexc('5a1018')


def zlook(clothes, skin=ZSKIN, face_extra=None):
    """감염자 칠: 피부(멍과 핏줄) + 옷(찢긴 칸에 피부, 핏자국) + 얼굴."""
    def look(part, f, u, q):
        x, y, z = u
        if part == 'head':
            ij = face_ij(q)
            if ij:
                i, j = ij
                if face_extra:
                    c = face_extra(i, j)
                    if c:
                        return c
                s = zombie_sockets(i, j)
                if s:
                    return s
                if j in (11, 12) and 4 <= i <= 10:                # 벌어진 입
                    if j == 11:
                        return (226, 220, 196) if i % 2 == 0 else (40, 14, 20)
                    return (60, 14, 22)
                if j == 13 and i in (5, 6, 9):
                    return BLOOD                                 # 턱 피
            c = skin
            return P.add(c, -18) if P.hsh(q['i'] // 2, q['j'] // 2, q['seed'] + 9) < 0.12 else c
        c = clothes(part, f, u, q)
        if c is None:                                            # 드러난 살
            c = skin
            if P.hsh(q['i'] // 2, q['j'] // 2, q['seed'] + 9) < 0.14:
                c = ROT
            return c
        if part not in ('hand', 'boot', 'neck') and tear(q):
            return ZSKIN2
        if blood(q):
            return BLOOD
        return c
    return look


def zombie(name, clothes, build_extra=None, bulk=1.0, face_extra=None, skin=ZSKIN):
    ch = Ch('zombie_' + name, zlook(clothes, skin, face_extra), bulk=bulk, zombie=True)
    body(ch)
    eye_glow(ch)                                                 # 꺼진 눈구멍 가운데의 붉은 발광 큐브(떼로 구워도 빛난다)
    if build_extra:
        build_extra(ch)
    return ch


def worker():
    """작업자: 주황 형광 조끼(은색 반사띠) + 금 간 노란 안전모 + 청색 작업복 바지."""
    def clothes(part, f, u, q):
        x, y, z = u
        if part in ('chest', 'belly', 'waist'):
            if 126 < y < 130 or 112 < y < 116:
                return hexc('c8ccd4')                            # 반사띠
            return hexc('f07a22')
        if part in ('upper_arm',):
            return hexc('3a4a6a')
        if part in ('fore_arm', 'hand', 'neck'):
            return None
        if part in ('pelvis', 'thigh', 'shin'):
            return hexc('2e3c5a')
        if part == 'boot':
            return hexc('5a3a22')
        return hexc('3a4a6a')

    def extra(ch):
        hh = lambda q: lit(hexc('f0c832') if not (q['face'] == 'up' and 4 <= q['i'] <= 5) else hexc('8a6a1a'), q, 2, 14)
        ch.box('Head', 'hardhat', (HX0 - 1.2, HY1 - 1, HZ0 - 1.2), (HX1 + 1.2, HY1 + 6.2, HZ1 + 1.2), hh)
        ch.box('Head', 'hardhat_brim', (HX0 - 1.2, HY1 - 1, HZ1 + 1.2), (HX1 + 1.2, HY1 + 0.6, HZ1 + 5.2), hh)
    return zombie('worker', clothes, extra)


def casual():
    """후드 차림: 회청 후드티(후드는 등에) + 청바지 + 흰 운동화."""
    def clothes(part, f, u, q):
        x, y, z = u
        if part in ('chest', 'belly', 'waist', 'upper_arm', 'fore_arm'):
            if f == FRONT and part in ('chest',) and abs(abs(x) - 3.2) < 0.9 and 132 < y < 146:
                return hexc('dcdce4')                            # 끈
            if f == FRONT and part == 'belly' and abs(x) < 9 and 114 < y < 123:
                return hexc('46546c')                            # 앞주머니
            return hexc('56667e')
        if part in ('hand', 'neck'):
            return None
        if part in ('pelvis', 'thigh', 'shin'):
            return hexc('3a5a8c') if (q['j'] // 3) % 5 else hexc('2e4a76')
        if part == 'boot':
            return hexc('e8e8ec') if y > 2 else hexc('9a9aa4')
        return hexc('56667e')

    def extra(ch):
        ch.box('Chest', 'hood', (-12.5, 140, -11.4), (12.5, 156, -6.2), flat(hexc('4a5870'), 2, 12))
        hair_cap(ch, hexc('3a2a22'), front_drop=2, sides_to=5, back_to=8)
    return zombie('casual', clothes, extra)


def casual2():
    """반팔 티셔츠(분홍 그림) + 거꾸로 쓴 빨간 모자 + 검은 반바지."""
    def clothes(part, f, u, q):
        x, y, z = u
        if part in ('chest', 'belly', 'waist'):
            if f == FRONT and part == 'chest' and abs(x) < 7 and 132 < y < 146:
                return hexc('ff5ab4') if (int(x / T) + int(y / T)) % 3 else hexc('46e2ee')   # 가슴 그림
            return hexc('e6e4dc')
        if part == 'upper_arm':
            return hexc('e6e4dc') if abs(x) < 24 else None
        if part in ('fore_arm', 'hand', 'neck'):
            return None
        if part in ('pelvis', 'thigh'):
            return hexc('22222a') if (part == 'pelvis' or y > 72) else None
        if part == 'shin':
            return None
        if part == 'boot':
            return hexc('d84040') if y > 2 else hexc('e8e8ec')
        return hexc('e6e4dc')

    def extra(ch):
        cap = lambda q: lit(hexc('c82a30'), q, 2, 12)
        ch.box('Head', 'cap', (HX0 - 0.8, HY1 - 2 * T, HZ0 - 0.8), (HX1 + 0.8, HY1 + 3.1, HZ1 + 0.8), cap)
        ch.box('Head', 'cap_brim', (HX0 + 2, HY1 - 2 * T, HZ0 - 6.2), (HX1 - 2, HY1 - T, HZ0 - 0.8), cap)
    return zombie('casual2', clothes, extra)


def suit():
    """회사원: 회색 정장 + 흰 셔츠 + 풀린 빨간 넥타이 + 금 간 안경."""
    def clothes(part, f, u, q):
        x, y, z = u
        if part in ('chest', 'belly', 'waist'):
            if f == FRONT:
                v = 3.6 + (152 - y) * 0.12
                if abs(x) < v and y > 118:
                    if abs(x - 1.5) < 1.6 and y < 146:
                        return hexc('b8202c')
                    return hexc('dcdad2')
            return hexc('5a5e6a')
        if part in ('upper_arm', 'fore_arm'):
            return hexc('5a5e6a')
        if part in ('hand', 'neck'):
            return None
        if part in ('pelvis', 'thigh', 'shin'):
            return hexc('3e424e')
        if part == 'boot':
            return hexc('1c1a1c')
        return hexc('5a5e6a')

    def face(i, j):
        if j == 7 and 2 <= i <= 12 and i not in (6, 7, 8):
            return (30, 30, 36)                                 # 안경테
        if j == 7 and i in (6, 7, 8):
            return (30, 30, 36) if i != 7 else None
        return None

    def extra(ch):
        hair_cap(ch, hexc('2a2622'), front_drop=1, sides_to=5, back_to=8, jag=False)
    return zombie('suit', clothes, extra, face_extra=face)


def punk():
    """펑크: 초록 모히칸 + 징 박힌 검은 가죽 재킷 + 찢어진 청바지 + 군화."""
    def clothes(part, f, u, q):
        x, y, z = u
        if part in ('chest', 'belly', 'waist', 'upper_arm'):
            if part == 'upper_arm' and (q['i'] + q['j']) % 5 == 0 and f == 'up':
                return hexc('c0c4cc')                            # 어깨 징
            if f == FRONT and part == 'chest' and abs(abs(x) - 7) < 1.2:
                return hexc('8a8e98')                            # 지퍼
            return hexc('1e1e24') if (q['j'] % 4) else hexc('2c2c34')
        if part in ('fore_arm', 'hand', 'neck'):
            return None
        if part in ('pelvis', 'thigh', 'shin'):
            if part in ('thigh', 'shin') and P.hsh(q['i'] // 3, q['j'] // 2, 77) < 0.12:
                return None                                      # 찢어진 무릎
            return hexc('3a5a8c')
        if part == 'boot':
            return hexc('121214')
        return hexc('1e1e24')

    def extra(ch):
        hc = lambda q: lit(P.add(hexc('4cd84c'), 10 if q['face'] == 'up' else (-16 if q['i'] % 2 else 0)), q, 2, 10)
        ch.box('Head', 'mohawk', (-2.6, HY1, HZ0 + 1), (2.6, HY1 + 10.4, HZ1 - 2), hc)
        ch.box('Head', 'shaved', (HX0 - 0.4, HY1 - 3 * T, HZ0 - 0.4), (HX1 + 0.4, HY1, HZ1 + 0.4), flat(hexc('3a4a36'), 2, 6))
    return zombie('punk', clothes, extra)


def farmer():
    """국숫집 주인: 흰 머리띠 + 흰 앞치마 + 걷은 남색 소매 + 검은 바지 + 슬리퍼."""
    def clothes(part, f, u, q):
        x, y, z = u
        if part in ('chest', 'belly', 'waist', 'pelvis', 'thigh'):
            if f == FRONT and abs(x) < 12.5 and 70 < y < 146:
                return hexc('e6e2d8') if not (98 < y < 101) else hexc('c8c0b0')   # 앞치마
            if part in ('thigh', 'pelvis'):
                return hexc('22222a')
            return hexc('2a3a5a')
        if part == 'upper_arm':
            return hexc('2a3a5a')
        if part in ('fore_arm', 'hand', 'neck'):
            return None
        if part == 'shin':
            return hexc('22222a')
        if part == 'boot':
            return hexc('1a1a1e') if y < 4 else None
        return hexc('2a3a5a')

    def extra(ch):
        hair_cap(ch, hexc('1e1a1a'), front_drop=1, sides_to=4, back_to=7, jag=False)
        ch.box('Head', 'hachimaki', (HX0 - 2, HY1 - 4 * T, HZ0 - 2), (HX1 + 2, HY1 - 2.5 * T, HZ1 + 2), flat(hexc('f2f0ea'), 2, 6))
    return zombie('farmer', clothes, extra)


def beach():
    """관광객: 청록 바탕 분홍 꽃 알로하 셔츠 + 카키 반바지 + 머리에 올린 선글라스."""
    def clothes(part, f, u, q):
        x, y, z = u
        if part in ('chest', 'belly', 'waist', 'upper_arm'):
            if part == 'upper_arm' and abs(x) > 24:
                return None
            k = P.hsh(q['i'] // 2, q['j'] // 2, 5)
            return hexc('ff6aa8') if k < 0.18 else (hexc('f2e86a') if k < 0.24 else hexc('2aa8a0'))
        if part in ('fore_arm', 'hand', 'neck'):
            return None
        if part in ('pelvis', 'thigh'):
            return hexc('b8a070') if (part == 'pelvis' or y > 70) else None
        if part == 'shin':
            return None
        if part == 'boot':
            return hexc('3a2a22') if y < 3.5 else None
        return hexc('2aa8a0')

    def extra(ch):
        hair_cap(ch, hexc('8a6a3a'), front_drop=2, sides_to=6, back_to=9)
        ch.box('Head', 'shades', (HX0 + 0.5, HY1 + 2 * T - 0.4, HZ1 - 6), (HX1 - 0.5, HY1 + 2 * T + 1.6, HZ1 - 1), flat(hexc('1a1a22'), 2, 6))
    return zombie('beach', clothes, extra)


def adventurer():
    """배달 기사: 흰 헬멧 + 초록 재킷 + 큰 배달 상자 배낭(빛나는 로고)."""
    def clothes(part, f, u, q):
        x, y, z = u
        if part in ('chest', 'belly', 'waist', 'upper_arm', 'fore_arm'):
            if f == FRONT and part == 'chest' and abs(x) < 1.2:
                return hexc('dcdce4')
            return hexc('2a8a4a') if (q['j'] % 5) else hexc('22743c')
        if part in ('hand',):
            return hexc('2a2a30')
        if part == 'neck':
            return None
        if part in ('pelvis', 'thigh', 'shin'):
            return hexc('2e2e38')
        if part == 'boot':
            return hexc('e8e8ec') if y > 2 else hexc('3a3a40')
        return hexc('2a8a4a')

    def extra(ch):
        hel = lambda q: lit(hexc('ececf0') if q['face'] != 'up' else hexc('f8f8fa'), q, 2, 12)
        ch.box('Head', 'helmet', (HX0 - 1.4, HY1 - 4 * T, HZ0 - 1.4), (HX1 + 1.4, HY1 + 4.2, HZ1 + 1.4), hel)
        ch.box('Chest', 'deliverybox', (-14.6, 116, -27), (14.6, 152, -7.3), flat(hexc('2a8a4a'), 2, 14))
        ch.box('Chest', 'box_logo', (-6.2, 128, -28), (6.2, 140, -27), lambda q: (255, 230, 90) if (q['i'] + q['j']) % 3 else (255, 180, 40), glow=6)
    return zombie('adventurer', clothes, extra)


def swat():
    """진압 경찰: 검은 방탄복 + 금 간 바이저 진압 헬멧 + 어깨·무릎 보호대."""
    def clothes(part, f, u, q):
        x, y, z = u
        if part in ('chest', 'belly'):
            if f == FRONT and 136 < y < 140:
                return hexc('dcdce4')                            # 가슴 흰 띠
            return hexc('22242c') if (int(y / T) % 3) else hexc('2c2e38')
        if part in ('hand',):
            return hexc('1c1c22')
        if part == 'neck':
            return None
        if part == 'boot':
            return hexc('121214')
        return hexc('2c2e38')

    def extra(ch):
        hel = lambda q: lit(hexc('1c1e26'), q, 2, 14)
        ch.box('Head', 'riot_helmet', (HX0 - 1.6, HY1 - 6 * T, HZ0 - 1.6), (HX1 + 1.6, HY1 + 2.6, HZ1 + 1.6), hel)
        crack = lambda q: (180, 200, 220) if abs(q['i'] - q['j'] * 1.4 - 2) < 0.8 else (50, 64, 86)
        ch.box('Head', 'riot_visor', (HX0 - 0.6, HY1 - 11 * T, HZ1 + 1.6), (HX1 + 0.6, HY1 - 5 * T, HZ1 + 2.6), crack)
        for s, L in ((-1, 'L'), (1, 'R')):
            x0, x1 = sorted((s * 14.0, s * 27.5))
            ch.box('UpperArm.' + L, 'shoulder_pad', (x0, 146.8, -0.4), (x1, 152.4, 12.4), hel)
            x0, x1 = sorted((s * 2.6, s * 15.6))
            ch.box('LowerLeg.' + L, 'knee_pad', (x0 - 0.5, 44, 12.5), (x1 + 0.5, 54.6, 15.6), hel)
    return zombie('swat', clothes, extra)


def king():
    """타이탄(몸집 1.35배): 찢긴 흰 정장의 기업 총수였던 것 + 등 가시(자홍 발광 끝) + 머리 둘레 자홍 왕관 이식체."""
    def clothes(part, f, u, q):
        x, y, z = u
        if part in ('chest', 'belly', 'waist', 'upper_arm'):
            if part == 'upper_arm' and abs(x) > 28:
                return None
            if f == FRONT and part in ('chest', 'belly') and abs(x) < 5 and y > 110:
                return None                                      # 찢긴 셔츠 사이 가슴
            return hexc('dcd8cc') if (q['j'] % 5) else hexc('c8c2b2')
        if part in ('fore_arm', 'hand', 'neck'):
            return None
        if part == 'pelvis' and 95 < y < 100:
            return hexc('d8b048')
        if part in ('pelvis', 'thigh', 'shin'):
            return hexc('2a2430')
        if part == 'boot':
            return hexc('1a161c')
        return hexc('dcd8cc')

    def extra(ch):
        for k in range(5):
            y = 104 + k * 10
            h = 8 + (k % 2) * 5
            ch.seg('Chest' if y > 128 else 'Torso', 'spike_%d' % k, (0, y, -7), (0, y + h * 0.4, -7 - h), 3.1, 3.1, flat(hexc('3a2a3e'), 2, 8), hint=(1, 0, 0))
            ch.seg('Chest' if y > 128 else 'Torso', 'spike_tip_%d' % k, (0, y + h * 0.38, -6.5 - h), (0, y + h * 0.45, -8.5 - h), 2.1, 2.1, flat(MAGENTA, 0, 0), hint=(1, 0, 0), glow=15)
        for a in range(6):
            ang = a * math.pi / 3
            x, z = math.sin(ang) * 18, 4.2 + math.cos(ang) * 18
            ch.box('Head', 'crown_%d' % a, (x - 1.6, HY1 - 1, z - 1.6), (x + 1.6, HY1 + 6.2, z + 1.6), flat(MAGENTA, 0, 0), glow=12)
        for s, L in ((-1, 'L'), (1, 'R')):
            x0, x1 = sorted((s * 18.0, s * 31.0))
            ch.box('UpperArm.' + L, 'tumor', (x0, 147, 0), (x1, 156, 12), flat(hexc('6e5a72'), 3, 12))
    return zombie('king', clothes, extra, bulk=1.35, skin=hexc('8e7c92'))


def spacesuit():
    """방호복: 노란 방호복 + 둥근 헬멧(안쪽이 비치는 어두운 창) + 등의 산소통."""
    YEL = hexc('e8c22c')

    def clothes(part, f, u, q):
        x, y, z = u
        if part in ('hand',):
            return hexc('1c1c22')
        if part == 'boot':
            return hexc('1c1c22')
        if part == 'neck':
            return hexc('c8a424')
        return YEL if (q['j'] % 6) else P.add(YEL, -26)

    def extra(ch):
        hel = lambda q: lit(hexc('d8b42a'), q, 2, 12)
        ch.box('Head', 'hood', (HX0 - 2.6, HY0 - 1, HZ0 - 2.6), (HX1 + 2.6, HY1 + 3.6, HZ1 + 1.0), hel)
        win = lambda q: (40, 52, 46) if q['j'] > 0 else (150, 180, 170)
        ch.box('Head', 'window', (HX0 + 1, HY1 - 10 * T, HZ1 + 1.0), (HX1 - 1, HY1 - 1 * T, HZ1 + 1.6), win)
        ch.box('Chest', 'tank', (-7.3, 120, -17.7), (7.3, 152, -7.3), flat(hexc('c8ccd4'), 2, 14))
        ch.box('Chest', 'tank_valve', (-2, 152, -14.6), (2, 156, -10.4), flat(hexc('3a3d48'), 2, 6))
    ch = zombie('spacesuit', clothes, extra)
    return ch


BUILD = {
    'agent_rifleman': rifleman, 'agent_sniper': sniper, 'agent_samurai': samurai, 'agent_engineer': engineer, 'agent_gunslinger': gunslinger,
    'zombie_worker': worker, 'zombie_casual': casual, 'zombie_casual2': casual2, 'zombie_suit': suit, 'zombie_punk': punk,
    'zombie_farmer': farmer, 'zombie_beach': beach, 'zombie_adventurer': adventurer, 'zombie_swat': swat, 'zombie_king': king,
    'zombie_spacesuit': spacesuit,
}

if __name__ == '__main__':
    import sys
    for name, build in BUILD.items():
        if len(sys.argv) < 2 or name in sys.argv[1:]:
            build().save()
