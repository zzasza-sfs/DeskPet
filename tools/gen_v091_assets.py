from pathlib import Path
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parent.parent
OUTLINE = (68, 46, 36, 255)


def add_outline(img, outline_col=OUTLINE):
    w, h = img.size
    src = img.load()
    out = img.copy()
    dst = out.load()
    for y in range(h):
        for x in range(w):
            if src[x, y][3] > 20:
                continue
            for dx, dy in ((-1, 0), (1, 0), (0, -1), (0, 1)):
                nx, ny = x + dx, y + dy
                if 0 <= nx < w and 0 <= ny < h and src[nx, ny][3] > 20:
                    dst[x, y] = outline_col
                    break
    return out


def gen_paper_plane():
    # Crisp 20x14 logical pixel grid scaled 2x -> 40x28 classic origami paper airplane!
    # Nose at right-top (18, 3); upper wing swept to (1, 5), central crease to (5, 9),
    # lower belly keel tucked underneath (6, 12), lower right wing to (11, 11).
    lw, lh = 20, 14
    img = Image.new("RGBA", (lw, lh), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)

    # 1. Upper-left wing (bright crisp paper white)
    d.polygon([(18, 3), (1, 5), (6, 8)], fill=(252, 251, 247, 255))
    # Subtle sky-blue decorative stripe on upper wing
    d.line([(6, 6), (13, 4)], fill=(126, 188, 242, 255), width=1)

    # 2. Inner folded center valley (cool shadow gray-blue, classic origami V crease!)
    d.polygon([(18, 3), (6, 8), (7, 12), (10, 9)], fill=(176, 194, 218, 255))
    # Darker keel fold shadow
    d.polygon([(17, 4), (7, 12), (9, 9)], fill=(142, 162, 192, 255))

    # 3. Right / lower wing (warm paper off-white)
    d.polygon([(18, 3), (9, 9), (13, 12)], fill=(238, 242, 248, 255))
    # Crisp bright leading edge highlight along the top spine
    d.line([(2, 5), (18, 3)], fill=(255, 255, 255, 255), width=1)
    # Center fold ridge line
    d.line([(6, 8), (17, 4)], fill=(158, 178, 206, 255), width=1)

    outlined = add_outline(img)
    return outlined.resize((lw * 2, lh * 2), Image.Resampling.NEAREST)


def gen_laser_pointer():
    # Crisp 18x18 logical grid scaled 2x -> 36x36 iconic cat laser pointer pen + red beam!
    lw, lh = 18, 18
    img = Image.new("RGBA", (lw, lh), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)

    # Pen body running diagonally from bottom-left (2,15) to upper-mid (11,6)
    # Outer metallic silver shaft
    for t in range(10):
        x = 2 + t
        y = 15 - t
        # 3-pixel thick diagonal barrel
        for dx, dy, col in [
            (0, -1, (226, 232, 240, 255)),  # top highlight
            (0,  0, (166, 176, 192, 255)),  # mid metallic
            (1,  0, (112, 122, 138, 255)),  # bottom shadow
        ]:
            px_x, px_y = x + dx, y + dy
            if 0 <= px_x < lw and 0 <= px_y < lh:
                img.putpixel((px_x, px_y), col)

    # Dark grip bands near bottom-left
    for t in (1, 2, 3):
        x, y = 2 + t, 15 - t
        img.putpixel((x, y), (74, 80, 94, 255))
        img.putpixel((x + 1, y), (54, 58, 70, 255))

    # End cap keychain loop (gold)
    img.putpixel((1, 15), (232, 188, 74, 255))
    img.putpixel((2, 16), (196, 148, 48, 255))

    # Red tactile push button on top of barrel
    img.putpixel((7, 8), (242, 68, 72, 255))
    img.putpixel((8, 7), (255, 118, 118, 255))

    # Brass/gold emitter nozzle at (11,6)-(12,5)
    img.putpixel((11, 5), (248, 206, 86, 255))
    img.putpixel((11, 6), (222, 166, 52, 255))
    img.putpixel((12, 6), (178, 124, 34, 255))

    outlined = add_outline(img)

    # Add luminous red laser beam & sparkling dot AFTER outline so beam glows cleanly!
    p = outlined.load()
    beam = [(13, 4), (14, 3), (15, 2)]
    for bx, by in beam:
        p[bx, by] = (255, 62, 72, 235)
        if by + 1 < lh:
            if p[bx, by + 1][3] == 0:
                p[bx, by + 1] = (255, 108, 116, 130)
        if bx - 1 >= 0:
            if p[bx - 1, by][3] == 0:
                p[bx - 1, by] = (255, 108, 116, 130)

    # Bright laser impact sparkle star at upper-right (16, 1)
    p[16, 1] = (255, 245, 245, 255)
    for sx, sy in [(15, 1), (17, 1), (16, 0), (16, 2)]:
        if 0 <= sx < lw and 0 <= sy < lh:
            p[sx, sy] = (255, 72, 82, 240)
    for sx, sy in [(15, 0), (17, 2)]:
        if 0 <= sx < lw and 0 <= sy < lh and p[sx, sy][3] == 0:
            p[sx, sy] = (255, 132, 138, 160)

    return outlined.resize((lw * 2, lh * 2), Image.Resampling.NEAREST)


def gen_stairs():
    # Crisp 28x56 logical grid scaled 2x -> 56x112 cozy oak loft staircase!
    lw, lh = 28, 56
    img = Image.new("RGBA", (lw, lh), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)

    # Left & right vertical wooden posts + diagonal handrail
    wood_hi = (224, 174, 112, 255)
    wood_mid = (188, 136, 78, 255)
    wood_dk = (142, 94, 48, 255)
    tread_top = (238, 194, 132, 255)
    riser_dk = (118, 76, 38, 255)

    # Back stringer wall support
    d.rectangle([22, 4, 25, 53], fill=wood_dk)
    d.rectangle([23, 4, 24, 53], fill=wood_mid)

    # 7 ascending wooden stair steps from bottom-left (3,48) to top-right (22,12)
    num_steps = 7
    for i in range(num_steps):
        sx = 3 + i * 2
        sy = 48 - i * 6
        ex = min(24, sx + 12)
        # Step riser (front vertical face)
        d.rectangle([sx, sy + 2, ex, sy + 5], fill=riser_dk)
        # Step tread (bright wooden top)
        d.rectangle([sx - 1, sy, ex, sy + 2], fill=tread_top)
        d.line([(sx - 1, sy), (ex, sy)], fill=(250, 218, 162, 255))

    # Front lower stair base trim
    d.polygon([(3, 53), (24, 53), (24, 16), (3, 51)], fill=wood_mid)
    # Re-draw crisp steps on top of base triangle so treads pop cleanly!
    for i in range(num_steps):
        sx = 3 + i * 2
        sy = 48 - i * 6
        ex = min(24, sx + 11)
        d.rectangle([sx, sy + 2, ex, sy + 5], fill=riser_dk)
        d.rectangle([sx - 1, sy, ex, sy + 2], fill=tread_top)
        d.line([(sx - 1, sy), (ex, sy)], fill=(250, 218, 162, 255))

    # Banister railing posts + diagonal handrail
    for bx, by_bot, by_top in [(3, 48, 36), (9, 36, 24), (15, 24, 12), (21, 12, 3)]:
        d.rectangle([bx, by_top, bx + 1, by_bot], fill=wood_dk)
        d.line([(bx, by_top), (bx, by_bot)], fill=wood_hi)
    d.line([(2, 36), (22, 3)], fill=wood_dk, width=3)
    d.line([(2, 35), (22, 2)], fill=wood_hi, width=1)

    outlined = add_outline(img)
    return outlined.resize((lw * 2, lh * 2), Image.Resampling.NEAREST)


def gen_tier4_backgrounds():
    # Pixel-exact expansion of all 12 t3 backgrounds (680x296) -> t4 (840x310) into Assets/room/extra/
    # Keeps left 240px and right 240px untouched, seamlessly tiles 160px of interior strip in the middle,
    # and extends floor planks +14px downward using exact repeated bottom floor band (zero blur/stretch!).
    room_dir = ROOT / "Assets" / "room"
    extra_dir = room_dir / "extra"
    extra_dir.mkdir(parents=True, exist_ok=True)

    count = 0
    for theme in ("wood", "cyber", "cafe"):
        for phase in ("morning", "day", "dusk", "night"):
            src_path = room_dir / f"room_bg_{theme}_{phase}_t3.png"
            if not src_path.exists():
                continue
            src = Image.open(src_path).convert("RGBA")
            sw, sh = src.size  # 680 x 296
            tw, th = 840, 310

            # Horizontal pixel-exact widening: 240 (left) + 200 (mid) + 160 (mid repeat) + 240 (right) = 840
            wide = Image.new("RGBA", (tw, sh), (0, 0, 0, 0))
            wide.paste(src.crop((0, 0, 240, sh)), (0, 0))
            wide.paste(src.crop((240, 0, 440, sh)), (240, 0))
            wide.paste(src.crop((260, 0, 420, sh)), (440, 0))
            wide.paste(src.crop((440, 0, sw, sh)), (600, 0))

            # Vertical floor extension (+14px): keep wall & upper floor identical, tile lower floor band cleanly
            out = Image.new("RGBA", (tw, th), (0, 0, 0, 0))
            out.paste(wide.crop((0, 0, tw, sh - 8)), (0, 0))
            floor_strip = wide.crop((0, sh - 36, tw, sh - 14))  # 22px tall clean floor plank pattern
            out.paste(floor_strip.crop((0, 0, tw, 14)), (0, sh - 8))
            out.paste(wide.crop((0, sh - 8, tw, sh)), (0, th - 8))

            out.save(extra_dir / f"room_bg_{theme}_{phase}_t4.png")
            count += 1
    return count


def main():
    toys = ROOT / "Assets" / "toys"
    extra = ROOT / "Assets" / "room" / "extra"
    toys.mkdir(parents=True, exist_ok=True)
    extra.mkdir(parents=True, exist_ok=True)

    gen_paper_plane().save(toys / "toy_paper_plane.png")
    gen_laser_pointer().save(toys / "toy_laser_pointer.png")
    gen_stairs().save(extra / "furn_stairs.png")
    bg_cnt = gen_tier4_backgrounds()
    print(f"v0.91.0 assets ready: toy_paper_plane (40x28), toy_laser_pointer (36x36), furn_stairs (56x112), t4_bgs={bg_cnt}")


if __name__ == "__main__":
    main()
