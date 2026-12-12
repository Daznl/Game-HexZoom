# Draws the settlements for the map, by script (no generated art): calm top-down clusters of roofs on a patch of trodden ground,
# in five sizes (camp, village, town, city, great city), the way make_art.py draws the resource icons.
#   py art-source/make_settlements.py godot/art
# Writes godot/art/settlements/: <Size>.png (the picture), <Size>Mask.png (white where a roof is: the game tints those with the race's
# colour, so the pictures themselves are neutral), and Capital.png (a gold pennant, laid over a capital's picture).
# 48 x 48 pixels each, the settlement in the middle, see-through round it. Roofs are pale grey so the tint shows; the rest is earth, wood, stone.
import os, random, sys
from PIL import Image

out = sys.argv[1] if len(sys.argv) > 1 else 'godot/art'
os.makedirs(f'{out}/settlements', exist_ok=True)
N = 48

def h(s): return tuple(int(s[i:i+2], 16) for i in (0, 2, 4))
DIRT = [h('b59d73'), h('a78f66')]     # trodden ground, two tones
DIRT_EDGE = h('9a8a62')
ROOF_LIGHT, ROOF_DARK = h('e4dfd6'), h('b3aca1')   # neutral: the game multiplies these by the race's colour
WALL = h('7d6a55')
SHADOW = h('4a4033')
STONE_L, STONE_D = h('b9b4aa'), h('8f8a80')
GREEN = h('6f8f4e')
GOLD, GOLD_D = h('f2c230'), h('a8791a')
POLE = h('5a4630')


class Canvas:
    def __init__(self):
        self.colour = Image.new('RGBA', (N, N), (0, 0, 0, 0))
        self.mask = Image.new('RGBA', (N, N), (0, 0, 0, 0))

    def put(self, x, y, c, roof=False):
        if 0 <= x < N and 0 <= y < N:
            self.colour.putpixel((x, y), c + (255,))
            self.mask.putpixel((x, y), (255, 255, 255, 255) if roof else (0, 0, 0, 255))

    def get(self, x, y):
        return self.colour.getpixel((x, y))


def ground(cv, rng, radius_x, radius_y):
    # a patch of trodden earth with a ragged edge: two tones, no outline, so it sits quietly on any land
    cx = cy = N / 2
    for y in range(N):
        for x in range(N):
            dx, dy = (x + 0.5 - cx) / radius_x, (y + 0.5 - cy) / radius_y
            d = (dx * dx + dy * dy) ** 0.5 + (rng.random() - 0.5) * 0.18
            if d < 0.78:
                cv.put(x, y, DIRT[(x + y + (1 if rng.random() < 0.25 else 0)) % 2 if d < 0.6 else 0])
            elif d < 0.95 and rng.random() < 0.55:
                cv.put(x, y, DIRT_EDGE)


def house(cv, x, y, w, hgt, horizontal=True):
    # a roof seen from above: a light half and a dark half either side of the ridge, a shadow on the ground to the lower right
    for i in range(w):
        for j in range(hgt):
            cv.put(x + i + 1, y + j + 1, SHADOW) if cv.get(x + i + 1, y + j + 1)[3] else None
    for i in range(w):
        for j in range(hgt):
            top = (j < hgt / 2) if horizontal else (i < w / 2)
            cv.put(x + i, y + j, ROOF_LIGHT if top else ROOF_DARK, roof=True)
    # the walls show a pixel along the bottom
    for i in range(w):
        cv.put(x + i, y + hgt, WALL)


def free(cv, x, y, w, hgt, gap=1):
    for i in range(-gap, w + gap + 1):
        for j in range(-gap, hgt + gap + 2):
            xx, yy = x + i, y + j
            if 0 <= xx < N and 0 <= yy < N and cv.mask.getpixel((xx, yy))[0] == 255:
                return False
            if 0 <= xx < N and 0 <= yy < N and cv.get(xx, yy)[:3] == WALL:
                return False
    return True


def scatter(cv, rng, count, radius, sizes, keep_clear=0.0):
    placed = 0
    tries = 0
    while placed < count and tries < 4000:
        tries += 1
        w, hgt = rng.choice(sizes)
        if rng.random() < 0.5: w, hgt = hgt, w
        a = rng.random() * 6.2832
        r = (rng.random() ** 0.6) * radius
        x = int(N / 2 + r * 1.15 * __import__('math').cos(a) - w / 2)
        y = int(N / 2 + r * 0.9 * __import__('math').sin(a) - hgt / 2)
        if (((x + w / 2 - N / 2) ** 2 + (y + hgt / 2 - N / 2) ** 2) ** 0.5) < keep_clear: continue
        if not free(cv, x, y, w, hgt): continue
        house(cv, x, y, w, hgt, w >= hgt)
        placed += 1


def tree(cv, x, y):
    for dx, dy in [(0, 0), (1, 0), (0, 1), (1, 1), (-1, 0), (0, -1)]:
        cv.put(x + dx, y + dy, GREEN)


def ring(cv, radius_x, radius_y, gaps=((0, 1),), thick=1):
    # a low wall of stone round a settlement, with a gate or two
    import math
    for k in range(720):
        a = k / 720 * 2 * math.pi
        if any(abs(((a - g[0] * math.pi / 2 + math.pi) % (2 * math.pi)) - math.pi) < 0.09 for g in gaps): continue
        x = int(N / 2 + math.cos(a) * radius_x)
        y = int(N / 2 + math.sin(a) * radius_y)
        for t in range(thick):
            cv.put(x, y + t, STONE_L if math.sin(a) < 0.2 else STONE_D)


def camp():
    rng = random.Random(1)
    cv = Canvas()
    ground(cv, rng, 11, 9)
    house(cv, 19, 20, 5, 4, True)    # two huts and a fire
    house(cv, 26, 24, 4, 4, False)
    cv.put(23, 28, (212, 98, 38)); cv.put(24, 28, (242, 168, 60)); cv.put(23, 29, SHADOW)
    tree(cv, 14, 17)
    return cv


def village():
    rng = random.Random(2)
    cv = Canvas()
    ground(cv, rng, 15, 12)
    scatter(cv, rng, 6, 8, [(5, 4), (4, 4), (6, 4)])
    for x, y in [(12, 18), (33, 29), (31, 14)]: tree(cv, x, y)
    return cv


def town():
    rng = random.Random(3)
    cv = Canvas()
    ground(cv, rng, 19, 15)
    house(cv, 20, 21, 8, 5, True)    # a hall in the middle
    scatter(cv, rng, 10, 11, [(5, 4), (6, 4), (4, 4)], keep_clear=4)
    for x, y in [(9, 22), (38, 25), (23, 7)]: tree(cv, x, y)
    return cv


def city():
    rng = random.Random(4)
    cv = Canvas()
    ground(cv, rng, 22, 18)
    ring(cv, 19, 15, gaps=((0, 1), (1, 1)))
    house(cv, 20, 20, 9, 6, True)    # a great hall
    scatter(cv, rng, 17, 13, [(5, 4), (6, 4), (4, 4), (4, 5)], keep_clear=5.5)
    return cv


def great_city():
    rng = random.Random(5)
    cv = Canvas()
    ground(cv, rng, 24, 21)
    ring(cv, 22, 19, gaps=((0, 1), (2, 1)), thick=2)
    ring(cv, 14, 11, gaps=((1, 1),))
    house(cv, 19, 19, 10, 7, True)   # a keep, with a smaller roof on top
    for i in range(4):
        for j in range(3):
            cv.put(22 + i, 21 + j, ROOF_LIGHT, roof=True)
    scatter(cv, rng, 26, 16, [(4, 3), (5, 4), (4, 4), (6, 4)], keep_clear=7)
    return cv


def capital():
    cv = Canvas()
    for y in range(4, 16): cv.put(35, y, POLE)             # a pole with a pennant, top right
    for i in range(7):
        for j in range(4 - i // 2):
            cv.put(36 + i, 4 + j, GOLD if j < 2 else GOLD_D)
    cv.put(35, 3, GOLD)
    return cv


for name, make in [('Camp', camp), ('Village', village), ('Town', town), ('City', city), ('GreatCity', great_city), ('Capital', capital)]:
    cv = make()
    cv.colour.save(f'{out}/settlements/{name}.png')
    if name != 'Capital':
        cv.mask.save(f'{out}/settlements/{name}Mask.png')
print('drawn', out + '/settlements')
