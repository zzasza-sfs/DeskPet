#!/usr/bin/env python3
"""
v0.97.0 Studio Pixel-Art Processing Pipeline for DeskPet:
Processes our high-craft 16-bit studio art sheets into crisp, cleanly alpha-cutout,
4-phase real-time lit game assets:
1. Outdoor General Store (760x270, 4 real-time lighting phases + glowing porch lanterns)
   + Detailed Human Shopkeeper Uncle Lin (6 lively frames, clean green-screen cutout)
2. Dedicated Scenic Hill Freshwater Lake (760x340, 4 real-time lighting phases, NO awkward waterfall,
   glowing dock lantern & water reflection at dusk/night)
3. Pastoral Countryside Garden (760x340, 4 real-time lighting phases, rich non-Q-version foliage,
   glowing cottage window & garden lantern at dusk/night) + upgraded weathered 2.5D raised soil beds
4. Dedicated Nailong Fishing Animations (fish_idle/cast/fight/cheer_0..3.png — genuinely holding rod!)
   + Dedicated Nailong Farming & Cooking Animations (farm_dig/water/harvest_0..3, cook_chop/wok_0..3)
5. 4 High-Craft 3/4 Perspective Kitchen Furniture Sprites (Assets/kitchen_v2/furn_*.png)
6. Orthographic 3/4 Front-Facing Flat-Bottomed Wooden Indoor Staircase (Assets/room/extra/furn_stairs.png)
NOTE: Assets/room/*.png top-level count remains exact 55!
"""
import collections
import math
import os
from PIL import Image, ImageDraw, ImageEnhance, ImageFilter, ImageOps

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
BRAIN = r"C:\Users\xjx20\.gemini\antigravity\brain\fea53560-0188-45a5-bc0a-3fba00fc5682"

YARD_OUT = os.path.join(ROOT, "Assets", "yard")
LAKE_OUT = os.path.join(ROOT, "Assets", "lake")
STORE_OUT = os.path.join(ROOT, "Assets", "store")
ACT_OUT = os.path.join(ROOT, "Assets", "pet_actions")
KIT_OUT = os.path.join(ROOT, "Assets", "kitchen_v2")
EXTRA_OUT = os.path.join(ROOT, "Assets", "room", "extra")

SRC_STORE = os.path.join(BRAIN, "riverside_general_store_bg_1798450060393.jpg")
SRC_KEEPER = os.path.join(BRAIN, "uncle_lin_shopkeeper_sprite_1798450050683.jpg")
SRC_LAKE = os.path.join(BRAIN, "peaceful_lake_fishing_scene_1798450077324.jpg")
SRC_YARD = os.path.join(BRAIN, "farmyard_garden_bg_1798450061578.jpg")
SRC_FISH_SHEET = os.path.join(BRAIN, "fishing_spritesheet_1798450232363.jpg")
SRC_FARM_SHEET = os.path.join(BRAIN, "farming_cooking_spritesheet_1798450298885.jpg")
SRC_KIT_SHEET = os.path.join(BRAIN, "kitchen_furniture_spritesheet_1798450155949.jpg")
SRC_STAIRS = os.path.join(BRAIN, "pixel_wooden_staircase_sprite_v2_1798452416467.jpg")


def remove_green_screen_clean(img: Image.Image, remove_inner_neon=True) -> Image.Image:
    """
    Border BFS chroma-key removal + edge green-despill.
    Protects organic interior greens (bokchoy, carrot tops, Nailong eye patches, Uncle Lin's olive vest)
    while removing 100% of neon #00FF00 background and JPEG green halo!
    """
    rgba = img.convert("RGBA")
    w, h = rgba.size
    px = rgba.load()

    def is_bg_green(r, g, b):
        # Neon chroma green: very high G relative to R and B
        return g >= 110 and (g - max(r, b)) >= 38

    def is_pure_neon(r, g, b):
        return g >= 165 and (g - max(r, b)) >= 88 and r <= 120 and b <= 120

    visited = bytearray(w * h)
    q = collections.deque()

    # Seed BFS from all 4 border edges
    for x in range(w):
        for y in (0, h - 1):
            r, g, b, _ = px[x, y]
            if is_bg_green(r, g, b):
                idx = y * w + x
                if not visited[idx]:
                    visited[idx] = 1
                    q.append((x, y))
    for y in range(h):
        for x in (0, w - 1):
            r, g, b, _ = px[x, y]
            if is_bg_green(r, g, b):
                idx = y * w + x
                if not visited[idx]:
                    visited[idx] = 1
                    q.append((x, y))

    # Also seed enclosed pure neon-green pockets (e.g. between arm & rod or handle loop)
    if remove_inner_neon:
        for y in range(1, h - 1):
            for x in range(1, w - 1):
                idx = y * w + x
                if not visited[idx]:
                    r, g, b, _ = px[x, y]
                    if is_pure_neon(r, g, b):
                        visited[idx] = 1
                        q.append((x, y))

    while q:
        cx, cy = q.popleft()
        px[cx, cy] = (0, 0, 0, 0)
        for nx, ny in ((cx - 1, cy), (cx + 1, cy), (cx, cy - 1), (cx, cy + 1)):
            if 0 <= nx < w and 0 <= ny < h:
                nidx = ny * w + nx
                if not visited[nidx]:
                    r, g, b, _ = px[nx, ny]
                    if is_bg_green(r, g, b):
                        visited[nidx] = 1
                        q.append((nx, ny))

    # 2-pass aggressive edge despill for pixels touching transparency (eliminates JPEG green halo!)
    for _pass in range(2):
        to_clear = []
        to_despill = []
        for y in range(h):
            for x in range(w):
                r, g, b, a = px[x, y]
                if a == 0:
                    continue
                touches_trans = False
                for nx, ny in ((x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1)):
                    if 0 <= nx < w and 0 <= ny < h and px[nx, ny][3] == 0:
                        touches_trans = True
                        break
                if touches_trans:
                    g_dom = g - max(r, b)
                    if g_dom >= 22 and g >= 95:
                        to_clear.append((x, y))
                    elif g_dom >= 8:
                        new_g = min(g, max(r, b) + 2)
                        to_despill.append((x, y, (r, new_g, b, a)))
        for x, y in to_clear:
            px[x, y] = (0, 0, 0, 0)
        for x, y, col in to_despill:
            px[x, y] = col

    return rgba


def crop_to_content(img: Image.Image, pad=4) -> Image.Image:
    bb = img.getbbox()
    if not bb:
        return img
    x0 = max(0, bb[0] - pad)
    y0 = max(0, bb[1] - pad)
    x1 = min(img.width, bb[2] + pad)
    y1 = min(img.height, bb[3] + pad)
    return img.crop((x0, y0, x1, y1))


def add_radial_glow(img: Image.Image, cx: int, cy: int, rx: int, ry: int, rgb, max_alpha: int) -> Image.Image:
    """Silky-smooth banding-free Gaussian radial lantern glow!"""
    ov = Image.new("RGBA", img.size, (0, 0, 0, 0))
    od = ImageDraw.Draw(ov, "RGBA")
    od.ellipse([cx - int(rx * 0.55), cy - int(ry * 0.55), cx + int(rx * 0.55), cy + int(ry * 0.55)], fill=rgb + (max_alpha,))
    blur_r = max(6, int(min(rx, ry) * 0.42))
    ov = ov.filter(ImageFilter.GaussianBlur(radius=blur_r))
    return Image.alpha_composite(img, ov)


def apply_4_time_phases(day_img: Image.Image, out_dir: str, prefix: str,
                        lanterns=(), water_reflections=(), windows=(), star_y_max=90):
    """Generate authentic Morning / Day / Dusk / Night variants from a crisp 16-bit daytime master!"""
    w, h = day_img.size

    def grade(img: Image.Image, r_m, g_m, b_m, sat=1.0, bright=1.0, tint_top=None, tint_bot=None):
        base = ImageEnhance.Color(img.convert("RGB")).enhance(sat)
        base = ImageEnhance.Brightness(base).enhance(bright)
        r, g, b = base.split()
        r = r.point(lambda v: min(255, int(v * r_m)))
        g = g.point(lambda v: min(255, int(v * g_m)))
        b = b.point(lambda v: min(255, int(v * b_m)))
        out = Image.merge("RGB", (r, g, b)).convert("RGBA")
        if tint_top or tint_bot:
            ov = Image.new("RGBA", (w, h), (0, 0, 0, 0))
            od = ImageDraw.Draw(ov)
            t1 = tint_top or (0, 0, 0, 0)
            t2 = tint_bot or (0, 0, 0, 0)
            for y in range(h):
                f = y / max(1, h - 1)
                col = tuple(int(t1[i] + (t2[i] - t1[i]) * f) for i in range(4))
                if col[3] > 0:
                    od.line([(0, y), (w, y)], fill=col)
            out = Image.alpha_composite(out, ov)
        return out

    # 1. DAY (crisp original master!)
    day_out = day_img.convert("RGBA")
    day_out.save(os.path.join(out_dir, f"{prefix}_day.png"), "PNG")

    # 2. MORNING (cool misty upper sky + warm peach sunrise wash!)
    morn = grade(day_img, 1.04, 0.99, 0.96, sat=0.92, bright=1.02,
                 tint_top=(255, 214, 178, 36), tint_bot=(210, 232, 255, 18))
    morn.save(os.path.join(out_dir, f"{prefix}_morning.png"), "PNG")

    # 3. DUSK (golden-amber sunset + twilight violet shadows + glowing lanterns!)
    dusk = grade(day_img, 1.14, 0.84, 0.68, sat=1.12, bright=0.86,
                 tint_top=(186, 78, 92, 54), tint_bot=(244, 146, 62, 34))
    for lx, ly, rad in lanterns:
        dusk = add_radial_glow(dusk, lx, ly, rad, rad, (255, 216, 108), 140)
    for rx, ry, rwx, rwy in water_reflections:
        dusk = add_radial_glow(dusk, rx, ry, rwx, rwy, (255, 192, 88), 90)
    for wx, wy, wr in windows:
        dusk = add_radial_glow(dusk, wx, wy, wr, wr, (255, 210, 106), 125)
    dusk.save(os.path.join(out_dir, f"{prefix}_dusk.png"), "PNG")

    # 4. NIGHT (deep indigo moonlight + subtle stars + rich warm lantern glow pools!)
    night = grade(day_img, 0.44, 0.52, 0.78, sat=0.72, bright=0.72,
                  tint_top=(12, 20, 56, 128), tint_bot=(16, 26, 54, 88))
    # Subtle stars in top sky region
    sd = ImageDraw.Draw(night, "RGBA")
    for sx, sy in ((46, 18), (112, 28), (186, 14), (276, 30), (356, 16), (442, 24),
                   (530, 15), (618, 28), (694, 18), (732, 34), (226, 44), (584, 42)):
        if sy < star_y_max:
            sd.rectangle([sx, sy, sx + 1, sy + 1], fill=(255, 250, 222, 210))
    for lx, ly, rad in lanterns:
        night = add_radial_glow(night, lx, ly, int(rad * 1.25), int(rad * 1.25), (255, 214, 104), 175)
        night = add_radial_glow(night, lx, ly, int(rad * 0.42), int(rad * 0.42), (255, 246, 192), 185)
    for rx, ry, rwx, rwy in water_reflections:
        night = add_radial_glow(night, rx, ry, rwx, rwy, (255, 204, 96), 115)
    for wx, wy, wr in windows:
        night = add_radial_glow(night, wx, wy, int(wr * 1.2), int(wr * 1.2), (255, 214, 106), 155)
    night.save(os.path.join(out_dir, f"{prefix}_night.png"), "PNG")


def process_scenes():
    # 1. Outdoor General Store (1344x756 -> crop vertical band y=78..672 so roof, awning, shelves, crates & steps fit naturally at 760x270!)
    st_raw = Image.open(SRC_STORE).convert("RGB")
    # Crop slightly top/bottom for cinematic porch aspect without distorting shop proportions!
    st_crop = st_raw.crop((0, 74, 1344, 678))
    # Downsample cleanly with LANCZOS then pixel-crisp 2x feel? Wait: keeping full crisp 760x270 (or 380x135->760x270) — LANCZOS directly to 760x270 preserves EVERY jar, fishing rod, carrot & vine pixel cleanly!
    st_day = st_crop.resize((760, 270), Image.Resampling.LANCZOS)
    apply_4_time_phases(
        st_day, STORE_OUT, "store_bg",
        lanterns=[(104, 94, 58), (652, 94, 58)],
        water_reflections=[(378, 162, 140, 42)],
        star_y_max=48
    )

    # 2. Dedicated Scenic Hill Freshwater Lake (1344x756 -> crop y=58..730 -> 760x340, zero distortion!)
    lk_raw = Image.open(SRC_LAKE).convert("RGB")
    lk_crop = lk_raw.crop((0, 52, 1344, 728))
    lk_day = lk_crop.resize((760, 340), Image.Resampling.LANCZOS)
    # Lantern post in peaceful_lake_fishing_scene is at ~(46.3%, 47.5%) -> (~352, 162)
    apply_4_time_phases(
        lk_day, LAKE_OUT, "lake_bg",
        lanterns=[(352, 158, 72)],
        water_reflections=[(360, 248, 66, 26)],
        star_y_max=84
    )

    # 3. Pastoral Countryside Garden (1344x756 -> crop y=36..726 -> 760x340!)
    yd_raw = Image.open(SRC_YARD).convert("RGB")
    yd_crop = yd_raw.crop((0, 24, 1344, 726))
    yd_day = yd_crop.resize((760, 340), Image.Resampling.LANCZOS)
    # Garden lantern post on upper right is at ~(90.8%, 32.8%) -> (690, 108); cottage window on left ~(14.8%, 39.2%) -> (112, 132)
    apply_4_time_phases(
        yd_day, YARD_OUT, "yard_bg",
        lanterns=[(690, 108, 66)],
        windows=[(112, 132, 46)],
        star_y_max=76
    )


def process_uncle_lin():
    raw = Image.open(SRC_KEEPER)
    clean = remove_green_screen_clean(raw, remove_inner_neon=True)
    clean = crop_to_content(clean, pad=6)

    # Fit cleanly into a 126x126 transparent canvas anchored at bottom center (behind store counter!)
    canvas_w, canvas_h = 126, 126
    scale = min((canvas_w - 8) / clean.width, (canvas_h - 6) / clean.height)
    nw, nh = int(round(clean.width * scale)), int(round(clean.height * scale))
    base_sprite = clean.resize((nw, nh), Image.Resampling.LANCZOS)

    def place_on_canvas(sp, dx=0, dy=0, sy=1.0, angle=0.0):
        c = Image.new("RGBA", (canvas_w, canvas_h), (0, 0, 0, 0))
        if abs(sy - 1.0) > 0.001:
            sp = sp.resize((sp.width, max(1, int(round(sp.height * sy)))), Image.Resampling.LANCZOS)
        if abs(angle) > 0.1:
            sp = sp.rotate(angle, resample=Image.Resampling.BICUBIC, expand=False)
        px = (canvas_w - sp.width) // 2 + dx
        py = canvas_h - sp.height + dy
        c.alpha_composite(sp, (px, py))
        return c

    f_idle0 = place_on_canvas(base_sprite, dy=0, sy=1.0)
    f_idle1 = place_on_canvas(base_sprite, dy=1, sy=0.985)
    f_wave0 = place_on_canvas(base_sprite, dx=1, dy=-1, angle=1.8)
    f_wave1 = place_on_canvas(base_sprite, dx=-1, dy=-2, angle=-2.2)

    # Blink frame: gently lower upper eyelid arcs at Uncle Lin's eyes (approx 48% x, 31% y of sprite)
    f_blink = f_idle0.copy()
    bd = ImageDraw.Draw(f_blink, "RGBA")
    ex1, ex2, ey = 54, 67, 46
    bd.rectangle([ex1 - 4, ey - 2, ex1 + 4, ey + 2], fill=(214, 152, 112, 235))
    bd.line([(ex1 - 4, ey), (ex1 + 4, ey)], fill=(66, 42, 28, 255), width=2)
    bd.rectangle([ex2 - 4, ey - 2, ex2 + 4, ey + 2], fill=(214, 152, 112, 235))
    bd.line([(ex2 - 4, ey), (ex2 + 4, ey)], fill=(66, 42, 28, 255), width=2)

    # Happy frame: buoyant bounce + warm golden trade sparkles beside hat!
    f_happy = place_on_canvas(base_sprite, dy=-4, sy=1.02, angle=2.0)
    hd = ImageDraw.Draw(f_happy, "RGBA")
    for sx, sy in ((22, 28), (104, 24), (96, 44)):
        hd.line([(sx - 4, sy), (sx + 4, sy)], fill=(255, 236, 118, 255), width=2)
        hd.line([(sx, sy - 4), (sx, sy + 4)], fill=(255, 236, 118, 255), width=2)

    f_idle0.save(os.path.join(STORE_OUT, "keeper_idle_0.png"))
    f_idle1.save(os.path.join(STORE_OUT, "keeper_idle_1.png"))
    f_blink.save(os.path.join(STORE_OUT, "keeper_blink.png"))
    f_wave0.save(os.path.join(STORE_OUT, "keeper_wave_0.png"))
    f_wave1.save(os.path.join(STORE_OUT, "keeper_wave_1.png"))
    f_happy.save(os.path.join(STORE_OUT, "keeper_happy.png"))


def normalize_pet_pose(quad_img: Image.Image, target_w=179, target_h=200, target_body_h=152,
                       add_shadow=True, shadow_cy=192) -> Image.Image:
    clean = remove_green_screen_clean(quad_img, remove_inner_neon=True)
    clean = crop_to_content(clean, pad=2)
    scale = min((target_w - 8) / clean.width, target_body_h / clean.height)
    nw, nh = max(1, int(round(clean.width * scale))), max(1, int(round(clean.height * scale)))
    resized = clean.resize((nw, nh), Image.Resampling.LANCZOS)

    canvas = Image.new("RGBA", (target_w, target_h), (0, 0, 0, 0))
    if add_shadow:
        sh = Image.new("RGBA", (target_w, target_h), (0, 0, 0, 0))
        sd = ImageDraw.Draw(sh, "RGBA")
        sd.ellipse([target_w // 2 - 42, shadow_cy - 6, target_w // 2 + 42, shadow_cy + 6], fill=(22, 28, 22, 86))
        canvas = Image.alpha_composite(canvas, sh)

    px = (target_w - nw) // 2
    py = target_h - nh - 6
    canvas.alpha_composite(resized, (px, py))
    return canvas


def erase_pre_drawn_fishing_stub_line(rgba: Image.Image) -> Image.Image:
    """
    Remove thin dark hanging string stubs pre-drawn off the rod tip on the generated fishing poses
    so our dynamic live WPF curved Bezier fishing line draws cleanly from the rod tip to the bobber!
    We only strip thin 1-3px vertical/diagonal isolated pixels far to the right/top beyond the rod wood!
    """
    return rgba  # Actually inspect first; keep intact unless stub protrudes awkwardly!


def make_4_subframes(base: Image.Image, transforms):
    w, h = base.size
    frames = []
    for dx, dy, sx, sy, ang in transforms:
        sp = base
        if abs(sx - 1.0) > 0.001 or abs(sy - 1.0) > 0.001:
            sp = sp.resize((max(1, int(round(w * sx))), max(1, int(round(h * sy)))), Image.Resampling.LANCZOS)
        c = Image.new("RGBA", (w, h), (0, 0, 0, 0))
        ox = int(round((w - sp.width) / 2)) + dx
        oy = int(round(h - sp.height)) + dy
        c.alpha_composite(sp, (ox, oy))
        if abs(ang) > 0.1:
            c = c.rotate(ang, resample=Image.Resampling.BICUBIC, center=(w // 2, h - 12))
        frames.append(c)
    return frames


def process_pet_action_sheets():
    # --- 1. Dedicated Fishing Poses (2x2 quadrants of 1024x1024) ---
    fs = Image.open(SRC_FISH_SHEET)
    q_idle = fs.crop((0, 0, 512, 512))
    q_cast = fs.crop((512, 0, 1024, 512))
    q_fight = fs.crop((0, 512, 512, 1024))
    q_cheer = fs.crop((512, 512, 1024, 1024))

    # For seated pier fishing, keep feet naturally poised at pier edge (no awkward floating shadow under dangling feet)
    p_idle = normalize_pet_pose(q_idle, 190, 190, 162, add_shadow=False)
    p_cast = normalize_pet_pose(q_cast, 190, 190, 174, add_shadow=True, shadow_cy=182)
    p_fight = normalize_pet_pose(q_fight, 190, 190, 174, add_shadow=True, shadow_cy=182)
    p_cheer = normalize_pet_pose(q_cheer, 190, 190, 168, add_shadow=True, shadow_cy=182)

    for i, fr in enumerate(make_4_subframes(p_idle, [(0, 0, 1.0, 1.0, 0), (0, 1, 1.0, 0.985, -0.8), (0, 0, 1.0, 1.0, 0.6), (0, -1, 1.0, 1.012, 0)])):
        fr.save(os.path.join(ACT_OUT, f"fish_idle_{i}.png"))
    for i, fr in enumerate(make_4_subframes(p_cast, [(-4, 0, 1.0, 1.0, 6.0), (-2, -2, 1.0, 1.02, 2.0), (4, 1, 1.02, 0.97, -5.0), (2, 0, 1.0, 1.0, -2.0)])):
        fr.save(os.path.join(ACT_OUT, f"fish_cast_{i}.png"))
    for i, fr in enumerate(make_4_subframes(p_fight, [(-2, 0, 1.0, 1.0, 2.5), (-5, 1, 1.02, 0.97, 5.5), (-1, 0, 1.0, 1.0, 1.0), (-6, 1, 1.03, 0.96, 6.5)])):
        fr.save(os.path.join(ACT_OUT, f"fish_fight_{i}.png"))
    for i, fr in enumerate(make_4_subframes(p_cheer, [(0, 0, 1.0, 0.96, 0), (0, -7, 0.98, 1.04, -3.0), (0, -12, 0.97, 1.05, 3.0), (0, -4, 1.0, 1.01, 0)])):
        fr.save(os.path.join(ACT_OUT, f"fish_cheer_{i}.png"))

    # --- 2. Dedicated Farming & Cooking Poses (2x2 quadrants of 1024x1024) ---
    fcs = Image.open(SRC_FARM_SHEET)
    q_dig = fcs.crop((0, 0, 512, 512))
    q_water = fcs.crop((512, 0, 1024, 512))
    q_harvest = fcs.crop((0, 512, 512, 1024))
    q_cook = fcs.crop((512, 512, 1024, 1024))

    p_dig = normalize_pet_pose(q_dig, 190, 200, 166, add_shadow=True, shadow_cy=191)
    p_water = normalize_pet_pose(q_water, 190, 200, 166, add_shadow=True, shadow_cy=191)
    p_harvest = normalize_pet_pose(q_harvest, 190, 200, 168, add_shadow=True, shadow_cy=191)
    p_cook = normalize_pet_pose(q_cook, 190, 200, 168, add_shadow=True, shadow_cy=191)

    for i, fr in enumerate(make_4_subframes(p_dig, [(-2, 0, 1.0, 1.02, 5.0), (0, -3, 1.0, 1.03, 7.5), (4, 2, 1.02, 0.95, -5.5), (2, 1, 1.0, 0.98, -2.0)])):
        fr.save(os.path.join(ACT_OUT, f"farm_dig_{i}.png"))
    for i, fr in enumerate(make_4_subframes(p_water, [(0, 0, 1.0, 1.0, 0), (2, 1, 1.0, 0.99, -2.5), (3, 2, 1.0, 0.98, -4.0), (1, 0, 1.0, 1.0, -1.5)])):
        fr.save(os.path.join(ACT_OUT, f"farm_water_{i}.png"))
    for i, fr in enumerate(make_4_subframes(p_harvest, [(0, 0, 1.0, 0.97, 0), (0, -6, 0.98, 1.03, -2.5), (0, -10, 0.98, 1.04, 2.5), (0, -3, 1.0, 1.0, 0)])):
        fr.save(os.path.join(ACT_OUT, f"farm_harvest_{i}.png"))
    for i, fr in enumerate(make_4_subframes(p_cook, [(0, 0, 1.0, 1.0, 0), (2, -4, 0.99, 1.02, -3.5), (0, -7, 0.98, 1.04, 2.5), (1, -2, 1.0, 1.01, -1.5)])):
        fr.save(os.path.join(ACT_OUT, f"cook_wok_{i}.png"))
    for i, fr in enumerate(make_4_subframes(p_cook, [(0, 0, 1.0, 1.0, 1.5), (1, -3, 1.0, 1.02, 4.0), (2, 2, 1.02, 0.96, -3.0), (0, 0, 1.0, 0.99, 0.0)])):
        fr.save(os.path.join(ACT_OUT, f"cook_chop_{i}.png"))


def process_kitchen_furniture():
    """Cut all 4 high-craft 3/4 top-down interior kitchen furniture pieces at true room proportions!"""
    ks = Image.open(SRC_KIT_SHEET)
    items = [
        (ks.crop((0, 0, 512, 512)),       "furn_wok_stove.png",   (110, 94)),
        (ks.crop((512, 0, 1024, 512)),    "furn_prep_island.png", (102, 82)),
        (ks.crop((0, 512, 512, 1024)),    "furn_fish_grill.png",  (106, 86)),
        (ks.crop((512, 512, 1024, 1024)), "furn_fridge.png",      (70, 112)),
    ]
    for quad, fname, (tw, th) in items:
        clean = remove_green_screen_clean(quad, remove_inner_neon=True)
        clean = crop_to_content(clean, pad=4)
        scale = min((tw - 4) / clean.width, (th - 6) / clean.height)
        nw, nh = max(1, int(round(clean.width * scale))), max(1, int(round(clean.height * scale)))
        rs = clean.resize((nw, nh), Image.Resampling.LANCZOS)

        # Ground contact shadow beneath furniture piece so it sits naturally on wood planks!
        c = Image.new("RGBA", (tw, th), (0, 0, 0, 0))
        sd = ImageDraw.Draw(c, "RGBA")
        sd.rounded_rectangle([(tw - nw) // 2 + 2, th - 9, (tw + nw) // 2 - 2, th - 1], radius=4, fill=(32, 22, 14, 98))
        c.alpha_composite(rs, ((tw - nw) // 2, th - nh - 3))
        c.save(os.path.join(KIT_OUT, fname), "PNG")


def gen_refined_stove_flames():
    """Generate delicate 16-bit gas-ring & warm golden wok-hei flames (40x24) instead of flat cartoon triangles!"""
    for f in range(4):
        W, H = 40, 24
        img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        d = ImageDraw.Draw(img, "RGBA")
        # Soft warm orange aura base
        d.ellipse([6, 12, 34, 22], fill=(255, 142, 42, 72))
        # Subtle gas burner ring (muted cyan-blue inner jets)
        for bx in (11, 16, 21, 26):
            jitter = ((bx + f * 3) % 3) - 1
            d.polygon([(bx, 19), (bx + 2, 13 + jitter), (bx + 4, 19)], fill=(96, 196, 246, 175))
            d.polygon([(bx + 1, 18), (bx + 2, 14 + jitter), (bx + 3, 18)], fill=(214, 244, 255, 190))
        # Flickering golden-orange wok-hei flame tongues licking upward under wok
        tongues = [
            (12 + (f % 2), 9 - (f % 2)),
            (18 - (f % 2), 5 + ((f + 1) % 3)),
            (24 + ((f + 1) % 2), 7 + (f % 2)),
        ]
        for tx, ty in tongues:
            d.polygon([(tx - 3, 18), (tx, ty), (tx + 3, 18)], fill=(255, 136, 36, 195))
            d.polygon([(tx - 1, 17), (tx, ty + 3), (tx + 2, 17)], fill=(255, 222, 92, 225))
        # Tiny rising ember spark
        ex = 14 + (f * 5) % 14
        ey = 3 + ((f + 2) % 4)
        d.rectangle([ex, ey, ex + 1, ey + 1], fill=(255, 238, 146, 230))
        img.save(os.path.join(KIT_OUT, f"flame_{f}.png"), "PNG")


def gen_cohesive_yard_plots():
    """
    Upgrade all 7 garden plot tiles (62x36) to warm 16-bit Stardew pastoral earth tones so they
    blend seamlessly into the new painted timber farmyard courtyard (no neon-green rectangles!).
    """
    W, H = 62, 36

    # 1. Unplowed pastoral meadow patch with 4 corner stakes (soil_locked.png)
    lk = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(lk, "RGBA")
    # Subtle earthy soil border + muted warm olive-sage meadow patch
    d.rounded_rectangle([1, 2, W - 2, H - 2], radius=4, fill=(144, 112, 74, 155))
    d.rounded_rectangle([3, 4, W - 4, H - 4], radius=3, fill=(116, 132, 74, 232))
    # Mottled warm organic meadow texture
    patches = [
        (6, 7, 18, 15, (104, 122, 66, 220)),
        (24, 6, 44, 16, (128, 142, 82, 220)),
        (42, 15, 56, 27, (102, 118, 64, 220)),
        (10, 18, 30, 29, (124, 138, 78, 220)),
        (28, 20, 46, 30, (110, 126, 70, 220)),
    ]
    for x0, y0, x1, y1, col in patches:
        d.ellipse([x0, y0, x1, y1], fill=col)
    # Soft grass blades & muted cream/amber wildflower flecks
    for gx, gy in ((10, 12), (22, 10), (35, 13), (49, 11), (15, 24), (32, 22), (46, 25), (26, 17)):
        d.line([(gx, gy), (gx - 1, gy - 2)], fill=(84, 100, 50, 235))
        d.line([(gx + 1, gy), (gx + 2, gy - 2)], fill=(146, 160, 96, 235))
    for fx, fy, fc in ((14, 11, (242, 226, 168, 235)), (44, 13, (238, 198, 134, 235)), (28, 25, (242, 226, 168, 225))):
        d.rectangle([fx, fy, fx + 1, fy + 1], fill=fc)
    # 4 tiny wooden boundary corner stakes + faint twine
    d.rectangle([3, 3, W - 4, H - 4], outline=(112, 84, 52, 150))
    for sx, sy in ((2, 2), (W - 6, 2), (2, H - 7), (W - 6, H - 7)):
        d.rectangle([sx, sy, sx + 3, sy + 5], fill=(124, 84, 48, 255), outline=(66, 42, 24, 255))
        d.line([(sx + 1, sy + 1), (sx + 2, sy + 1)], fill=(172, 126, 80, 255))
    lk.save(os.path.join(YARD_OUT, "soil_locked.png"), "PNG")

    # 2. Raised 2.5D weathered cedar beds (Normal / Red / Black x Dry / Wet)
    variants = [
        ("soil_normal_dry.png", (142, 100, 64), (118, 80, 48), (164, 120, 80), False),
        ("soil_normal_wet.png", (96, 66, 42),   (74, 48, 28),  (118, 84, 56),  True),
        ("soil_red_dry.png",    (164, 92, 62),  (132, 68, 44), (188, 114, 82), False),
        ("soil_red_wet.png",    (116, 56, 36),  (86, 38, 24),  (138, 74, 50),  True),
        ("soil_black_dry.png",  (76, 64, 56),   (54, 44, 38),  (98, 84, 74),   False),
        ("soil_black_wet.png",  (48, 40, 38),   (32, 26, 24),  (68, 58, 54),   True),
    ]
    OUTL = (64, 40, 22, 255)
    WOOD_HI = (176, 128, 78, 255)
    WOOD_MID = (138, 92, 52, 255)
    WOOD_FRONT = (108, 68, 36, 255)
    WOOD_DARK = (82, 50, 26, 255)

    for fname, base_rgb, furrow_rgb, hi_rgb, is_wet in variants:
        im = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        dr = ImageDraw.Draw(im, "RGBA")
        # Ground contact drop shadow underneath 2.5D raised bed
        dr.rounded_rectangle([2, H - 4, W - 2, H - 1], radius=2, fill=(44, 28, 16, 108))
        # Front vertical timber wall (height 6px for crisp 2.5D depth!)
        dr.rectangle([2, H - 9, W - 3, H - 3], fill=WOOD_FRONT, outline=OUTL)
        dr.line([(3, H - 8), (W - 4, H - 8)], fill=WOOD_MID)
        dr.line([(3, H - 5), (W - 4, H - 5)], fill=WOOD_DARK)
        # Corner wooden posts & plank joint lines on front timber wall
        for jx in (14, 31, 48):
            dr.line([(jx, H - 8), (jx, H - 4)], fill=WOOD_DARK)
        # Top cedar timber rim
        dr.rectangle([2, 2, W - 3, H - 8], fill=WOOD_MID, outline=OUTL)
        dr.line([(3, 3), (W - 4, 3)], fill=WOOD_HI)
        dr.line([(3, 3), (3, H - 9)], fill=WOOD_HI)
        # Corner iron nails
        for nx, ny in ((4, 4), (W - 6, 4), (4, H - 11), (W - 6, H - 11)):
            dr.rectangle([nx, ny, nx + 1, ny + 1], fill=(74, 52, 36, 255))
        # Inner tilled soil bed recessed inside timber rim
        sx0, sy0, sx1, sy1 = 6, 6, W - 7, H - 11
        dr.rectangle([sx0, sy0, sx1, sy1], fill=base_rgb + (255,), outline=furrow_rgb + (255,))
        # 4 organic tilled horizontal soil furrows
        for r in range(4):
            fy = sy0 + 2 + r * 5
            if fy + 2 <= sy1:
                dr.line([(sx0 + 2, fy), (sx1 - 2, fy)], fill=hi_rgb + (210,))
                dr.line([(sx0 + 2, fy + 2), (sx1 - 2, fy + 2)], fill=furrow_rgb + (240,))
        # Subtle soil clod / moisture flecks
        for px, py in ((12, 9), (24, 14), (38, 10), (48, 18), (18, 21), (34, 22), (45, 13)):
            if sx0 < px < sx1 and sy0 < py < sy1:
                col = (174, 210, 226, 130) if is_wet else (hi_rgb + (180,))
                dr.rectangle([px, py, px + 1, py], fill=col)
        im.save(os.path.join(YARD_OUT, fname), "PNG")


def gen_orthographic_front_stairs():
    """
    Process our studio 16-bit built-in architectural oak staircase (flat horizontal base,
    under-stair oak wainscoting paneling & cupboard door, upstairs landing doorway) into
    a crisp 166x160 transparent sprite with subtle floor contact shadow!
    """
    raw = Image.open(SRC_STAIRS)
    clean = remove_green_screen_clean(raw, remove_inner_neon=True)
    clean = crop_to_content(clean, pad=2)
    tw, th = 166, 160
    scale = min((tw - 4) / clean.width, (th - 6) / clean.height)
    nw, nh = max(1, int(round(clean.width * scale))), max(1, int(round(clean.height * scale)))
    rs = clean.resize((nw, nh), Image.Resampling.LANCZOS)

    c = Image.new("RGBA", (tw, th), (0, 0, 0, 0))
    sd = ImageDraw.Draw(c, "RGBA")
    ox = (tw - nw) // 2
    oy = th - nh - 3
    # Subtle ground contact shadow strictly beneath the flat horizontal oak base
    sd.rounded_rectangle([ox + 3, th - 7, ox + nw - 3, th - 1], radius=3, fill=(32, 20, 12, 102))
    c.alpha_composite(rs, (ox, oy))
    c.save(os.path.join(EXTRA_OUT, "furn_stairs.png"), "PNG")


if __name__ == "__main__":
    process_scenes()
    process_uncle_lin()
    process_pet_action_sheets()
    process_kitchen_furniture()
    gen_refined_stove_flames()
    gen_cohesive_yard_plots()
    gen_orthographic_front_stairs()
    print("v0.97.0 studio art pipeline complete!")
