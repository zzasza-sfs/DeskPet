from pathlib import Path
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parent.parent
STORE = ROOT / "Assets" / "store"
OUTLINE = (62, 42, 32, 255)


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


def gen_store_backdrop(phase: str):
    # Logical 380x96 -> 2x NEAREST = 760x192 cozy village general store interior!
    lw, lh = 380, 96
    img = Image.new("RGBA", (lw, lh), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)

    pals = {
        "morning": {"wall0": (228, 198, 152), "wall1": (214, 182, 134), "wood": (166, 114, 68), "wood_dk": (118, 78, 44), "sky": (250, 206, 178), "lamp": False},
        "day":     {"wall0": (236, 212, 168), "wall1": (222, 196, 148), "wood": (176, 122, 74), "wood_dk": (124, 82, 46),  "sky": (126, 198, 248), "lamp": False},
        "dusk":    {"wall0": (204, 158, 124), "wall1": (186, 138, 108), "wood": (146, 94, 60),  "wood_dk": (98, 60, 38),   "sky": (236, 140, 112), "lamp": True},
        "night":   {"wall0": (98, 86, 84),    "wall1": (84, 72, 72),    "wood": (92, 66, 52),   "wood_dk": (58, 40, 34),   "sky": (24, 38, 78),    "lamp": True},
    }[phase]

    # 1. Warm timber plank walls
    for y in range(lh):
        c = pals["wall0"] if ((y // 8) % 2 == 0) else pals["wall1"]
        d.line([(0, y), (lw - 1, y)], fill=c + (255,))
        if y % 8 == 0:
            d.line([(0, y), (lw - 1, y)], fill=pals["wood_dk"] + (70,))

    # Ceiling beam
    d.rectangle([0, 0, lw - 1, 7], fill=pals["wood_dk"] + (255,))
    d.rectangle([0, 7, lw - 1, 9], fill=pals["wood"] + (255,))

    # 2. Storefront window on left-center showing real-time sky outside! (x: 24..96, y: 18..54)
    d.rectangle([22, 16, 98, 56], fill=pals["wood_dk"] + (255,))
    d.rectangle([25, 19, 95, 53], fill=pals["sky"] + (255,))
    if phase == "night":
        for sx, sy in [(38, 26), (68, 24), (82, 32), (50, 34)]:
            img.putpixel((sx, sy), (255, 248, 206, 255))
    else:
        d.ellipse([76, 22, 86, 32], fill=(255, 242, 156, 255))
    # Window muntins
    d.rectangle([59, 19, 61, 53], fill=pals["wood"] + (255,))
    d.rectangle([25, 36, 95, 38], fill=pals["wood"] + (255,))

    # 3. Stocked left veggie & seed shelf (x: 108..168, y: 16..62)
    d.rectangle([108, 16, 168, 62], fill=pals["wood_dk"] + (255,))
    for sy in (28, 42, 56):
        d.rectangle([111, sy, 165, sy + 2], fill=pals["wood"] + (255,))
    # Colorful seed jars & veggie crates on shelves
    for ix, col in [(115, (236, 84, 72)), (127, (96, 192, 92)), (139, (246, 198, 72)), (152, (164, 104, 212))]:
        d.rectangle([ix, 20, ix + 8, 27], fill=col + (255,))
        d.rectangle([ix, 34, ix + 9, 41], fill=(242, 152, 64, 255) if ix % 2 == 0 else (112, 186, 232, 255))
        d.rectangle([ix, 48, ix + 9, 55], fill=(214, 156, 92, 255))

    # 4. Right fishing tackle rack & hanging rods (x: 248..358, y: 16..62)
    d.rectangle([248, 16, 358, 62], fill=pals["wood_dk"] + (255,))
    d.rectangle([251, 19, 355, 59], fill=pals["wall1"] + (255,))
    # Diagonal fishing rods on wall rack
    for ry, rcol in [(26, (196, 146, 82)), (36, (72, 92, 118)), (46, (238, 192, 66))]:
        d.line([(258, ry), (318, ry - 4)], fill=rcol + (255,), width=2)
    # Hanging woven baskets & lures
    for bx, bcol in [(328, (206, 154, 92)), (342, (232, 92, 82))]:
        d.ellipse([bx, 24, bx + 10, 34], fill=bcol + (255,))
        d.rectangle([bx, 42, bx + 10, 54], fill=(176, 126, 76, 255))

    # Signboard centered above shopkeeper: wooden village plaque
    d.rounded_rectangle([176, 12, 238, 24], radius=3, fill=(116, 72, 38, 255), outline=(232, 186, 92, 255))
    d.line([(186, 18), (228, 18)], fill=(252, 224, 138, 255), width=2)

    # 5. Wooden Front Shop Counter across bottom (y: 62..95)
    d.rectangle([0, 62, lw - 1, 66], fill=(216, 168, 108, 255))
    d.rectangle([0, 66, lw - 1, 68], fill=pals["wood_dk"] + (255,))
    d.rectangle([0, 68, lw - 1, lh - 1], fill=pals["wood"] + (255,))
    for px_x in range(18, lw, 34):
        d.rectangle([px_x, 72, px_x + 24, 90], outline=pals["wood_dk"] + (255,))

    # Counter props: little brass scale & veggie basket
    d.ellipse([54, 52, 82, 63], fill=(198, 146, 84, 255), outline=OUTLINE)
    d.ellipse([58, 50, 68, 58], fill=(238, 76, 66, 255))
    d.ellipse([66, 51, 77, 58], fill=(96, 194, 88, 255))
    d.rectangle([286, 54, 304, 62], fill=(142, 96, 52, 255), outline=OUTLINE) # abacus/ledger

    # 6. Warm hanging brass lamps (glow softly at Dusk & Night!)
    for lx in (110, 206, 304):
        d.line([(lx, 8), (lx, 15)], fill=OUTLINE)
        d.polygon([(lx - 7, 19), (lx + 7, 19), (lx + 4, 14), (lx - 4, 14)], fill=(204, 152, 62, 255), outline=OUTLINE)
        bulb_col = (255, 240, 156, 255) if pals["lamp"] else (238, 232, 212, 255)
        d.ellipse([lx - 3, 18, lx + 3, 22], fill=bulb_col)
        if pals["lamp"]:
            glow = Image.new("RGBA", (lw, lh), (0, 0, 0, 0))
            gd = ImageDraw.Draw(glow)
            gd.ellipse([lx - 34, 4, lx + 34, 62], fill=(255, 218, 120, 42))
            gd.ellipse([lx - 18, 12, lx + 18, 44], fill=(255, 232, 148, 58))
            img = Image.alpha_composite(img, glow)

    return img.resize((lw * 2, lh * 2), Image.Resampling.NEAREST)


def gen_fisherman_uncle(pose: str):
    # Style B: Kind, talkative fisherman-village Uncle Shopkeeper ("老林叔")!
    # 48x52 logical -> 96x104 crisp 2x pixel sprite standing behind the counter!
    lw, lh = 48, 52
    img = Image.new("RGBA", (lw, lh), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)

    bob = -1 if pose in ("idle_1", "wave_1", "happy") else 0
    skin = (238, 190, 150, 255)
    skin_sh = (212, 158, 118, 255)
    hat_c = (62, 92, 134, 255)
    hat_hi = (88, 124, 170, 255)
    hat_band = (232, 184, 78, 255)
    beard = (214, 210, 204, 255)
    beard_sh = (176, 172, 168, 255)
    shirt = (128, 174, 214, 255)
    shirt_stripe = (98, 146, 188, 255)
    apron = (178, 142, 96, 255)
    apron_dk = (142, 108, 68, 255)

    # Torso & checkered flannel shirt
    d.rounded_rectangle([12, 28 + bob, 36, 49], radius=4, fill=shirt)
    for sx in (16, 22, 28, 34):
        d.line([(sx, 29 + bob), (sx, 48)], fill=shirt_stripe)

    # Khaki canvas shopkeeper apron + straps + front pocket
    d.rectangle([16, 30 + bob, 32, 49], fill=apron)
    d.line([(18, 28 + bob), (18, 34 + bob)], fill=apron_dk, width=2)
    d.line([(30, 28 + bob), (30, 34 + bob)], fill=apron_dk, width=2)
    d.rectangle([20, 38 + bob, 28, 45 + bob], fill=apron_dk)

    # Arms (animated!)
    # Left arm resting or holding coin pouch when happy
    if pose == "happy":
        d.rounded_rectangle([6, 24 + bob, 13, 38 + bob], radius=3, fill=shirt)
        d.ellipse([6, 19 + bob, 13, 26 + bob], fill=skin)
        # Golden sparkle coin in hand!
        d.ellipse([7, 13 + bob, 13, 19 + bob], fill=(252, 212, 72, 255))
    else:
        d.rounded_rectangle([7, 30 + bob, 13, 44 + bob], radius=3, fill=shirt)
        d.ellipse([7, 41 + bob, 13, 46 + bob], fill=skin)

    # Right arm waving enthusiastically or resting
    if pose in ("wave_0", "wave_1"):
        wy = 16 + bob if pose == "wave_0" else 13 + bob
        d.rounded_rectangle([35, wy + 6, 42, 36 + bob], radius=3, fill=shirt)
        d.ellipse([36, wy, 43, wy + 7], fill=skin)
    elif pose == "happy":
        d.rounded_rectangle([35, 22 + bob, 42, 36 + bob], radius=3, fill=shirt)
        d.ellipse([36, 17 + bob, 43, 24 + bob], fill=skin)
    else:
        d.rounded_rectangle([35, 30 + bob, 41, 44 + bob], radius=3, fill=shirt)
        d.ellipse([35, 41 + bob, 41, 46 + bob], fill=skin)

    # Friendly Uncle Head
    d.rounded_rectangle([14, 12 + bob, 34, 29 + bob], radius=6, fill=skin)
    # Warm rosy cheeks
    d.rectangle([16, 20 + bob, 18, 22 + bob], fill=(238, 148, 132, 255))
    d.rectangle([30, 20 + bob, 32, 22 + bob], fill=(238, 148, 132, 255))
    # Ears
    d.rectangle([12, 18 + bob, 14, 22 + bob], fill=skin_sh)
    d.rectangle([34, 18 + bob, 36, 22 + bob], fill=skin_sh)

    # Salt-and-pepper bushy beard & kind smiling mouth!
    d.rounded_rectangle([15, 22 + bob, 33, 31 + bob], radius=4, fill=beard)
    d.rectangle([17, 28 + bob, 31, 31 + bob], fill=beard_sh)
    # Warm mustache & grin
    d.rectangle([20, 24 + bob, 28, 26 + bob], fill=(186, 94, 82, 255) if pose == "happy" else (142, 86, 74, 255))
    if pose == "happy":
        d.rectangle([21, 25 + bob, 27, 27 + bob], fill=(252, 244, 232, 255))

    # Eyes (kind crinkly happy eyes or blink!)
    if pose in ("blink", "happy"):
        d.line([(18, 18 + bob), (21, 18 + bob)], fill=OUTLINE, width=1)
        d.line([(27, 18 + bob), (30, 18 + bob)], fill=OUTLINE, width=1)
        if pose == "happy":
            d.point((19, 17 + bob), fill=OUTLINE)
            d.point((28, 17 + bob), fill=OUTLINE)
    else:
        d.rectangle([18, 17 + bob, 20, 19 + bob], fill=OUTLINE)
        d.rectangle([28, 17 + bob, 30, 19 + bob], fill=OUTLINE)
        d.point((19, 17 + bob), fill=(255, 255, 255, 255))
        d.point((29, 17 + bob), fill=(255, 255, 255, 255))
    # Gray eyebrows
    d.line([(17, 15 + bob), (21, 15 + bob)], fill=beard_sh)
    d.line([(27, 15 + bob), (31, 15 + bob)], fill=beard_sh)

    # Iconic Fisherman Bucket Hat!
    d.rounded_rectangle([13, 5 + bob, 35, 13 + bob], radius=4, fill=hat_c)
    d.rectangle([15, 6 + bob, 32, 9 + bob], fill=hat_hi)
    d.rectangle([13, 10 + bob, 35, 12 + bob], fill=hat_band)
    d.rounded_rectangle([9, 11 + bob, 39, 14 + bob], radius=2, fill=hat_c)

    return add_outline(img).resize((lw * 2, lh * 2), Image.Resampling.NEAREST)


def gen_gear_and_bait_icons():
    # 3 Fishing Rods (32x32)
    for rid, col, handle in [
        ("gear_rod_bamboo", (208, 162, 88, 255), (146, 98, 48, 255)),
        ("gear_rod_carbon", (76, 98, 132, 255),  (44, 54, 72, 255)),
        ("gear_rod_master", (246, 198, 66, 255), (168, 72, 54, 255)),
    ]:
        img = Image.new("RGBA", (16, 16), (0, 0, 0, 0))
        d = ImageDraw.Draw(img)
        d.line([(2, 14), (13, 2)], fill=col, width=2)
        d.line([(2, 14), (5, 11)], fill=handle, width=3)
        d.line([(13, 2), (13, 10)], fill=(236, 242, 252, 255), width=1)
        d.ellipse([11, 9, 14, 12], fill=(238, 74, 68, 255))
        add_outline(img).resize((32, 32), Image.Resampling.NEAREST).save(STORE / f"{rid}.png")

    # 3 Lines / Floats (32x32)
    for lid, c1, c2 in [
        ("gear_line_cork", (236, 78, 64, 255), (250, 242, 224, 255)),
        ("gear_line_glow", (112, 242, 148, 255), (242, 252, 164, 255)),
        ("gear_line_pe",   (96, 178, 242, 255), (222, 242, 255, 255)),
    ]:
        img = Image.new("RGBA", (16, 16), (0, 0, 0, 0))
        d = ImageDraw.Draw(img)
        d.line([(8, 2), (8, 14)], fill=(214, 176, 112, 255), width=1)
        d.ellipse([5, 4, 11, 11], fill=c1)
        d.rectangle([5, 8, 11, 11], fill=c2)
        add_outline(img).resize((32, 32), Image.Resampling.NEAREST).save(STORE / f"{lid}.png")

    # 2 Aux items: bamboo creel & landing net (32x32)
    cr = Image.new("RGBA", (16, 16), (0, 0, 0, 0))
    cd = ImageDraw.Draw(cr)
    cd.rounded_rectangle([3, 5, 13, 13], radius=2, fill=(198, 148, 86, 255))
    cd.rectangle([4, 3, 12, 5], fill=(146, 100, 52, 255))
    for gy in (7, 9, 11):
        cd.line([(4, gy), (12, gy)], fill=(154, 108, 58, 255))
    add_outline(cr).resize((32, 32), Image.Resampling.NEAREST).save(STORE / "gear_aux_creel.png")

    nt = Image.new("RGBA", (16, 16), (0, 0, 0, 0))
    nd = ImageDraw.Draw(nt)
    nd.line([(2, 14), (8, 8)], fill=(148, 102, 56, 255), width=2)
    nd.ellipse([6, 2, 14, 10], fill=(192, 224, 236, 220), outline=(86, 124, 148, 255))
    add_outline(nt).resize((32, 32), Image.Resampling.NEAREST).save(STORE / "gear_aux_net.png")

    # 4 Freshwater Baits (32x32)
    for bid, c1, c2 in [
        ("bait_dough",   (248, 232, 186, 255), (224, 198, 138, 255)),
        ("bait_redworm", (222, 74, 72, 255),   (248, 136, 124, 255)),
        ("bait_corn",    (252, 212, 66, 255),  (226, 158, 34, 255)),
        ("bait_loach",   (126, 138, 112, 255), (178, 186, 154, 255)),
    ]:
        img = Image.new("RGBA", (16, 16), (0, 0, 0, 0))
        d = ImageDraw.Draw(img)
        d.ellipse([3, 5, 13, 13], fill=c1)
        d.ellipse([5, 6, 10, 10], fill=c2)
        add_outline(img).resize((32, 32), Image.Resampling.NEAREST).save(STORE / f"{bid}.png")


def main():
    STORE.mkdir(parents=True, exist_ok=True)
    for phase in ("morning", "day", "dusk", "night"):
        gen_store_backdrop(phase).save(STORE / f"store_bg_{phase}.png")
    for pose in ("idle_0", "idle_1", "blink", "wave_0", "wave_1", "happy"):
        gen_fisherman_uncle(pose).save(STORE / f"keeper_{pose}.png")
    gen_gear_and_bait_icons()
    print(f"v0.93.0 store assets generated in {STORE} (total={len(list(STORE.glob('*.png')))})")


if __name__ == "__main__":
    main()
