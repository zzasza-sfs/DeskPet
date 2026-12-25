from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
OUTLINE = (68, 46, 36, 255)


def make_grid(w, h):
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    return img, img.load()


def px(p, w, h, x, y, c):
    if 0 <= x < w and 0 <= y < h:
        p[x, y] = c


def rect(p, w, h, x0, y0, x1, y1, c):
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1):
            px(p, w, h, x, y, c)


def circle(p, w, h, cx, cy, r, c):
    r2 = r * r
    for y in range(int(cy - r - 1), int(cy + r + 2)):
        for x in range(int(cx - r - 1), int(cx + r + 2)):
            if (x - cx) ** 2 + (y - cy) ** 2 <= r2:
                px(p, w, h, x, y, c)


def add_outline(img):
    w, h = img.size
    src = img.load()
    out = img.copy()
    dst = out.load()
    for y in range(h):
        for x in range(w):
            if src[x, y][3] > 10:
                continue
            for dx, dy in ((-1, 0), (1, 0), (0, -1), (0, 1)):
                nx, ny = x + dx, y + dy
                if 0 <= nx < w and 0 <= ny < h and src[nx, ny][3] > 20:
                    dst[x, y] = OUTLINE
                    break
    return out


def up(img, w, h):
    return img.resize((w, h), Image.Resampling.NEAREST)


def gen_kitchen_counter():
    lw, lh = 36, 28
    img, p = make_grid(lw, lh)
    # Main wooden cabinet base
    rect(p, lw, lh, 2, 11, 33, 25, (236, 214, 174, 255))
    rect(p, lw, lh, 2, 11, 33, 13, (194, 138, 86, 255))
    rect(p, lw, lh, 3, 12, 32, 12, (226, 174, 118, 255))
    # Cabinet doors & oven window
    rect(p, lw, lh, 4, 15, 14, 24, (214, 188, 146, 255))
    rect(p, lw, lh, 6, 17, 12, 21, (64, 54, 48, 255))
    rect(p, lw, lh, 7, 19, 11, 20, (242, 148, 68, 255))  # oven warm glow
    rect(p, lw, lh, 17, 15, 24, 24, (222, 196, 154, 255))
    rect(p, lw, lh, 26, 15, 31, 24, (222, 196, 154, 255))
    px(p, lw, lh, 20, 19, OUTLINE)
    px(p, lw, lh, 28, 19, OUTLINE)
    # Cute red cooking pot on left burner + steam puffs
    rect(p, lw, lh, 5, 6, 13, 11, (222, 86, 72, 255))
    rect(p, lw, lh, 4, 7, 14, 8, (244, 122, 106, 255))
    rect(p, lw, lh, 6, 5, 12, 6, (186, 62, 52, 255))
    for sx, sy in ((8, 3), (9, 2), (11, 4)):
        px(p, lw, lh, sx, sy, (250, 248, 240, 255))
    # Chopping board & bowl on right
    rect(p, lw, lh, 18, 9, 25, 11, (176, 122, 74, 255))
    rect(p, lw, lh, 20, 8, 22, 9, (112, 194, 96, 255))
    rect(p, lw, lh, 27, 8, 32, 11, (250, 246, 232, 255))
    rect(p, lw, lh, 28, 7, 31, 8, (248, 196, 86, 255))
    return up(add_outline(img), 72, 56)


def gen_easel():
    lw, lh = 22, 33
    img, p = make_grid(lw, lh)
    wood = (176, 124, 76, 255)
    # Tripod legs
    for y in range(6, 31):
        px(p, lw, lh, 10, y, wood)
        px(p, lw, lh, 11, y, wood)
    for step in range(0, 16):
        px(p, lw, lh, 8 - step // 3, 16 + step, wood)
        px(p, lw, lh, 13 + step // 3, 16 + step, wood)
    # Canvas frame
    rect(p, lw, lh, 4, 5, 17, 19, (250, 246, 236, 255))
    # Colorful pixel landscape painting on canvas
    rect(p, lw, lh, 5, 6, 16, 12, (132, 202, 246, 255))
    circle(p, lw, lh, 13.5, 8.5, 2.0, (255, 224, 96, 255))
    rect(p, lw, lh, 5, 13, 16, 18, (118, 192, 108, 255))
    rect(p, lw, lh, 8, 11, 12, 13, (248, 176, 198, 255))
    # Ledge
    rect(p, lw, lh, 3, 19, 18, 20, (148, 98, 56, 255))
    return up(add_outline(img), 44, 66)


def gen_dish(kind):
    lw, lh = 14, 14
    img, p = make_grid(lw, lh)
    if kind == "star_pudding":
        rect(p, lw, lh, 2, 10, 11, 11, (248, 246, 238, 255))
        rect(p, lw, lh, 4, 6, 9, 10, (254, 214, 108, 255))
        rect(p, lw, lh, 5, 4, 8, 6, (164, 92, 46, 255))
        px(p, lw, lh, 7, 3, (255, 242, 136, 255))
    elif kind == "sakura_latte":
        rect(p, lw, lh, 4, 5, 9, 11, (248, 242, 234, 255))
        rect(p, lw, lh, 5, 6, 8, 10, (248, 186, 206, 255))
        rect(p, lw, lh, 10, 6, 11, 9, (248, 242, 234, 255))
        rect(p, lw, lh, 5, 4, 8, 5, (255, 248, 246, 255))
        px(p, lw, lh, 7, 4, (244, 138, 176, 255))
    elif kind == "mint_ramen":
        rect(p, lw, lh, 2, 7, 11, 11, (218, 86, 74, 255))
        rect(p, lw, lh, 3, 6, 10, 7, (250, 214, 114, 255))
        rect(p, lw, lh, 4, 4, 6, 6, (98, 198, 134, 255))
        rect(p, lw, lh, 8, 5, 10, 6, (252, 248, 236, 255))
        px(p, lw, lh, 9, 5, (244, 162, 62, 255))
    elif kind == "glow_soup":
        rect(p, lw, lh, 2, 7, 11, 11, (112, 138, 172, 255))
        rect(p, lw, lh, 3, 6, 10, 7, (118, 212, 246, 255))
        px(p, lw, lh, 5, 5, (212, 248, 255, 255))
        px(p, lw, lh, 8, 5, (212, 248, 255, 255))
    elif kind == "midnight_espresso":
        rect(p, lw, lh, 3, 5, 9, 11, (64, 52, 48, 255))
        rect(p, lw, lh, 10, 6, 11, 9, (64, 52, 48, 255))
        rect(p, lw, lh, 4, 6, 8, 7, (152, 92, 54, 255))
        px(p, lw, lh, 5, 3, (238, 232, 220, 255))
        px(p, lw, lh, 7, 2, (238, 232, 220, 255))
    else:  # rainbow_bento
        rect(p, lw, lh, 2, 4, 11, 11, (166, 98, 56, 255))
        rect(p, lw, lh, 3, 5, 6, 10, (252, 248, 238, 255))
        px(p, lw, lh, 5, 7, (236, 78, 66, 255))
        rect(p, lw, lh, 7, 5, 10, 7, (248, 174, 200, 255))
        rect(p, lw, lh, 7, 8, 10, 10, (116, 206, 138, 255))
    return up(add_outline(img), 28, 28)


def main():
    extra = ROOT / "Assets" / "room" / "extra"
    kitchen = ROOT / "Assets" / "kitchen"
    extra.mkdir(parents=True, exist_ok=True)
    kitchen.mkdir(parents=True, exist_ok=True)

    gen_kitchen_counter().save(extra / "furn_kitchen_counter.png")
    gen_easel().save(extra / "furn_easel.png")
    for d in ("star_pudding", "sakura_latte", "mint_ramen", "glow_soup", "midnight_espresso", "rainbow_bento"):
        gen_dish(d).save(kitchen / f"dish_{d}.png")
    print("v0.50.0 kitchen & career pixel assets generated!")


if __name__ == "__main__":
    main()
