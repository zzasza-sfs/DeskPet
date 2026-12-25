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


def gen_gacha_machine():
    lw, lh = 24, 36
    img, p = make_grid(lw, lh)
    # Red top cap
    rect(p, lw, lh, 5, 2, 18, 5, (226, 78, 72, 255))
    rect(p, lw, lh, 7, 1, 16, 2, (248, 122, 110, 255))
    # Glass globe filled with colorful capsules
    rect(p, lw, lh, 4, 6, 19, 18, (220, 242, 252, 255))
    capsules = [
        (8, 15, (248, 196, 72, 255)),
        (13, 15, (246, 132, 168, 255)),
        (16, 14, (112, 214, 162, 255)),
        (10, 11, (118, 196, 248, 255)),
        (15, 10, (246, 156, 74, 255)),
        (7, 11, (194, 146, 242, 255)),
    ]
    for cx, cy, col in capsules:
        circle(p, lw, lh, cx, cy, 2.2, col)
        px(p, lw, lh, cx - 1, cy - 1, (255, 255, 255, 255))
    # Red lower cabinet + crank dial + chute
    rect(p, lw, lh, 4, 19, 19, 33, (222, 74, 68, 255))
    rect(p, lw, lh, 5, 20, 18, 21, (246, 116, 104, 255))
    circle(p, lw, lh, 11.5, 24.5, 2.5, (246, 236, 206, 255))
    rect(p, lw, lh, 10, 24, 13, 25, (194, 174, 132, 255))
    rect(p, lw, lh, 8, 29, 15, 32, (64, 48, 44, 255))
    rect(p, lw, lh, 3, 33, 20, 34, (172, 54, 48, 255))
    return up(add_outline(img), 48, 72)


def gen_paper_plane():
    lw, lh = 17, 12
    img, p = make_grid(lw, lh)
    for x in range(2, 15):
        top = max(2, 6 - (x - 2) // 3)
        bot = min(9, 6 + (15 - x) // 3)
        for y in range(top, bot + 1):
            col = (250, 248, 242, 255) if y <= 6 else (216, 224, 236, 255)
            px(p, lw, lh, x, y, col)
    rect(p, lw, lh, 4, 6, 14, 6, (186, 198, 216, 255))
    return up(add_outline(img), 34, 24)


def gen_laser_dot():
    lw, lh = 9, 9
    img, p = make_grid(lw, lh)
    circle(p, lw, lh, 4, 4, 3.5, (255, 76, 86, 160))
    circle(p, lw, lh, 4, 4, 2.0, (255, 92, 92, 255))
    px(p, lw, lh, 4, 4, (255, 240, 240, 255))
    return up(img, 18, 18)


def gen_gacha_figure(kind):
    lw, lh = 12, 12
    img, p = make_grid(lw, lh)
    if kind == "duck":
        circle(p, lw, lh, 6, 7.5, 3.0, (252, 212, 66, 255))
        circle(p, lw, lh, 7, 4.5, 2.2, (252, 212, 66, 255))
        rect(p, lw, lh, 9, 4, 10, 5, (246, 134, 48, 255))
        px(p, lw, lh, 7, 4, OUTLINE)
    elif kind == "robot":
        rect(p, lw, lh, 3, 2, 8, 5, (148, 178, 206, 255))
        rect(p, lw, lh, 3, 6, 8, 10, (124, 152, 184, 255))
        px(p, lw, lh, 4, 4, (255, 232, 98, 255))
        px(p, lw, lh, 7, 4, (255, 232, 98, 255))
        px(p, lw, lh, 5, 1, (242, 86, 76, 255))
        rect(p, lw, lh, 5, 7, 6, 8, (242, 198, 76, 255))
    elif kind == "ufo":
        circle(p, lw, lh, 6, 5, 2.6, (152, 232, 248, 255))
        rect(p, lw, lh, 2, 6, 9, 8, (162, 174, 192, 255))
        px(p, lw, lh, 4, 7, (255, 224, 92, 255))
        px(p, lw, lh, 7, 7, (255, 118, 166, 255))
    elif kind == "cactus":
        rect(p, lw, lh, 4, 8, 7, 10, (206, 118, 76, 255))
        rect(p, lw, lh, 4, 3, 7, 8, (96, 184, 98, 255))
        rect(p, lw, lh, 2, 5, 3, 7, (96, 184, 98, 255))
        rect(p, lw, lh, 8, 4, 9, 6, (96, 184, 98, 255))
        rect(p, lw, lh, 4, 4, 7, 5, (42, 38, 46, 255))  # sunglasses!
    elif kind == "dino":
        rect(p, lw, lh, 4, 5, 8, 9, (116, 198, 118, 255))
        rect(p, lw, lh, 6, 2, 9, 5, (116, 198, 118, 255))
        rect(p, lw, lh, 2, 7, 4, 9, (92, 168, 96, 255))
        px(p, lw, lh, 8, 3, OUTLINE)
        px(p, lw, lh, 5, 4, (246, 178, 74, 255))
        px(p, lw, lh, 4, 6, (246, 178, 74, 255))
    else:  # crystal_ball
        rect(p, lw, lh, 3, 9, 8, 10, (146, 98, 166, 255))
        circle(p, lw, lh, 5.5, 5.5, 3.4, (154, 126, 232, 255))
        px(p, lw, lh, 4, 4, (238, 234, 255, 255))
        px(p, lw, lh, 7, 6, (255, 224, 126, 255))
    return up(add_outline(img), 24, 24)


def main():
    extra = ROOT / "Assets" / "room" / "extra"
    toys = ROOT / "Assets" / "toys"
    extra.mkdir(parents=True, exist_ok=True)
    toys.mkdir(parents=True, exist_ok=True)

    gen_gacha_machine().save(extra / "furn_gacha_machine.png")
    gen_paper_plane().save(toys / "toy_paper_plane.png")
    gen_laser_dot().save(toys / "toy_laser_dot.png")
    for k in ("duck", "robot", "ufo", "cactus", "dino", "crystal_ball"):
        gen_gacha_figure(k).save(extra / f"gacha_{k}.png")
    print("v0.70.0 toys, gacha machine & 6 blindbox figures generated!")


if __name__ == "__main__":
    main()
