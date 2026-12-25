from pathlib import Path
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parent.parent
OUTLINE = (68, 46, 36, 255)  # #442E24 warm brown pixel outline


def make_grid(w: int, h: int):
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    return img, img.load()


def px(pix, w, h, x, y, color):
    if 0 <= x < w and 0 <= y < h:
        pix[x, y] = color


def rect(pix, w, h, x0, y0, x1, y1, color):
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1):
            px(pix, w, h, x, y, color)


def outline_box(pix, w, h, x0, y0, x1, y1, fill, border=OUTLINE):
    rect(pix, w, h, x0, y0, x1, y1, border)
    if x1 - x0 >= 2 and y1 - y0 >= 2:
        rect(pix, w, h, x0 + 1, y0 + 1, x1 - 1, y1 - 1, fill)


def circle(pix, w, h, cx, cy, r, color):
    r2 = r * r
    for y in range(int(cy - r - 1), int(cy + r + 2)):
        for x in range(int(cx - r - 1), int(cx + r + 2)):
            if (x - cx) ** 2 + (y - cy) ** 2 <= r2:
                px(pix, w, h, x, y, color)


def add_pixel_outline(img: Image.Image, outline_color=OUTLINE):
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
                    dst[x, y] = outline_color
                    break
    return out


def upscale(img: Image.Image, w: int, h: int) -> Image.Image:
    return img.resize((w, h), Image.Resampling.NEAREST)


def gen_fireplace(lit: bool) -> Image.Image:
    lw, lh = 31, 32
    img, p = make_grid(lw, lh)
    # Chimney top
    outline_box(p, lw, lh, 8, 1, 22, 8, (186, 108, 86, 255))
    # Brick lines on chimney
    for x in (11, 15, 19):
        px(p, lw, lh, x, 4, (148, 78, 60, 255))
    rect(p, lw, lh, 9, 5, 21, 5, (148, 78, 60, 255))

    # Mantle shelf (top surface for souvenirs!)
    outline_box(p, lw, lh, 2, 7, 28, 11, (182, 128, 78, 255))
    rect(p, lw, lh, 3, 8, 27, 8, (224, 174, 114, 255))

    # Main brick body
    outline_box(p, lw, lh, 4, 11, 26, 29, (194, 112, 88, 255))
    for by in (15, 19, 23, 27):
        rect(p, lw, lh, 5, by, 25, by, (152, 82, 64, 255))
    for bx in (8, 22):
        px(p, lw, lh, bx, 13, (152, 82, 64, 255))
        px(p, lw, lh, bx, 21, (152, 82, 64, 255))

    # Hearth base
    outline_box(p, lw, lh, 2, 28, 28, 31, (142, 128, 122, 255))
    rect(p, lw, lh, 3, 29, 27, 29, (186, 174, 166, 255))

    # Firebox cavity
    cavity = (48, 32, 28, 255) if lit else (56, 52, 54, 255)
    outline_box(p, lw, lh, 9, 16, 21, 28, cavity)

    # Logs inside hearth
    rect(p, lw, lh, 11, 25, 19, 27, (112, 68, 42, 255))
    rect(p, lw, lh, 12, 24, 18, 25, (138, 86, 52, 255))
    if lit:
        # Warm glowing flame layers
        circle(p, lw, lh, 15, 22.5, 4.2, (242, 112, 42, 255))
        circle(p, lw, lh, 15, 22.0, 2.9, (255, 184, 58, 255))
        circle(p, lw, lh, 15, 23.0, 1.6, (255, 244, 174, 255))
        px(p, lw, lh, 15, 17, (255, 172, 58, 255))
        px(p, lw, lh, 13, 19, (242, 112, 42, 255))
        px(p, lw, lh, 17, 19, (255, 184, 58, 255))
        # Subtle warm brick reflection
        rect(p, lw, lh, 10, 28, 20, 28, (218, 132, 74, 255))
    else:
        # Unlit cold ash speckles (100% opaque off state!)
        for ax in (11, 14, 17, 19):
            px(p, lw, lh, ax, 27, (110, 106, 108, 255))

    return upscale(img, 62, 64)


def gen_fan(state: str) -> Image.Image:
    lw, lh = 18, 24
    img, p = make_grid(lw, lh)
    mint = (128, 196, 174, 255) if state != "off" else (140, 166, 158, 255)
    mint_hi = (176, 228, 210, 255) if state != "off" else (168, 190, 184, 255)
    mint_dk = (86, 146, 128, 255) if state != "off" else (96, 118, 112, 255)

    # Stand & base
    outline_box(p, lw, lh, 4, 20, 13, 23, mint)
    rect(p, lw, lh, 5, 21, 12, 21, mint_hi)
    outline_box(p, lw, lh, 7, 14, 10, 20, mint_dk)

    # Fan cage outer ring
    circle(p, lw, lh, 8.5, 8.5, 7.2, OUTLINE)
    circle(p, lw, lh, 8.5, 8.5, 6.2, (238, 244, 240, 255))

    # Blades
    blade = (102, 178, 164, 255) if state != "off" else (130, 150, 146, 255)
    if state == "on_0":
        rect(p, lw, lh, 7, 3, 10, 14, blade)
        rect(p, lw, lh, 3, 7, 14, 10, (176, 224, 214, 255))
    elif state == "on_1":
        for d in range(-4, 5):
            px(p, lw, lh, 8 + d, 8 + d, blade)
            px(p, lw, lh, 9 + d, 8 + d, blade)
            px(p, lw, lh, 8 + d, 8 - d, blade)
            px(p, lw, lh, 9 + d, 8 - d, blade)
    else:
        rect(p, lw, lh, 8, 4, 9, 13, blade)
        rect(p, lw, lh, 4, 8, 13, 9, blade)

    # Center hub & subtle cage spokes
    circle(p, lw, lh, 8.5, 8.5, 1.8, mint_dk)
    px(p, lw, lh, 8, 8, mint_hi)
    # Indicator LED on base
    px(p, lw, lh, 11, 22, (98, 232, 146, 255) if state != "off" else (112, 104, 100, 255))
    return upscale(img, 36, 48)


def gen_greenhouse_rack() -> Image.Image:
    lw, lh = 33, 37
    img, p = make_grid(lw, lh)
    wood = (182, 130, 82, 255)
    wood_hi = (220, 172, 118, 255)
    wood_dk = (132, 88, 52, 255)

    # Side vertical posts
    outline_box(p, lw, lh, 2, 3, 5, 35, wood)
    outline_box(p, lw, lh, 27, 3, 30, 35, wood)
    # Top arch rail
    outline_box(p, lw, lh, 2, 2, 30, 5, wood_hi)
    # 3 shelves
    for sy in (14, 24, 33):
        outline_box(p, lw, lh, 3, sy, 29, sy + 2, wood)
        rect(p, lw, lh, 4, sy + 1, 28, sy + 1, wood_hi)

    # Cute mini terracotta pots & greenery on shelves
    pots = [
        (7, 10, (106, 186, 88, 255), (238, 92, 76, 255)),
        (15, 10, (124, 202, 112, 255), (255, 214, 92, 255)),
        (23, 10, (98, 174, 136, 255), (248, 166, 194, 255)),
        (9, 20, (112, 192, 96, 255), (120, 224, 248, 255)),
        (20, 20, (132, 196, 98, 255), (168, 116, 78, 255)),
        (14, 29, (96, 184, 114, 255), (242, 182, 76, 255)),
    ]
    for cx, by, leaf, accent in pots:
        outline_box(p, lw, lh, cx - 2, by + 1, cx + 2, by + 4, (206, 118, 76, 255))
        rect(p, lw, lh, cx - 2, by + 1, cx + 2, by + 1, (232, 148, 102, 255))
        circle(p, lw, lh, cx, by - 1, 2.5, leaf)
        px(p, lw, lh, cx, by - 2, accent)
        px(p, lw, lh, cx + 1, by - 1, accent)

    # Tiny watering can on bottom left
    outline_box(p, lw, lh, 6, 29, 10, 32, (116, 186, 214, 255))
    px(p, lw, lh, 11, 30, OUTLINE)
    px(p, lw, lh, 12, 29, (116, 186, 214, 255))

    return upscale(img, 66, 74)


def gen_umbrella() -> Image.Image:
    # 179x220 aligned with WearImage coordinates (head sits around x=52..106, y=54..82)
    img = Image.new("RGBA", (179, 220), (0, 0, 0, 0))
    # Draw on logical 2px pixel scale (90x110) then upscale nearest
    lw, lh = 90, 110
    lo, p = make_grid(lw, lh)
    # Umbrella canopy centered above head x=39 (logical -> 78px), y=10..26 (logical -> 20..52px)
    cx, top_y = 39, 10
    for dy in range(0, 14):
        half = int((dy * 1.95) + 4) if dy < 10 else 22
        y = top_y + dy
        for x in range(cx - half, cx + half + 1):
            # Striped warm yellow & cream canopy
            stripe = ((x - cx + 24) // 6) % 2
            col = (252, 206, 72, 255) if stripe == 0 else (255, 236, 148, 255)
            if dy < 3:
                col = (255, 242, 176, 255)
            px(p, lw, lh, x, y, col)
    # Scalloped bottom trim
    for x in range(cx - 22, cx + 23):
        if abs((x - cx) % 6) < 4:
            px(p, lw, lh, x, top_y + 14, (236, 172, 46, 255))
    # Tip & shaft (goes down right side of head neatly)
    rect(p, lw, lh, cx, top_y - 2, cx + 1, top_y, (166, 108, 62, 255))
    rect(p, lw, lh, cx + 11, top_y + 14, cx + 12, top_y + 39, (158, 102, 58, 255))
    # Curved handle
    rect(p, lw, lh, cx + 9, top_y + 39, cx + 12, top_y + 40, (124, 76, 42, 255))
    px(p, lw, lh, cx + 9, top_y + 38, (124, 76, 42, 255))

    lo = add_pixel_outline(lo)
    up = upscale(lo, 180, 220).crop((0, 0, 179, 220))
    img.paste(up, (0, 0))
    return img


def gen_snowman() -> Image.Image:
    lw, lh = 22, 26
    img, p = make_grid(lw, lh)
    snow = (244, 249, 255, 255)
    shade = (204, 222, 240, 255)
    # Body & head snowballs
    circle(p, lw, lh, 11, 18.5, 6.2, snow)
    circle(p, lw, lh, 11, 9.5, 4.4, snow)
    # Soft snow shading
    for y in range(15, 24):
        for x in range(13, 18):
            if p[x, y][3] > 0:
                p[x, y] = shade
    # Little red bucket hat
    rect(p, lw, lh, 7, 3, 15, 5, (218, 76, 68, 255))
    rect(p, lw, lh, 8, 2, 14, 3, (242, 108, 96, 255))
    # Cozy red scarf
    rect(p, lw, lh, 7, 13, 15, 14, (224, 78, 70, 255))
    rect(p, lw, lh, 13, 15, 14, 18, (206, 62, 56, 255))
    # Coal eyes & carrot nose & buttons
    px(p, lw, lh, 9, 9, OUTLINE)
    px(p, lw, lh, 13, 9, OUTLINE)
    rect(p, lw, lh, 11, 10, 13, 10, (246, 142, 48, 255))
    px(p, lw, lh, 11, 17, OUTLINE)
    px(p, lw, lh, 11, 20, OUTLINE)
    # Twig arms
    rect(p, lw, lh, 3, 16, 5, 16, (132, 86, 54, 255))
    px(p, lw, lh, 2, 15, (132, 86, 54, 255))
    rect(p, lw, lh, 17, 16, 19, 16, (132, 86, 54, 255))
    px(p, lw, lh, 20, 15, (132, 86, 54, 255))

    img = add_pixel_outline(img)
    return upscale(img, 44, 52)


def gen_crop_icon(kind: str) -> Image.Image:
    lw, lh = 14, 14
    img, p = make_grid(lw, lh)
    if kind == "tomato":
        circle(p, lw, lh, 7, 8, 4.2, (236, 78, 66, 255))
        px(p, lw, lh, 5, 6, (255, 162, 144, 255))
        rect(p, lw, lh, 5, 3, 9, 4, (84, 172, 76, 255))
        px(p, lw, lh, 7, 2, (84, 172, 76, 255))
    elif kind == "coffee":
        circle(p, lw, lh, 5.5, 7.5, 3.3, (124, 74, 46, 255))
        circle(p, lw, lh, 8.8, 7.8, 3.3, (152, 96, 62, 255))
        rect(p, lw, lh, 5, 5, 5, 10, (76, 44, 26, 255))
        rect(p, lw, lh, 9, 5, 9, 10, (86, 52, 32, 255))
        px(p, lw, lh, 10, 6, (206, 152, 112, 255))
    elif kind == "succulent":
        circle(p, lw, lh, 7, 8, 4.2, (112, 196, 152, 255))
        circle(p, lw, lh, 7, 7, 2.5, (166, 232, 194, 255))
        px(p, lw, lh, 7, 3, (255, 224, 112, 255))
        px(p, lw, lh, 4, 7, (255, 224, 112, 255))
        px(p, lw, lh, 10, 7, (255, 224, 112, 255))
    elif kind == "sakura":
        for dx, dy in ((0, -3), (3, -1), (2, 2), (-2, 2), (-3, -1)):
            circle(p, lw, lh, 7 + dx, 7 + dy, 2.0, (250, 174, 200, 255))
        circle(p, lw, lh, 7, 7, 1.5, (255, 226, 118, 255))
    elif kind == "mint":
        circle(p, lw, lh, 5, 8, 3.0, (82, 194, 134, 255))
        circle(p, lw, lh, 9, 7, 3.2, (118, 224, 164, 255))
        rect(p, lw, lh, 7, 9, 7, 12, (62, 146, 98, 255))
        px(p, lw, lh, 10, 6, (196, 250, 220, 255))
    else:  # mushroom
        rect(p, lw, lh, 5, 7, 8, 11, (238, 236, 224, 255))
        for y in range(3, 8):
            half = 4 if y >= 5 else (3 if y == 4 else 2)
            rect(p, lw, lh, 7 - half, y, 7 + half, y, (82, 186, 246, 255))
        px(p, lw, lh, 5, 5, (218, 250, 255, 255))
        px(p, lw, lh, 9, 5, (218, 250, 255, 255))
        px(p, lw, lh, 7, 4, (218, 250, 255, 255))

    img = add_pixel_outline(img)
    return upscale(img, 28, 28)


def main():
    extra = ROOT / "Assets" / "room" / "extra"
    props = ROOT / "Assets" / "props"
    crops = ROOT / "Assets" / "crops"
    extra.mkdir(parents=True, exist_ok=True)
    props.mkdir(parents=True, exist_ok=True)
    crops.mkdir(parents=True, exist_ok=True)

    gen_fireplace(True).save(extra / "furn_fireplace_on.png")
    gen_fireplace(False).save(extra / "furn_fireplace_off.png")
    gen_fan("on_0").save(extra / "furn_fan_on_0.png")
    gen_fan("on_1").save(extra / "furn_fan_on_1.png")
    gen_fan("off").save(extra / "furn_fan_off.png")
    gen_greenhouse_rack().save(extra / "furn_greenhouse_rack.png")
    gen_umbrella().save(props / "weather_umbrella.png")
    gen_snowman().save(props / "weather_snowman.png")

    for k in ("tomato", "coffee", "succulent", "sakura", "mint", "mushroom"):
        gen_crop_icon(k).save(crops / f"crop_{k}.png")

    print("v0.30.0 pixel assets generated successfully!")


if __name__ == "__main__":
    main()
