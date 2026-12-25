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


def gen_mailbox():
    lw, lh = 18, 27
    img, p = make_grid(lw, lh)
    # Post
    rect(p, lw, lh, 8, 13, 10, 25, (156, 106, 66, 255))
    rect(p, lw, lh, 6, 24, 12, 25, (124, 82, 48, 255))
    # Cute red arched mailbox body
    rect(p, lw, lh, 3, 5, 14, 13, (218, 78, 68, 255))
    rect(p, lw, lh, 4, 4, 13, 5, (242, 114, 98, 255))
    # Mail slot & protruding cream letter
    rect(p, lw, lh, 5, 8, 12, 9, (58, 42, 36, 255))
    rect(p, lw, lh, 6, 7, 11, 8, (254, 248, 232, 255))
    px(p, lw, lh, 8, 8, (232, 84, 96, 255))
    # Little golden flag on side
    rect(p, lw, lh, 15, 5, 15, 10, (244, 198, 72, 255))
    rect(p, lw, lh, 15, 4, 16, 6, (244, 198, 72, 255))
    return up(add_outline(img), 36, 54)


def gen_visitor(kind):
    lw, lh = 27, 30
    img, p = make_grid(lw, lh)
    if kind == "cat":
        fur = (242, 164, 78, 255)
        belly = (255, 242, 214, 255)
        stripe = (202, 116, 46, 255)
        circle(p, lw, lh, 13, 19, 6.2, fur)
        circle(p, lw, lh, 13, 21, 3.8, belly)
        circle(p, lw, lh, 13, 11, 5.4, fur)
        # Ears
        rect(p, lw, lh, 8, 4, 10, 8, fur)
        rect(p, lw, lh, 16, 4, 18, 8, fur)
        px(p, lw, lh, 9, 6, (246, 162, 174, 255))
        px(p, lw, lh, 17, 6, (246, 162, 174, 255))
        # Stripes & tail
        rect(p, lw, lh, 12, 6, 14, 7, stripe)
        rect(p, lw, lh, 19, 17, 22, 19, fur)
        rect(p, lw, lh, 21, 14, 22, 18, fur)
        # Eyes & nose
        px(p, lw, lh, 11, 11, OUTLINE)
        px(p, lw, lh, 15, 11, OUTLINE)
        px(p, lw, lh, 13, 12, (238, 126, 136, 255))
        # Paws
        rect(p, lw, lh, 9, 25, 11, 27, belly)
        rect(p, lw, lh, 15, 25, 17, 27, belly)
    elif kind == "pigeon":
        body = (242, 246, 250, 255)
        wing = (188, 206, 224, 255)
        circle(p, lw, lh, 13, 19, 6.2, body)
        circle(p, lw, lh, 13, 11, 4.8, body)
        circle(p, lw, lh, 16, 19, 3.6, wing)
        # Postman mini blue cap & satchel
        rect(p, lw, lh, 9, 5, 17, 7, (78, 134, 206, 255))
        rect(p, lw, lh, 12, 6, 18, 7, (58, 106, 176, 255))
        rect(p, lw, lh, 8, 18, 12, 22, (196, 134, 72, 255))
        # Beak, eye, feet
        px(p, lw, lh, 11, 10, OUTLINE)
        px(p, lw, lh, 15, 10, OUTLINE)
        rect(p, lw, lh, 12, 12, 14, 13, (246, 172, 58, 255))
        rect(p, lw, lh, 10, 25, 11, 27, (238, 142, 76, 255))
        rect(p, lw, lh, 15, 25, 16, 27, (238, 142, 76, 255))
    elif kind == "snowman":
        snow = (242, 249, 255, 255)
        circle(p, lw, lh, 13, 20, 6.4, snow)
        circle(p, lw, lh, 13, 11, 4.9, snow)
        rect(p, lw, lh, 8, 15, 18, 16, (94, 172, 232, 255))
        rect(p, lw, lh, 15, 17, 17, 21, (72, 148, 212, 255))
        rect(p, lw, lh, 9, 4, 17, 7, (76, 146, 212, 255))
        px(p, lw, lh, 11, 11, OUTLINE)
        px(p, lw, lh, 15, 11, OUTLINE)
        rect(p, lw, lh, 13, 12, 15, 12, (246, 142, 48, 255))
    elif kind == "fox":
        fox = (236, 118, 56, 255)
        cream = (255, 244, 222, 255)
        circle(p, lw, lh, 13, 19, 5.8, fox)
        circle(p, lw, lh, 13, 21, 3.4, cream)
        circle(p, lw, lh, 13, 11, 5.3, fox)
        rect(p, lw, lh, 8, 12, 18, 14, cream)
        # Tall pointy ears + neon visor
        rect(p, lw, lh, 8, 3, 10, 7, fox)
        rect(p, lw, lh, 16, 3, 18, 7, fox)
        rect(p, lw, lh, 9, 9, 17, 10, (98, 234, 255, 255))
        # Fluffy tail
        circle(p, lw, lh, 21, 20, 3.6, fox)
        circle(p, lw, lh, 22, 18, 1.8, cream)
        rect(p, lw, lh, 9, 25, 11, 27, (68, 52, 48, 255))
        rect(p, lw, lh, 15, 25, 17, 27, (68, 52, 48, 255))
    elif kind == "shiba":
        gold = (232, 174, 96, 255)
        cream = (255, 246, 226, 255)
        circle(p, lw, lh, 13, 19, 6.2, gold)
        circle(p, lw, lh, 13, 21, 4.0, cream)
        circle(p, lw, lh, 13, 11, 5.6, gold)
        rect(p, lw, lh, 9, 12, 17, 15, cream)
        rect(p, lw, lh, 8, 4, 10, 7, gold)
        rect(p, lw, lh, 16, 4, 18, 7, gold)
        # Little jazz beret
        rect(p, lw, lh, 9, 4, 17, 6, (112, 68, 92, 255))
        px(p, lw, lh, 11, 11, OUTLINE)
        px(p, lw, lh, 15, 11, OUTLINE)
        px(p, lw, lh, 13, 12, OUTLINE)
        rect(p, lw, lh, 9, 25, 11, 27, cream)
        rect(p, lw, lh, 15, 25, 17, 27, cream)
    else:  # hedgehog
        quill = (132, 92, 66, 255)
        face = (248, 226, 192, 255)
        circle(p, lw, lh, 13, 17, 7.2, quill)
        circle(p, lw, lh, 13, 14, 5.4, face)
        circle(p, lw, lh, 13, 20, 4.8, face)
        # Tiny green sprout on head
        rect(p, lw, lh, 13, 5, 13, 8, (88, 176, 84, 255))
        rect(p, lw, lh, 11, 5, 15, 6, (124, 206, 108, 255))
        px(p, lw, lh, 11, 13, OUTLINE)
        px(p, lw, lh, 15, 13, OUTLINE)
        px(p, lw, lh, 13, 14, (102, 68, 52, 255))
        rect(p, lw, lh, 9, 25, 11, 27, (176, 124, 88, 255))
        rect(p, lw, lh, 15, 25, 17, 27, (176, 124, 88, 255))

    return up(add_outline(img), 54, 60)


def main():
    extra = ROOT / "Assets" / "room" / "extra"
    vis = ROOT / "Assets" / "visitors"
    extra.mkdir(parents=True, exist_ok=True)
    vis.mkdir(parents=True, exist_ok=True)

    gen_mailbox().save(extra / "furn_mailbox.png")
    for k in ("cat", "pigeon", "snowman", "fox", "shiba", "hedgehog"):
        gen_visitor(k).save(vis / f"visitor_{k}.png")
    print("v0.60.0 visitor & mailbox pixel assets generated!")


if __name__ == "__main__":
    main()
