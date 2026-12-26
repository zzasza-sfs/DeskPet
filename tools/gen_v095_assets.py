#!/usr/bin/env python3
"""
v0.95.0 Pixel Asset Generator for DeskPet Visual Kitchen Studio:
- 4 real-time 4-phase lit Visual Kitchen Studio backdrops (760x210): morning/day/dusk/night
- 4 placeable interactive Room kitchen furniture sprites (Assets/kitchen_v2/furn_*.png)
- Multi-frame continuous cooking animation overlays:
  * chop_0..3.png (knife chopping board motion)
  * flame_0..3.png (dual-burner wok gas flames)
  * ember_0..3.png (charcoal grill glowing embers)
  * wok_0..3.png (cast-iron wok tossing/flipping)
  * steam_puff.png (layered rising pixel steam cloud)
- 20 crisp fresh farm veggie & pure freshwater river fish dish sprites (36x36)
All saved under Assets/kitchen_v2/ so Assets/room/*.png top-level count remains exact 55!
"""
import math
import os
from PIL import Image, ImageDraw

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "kitchen_v2")
os.makedirs(OUT, exist_ok=True)


def save_px(img: Image.Image, name: str):
    img.save(os.path.join(OUT, name), "PNG")


def draw_outlined(w, h, fn, outline=(42, 34, 28, 255)):
    base = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(base)
    fn(d)
    if outline is None:
        return base
    out = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    px, opx = base.load(), out.load()
    for y in range(h):
        for x in range(w):
            if px[x, y][3] > 0:
                opx[x, y] = px[x, y]
            else:
                for dx, dy in ((-1, 0), (1, 0), (0, -1), (0, 1)):
                    nx, ny = x + dx, y + dy
                    if 0 <= nx < w and 0 <= ny < h and px[nx, ny][3] > 0:
                        opx[x, y] = outline
                        break
    return out


def gen_kitchen_backdrops():
    """Generate 4 real-world time lit Visual Kitchen Studio backdrops (190x52 scaled 4x -> 760x208 -> 760x210)."""
    W, H = 190, 52
    palettes = {
        "morning": dict(
            sky=(172, 218, 246), sky2=(246, 218, 178), sun=(255, 244, 174),
            wall=(238, 224, 196), tile=(224, 208, 178), wood=(174, 126, 78), wood_d=(128, 88, 52),
            floor=(196, 152, 104), floor_d=(164, 122, 78), lamp_glow=False, tint=None
        ),
        "day": dict(
            sky=(118, 194, 244), sky2=(174, 224, 250), sun=(255, 242, 134),
            wall=(244, 234, 212), tile=(228, 216, 192), wood=(182, 132, 82), wood_d=(134, 92, 54),
            floor=(204, 158, 108), floor_d=(172, 128, 82), lamp_glow=False, tint=None
        ),
        "dusk": dict(
            sky=(224, 126, 98), sky2=(246, 184, 118), sun=(255, 196, 96),
            wall=(206, 174, 148), tile=(188, 156, 130), wood=(152, 102, 66), wood_d=(108, 68, 42),
            floor=(168, 122, 84), floor_d=(138, 96, 62), lamp_glow=True, tint=(255, 168, 92, 26)
        ),
        "night": dict(
            sky=(24, 34, 62), sky2=(42, 56, 94), sun=(248, 242, 192),
            wall=(136, 126, 118), tile=(118, 110, 104), wood=(114, 82, 54), wood_d=(78, 54, 36),
            floor=(112, 88, 64), floor_d=(88, 66, 46), lamp_glow=True, tint=(24, 34, 64, 48)
        ),
    }

    for phase, p in palettes.items():
        img = Image.new("RGBA", (W, H), p["wall"] + (255,))
        d = ImageDraw.Draw(img)

        # Warm pixel subway backsplash tiles (y=14..34)
        for ty in range(14, 35, 5):
            d.line([(0, ty), (W, ty)], fill=p["tile"] + (255,))
            off = 6 if (ty // 5) % 2 else 0
            for tx in range(off, W, 12):
                d.line([(tx, ty), (tx, ty + 4)], fill=p["tile"] + (255,))

        # Wood ceiling trim & beam
        d.rectangle([0, 0, W, 3], fill=p["wood_d"] + (255,))
        d.rectangle([0, 3, W, 5], fill=p["wood"] + (255,))

        # Wooden kitchen floor (y=36..52)
        d.rectangle([0, 36, W, H], fill=p["floor"] + (255,))
        for fy in range(38, H, 4):
            d.line([(0, fy), (W, fy)], fill=p["floor_d"] + (255,))

        # Real-time sky kitchen window on left (x=8..36, y=8..25)
        d.rectangle([7, 7, 37, 26], fill=p["wood_d"] + (255,))
        for wy in range(9, 25):
            t = (wy - 9) / 15.0
            col = tuple(int(p["sky"][i] * (1 - t) + p["sky2"][i] * t) for i in range(3)) + (255,)
            d.line([(9, wy), (35, wy)], fill=col)
        # Sun / Moon / Stars in window
        if phase == "night":
            d.ellipse([27, 10, 32, 15], fill=p["sun"] + (255,))
            for sx, sy in ((12, 11), (18, 13), (23, 10), (14, 18)):
                d.point((sx, sy), fill=(255, 250, 210, 255))
        else:
            sy = 16 if phase in ("morning", "dusk") else 11
            d.ellipse([25, sy, 31, sy + 6], fill=p["sun"] + (255,))
        # Distant green hill outside window
        hill_col = (62, 92, 66, 255) if phase == "night" else ((112, 146, 84, 255) if phase == "dusk" else (112, 182, 96, 255))
        d.polygon([(9, 24), (16, 19), (26, 21), (35, 18), (35, 24)], fill=hill_col)
        # Window muntins
        d.rectangle([21, 8, 22, 25], fill=p["wood"] + (255,))
        d.rectangle([8, 17, 36, 18], fill=p["wood"] + (255,))

        # Hanging copper pans & spice shelf (x=42..68, y=10..20)
        d.rectangle([42, 11, 68, 12], fill=p["wood_d"] + (255,))
        for bx, col in ((45, (214, 128, 72)), (52, (196, 104, 62)), (60, (124, 166, 102))):
            d.rectangle([bx, 7, bx + 4, 10], fill=col + (255,))
        d.line([(44, 15), (66, 15)], fill=(96, 92, 86, 255))
        for px_ in (47, 55, 62):
            d.line([(px_, 15), (px_, 18)], fill=(86, 82, 76, 255))
            d.ellipse([px_ - 3, 18, px_ + 3, 24], fill=(186, 112, 68, 255), outline=(92, 52, 32, 255))

        # --- Station 1 (Left-Center): Wooden Prep & Chopping Island (x=24..62, y=28..45) ---
        d.rectangle([24, 28, 62, 44], fill=p["wood"] + (255,), outline=p["wood_d"] + (255,))
        d.rectangle([22, 26, 64, 29], fill=(228, 212, 182, 255), outline=p["wood_d"] + (255,))
        # Cutting board resting on island
        d.rectangle([34, 24, 52, 27], fill=(214, 164, 98, 255), outline=(124, 82, 42, 255))
        # Cabinet doors & handles
        d.rectangle([27, 32, 41, 41], fill=p["wood_d"] + (255,))
        d.rectangle([45, 32, 59, 41], fill=p["wood_d"] + (255,))
        d.point((39, 36), fill=(238, 210, 134, 255))
        d.point((47, 36), fill=(238, 210, 134, 255))

        # --- Station 2 (Center): Chinese Dual-Burner Wok Stove + Range Hood (x=76..118) ---
        # Range hood overhead (x=78..116, y=5..15)
        d.rectangle([92, 5, 102, 11], fill=(154, 162, 170, 255), outline=(82, 88, 96, 255))
        d.polygon([(78, 15), (84, 10), (110, 10), (116, 15)], fill=(176, 184, 192, 255), outline=(82, 88, 96, 255))
        # Stove cabinet body (x=76..118, y=27..44)
        d.rectangle([76, 27, 118, 44], fill=(220, 214, 202, 255), outline=(92, 84, 74, 255))
        d.rectangle([75, 25, 119, 28], fill=(108, 114, 122, 255), outline=(56, 60, 68, 255))
        # Dual iron grates + resting cast-iron wok on left burner
        d.rectangle([82, 24, 95, 25], fill=(46, 48, 52, 255))
        d.rectangle([101, 24, 112, 25], fill=(46, 48, 52, 255))
        # Stove knobs & warm oven door
        for kx in (84, 92, 102, 110):
            d.rectangle([kx, 30, kx + 2, 31], fill=(66, 62, 58, 255))
        d.rectangle([82, 34, 112, 42], fill=(64, 68, 76, 255), outline=(42, 44, 50, 255))
        d.rectangle([84, 36, 110, 40], fill=(96, 106, 118, 255))

        # --- Station 3 (Right-Center): Charcoal Fish Grill & Claypot Station (x=130..162) ---
        d.rectangle([130, 28, 162, 44], fill=(156, 94, 68, 255), outline=(92, 48, 34, 255))
        # Brick texture
        for by in (32, 36, 40):
            d.line([(131, by), (161, by)], fill=(116, 66, 46, 255))
        # Dark charcoal grill trough on top
        d.rectangle([132, 25, 160, 29], fill=(54, 52, 56, 255), outline=(32, 30, 34, 255))
        for gx in range(135, 159, 3):
            d.line([(gx, 25), (gx, 27)], fill=(154, 154, 162, 255))
        # Claypot resting beside grill
        d.ellipse([151, 21, 160, 27], fill=(176, 116, 72, 255), outline=(92, 54, 32, 255))

        # --- Station 4 (Far Right): Pixel Dual-Door Freshness Fridge (x=166..185, y=12..44) ---
        d.rectangle([166, 12, 185, 44], fill=(228, 240, 244, 255), outline=(98, 116, 124, 255))
        d.line([(167, 25), (184, 25)], fill=(138, 158, 166, 255))
        d.rectangle([169, 17, 170, 22], fill=(142, 160, 170, 255))
        d.rectangle([169, 28, 170, 35], fill=(142, 160, 170, 255))
        # Tiny cute fridge magnets!
        d.rectangle([176, 15, 178, 17], fill=(236, 108, 86, 255))
        d.rectangle([180, 18, 182, 20], fill=(112, 198, 118, 255))

        # Hanging Pendant Lamps (glow warmly during Dusk & Night!)
        for lx in (44, 146):
            d.line([(lx, 5), (lx, 10)], fill=(72, 66, 60, 255))
            d.polygon([(lx - 4, 13), (lx - 2, 10), (lx + 2, 10), (lx + 4, 13)], fill=(196, 156, 86, 255), outline=(96, 72, 38, 255))
            bulb = (255, 244, 168, 255) if p["lamp_glow"] else (228, 222, 204, 255)
            d.rectangle([lx - 1, 13, lx + 1, 14], fill=bulb)

        # Apply Dusk/Night ambient lighting + soft warm lamp cones!
        if p["tint"]:
            overlay = Image.new("RGBA", (W, H), p["tint"])
            img = Image.alpha_composite(img, overlay)
        if p["lamp_glow"]:
            glow = Image.new("RGBA", (W, H), (0, 0, 0, 0))
            gd = ImageDraw.Draw(glow)
            for lx in (44, 97, 146):
                gd.polygon([(lx - 3, 14), (lx + 3, 14), (lx + 24, 44), (lx - 24, 44)], fill=(255, 222, 132, 42))
            img = Image.alpha_composite(img, glow)

        scaled = img.resize((760, 210), Image.NEAREST)
        save_px(scaled, f"kitchen_bg_{phase}.png")


def gen_4_room_kitchen_furniture():
    """Generate 4 crisp placeable interactive kitchen furniture sprites for Indoor Room."""
    # 1. furn_prep_island.png (64x46)
    def _prep(d):
        d.rectangle([6, 14, 57, 42], fill=(184, 134, 82, 255))
        d.rectangle([3, 10, 60, 16], fill=(236, 222, 196, 255))
        d.rectangle([10, 20, 28, 38], fill=(148, 104, 62, 255))
        d.rectangle([34, 20, 52, 38], fill=(148, 104, 62, 255))
        d.rectangle([24, 27, 26, 30], fill=(242, 212, 132, 255))
        d.rectangle([36, 27, 38, 30], fill=(242, 212, 132, 255))
        # Cutting board + crisp green bokchoy & knife on top
        d.rectangle([16, 6, 42, 11], fill=(214, 164, 96, 255))
        d.rectangle([20, 4, 28, 8], fill=(116, 196, 98, 255))
        d.rectangle([32, 5, 40, 8], fill=(208, 216, 224, 255))
        d.rectangle([40, 6, 45, 8], fill=(104, 68, 42, 255))
    save_px(draw_outlined(64, 46, _prep), "furn_prep_island.png")

    # 2. furn_wok_stove.png (68x54)
    def _stove(d):
        d.rectangle([6, 16, 61, 50], fill=(224, 218, 206, 255))
        d.rectangle([4, 12, 63, 18], fill=(104, 110, 118, 255))
        # Cast-iron wok on left burner + soup pot on right
        d.chord([10, 4, 34, 16], 0, 180, fill=(58, 62, 68, 255))
        d.rectangle([6, 7, 12, 10], fill=(138, 92, 52, 255))
        d.rectangle([40, 5, 56, 14], fill=(198, 124, 68, 255))
        d.rectangle([38, 4, 58, 7], fill=(224, 156, 96, 255))
        # Knobs & oven window
        for kx in (14, 24, 42, 52):
            d.rectangle([kx, 21, kx + 4, 24], fill=(64, 62, 58, 255))
        d.rectangle([14, 28, 53, 45], fill=(68, 74, 82, 255))
        d.rectangle([18, 32, 49, 41], fill=(112, 126, 142, 255))
    save_px(draw_outlined(68, 54, _stove), "furn_wok_stove.png")

    # 3. furn_fridge.png (44x68)
    def _fridge(d):
        d.rectangle([6, 5, 37, 64], fill=(228, 242, 246, 255))
        d.rectangle([8, 7, 35, 29], fill=(240, 249, 252, 255))
        d.rectangle([8, 33, 35, 61], fill=(234, 246, 250, 255))
        d.line([(6, 31), (37, 31)], fill=(124, 146, 156, 255), width=2)
        d.rectangle([11, 16, 13, 25], fill=(142, 164, 174, 255))
        d.rectangle([11, 38, 13, 50], fill=(142, 164, 174, 255))
        # Cute pixel note & fruit magnets
        d.rectangle([23, 12, 29, 18], fill=(252, 232, 134, 255))
        d.rectangle([28, 21, 32, 25], fill=(236, 98, 82, 255))
        d.rectangle([21, 39, 26, 43], fill=(114, 198, 124, 255))
    save_px(draw_outlined(44, 68, _fridge), "furn_fridge.png")

    # 4. furn_fish_grill.png (64x48)
    def _grill(d):
        d.rectangle([6, 16, 57, 44], fill=(164, 98, 72, 255))
        for by in (24, 32, 40):
            d.line([(7, by), (56, by)], fill=(122, 68, 48, 255))
        d.rectangle([5, 11, 58, 18], fill=(56, 54, 58, 255))
        # Glowing charcoal ember bed + grill grate + sizzling fish
        d.rectangle([10, 12, 38, 16], fill=(236, 92, 42, 255))
        d.rectangle([14, 13, 34, 15], fill=(255, 196, 68, 255))
        for gx in range(10, 40, 4):
            d.line([(gx, 11), (gx, 16)], fill=(166, 166, 176, 255))
        # Claypot on right
        d.ellipse([42, 4, 56, 15], fill=(182, 116, 68, 255))
        d.rectangle([45, 2, 53, 5], fill=(214, 152, 96, 255))
    save_px(draw_outlined(64, 48, _grill), "furn_fish_grill.png")


def gen_cooking_anim_frames():
    """Generate smooth 4-frame chopping, stove flames, charcoal embers, wok toss & steam puff!"""
    # 1. chop_0..3.png (48x36)
    for f in range(4):
        def _chop(d, idx=f):
            # Wooden cutting board + veggies being sliced
            d.rectangle([6, 20, 41, 31], fill=(212, 160, 92, 255))
            d.rectangle([10, 22, 24, 28], fill=(104, 192, 92, 255))
            d.rectangle([25, 23, 34, 28], fill=(236, 134, 62, 255))
            # Cleaver knife moving up & chopping down smoothly across 4 frames!
            lift = [0, 8, 11, 3][idx]
            tilt = [0, -3, -2, 2][idx]
            ky = 12 - lift
            d.rectangle([18 + tilt, ky, 33 + tilt, ky + 9], fill=(216, 224, 234, 255))
            d.rectangle([18 + tilt, ky + 7, 33 + tilt, ky + 9], fill=(246, 250, 255, 255))
            d.rectangle([33 + tilt, ky + 2, 42 + tilt, ky + 6], fill=(122, 78, 44, 255))
            if idx == 0:
                # Crisp impact slice flash!
                d.line([(16, 22), (24, 16)], fill=(255, 248, 196, 255), width=2)
        save_px(draw_outlined(48, 36, _chop), f"chop_{f}.png")

    # 2. flame_0..3.png (58x42) — lively blue-core & orange-tip wok flames!
    for f in range(4):
        def _flame(d, idx=f):
            sway = (-2, 0, 2, 1)[idx]
            h_var = (0, 3, -1, 4)[idx]
            for bx in (15, 29, 43):
                # Outer orange tongue
                d.polygon([
                    (bx - 7, 36), (bx + sway, 14 - h_var), (bx + 7, 36)
                ], fill=(248, 118, 36, 235))
                # Mid golden flame
                d.polygon([
                    (bx - 5, 36), (bx + sway // 2, 20 - h_var // 2), (bx + 5, 36)
                ], fill=(255, 212, 74, 245))
                # Hot blue gas core
                d.polygon([
                    (bx - 3, 36), (bx, 27), (bx + 3, 36)
                ], fill=(82, 194, 255, 255))
        save_px(draw_outlined(58, 42, _flame, outline=None), f"flame_{f}.png")

    # 3. ember_0..3.png (58x36) — glowing charcoal embers & rising sparks!
    for f in range(4):
        def _ember(d, idx=f):
            d.rectangle([6, 22, 51, 31], fill=(176, 46, 24, 235))
            d.rectangle([10, 23, 47, 29], fill=(244, 112, 36, 245))
            glow_x = 14 + idx * 7
            d.ellipse([glow_x, 22, glow_x + 14, 30], fill=(255, 218, 86, 255))
            for i in range(5):
                sx = 12 + ((i * 9 + idx * 5) % 36)
                sy = 18 - ((i * 4 + idx * 3) % 14)
                d.rectangle([sx, sy, sx + 2, sy + 2], fill=(255, 228, 108, 255))
        save_px(draw_outlined(58, 36, _ember, outline=None), f"ember_{f}.png")

    # 4. wok_0..3.png (56x38) — cast-iron wok tilting & tossing colorful sizzling food!
    for f in range(4):
        def _wok(d, idx=f):
            lift = (0, 3, 6, 2)[idx]
            # Handle + deep iron wok
            d.rectangle([4, 18 - lift, 15, 22 - lift], fill=(138, 92, 52, 255))
            d.chord([13, 12 - lift, 50, 32 - lift], 0, 180, fill=(58, 62, 70, 255))
            d.line([(14, 22 - lift), (49, 22 - lift)], fill=(122, 130, 142, 255), width=2)
            # Sizzling tossed veggie/fish pieces arcing above wok!
            arc = (2, 7, 11, 5)[idx]
            d.ellipse([20, 15 - arc, 26, 20 - arc], fill=(116, 204, 96, 255))
            d.ellipse([29, 13 - arc, 36, 19 - arc], fill=(244, 158, 64, 255))
            d.ellipse([38, 16 - arc, 44, 21 - arc], fill=(238, 94, 72, 255))
        save_px(draw_outlined(56, 38, _wok), f"wok_{f}.png")

    # 5. steam_puff.png (24x24)
    st = Image.new("RGBA", (24, 24), (0, 0, 0, 0))
    sd = ImageDraw.Draw(st)
    sd.ellipse([4, 8, 15, 19], fill=(255, 252, 244, 175))
    sd.ellipse([9, 5, 20, 16], fill=(255, 252, 244, 195))
    sd.ellipse([7, 10, 18, 21], fill=(255, 250, 238, 165))
    save_px(st, "steam_puff.png")


def make_dish(plate_col, main_col, accent_col, garnish_col, style="plate"):
    """Draw a delicious 36x36 pixel-art cooked dish (plate / bowl / claypot / grilled_fish)."""
    def _draw(d):
        if style == "bowl":
            d.chord([4, 12, 31, 31], 0, 180, fill=plate_col)
            d.ellipse([4, 13, 31, 23], fill=main_col)
            d.ellipse([9, 15, 17, 20], fill=accent_col)
            d.ellipse([18, 16, 26, 21], fill=accent_col)
            d.rectangle([15, 14, 21, 17], fill=garnish_col)
            d.rectangle([12, 28, 23, 31], fill=plate_col)
        elif style == "claypot":
            d.ellipse([5, 11, 30, 30], fill=(166, 98, 58, 255))
            d.rectangle([2, 16, 7, 20], fill=(134, 76, 42, 255))
            d.rectangle([28, 16, 33, 20], fill=(134, 76, 42, 255))
            d.ellipse([7, 12, 28, 21], fill=main_col)
            d.ellipse([10, 14, 18, 19], fill=accent_col)
            d.ellipse([18, 14, 25, 19], fill=garnish_col)
        elif style == "fish_platter":
            # Oval platter + whole golden/steamed freshwater river fish!
            d.ellipse([2, 11, 33, 29], fill=plate_col)
            d.ellipse([5, 13, 30, 27], fill=(248, 244, 232, 255))
            # Cooked whole fish silhouette
            d.ellipse([7, 15, 25, 25], fill=main_col)
            d.polygon([(23, 20), (30, 15), (29, 25)], fill=accent_col)
            # Crispy grill marks or chopped chili / scallion garnish
            for gx in (11, 15, 19):
                d.line([(gx, 16), (gx + 2, 23)], fill=accent_col, width=2)
            d.rectangle([13, 17, 16, 19], fill=garnish_col)
            d.rectangle([18, 19, 21, 21], fill=garnish_col)
            d.point((10, 19), fill=(46, 38, 32, 255))
        else:
            # Classic round porcelain dish
            d.ellipse([3, 11, 32, 30], fill=plate_col)
            d.ellipse([6, 13, 29, 27], fill=(250, 246, 236, 255))
            d.ellipse([8, 14, 27, 25], fill=main_col)
            for ox, oy in ((11, 16), (17, 15), (21, 19), (14, 20)):
                d.ellipse([ox, oy, ox + 5, oy + 4], fill=accent_col)
            d.rectangle([15, 16, 20, 19], fill=garnish_col)
        # Subtle warm steam wisps above every fresh dish!
        d.line([(13, 5), (14, 9)], fill=(255, 250, 238, 190))
        d.line([(21, 4), (22, 8)], fill=(255, 250, 238, 190))
    return draw_outlined(36, 36, _draw)


def gen_20_dishes():
    specs = {
        # 8 Fresh Farm Veggie Dishes
        "dish_stir_bokchoy.png":       dict(plate_col=(222, 232, 238, 255), main_col=(96, 186, 86, 255), accent_col=(154, 224, 126, 255), garnish_col=(248, 232, 164, 255), style="plate"),
        "dish_radish_soup.png":        dict(plate_col=(214, 226, 234, 255), main_col=(244, 238, 218, 255), accent_col=(252, 250, 244, 255), garnish_col=(104, 192, 92, 255), style="bowl"),
        "dish_carrot_stew.png":        dict(plate_col=(236, 204, 152, 255), main_col=(228, 122, 48, 255), accent_col=(248, 174, 78, 255), garnish_col=(114, 196, 98, 255), style="claypot"),
        "dish_potato_pepper.png":      dict(plate_col=(226, 218, 196, 255), main_col=(218, 174, 88, 255), accent_col=(88, 176, 82, 255), garnish_col=(214, 92, 54, 255), style="plate"),
        "dish_tomato_egg_bowl.png":    dict(plate_col=(242, 226, 198, 255), main_col=(228, 76, 56, 255), accent_col=(252, 216, 86, 255), garnish_col=(104, 188, 92, 255), style="bowl"),
        "dish_cucumber_salad.png":     dict(plate_col=(214, 236, 226, 255), main_col=(82, 176, 88, 255), accent_col=(172, 234, 146, 255), garnish_col=(232, 74, 56, 255), style="plate"),
        "dish_corn_eggplant_pot.png":  dict(plate_col=(176, 114, 68, 255), main_col=(142, 84, 156, 255), accent_col=(252, 214, 72, 255), garnish_col=(104, 194, 96, 255), style="claypot"),
        "dish_pumpkin_melon_feast.png":dict(plate_col=(246, 232, 192, 255), main_col=(242, 148, 48, 255), accent_col=(238, 86, 94, 255), garnish_col=(108, 194, 96, 255), style="plate"),

        # 10 Pure Freshwater River Fish Dishes
        "dish_crispy_small_fish.png":  dict(plate_col=(232, 218, 188, 255), main_col=(222, 166, 72, 255), accent_col=(186, 118, 46, 255), garnish_col=(94, 186, 88, 255), style="plate"),
        "dish_milk_crucian_soup.png":  dict(plate_col=(224, 232, 238, 255), main_col=(248, 244, 232, 255), accent_col=(206, 196, 164, 255), garnish_col=(96, 192, 92, 255), style="bowl"),
        "dish_claypot_yellow_catfish.png": dict(plate_col=(176, 108, 62, 255), main_col=(244, 198, 68, 255), accent_col=(250, 246, 234, 255), garnish_col=(96, 194, 94, 255), style="claypot"),
        "dish_charcoal_grass_carp.png":dict(plate_col=(112, 114, 122, 255), main_col=(214, 134, 58, 255), accent_col=(128, 66, 32, 255), garnish_col=(236, 78, 52, 255), style="fish_platter"),
        "dish_braised_red_carp.png":   dict(plate_col=(238, 224, 196, 255), main_col=(214, 78, 46, 255), accent_col=(156, 46, 28, 255), garnish_col=(114, 198, 96, 255), style="fish_platter"),
        "dish_chopped_chili_bighead.png": dict(plate_col=(226, 232, 236, 255), main_col=(232, 204, 166, 255), accent_col=(228, 52, 42, 255), garnish_col=(104, 196, 92, 255), style="fish_platter"),
        "dish_steamed_bream.png":      dict(plate_col=(218, 234, 242, 255), main_col=(216, 224, 230, 255), accent_col=(154, 168, 178, 255), garnish_col=(88, 194, 92, 255), style="fish_platter"),
        "dish_sauerkraut_snakehead.png": dict(plate_col=(232, 218, 184, 255), main_col=(242, 206, 92, 255), accent_col=(248, 246, 238, 255), garnish_col=(228, 68, 48, 255), style="bowl"),
        "dish_pan_perch_culter.png":   dict(plate_col=(94, 96, 104, 255), main_col=(228, 164, 76, 255), accent_col=(156, 96, 42, 255), garnish_col=(108, 196, 96, 255), style="fish_platter"),
        "dish_steamed_mandarin.png":   dict(plate_col=(242, 234, 214, 255), main_col=(234, 208, 114, 255), accent_col=(182, 148, 58, 255), garnish_col=(244, 148, 168, 255), style="fish_platter"),

        # 2 Legendary River King Feasts
        "dish_king_black_carp_tail.png":  dict(plate_col=(236, 206, 124, 255), main_col=(168, 66, 38, 255), accent_col=(252, 206, 74, 255), garnish_col=(104, 198, 96, 255), style="fish_platter"),
        "dish_imperial_river_banquet.png":dict(plate_col=(248, 206, 74, 255), main_col=(252, 216, 86, 255), accent_col=(234, 76, 54, 255), garnish_col=(118, 224, 142, 255), style="fish_platter"),
    }
    assert len(specs) == 20, f"Expected 20 visual kitchen dishes, got {len(specs)}"
    for fn, kw in specs.items():
        save_px(make_dish(**kw), fn)


if __name__ == "__main__":
    gen_kitchen_backdrops()
    gen_4_room_kitchen_furniture()
    gen_cooking_anim_frames()
    gen_20_dishes()
    files = sorted(os.listdir(OUT))
    print(f"Generated {len(files)} visual kitchen assets in {OUT}")
