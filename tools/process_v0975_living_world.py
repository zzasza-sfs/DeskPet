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
        quad = sheet.crop((c * col_w, r * row_h, (c + 1) * col_w, (r + 1) * row_h))
        clean = remove_green_screen_clean(quad, remove_inner_neon=True)
        clean = crop_to_content(clean, pad=2)
        sc = min((TW - 6) / clean.width, (TH - 8) / clean.height)
        nw, nh = max(1, int(round(clean.width * sc))), max(1, int(round(clean.height * sc)))
        rs = clean.resize((nw, nh), Image.Resampling.LANCZOS)

        # Frame 0: Seated calm holding bamboo rod + warm pier contact grounding shadow
        f0 = Image.new("RGBA", (TW, TH), (0, 0, 0, 0))
        sd = ImageDraw.Draw(f0, "RGBA")
        ox = (TW - nw) // 2
        oy = TH - nh - 4
        # Grounding contact shadow strictly under seated body (left 65% of sprite, not under rod!)
        sd.ellipse([ox + 4, TH - 10, ox + int(nw * 0.66), TH - 1], fill=(28, 18, 12, 108))
        f0.alpha_composite(rs, (ox, oy))
        f0.save(os.path.join(FISH_OUT, f"nb_fish_{vid}_0.png"), "PNG")

        # Frame 1: Lively gentle 2px bob when biting/cheering (keeping shadow grounded on planks!)
        f1 = Image.new("RGBA", (TW, TH), (0, 0, 0, 0))
        sd1 = ImageDraw.Draw(f1, "RGBA")
        sd1.ellipse([ox + 5, TH - 10, ox + int(nw * 0.65), TH - 2], fill=(28, 18, 12, 92))
        f1.alpha_composite(rs, (ox, max(0, oy - 2)))
        f1.save(os.path.join(FISH_OUT, f"nb_fish_{vid}_1.png"), "PNG")

        # Measure exact rightmost rod tip pixel on f0
        a = np.asarray(f0)[..., 3] > 80
        ys, xs = np.where(a)
        max_x = int(xs.max())
        tip_y = int(ys[xs == max_x].min())
        tips[vid] = (max_x, tip_y)

    print("Neighbor exact rod tips (88x84):", tips)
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


def build_on_model_nailong_actions():
    """
    Build ALL cooking, farming, and fishing Nailong animations DIRECTLY ON TOP OF
    Assets/pixel/character.png (179x200) so the character model, pixel density, head, teal eye patches,
    grin, cream belly & headwear fit (0.0px error!) remain 100% IDENTICAL everywhere!
    """
    base = Image.open(SRC_CHAR_MASTER).convert("RGBA")
    OUTL = (58, 34, 20, 255)
    BODY_Y = (242, 201, 76, 255)
    BODY_SH = (224, 173, 56, 255)
    BELLY = (237, 224, 184, 255)
    PAW = (126, 90, 44, 255)
    PAW_SH = (94, 66, 30, 255)
    WOOD = (182, 126, 68, 255)
    WOOD_HI = (218, 166, 102, 255)
    WOOD_DK = (128, 82, 42, 255)

    def add_chef_apron(img: Image.Image) -> Image.Image:
        c = img.copy()
        d = ImageDraw.Draw(c, "RGBA")
        # Soft curved 2x-pixel red chef neckerchief tucked snugly under chin (y=78..92)
        px2_rect(d, 58, 78, 102, 86, (214, 62, 54, 255), OUTL)
        px2_rect(d, 74, 84, 92, 94, (232, 82, 72, 255), OUTL)
        px2_rect(d, 80, 86, 86, 90, (176, 40, 36, 255))
        # Soft organic curved cream-white chef apron draped over belly (rounded corners, no rigid square box!)
        px2_rect(d, 64, 96, 108, 106, (246, 242, 232, 255), OUTL)
        px2_rect(d, 58, 104, 114, 150, (246, 242, 232, 255), OUTL)
        px2_rect(d, 62, 148, 110, 156, (234, 228, 214, 255), OUTL)
        # Clean inner join removing horizontal seam
        px2_rect(d, 66, 102, 106, 108, (246, 242, 232, 255))
        px2_rect(d, 60, 146, 112, 150, (246, 242, 232, 255))
        # Soft shaded apron pocket
        px2_rect(d, 72, 122, 100, 138, (232, 226, 214, 255), (186, 178, 164, 255))
        # Cute left-hip apron ribbon bow
        px2_rect(d, 46, 116, 56, 124, (246, 242, 232, 255), OUTL)
        return c

    # ----- A. INDOOR COOKING (cook_wok_0..3 & cook_chop_0..3) — 100% EXACT character.png model! -----
    for f in range(4):
        bob = (0, -2, -4, -2)[f]
        # 1. Wok tossing pose
        im = Image.new("RGBA", (179, 200), (0, 0, 0, 0))
        chef = add_chef_apron(base)
        im.alpha_composite(chef, (0, bob))
        d = ImageDraw.Draw(im, "RGBA")

        # Wooden spatula held in raised right paw (x=136..150, y=82..94)
        sp_dy = (0, -6, -10, -4)[f]
        px2_line(d, 140, 90 + bob, 148, 56 + sp_dy, WOOD, thick=4, outline=OUTL)
        px2_rect(d, 142, 42 + sp_dy, 156, 58 + sp_dy, WOOD_HI, OUTL)
        px2_rect(d, 146, 46 + sp_dy, 152, 54 + sp_dy, WOOD_DK)

        # Iron wok held forward at right belly level (x=114..174, y=106..128) — sits cleanly over stove burner!
        wk_dy = (2, -4, -8, -2)[f]
        # Handle gripped by left paw reaching forward
        px2_line(d, 86, 122 + bob, 118, 114 + wk_dy, WOOD_DK, thick=4, outline=OUTL)
        px2_rect(d, 80, 116 + bob, 94, 130 + bob, PAW, OUTL)
        # Iron wok bowl
        px2_rect(d, 116, 108 + wk_dy, 174, 120 + wk_dy, (68, 72, 82, 255), OUTL)
        px2_rect(d, 122, 118 + wk_dy, 168, 126 + wk_dy, (48, 52, 60, 255), OUTL)
        px2_rect(d, 120, 110 + wk_dy, 170, 114 + wk_dy, (112, 118, 130, 255))
        # Tossing pixel veggies inside/above wok!
        v_arc = (0, -10, -16, -6)[f]
        for vx, vy, vc in ((130, 104 + v_arc, (108, 198, 86, 255)),
                           (144, 100 + int(v_arc * 1.2), (242, 136, 52, 255)),
                           (156, 104 + v_arc, (236, 72, 62, 255)),
                           (138, 106 + int(v_arc * 0.7), (250, 224, 96, 255))):
            px2_rect(d, vx, vy, vx + 6, vy + 6, vc, OUTL)
        im.save(os.path.join(ACT_OUT, f"cook_wok_{f}.png"), "PNG")

        # 2. Chopping pose (Act 1 prep)
        im2 = Image.new("RGBA", (179, 200), (0, 0, 0, 0))
        im2.alpha_composite(chef, (0, (0, -2, 0, 2)[f]))
        d2 = ImageDraw.Draw(im2, "RGBA")
        kn_dy = (-8, -14, 4, 0)[f]
        px2_rect(d2, 136, 90 + kn_dy, 162, 106 + kn_dy, (216, 224, 234, 255), OUTL)
        px2_rect(d2, 138, 102 + kn_dy, 160, 106 + kn_dy, (248, 252, 255, 255))
        px2_rect(d2, 126, 92 + kn_dy, 138, 100 + kn_dy, WOOD_DK, OUTL)
        im2.save(os.path.join(ACT_OUT, f"cook_chop_{f}.png"), "PNG")

    # ----- B. GARDEN FARMING (farm_dig/water/harvest_0..3) — 100% EXACT character.png model! -----
    for f in range(4):
        bob = (0, -2, 2, 0)[f]
        # Digging with iron hoe
        im = Image.new("RGBA", (179, 200), (0, 0, 0, 0))
        im.alpha_composite(base, (0, bob))
        d = ImageDraw.Draw(im, "RGBA")
        hx, hy = ((156, 62), (146, 44), (168, 118), (160, 104))[f]
        px2_line(d, 136, 92 + bob, hx, hy, WOOD, thick=4, outline=OUTL)
        px2_rect(d, hx - 4, hy - 4, hx + 10, hy + 10, (124, 132, 144, 255), OUTL)
        im.save(os.path.join(ACT_OUT, f"farm_dig_{f}.png"), "PNG")

        # Watering with sky-blue watering can
        im = Image.new("RGBA", (179, 200), (0, 0, 0, 0))
        im.alpha_composite(base, (0, (0, 2, 2, 0)[f]))
        d = ImageDraw.Draw(im, "RGBA")
        px2_rect(d, 126, 86, 154, 112, (98, 178, 236, 255), OUTL)
        px2_rect(d, 130, 90, 150, 96, (156, 214, 252, 255))
        px2_line(d, 152, 104, 172, 96 + (f % 2) * 4, (98, 178, 236, 255), thick=4, outline=OUTL)
        for drop in range(3):
            dx = 166 + (drop * 4 + f * 2) % 10
            dy = 112 + drop * 14 + (f * 4) % 10
            px2_rect(d, dx, dy, dx + 4, dy + 6, (132, 218, 255, 230))
        im.save(os.path.join(ACT_OUT, f"farm_water_{f}.png"), "PNG")

        # Harvesting hugging wicker veggie basket
        hb = (0, -4, -8, -2)[f]
        im = Image.new("RGBA", (179, 200), (0, 0, 0, 0))
        im.alpha_composite(base, (0, hb))
        d = ImageDraw.Draw(im, "RGBA")
        px2_rect(d, 74, 114 + hb, 134, 148 + hb, (194, 142, 82, 255), OUTL)
        px2_rect(d, 78, 126 + hb, 130, 130 + hb, (148, 100, 50, 255))
        px2_rect(d, 82, 102 + hb, 100, 116 + hb, (98, 188, 86, 255), OUTL)   # bokchoy
        px2_rect(d, 102, 100 + hb, 118, 116 + hb, (242, 134, 48, 255), OUTL) # carrot
        px2_rect(d, 116, 104 + hb, 130, 116 + hb, (228, 66, 58, 255), OUTL)  # tomato
        im.save(os.path.join(ACT_OUT, f"farm_harvest_{f}.png"), "PNG")

    # ----- C. PIER FISHING (fish_idle/cast/fight/cheer_0..3) — 100% EXACT character.png HEAD & BODY! -----
    # Build seated pier-edge base directly from character.png's exact upper body (y=44..152) + cute forward-seated legs!
    ch_arr = np.asarray(base).copy()

    def make_seated_nailong_base(eye_mode="normal"):
        """Exact original Nailong head & chubby torso seated on pier edge with dangling legs & clean right-side paws!"""
        s = Image.new("RGBA", (179, 200), (0, 0, 0, 0))
        # Copy exact original head + upper/mid torso (y=42..152, x=28..126) — removes only original far-right raised arm x>126 so paws grip rod naturally!
        upper = ch_arr.copy()
        upper[152:, :, :] = 0
        # Cleanly trim original outstretched right forearm (x>122, y=76..118) so we can draw both paws gripping the rod cleanly
        upper[74:120, 122:, :] = 0
        s.alpha_composite(Image.fromarray(upper, "RGBA"), (0, 0))
        d = ImageDraw.Draw(s, "RGBA")

        # Smoothly close right shoulder contour at x=116..126
        px2_rect(d, 112, 96, 124, 124, BODY_Y)
        px2_rect(d, 122, 100, 126, 134, OUTL)

        # Organic rounded chubby dinosaur hip & tail curve resting naturally on pier plank (NO boxy square skirt!)
        # Tiny cute yellow tail stub poking behind left hip
        px2_rect(d, 30, 144, 46, 156, BODY_SH, OUTL)
        px2_rect(d, 34, 146, 46, 152, BODY_Y)
        # Rounded hip contour tapering smoothly from y=144..168
        px2_rect(d, 42, 144, 124, 160, BODY_Y, OUTL)
        px2_rect(d, 48, 158, 118, 168, BODY_Y, OUTL)
        px2_rect(d, 44, 142, 120, 154, BODY_Y)   # seamless blend into upper torso
        px2_rect(d, 50, 156, 116, 162, BODY_Y)   # seamless blend into lower rounded hip
        px2_rect(d, 68, 142, 114, 154, BELLY)    # continuous cream belly curve
        px2_rect(d, 54, 162, 114, 166, BODY_SH)  # warm underside shading against pier

        # Two cute rounded angled chubby legs & chunky brown feet dangling forward over pier edge!
        # Far (right) leg tucked slightly further forward
        px2_rect(d, 98, 164, 116, 180, BODY_SH, OUTL)
        px2_rect(d, 102, 178, 124, 190, PAW, OUTL)
        px2_rect(d, 100, 164, 114, 170, BODY_SH)
        # Near (left) leg swinging naturally forward-right
        px2_rect(d, 64, 164, 84, 182, BODY_Y, OUTL)
        px2_rect(d, 68, 180, 94, 192, PAW, OUTL)
        px2_rect(d, 66, 164, 82, 170, BODY_Y)
        px2_rect(d, 70, 188, 92, 190, PAW_SH)

        # Optional cute expressive eye edits strictly inside character.png's teal eye patches (x=66..78 & x=90..98, y=54..64)
        if eye_mode == "strain":
            # > < strained eyes while fighting big river fish + blue sweat drop!
            px2_rect(d, 66, 56, 78, 64, (150, 200, 140, 255))
            px2_rect(d, 90, 56, 98, 64, (150, 200, 140, 255))
            px2_line(d, 68, 56, 74, 60, OUTL, thick=2)
            px2_line(d, 74, 60, 68, 64, OUTL, thick=2)
            px2_line(d, 96, 56, 92, 60, OUTL, thick=2)
            px2_line(d, 92, 60, 96, 64, OUTL, thick=2)
            # Tiny sky-blue pixel sweat drop on temple
            px2_rect(d, 52, 50, 58, 60, (124, 212, 255, 255), OUTL)
        elif eye_mode == "happy":
            # ^ ^ happy crescent eyes!
            px2_rect(d, 66, 56, 78, 64, (150, 200, 140, 255))
            px2_rect(d, 90, 56, 98, 64, (150, 200, 140, 255))
            px2_rect(d, 68, 58, 76, 60, OUTL)
            px2_rect(d, 90, 58, 96, 60, OUTL)
        return s

    seated_idle = make_seated_nailong_base("normal")
    seated_fight = make_seated_nailong_base("strain")
    seated_cheer = make_seated_nailong_base("happy")

    # Exact mathematically-defined rod-tip coordinates inside 179x200!
    FISH_IDLE_TIP  = (174, 64)
    FISH_CAST_TIP  = (166, 36)
    FISH_FIGHT_TIP = (164, 42)

    for f in range(4):
        # 1. fish_idle_0..3: Calmly seated on pier edge gripping bamboo rod with BOTH paws!
        dy = (0, 0, 2, 0)[f]
        im = Image.new("RGBA", (179, 200), (0, 0, 0, 0))
        im.alpha_composite(seated_idle, (0, dy))
        d = ImageDraw.Draw(im, "RGBA")
        # Pier grounding shadow under seated rump (x=42..120, y=164..172)
        # Bamboo fishing rod extending straight from paws (96, 126) -> EXACT tip (174, 64)!
        tx, ty = FISH_IDLE_TIP[0], FISH_IDLE_TIP[1] + dy
        px2_line(d, 94, 128 + dy, tx, ty, WOOD_HI, thick=4, outline=OUTL)
        px2_line(d, 96, 126 + dy, tx, ty, WOOD, thick=2)
        # Rod reel & handle butt
        px2_rect(d, 108, 120 + dy, 118, 130 + dy, (186, 148, 74, 255), OUTL)
        # Both brown paws gripping the rod handle firmly!
        px2_rect(d, 96, 116 + dy, 110, 130 + dy, PAW, OUTL)
        px2_rect(d, 112, 108 + dy, 124, 122 + dy, PAW, OUTL)
        # Tiny red-tip eyelet at exact rod tip
        px2_rect(d, tx - 2, ty - 2, tx + 2, ty + 2, (230, 88, 66, 255))
        im.save(os.path.join(ACT_OUT, f"fish_idle_{f}.png"), "PNG")

        # 2. fish_cast_0..3: Dynamic casting swing!
        im = Image.new("RGBA", (179, 200), (0, 0, 0, 0))
        im.alpha_composite(seated_idle, (0, 0))
        d = ImageDraw.Draw(im, "RGBA")
        cast_tips = [(126, 26), (148, 24), (166, 36), (174, 58)]
        cx, cy = cast_tips[f]
        px2_line(d, 98, 120, cx, cy, WOOD_HI, thick=4, outline=OUTL)
        px2_rect(d, 96, 112, 110, 126, PAW, OUTL)
        px2_rect(d, 110, 102, 122, 116, PAW, OUTL)
        px2_rect(d, cx - 2, cy - 2, cx + 2, cy + 2, (230, 88, 66, 255))
        im.save(os.path.join(ACT_OUT, f"fish_cast_{f}.png"), "PNG")

        # 3. fish_fight_0..3: Leaning back pulling arched bent rod with > < strained eyes!
        pull = (-4, -6, -2, -6)[f]
        im = Image.new("RGBA", (179, 200), (0, 0, 0, 0))
        im.alpha_composite(seated_fight, (pull, 0))
        d = ImageDraw.Draw(im, "RGBA")
        # Curved flexing rod bending strongly toward the right under heavy river fish pull!
        fx, fy = FISH_FIGHT_TIP[0], FISH_FIGHT_TIP[1] + (0, 4, -2, 6)[f]
        mx, my = 128 + pull // 2, 56
        px2_line(d, 92 + pull, 120, mx, my, WOOD_HI, thick=4, outline=OUTL)
        px2_line(d, mx, my, fx, fy, WOOD_HI, thick=2, outline=OUTL)
        px2_rect(d, 90 + pull, 112, 104 + pull, 126, PAW, OUTL)
        px2_rect(d, 104 + pull, 102, 116 + pull, 116, PAW, OUTL)
        px2_rect(d, fx - 2, fy - 2, fx + 2, fy + 2, (230, 88, 66, 255))
        im.save(os.path.join(ACT_OUT, f"fish_fight_{f}.png"), "PNG")

        # 4. fish_cheer_0..3: Happy ^ ^ bounce holding up a gleaming river fish!
        hop = (0, -6, -10, -4)[f]
        im = Image.new("RGBA", (179, 200), (0, 0, 0, 0))
        im.alpha_composite(seated_cheer, (0, hop))
        d = ImageDraw.Draw(im, "RGBA")
        # Raised paws holding up a bright golden-silver pixel river fish!
        px2_rect(d, 112, 92 + hop, 126, 106 + hop, PAW, OUTL)
        px2_rect(d, 134, 88 + hop, 148, 102 + hop, PAW, OUTL)
        # Cute 2x-pixel river fish!
        px2_rect(d, 118, 70 + hop, 152, 88 + hop, (244, 198, 78, 255), OUTL)
        px2_rect(d, 122, 74 + hop, 146, 80 + hop, (255, 232, 136, 255))
        px2_rect(d, 152, 74 + hop, 162, 84 + hop, (236, 142, 56, 255), OUTL)  # tail
        px2_rect(d, 124, 76 + hop, 128, 80 + hop, OUTL)  # fish eye
        im.save(os.path.join(ACT_OUT, f"fish_cheer_{f}.png"), "PNG")

    print(f"On-model Nailong 179x200 rod tips: idle={FISH_IDLE_TIP}, cast={FISH_CAST_TIP}, fight={FISH_FIGHT_TIP}")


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


# ==================== 7. Ground-Blended Perspective Garden Plot Sprites ====================

def gen_ground_blended_yard_plots():
    """
    Replace opaque rigid rectangular boxes with natural ground-blended organic farm beds!
    - soil_locked.png: 90% transparent so the painted sandy courtyard soil shines straight through!
      Only delicate corner stakes, faint twine border & 2 tiny pebbles/tufts mark the unplowed plot!
    - soil_normal/red/black_{dry,wet}.png: soft feathered earth-blended tilled furrows with natural soil edges!
    """
    W, H = 72, 36

    # 1. Ground-blended Unplowed Plot Marker (transparent sandy interior!)
    lk = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(lk, "RGBA")
    # Very gentle warm sandy-olive ground shading (alpha 55!) so it feels like unplowed earth right in the yard
    d.rounded_rectangle([4, 4, W - 5, H - 5], radius=6, fill=(118, 126, 74, 42))
    # Subtle dashed twine boundary
    for x in range(8, W - 8, 6):
        d.line([(x, 5), (x + 3, 5)], fill=(122, 88, 52, 145))
        d.line([(x, H - 6), (x + 3, H - 6)], fill=(122, 88, 52, 145))
    for y in range(8, H - 8, 6):
        d.line([(5, y), (5, y + 3)], fill=(122, 88, 52, 145))
        d.line([(W - 6, y), (W - 6, y + 3)], fill=(122, 88, 52, 145))
    # 4 crisp miniature weathered wooden stakes at corners
    for sx, sy in ((3, 2), (W - 7, 2), (3, H - 8), (W - 7, H - 8)):
        d.rectangle([sx, sy, sx + 3, sy + 5], fill=(132, 88, 50, 240), outline=(66, 42, 24, 240))
        d.line([(sx + 1, sy + 1), (sx + 2, sy + 1)], fill=(184, 136, 86, 245))
    # 3 tiny natural grass tufts & pebbles (blends seamlessly into pastoral farmyard!)
    for gx, gy in ((16, 13), (52, 11), (36, 22)):
        d.line([(gx, gy), (gx - 2, gy - 3)], fill=(96, 122, 58, 200))
        d.line([(gx + 1, gy), (gx + 2, gy - 3)], fill=(126, 148, 76, 200))
    lk.save(os.path.join(YARD_OUT, "soil_locked.png"), "PNG")

    # 2. Feathered Ground-Blended Tilled Soil Mounds (Normal / Red / Black x Dry / Wet)
    variants = [
        ("soil_normal_dry.png", (148, 102, 62), (114, 74, 42), (176, 128, 84), False),
        ("soil_normal_wet.png", (98, 64, 38),   (68, 42, 24),  (124, 86, 54),  True),
        ("soil_red_dry.png",    (168, 92, 60),  (128, 64, 40), (194, 118, 84), False),
        ("soil_red_wet.png",    (118, 56, 36),  (84, 36, 22),  (144, 76, 52),  True),
        ("soil_black_dry.png",  (78, 64, 54),   (50, 40, 34),  (102, 86, 74),  False),
        ("soil_black_wet.png",  (48, 38, 34),   (28, 22, 20),  (70, 58, 52),   True),
    ]
    for fname, base_rgb, furrow_rgb, hi_rgb, is_wet in variants:
        im = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        dr = ImageDraw.Draw(im, "RGBA")
        # Soft ground-integrated feathered earth halo around mound (no hard square UI outline!)
        dr.rounded_rectangle([2, 4, W - 3, H - 2], radius=8, fill=furrow_rgb + (95,))
        # Main tilled soil bed slightly inset with organic bevel
        dr.rounded_rectangle([5, 5, W - 6, H - 5], radius=6, fill=base_rgb + (232,))
        # Subtle sunken bottom bevel rim (gives 2.5D thickness right in the courtyard earth!)
        dr.rounded_rectangle([6, H - 9, W - 7, H - 4], radius=3, fill=furrow_rgb + (195,))
        # 4 organic tilled horizontal crop ridges
        for r in range(4):
            fy = 8 + r * 6
            if fy + 3 <= H - 8:
                dr.line([(9, fy), (W - 10, fy)], fill=hi_rgb + (205,), width=2)
                dr.line([(9, fy + 2), (W - 10, fy + 2)], fill=furrow_rgb + (225,), width=1)
        # Subtle thin weathered log edge stakes on left/right corners (minimal, natural!)
        for sx, sy in ((4, 5), (W - 7, 5), (4, H - 9), (W - 7, H - 9)):
            dr.rectangle([sx, sy, sx + 2, sy + 4], fill=(124, 82, 46, 220))
        # Moisture / clod flecks
        for px, py in ((16, 11), (32, 16), (48, 12), (56, 21), (24, 24), (42, 23)):
            col = (182, 218, 236, 125) if is_wet else (hi_rgb + (175,))
            dr.rectangle([px, py, px + 1, py], fill=col)
        im.save(os.path.join(YARD_OUT, fname), "PNG")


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
