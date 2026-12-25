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


def gen_sakura_bonsai():
    lw, lh = 22, 24
    img, p = make_grid(lw, lh)
    # Ceramic blue-gray bonsai tray
    rect(p, lw, lh, 5, 18, 16, 21, (108, 146, 172, 255))
    rect(p, lw, lh, 4, 17, 17, 18, (144, 182, 206, 255))
    rect(p, lw, lh, 6, 17, 15, 17, (112, 82, 58, 255))
    # Gnarled trunk
    rect(p, lw, lh, 10, 12, 12, 17, (124, 78, 52, 255))
    rect(p, lw, lh, 8, 10, 11, 13, (124, 78, 52, 255))
    rect(p, lw, lh, 12, 9, 14, 12, (148, 96, 66, 255))
    # Sakura blossom canopy
    circle(p, lw, lh, 7.5, 9, 4.0, (246, 158, 188, 255))
    circle(p, lw, lh, 13.5, 7.5, 4.3, (252, 182, 206, 255))
    circle(p, lw, lh, 10.5, 5.5, 3.6, (255, 208, 224, 255))
    for bx, by in ((6, 8), (11, 5), (15, 7), (9, 10), (13, 9)):
        px(p, lw, lh, bx, by, (255, 242, 248, 255))
    return up(add_outline(img), 44, 48)


def gen_star_projector():
    lw, lh = 18, 20
    img, p = make_grid(lw, lh)
    # Base pod
    rect(p, lw, lh, 4, 13, 13, 17, (84, 96, 148, 255))
    rect(p, lw, lh, 5, 14, 12, 14, (132, 148, 204, 255))
    # Glass star dome
    circle(p, lw, lh, 8.5, 10.5, 4.6, (44, 58, 112, 255))
    circle(p, lw, lh, 8.5, 10.0, 3.4, (78, 118, 202, 255))
    # Projected golden stars
    for sx, sy in ((8, 9), (10, 11), (6, 10), (5, 4), (9, 2), (13, 4)):
        px(p, lw, lh, sx, sy, (255, 232, 124, 255))
    px(p, lw, lh, 11, 15, (112, 242, 255, 255))
    return up(add_outline(img), 36, 40)


def gen_cyber_poster():
    lw, lh = 20, 24
    img, p = make_grid(lw, lh)
    rect(p, lw, lh, 2, 2, 17, 21, (34, 38, 66, 255))
    rect(p, lw, lh, 3, 3, 16, 20, (48, 42, 92, 255))
    # Neon synth sun & grid
    circle(p, lw, lh, 9.5, 9.5, 4.2, (255, 112, 168, 255))
    rect(p, lw, lh, 5, 10, 14, 10, (255, 202, 98, 255))
    rect(p, lw, lh, 3, 14, 16, 14, (98, 236, 255, 255))
    rect(p, lw, lh, 3, 17, 16, 17, (98, 236, 255, 255))
    for vx in (6, 10, 13):
        rect(p, lw, lh, vx, 14, vx, 20, (98, 236, 255, 255))
    return up(add_outline(img), 40, 48)


def gen_lucky_cat():
    lw, lh = 16, 18
    img, p = make_grid(lw, lh)
    # Red cushion
    rect(p, lw, lh, 2, 14, 13, 16, (214, 68, 62, 255))
    # White cat body & head
    circle(p, lw, lh, 7.5, 11, 4.0, (252, 248, 238, 255))
    circle(p, lw, lh, 7.5, 6.5, 3.5, (252, 248, 238, 255))
    # Ears
    rect(p, lw, lh, 4, 2, 5, 4, (252, 248, 238, 255))
    rect(p, lw, lh, 10, 2, 11, 4, (252, 248, 238, 255))
    px(p, lw, lh, 4, 3, (244, 152, 162, 255))
    px(p, lw, lh, 11, 3, (244, 152, 162, 255))
    # Raised beckoning paw
    rect(p, lw, lh, 11, 7, 12, 10, (252, 248, 238, 255))
    # Red collar + gold coin belly
    rect(p, lw, lh, 5, 9, 10, 9, (224, 68, 62, 255))
    rect(p, lw, lh, 6, 10, 9, 13, (248, 202, 74, 255))
    px(p, lw, lh, 6, 6, OUTLINE)
    px(p, lw, lh, 9, 6, OUTLINE)
    return up(add_outline(img), 32, 36)


def gen_ship_bottle():
    lw, lh = 22, 16
    img, p = make_grid(lw, lh)
    # Stand
    rect(p, lw, lh, 5, 13, 16, 14, (148, 96, 58, 255))
    # Glass bottle
    rect(p, lw, lh, 4, 5, 17, 12, (194, 236, 248, 255))
    rect(p, lw, lh, 18, 7, 20, 10, (172, 218, 236, 255))
    rect(p, lw, lh, 20, 7, 20, 10, (186, 128, 74, 255))  # cork
    # Mini ocean & sailboat inside
    rect(p, lw, lh, 5, 10, 16, 11, (76, 158, 218, 255))
    rect(p, lw, lh, 8, 9, 13, 10, (138, 86, 52, 255))
    rect(p, lw, lh, 9, 6, 12, 8, (255, 252, 240, 255))
    rect(p, lw, lh, 10, 5, 10, 9, (112, 68, 42, 255))
    return up(add_outline(img), 44, 32)


def gen_lantern_scroll():
    lw, lh = 16, 24
    img, p = make_grid(lw, lh)
    # Hanging scroll
    rect(p, lw, lh, 3, 2, 12, 3, (146, 98, 58, 255))
    rect(p, lw, lh, 4, 4, 11, 19, (250, 240, 214, 255))
    rect(p, lw, lh, 3, 20, 12, 21, (146, 98, 58, 255))
    # Red sun & mountain motif
    circle(p, lw, lh, 7.5, 9.5, 2.6, (226, 86, 74, 255))
    rect(p, lw, lh, 5, 14, 10, 17, (118, 148, 122, 255))
    rect(p, lw, lh, 6, 13, 9, 14, (118, 148, 122, 255))
    return up(add_outline(img), 32, 48)


def main():
    extra = ROOT / "Assets" / "room" / "extra"
    extra.mkdir(parents=True, exist_ok=True)
    gen_sakura_bonsai().save(extra / "furn_sakura_bonsai.png")
    gen_star_projector().save(extra / "furn_star_projector.png")
    gen_cyber_poster().save(extra / "furn_cyber_poster.png")
    gen_lucky_cat().save(extra / "furn_lucky_cat.png")
    gen_ship_bottle().save(extra / "furn_ship_bottle.png")
    gen_lantern_scroll().save(extra / "furn_lantern_scroll.png")
    print("v0.40.0 hidden furniture pixel assets generated!")


if __name__ == "__main__":
    main()
