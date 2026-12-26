from pathlib import Path
import math
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parent.parent
YARD = ROOT / "Assets" / "yard"
OUTLINE = (64, 44, 34, 255)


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


def lerp_rgb(c0, c1, t):
    t = max(0.0, min(1.0, t))
    return (
        int(round(c0[0] + (c1[0] - c0[0]) * t)),
        int(round(c0[1] + (c1[1] - c0[1]) * t)),
        int(round(c0[2] + (c1[2] - c0[2]) * t)),
        255,
    )


def gen_yard_backdrop(phase: str):
    # Logical pixel resolution 380x170 -> scaled 2x NEAREST = 760x340!
    # Left side (x: 10..215, y: 66..162): lush flat garden meadow hosting the 6x4 farm plot grid
    # Right side (x: 215..378): rolling sunlit hill + serene freshwater lake + wooden fishing pier!
    lw, lh = 380, 170
    img = Image.new("RGBA", (lw, lh), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)

    palettes = {
        "morning": {
            "sky0": (122, 176, 232), "sky1": (244, 198, 178), "sky2": (255, 228, 182),
            "far_hill": (134, 174, 152), "near_hill": (118, 182, 114), "hill_hi": (154, 206, 134),
            "grass0": (132, 192, 116), "grass1": (116, 176, 102), "grass_edge": (92, 148, 82),
            "water0": (110, 188, 224), "water1": (86, 162, 206), "water_hi": (255, 234, 194),
            "fence": (184, 136, 88), "fence_dk": (128, 88, 52), "pier": (176, 126, 76), "pier_dk": (118, 80, 46),
            "sun": (255, 232, 152), "lantern_on": False,
        },
        "day": {
            "sky0": (86, 168, 240), "sky1": (146, 210, 250), "sky2": (204, 238, 255),
            "far_hill": (114, 176, 134), "near_hill": (106, 184, 102), "hill_hi": (144, 212, 126),
            "grass0": (124, 194, 108), "grass1": (108, 176, 94), "grass_edge": (84, 144, 74),
            "water0": (84, 186, 232), "water1": (62, 156, 208), "water_hi": (222, 248, 255),
            "fence": (196, 146, 92), "fence_dk": (134, 92, 54), "pier": (184, 132, 78), "pier_dk": (122, 82, 46),
            "sun": (255, 246, 162), "lantern_on": False,
        },
        "dusk": {
            "sky0": (84, 68, 136), "sky1": (204, 112, 126), "sky2": (250, 178, 108),
            "far_hill": (106, 86, 108), "near_hill": (108, 126, 86), "hill_hi": (162, 150, 96),
            "grass0": (126, 142, 88), "grass1": (106, 122, 76), "grass_edge": (78, 92, 58),
            "water0": (142, 126, 158), "water1": (96, 96, 134), "water_hi": (255, 196, 124),
            "fence": (158, 104, 70), "fence_dk": (102, 64, 44), "pier": (148, 96, 62), "pier_dk": (94, 58, 38),
            "sun": (255, 194, 108), "lantern_on": True,
        },
        "night": {
            "sky0": (18, 26, 60), "sky1": (30, 44, 90), "sky2": (46, 66, 118),
            "far_hill": (32, 46, 76), "near_hill": (38, 64, 76), "hill_hi": (54, 86, 96),
            "grass0": (44, 74, 78), "grass1": (36, 62, 68), "grass_edge": (26, 46, 54),
            "water0": (34, 62, 104), "water1": (24, 46, 84), "water_hi": (196, 218, 252),
            "fence": (92, 74, 68), "fence_dk": (56, 44, 42), "pier": (90, 72, 62), "pier_dk": (54, 42, 38),
            "sun": (255, 246, 186), "lantern_on": True,
        },
    }[phase]

    # 1. Sky gradient (y: 0..64)
    for y in range(66):
        t = y / 65.0
        col = lerp_rgb(palettes["sky0"], palettes["sky1"], t * 2.0) if t < 0.5 else lerp_rgb(palettes["sky1"], palettes["sky2"], (t - 0.5) * 2.0)
        d.line([(0, y), (lw - 1, y)], fill=col)

    # Celestial body & clouds/stars
    if phase == "night":
        # Crescent moon + twinkling pixel stars
        cx, cy = 326, 18
        for dy in range(-7, 8):
            for dx in range(-7, 8):
                if dx * dx + dy * dy <= 45 and (dx - 4) ** 2 + (dy + 2) ** 2 > 34:
                    img.putpixel((cx + dx, cy + dy), palettes["sun"] + (255,) if len(palettes["sun"]) == 3 else palettes["sun"])
        for sx, sy in [(28, 12), (62, 20), (108, 10), (154, 24), (206, 14), (258, 18), (294, 8), (356, 26), (182, 8), (44, 30)]:
            img.putpixel((sx, sy), (255, 250, 216, 255))
    else:
        scx, scy = (318, 22) if phase == "morning" else ((298, 18) if phase == "day" else (314, 34))
        d.ellipse([scx - 9, scy - 9, scx + 9, scy + 9], fill=palettes["sun"] + (255,))
        # Fluffy pixel clouds
        cloud_col = (255, 252, 248, 235) if phase != "dusk" else (255, 210, 178, 225)
        for bx, by, rw in [(46, 18, 16), (146, 14, 20), (232, 22, 14)]:
            d.rounded_rectangle([bx - rw, by - 4, bx + rw, by + 4], radius=4, fill=cloud_col)
            d.rounded_rectangle([bx - rw // 2, by - 8, bx + rw // 2 + 2, by], radius=3, fill=cloud_col)

    # 2. Far distant rolling mountain ridge
    for x in range(lw):
        ridge_y = int(46 + math.sin(x * 0.022) * 8 + math.cos(x * 0.055) * 4)
        d.line([(x, ridge_y), (x, 72)], fill=palettes["far_hill"] + (255,))

    # 3. Iconic Scenic Pixel Hill on the Right-Mid (x: 218..379, cozy hill above the lake!)
    for x in range(195, lw):
        # Smooth bell hill peaking around x=316, y=38
        dist = (x - 318.0) / 82.0
        hill_h = max(0.0, math.exp(-dist * dist * 1.6) * 32.0)
        # Secondary gentle knoll around x=244
        dist2 = (x - 246.0) / 48.0
        hill_h += max(0.0, math.exp(-dist2 * dist2 * 1.8) * 14.0)
        top_y = int(68 - hill_h)
        d.line([(x, top_y), (x, 96)], fill=palettes["near_hill"] + (255,))
        d.line([(x, top_y), (x, min(96, top_y + 3))], fill=palettes["hill_hi"] + (255,))

    # Cozy pixel pine & round oak trees atop the hill
    def draw_tree(tx, ty, tall=False):
        trunk = (108, 72, 46, 255) if phase != "night" else (58, 42, 36, 255)
        fol0 = (68, 134, 68, 255) if phase != "night" else (28, 56, 58, 255)
        fol1 = (98, 168, 86, 255) if phase != "night" else (42, 78, 74, 255)
        if phase == "dusk":
            fol0, fol1 = (78, 96, 62, 255), (128, 128, 74, 255)
        d.rectangle([tx - 1, ty - 5, tx + 1, ty + 2], fill=trunk)
        if tall:
            d.polygon([(tx, ty - 22), (tx - 7, ty - 11), (tx + 7, ty - 11)], fill=fol0)
            d.polygon([(tx, ty - 17), (tx - 9, ty - 5), (tx + 9, ty - 5)], fill=fol0)
            d.polygon([(tx, ty - 22), (tx - 4, ty - 13), (tx + 3, ty - 13)], fill=fol1)
        else:
            d.ellipse([tx - 8, ty - 17, tx + 8, ty - 4], fill=fol0)
            d.ellipse([tx - 6, ty - 16, tx + 4, ty - 8], fill=fol1)

    draw_tree(294, 46, tall=False)
    draw_tree(342, 44, tall=True)
    draw_tree(362, 52, tall=False)
    draw_tree(246, 56, tall=True)

    # 4. Flat Garden Ground & Meadow (y: 62..169)
    for y in range(62, lh):
        col = palettes["grass0"] if ((y // 4) % 2 == 0) else palettes["grass1"]
        d.line([(0, y), (lw - 1, y)], fill=col + (255,))

    # Subtle textured grass tufts on meadow
    for gx, gy in [(14, 70), (206, 74), (218, 96), (222, 146), (12, 160), (140, 163), (232, 76)]:
        d.line([(gx, gy), (gx + 2, gy)], fill=palettes["grass_edge"] + (255,))
        d.point((gx + 1, gy - 1), fill=palettes["hill_hi"] + (255,))

    # Wooden backyard fence along the top of the farm meadow (x: 4..216, y: 54..66)
    d.rectangle([4, 58, 214, 60], fill=palettes["fence"] + (255,))
    d.rectangle([4, 63, 214, 65], fill=palettes["fence_dk"] + (255,))
    for fx in range(8, 216, 14):
        d.rectangle([fx, 53, fx + 3, 66], fill=palettes["fence"] + (255,))
        d.rectangle([fx + 3, 54, fx + 3, 66], fill=palettes["fence_dk"] + (255,))

    # Warm framed garden soil courtyard bed border on Left (x: 10..208, y: 69..159)
    bed_bg = (164, 134, 92, 255) if phase != "night" else (62, 56, 52, 255)
    bed_bd = (118, 86, 52, 255) if phase != "night" else (42, 38, 38, 255)
    d.rounded_rectangle([10, 69, 208, 160], radius=5, fill=bed_bg, outline=bed_bd)

    # Stone path leading from garden to the lakeside pier!
    stone_c = (196, 190, 174, 255) if phase != "night" else (82, 86, 98, 255)
    for sx, sy in [(214, 108), (222, 106), (230, 108), (238, 107)]:
        d.rounded_rectangle([sx, sy, sx + 6, sy + 4], radius=2, fill=stone_c)

    # 5. Serene Freshwater Hill Lake (right half x: 244..376, y: 80..162)
    shore_c = (194, 174, 128, 255) if phase != "night" else (72, 74, 78, 255)
    d.ellipse([236, 76, 386, 166], fill=shore_c, outline=palettes["grass_edge"] + (255,))
    # Layered water depth
    d.ellipse([241, 80, 382, 162], fill=palettes["water0"] + (255,))
    d.ellipse([252, 88, 376, 156], fill=palettes["water1"] + (255,))

    # Shimmering sun/moon reflection ripples on the lake surface
    for ry, rx0, rx1 in [(96, 304, 332), (105, 294, 342), (116, 308, 336), (128, 314, 332), (140, 286, 310)]:
        d.line([(rx0, ry), (rx1, ry)], fill=palettes["water_hi"] + (210,))

    # Reeds & lilypads near shoreline
    reed_c = (74, 138, 66, 255) if phase != "night" else (32, 62, 60, 255)
    for rx, ry in [(248, 86), (251, 84), (254, 87), (256, 152), (260, 154), (358, 84)]:
        d.line([(rx, ry), (rx, ry - 7)], fill=reed_c)
    d.ellipse([344, 140, 355, 146], fill=reed_c)
    d.ellipse([268, 144, 277, 149], fill=reed_c)

    # 6. Cozy Wooden Fishing Pier extending into the lake (x: 234..274, y: 102..118)
    for px_x in range(236, 274, 5):
        d.rectangle([px_x, 102, px_x + 3, 116], fill=palettes["pier"] + (255,))
        d.rectangle([px_x + 4, 102, px_x + 4, 116], fill=palettes["pier_dk"] + (255,))
    d.rectangle([234, 116, 274, 119], fill=palettes["pier_dk"] + (255,))
    # Pier support posts
    for post_x in (242, 256, 270):
        d.rectangle([post_x, 118, post_x + 2, 125], fill=palettes["pier_dk"] + (255,))

    # Lakeside Wooden Post Lantern (glows warmly at Dusk & Night!)
    d.rectangle([238, 84, 240, 104], fill=palettes["pier_dk"] + (255,))
    d.rectangle([238, 84, 245, 86], fill=palettes["pier_dk"] + (255,))
    d.rectangle([243, 86, 247, 92], fill=(255, 228, 132, 255) if palettes["lantern_on"] else (206, 224, 232, 255), outline=OUTLINE)
    if palettes["lantern_on"]:
        # Soft warm pixel glow halo around dusk/night pier lantern!
        glow = Image.new("RGBA", (lw, lh), (0, 0, 0, 0))
        gd = ImageDraw.Draw(glow)
        gd.ellipse([226, 72, 264, 110], fill=(255, 212, 108, 42))
        gd.ellipse([233, 79, 257, 103], fill=(255, 224, 128, 64))
        img = Image.alpha_composite(img, glow)

    return img.resize((lw * 2, lh * 2), Image.Resampling.NEAREST)


def gen_soil_tile(kind: str, wet: bool):
    # 28x19 logical -> 56x38 crisp pixel plot tile
    lw, lh = 28, 19
    img = Image.new("RGBA", (lw, lh), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)

    if kind == "locked":
        d.rounded_rectangle([1, 1, lw - 2, lh - 2], radius=3, fill=(134, 170, 96, 255), outline=(88, 118, 66, 255))
        # Cute little grass tufts & pebbles showing unplowed plot
        for tx, ty in [(6, 6), (16, 5), (10, 12), (20, 11)]:
            d.line([(tx, ty), (tx + 2, ty)], fill=(96, 138, 66, 255))
            d.point((tx + 1, ty - 1), fill=(166, 198, 116, 255))
        d.rectangle([12, 8, 14, 10], fill=(154, 152, 142, 255))
    else:
        colors = {
            ("normal", False): ((188, 144, 96), (164, 120, 76), (126, 88, 54)),
            ("normal", True):  ((134, 94, 58),  (112, 76, 44),  (84, 56, 34)),
            ("red", False):    ((192, 114, 82), (168, 94, 66),  (124, 66, 46)),
            ("red", True):     ((136, 72, 48),  (114, 58, 38),  (84, 42, 28)),
            ("black", False):  ((114, 98, 86),  (94, 80, 70),   (66, 56, 48)),
            ("black", True):   ((74, 62, 56),   (58, 48, 44),   (40, 34, 32)),
        }[(kind, wet)]
        bg, furrow, border = colors
        d.rounded_rectangle([1, 1, lw - 2, lh - 2], radius=3, fill=bg + (255,), outline=border + (255,))
        # Neat plowed farm furrows
        for fy in (5, 9, 13):
            d.line([(4, fy), (lw - 5, fy)], fill=furrow + (255,))
        # Corner highlight pebble
        if kind == "black":
            d.point((5, 3), fill=(246, 208, 96, 255))  # tiny gold fertility glint!

    return img.resize((lw * 2, lh * 2), Image.Resampling.NEAREST)


def gen_crop_stage(crop_id: str, stage: int, primary, secondary, leaf_col=(92, 178, 86)):
    # 18x18 logical -> 36x36 crisp plant sprite (stage 0..4)
    lw, lh = 18, 18
    img = Image.new("RGBA", (lw, lh), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    p1 = primary + (255,)
    p2 = secondary + (255,)
    lf = leaf_col + (255,)
    lf_hi = (min(255, leaf_col[0] + 34), min(255, leaf_col[1] + 34), min(255, leaf_col[2] + 24), 255)

    if stage == 0:  # Seeds mound
        d.ellipse([5, 12, 12, 16], fill=(148, 106, 68, 255))
        for sx, sy in [(7, 13), (9, 14), (10, 12)]:
            img.putpixel((sx, sy), (242, 218, 152, 255))
    elif stage == 1:  # Cute sprout
        d.line([(9, 15), (9, 11)], fill=lf)
        d.ellipse([6, 9, 9, 12], fill=lf_hi)
        d.ellipse([9, 9, 12, 12], fill=lf)
    elif stage == 2:  # Leafy seedling
        d.line([(9, 16), (9, 9)], fill=lf)
        d.ellipse([4, 8, 9, 12], fill=lf_hi)
        d.ellipse([9, 8, 14, 12], fill=lf)
        d.ellipse([6, 6, 11, 10], fill=lf_hi)
    elif stage == 3:  # Lush foliage & blossoms
        d.ellipse([3, 7, 15, 15], fill=lf)
        d.ellipse([5, 5, 13, 12], fill=lf_hi)
        # Small blossom buds hinting fruit color
        d.rectangle([5, 8, 6, 9], fill=(255, 246, 176, 255))
        d.rectangle([11, 7, 12, 8], fill=(255, 246, 176, 255))
    else:  # Stage 4: Lush ripe harvestable vegetable/fruit!
        if crop_id == "bokchoy":
            d.ellipse([4, 4, 14, 12], fill=p1)
            d.ellipse([6, 3, 12, 10], fill=lf_hi)
            d.ellipse([5, 10, 13, 16], fill=p2)
        elif crop_id in ("radish", "carrot", "garlic"):
            # Leafy top + plump root emerging from soil
            d.ellipse([5, 2, 13, 8], fill=lf)
            d.ellipse([6, 2, 11, 6], fill=lf_hi)
            d.polygon([(6, 8), (12, 8), (9, 16)], fill=p1)
            d.line([(7, 9), (9, 14)], fill=p2)
        elif crop_id == "potato":
            d.ellipse([4, 4, 14, 10], fill=lf)
            d.ellipse([3, 10, 9, 15], fill=p1)
            d.ellipse([8, 9, 15, 15], fill=p2)
        elif crop_id in ("tomato", "pepper", "eggplant"):
            d.ellipse([3, 4, 15, 13], fill=lf)
            d.ellipse([5, 3, 13, 9], fill=lf_hi)
            if crop_id == "eggplant":
                d.ellipse([4, 9, 9, 15], fill=p1)
                d.ellipse([9, 8, 14, 15], fill=p2)
            else:
                d.ellipse([4, 9, 8, 13], fill=p1)
                d.ellipse([10, 8, 14, 12], fill=p1)
                d.ellipse([7, 11, 11, 15], fill=p2)
        elif crop_id == "cucumber":
            d.ellipse([3, 4, 15, 12], fill=lf)
            d.rounded_rectangle([4, 8, 8, 15], radius=2, fill=p1)
            d.rounded_rectangle([10, 7, 14, 14], radius=2, fill=p2)
        elif crop_id == "corn":
            d.polygon([(4, 15), (9, 4), (14, 15)], fill=lf)
            d.ellipse([6, 4, 12, 14], fill=p1)
            for cy in (6, 8, 10, 12):
                d.point((8, cy), fill=p2)
                d.point((10, cy + 1), fill=p2)
        else:  # pumpkin / watermelon (plump hero melon!)
            d.ellipse([3, 6, 15, 16], fill=p1)
            for sx in (6, 9, 12):
                d.line([(sx, 7), (sx, 15)], fill=p2)
            d.rectangle([8, 4, 10, 7], fill=lf)
            d.ellipse([5, 4, 8, 7], fill=lf_hi)

    return add_outline(img).resize((lw * 2, lh * 2), Image.Resampling.NEAREST)


def gen_giant_crop(kind: str):
    # Giant 2x2 mutated prize melon (36x32 logical -> 72x64!)
    lw, lh = 36, 32
    img = Image.new("RGBA", (lw, lh), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    if kind == "pumpkin":
        d.ellipse([3, 7, 32, 29], fill=(244, 142, 36, 255))
        d.ellipse([9, 7, 26, 29], fill=(252, 172, 54, 255))
        for sx in (11, 18, 25):
            d.line([(sx, 8), (sx, 28)], fill=(196, 98, 22, 255), width=2)
        d.rectangle([16, 2, 20, 8], fill=(92, 148, 62, 255))
        # Sparkle crown highlight
        d.ellipse([11, 11, 15, 14], fill=(255, 228, 134, 255))
    else:
        d.ellipse([3, 6, 32, 29], fill=(56, 156, 76, 255))
        for sx in (9, 15, 21, 27):
            d.line([(sx, 7), (sx, 28)], fill=(32, 96, 48, 255), width=2)
        d.ellipse([10, 10, 15, 14], fill=(134, 214, 138, 255))
        d.rectangle([16, 2, 19, 7], fill=(108, 178, 78, 255))
    return add_outline(img).resize((lw * 2, lh * 2), Image.Resampling.NEAREST)


def gen_status_and_tool_icons():
    # Weed (24x24)
    w_img = Image.new("RGBA", (12, 12), (0, 0, 0, 0))
    wd = ImageDraw.Draw(w_img)
    wd.line([(6, 10), (3, 4)], fill=(86, 158, 64, 255), width=2)
    wd.line([(6, 10), (6, 2)], fill=(112, 186, 78, 255), width=2)
    wd.line([(6, 10), (9, 4)], fill=(76, 142, 58, 255), width=2)
    add_outline(w_img).resize((24, 24), Image.Resampling.NEAREST).save(YARD / "yard_weed.png")

    # Bug caterpillar (24x24)
    b_img = Image.new("RGBA", (12, 12), (0, 0, 0, 0))
    bd = ImageDraw.Draw(b_img)
    for cx, cy, col in [(3, 7, (154, 214, 86, 255)), (5, 6, (176, 232, 98, 255)), (7, 7, (154, 214, 86, 255)), (9, 6, (238, 96, 86, 255))]:
        bd.ellipse([cx - 1, cy - 1, cx + 1, cy + 1], fill=col)
    add_outline(b_img).resize((24, 24), Image.Resampling.NEAREST).save(YARD / "yard_bug.png")

    # Fertilizer bags (3 tiers, 28x28)
    for fid, col, stripe in [
        ("fert_normal", (176, 138, 96, 255), (126, 186, 98, 255)),
        ("fert_fast",   (112, 172, 224, 255), (255, 224, 96, 255)),
        ("fert_super",  (238, 184, 62, 255), (255, 108, 122, 255)),
    ]:
        f = Image.new("RGBA", (14, 14), (0, 0, 0, 0))
        fd = ImageDraw.Draw(f)
        fd.rounded_rectangle([3, 4, 10, 12], radius=2, fill=col)
        fd.rectangle([4, 2, 9, 4], fill=col)
        fd.rectangle([4, 7, 9, 9], fill=stripe)
        add_outline(f).resize((28, 28), Image.Resampling.NEAREST).save(YARD / f"{fid}.png")

    # Watering cans (3 tiers, 32x32)
    for tier_idx, col, spout in [
        (1, (186, 134, 82, 255), (146, 98, 56, 255)),
        (2, (216, 134, 96, 255), (242, 182, 132, 255)),
        (3, (248, 204, 72, 255), (255, 238, 152, 255)),
    ]:
        c = Image.new("RGBA", (16, 16), (0, 0, 0, 0))
        cd = ImageDraw.Draw(c)
        cd.rectangle([5, 6, 12, 13], fill=col)
        cd.line([(12, 7), (14, 9), (12, 12)], fill=spout, width=1)
        cd.line([(5, 11), (1, 7)], fill=spout, width=2)
        cd.rectangle([6, 5, 11, 6], fill=spout)
        add_outline(c).resize((32, 32), Image.Resampling.NEAREST).save(YARD / f"tool_can_{tier_idx}.png")


def main():
    YARD.mkdir(parents=True, exist_ok=True)

    for phase in ("morning", "day", "dusk", "night"):
        gen_yard_backdrop(phase).save(YARD / f"yard_bg_{phase}.png")

    gen_soil_tile("locked", False).save(YARD / "soil_locked.png")
    for k in ("normal", "red", "black"):
        gen_soil_tile(k, False).save(YARD / f"soil_{k}_dry.png")
        gen_soil_tile(k, True).save(YARD / f"soil_{k}_wet.png")

    crops = [
        ("bokchoy",    (96, 196, 92),   (238, 246, 224)),
        ("radish",     (244, 242, 236), (206, 214, 224)),
        ("carrot",     (246, 138, 44),  (255, 186, 86)),
        ("potato",     (218, 174, 102), (188, 142, 78)),
        ("garlic",     (236, 222, 242), (192, 162, 214)),
        ("pepper",     (96, 196, 78),   (234, 74, 62)),
        ("tomato",     (236, 64, 58),   (255, 122, 92)),
        ("cucumber",   (76, 178, 78),   (126, 212, 108)),
        ("corn",       (250, 212, 62),  (228, 158, 34)),
        ("eggplant",   (134, 64, 168),  (176, 102, 212)),
        ("pumpkin",    (242, 142, 38),  (204, 102, 24)),
        ("watermelon", (56, 162, 78),   (32, 98, 48)),
    ]
    for cid, c1, c2 in crops:
        for st in range(5):
            gen_crop_stage(cid, st, c1, c2).save(YARD / f"crop_{cid}_{st}.png")

    gen_giant_crop("pumpkin").save(YARD / "crop_giant_pumpkin.png")
    gen_giant_crop("watermelon").save(YARD / "crop_giant_watermelon.png")
    gen_status_and_tool_icons()
    print(f"v0.92.0 yard assets generated in {YARD} (total files={len(list(YARD.glob('*.png')))})")


if __name__ == "__main__":
    main()
