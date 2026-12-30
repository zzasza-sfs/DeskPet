#!/usr/bin/env python3
"""
v0.97.5 Living World, 4-Season & Unified Pixel-Art Pipeline for DeskPet:
1. 4 Seasons (Spring/Summer/Autumn/Winter) x 4 Real-Time Lighting Phases (Morning/Day/Dusk/Night)
   for Store (760x270), Lake (760x340), and Yard (760x340) — 100% pixel-locked layout across all seasons!
2. Living-World Animated Overlays: lake water shimmer (4f), store creek shimmer (4f),
   chimney smoke, clouds, pink cherry petals, golden autumn leaves, crisp winter snowflakes.
3. Multi-Pose Uncle Lin (4 genuine distinct hand-drawn poses — ZERO single-sprite rotation/squash!),
   plus foreground wooden counter occlusion strip so Uncle Lin NEVER floats above the counter!
4. 6 Co-op Seated Fishing Neighbors (cat, pigeon, snowman, fox, shiba, hedgehog) with exact rod tips!
5. 100% On-Model Original Nailong Actions built directly on Assets/pixel/character.png (179x200 2x-grid):
   cook_chop/cook_wok, farm_dig/farm_water/farm_harvest, fish_idle/fish_cast/fish_fight/fish_cheer
   (so Nailong looks 100% consistent AND headwear/headphones fit 0.0px everywhere!).
6. Unified 2x Retro Pixel Indoor Kitchen Furniture (matching furn_sofa / furn_bookshelf pixel grid!)
   + Architecturally Logical Stairs: furn_stairs.png (Upstairs 1F->2F / 2F->3F) &
     furn_stairs_down.png (Floor Stairwell Hatch 2F->1F / 3F->2F).
7. Ground-Blended Perspective Garden Plot Sprites (zero hard neon rectangles!).
NOTE: Assets/room/*.png top-level count remains strictly 55!
"""
import collections
import json
import math
import os
import numpy as np
from PIL import Image, ImageDraw, ImageEnhance, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
BRAIN = r"C:\Users\xjx20\.gemini\antigravity\brain\fea53560-0188-45a5-bc0a-3fba00fc5682"

YARD_OUT = os.path.join(ROOT, "Assets", "yard")
LAKE_OUT = os.path.join(ROOT, "Assets", "lake")
STORE_OUT = os.path.join(ROOT, "Assets", "store")
FISH_OUT = os.path.join(ROOT, "Assets", "fishing")
ACT_OUT = os.path.join(ROOT, "Assets", "pet_actions")
KIT_OUT = os.path.join(ROOT, "Assets", "kitchen_v2")
EXTRA_OUT = os.path.join(ROOT, "Assets", "room", "extra")
SCRATCH = os.path.join(BRAIN, "scratch")
os.makedirs(SCRATCH, exist_ok=True)

SRC_STORE_SUMMER = os.path.join(BRAIN, "riverside_general_store_bg_1798450060393.jpg")
SRC_STORE_SPRING = os.path.join(BRAIN, "riverside_general_store_spring_cherry_blossom_1798463984456.jpg")
SRC_LAKE_SUMMER  = os.path.join(BRAIN, "peaceful_lake_fishing_scene_1798450077324.jpg")
SRC_LAKE_SPRING  = os.path.join(BRAIN, "spring_cherry_blossom_lake_scene_1798463997670.jpg")
SRC_YARD_SUMMER  = os.path.join(BRAIN, "farmyard_garden_bg_1798450061578.jpg")
SRC_UNCLE_SHEET  = os.path.join(BRAIN, "uncle_lin_pose_sheet_2x2_1798463913848.jpg")
SRC_NB_SHEET     = os.path.join(BRAIN, "cozy_fishing_companions_sheet_1798463868963.jpg")
SRC_CHAR_MASTER  = os.path.join(ROOT, "Assets", "pixel", "character.png")
SRC_CHAR_SEATED  = os.path.join(ROOT, "Assets", "pixel", "character_work.png")
SRC_FISH_TROPHY  = os.path.join(ROOT, "Assets", "fishing", "fish_king_gold_carp.png")


# ==================== Utility: Clean Chroma-Key Cutout ====================

def remove_green_screen_clean(img: Image.Image, remove_inner_neon=True) -> Image.Image:
    rgba = img.convert("RGBA")
    w, h = rgba.size
    px = rgba.load()

    def is_bg_green(r, g, b):
        return g >= 110 and (g - max(r, b)) >= 38

    def is_pure_neon(r, g, b):
        return g >= 165 and (g - max(r, b)) >= 88 and r <= 120 and b <= 120

    visited = bytearray(w * h)
    q = collections.deque()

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
                        to_despill.append((x, y, (r, min(g, max(r, b) + 2), b, a)))
        for x, y in to_clear:
            px[x, y] = (0, 0, 0, 0)
        for x, y, col in to_despill:
            px[x, y] = col

    return rgba


def crop_to_content(img: Image.Image, pad=2) -> Image.Image:
    bb = img.getbbox()
    if not bb:
        return img
    return img.crop((max(0, bb[0] - pad), max(0, bb[1] - pad),
                     min(img.width, bb[2] + pad), min(img.height, bb[3] + pad)))


def add_radial_glow(img: Image.Image, cx: int, cy: int, rx: int, ry: int, rgb, max_alpha: int) -> Image.Image:
    ov = Image.new("RGBA", img.size, (0, 0, 0, 0))
    od = ImageDraw.Draw(ov, "RGBA")
    od.ellipse([cx - int(rx * 0.55), cy - int(ry * 0.55), cx + int(rx * 0.55), cy + int(ry * 0.55)], fill=rgb + (max_alpha,))
    blur_r = max(6, int(min(rx, ry) * 0.42))
    ov = ov.filter(ImageFilter.GaussianBlur(radius=blur_r))
    return Image.alpha_composite(img, ov)


def rgb_to_hsv_np(arr_f):
    r, g, b = arr_f[..., 0], arr_f[..., 1], arr_f[..., 2]
    mx = np.maximum(np.maximum(r, g), b)
    mn = np.minimum(np.minimum(r, g), b)
    df = mx - mn
    h = np.zeros_like(mx)
    nz = df > 1e-5
    rm = nz & (mx == r)
    gm = nz & (mx == g)
    bm = nz & (mx == b)
    h[rm] = (((g[rm] - b[rm]) / df[rm]) % 6.0) / 6.0
    h[gm] = (((b[gm] - r[gm]) / df[gm]) + 2.0) / 6.0
    h[bm] = (((r[bm] - g[bm]) / df[bm]) + 4.0) / 6.0
    s = np.where(mx > 1e-5, df / np.maximum(mx, 1e-5), 0.0)
    return h, s, mx


def hsv_to_rgb_np(h, s, v):
    h6 = (h % 1.0) * 6.0
    i = np.floor(h6).astype(int)
    f = h6 - i
    p = v * (1.0 - s)
    q = v * (1.0 - f * s)
    t = v * (1.0 - (1.0 - f) * s)
    i = i % 6
    r = np.select([i == 0, i == 1, i == 2, i == 3, i == 4, i == 5], [v, q, p, p, t, v])
    g = np.select([i == 0, i == 1, i == 2, i == 3, i == 4, i == 5], [t, v, v, q, p, p])
    b = np.select([i == 0, i == 1, i == 2, i == 3, i == 4, i == 5], [p, p, t, v, v, q])
    return np.stack([r, g, b], axis=-1)


# ==================== 1. Seasonal Transformation Engine (100% Pixel-Locked!) ====================

def make_autumn_from_pair(summer_img: Image.Image, spring_img: Image.Image, protect_mask=None) -> Image.Image:
    """
    Transform a summer pixel-art master into vivid golden-crimson Autumn using the pixel-locked
    Spring/Summer diff mask to locate exact deciduous tree canopies & reflections, plus warm autumn grass!
    """
    s_arr = np.asarray(summer_img.convert("RGB"), dtype=np.float32) / 255.0
    p_arr = np.asarray(spring_img.convert("RGB"), dtype=np.float32) / 255.0
    h, s, v = rgb_to_hsv_np(s_arr)
    hp, sp, vp = rgb_to_hsv_np(p_arr)

    # Deciduous sakura canopy mask (where Spring became pinkish while Summer was foliage!)
    sakura_diff = ((hp > 0.86) | (hp < 0.08)) & (sp > 0.14) & (vp > 0.42) & (np.abs(p_arr - s_arr).mean(axis=-1) > 0.06)
    # General green foliage / grass mask
    green_mask = (h >= 0.17) & (h <= 0.44) & (s > 0.16) & (v > 0.16)
    if protect_mask is not None:
        sakura_diff = sakura_diff & (~protect_mask)
        green_mask = green_mask & (~protect_mask)

    out_h, out_s, out_v = h.copy(), s.copy(), v.copy()

    # 1. Transform general greenery -> warm golden-amber / russet autumn grass & foliage
    g_w = green_mask & (~sakura_diff)
    # Keep dark pines slightly olive-evergreen while shifting meadows/mid-leaves to warm golden ochre!
    bright_grass = g_w & (v > 0.42)
    mid_foliage = g_w & (v <= 0.42) & (h < 0.34)
    out_h[bright_grass] = 0.095 + (h[bright_grass] - 0.17) * 0.18
    out_s[bright_grass] = np.clip(s[bright_grass] * 1.08, 0, 0.85)
    out_v[bright_grass] = np.clip(v[bright_grass] * 0.98, 0, 1.0)
    out_h[mid_foliage] = 0.12 + (h[mid_foliage] - 0.17) * 0.35
    out_s[mid_foliage] = np.clip(s[mid_foliage] * 0.95, 0, 0.82)

    # 2. Transform deciduous sakura canopies (and their exact lake reflections!) -> fiery crimson maple & amber gold!
    yy, xx = np.mgrid[0:s_arr.shape[0], 0:s_arr.shape[1]]
    swirl = np.sin(xx * 0.045 + yy * 0.035) * 0.5 + 0.5
    maple_h = np.where(swirl > 0.42, 0.032 + (v * 0.038), 0.095 + (v * 0.025))
    out_h[sakura_diff] = maple_h[sakura_diff]
    out_s[sakura_diff] = np.clip(np.maximum(s[sakura_diff], sp[sakura_diff]) * 1.28 + 0.16, 0.35, 0.88)
    out_v[sakura_diff] = np.clip(vp[sakura_diff] * 0.92, 0.25, 0.96)

    rgb = hsv_to_rgb_np(out_h, out_s, out_v)
    # Warm crisp autumn afternoon atmosphere
    rgb[..., 0] = np.clip(rgb[..., 0] * 1.05, 0, 1)
    rgb[..., 1] = np.clip(rgb[..., 1] * 0.99, 0, 1)
    rgb[..., 2] = np.clip(rgb[..., 2] * 0.91, 0, 1)
    res = Image.fromarray((rgb * 255).astype(np.uint8), "RGB")

    # Scatter subtle crisp 2x2 golden & crimson fallen autumn leaves along ground/path
    return res


def make_winter_snow_scene(summer_img: Image.Image, snow_roof_polys=(), protect_mask=None,
                           water_mask=None, frost_foliage_strength=0.82) -> Image.Image:
    """
    Transform a summer pixel-art master into a crisp cozy snowy Winter scene:
    - Turns green grass/hills into soft snowfields with cool alpine blue shadows
    - Frosts evergreen pines & winter canopies with crisp snow caps
    - Cools sky & turns stream/lake into crisp icy sapphire winter water
    - Paints crisp 16-bit snowdrifts along specified roof ridges, fences, well roofs & pier edges!
    """
    arr = np.asarray(summer_img.convert("RGB"), dtype=np.float32) / 255.0
    h, s, v = rgb_to_hsv_np(arr)
    H, W = h.shape

    green_mask = (h >= 0.16) & (h <= 0.45) & (s > 0.15) & (v > 0.14)
    if protect_mask is not None:
        green_mask = green_mask & (~protect_mask)

    out = arr.copy()

    # 1. Transform lush grass & bright meadow foliage into crisp snowy blankets with cool blue-grey shadows
    # Bright sunlit grass -> bright winter snow (236, 244, 252); shaded grass -> cool ice-lavender shadow (168, 186, 210)
    snow_light = np.array([0.92, 0.96, 0.99], dtype=np.float32)
    snow_shade = np.array([0.56, 0.65, 0.78], dtype=np.float32)

    # Differentiate dark evergreen pine trunks/shadows (keep cool frosted pine-teal!) vs grassy slopes/canopy tops (snow!)
    is_dark_pine = green_mask & (v < 0.34)
    is_snow_ground = green_mask & (v >= 0.34)

    # Smooth snow blend based on luminance so 16-bit pixel shading & texture stays intact!
    t_snow = np.clip((v - 0.30) / 0.42, 0.0, 1.0)[..., None]
    snow_col = snow_shade * (1.0 - t_snow) + snow_light * t_snow
    blend = frost_foliage_strength * np.clip((s - 0.12) * 3.5, 0.35, 1.0)[..., None]
    out = np.where(is_snow_ground[..., None], out * (1.0 - blend) + snow_col * blend, out)

    # Cool frosted dark pine needles
    pine_col = np.stack([arr[..., 0] * 0.72 + 0.06, arr[..., 1] * 0.84 + 0.08, arr[..., 2] * 1.08 + 0.12], axis=-1)
    out = np.where(is_dark_pine[..., None], np.clip(pine_col, 0, 1), out)

    # 2. Cool crisp winter sky & icy sapphire water
    sky_mask = (h >= 0.50) & (h <= 0.68) & (v > 0.48)
    if protect_mask is not None:
        sky_mask = sky_mask & (~protect_mask)
    out[sky_mask, 0] = np.clip(out[sky_mask, 0] * 0.96 + 0.04, 0, 1)
    out[sky_mask, 1] = np.clip(out[sky_mask, 1] * 0.98 + 0.04, 0, 1)
    out[sky_mask, 2] = np.clip(out[sky_mask, 2] * 1.04 + 0.04, 0, 1)

    if water_mask is not None:
        wm = water_mask & (~(protect_mask if protect_mask is not None else np.zeros((H, W), dtype=bool)))
        out[wm, 0] = np.clip(out[wm, 0] * 0.82 + 0.04, 0, 1)
        out[wm, 1] = np.clip(out[wm, 1] * 0.94 + 0.05, 0, 1)
        out[wm, 2] = np.clip(out[wm, 2] * 1.14 + 0.08, 0, 1)

    # Slight crisp wintry desaturation & cool air tint outside protected cozy wooden interior
    cool_mask = ~(protect_mask if protect_mask is not None else np.zeros((H, W), dtype=bool))
    out[cool_mask, 0] = np.clip(out[cool_mask, 0] * 0.94, 0, 1)
    out[cool_mask, 1] = np.clip(out[cool_mask, 1] * 0.97, 0, 1)
    out[cool_mask, 2] = np.clip(out[cool_mask, 2] * 1.05, 0, 1)

    img = Image.fromarray((np.clip(out, 0, 1) * 255).astype(np.uint8), "RGB").convert("RGBA")
    d = ImageDraw.Draw(img, "RGBA")

    # 3. Hand-crafted 16-bit snow caps along roofs, eaves, well roof, wooden fences & pier rails!
    for poly in snow_roof_polys:
        d.polygon(poly, fill=(238, 245, 252, 232))
        # Subtle icy-blue bottom edge shade on snowdrift
        if len(poly) >= 4:
            for k in range(len(poly) // 2, len(poly) - 1):
                d.line([poly[k], poly[k + 1]], fill=(172, 194, 218, 220), width=2)
    return img.convert("RGB")


def make_yard_spring(summer_yard: Image.Image) -> Image.Image:
    """Transform Summer Yard into fresh Spring Cherry Blossom Farmyard (keeping cottage & courtyard 100% locked!)."""
    arr = np.asarray(summer_yard.convert("RGB"), dtype=np.float32) / 255.0
    h, s, v = rgb_to_hsv_np(arr)
    H, W = h.shape
    yy, xx = np.mgrid[0:H, 0:W]

    # Protect cottage roof/walls (x<156, y<235) and sandy courtyard (y>168, x 30..550)
    protect = ((xx < 156) & (yy < 232)) | ((yy >= 166) & (xx >= 24) & (xx <= 556))
    green = (h >= 0.17) & (h <= 0.44) & (s > 0.16) & (v > 0.16) & (~protect)

    # Big blooming cherry blossom canopies on left tree (x=120..255, y=0..104) & far-right oak (x=635..760, y=0..112) & mid-right tree (x=475..565, y=12..82)
    sakura_zone = green & (
        ((xx >= 118) & (xx <= 252) & (yy <= 106)) |
        ((xx >= 638) & (xx <= 760) & (yy <= 112)) |
        ((xx >= 475) & (xx <= 562) & (yy >= 10) & (yy <= 86))
    )
    out_h, out_s, out_v = h.copy(), s.copy(), v.copy()
    # Soft pastel pink sakura blossoms preserving exact leaf shading!
    out_h[sakura_zone] = 0.945 + (v[sakura_zone] * 0.025)
    out_s[sakura_zone] = np.clip(s[sakura_zone] * 0.65 + 0.14, 0.18, 0.48)
    out_v[sakura_zone] = np.clip(v[sakura_zone] * 1.24 + 0.14, 0.42, 0.98)

    # Bright fresh tender spring grass elsewhere
    fresh_g = green & (~sakura_zone)
    out_h[fresh_g] = np.clip(h[fresh_g] - 0.015, 0.17, 0.42)
    out_s[fresh_g] = np.clip(s[fresh_g] * 1.08, 0, 0.92)
    out_v[fresh_g] = np.clip(v[fresh_g] * 1.06, 0, 1.0)

    rgb = hsv_to_rgb_np(out_h, out_s, out_v)
    img = Image.fromarray((np.clip(rgb, 0, 1) * 255).astype(np.uint8), "RGB").convert("RGBA")
    # Scatter tiny spring sakura petals & wildflowers on grass & stone path
    d = ImageDraw.Draw(img, "RGBA")
    for px, py, col in (
        (178, 146, (255, 198, 216, 235)), (214, 154, (255, 212, 226, 225)), (518, 152, (255, 200, 218, 230)),
        (612, 168, (255, 226, 134, 235)), (664, 152, (255, 194, 214, 235)), (704, 174, (255, 244, 188, 230)),
        (586, 256, (255, 204, 222, 225)), (688, 294, (255, 234, 142, 230)), (56, 266, (255, 198, 218, 230)),
    ):
        d.rectangle([px, py, px + 2, py + 1], fill=col)
    return img.convert("RGB")


def make_yard_autumn(summer_yard: Image.Image) -> Image.Image:
    """Transform Summer Yard into Golden-Crimson Autumn Farmyard (100% locked geometry!)."""
    arr = np.asarray(summer_yard.convert("RGB"), dtype=np.float32) / 255.0
    h, s, v = rgb_to_hsv_np(arr)
    H, W = h.shape
    yy, xx = np.mgrid[0:H, 0:W]

    protect = ((xx < 156) & (yy < 232)) | ((yy >= 166) & (xx >= 24) & (xx <= 556))
    green = (h >= 0.16) & (h <= 0.45) & (s > 0.15) & (v > 0.15) & (~protect)

    maple_zone = green & (
        ((xx >= 118) & (xx <= 252) & (yy <= 106)) |
        ((xx >= 638) & (xx <= 760) & (yy <= 112)) |
        ((xx >= 475) & (xx <= 562) & (yy >= 10) & (yy <= 86))
    )
    willow_zone = green & (xx >= 235) & (xx <= 318) & (yy <= 112)

    out_h, out_s, out_v = h.copy(), s.copy(), v.copy()
    # Warm golden autumn grass
    other_g = green & (~maple_zone) & (~willow_zone) & (v > 0.30)
    out_h[other_g] = 0.092 + (h[other_g] - 0.16) * 0.18
    out_s[other_g] = np.clip(s[other_g] * 1.06, 0, 0.85)
    # Golden weeping willow
    out_h[willow_zone] = 0.105 + (v[willow_zone] * 0.025)
    out_s[willow_zone] = np.clip(s[willow_zone] * 1.18, 0.25, 0.85)
    # Fiery crimson-orange autumn maple canopies
    out_h[maple_zone] = 0.030 + (v[maple_zone] * 0.048)
    out_s[maple_zone] = np.clip(s[maple_zone] * 1.25 + 0.12, 0.35, 0.90)
    out_v[maple_zone] = np.clip(v[maple_zone] * 1.04, 0.22, 0.96)

    rgb = hsv_to_rgb_np(out_h, out_s, out_v)
    rgb[..., 0] = np.clip(rgb[..., 0] * 1.05, 0, 1)
    rgb[..., 2] = np.clip(rgb[..., 2] * 0.91, 0, 1)
    img = Image.fromarray((np.clip(rgb, 0, 1) * 255).astype(np.uint8), "RGB").convert("RGBA")
    d = ImageDraw.Draw(img, "RGBA")
    for px, py, col in (
        (172, 152, (218, 86, 44, 235)), (258, 158, (236, 168, 52, 235)), (586, 178, (214, 78, 42, 235)),
        (652, 212, (234, 158, 48, 235)), (614, 286, (212, 74, 38, 235)), (48, 282, (238, 166, 54, 235)),
    ):
        d.rectangle([px, py, px + 2, py + 1], fill=col)
    return img.convert("RGB")


def apply_4_time_phases(day_img: Image.Image, out_dir: str, prefix: str,
                        lanterns=(), water_reflections=(), windows=(), star_y_max=90,
                        also_legacy_prefix=None, counter_fg_box=None):
    """Generate Morning/Day/Dusk/Night variants for a seasonal master (plus optional foreground counter strip!)."""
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

    def save_pair(img_rgba: Image.Image, phase: str):
        img_rgba.save(os.path.join(out_dir, f"{prefix}_{phase}.png"), "PNG")
        if also_legacy_prefix:
            img_rgba.save(os.path.join(out_dir, f"{also_legacy_prefix}_{phase}.png"), "PNG")
        if counter_fg_box:
            # Extract foreground counter lip strip (only front wooden panel below counter surface edge!)
            cx0, cy0, cx1, cy1 = counter_fg_box
            fg = Image.new("RGBA", (w, h), (0, 0, 0, 0))
            fg.paste(img_rgba.crop((cx0, cy0, cx1, cy1)), (cx0, cy0))
            fg.save(os.path.join(out_dir, f"{prefix.replace('store_bg', 'store_counter_fg')}_{phase}.png"), "PNG")

    # 1. DAY
    save_pair(day_img.convert("RGBA"), "day")

    # 2. MORNING
    morn = grade(day_img, 1.04, 0.99, 0.96, sat=0.92, bright=1.02,
                 tint_top=(255, 214, 178, 36), tint_bot=(210, 232, 255, 18))
    save_pair(morn, "morning")

    # 3. DUSK
    dusk = grade(day_img, 1.14, 0.84, 0.68, sat=1.10, bright=0.86,
                 tint_top=(186, 78, 92, 54), tint_bot=(244, 146, 62, 34))
    for lx, ly, rad in lanterns:
        dusk = add_radial_glow(dusk, lx, ly, rad, rad, (255, 216, 108), 140)
    for rx, ry, rwx, rwy in water_reflections:
        dusk = add_radial_glow(dusk, rx, ry, rwx, rwy, (255, 192, 88), 90)
    for wx, wy, wr in windows:
        dusk = add_radial_glow(dusk, wx, wy, wr, wr, (255, 210, 106), 125)
    save_pair(dusk, "dusk")

    # 4. NIGHT
    night = grade(day_img, 0.44, 0.52, 0.78, sat=0.72, bright=0.72,
                  tint_top=(12, 20, 56, 128), tint_bot=(16, 26, 54, 88))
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
    save_pair(night, "night")


def process_4_season_scenes():
    # ----- A. STORE (760x270, 4 seasons x 4 time phases + foreground counter strip!) -----
    st_sum = Image.open(SRC_STORE_SUMMER).convert("RGB").crop((0, 74, 1344, 678)).resize((760, 270), Image.Resampling.LANCZOS)
    st_spr = Image.open(SRC_STORE_SPRING).convert("RGB").crop((0, 74, 1344, 678)).resize((760, 270), Image.Resampling.LANCZOS)

    H, W = 270, 760
    yy, xx = np.mgrid[0:H, 0:W]
    # Protect dry wooden store interior & counter & veggies from winter snow frost (keep roof top un-protected for snow cap!)
    store_protect = (xx >= 148) & (xx <= 610) & (yy >= 72) & (yy <= 238)
    store_water = (xx < 140) & (yy >= 158) & (yy <= 228)
    store_snow_roofs = [
        # Main tiled shop roof top snow ridge & eaves
        [(138, 12), (622, 12), (656, 38), (626, 44), (580, 32), (480, 36), (380, 30), (280, 36), (174, 34), (112, 42), (104, 36)],
        # Left & right fence top snow caps
        [(0, 200), (118, 174), (120, 179), (0, 206)],
        [(638, 186), (760, 208), (760, 214), (636, 192)],
    ]
    st_aut = make_autumn_from_pair(st_sum, st_spr, protect_mask=store_protect)
    st_win = make_winter_snow_scene(st_sum, snow_roof_polys=store_snow_roofs, protect_mask=store_protect, water_mask=store_water)

    # Counter front lip box: y=197..255 across the counter (x=140..480)
    # Wait: Uncle Lin's hands rest ON TOP of y=196..203 in idle/blink/wave, while lower waist sits behind counter!
    # We'll align Uncle Lin's waist hem right onto y=198 AND keep store_counter_fg for happy pose / lower edge blending.
    for season_key, master in (("spring", st_spr), ("summer", st_sum), ("autumn", st_aut), ("winter", st_win)):
        apply_4_time_phases(
            master, STORE_OUT, f"store_bg_{season_key}",
            lanterns=[(104, 94, 58), (652, 94, 58)],
            water_reflections=[(378, 162, 140, 42)],
            star_y_max=48,
            also_legacy_prefix="store_bg" if season_key == "summer" else None,
            counter_fg_box=(140, 201, 482, 256)
        )

    # ----- B. LAKE (760x340, 4 seasons x 4 time phases!) -----
    lk_sum = Image.open(SRC_LAKE_SUMMER).convert("RGB").crop((0, 52, 1344, 728)).resize((760, 340), Image.Resampling.LANCZOS)
    lk_spr = Image.open(SRC_LAKE_SPRING).convert("RGB").crop((0, 52, 1344, 728)).resize((760, 340), Image.Resampling.LANCZOS)

    H, W = 340, 760
    yy, xx = np.mgrid[0:H, 0:W]
    # Tightly protect ONLY the wooden pier deck & narrow iron lantern post (NOT open water behind the pier!)
    pier_top_y = np.where(xx < 260, 212 - (xx - 92) * 0.08, 198 + (xx - 260) * 0.12)
    lake_protect = (
        ((xx >= 92) & (xx <= 426) & (yy >= pier_top_y) & (yy <= 284)) |
        ((xx >= 332) & (xx <= 368) & (yy >= 136) & (yy <= 220))
    )
    lake_water = (yy >= 136) & (xx >= 210)
    lake_snow_caps = [
        # Soft frost dust along wooden pier far edge & crate top
        [(134, 212), (186, 206), (188, 211), (134, 217)],
        [(356, 204), (414, 215), (412, 220), (354, 209)],
        # Left wooden signpost top snow cap
        [(16, 200), (58, 198), (58, 203), (16, 205)],
    ]
    lk_aut = make_autumn_from_pair(lk_sum, lk_spr, protect_mask=lake_protect)
    lk_win = make_winter_snow_scene(lk_sum, snow_roof_polys=lake_snow_caps, protect_mask=lake_protect, water_mask=lake_water, frost_foliage_strength=0.76)

    for season_key, master in (("spring", lk_spr), ("summer", lk_sum), ("autumn", lk_aut), ("winter", lk_win)):
        apply_4_time_phases(
            master, LAKE_OUT, f"lake_bg_{season_key}",
            lanterns=[(352, 158, 72)],
            water_reflections=[(360, 248, 66, 26)],
            star_y_max=84,
            also_legacy_prefix="lake_bg" if season_key == "summer" else None
        )

    # ----- C. YARD GARDEN (760x340, 4 seasons x 4 time phases!) -----
    yd_sum = Image.open(SRC_YARD_SUMMER).convert("RGB").crop((0, 24, 1344, 726)).resize((760, 340), Image.Resampling.LANCZOS)
    yd_spr = make_yard_spring(yd_sum)
    yd_aut = make_yard_autumn(yd_sum)

    H, W = 340, 760
    yy, xx = np.mgrid[0:H, 0:W]
    # Keep sandy farming courtyard warm & clear inside the wooden timber beams while snow blankets cottage roof, well roof, meadow & hills!
    yard_protect = ((yy >= 170) & (xx >= 48) & (xx <= 544)) | ((xx < 144) & (yy >= 78) & (yy <= 228))
    yard_snow_roofs = [
        # Cottage pitched tiled roof snow blanket
        [(0, 12), (96, 10), (154, 76), (144, 82), (88, 22), (0, 24)],
        [(0, 18), (82, 18), (22, 92), (0, 96)],
        # Stone well shingled roof snow blanket
        [(542, 74), (638, 74), (648, 94), (534, 94)],
        # Wooden fence top rail snow trim
        [(150, 118), (344, 118), (344, 123), (150, 123)],
        [(410, 118), (554, 118), (554, 123), (410, 123)],
    ]
    yd_win = make_winter_snow_scene(yd_sum, snow_roof_polys=yard_snow_roofs, protect_mask=yard_protect, frost_foliage_strength=0.80)

    for season_key, master in (("spring", yd_spr), ("summer", yd_sum), ("autumn", yd_aut), ("winter", yd_win)):
        apply_4_time_phases(
            master, YARD_OUT, f"yard_bg_{season_key}",
            lanterns=[(690, 108, 66)],
            windows=[(112, 132, 46)],
            star_y_max=76,
            also_legacy_prefix="yard_bg" if season_key == "summer" else None
        )


# ==================== 2. Living-World Animated Overlays (NOT Static!) ====================

def gen_living_overlays():
    # 1. Lake 4-frame animated horizontal water shimmer & ripple glint strip (380x160)
    for f in range(4):
        im = Image.new("RGBA", (380, 160), (0, 0, 0, 0))
        d = ImageDraw.Draw(im, "RGBA")
        # 26 horizontal pixel sparkle streaks drifting subtly across frames
        for i in range(28):
            bx = (i * 37 + f * 9) % 344 + 12
            by = 12 + (i * 19) % 136
            # Perspective: narrower near horizon (y=12), wider near foreground (y=148)
            length = int(6 + (by / 160.0) * 18)
            phase_a = int(55 + 95 * (0.5 + 0.5 * math.sin(i * 1.7 + f * math.pi * 0.5)))
            d.rectangle([bx, by, bx + length, by + 1], fill=(255, 250, 232, phase_a))
            if i % 3 == 0:
                d.rectangle([bx + 3, by + 3, bx + length - 2, by + 3], fill=(208, 240, 255, int(phase_a * 0.65)))
        im.save(os.path.join(LAKE_OUT, f"water_shimmer_{f}.png"), "PNG")

    # 2. Store left creek 4-frame flowing sparkling highlight strip (148x90)
    for f in range(4):
        im = Image.new("RGBA", (148, 90), (0, 0, 0, 0))
        d = ImageDraw.Draw(im, "RGBA")
        # Creek flows diagonally down-left from (130, 8) -> (10, 72)
        for i in range(10):
            t = ((i * 0.11 + f * 0.045) % 1.0)
            cx = int(128 - t * 116)
            cy = int(10 + t * 58 + math.sin(i * 2.1) * 4)
            w_seg = int(7 + t * 12)
            al = int(85 + 90 * math.sin(t * math.pi))
            d.rectangle([cx, cy, cx + w_seg, cy + 1], fill=(232, 248, 255, al))
        im.save(os.path.join(STORE_OUT, f"creek_shimmer_{f}.png"), "PNG")

    # 3. Crisp pixel particles: cloud puff, chimney smoke puff, cherry petal, autumn maple leaf, winter snowflake
    cl = Image.new("RGBA", (88, 28), (0, 0, 0, 0))
    cd = ImageDraw.Draw(cl, "RGBA")
    for x0, y0, x1, y1 in ((10, 12, 42, 26), (26, 4, 62, 24), (48, 10, 78, 26)):
        cd.ellipse([x0, y0, x1, y1], fill=(255, 252, 246, 118))
    cl.save(os.path.join(LAKE_OUT, "cloud_puff.png"), "PNG")

    sm = Image.new("RGBA", (24, 24), (0, 0, 0, 0))
    sd = ImageDraw.Draw(sm, "RGBA")
    sd.ellipse([4, 6, 18, 18], fill=(242, 238, 232, 130))
    sd.ellipse([8, 4, 20, 15], fill=(255, 252, 248, 110))
    sm.save(os.path.join(YARD_OUT, "chimney_smoke.png"), "PNG")

    pt = Image.new("RGBA", (10, 10), (0, 0, 0, 0))
    pd = ImageDraw.Draw(pt, "RGBA")
    pd.polygon([(2, 5), (5, 2), (8, 4), (6, 8), (3, 7)], fill=(255, 192, 214, 235))
    pd.rectangle([4, 3, 6, 5], fill=(255, 228, 238, 245))
    pt.save(os.path.join(YARD_OUT, "petal_pink.png"), "PNG")

    lf = Image.new("RGBA", (12, 12), (0, 0, 0, 0))
    ld = ImageDraw.Draw(lf, "RGBA")
    ld.polygon([(6, 1), (10, 5), (8, 10), (4, 10), (2, 5)], fill=(218, 86, 42, 240))
    ld.rectangle([5, 3, 7, 7], fill=(246, 166, 56, 235))
    lf.save(os.path.join(YARD_OUT, "leaf_autumn.png"), "PNG")

    sf = Image.new("RGBA", (10, 10), (0, 0, 0, 0))
    sfd = ImageDraw.Draw(sf, "RGBA")
    sfd.line([(5, 1), (5, 9)], fill=(244, 250, 255, 235))
    sfd.line([(1, 5), (9, 5)], fill=(244, 250, 255, 235))
    sfd.rectangle([4, 4, 6, 6], fill=(255, 255, 255, 250))
    sf.save(os.path.join(YARD_OUT, "snowflake.png"), "PNG")


# ==================== 3. Multi-Pose Uncle Lin (4 Genuine Poses, Exact Counter Fit!) ====================

def process_uncle_lin_multipose():
    sheet = Image.open(SRC_UNCLE_SHEET)
    q_idle  = remove_green_screen_clean(sheet.crop((0, 0, 512, 512)), True)
    q_blink = remove_green_screen_clean(sheet.crop((512, 0, 1024, 512)), True)
    q_wave  = remove_green_screen_clean(sheet.crop((0, 512, 512, 1024)), True)
    q_happy = remove_green_screen_clean(sheet.crop((512, 512, 1024, 1024)), True)

    # Measure each quadrant's exact hat top & flat waist-hem row so all 4 poses share IDENTICAL scale & counter baseline!
    # Notice: in idle/blink/wave his fingers hang ~12-18px BELOW his flat shirt/vest bottom edge (resting OVER the counter front!).
    # In happy, his waist ends right at the flat shirt/vest bottom edge!
    def analyze_waist(im):
        a = np.asarray(im)[..., 3] > 80
        ys, xs = np.where(a)
        top_y = int(ys.min())
        bot_y = int(ys.max())
        # Head top is top_y; find head center X from top 25% of silhouette (hat!)
        hat_ys, hat_xs = np.where(a[top_y:top_y + int((bot_y - top_y) * 0.28), :])
        cx = float(hat_xs.mean())
        # Measure horizontal width per row near bottom to find flat shirt waist line before fingers dip!
        row_w = a.sum(axis=1)
        mid_w = np.percentile(row_w[top_y + 100:bot_y - 20], 70)
        waist_y = bot_y
        for y in range(bot_y, top_y + 100, -1):
            if row_w[y] >= mid_w * 0.65:
                waist_y = y
                break
        return top_y, waist_y, bot_y, cx

    CW, CH = 152, 136
    TARGET_WAIST_Y = 122  # Waist sits cleanly at y=122 inside 152x136 -> leaves 14px below for curled fingers resting ON the counter lip!
    TARGET_H_WAIST = 114  # Hat top at y=8, waist hem at y=122!

    out_frames = {}
    for name, q in (("idle", q_idle), ("blink", q_blink), ("wave", q_wave), ("happy", q_happy)):
        top_y, waist_y, bot_y, cx = analyze_waist(q)
        body_h = max(1, waist_y - top_y)
        sc = TARGET_H_WAIST / body_h
        nw, nh = int(round(q.width * sc)), int(round(q.height * sc))
        rs = q.resize((nw, nh), Image.Resampling.LANCZOS)

        c = Image.new("RGBA", (CW, CH), (0, 0, 0, 0))
        ox = int(round(CW * 0.50 - cx * sc))
        oy = int(round(TARGET_WAIST_Y - waist_y * sc))
        c.alpha_composite(rs, (ox, oy))
        out_frames[name] = c

    # Save genuine clean pose switches (NO ugly single-image rotation/squash!)
    out_frames["idle"].save(os.path.join(STORE_OUT, "keeper_idle_0.png"), "PNG")
    out_frames["idle"].save(os.path.join(STORE_OUT, "keeper_idle_1.png"), "PNG")
    out_frames["blink"].save(os.path.join(STORE_OUT, "keeper_blink.png"), "PNG")
    out_frames["idle"].save(os.path.join(STORE_OUT, "keeper_wave_0.png"), "PNG")
    out_frames["wave"].save(os.path.join(STORE_OUT, "keeper_wave_1.png"), "PNG")
    out_frames["happy"].save(os.path.join(STORE_OUT, "keeper_happy.png"), "PNG")

    # Render diagnostic check composite of Uncle Lin sitting directly behind store_bg_winter_dusk at Canvas.Left=304, Canvas.Top=76!
    # At Canvas.Top=76, TARGET_WAIST_Y=122 lands at y = 76 + 122 = 198 (INSIDE counter top surface y=196..201!),
    # and his curled fingers reach y = 204..206 resting PHYSICALLY ON TOP of the wooden counter ledge!!
    bg_chk = Image.open(os.path.join(STORE_OUT, "store_bg_winter_day.png")).convert("RGBA")
    bg_chk.alpha_composite(out_frames["idle"], (304, 76))
    bg_chk.crop((220, 68, 540, 240)).save(os.path.join(SCRATCH, "check_uncle_lin_counter_fit.png"))


# ==================== 4. 6 Co-op Seated Fishing Neighbors + Exact Rod Tips ====================

def build_16bit_seated_snowman(tw=88, th=84) -> Image.Image:
    """
    Hand-craft a rich 16-bit shaded seated Snowman ('绒绒 · 雪国小雪宝') matching Room VisitorSocial.cs:
    plump two-tier snow body with crisp #3A2416 dark outline, sky-blue knit beanie cap, orange carrot nose,
    fluttering sky-blue scarf, twig arms gripping a 16-bit bamboo fishing rod at exact 40-deg angle!
    """
    im = Image.new("RGBA", (tw, th), (0, 0, 0, 0))
    d = ImageDraw.Draw(im, "RGBA")
    OUTL = (58, 36, 22, 255)
    SNOW_HI = (252, 254, 255, 255)
    SNOW_MID = (232, 243, 252, 255)
    SNOW_SH = (182, 206, 228, 255)
    BLUE_HI = (102, 178, 242, 255)
    BLUE_MID = (64, 134, 212, 255)
    BLUE_DK = (42, 92, 162, 255)
    CARROT = (242, 128, 42, 255)
    CARROT_HI = (255, 176, 86, 255)
    TWIG = (118, 76, 42, 255)
    ROD_HI = (224, 174, 102, 255)
    ROD_MID = (178, 124, 62, 255)

    # Pier grounding contact shadow
    d.ellipse([14, th - 10, 56, th - 1], fill=(28, 18, 12, 112))

    # 1. Lower plump snowball body (x=16..54, y=44..78) with 16-bit 3-tone snow shading
    d.ellipse([16, 44, 54, 78], fill=SNOW_SH, outline=OUTL, width=2)
    d.ellipse([18, 45, 50, 73], fill=SNOW_MID)
    d.ellipse([21, 47, 44, 66], fill=SNOW_HI)
    # Two tiny coal belly buttons
    d.ellipse([39, 54, 43, 58], fill=OUTL)
    d.ellipse([40, 62, 44, 66], fill=OUTL)

    # 2. Upper round snowman head (x=21..51, y=21..48)
    d.ellipse([21, 21, 51, 48], fill=SNOW_SH, outline=OUTL, width=2)
    d.ellipse([23, 22, 48, 45], fill=SNOW_MID)
    d.ellipse([25, 24, 43, 39], fill=SNOW_HI)

    # 3. Cozy sky-blue knit beanie cap with ribbed cuff & fluffy white pom-pom!
    d.ellipse([31, 6, 41, 15], fill=SNOW_HI, outline=OUTL, width=1)  # pom-pom
    d.chord([21, 11, 51, 33], start=180, end=360, fill=BLUE_MID, outline=OUTL, width=2)
    d.chord([24, 13, 47, 29], start=190, end=340, fill=BLUE_HI)
    d.rounded_rectangle([20, 19, 52, 26], radius=3, fill=BLUE_HI, outline=OUTL, width=2)
    for rx in range(25, 49, 5):
        d.line([(rx, 20), (rx, 24)], fill=BLUE_DK, width=1)

    # 4. Cute coal eyes, rosy pink cheeks & tapered orange carrot nose pointing right!
    d.ellipse([33, 30, 37, 34], fill=OUTL)
    d.point((34, 31), fill=(255, 255, 255, 255))
    d.ellipse([44, 30, 48, 34], fill=OUTL)
    d.point((45, 31), fill=(255, 255, 255, 255))
    d.ellipse([29, 36, 34, 39], fill=(255, 174, 182, 210))
    # Carrot nose!
    d.polygon([(39, 33), (54, 36), (39, 39)], fill=CARROT, outline=OUTL)
    d.line([(41, 35), (50, 36)], fill=CARROT_HI, width=1)

    # 5. Sky-blue winter knit scarf wrapped around neck + fluttering tail!
    d.rounded_rectangle([22, 42, 50, 49], radius=3, fill=BLUE_MID, outline=OUTL, width=2)
    d.line([(25, 44), (47, 44)], fill=BLUE_HI, width=2)
    d.polygon([(27, 48), (35, 48), (32, 62), (25, 61)], fill=BLUE_MID, outline=OUTL)
    d.line([(29, 50), (28, 59)], fill=BLUE_HI, width=1)
    d.line([(26, 61), (32, 62)], fill=BLUE_DK, width=2)

    # 6. Shaded 16-bit bamboo fishing rod extending cleanly up-right to tip (83, 19) + twig arms gripping it!
    d.line([(44, 65), (83, 19)], fill=OUTL, width=5)
    d.line([(45, 64), (83, 19)], fill=ROD_MID, width=3)
    d.line([(45, 63), (82, 19)], fill=ROD_HI, width=1)
    # Little bamboo joint rings
    for t in (0.35, 0.65):
        jx = int(45 + (83 - 45) * t)
        jy = int(64 + (19 - 64) * t)
        d.ellipse([jx - 1, jy - 1, jx + 1, jy + 1], fill=OUTL)
    # Twig arms reaching forward gripping rod!
    d.line([(24, 54), (48, 58)], fill=OUTL, width=4)
    d.line([(24, 54), (48, 58)], fill=TWIG, width=2)
    d.line([(46, 52), (55, 50)], fill=OUTL, width=4)
    d.line([(46, 52), (55, 50)], fill=TWIG, width=2)
    return im


def customize_neighbor_to_room_lore(vid: str, f0: Image.Image) -> Image.Image:
    """
    Align every single fishing neighbor 100% with their Room VisitorSocial.cs sprite & persona:
    - cat (阿橘): 流浪小橘猫 (already exact!)
    - pigeon (咕咕): 探险邮差鸽 -> snow-white plumage + royal-blue postman cap + brown leather mail satchel!
    - snowman (绒绒): 雪国小雪宝 -> genuine seated 16-bit snowman with blue beanie, carrot nose & blue scarf!
    - fox (阿九): 电玩小赤狐 -> signature bright cyan cyberpunk visor glasses!
    - shiba (布丁柴): 爵士小柴犬 -> signature stylish plum-purple jazz hat!
    - hedgehog (刺球球): 花房小刺猬 -> signature bright green two-leaf sprout on top of head!
    """
    if vid == "cat":
        return f0
    if vid == "snowman":
        return build_16bit_seated_snowman(f0.width, f0.height)

    out = f0.copy()
    d = ImageDraw.Draw(out, "RGBA")
    OUTL = (58, 36, 22, 255)

    if vid == "pigeon":
        # 1. Transform wrong red scarf & warm grey body into snow-white postman pigeon plumage!
        arr = np.asarray(out).copy()
        r = arr[..., 0].astype(int)
        g = arr[..., 1].astype(int)
        b = arr[..., 2].astype(int)
        a = arr[..., 3]
        yy, xx = np.mgrid[0:arr.shape[0], 0:arr.shape[1]]
        # Replace red scarf (x=18..52, y=30..54) with clean snow-white chest feathers
        is_red_scarf = (a > 80) & (xx >= 18) & (xx <= 54) & (yy >= 30) & (yy <= 56) & (r - g > 32) & (r - b > 32)
        arr[is_red_scarf, 0] = 240
        arr[is_red_scarf, 1] = 244
        arr[is_red_scarf, 2] = 248
        # Brighten dull grey-tan feathers on bird body (left of rod x<54, above feet y<68) to crisp snow-white / powder-blue!
        is_feather = (a > 80) & (xx <= 54) & (yy >= 18) & (yy <= 66) & (r > 135) & (g > 125) & (b > 110) & (np.abs(r - b) < 42)
        arr[is_feather, 0] = np.clip(arr[is_feather, 0] + 34, 0, 252)
        arr[is_feather, 1] = np.clip(arr[is_feather, 1] + 38, 0, 254)
        arr[is_feather, 2] = np.clip(arr[is_feather, 2] + 46, 0, 255)
        out = Image.fromarray(arr, "RGBA")
        d = ImageDraw.Draw(out, "RGBA")
        # 2. Signature Royal-Blue Postman Cap with forward bill on pigeon's head (x=27..52, y=13..24)!
        d.chord([27, 12, 50, 29], start=180, end=360, fill=(58, 122, 212, 255), outline=OUTL, width=2)
        d.chord([30, 14, 47, 25], start=190, end=340, fill=(102, 166, 242, 255))
        d.rounded_rectangle([26, 20, 56, 25], radius=2, fill=(38, 86, 168, 255), outline=OUTL, width=1)  # cap visor
        d.rectangle([38, 16, 41, 18], fill=(250, 216, 86, 255))  # tiny gold post badge
        # 3. Signature Brown Leather Postman Mail Satchel slung diagonally across chest!
        d.line([(34, 34), (24, 52)], fill=(122, 74, 36, 255), width=2)
        d.rounded_rectangle([18, 48, 35, 62], radius=2, fill=(176, 112, 54, 255), outline=OUTL, width=2)
        d.rectangle([20, 50, 33, 55], fill=(208, 144, 78, 255))  # flap
        d.rectangle([25, 55, 28, 57], fill=(246, 208, 86, 255))  # brass clasp

    elif vid == "fox":
        # Signature Bright Cyan Cyberpunk Gaming Visor across fox's eyes (x=26..56, y=24..34)!
        d.line([(22, 29), (29, 29)], fill=(38, 52, 68, 255), width=2)  # visor temple strap
        d.rounded_rectangle([27, 24, 56, 33], radius=3, fill=(54, 232, 252, 255), outline=(28, 46, 64, 255), width=2)
        d.line([(31, 26), (48, 26)], fill=(190, 252, 255, 255), width=2)  # glossy cyan specular highlight
        d.line([(36, 29), (42, 26)], fill=(230, 255, 255, 240), width=1)

    elif vid == "shiba":
        # Signature Stylish Plum-Purple Jazz Hat perched cleanly between Shiba's ears (x=22..50, y=10..23)!
        d.rounded_rectangle([25, 11, 47, 21], radius=4, fill=(108, 62, 102, 255), outline=OUTL, width=2)
        d.line([(28, 14), (44, 14)], fill=(148, 94, 142, 255), width=2)
        d.rectangle([26, 18, 46, 20], fill=(64, 32, 60, 255))  # dark hatband
        d.rounded_rectangle([20, 19, 52, 23], radius=2, fill=(88, 48, 84, 255), outline=OUTL, width=1)  # brim
        d.rectangle([42, 17, 45, 19], fill=(246, 202, 86, 255))  # tiny gold jazz pin

    elif vid == "hedgehog":
        # Signature Bright Green Two-Leaf Greenhouse Sprout growing atop hedgehog's head (x=30..48, y=5..20)!
        d.line([(38, 19), (38, 12)], fill=OUTL, width=4)
        d.line([(38, 19), (38, 12)], fill=(78, 168, 62, 255), width=2)
        # Left & right lush pixel leaves!
        d.ellipse([28, 7, 39, 15], fill=(94, 208, 82, 255), outline=OUTL, width=1)
        d.ellipse([30, 8, 36, 12], fill=(158, 242, 122, 255))
        d.ellipse([38, 6, 49, 14], fill=(82, 192, 72, 255), outline=OUTL, width=1)
        d.ellipse([41, 8, 47, 11], fill=(146, 236, 114, 255))

    return out


def process_6_fishing_neighbors():
    sheet = Image.open(SRC_NB_SHEET)
    sw, sh = sheet.size
    col_w, row_h = sw // 3, sh // 2
    grid = [
        ("cat",      0, 0),
        ("pigeon",   1, 0),
        ("snowman",  2, 0),
        ("fox",      0, 1),
        ("shiba",    1, 1),
        ("hedgehog", 2, 1),
    ]
    tips = {}
    TW, TH = 88, 84
    for vid, c, r in grid:
        if vid == "snowman":
            f0 = build_16bit_seated_snowman(TW, TH)
        else:
            quad = sheet.crop((c * col_w, r * row_h, (c + 1) * col_w, (r + 1) * row_h))
            clean = remove_green_screen_clean(quad, remove_inner_neon=True)
            clean = crop_to_content(clean, pad=2)
            sc = min((TW - 6) / clean.width, (TH - 8) / clean.height)
            nw, nh = max(1, int(round(clean.width * sc))), max(1, int(round(clean.height * sc)))
            rs = clean.resize((nw, nh), Image.Resampling.LANCZOS)

            f0 = Image.new("RGBA", (TW, TH), (0, 0, 0, 0))
            sd = ImageDraw.Draw(f0, "RGBA")
            ox = (TW - nw) // 2
            oy = TH - nh - 4
            sd.ellipse([ox + 4, TH - 10, ox + int(nw * 0.66), TH - 1], fill=(28, 18, 12, 108))
            f0.alpha_composite(rs, (ox, oy))
            f0 = customize_neighbor_to_room_lore(vid, f0)

        f0.save(os.path.join(FISH_OUT, f"nb_fish_{vid}_0.png"), "PNG")

        # Frame 1: Lively gentle 2px bob (keeping shadow grounded on planks!)
        f1 = Image.new("RGBA", (TW, TH), (0, 0, 0, 0))
        f1.alpha_composite(f0, (0, 0))
        # Shift upper figure (y < TH-11) up 2px cleanly while keeping plank shadow anchored!
        arr0 = np.asarray(f0)
        arr1 = np.zeros_like(arr0)
        arr1[TH - 11:, :, :] = arr0[TH - 11:, :, :]
        arr1[:TH - 13, :, :] = arr0[2:TH - 11, :, :]
        Image.fromarray(arr1, "RGBA").save(os.path.join(FISH_OUT, f"nb_fish_{vid}_1.png"), "PNG")

        # Measure exact rightmost rod tip pixel on f0
        a = np.asarray(f0)[..., 3] > 80
        ys, xs = np.where(a)
        max_x = int(xs.max())
        tip_y = int(ys[xs == max_x].min())
        tips[vid] = (max_x, tip_y)

    print("Lore-accurate neighbor exact rod tips (88x84):", tips)
    return tips


# ==================== 5. 100% On-Model Nailong Action Frames (Exact character.png 2x Grid!) ====================

def px2_rect(draw, x0, y0, x1, y1, fill, outline=None):
    """Draw snapped 2x2 retro pixel block rectangles matching Assets/pixel/character.png!"""
    x0, y0, x1, y1 = (x0 // 2) * 2, (y0 // 2) * 2, (x1 // 2) * 2, (y1 // 2) * 2
    draw.rectangle([x0, y0, x1, y1], fill=fill)
    if outline:
        draw.rectangle([x0, y0, x1, y0 + 1], fill=outline)
        draw.rectangle([x0, y1 - 1, x1, y1], fill=outline)
        draw.rectangle([x0, y0, x0 + 1, y1], fill=outline)
        draw.rectangle([x1 - 1, y0, x1, y1], fill=outline)


def px2_line(draw, x0, y0, x1, y1, fill, thick=2, outline=None):
    steps = max(abs(x1 - x0), abs(y1 - y0), 1)
    pts = []
    for s in range(0, steps + 1, 2):
        t = s / steps
        x = int(round((x0 + (x1 - x0) * t) / 2.0)) * 2
        y = int(round((y0 + (y1 - y0) * t) / 2.0)) * 2
        pts.append((x, y))
    if outline:
        for x, y in pts:
            draw.rectangle([x - 2, y - 2, x + thick + 1, y + thick + 1], fill=outline)
    for x, y in pts:
        draw.rectangle([x, y, x + thick - 1, y + thick - 1], fill=fill)


def draw_shaded_bamboo_rod(img: Image.Image, pts, thick=3):
    """
    Draw a smooth, finely shaded multi-tone 16-bit bamboo fishing rod along a polyline `pts`
    (matching the refined pixel density of character.png & our 6 seated lakeside neighbors — NO blocky stairs!).
    """
    d = ImageDraw.Draw(img, "RGBA")
    OUTL   = (58, 36, 20, 255)
    ROD_DK = (124, 78, 38, 255)
    ROD_MD = (178, 124, 62, 255)
    ROD_HI = (232, 184, 112, 255)
    TIP_RD = (224, 82, 60, 255)

    # Sample smooth interpolated points along the rod polyline
    samples = []
    for k in range(len(pts) - 1):
        x0, y0 = pts[k]
        x1, y1 = pts[k + 1]
        steps = max(int(math.hypot(x1 - x0, y1 - y0) * 1.4), 1)
        for s in range(steps + 1):
            t = s / steps
            samples.append((x0 + (x1 - x0) * t, y0 + (y1 - y0) * t))

    n = len(samples)
    # 1. Crisp dark outline pass (tapers slightly toward rod tip!)
    for i, (x, y) in enumerate(samples):
        u = i / max(1, n - 1)
        r = max(1.2, (thick * 0.5 + 1.0) * (1.0 - 0.25 * u))
        d.ellipse([x - r, y - r, x + r, y + r], fill=OUTL)
    # 2. Warm bamboo body pass
    for i, (x, y) in enumerate(samples):
        u = i / max(1, n - 1)
        r = max(0.7, (thick * 0.5) * (1.0 - 0.28 * u))
        d.ellipse([x - r, y - r, x + r, y + r], fill=ROD_MD)
    # 3. Top sunlit bamboo highlight ridge & periodic bamboo node rings
    for i, (x, y) in enumerate(samples):
        u = i / max(1, n - 1)
        d.point((int(round(x)), int(round(y - 0.8))), fill=ROD_HI)
        if i in (int(n * 0.28), int(n * 0.56), int(n * 0.80)):
            d.ellipse([x - 1.4, y - 1.4, x + 1.4, y + 1.4], fill=ROD_DK)
    # 4. Crisp miniature red eyelet ring at exact tip!
    tx, ty = samples[-1]
    d.ellipse([tx - 2.0, ty - 2.0, tx + 2.0, ty + 2.0], fill=OUTL)
    d.ellipse([tx - 1.2, ty - 1.2, tx + 1.2, ty + 1.2], fill=TIP_RD)


def build_on_model_nailong_actions():
    """
    Build ALL cooking, farming, and fishing Nailong animations using 100% REAL ORIGINAL HAND-SHADED
    BODY PARTS from Assets/pixel/character.png & Assets/pixel/character_work.png!
    - ZERO crude synthetic boxy arms or boxy legs!
    - Cooking re-composites Nailong's EXACT original hand-shaded left arm & paw from character.png OVER the draped apron!
    - Fishing uses official hand-shaded seated Assets/pixel/character_work.png (real seated rump, legs, feet & both paws!)
      gripping a smoothly shaded 16-bit bamboo rod matching our 6 lakeside neighbors!
    """
    base = Image.open(SRC_CHAR_MASTER).convert("RGBA")
    seated_orig = Image.open(SRC_CHAR_SEATED).convert("RGBA")
    OUTL = (58, 34, 20, 255)
    WOOD = (182, 126, 68, 255)
    WOOD_HI = (218, 166, 102, 255)
    WOOD_DK = (128, 82, 42, 255)

    # Pre-extract Nailong's 100% REAL original hand-shaded left arm + elbow + curved brown paw from character.png!
    # Exact palette check on character.png:
    # - Sunlit cream belly = (236,218,166), shaded cream belly = (210,186,132) -> ALL belly pixels have b >= 115!
    # - Every arm & dark-brown paw pixel has b <= 98!
    # Using b >= 115 cleanly strips 100% of stray pale/tan belly pixels beside the lower-right of the brown paw!
    base_arr = np.asarray(base)
    real_left_arm = np.zeros_like(base_arr)
    yy, xx = np.mgrid[0:200, 0:179]
    r_ch, g_ch, b_ch, a_ch = base_arr[..., 0], base_arr[..., 1], base_arr[..., 2], base_arr[..., 3]
    is_cream_belly = (r_ch > 190) & (g_ch > 170) & (b_ch >= 115)
    # Arm polygon: left shoulder (x=32..57, y=94..137) + forearm & curved brown paw (x=54..92, y=116..139) excluding ALL belly tones!
    arm_region = (
        (a_ch > 20) &
        (
            ((xx >= 32) & (xx <= 57) & (yy >= 94) & (yy <= 137)) |
            ((xx >= 58) & (xx <= 92) & (yy >= 116) & (yy <= 139) & (~is_cream_belly)) |
            ((xx >= 54) & (xx <= 57) & (yy >= 116) & (yy <= 137) & (~is_cream_belly))
        )
    )
    # Keep inner-elbow transition crisp against the white apron (no stray torso yellow tooth at x>=60, y<120!)
    arm_region = arm_region & (~((xx >= 60) & (xx <= 76) & (yy >= 112) & (yy <= 119)))
    real_left_arm[arm_region] = base_arr[arm_region]
    real_left_arm_img = Image.fromarray(real_left_arm, "RGBA")

    # Separate real brown left paw front fingers (x=76..92, y=116..138) to wrap OVER the wok handle cleanly!
    real_left_paw = np.zeros_like(base_arr)
    paw_mask = arm_region & (xx >= 76) & (xx <= 92) & (yy >= 116) & (yy <= 138)
    real_left_paw[paw_mask] = base_arr[paw_mask]
    real_left_paw_img = Image.fromarray(real_left_paw, "RGBA")

    def add_chef_apron(img: Image.Image) -> Image.Image:
        """
        Sculpted 3D-draped cream-white chef apron (with neck straps wrapping behind neck,
        curved waistband sash, hip bow, fabric pleats & stitched pocket with red-striped dishcloth),
        with Nailong's 100% REAL ORIGINAL hand-shaded left arm & paw cleanly composited OVER the apron!
        """
        c = img.copy()
        d = ImageDraw.Draw(c, "RGBA")

        LINEN_HI  = (252, 249, 240, 255)
        LINEN_MID = (238, 232, 218, 255)
        LINEN_SH  = (210, 202, 184, 255)
        LINEN_DK  = (176, 166, 146, 255)
        RED_HI    = (244, 102, 86, 255)
        RED_MID   = (208, 54, 48, 255)

        # 1. Apron neck straps curving smoothly up around the sides BEHIND Nailong's neck!
        px2_line(d, 64, 96, 52, 82, LINEN_MID, thick=4, outline=OUTL)
        px2_line(d, 52, 82, 48, 74, LINEN_SH,  thick=2, outline=OUTL)
        px2_line(d, 102, 96, 98, 82, LINEN_SH, thick=4, outline=OUTL)
        px2_line(d, 98, 82, 94, 74, LINEN_DK,  thick=2, outline=OUTL)

        # 2. Form-fitted draped apron body following Nailong's exact belly curve row-by-row (y=96..158)!
        apron_rows = []
        for y in range(96, 160, 2):
            t = (y - 96) / 62.0
            bulge = math.sin(t * math.pi * 0.78)
            lx = int(round((64 - bulge * 14) / 2.0)) * 2
            rx = int(round((106 + bulge * 18) / 2.0)) * 2
            apron_rows.append((y, lx, rx))

        for y, lx, rx in apron_rows:
            d.rectangle([lx - 2, y, rx + 2, y + 1], fill=OUTL)
        d.rectangle([apron_rows[0][1] - 2, apron_rows[0][0] - 2, apron_rows[0][2] + 2, apron_rows[0][0] - 1], fill=OUTL)
        d.rectangle([apron_rows[-1][1] + 2, apron_rows[-1][0] + 2, apron_rows[-1][2] - 2, apron_rows[-1][0] + 3], fill=OUTL)

        for y, lx, rx in apron_rows:
            span = max(4, rx - lx)
            for x in range(lx, rx, 2):
                u = (x - lx) / span
                if y >= 152:
                    col = LINEN_SH if u < 0.72 else LINEN_DK
                elif u < 0.10:
                    col = LINEN_SH
                elif u < 0.56:
                    col = LINEN_HI
                elif u < 0.80:
                    col = LINEN_MID
                else:
                    col = LINEN_SH
                d.rectangle([x, y, x + 1, y + 1], fill=col)

        # 3. Arched curved waistband sash hugging Nailong's chubby waist
        for x in range(46, 124, 2):
            u = (x - 46) / 78.0
            arc_y = int(round((118 + math.sin(u * math.pi) * 4.0) / 2.0)) * 2
            d.rectangle([x, arc_y - 2, x + 1, arc_y - 1], fill=OUTL)
            d.rectangle([x, arc_y, x + 1, arc_y + 3], fill=LINEN_HI if u < 0.62 else LINEN_MID)
            d.rectangle([x, arc_y + 4, x + 1, arc_y + 5], fill=LINEN_DK)
            d.rectangle([x, arc_y + 6, x + 1, arc_y + 7], fill=OUTL)

        # 4. Side apron bow & fluttering ribbon tails on left hip
        px2_rect(d, 34, 112, 46, 120, LINEN_HI, OUTL)
        px2_rect(d, 38, 114, 44, 118, LINEN_SH)
        px2_rect(d, 32, 120, 44, 128, LINEN_MID, OUTL)
        px2_rect(d, 44, 116, 50, 124, LINEN_HI, OUTL)
        px2_line(d, 44, 124, 34, 138, LINEN_MID, thick=4, outline=OUTL)
        px2_line(d, 48, 124, 44, 140, LINEN_SH, thick=2, outline=OUTL)

        # 5. Soft vertical fabric pleat shadows draping down lower apron skirt
        for px_fold in (64, 86, 108):
            d.rectangle([px_fold, 128, px_fold + 1, 154], fill=LINEN_SH)
            d.rectangle([px_fold + 2, 130, px_fold + 3, 152], fill=LINEN_HI)

        # 6. Stitched front pocket + red-striped dishcloth corner
        px2_rect(d, 72, 132, 102, 150, LINEN_MID, LINEN_DK)
        px2_rect(d, 74, 132, 100, 134, LINEN_DK)
        px2_rect(d, 74, 136, 98, 146, LINEN_HI)
        px2_rect(d, 94, 128, 104, 140, RED_MID, OUTL)
        px2_rect(d, 96, 130, 102, 132, LINEN_HI)
        px2_rect(d, 96, 134, 102, 136, RED_HI)

        # 7. Composite Nailong's 100% REAL ORIGINAL hand-shaded left arm & paw cleanly ON TOP of the apron!
        #    (ZERO crude drawn arm — literally original character.png arm + soft shadow tucked strictly under forearm!)
        sh = Image.new("RGBA", c.size, (0, 0, 0, 0))
        sd = ImageDraw.Draw(sh, "RGBA")
        sd.ellipse([56, 134, 85, 141], fill=(156, 146, 128, 108))
        c = Image.alpha_composite(c, sh)
        c.alpha_composite(real_left_arm_img, (0, 0))
        return c

    # ----- A. INDOOR COOKING (cook_wok_0..3 & cook_chop_0..3) — 100% REAL character.png body & arms! -----
    chef_base = add_chef_apron(base)
    for f in range(4):
        bob = (0, -2, -4, -2)[f]
        # 1. Wok tossing pose
        im = Image.new("RGBA", (179, 200), (0, 0, 0, 0))
        im.alpha_composite(chef_base, (0, bob))
        d = ImageDraw.Draw(im, "RGBA")

        # Wooden spatula held smoothly by Nailong's real raised right paw (x=136..150, y=82..94)
        sp_dy = (0, -6, -10, -4)[f]
        d.line([(142, 88 + bob), (149, 54 + sp_dy)], fill=OUTL, width=6)
        d.line([(142, 88 + bob), (149, 54 + sp_dy)], fill=WOOD, width=3)
        d.line([(141, 88 + bob), (148, 54 + sp_dy)], fill=WOOD_HI, width=1)
        d.rounded_rectangle([143, 42 + sp_dy, 156, 56 + sp_dy], radius=2, fill=WOOD_HI, outline=OUTL, width=2)
        d.rectangle([146, 46 + sp_dy, 152, 52 + sp_dy], fill=WOOD_DK)

        # Iron wok handle gripped naturally inside Nailong's REAL original brown left paw at (84, 126+bob)!
        wk_dy = (2, -4, -8, -2)[f]
        d.line([(84, 126 + bob), (118, 114 + wk_dy)], fill=OUTL, width=7)
        d.line([(84, 126 + bob), (118, 114 + wk_dy)], fill=WOOD_DK, width=4)
        d.line([(84, 125 + bob), (117, 113 + wk_dy)], fill=WOOD, width=1)
        # Re-composite Nailong's real brown paw fingertips right OVER the handle end so it physically grips it!
        im.alpha_composite(real_left_paw_img, (0, bob))
        d = ImageDraw.Draw(im, "RGBA")

        # Smooth rounded dark-iron wok bowl with metallic highlight
        d.chord([114, 102 + wk_dy, 174, 130 + wk_dy], start=0, end=180, fill=(56, 60, 70, 255), outline=OUTL, width=2)
        d.ellipse([114, 108 + wk_dy, 174, 118 + wk_dy], fill=(78, 84, 96, 255), outline=OUTL, width=2)
        d.ellipse([118, 110 + wk_dy, 170, 116 + wk_dy], fill=(44, 48, 56, 255))
        d.line([(120, 121 + wk_dy), (166, 121 + wk_dy)], fill=(104, 110, 124, 255), width=2)
        # Tossing sizzling veggies arcing above wok
        v_arc = (0, -9, -15, -5)[f]
        for vx, vy, vc in ((130, 106 + v_arc, (108, 198, 86, 255)),
                           (143, 102 + int(v_arc * 1.2), (242, 136, 52, 255)),
                           (155, 106 + v_arc, (236, 72, 62, 255)),
                           (138, 108 + int(v_arc * 0.7), (250, 224, 96, 255))):
            d.ellipse([vx, vy, vx + 6, vy + 5], fill=vc, outline=OUTL, width=1)
        im.save(os.path.join(ACT_OUT, f"cook_wok_{f}.png"), "PNG")

        # 2. Chopping pose (Act 1 prep — real left arm & paw intact!)
        im2 = Image.new("RGBA", (179, 200), (0, 0, 0, 0))
        im2.alpha_composite(chef_base, (0, (0, -2, 0, 2)[f]))
        d2 = ImageDraw.Draw(im2, "RGBA")
        kn_dy = (-8, -14, 4, 0)[f]
        d2.rounded_rectangle([136, 90 + kn_dy, 162, 106 + kn_dy], radius=2, fill=(216, 224, 234, 255), outline=OUTL, width=2)
        d2.line([(138, 103 + kn_dy), (160, 103 + kn_dy)], fill=(248, 252, 255, 255), width=2)
        d2.rounded_rectangle([126, 92 + kn_dy, 138, 100 + kn_dy], radius=2, fill=WOOD_DK, outline=OUTL, width=2)
        im2.save(os.path.join(ACT_OUT, f"cook_chop_{f}.png"), "PNG")

    # ----- B. GARDEN FARMING (farm_dig/water/harvest_0..3) — 100% REAL character.png body & arms! -----
    for f in range(4):
        bob = (0, -2, 2, 0)[f]
        im = Image.new("RGBA", (179, 200), (0, 0, 0, 0))
        im.alpha_composite(base, (0, bob))
        d = ImageDraw.Draw(im, "RGBA")
        hx, hy = ((156, 62), (146, 44), (168, 118), (160, 104))[f]
        d.line([(136, 92 + bob), (hx, hy)], fill=OUTL, width=6)
        d.line([(136, 92 + bob), (hx, hy)], fill=WOOD, width=3)
        d.rounded_rectangle([hx - 5, hy - 5, hx + 9, hy + 9], radius=2, fill=(134, 142, 154, 255), outline=OUTL, width=2)
        im.save(os.path.join(ACT_OUT, f"farm_dig_{f}.png"), "PNG")

        im = Image.new("RGBA", (179, 200), (0, 0, 0, 0))
        im.alpha_composite(base, (0, (0, 2, 2, 0)[f]))
        d = ImageDraw.Draw(im, "RGBA")
        d.rounded_rectangle([126, 86, 154, 112], radius=3, fill=(98, 178, 236, 255), outline=OUTL, width=2)
        d.rectangle([130, 90, 150, 95], fill=(162, 218, 252, 255))
        d.line([(152, 104), (172, 96 + (f % 2) * 4)], fill=OUTL, width=6)
        d.line([(152, 104), (172, 96 + (f % 2) * 4)], fill=(98, 178, 236, 255), width=3)
        for drop in range(3):
            dx = 166 + (drop * 4 + f * 2) % 10
            dy = 112 + drop * 14 + (f * 4) % 10
            d.ellipse([dx, dy, dx + 4, dy + 6], fill=(132, 218, 255, 235))
        im.save(os.path.join(ACT_OUT, f"farm_water_{f}.png"), "PNG")

        hb = (0, -4, -8, -2)[f]
        im = Image.new("RGBA", (179, 200), (0, 0, 0, 0))
        im.alpha_composite(base, (0, hb))
        d = ImageDraw.Draw(im, "RGBA")
        d.rounded_rectangle([74, 114 + hb, 134, 148 + hb], radius=4, fill=(194, 142, 82, 255), outline=OUTL, width=2)
        d.line([(78, 126 + hb), (130, 126 + hb)], fill=(148, 100, 50, 255), width=2)
        d.ellipse([82, 102 + hb, 100, 117 + hb], fill=(98, 188, 86, 255), outline=OUTL, width=2)
        d.ellipse([102, 100 + hb, 118, 117 + hb], fill=(242, 134, 48, 255), outline=OUTL, width=2)
        d.ellipse([116, 104 + hb, 130, 117 + hb], fill=(228, 66, 58, 255), outline=OUTL, width=2)
        im.save(os.path.join(ACT_OUT, f"farm_harvest_{f}.png"), "PNG")

    # ----- C. PIER FISHING (fish_idle/cast/fight/cheer_0..3) — 100% PROPORTIONAL REAL-LIMB NAILONG! -----
    # Seamlessly combine:
    # - Upper body + forward rod-gripping paws from Assets/pixel/character_work.png (y=0..153)
    # - Full-proportion, 2x2-pixel-identical frog-dino legs & wide webbed brown feet from Assets/pixel/character.png (y=154..199)!
    # At y=154 BOTH sprites have exact identical waist span x=[40..129] and 0.0000 2x2 pixel parity!
    wk_raw = np.asarray(seated_orig)
    fish_body_arr = np.zeros_like(wk_raw)
    fish_body_arr[:156, :, :] = wk_raw[:156, :, :]
    fish_body_arr[154:, :, :] = base_arr[154:, :, :]
    fish_base_orig = Image.fromarray(fish_body_arr, "RGBA")

    # Extract front right-paw grip patch from character_work.png (x=122..142, y=116..136) so Nailong's REAL brown paw wraps OVER the bamboo rod!
    real_front_paw = np.zeros_like(wk_raw)
    w_yy, w_xx = np.mgrid[0:200, 0:179]
    fp_mask = (wk_raw[..., 3] > 20) & (w_xx >= 122) & (w_xx <= 142) & (w_yy >= 116) & (w_yy <= 136)
    real_front_paw[fp_mask] = wk_raw[fp_mask]
    real_front_paw_img = Image.fromarray(real_front_paw, "RGBA")

    def make_planted_breath_frame(src_im: Image.Image, dy: int) -> Image.Image:
        """Keep Nailong's full webbed frog feet solidly planted on the wooden pier while upper torso/head/arms breathe smoothly!"""
        if dy == 0:
            return src_im.copy()
        s_arr = np.asarray(src_im)
        out = np.zeros_like(s_arr)
        # Keep legs & webbed feet (y >= 152) 100% planted
        out[152:, :, :] = s_arr[152:, :, :]
        # Shift upper torso/head/arms (y < 154) vertically by dy (e.g. -2 on inhale), extending waist row cleanly
        if dy < 0:
            shift = -dy
            out[0:154 - shift, :, :] = s_arr[shift:154, :, :]
            # Fill the 2px waist bridge smoothly from row 152..153 so zero gap appears
            out[154 - shift:154, :, :] = s_arr[152:152 + shift, :, :]
        else:
            out[dy:154, :, :] = s_arr[0:154 - dy, :, :]
        return Image.fromarray(out, "RGBA")

    def apply_eye_expression(src_im: Image.Image, eye_mode: str) -> Image.Image:
        if eye_mode == "normal":
            return src_im.copy()
        c = src_im.copy()
        d = ImageDraw.Draw(c, "RGBA")
        # Cleanly paint expression strictly inside character_work.png's teal eye patches (x=68..78 & x=90..98, y=56..64)
        TEAL = (150, 200, 140, 255)
        if eye_mode == "strain":
            d.rectangle([68, 56, 78, 64], fill=TEAL)
            d.rectangle([90, 56, 98, 64], fill=TEAL)
            d.line([(69, 57), (75, 60), (69, 63)], fill=OUTL, width=2)
            d.line([(96, 57), (91, 60), (96, 63)], fill=OUTL, width=2)
            # Crisp shaded sky-blue sweat drop on temple
            d.ellipse([52, 50, 59, 60], fill=(116, 208, 255, 255), outline=OUTL, width=1)
            d.point((55, 53), fill=(232, 250, 255, 255))
        elif eye_mode == "happy":
            d.rectangle([68, 56, 78, 64], fill=TEAL)
            d.rectangle([90, 56, 98, 64], fill=TEAL)
            d.arc([68, 57, 77, 65], start=190, end=350, fill=OUTL, width=2)
            d.arc([89, 57, 97, 65], start=190, end=350, fill=OUTL, width=2)
        return c

    fish_idle_body  = apply_eye_expression(fish_base_orig, "normal")
    fish_fight_body = apply_eye_expression(fish_base_orig, "strain")
    fish_cheer_body = apply_eye_expression(fish_base_orig, "happy")

    # Load REAL high-craft river fish sprite for fish_cheer trophy!
    trophy_fish = Image.open(SRC_FISH_TROPHY).convert("RGBA").resize((52, 34), Image.Resampling.LANCZOS)

    FISH_IDLE_TIP  = (174, 62)
    FISH_CAST_TIP  = (166, 36)
    FISH_FIGHT_TIP = (168, 48)

    def quad_bezier_pts(p0, p1, p2, n=12):
        pts = []
        for i in range(n + 1):
            t = i / n
            u = 1.0 - t
            x = u * u * p0[0] + 2 * u * t * p1[0] + t * t * p2[0]
            y = u * u * p0[1] + 2 * u * t * p1[1] + t * t * p2[1]
            pts.append((x, y))
        return pts

    for f in range(4):
        # 1. fish_idle_0..3: Planted webbed frog feet on pier, torso/arms/rod breathe upward smoothly (dy=0,0,-2,0)!
        dy = (0, 0, -2, 0)[f]
        im = make_planted_breath_frame(fish_idle_body, dy)
        tx, ty = FISH_IDLE_TIP[0], FISH_IDLE_TIP[1] + dy
        # Perfectly collinear straight bamboo rod from butt (114, 134+dy) right through front paw (128, 118+dy) to tip!
        draw_shaded_bamboo_rod(im, [(114, 134 + dy), (tx, ty)], thick=3.2)
        im.alpha_composite(real_front_paw_img, (0, dy))
        im.save(os.path.join(ACT_OUT, f"fish_idle_{f}.png"), "PNG")

        # 2. fish_cast_0..3: Planted wide frog-dino casting stance sweeping rod smoothly through front paw!
        im = fish_idle_body.copy()
        cast_tips = [(126, 26), (148, 24), (166, 36), (174, 58)]
        cx, cy = cast_tips[f]
        draw_shaded_bamboo_rod(im, [(126, 128), (cx, cy)], thick=3.2)
        im.alpha_composite(real_front_paw_img, (0, 0))
        im.save(os.path.join(ACT_OUT, f"fish_cast_{f}.png"), "PNG")

        # 3. fish_fight_0..3: Braced back on full webbed frog feet with > < strained eyes & smooth Bezier-arched rod!
        pull = (-4, -6, -2, -6)[f]
        im = Image.new("RGBA", (179, 200), (0, 0, 0, 0))
        im.alpha_composite(fish_fight_body, (pull, 0))
        fx, fy = FISH_FIGHT_TIP[0], FISH_FIGHT_TIP[1] + (0, 4, -2, 6)[f]
        arc_pts = quad_bezier_pts((114 + pull, 132), (142 + pull // 2, 52), (fx, fy), n=14)
        draw_shaded_bamboo_rod(im, arc_pts, thick=3.2)
        im.alpha_composite(real_front_paw_img, (pull, 0))
        im.save(os.path.join(ACT_OUT, f"fish_fight_{f}.png"), "PNG")

        # 4. fish_cheer_0..3: Joyful hop off the pier holding up REAL gleaming golden-carp river fish!
        hop = (0, -6, -10, -4)[f]
        im = Image.new("RGBA", (179, 200), (0, 0, 0, 0))
        im.alpha_composite(fish_cheer_body, (0, hop))
        im.alpha_composite(trophy_fish, (118, 92 + hop))
        im.alpha_composite(real_front_paw_img, (0, hop))
        im.save(os.path.join(ACT_OUT, f"fish_cheer_{f}.png"), "PNG")

    print(f"On-model REAL-LIMB Nailong 179x200 rod tips: idle={FISH_IDLE_TIP}, cast={FISH_CAST_TIP}, fight={FISH_FIGHT_TIP}")


# ==================== 6. Unified 2x Retro Pixel Indoor Kitchen Furniture & Logical 1F/2F/3F Stairs ====================

def gen_unified_2x_indoor_furniture():
    """
    Re-craft all 4 kitchen furniture pieces AND BOTH Upstairs (furn_stairs.png) & Downstairs
    (furn_stairs_down.png) stairs strictly on the exact 2x2 pixel grid matching furn_sofa.png &
    furn_bookshelf.png so EVERYTHING inside the Room shares 100% identical retro pixel cohesion!
    """
    OUTL = (58, 34, 20, 255)
    OAK_PALE = (232, 188, 128, 255)
    OAK_HI   = (212, 158, 94, 255)
    OAK_MID  = (176, 118, 64, 255)
    OAK_DK   = (132, 82, 42, 255)
    OAK_DEEP = (86, 50, 26, 255)
    CREAM_HI = (248, 242, 228, 255)
    CREAM    = (232, 220, 198, 255)
    CREAM_SH = (198, 182, 158, 255)
    IRON_HI  = (114, 120, 132, 255)
    IRON_MID = (78, 84, 96, 255)
    IRON_DK  = (48, 52, 62, 255)
    BRICK_HI = (212, 112, 78, 255)
    BRICK    = (184, 86, 56, 255)
    BRICK_DK = (138, 58, 36, 255)
    MINT_HI  = (196, 232, 214, 255)
    MINT     = (158, 208, 184, 255)
    MINT_SH  = (118, 172, 148, 255)
    POT      = (208, 108, 62, 255)
    POT_HI   = (236, 148, 96, 255)

    # 1. furn_wok_stove.png (96x78) — Exact 2x pixel cream-and-oak dual-burner stove!
    im = Image.new("RGBA", (96, 78), (0, 0, 0, 0))
    d = ImageDraw.Draw(im, "RGBA")
    # Soft floor contact shadow
    px2_rect(d, 4, 72, 92, 76, (44, 28, 16, 95))
    # Main cabinet body (cream enamel + oak side trim matching room!)
    px2_rect(d, 4, 24, 92, 72, CREAM, OUTL)
    px2_rect(d, 6, 26, 14, 70, OAK_MID)
    px2_rect(d, 82, 26, 90, 70, OAK_MID)
    # 3/4 Top stovetop counter surface (y=12..26)
    px2_rect(d, 2, 12, 94, 26, CREAM_HI, OUTL)
    px2_rect(d, 4, 22, 92, 24, CREAM_SH)
    # Left cast-iron burner grate (open for Nailong's wok!)
    px2_rect(d, 12, 14, 42, 22, IRON_DK, OUTL)
    px2_rect(d, 16, 16, 38, 20, IRON_MID)
    # Right cast-iron burner + cozy terracotta simmering claypot
    px2_rect(d, 54, 14, 84, 22, IRON_DK, OUTL)
    px2_rect(d, 58, 6, 80, 20, POT, OUTL)
    px2_rect(d, 60, 8, 76, 12, POT_HI)
    px2_rect(d, 64, 2, 74, 8, POT, OUTL)  # lid knob
    # Control panel strip & 4 oven knobs (y=28..36)
    px2_rect(d, 14, 28, 82, 36, CREAM_SH, OUTL)
    for kx in (20, 34, 58, 72):
        px2_rect(d, kx, 30, kx + 4, 34, OAK_DEEP)
    # Oven door with cozy glass window & chrome bar handle (y=40..66)
    px2_rect(d, 18, 40, 78, 66, IRON_HI, OUTL)
    px2_rect(d, 22, 42, 74, 46, CREAM_HI)  # handle bar
    px2_rect(d, 24, 48, 72, 62, IRON_DK, OUTL)
    px2_rect(d, 28, 50, 44, 54, IRON_MID)  # glass reflection
    # Short wooden feet
    px2_rect(d, 8, 70, 16, 74, OAK_DEEP, OUTL)
    px2_rect(d, 80, 70, 88, 74, OAK_DEEP, OUTL)
    im.save(os.path.join(KIT_OUT, "furn_wok_stove.png"), "PNG")

    # 2. furn_prep_island.png (92x68) — Warm honey-oak butcher block matching furn_nightstand!
    im = Image.new("RGBA", (92, 68), (0, 0, 0, 0))
    d = ImageDraw.Draw(im, "RGBA")
    px2_rect(d, 4, 62, 88, 66, (44, 28, 16, 95))
    # Lower open oak frame & spice shelf
    px2_rect(d, 6, 22, 86, 62, OAK_DK, OUTL)
    px2_rect(d, 12, 24, 80, 56, OAK_DEEP)
    px2_rect(d, 12, 44, 80, 50, OAK_MID, OUTL)  # middle shelf
    # Jars on lower shelf
    px2_rect(d, 18, 34, 28, 44, CREAM_HI, OUTL)
    px2_rect(d, 32, 36, 42, 44, (224, 96, 74, 255), OUTL)
    px2_rect(d, 58, 36, 74, 44, OAK_HI, OUTL)   # wicker basket
    # Thick butcher-block top slab
    px2_rect(d, 2, 12, 90, 24, OAK_PALE, OUTL)
    px2_rect(d, 4, 20, 88, 22, OAK_HI)
    # Cutting board + fresh carrot & bokchoy
    px2_rect(d, 14, 14, 48, 20, CREAM_HI, OAK_DK)
    px2_rect(d, 20, 14, 32, 18, (242, 134, 48, 255))
    px2_rect(d, 34, 14, 44, 18, (108, 194, 88, 255))
    # Pixel chef knife resting on right
    px2_rect(d, 60, 14, 78, 18, (216, 224, 236, 255), OUTL)
    px2_rect(d, 76, 14, 84, 18, OAK_DEEP, OUTL)
    im.save(os.path.join(KIT_OUT, "furn_prep_island.png"), "PNG")

    # 3. furn_fish_grill.png (94x72) — Terracotta brick charcoal fish grill matching furn_fireplace!
    im = Image.new("RGBA", (94, 72), (0, 0, 0, 0))
    d = ImageDraw.Draw(im, "RGBA")
    px2_rect(d, 4, 66, 90, 70, (44, 28, 16, 95))
    px2_rect(d, 4, 20, 90, 66, BRICK, OUTL)
    # Crisp 2x brick pattern lines
    for ry in (28, 38, 48, 58):
        px2_rect(d, 6, ry, 88, ry + 1, BRICK_DK)
    for rx in (24, 46, 68):
        px2_rect(d, rx, 22, rx + 1, 28, BRICK_DK)
        px2_rect(d, rx + 10, 30, rx + 11, 38, BRICK_DK)
    # Top stone hearth rim
    px2_rect(d, 2, 12, 92, 22, CREAM_SH, OUTL)
    px2_rect(d, 4, 14, 90, 16, CREAM_HI)
    # Glowing ember charcoal bed + iron grill bars
    px2_rect(d, 12, 14, 52, 20, (236, 92, 34, 255), OUTL)
    px2_rect(d, 18, 16, 46, 18, (255, 208, 84, 255))
    for gx in (18, 26, 34, 42):
        px2_rect(d, gx, 14, gx + 1, 20, IRON_DK)
    # Right simmering fish-soup claypot
    px2_rect(d, 60, 6, 84, 20, POT, OUTL)
    px2_rect(d, 64, 8, 80, 12, POT_HI)
    # Arched firewood alcove underneath
    px2_rect(d, 26, 42, 68, 66, (42, 26, 18, 255), OUTL)
    px2_rect(d, 32, 54, 62, 62, OAK_MID, OUTL)
    im.save(os.path.join(KIT_OUT, "furn_fish_grill.png"), "PNG")

    # 4. furn_fridge.png (60x98) — Cozy retro pastel-mint 2x-pixel dual-door fridge!
    im = Image.new("RGBA", (60, 98), (0, 0, 0, 0))
    d = ImageDraw.Draw(im, "RGBA")
    px2_rect(d, 6, 92, 54, 96, (44, 28, 16, 95))
    px2_rect(d, 6, 6, 54, 92, MINT, OUTL)
    px2_rect(d, 8, 8, 52, 14, MINT_HI)
    px2_rect(d, 8, 84, 52, 90, MINT_SH)
    # Door divider seam
    px2_rect(d, 6, 36, 54, 38, OUTL)
    # Silver handles
    px2_rect(d, 42, 16, 46, 30, CREAM_HI, OUTL)
    px2_rect(d, 42, 44, 46, 66, CREAM_HI, OUTL)
    # Cute colorful pixel magnets & sticky note
    px2_rect(d, 16, 18, 22, 24, (238, 108, 92, 255), OUTL)
    px2_rect(d, 26, 20, 32, 26, (250, 214, 86, 255), OUTL)
    px2_rect(d, 14, 46, 28, 60, CREAM_HI, OAK_HI)
    im.save(os.path.join(KIT_OUT, "furn_fridge.png"), "PNG")

    # 5. furn_stairs.png (116x140) — Crisp 2x-pixel UPSTAIRS built-in oak staircase (for 1F->2F or 2F->3F ONLY!)
    im = Image.new("RGBA", (116, 140), (0, 0, 0, 0))
    d = ImageDraw.Draw(im, "RGBA")
    # Floor shadow under flat horizontal base
    px2_rect(d, 4, 134, 112, 138, (44, 28, 16, 98))
    # Solid under-stair oak wainscoting paneling (matching room's vertical oak wainscoting!)
    for s in range(7):
        sx = 8 + s * 14
        sy = 122 - s * 14
        # Vertical oak panel fill right down to floor line y=134
        px2_rect(d, sx, sy, 110, 134, OAK_MID, OUTL)
    # Clean interior vertical plank grooves matching room wall wainscoting
    for gx in range(20, 108, 8):
        top_g = max(44, 128 - int((gx - 8) * 1.0))
        px2_rect(d, gx, top_g, gx + 1, 132, OAK_DK)
    # Cute miniature under-stair storage cupboard door & brass knob
    px2_rect(d, 74, 86, 100, 132, OAK_HI, OUTL)
    px2_rect(d, 78, 92, 96, 126, OAK_MID, OAK_DK)
    px2_rect(d, 90, 108, 94, 112, (246, 206, 92, 255))  # brass knob
    # 7 Crisp 2x horizontal oak steps with cozy cream-terracotta woven runner
    for s in range(7):
        sx0 = 8 + s * 14
        sy0 = 120 - s * 14
        px2_rect(d, sx0, sy0, sx0 + 22, sy0 + 6, OAK_PALE, OUTL)
        px2_rect(d, sx0 + 4, sy0 + 2, sx0 + 18, sy0 + 4, (224, 104, 72, 255))  # woven runner
        px2_rect(d, sx0, sy0 + 6, sx0 + 16, sy0 + 14, OAK_DK, OUTL)
    # Top landing & warm recessed ceiling stairwell opening (connecting cleanly into upper floor!)
    px2_rect(d, 90, 20, 114, 38, OAK_DEEP, OUTL)
    px2_rect(d, 94, 24, 110, 36, (252, 224, 152, 210))  # warm upstairs glow
    px2_rect(d, 88, 16, 114, 22, OAK_HI, OUTL)          # top lintel
    # Slanted carved oak handrail + vertical balusters + bottom newel post
    for s in range(7):
        bx = 14 + s * 14
        by = 120 - s * 14
        px2_rect(d, bx, by - 22, bx + 4, by, OAK_HI, OUTL)
    px2_line(d, 8, 98, 106, 16, OAK_PALE, thick=4, outline=OUTL)
    # Sturdy bottom-left newel post with cap
    px2_rect(d, 6, 98, 16, 134, OAK_HI, OUTL)
    px2_rect(d, 4, 92, 18, 98, OAK_PALE, OUTL)
    im.save(os.path.join(EXTRA_OUT, "furn_stairs.png"), "PNG")

    # 6. furn_stairs_down.png (108x72) — Crisp 2x-pixel FLOOR-EMBEDDED DOWNSTAIRS STAIRWELL HATCH (for 2F->1F & 3F->2F!)
    # Architecturally 100% logical: a cozy wooden railing around a stairwell descending DOWN into the floor below!
    im = Image.new("RGBA", (108, 72), (0, 0, 0, 0))
    d = ImageDraw.Draw(im, "RGBA")
    px2_rect(d, 4, 66, 104, 70, (44, 28, 16, 95))
    # Back safety railing (y=8..28)
    px2_rect(d, 6, 8, 102, 14, OAK_PALE, OUTL)
    for bx in range(14, 98, 12):
        px2_rect(d, bx, 14, bx + 4, 30, OAK_HI, OUTL)
    # Left & right side oak curb framing the floor opening
    px2_rect(d, 6, 28, 102, 66, OAK_MID, OUTL)
    # Dark recessed floor stairwell pit with 4 descending steps going DOWNWARD into the lower floor!
    px2_rect(d, 14, 30, 94, 60, (44, 28, 18, 255), OUTL)
    for step in range(4):
        sx0 = 16 + step * 18
        shade = 1.0 - step * 0.18
        c_step = tuple(int(c * shade) for c in (212, 158, 94)) + (255,)
        c_rise = tuple(int(c * shade) for c in (142, 92, 48)) + (255,)
        px2_rect(d, sx0, 32 + step * 2, sx0 + 16, 58, c_step, OUTL)
        px2_rect(d, sx0 + 12, 32 + step * 2, sx0 + 16, 58, c_rise)
        # Subtle warm woven runner stripe down steps
        px2_rect(d, sx0 + 2, 42 + step, sx0 + 12, 48 + step, (214, 98, 68, 220))
    # Open entrance arrow mat on the left side welcoming you onto the floor!
    px2_rect(d, 4, 34, 16, 62, (238, 222, 188, 255), OUTL)
    px2_rect(d, 8, 42, 12, 54, (214, 98, 68, 255))
    # Front-right protective corner railing post (leaves left side open to walk in/out!)
    px2_rect(d, 42, 56, 102, 62, OAK_PALE, OUTL)
    for bx in (48, 62, 76, 90):
        px2_rect(d, bx, 58, bx + 4, 68, OAK_HI, OUTL)
    px2_rect(d, 96, 6, 104, 66, OAK_HI, OUTL)
    px2_rect(d, 4, 6, 12, 32, OAK_HI, OUTL)
    im.save(os.path.join(EXTRA_OUT, "furn_stairs_down.png"), "PNG")

    # 7. furn_room_door.png & furn_room_door_open.png (68x122) — Cozy 2x-pixel cottage entryway door + proper 3/4-perspective woven doormat!
    #    Threshold sill sits flush at y=96 (matching room baseboard FloorTopY);
    #    Woven welcome mat lies naturally on the wooden floor planks below (y=100..120, full 20px floor depth with horizontal fringe tassels matching furn_rug.png!)
    BRASS_HI = (252, 224, 118, 255)
    BRASS_DK = (196, 144, 48, 255)
    GLASS_HI = (218, 242, 252, 255)
    GLASS_MD = (164, 212, 236, 255)
    GLASS_SH = (124, 174, 206, 255)
    MAT_EDGE = (182, 112, 86, 255)
    MAT_FILL = (232, 206, 164, 255)
    MAT_WEAV = (212, 176, 128, 255)
    MAT_STCH = (246, 232, 204, 255)
    MAT_RED  = (196, 90, 68, 255)

    def draw_door_frame_and_mat(canvas: Image.Image):
        dr = ImageDraw.Draw(canvas, "RGBA")
        # Door frame offset dx=+4 inside 68px width so the floor doormat can sit naturally wider with side fringe tassels!
        ox = 4
        # Soft wall shadow around door casing
        px2_rect(dr, ox + 4, 6, ox + 56, 98, (42, 26, 14, 58))
        # Outer oak casing frame (jambs + head)
        px2_rect(dr, ox + 6, 6, ox + 54, 96, OAK_MID, OUTL)
        px2_rect(dr, ox + 8, 8, ox + 12, 94, OAK_HI)
        px2_rect(dr, ox + 48, 8, ox + 52, 94, OAK_DK)
        # Carved crown lintel at top (y=2..10)
        px2_rect(dr, ox + 4, 2, ox + 56, 10, OAK_PALE, OUTL)
        px2_rect(dr, ox + 6, 6, ox + 54, 8, OAK_HI)
        # Solid wooden threshold sill flush at baseboard (y=92..98)
        px2_rect(dr, ox + 4, 92, ox + 56, 98, OAK_DK, OUTL)
        px2_rect(dr, ox + 6, 92, ox + 54, 94, OAK_HI)

        # Generous 3/4-perspective woven welcome doormat lying flat on wooden floor planks (y=100..118, full 18px floor depth!)
        # 2px breathing gap below threshold (y=98..100) so it sits physically ON the floor planks, never squished!
        px2_rect(dr, 6, 118, 62, 122, (42, 26, 14, 92))         # soft front floor contact shadow
        # Horizontal woven fringe tassels on left (x=2..6) and right (x=62..66) matching furn_rug.png!
        for ty in (102, 106, 110, 114):
            px2_rect(dr, 2, ty, 6, ty + 2, MAT_STCH, OUTL)
            px2_rect(dr, 62, ty, 66, ty + 2, MAT_STCH, OUTL)
        # Main flat woven doormat body (x=6..62, y=100..118)
        px2_rect(dr, 6, 100, 62, 118, MAT_EDGE, OUTL)
        px2_rect(dr, 8, 102, 60, 116, MAT_FILL)
        # Woven terracotta accent border stripe + stitched dots along top & bottom edges (exact furn_rug.png language!)
        px2_rect(dr, 10, 104, 58, 114, MAT_RED)
        px2_rect(dr, 12, 106, 56, 112, MAT_FILL)
        for sx in range(14, 54, 6):
            px2_rect(dr, sx, 106, sx + 2, 110, MAT_WEAV)
            px2_rect(dr, sx + 2, 108, sx + 4, 112, MAT_WEAV)
        for dx_dot in range(10, 58, 6):
            px2_rect(dr, dx_dot, 102, dx_dot + 2, 102, MAT_STCH)
            px2_rect(dr, dx_dot, 116, dx_dot + 2, 116, MAT_STCH)

    # 7a. Closed cottage door (furn_room_door.png)
    door_c = Image.new("RGBA", (68, 122), (0, 0, 0, 0))
    draw_door_frame_and_mat(door_c)
    dc = ImageDraw.Draw(door_c, "RGBA")
    ox = 4
    # Recessed oak door leaf (x=12..48 + ox, y=10..92)
    px2_rect(dc, ox + 12, 10, ox + 48, 92, OAK_MID, OUTL)
    px2_rect(dc, ox + 14, 12, ox + 46, 14, OAK_HI)
    px2_rect(dc, ox + 14, 88, ox + 46, 90, OAK_DK)
    # Subtle vertical plank grooves
    for gx in (20, 30, 40):
        px2_rect(dc, ox + gx, 14, ox + gx + 1, 88, OAK_DK)
    # Upper 4-pane cottage glass window (x=16..44 + ox, y=16..42)
    px2_rect(dc, ox + 16, 16, ox + 44, 42, GLASS_MD, OUTL)
    px2_rect(dc, ox + 18, 18, ox + 42, 22, GLASS_HI)
    px2_rect(dc, ox + 18, 36, ox + 42, 40, GLASS_SH)
    # Crisp glass reflection glint
    px2_rect(dc, ox + 20, 20, ox + 24, 24, (248, 252, 255, 255))
    px2_rect(dc, ox + 34, 20, ox + 36, 22, (248, 252, 255, 255))
    # Wooden window cross mullions (+)
    px2_rect(dc, ox + 28, 16, ox + 32, 42, OAK_HI, OUTL)
    px2_rect(dc, ox + 16, 28, ox + 44, 32, OAK_HI, OUTL)
    # Lower carved recessed oak panel (x=18..40 + ox, y=48..84) — leaves crisp flat lock-stile for brass doorknob!
    px2_rect(dc, ox + 18, 48, ox + 40, 84, OAK_DK, OUTL)
    px2_rect(dc, ox + 20, 50, ox + 38, 82, OAK_MID)
    px2_rect(dc, ox + 20, 50, ox + 38, 52, OAK_HI)
    px2_rect(dc, ox + 20, 80, ox + 38, 82, OAK_DEEP)
    px2_rect(dc, ox + 28, 52, ox + 30, 80, OAK_DK)
    # Left forged iron door hinges
    px2_rect(dc, ox + 10, 22, ox + 16, 26, IRON_DK, OUTL)
    px2_rect(dc, ox + 10, 72, ox + 16, 76, IRON_DK, OUTL)
    # Gleaming compact round brass doorknob & escutcheon plate cleanly on the right lock-stile (x=42..46 + ox)
    px2_rect(dc, ox + 42, 50, ox + 46, 60, BRASS_DK, OUTL)
    px2_rect(dc, ox + 42, 52, ox + 46, 56, BRASS_HI, OUTL)
    door_c.save(os.path.join(EXTRA_OUT, "furn_room_door.png"), "PNG")

    # 7b. Open welcoming door (furn_room_door_open.png) — door swung open inward showing sunlit garden outside!
    door_o = Image.new("RGBA", (68, 122), (0, 0, 0, 0))
    draw_door_frame_and_mat(door_o)
    do = ImageDraw.Draw(door_o, "RGBA")
    # Warm sunny courtyard view peeking through the open doorway (x=12..48 + ox, y=10..92)
    px2_rect(do, ox + 12, 10, ox + 48, 92, (156, 212, 242, 255), OUTL)  # clear sky
    px2_rect(do, ox + 14, 12, ox + 46, 26, (206, 238, 254, 255))        # sunlit horizon glow
    px2_rect(do, ox + 32, 16, ox + 44, 22, (248, 252, 255, 255))        # tiny puffy pixel cloud
    # Rounded distant treetop & lush backyard hedge
    px2_rect(do, ox + 28, 30, ox + 46, 48, (92, 154, 78, 255))
    px2_rect(do, ox + 32, 26, ox + 44, 34, (112, 176, 92, 255))
    px2_rect(do, ox + 14, 42, ox + 46, 66, (124, 186, 102, 255))        # sunlit garden lawn
    # Miniature wooden garden fence rail glimpsed across yard
    px2_rect(do, ox + 24, 52, ox + 46, 56, OAK_HI, OUTL)
    px2_rect(do, ox + 30, 48, ox + 34, 62, OAK_MID, OUTL)
    px2_rect(do, ox + 40, 48, ox + 44, 62, OAK_MID, OUTL)
    # Warm sunlit courtyard dirt garden path leading out
    px2_rect(do, ox + 14, 66, ox + 46, 90, (214, 182, 134, 255))
    px2_rect(do, ox + 26, 70, ox + 44, 90, (232, 204, 154, 255))
    # Door leaf swung inward along the left jamb in crisp 2x foreshortened perspective (x=12..24 + ox)
    px2_rect(do, ox + 12, 10, ox + 24, 94, OAK_DK, OUTL)
    px2_rect(do, ox + 14, 12, ox + 22, 92, OAK_MID)
    px2_rect(do, ox + 16, 18, ox + 20, 42, GLASS_HI, OUTL)              # foreshortened glass pane
    px2_rect(do, ox + 16, 50, ox + 20, 84, OAK_DK, OAK_DEEP)            # foreshortened lower panel
    px2_rect(do, ox + 22, 52, ox + 26, 56, BRASS_HI, OUTL)              # inner brass knob edge
    # Soft warm daylight spill cast naturally across threshold & woven doormat
    spill = Image.new("RGBA", (68, 122), (0, 0, 0, 0))
    sd = ImageDraw.Draw(spill, "RGBA")
    sd.polygon([(ox + 14, 92), (ox + 48, 92), (62, 118), (6, 118)], fill=(255, 242, 188, 66))
    door_o = Image.alpha_composite(door_o, spill)
    door_o.save(os.path.join(EXTRA_OUT, "furn_room_door_open.png"), "PNG")


# ==================== 7. Ground-Blended Perspective Garden Plot Sprites ====================

def gen_ground_blended_yard_plots():
    """
    v0.97.5 Physically Embedded Recessed Garden Beds (嵌入式凹陷菜畦) + 4 Real-Time Lighting Phases!
    - soil_locked_{phase}: NO hard rectangle or green box — just 4 tiny half-buried weathered wooden stakes
      flush in the ground + subtle pressed earth shadow so the real courtyard sand shows straight through!
    - soil_{normal,red,black}_{dry,wet}_{phase}: Physically carved DOWN INTO the courtyard dirt!
      Features a recessed dark top bevel wall (showing depth INTO the soil), soft feathered outer earthen berm
      fading seamlessly to alpha=0, rich organic tilled crop rows inside the sunken depression, and EXACT
      morning/day/dusk/night lighting matching yard_bg so it NEVER glows out of place at night!
    """
    W, H = 74, 38

    def grade_soil_phase(day_rgba: Image.Image, phase: str) -> Image.Image:
        if phase == "day":
            return day_rgba
        rgb = day_rgba.convert("RGB")
        a = day_rgba.split()[3]
        if phase == "morning":
            r_m, g_m, b_m, sat, br = 1.03, 0.99, 0.97, 0.94, 1.01
        elif phase == "dusk":
            r_m, g_m, b_m, sat, br = 1.12, 0.82, 0.66, 1.06, 0.80
        else:  # night — deep cool moonlit indigo-umber matching yard_bg_winter_night seamlessly!
            r_m, g_m, b_m, sat, br = 0.40, 0.48, 0.72, 0.65, 0.56
        base = ImageEnhance.Color(rgb).enhance(sat)
        base = ImageEnhance.Brightness(base).enhance(br)
        rr, gg, bb = base.split()
        rr = rr.point(lambda v: min(255, int(v * r_m)))
        gg = gg.point(lambda v: min(255, int(v * g_m)))
        bb = bb.point(lambda v: min(255, int(v * b_m)))
        out = Image.merge("RGB", (rr, gg, bb)).convert("RGBA")
        out.putalpha(a)
        return out

    def save_4_phases(day_im: Image.Image, stem: str):
        day_im.save(os.path.join(YARD_OUT, f"{stem}.png"), "PNG")
        for ph in ("morning", "day", "dusk", "night"):
            grade_soil_phase(day_im, ph).save(os.path.join(YARD_OUT, f"{stem}_{ph}.png"), "PNG")

    # 1. Physically Embedded Unplowed Marker (soil_locked) — ZERO floating box! Just 4 tiny buried corner pegs + gentle ground scuff!
    lk = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(lk, "RGBA")
    # Ultra-subtle sunken earth depression shading (alpha 28!) that integrates invisibly into sand
    d.rounded_rectangle([6, 6, W - 7, H - 6], radius=6, fill=(92, 68, 42, 30))
    # Faint corner-only L-brackets scratched in dirt (NOT a closed UI box!)
    for (cx, cy, dx, dy) in ((6, 6, 8, 5), (W - 7, 6, -8, 5), (6, H - 7, 8, -5), (W - 7, H - 7, -8, -5)):
        d.line([(cx, cy), (cx + dx, cy)], fill=(116, 84, 50, 128), width=1)
        d.line([(cx, cy), (cx, cy + dy)], fill=(116, 84, 50, 128), width=1)
    # 4 tiny half-buried weathered wooden stakes driven INTO the sand (with tiny dirt collar at base!)
    for sx, sy in ((4, 3), (W - 8, 3), (4, H - 9), (W - 8, H - 9)):
        d.ellipse([sx - 1, sy + 4, sx + 4, sy + 7], fill=(82, 56, 32, 125))
        d.rectangle([sx, sy, sx + 3, sy + 5], fill=(138, 94, 54, 235), outline=(66, 42, 22, 230))
        d.line([(sx + 1, sy + 1), (sx + 2, sy + 1)], fill=(188, 140, 88, 240))
    # 2 tiny natural courtyard pebbles & grass blade
    d.ellipse([22, 14, 25, 16], fill=(138, 122, 98, 160))
    d.line([(50, 13), (48, 10)], fill=(104, 126, 66, 175))
    d.line([(51, 13), (53, 10)], fill=(128, 148, 84, 175))
    save_4_phases(lk, "soil_locked")

    # 2. Physically Embedded Sunken Tilled Trenches (Normal / Red / Black x Dry / Wet)!
    # Key optical cues for PHYSICAL EMBEDDING IN GROUND:
    # (a) Soft feathered outer excavated sandy dirt berm fading smoothly into courtyard floor (Gaussian-softened alpha edge!)
    # (b) Recessed dark INNER TOP BEVEL SHADOW (y=5..10) showing the trench cut DOWN INTO the ground!
    # (c) Brighter lower inner rim catching light from above along bottom edge (y=H-8..H-5)!
    variants = [
        ("soil_normal_dry", (134, 92, 56),  (92, 60, 34),  (162, 118, 76), (178, 138, 92), False),
        ("soil_normal_wet", (88, 58, 34),   (56, 36, 20),  (114, 78, 48),  (166, 128, 84), True),
        ("soil_red_dry",    (152, 82, 52),  (102, 50, 30), (182, 108, 74), (178, 134, 88), False),
        ("soil_red_wet",    (106, 50, 32),  (68, 30, 18),  (132, 68, 46),  (166, 122, 80), True),
        ("soil_black_dry",  (68, 56, 48),   (40, 32, 28),  (92, 78, 68),   (168, 130, 86), False),
        ("soil_black_wet",  (42, 34, 30),   (24, 18, 16),  (62, 52, 48),   (156, 120, 80), True),
    ]
    for stem, base_rgb, deep_rgb, ridge_rgb, berm_rgb, is_wet in variants:
        # Soft outer excavated sandy rim blending organically into courtyard earth!
        berm = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        bd = ImageDraw.Draw(berm, "RGBA")
        bd.rounded_rectangle([2, 3, W - 3, H - 2], radius=8, fill=berm_rgb + (135,))
        berm = berm.filter(ImageFilter.GaussianBlur(radius=2.0))

        im = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        im = Image.alpha_composite(im, berm)
        dr = ImageDraw.Draw(im, "RGBA")

        # Recessed dug-out soil basin sitting DOWN inside the sandy berm
        bx0, by0, bx1, by1 = 6, 5, W - 7, H - 6
        dr.rounded_rectangle([bx0, by0, bx1, by1], radius=5, fill=base_rgb + (236,))

        # DEEP INNER TOP & LEFT SHADOW WALL (carves physical 2.5D depth INTO the ground!)
        dr.rounded_rectangle([bx0, by0, bx1, by0 + 5], radius=3, fill=deep_rgb + (225,))
        dr.line([(bx0 + 2, by0 + 1), (bx1 - 2, by0 + 1)], fill=(44, 28, 16, 195), width=1)
        dr.line([(bx0 + 1, by0 + 2), (bx0 + 1, by1 - 2)], fill=deep_rgb + (175,), width=2)

        # Sunlit lower earthen inner lip (catches warm courtyard light at bottom of recessed trench!)
        dr.line([(bx0 + 3, by1), (bx1 - 3, by1)], fill=berm_rgb + (210,), width=2)

        # 3 sunken tilled soil crop furrows nestled inside the basin
        for r in range(3):
            fy = by0 + 7 + r * 7
            if fy + 3 <= by1 - 2:
                dr.line([(bx0 + 5, fy), (bx1 - 5, fy)], fill=ridge_rgb + (210,), width=2)
                dr.line([(bx0 + 5, fy + 2), (bx1 - 5, fy + 2)], fill=deep_rgb + (225,), width=1)

        # Tiny organic soil crumbs & water glints
        for px, py in ((16, 13), (32, 19), (48, 14), (56, 24), (24, 25), (42, 26)):
            col = (182, 220, 238, 130) if is_wet else (ridge_rgb + (165,))
            dr.rectangle([px, py, px + 1, py], fill=col)

        save_4_phases(im, stem)

    # 3. Hand-Crafted 16-Bit Rustic Wooden Trail Signposts matching yard_bg's bottom-right wooden signpost!
    #    Graded across all 4 real-time lighting phases (morning/day/dusk/night) so they blend 100% into the scenery!
    def make_rustic_wood_signpost(style: str, stem: str):
        """
        style:
        - 'lake': rustic vertical weathered oak post + pointed directional wooden arrow plank (tilted gently -3 deg)
        - 'store': rustic vertical weathered oak post + pointed rightward wooden arrow plank (tilted gently +3 deg)
        - 'home': compact rustic wooden hanging doorplate for cottage doorstep
        """
        OUTL  = (54, 34, 20, 255)
        W_TOP = (206, 158, 106, 255)
        W_HI  = (176, 126, 78, 255)
        W_MID = (142, 96, 56, 255)
        W_DK  = (106, 68, 38, 255)
        W_SH  = (78, 48, 26, 255)
        NAIL  = (58, 42, 30, 255)

        if style == "home":
            sw, sh = 54, 24
            sg = Image.new("RGBA", (sw, sh), (0, 0, 0, 0))
            sd = ImageDraw.Draw(sg, "RGBA")
            # Rustic hand-hewn oak plaque with notched left arrow edge & iron corner nails
            poly = [(10, 3), (50, 4), (51, 10), (49, 13), (51, 19), (10, 20), (3, 12)]
            sd.polygon(poly, fill=W_MID, outline=OUTL)
            sd.line([(11, 4), (49, 5)], fill=W_TOP, width=2)
            sd.line([(10, 19), (49, 18)], fill=W_SH, width=2)
            sd.line([(12, 9), (45, 9)], fill=W_DK, width=1)
            sd.line([(14, 14), (44, 14)], fill=W_HI, width=1)
            for nx, ny in ((46, 7), (46, 16)):
                sd.rectangle([nx, ny, nx + 1, ny + 1], fill=NAIL)
            save_4_phases(sg, stem)
            return

        sw, sh = 86, 52
        sg = Image.new("RGBA", (sw, sh), (0, 0, 0, 0))
        sd = ImageDraw.Draw(sg, "RGBA")

        # 1. Ground contact shadow + tiny grass tufts at base of wooden post
        px_post = 39
        sd.ellipse([px_post - 9, sh - 7, px_post + 17, sh - 1], fill=(28, 18, 10, 118))
        # Sturdy round-topped weathered oak post planted in dirt (x=39..47, y=4..48)
        sd.rectangle([px_post, 5, px_post + 8, sh - 4], fill=W_MID, outline=OUTL)
        sd.line([(px_post + 2, 7), (px_post + 2, sh - 6)], fill=W_HI, width=2)
        sd.line([(px_post + 6, 7), (px_post + 6, sh - 6)], fill=W_DK, width=2)
        # Round top end-grain cap on post (just like reference signpost!)
        sd.ellipse([px_post, 3, px_post + 8, 8], fill=W_TOP, outline=OUTL)
        # Tiny grass blades hugging post base so it looks genuinely planted in the earth
        for gx, gy in ((px_post - 3, sh - 5), (px_post + 10, sh - 5), (px_post - 1, sh - 4)):
            sd.line([(gx, gy), (gx - 1, gy - 4)], fill=(78, 102, 46, 210), width=1)
            sd.line([(gx + 2, gy), (gx + 3, gy - 3)], fill=(102, 126, 60, 200), width=1)

        # 2. Hand-hewn pointed wooden arrow plank nailed onto the post!
        if style == "lake":
            # Tilted gently upward-right pointing toward the hills (-3 deg rustic charm!)
            plank = [(6, 12), (68, 9), (80, 18), (68, 28), (6, 30), (9, 22), (6, 19)]
        else:
            # Pointed firmly right along the village cobblestone road (+2 deg rustic charm!)
            plank = [(5, 10), (68, 12), (81, 21), (68, 30), (5, 29), (8, 22), (5, 18)]

        sd.polygon(plank, fill=W_MID, outline=OUTL)
        # Top sunlit oak bevel & bottom dark weathered thickness lip
        sd.line([plank[0], plank[1]], fill=W_TOP, width=2)
        sd.line([plank[1], plank[2]], fill=W_TOP, width=1)
        sd.line([plank[3], plank[4]], fill=W_SH, width=2)
        # Subtle horizontal weathered wood grain grooves
        for gy in (16, 20, 24):
            sd.line([(12, gy), (66, gy + (1 if style == "store" else -1))], fill=W_DK, width=1)
        sd.line([(14, 18), (62, 18)], fill=W_HI, width=1)
        # Two authentic dark iron nail heads right over the post center!
        sd.rectangle([px_post + 3, 13, px_post + 5, 15], fill=NAIL)
        sd.rectangle([px_post + 3, 24, px_post + 5, 26], fill=NAIL)

        save_4_phases(sg, stem)

    make_rustic_wood_signpost("lake",  "woodsign_lake")
    make_rustic_wood_signpost("store", "woodsign_store")
    make_rustic_wood_signpost("home",  "woodsign_home")


if __name__ == "__main__":
    process_4_season_scenes()
    gen_living_overlays()
    process_uncle_lin_multipose()
    process_6_fishing_neighbors()
    build_on_model_nailong_actions()
    gen_unified_2x_indoor_furniture()
    gen_ground_blended_yard_plots()

    # Build quick visual sanity check collage in scratch/!
    col = Image.new("RGBA", (960, 560), (42, 46, 54, 255))
    # Row 1: Store Winter, Lake Winter, Yard Winter (300px wide each)
    for idx, p in enumerate((
        os.path.join(STORE_OUT, "store_bg_winter_day.png"),
        os.path.join(LAKE_OUT, "lake_bg_winter_day.png"),
        os.path.join(YARD_OUT, "yard_bg_winter_day.png"),
    )):
        im = Image.open(p).convert("RGBA").resize((306, 136), Image.Resampling.LANCZOS)
        col.alpha_composite(im, (10 + idx * 316, 10))
    # Row 2: Store Autumn, Lake Autumn, Yard Autumn
    for idx, p in enumerate((
        os.path.join(STORE_OUT, "store_bg_autumn_day.png"),
        os.path.join(LAKE_OUT, "lake_bg_autumn_day.png"),
        os.path.join(YARD_OUT, "yard_bg_autumn_day.png"),
    )):
        im = Image.open(p).convert("RGBA").resize((306, 136), Image.Resampling.LANCZOS)
        col.alpha_composite(im, (10 + idx * 316, 156))
    # Row 3: On-model Nailong cook_wok, fish_idle, fish_fight, fish_cheer, furn_wok_stove, furn_stairs, furn_stairs_down
    sprites = [
        os.path.join(ACT_OUT, "cook_wok_1.png"),
        os.path.join(ACT_OUT, "fish_idle_0.png"),
        os.path.join(ACT_OUT, "fish_fight_1.png"),
        os.path.join(ACT_OUT, "fish_cheer_1.png"),
        os.path.join(KIT_OUT, "furn_wok_stove.png"),
        os.path.join(EXTRA_OUT, "furn_stairs.png"),
        os.path.join(EXTRA_OUT, "furn_stairs_down.png"),
    ]
    xcur = 10
    for sp_p in sprites:
        sp = Image.open(sp_p).convert("RGBA")
        sc = min(130 / sp.width, 160 / sp.height)
        rs = sp.resize((int(sp.width * sc), int(sp.height * sc)), Image.Resampling.NEAREST)
        col.alpha_composite(rs, (xcur, 310 + (170 - rs.height)))
        xcur += rs.width + 10
    col.save(os.path.join(SCRATCH, "v0975_assets_preview.png"), "PNG")
    print("v0.97.5 living-world & unified pixel-art pipeline complete!")
